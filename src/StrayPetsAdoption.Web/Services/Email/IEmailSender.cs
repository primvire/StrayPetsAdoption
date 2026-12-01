namespace StrayPetsAdoption.Web.Services.Email;

public interface IEmailSender
{
    /// <exception cref="EmailDeliveryException">The message could not be handed to the email provider.</exception>
    Task SendAsync(EmailMessage message);
}
