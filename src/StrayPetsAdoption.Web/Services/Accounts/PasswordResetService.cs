using Microsoft.AspNetCore.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Web.Services.Accounts;

public class PasswordResetService(
    UserManager<ApplicationUser> userManager,
    IVerificationCodeService codes,
    IVerificationCodeMailer mailer) : IPasswordResetService
{
    public async Task RequestAsync(string email)
    {
        if (await FindEligibleAsync(email) is { } user)
        {
            await mailer.SendAsync(user, VerificationPurpose.PasswordReset);
        }
    }

    public async Task<string?> VerifyCodeAsync(string email, string code) =>
        await FindEligibleAsync(email) is { } user
        && await codes.VerifyAsync(user, VerificationPurpose.PasswordReset, code)
            ? await userManager.GeneratePasswordResetTokenAsync(user)
            : null;

    public async Task<PasswordResetResult> ResetAsync(string email, string token, string newPassword)
    {
        if (await FindEligibleAsync(email) is not { } user)
        {
            return PasswordResetResult.InvalidToken;
        }

        // Changes the security stamp too: the token dies and every open session ends.
        var result = await userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            return result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.InvalidToken)
                    or nameof(IdentityErrorDescriber.ConcurrencyFailure))
                ? PasswordResetResult.InvalidToken
                : new PasswordResetResult(false, result.Errors.Select(e => e.Description).ToList());
        }

        // The owner has proven control of the mailbox, so earlier failed logins no longer lock them out.
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        return PasswordResetResult.Success;
    }

    /// <summary>Unverified accounts must verify first, and suspended accounts cannot act.</summary>
    private async Task<ApplicationUser?> FindEligibleAsync(string email) =>
        await userManager.FindByEmailAsync(email.Trim()) is { EmailConfirmed: true, IsSuspended: false } user
            ? user
            : null;
}
