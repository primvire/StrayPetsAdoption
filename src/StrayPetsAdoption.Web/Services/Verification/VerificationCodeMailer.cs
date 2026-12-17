using System.Net;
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

    public static EmailMessage Compose(string to, VerificationPurpose purpose, string code)
    {
        var minutes = (int)VerificationCodePolicy.Lifetime.TotalMinutes;
        var expiry = $"It expires in {minutes} minutes.";

        return purpose switch
        {
            VerificationPurpose.EmailVerification => new EmailMessage(
                to,
                "Verify your email address",
                $"Your verification code is {code}. {expiry} If you did not create a FurEver account, ignore this email.",
                BuildOtpHtml(
                    "Verify your email address",
                    "Thanks for creating a FurEver account. Enter the 6-digit verification code below to confirm your email address:",
                    code,
                    minutes,
                    "If you did not create a FurEver account, you can safely ignore this email.")),
            VerificationPurpose.PasswordReset => new EmailMessage(
                to,
                "Reset your password",
                $"Your password reset code is {code}. {expiry} If you did not ask to reset your password, "
                    + "ignore this email and do not share the code.",
                BuildOtpHtml(
                    "Reset your password",
                    "We received a request to reset your FurEver password. Enter the 6-digit code below to continue:",
                    code,
                    minutes,
                    "If you did not ask to reset your password, ignore this email and do not share this code.")),
            _ => throw new ArgumentOutOfRangeException(nameof(purpose), purpose, null),
        };
    }

    internal static string BuildOtpHtml(string heading, string intro, string code, int expiryMinutes, string footerNote)
    {
        var eHeading = WebUtility.HtmlEncode(heading);
        var eIntro = WebUtility.HtmlEncode(intro);
        var eCode = WebUtility.HtmlEncode(code);
        var eFooter = WebUtility.HtmlEncode(footerNote);

        return $"""
            <div style="font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Arial, sans-serif; color: #1d1d1b; max-width: 520px; margin: 0 auto; padding: 24px; background: #ffffff; border: 1px solid #e7e2cf; border-radius: 12px;">
              <p style="margin: 0 0 12px; font-size: 14px; font-weight: 700; color: #2f62a5;">FurEver</p>
              <h1 style="margin: 0 0 12px; font-size: 20px; color: #1d1d1b;">{eHeading}</h1>
              <p style="margin: 0 0 18px; font-size: 15px; line-height: 1.5; color: #3a3a37;">{eIntro}</p>
              <div style="margin: 0 0 18px; padding: 14px 18px; background: #f4f7fb; border: 1px solid #c9d9ee; border-radius: 8px; text-align: center; font-size: 28px; font-weight: 700; letter-spacing: 6px; color: #2f62a5;">{eCode}</div>
              <p style="margin: 0 0 10px; font-size: 14px; color: #5b5a55;">This code expires in {expiryMinutes} minutes.</p>
              <p style="margin: 0; font-size: 13px; line-height: 1.5; color: #5b5a55;">{eFooter}</p>
            </div>
            """;
    }
}
