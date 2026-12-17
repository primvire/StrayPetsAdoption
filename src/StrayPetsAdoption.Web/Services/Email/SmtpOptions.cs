namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>Bound from "Smtp". Supply the account with user-secrets or environment variables only.</summary>
public class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    public SmtpSecurity Security { get; set; }

    public string? Username { get; set; }

    public string? Password { get; set; }

    public string? FromAddress { get; set; }

    public string? ReplyToAddress { get; set; }

    public string FromName { get; set; } = "FurEver";

    /// <summary>The host has a default, so the account decides: SMTP is used only once every part of it is set.</summary>
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host)
        && !string.IsNullOrWhiteSpace(Username)
        && !string.IsNullOrWhiteSpace(Password)
        && !string.IsNullOrWhiteSpace(FromAddress);
}
