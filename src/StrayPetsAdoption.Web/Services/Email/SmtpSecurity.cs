namespace StrayPetsAdoption.Web.Services.Email;

/// <summary>How the connection is encrypted. There is no unencrypted option, because messages carry codes.</summary>
public enum SmtpSecurity
{
    /// <summary>TLS from the start on port 465, STARTTLS on any other port.</summary>
    Auto,

    StartTls,

    ImplicitTls,
}
