using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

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
            using var mail = new MimeMessage();
            mail.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress!));
            mail.To.Add(MailboxAddress.Parse(message.To));
            mail.Subject = message.Subject;
            mail.Body = new BodyBuilder { TextBody = message.Body, HtmlBody = message.HtmlBody }.ToMessageBody();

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
}
