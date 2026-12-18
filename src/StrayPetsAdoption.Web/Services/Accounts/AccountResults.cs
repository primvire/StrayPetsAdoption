using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Accounts;

/// <param name="ShelterName">Required, with the certificate, for shelters; ignored for everyone else.</param>
/// <param name="AcceptedTerms">The member ticked the Terms of Service and Privacy Policy box.</param>
/// <param name="Suffix">Jr., Sr., II and so on, or null.</param>
/// <param name="IdSelfie">A photo of the member holding <paramref name="ValidId"/>; registration refuses a missing one.</param>
public record RegistrationRequest(
    string GivenName,
    string Surname,
    string? Suffix,
    string Email,
    string PhoneNumber,
    string Password,
    UserRole Role,
    IFormFile ValidId,
    string? ShelterName,
    IFormFile? ShelterCertificate,
    bool AcceptedTerms,
    DateOnly? DateOfBirth = null,
    IFormFile? IdSelfie = null);

public record RegistrationResult(IReadOnlyList<string> Errors, bool EmailSent)
{
    public bool Succeeded => Errors.Count == 0;

    public static RegistrationResult Failed(params IReadOnlyList<string> errors) => new(errors, EmailSent: false);
}

public enum LoginResult
{
    Success,

    /// <summary>No account uses this email.</summary>
    AccountNotFound,

    InvalidCredentials,
    LockedOut,
    Suspended,

    /// <summary>The email is unverified and a new code was sent; earlier unused codes no longer work.</summary>
    VerificationCodeSent,

    /// <summary>The email is unverified, but no new code could be sent yet (cooldown, hourly limit or mail error).</summary>
    EmailNotConfirmed,
}
