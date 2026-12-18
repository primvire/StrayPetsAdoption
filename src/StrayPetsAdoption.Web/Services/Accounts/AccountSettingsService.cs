using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Web.Services.Accounts;

public record AccountSettingResult(bool Succeeded, IReadOnlyList<string> Errors, string? Message = null)
{
    public static AccountSettingResult Success(string? message = null) => new(true, [], message);

    public static AccountSettingResult Failed(params string[] errors) => new(false, errors);
}

public interface IAccountSettingsService
{
    Task<ApplicationUser?> FindAsync(string userId);

    Task<AccountSettingResult> ChangePasswordAsync(string userId, string currentPassword, string newPassword);

    Task<AccountSettingResult> RequestEmailChangeAsync(string userId, string currentPassword, string newEmail);

    Task<AccountSettingResult> ConfirmEmailChangeAsync(string userId, string code);

    Task<AccountSettingResult> DeleteAccountAsync(string userId, string currentPassword);
}

/// <summary>
/// Self-service password change, OTP-confirmed email change, and GDPR-style account deletion / anonymization.
/// </summary>
public class AccountSettingsService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IVerificationCodeService codes,
    IEmailSender emailSender,
    TimeProvider clock,
    ILogger<AccountSettingsService> logger,
    IPhotoStorage? photos = null,
    IVerificationDocumentStorage? documents = null,
    IAdoptionNotifier? notifier = null,
    SignInManager<ApplicationUser>? signInManager = null) : IAccountSettingsService
{
    public Task<ApplicationUser?> FindAsync(string userId) => userManager.FindByIdAsync(userId);

    public async Task<AccountSettingResult> ChangePasswordAsync(string userId, string currentPassword, string newPassword)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || user.IsSuspended)
        {
            return AccountSettingResult.Failed("Your account cannot be updated right now.");
        }

        var result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            var errors = result.Errors
                .Select(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)
                    ? "Your current password is incorrect."
                    : e.Description)
                .ToList();
            return new AccountSettingResult(false, errors);
        }

        if (signInManager is not null)
        {
            await signInManager.RefreshSignInAsync(user);
        }

        return AccountSettingResult.Success("Your password was changed.");
    }

    public async Task<AccountSettingResult> RequestEmailChangeAsync(string userId, string currentPassword, string newEmail)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || user.IsSuspended || !user.EmailConfirmed)
        {
            return AccountSettingResult.Failed("Your account cannot change its email right now.");
        }

        if (!await userManager.CheckPasswordAsync(user, currentPassword))
        {
            return AccountSettingResult.Failed("Your current password is incorrect.");
        }

        var normalized = newEmail.Trim();
        if (string.Equals(user.Email, normalized, StringComparison.OrdinalIgnoreCase))
        {
            return AccountSettingResult.Failed("Enter a different email address.");
        }

        if (await userManager.FindByEmailAsync(normalized) is not null)
        {
            return AccountSettingResult.Failed("An account with this email already exists.");
        }

        var code = await codes.IssueAsync(user, VerificationPurpose.EmailChange);
        if (code is null)
        {
            return AccountSettingResult.Failed("Wait a minute before requesting another verification code.");
        }

        user.StartEmailChange(normalized, clock.GetUtcNow() + VerificationCodePolicy.Lifetime);
        var saved = await userManager.UpdateAsync(user);
        if (!saved.Succeeded)
        {
            return new AccountSettingResult(false, saved.Errors.Select(e => e.Description).ToList());
        }

        try
        {
            var minutes = (int)VerificationCodePolicy.Lifetime.TotalMinutes;
            await emailSender.SendAsync(new EmailMessage(
                normalized,
                "FurEver — Confirm your new email address",
                $"Your email change code is {code}. It expires in {minutes} minutes. "
                    + "If you did not request this change, ignore this email.",
                Services.Verification.VerificationCodeMailer.BuildOtpHtml(
                    "Confirm your new email address",
                    "We received a request to change the email address on your FurEver account. Enter the 6-digit code below to confirm:",
                    code,
                    minutes,
                    "If you did not request this change, you can safely ignore this email.")));
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "Email change code could not be delivered for user {UserId}.", userId);
            return AccountSettingResult.Failed("The verification email could not be sent right now. Try again in a moment.");
        }

        return AccountSettingResult.Success($"We sent a 6-digit code to {normalized}. Enter it below to finish changing your email.");
    }

    public async Task<AccountSettingResult> ConfirmEmailChangeAsync(string userId, string code)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null || user.IsSuspended || string.IsNullOrWhiteSpace(user.PendingEmail)
            || user.PendingEmailExpiresAt is null || user.PendingEmailExpiresAt <= clock.GetUtcNow())
        {
            return AccountSettingResult.Failed("The code is invalid or has expired.");
        }

        if (!await codes.VerifyAsync(user, VerificationPurpose.EmailChange, code.Trim()))
        {
            return AccountSettingResult.Failed("The code is invalid or has expired.");
        }

        var targetEmail = user.PendingEmail;
        if (await userManager.FindByEmailAsync(targetEmail) is { } existing && existing.Id != user.Id)
        {
            user.ClearPendingEmail();
            await userManager.UpdateAsync(user);
            return AccountSettingResult.Failed("An account with this email already exists.");
        }

        var previousEmail = user.Email;
        var setEmail = await userManager.SetEmailAsync(user, targetEmail);
        var setUser = setEmail.Succeeded ? await userManager.SetUserNameAsync(user, targetEmail) : setEmail;
        if (!setUser.Succeeded)
        {
            return new AccountSettingResult(false, setUser.Errors.Select(e => e.Description).ToList());
        }

        // Re-confirm after verifying ownership of the new inbox via OTP.
        user.EmailConfirmed = true;
        user.ClearPendingEmail();
        await userManager.UpdateAsync(user);

        if (signInManager is not null)
        {
            await signInManager.RefreshSignInAsync(user);
        }

        if (!string.IsNullOrWhiteSpace(previousEmail))
        {
            try
            {
                var encodedTarget = System.Net.WebUtility.HtmlEncode(targetEmail);
                await emailSender.SendAsync(new EmailMessage(
                    previousEmail,
                    "Your FurEver email address was changed",
                    $"Your FurEver login email was changed to {targetEmail}. If you did not make this change, contact support right away.",
                    EmailBranding.WrapHtml(
                        $"<p>Your FurEver login email was changed to <strong>{encodedTarget}</strong>.</p>"
                        + "<p>If you did not make this change, contact support right away.</p>")));
            }
            catch (EmailDeliveryException ex)
            {
                logger.LogWarning(ex, "Email change security alert could not be delivered to previous address for user {UserId}.", userId);
            }
        }

        return AccountSettingResult.Success($"Your login email is now {targetEmail}.");
    }

    public async Task<AccountSettingResult> DeleteAccountAsync(string userId, string currentPassword)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId);
        if (user is null || user.Role is null)
        {
            return AccountSettingResult.Failed("Administrator accounts cannot be deleted here.");
        }

        if (!await userManager.CheckPasswordAsync(user, currentPassword))
        {
            return AccountSettingResult.Failed("Your current password is incorrect.");
        }

        var photoUrlsToDelete = new List<string>();
        var docFilesToDelete = new List<string>();
        var rejectedApplicationIds = new List<int>();

        await using var transaction = await db.Database.BeginTransactionAsync();

        // 1. Clean up or archive the member's listings.
        var ownedPets = await db.Pets
            .IncludingRemovedPets()
            .Include(p => p.Photos)
            .Where(p => p.RescuerId == userId)
            .ToListAsync();

        if (ownedPets.Count > 0)
        {
            var ownedPetIds = ownedPets.Select(p => p.Id).ToList();
            var petsWithApps = (await db.AdoptionApplications
                .Where(a => ownedPetIds.Contains(a.PetId))
                .Select(a => a.PetId)
                .Distinct()
                .ToListAsync()).ToHashSet();
            var petsWithModeration = (await db.ModerationLogs
                .Where(l => l.PetId != null && ownedPetIds.Contains(l.PetId.Value))
                .Select(l => l.PetId!.Value)
                .Distinct()
                .ToListAsync()).ToHashSet();
            var pendingOnOwned = await db.AdoptionApplications
                .Where(a => ownedPetIds.Contains(a.PetId) && a.Status == ApplicationStatus.Pending)
                .ToListAsync();

            foreach (var pet in ownedPets)
            {
                if (pet.IsRemovedByAdmin || petsWithApps.Contains(pet.Id) || petsWithModeration.Contains(pet.Id))
                {
                    var closedForPet = 0;
                    foreach (var pending in pendingOnOwned.Where(a => a.PetId == pet.Id))
                    {
                        if (pending.TryReject())
                        {
                            rejectedApplicationIds.Add(pending.Id);
                            closedForPet++;
                        }
                    }

                    if (closedForPet > 0)
                    {
                        pet.SyncStatusWithApplications(hasPendingApplications: false);
                    }

                    pet.Archive();
                }
                else
                {
                    photoUrlsToDelete.AddRange(pet.Photos.Select(ph => ph.PhotoUrl));
                    db.Pets.Remove(pet);
                }
            }
        }

        // 2. Withdraw the member's own pending applications and re-sync affected pets.
        var ownPendingApps = await db.AdoptionApplications
            .Where(a => a.AdopterId == userId && a.Status == ApplicationStatus.Pending)
            .ToListAsync();
        var affectedPetIds = ownPendingApps.Select(a => a.PetId).Distinct().ToList();
        foreach (var app in ownPendingApps)
        {
            app.TryWithdraw();
        }

        if (affectedPetIds.Count > 0)
        {
            var petsToSync = await db.Pets
                .IncludingRemovedPets()
                .Where(p => affectedPetIds.Contains(p.Id))
                .ToListAsync();
            var withdrawnIds = ownPendingApps.Select(a => a.Id).ToHashSet();
            var stillPendingPetIds = (await db.AdoptionApplications
                .Where(a => affectedPetIds.Contains(a.PetId)
                    && a.Status == ApplicationStatus.Pending
                    && !withdrawnIds.Contains(a.Id))
                .Select(a => a.PetId)
                .Distinct()
                .ToListAsync()).ToHashSet();

            foreach (var pet in petsToSync)
            {
                pet.SyncStatusWithApplications(stillPendingPetIds.Contains(pet.Id));
            }
        }

        // 3. Delete private profile, saved pets, search alerts, OTP codes, and uploaded verification documents.
        db.SavedPets.RemoveRange(await db.SavedPets.IncludingRemovedPets().Where(s => s.UserId == userId).ToListAsync());
        db.SavedSearchAlerts.RemoveRange(await db.SavedSearchAlerts.Where(a => a.UserId == userId).ToListAsync());
        db.EmailVerificationCodes.RemoveRange(await db.EmailVerificationCodes.Where(c => c.UserId == userId).ToListAsync());

        if (await db.UserProfiles.SingleOrDefaultAsync(p => p.UserId == userId) is { } profile)
        {
            if (profile.AvatarUrl is not null)
            {
                photoUrlsToDelete.Add(profile.AvatarUrl);
            }

            db.UserProfiles.Remove(profile);
        }

        if (user.ClearValidIdFile() is { } idFile)
        {
            docFilesToDelete.Add(idFile);
        }

        if (user.ClearIdSelfieFile() is { } selfieFile)
        {
            docFilesToDelete.Add(selfieFile);
        }

        if (user.ClearShelterCertificateFile() is { } certFile)
        {
            docFilesToDelete.Add(certFile);
        }

        // 4. Anonymize user PII & lock login permanently while keeping Restrict FKs intact.
        user.AnonymizeAsDeleted($"deleted-{user.Id}@removed.local");

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        if (photos is not null)
        {
            photoUrlsToDelete.ForEach(photos.Delete);
        }

        if (documents is not null)
        {
            docFilesToDelete.ForEach(documents.Delete);
        }

        if (notifier is not null)
        {
            foreach (var closedId in rejectedApplicationIds)
            {
                await notifier.RejectedAsync(closedId, adoptedByAnother: false);
            }
        }

        if (signInManager is not null)
        {
            await signInManager.SignOutAsync();
        }

        return AccountSettingResult.Success("Your account and personal data have been deleted.");
    }
}
