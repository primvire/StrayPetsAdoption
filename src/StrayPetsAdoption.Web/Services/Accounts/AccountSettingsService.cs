using Microsoft.AspNetCore.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Email;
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
}

/// <summary>
/// Self-service password and email updates with current-password re-authentication and 6-digit OTP confirmation.
/// </summary>
public class AccountSettingsService(
    UserManager<ApplicationUser> userManager,
    IVerificationCodeService codes,
    IEmailSender emailSender,
    TimeProvider clock,
    ILogger<AccountSettingsService> logger,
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
            await emailSender.SendAsync(new EmailMessage(
                normalized,
                "Confirm your new email address",
                $"Your email change code is {code}. It expires in {VerificationCodePolicy.Lifetime.TotalMinutes:0} minutes. "
                    + "If you did not request this change, ignore this email."));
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
                await emailSender.SendAsync(new EmailMessage(
                    previousEmail,
                    "Your FurEver email address was changed",
                    $"Your FurEver login email was changed to {targetEmail}. If you did not make this change, contact support right away."));
            }
            catch (EmailDeliveryException ex)
            {
                logger.LogWarning(ex, "Email change security alert could not be delivered to previous address for user {UserId}.", userId);
            }
        }

        return AccountSettingResult.Success($"Your login email is now {targetEmail}.");
    }
}
