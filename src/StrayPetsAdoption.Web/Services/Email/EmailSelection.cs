namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>The email provider in use, and why it is not the requested one, if it is not.</summary>
public record EmailSelection(EmailProvider Provider, string? Problem = null)
{
    /// <summary>
    /// "Auto" prefers Resend, then SMTP. An incomplete provider falls back to the log, except in Production:
    /// whoever can read the log there could take over accounts, so codes are logged only when "Log" is chosen.
    /// </summary>
    public static EmailSelection Choose(
        EmailOptions email, ResendOptions resend, SmtpOptions smtp, IHostEnvironment environment)
    {
        var requested = email.Provider?.Trim().ToLowerInvariant() switch
        {
            null or "" or "auto" => resend.HasKey ? EmailProvider.Resend
                : smtp.IsConfigured ? EmailProvider.Smtp
                : EmailProvider.None,
            "resend" => EmailProvider.Resend,
            "smtp" => EmailProvider.Smtp,
            "log" => EmailProvider.Log,
            _ => throw new InvalidOperationException("Email:Provider must be Auto, Resend, Smtp or Log."),
        };

        var problem = requested switch
        {
            EmailProvider.None => "No email provider is configured.",
            EmailProvider.Resend when !resend.HasKey => "Resend:ApiKey is missing.",
            EmailProvider.Resend when !resend.HasValidKey => "Resend:ApiKey contains a space or an invalid character.",
            EmailProvider.Resend when email.FormatFrom() is null => "Email:FromAddress is missing or not an email address.",
            EmailProvider.Smtp when !smtp.IsConfigured => "Smtp:Host or Smtp:FromAddress is missing.",
            _ => null,
        };

        if (problem is null)
        {
            return new EmailSelection(requested);
        }

        return new EmailSelection(environment.IsProduction() ? EmailProvider.None : EmailProvider.Log, problem);
    }
}
