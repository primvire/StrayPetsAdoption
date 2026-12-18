using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using MimeKit.Utils;

namespace StrayPetsAdoption.Web.Services.Email;

public class SmtpEmailSender(IOptions<SmtpOptions> options) : IEmailSender
{
    private const int ImplicitTlsPort = 465;

    // Hosts that block SMTP would otherwise hang the visitor for MailKit's default of two minutes.
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public async Task SendAsync(EmailMessage message)
    {
        var settings = options.Value;

        try
        {
            using var mail = BuildMessage(settings, message);

            // TLS is mandatory: these messages carry codes.
            var implicitTls = settings.Security == SmtpSecurity.ImplicitTls
                || (settings.Security == SmtpSecurity.Auto && settings.Port == ImplicitTlsPort);
            var security = implicitTls ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;

            using var client = new SmtpClient { Timeout = (int)Timeout.TotalMilliseconds };
            client.CheckCertificateRevocation = false;
            await client.ConnectAsync(settings.Host!, settings.Port, security);
            await client.AuthenticateAsync(settings.Username!, settings.Password!);
            await client.SendAsync(new SendRequest(mail));
            await client.DisconnectAsync(quit: true);
        }
        catch (Exception ex)
        {
            throw new EmailDeliveryException("The email could not be sent through SMTP.", ex);
        }
    }

    public static MimeMessage BuildMessage(SmtpOptions settings, EmailMessage message)
    {
        var mail = new MimeMessage();
        var from = new MailboxAddress(settings.FromName, settings.FromAddress!);
        mail.From.Add(from);
        mail.To.Add(MailboxAddress.Parse(message.To));
        mail.ReplyTo.Add(string.IsNullOrWhiteSpace(settings.ReplyToAddress)
            ? from
            : new MailboxAddress(settings.FromName, settings.ReplyToAddress.Trim()));
        mail.Subject = message.Subject;
        mail.Date = DateTimeOffset.UtcNow;

        // Avoid leaking local/container machine names in Message-Id, which triggers spam filters.
        var at = settings.FromAddress!.LastIndexOf('@');
        if (at >= 0 && at + 1 < settings.FromAddress.Length)
        {
            mail.MessageId = MimeUtils.GenerateMessageId(settings.FromAddress[(at + 1)..].Trim());
        }

        // RFC 3834 header signaling legitimate automated transactional mail.
        mail.Headers.Add("Auto-Submitted", "auto-generated");
        var builder = new BodyBuilder { TextBody = message.Body, HtmlBody = message.HtmlBody };
        if (!string.IsNullOrEmpty(message.HtmlBody)
            && message.HtmlBody.Contains(EmailBranding.AvatarCidUrl, StringComparison.Ordinal))
        {
            var avatar = builder.LinkedResources.Add("furever-avatar.png", EmailBranding.LoadAvatarBytes(), ContentType.Parse("image/png"));
            avatar.ContentId = EmailBranding.AvatarContentId;
            avatar.ContentDisposition = new ContentDisposition(ContentDisposition.Inline) { FileName = "furever-avatar.png" };
        }

        mail.Body = builder.ToMessageBody();
        return mail;
    }
}
