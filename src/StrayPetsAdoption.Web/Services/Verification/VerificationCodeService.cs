using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Verification;

public class VerificationCodeService(
    ApplicationDbContext db,
    IVerificationCodeGenerator generator,
    IPasswordHasher<ApplicationUser> hasher,
    TimeProvider timeProvider) : IVerificationCodeService
{
    public async Task<string?> IssueAsync(ApplicationUser user, VerificationPurpose purpose)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        // Serializes issuing per user so parallel requests cannot slip past the limits below.
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM AspNetUsers WITH (UPDLOCK, HOLDLOCK) WHERE Id = {user.Id}");

        var now = timeProvider.GetUtcNow();
        var existing = db.EmailVerificationCodes.Where(c => c.UserId == user.Id && c.Purpose == purpose);

        var hourAgo = now.AddHours(-1);
        var cooldownStart = now - VerificationCodePolicy.ResendCooldown;
        var recent = await existing.Where(c => c.CreatedAt > hourAgo).Select(c => c.CreatedAt).ToListAsync();
        if (recent.Count >= VerificationCodePolicy.MaxCodesPerHour || recent.Any(created => created > cooldownStart))
        {
            return null;
        }

        await existing.Where(c => !c.IsUsed).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsUsed, true));

        var code = generator.Generate();
        db.EmailVerificationCodes.Add(new EmailVerificationCode
        {
            UserId = user.Id,
            CodeHash = hasher.HashPassword(user, code),
            Purpose = purpose,
            ExpiresAt = now + VerificationCodePolicy.Lifetime,
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return code;
    }

    public async Task<bool> VerifyAsync(ApplicationUser user, VerificationPurpose purpose, string code)
    {
        var now = timeProvider.GetUtcNow();
        var candidate = await db.EmailVerificationCodes
            .AsNoTracking()
            .SingleOrDefaultAsync(c => c.UserId == user.Id && c.Purpose == purpose && !c.IsUsed && c.ExpiresAt > now);
        if (candidate is null)
        {
            return false;
        }

        // Reserve the attempt atomically before comparing, so parallel guesses cannot exceed the limit.
        var usable = db.EmailVerificationCodes.Where(c => c.Id == candidate.Id && !c.IsUsed);
        var reserved = await usable
            .Where(c => c.AttemptCount < VerificationCodePolicy.MaxAttemptsPerCode)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.AttemptCount, c => c.AttemptCount + 1));
        if (reserved == 0
            || hasher.VerifyHashedPassword(user, candidate.CodeHash, code) == PasswordVerificationResult.Failed)
        {
            return false;
        }

        // Single use: only one request can flip IsUsed.
        return await usable.ExecuteUpdateAsync(s => s.SetProperty(c => c.IsUsed, true)) == 1;
    }
}
