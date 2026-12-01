namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>Used in Production when no provider is ready: fails instead of writing codes to the log.</summary>
public class UnavailableEmailSender : IEmailSender
{
    public Task SendAsync(EmailMessage message) =>
        throw new EmailDeliveryException("No email provider is ready. Check the email settings.");
}
