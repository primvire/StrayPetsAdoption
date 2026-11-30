using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Email;

namespace StrayPetsAdoption.Web.Services.Verification;

public class VerificationCodeMailer(
    IVerificationCodeService codes,
    IEmailSender emailSender,
    ILogger<VerificationCodeMailer> logger) : IVerificationCodeMailer
{
    public async Task<bool> SendAsync(ApplicationUser user, VerificationPurpose purpose)
    {
        var code = await codes.IssueAsync(user, purpose);
        if (code is null)
        {
            return false;
        }

        try
        {
            await emailSender.SendAsync(Compose(user.Email!, purpose, code));
            return true;
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "{Purpose} email could not be delivered to user {UserId}.", purpose, user.Id);
            return false;
        }
    }

    private static EmailMessage Compose(string to, VerificationPurpose purpose, string code)
    {
        var expiry = $"It expires in {VerificationCodePolicy.Lifetime.TotalMinutes:0} minutes.";

        return purpose switch
        {
            VerificationPurpose.EmailVerification => new EmailMessage(
                to,
                "Verify your email address",
                $"Your verification code is {code}. {expiry} If you did not create an account, ignore this email."),
            VerificationPurpose.PasswordReset => new EmailMessage(
                to,
                "Reset your password",
                $"Your password reset code is {code}. {expiry} If you did not ask to reset your password, "
                    + "ignore this email and do not share the code."),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, null),
        };
    }
}
