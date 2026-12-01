namespace StrayPetsAdoption.Web.Services.Email;

public enum EmailProvider
{
    /// <summary>Nothing is sent or logged; callers are told that delivery failed.</summary>
    None,

    /// <summary>Messages, including their codes, are written to the log.</summary>
    Log,

    Smtp,

    Resend,
}
