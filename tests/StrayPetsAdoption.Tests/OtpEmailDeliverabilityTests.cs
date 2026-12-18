using MimeKit;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Tests;

public class OtpEmailDeliverabilityTests
{
    [Fact]
    public void BuildMessage_sets_sender_domain_message_id_reply_to_and_auto_submitted_headers()
    {
        var settings = new SmtpOptions
        {
            Host = "smtp.gmail.com",
            Port = 587,
            Username = "sender@furever.example",
            Password = "secret",
            FromAddress = "no-reply@furever.example",
            FromName = "FurEver",
        };
        var msg = VerificationCodeMailer.Compose("adopter@example.com", VerificationPurpose.EmailVerification, "482910");

        using var mime = SmtpEmailSender.BuildMessage(settings, msg);

        Assert.EndsWith("@furever.example", mime.MessageId, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("auto-generated", mime.Headers["Auto-Submitted"]);
        Assert.Single(mime.ReplyTo);
        Assert.Equal("no-reply@furever.example", ((MailboxAddress)mime.ReplyTo[0]).Address);
        Assert.IsType<MultipartAlternative>(mime.Body);
        Assert.Contains("482910", mime.TextBody);
        Assert.Contains("482910", mime.HtmlBody);
        Assert.Contains(EmailBranding.AvatarCidUrl, mime.HtmlBody);

        var avatarPart = mime.BodyParts
            .OfType<MimePart>()
            .Single(p => p.ContentId == EmailBranding.AvatarContentId);
        Assert.Equal("image/png", avatarPart.ContentType.MimeType);
        Assert.Equal(ContentDisposition.Inline, avatarPart.ContentDisposition?.Disposition);
    }

    [Fact]
    public void Embedded_email_avatar_loads_valid_png_and_wraps_all_templates()
    {
        var bytes = EmailBranding.LoadAvatarBytes();
        Assert.True(bytes.Length > 100);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, bytes[..4]); // PNG magic header

        var wrapped = EmailBranding.WrapHtml("<p>Hello</p>");
        Assert.Contains(EmailBranding.AvatarCidUrl, wrapped);
        Assert.Contains("FurEver", wrapped);
        Assert.Contains("<p>Hello</p>", wrapped);
    }

    [Fact]
    public void BuildMessage_uses_explicit_reply_to_when_configured()
    {
        var settings = new SmtpOptions
        {
            Host = "smtp.gmail.com",
            Port = 587,
            Username = "sender@furever.example",
            Password = "secret",
            FromAddress = "no-reply@furever.example",
            ReplyToAddress = "support@furever.example",
            FromName = "FurEver",
        };

        using var mime = SmtpEmailSender.BuildMessage(settings, new EmailMessage("u@example.com", "Subj", "Body", "<p>Body</p>"));

        Assert.Single(mime.ReplyTo);
        Assert.Equal("support@furever.example", ((MailboxAddress)mime.ReplyTo[0]).Address);
    }

    [Theory]
    [InlineData(VerificationPurpose.EmailVerification, "Verify your email address", "Your verification code is 123456.")]
    [InlineData(VerificationPurpose.PasswordReset, "Reset your password", "Your password reset code is 123456.")]
    public void Compose_preserves_plain_text_otp_format_and_includes_branded_html(
        VerificationPurpose purpose, string expectedSubject, string expectedBodyPrefix)
    {
        var message = VerificationCodeMailer.Compose("user@example.com", purpose, "123456");

        Assert.Equal(expectedSubject, message.Subject);
        Assert.StartsWith(expectedBodyPrefix, message.Body, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(message.HtmlBody));
        Assert.Contains("FurEver", message.HtmlBody);
        Assert.Contains("123456", message.HtmlBody);
    }
}
