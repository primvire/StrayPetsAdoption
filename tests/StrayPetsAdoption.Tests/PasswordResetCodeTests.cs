using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Tests;

/// <summary>The 6-digit password reset codes: random, hashed, short-lived, limited and single use.</summary>
public class PasswordResetCodeTests : IDisposable
{
    private const VerificationPurpose Reset = VerificationPurpose.PasswordReset;

    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Code_is_six_digits_and_only_its_hash_is_stored()
    {
        var user = await _database.AddUserAsync(UserRole.Adopter);

        var code = await IssueAsync(user);

        Assert.Matches("^[0-9]{6}$", code);
        var stored = await StoredCodesAsync(user);
        var row = Assert.Single(stored);
        Assert.Equal(Reset, row.Purpose);
        Assert.False(row.IsUsed);
        Assert.DoesNotContain(code!, row.CodeHash);
        Assert.Equal(_database.Clock.GetUtcNow() + VerificationCodePolicy.Lifetime, row.ExpiresAt);
    }

    [Fact]
    public async Task Correct_code_works_once()
    {
        var user = await _database.AddUserAsync(UserRole.Adopter);
        var code = await IssueAsync(user);

        Assert.True(await VerifyAsync(user, code!));
        Assert.False(await VerifyAsync(user, code!));
        Assert.True(Assert.Single(await StoredCodesAsync(user)).IsUsed);
    }

    [Fact]
    public async Task A_new_code_replaces_the_previous_unused_one()
    {
        var user = await _database.AddUserAsync(UserRole.Adopter);
        var first = await IssueAsync(user);

        Assert.Null(await IssueAsync(user)); // within the one-minute cooldown

        _database.Clock.Advance(VerificationCodePolicy.ResendCooldown + TimeSpan.FromSeconds(1));
        var second = await IssueAsync(user);
        Assert.NotNull(second);

        if (first != second)
        {
            Assert.False(await VerifyAsync(user, first!));
        }

        Assert.True(await VerifyAsync(user, second!));
    }

    [Fact]
    public async Task Code_stops_working_after_five_wrong_attempts()
    {
        var user = await _database.AddUserAsync(UserRole.Adopter);
        var code = await IssueAsync(user);
        var wrong = code == "000000" ? "111111" : "000000";

        for (var i = 0; i < VerificationCodePolicy.MaxAttemptsPerCode; i++)
        {
            Assert.False(await VerifyAsync(user, wrong));
        }

        Assert.False(await VerifyAsync(user, code!));
    }

    [Fact]
    public async Task Code_expires_after_ten_minutes()
    {
        var user = await _database.AddUserAsync(UserRole.Adopter);
        var code = await IssueAsync(user);

        _database.Clock.Advance(VerificationCodePolicy.Lifetime + TimeSpan.FromSeconds(1));

        Assert.False(await VerifyAsync(user, code!));
    }

    [Fact]
    public async Task Reset_and_email_codes_are_separate()
    {
        var user = await _database.AddUserAsync(UserRole.Adopter);
        var code = await IssueAsync(user);

        await using var db = _database.CreateContext();
        Assert.False(await Service(db).VerifyAsync(user, VerificationPurpose.EmailVerification, code!));
    }

    [Fact]
    public async Task At_most_five_codes_are_issued_per_hour()
    {
        var user = await _database.AddUserAsync(UserRole.Adopter);
        for (var i = 0; i < VerificationCodePolicy.MaxCodesPerHour; i++)
        {
            Assert.NotNull(await IssueAsync(user));
            _database.Clock.Advance(TimeSpan.FromMinutes(2));
        }

        Assert.Null(await IssueAsync(user));
    }

    private VerificationCodeService Service(Web.Data.ApplicationDbContext db) =>
        new(db, new SixDigitCodeGenerator(), new PasswordHasher<ApplicationUser>(), _database.Clock);

    private async Task<string?> IssueAsync(ApplicationUser user)
    {
        await using var db = _database.CreateContext();
        return await Service(db).IssueAsync(user, Reset);
    }

    private async Task<bool> VerifyAsync(ApplicationUser user, string code)
    {
        await using var db = _database.CreateContext();
        return await Service(db).VerifyAsync(user, Reset, code);
    }

    private async Task<List<EmailVerificationCode>> StoredCodesAsync(ApplicationUser user)
    {
        await using var db = _database.CreateContext();
        return await db.EmailVerificationCodes.AsNoTracking().Where(c => c.UserId == user.Id).ToListAsync();
    }

    public void Dispose() => _database.Dispose();
}
