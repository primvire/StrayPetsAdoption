namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>Fallback when SMTP is not fully configured: writes the message, including its code, to the console and debug output.</summary>
public class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(EmailMessage message)
    {
        logger.LogWarning(
            """
            ===== EMAIL NOT SENT (dev fallback) =====
            To: {To}
            Subject: {Subject}
            {Body}
            =========================================
            """,
            message.To, message.Subject, message.Body);
        return Task.CompletedTask;
    }
}
