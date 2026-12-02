using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Accounts;

/// <param name="ShelterName">Required, with the certificate, for shelters; ignored for everyone else.</param>
public record RegistrationRequest(
    string FullName,
    string Email,
    string Password,
    UserRole Role,
    IFormFile ValidId,
    string? ShelterName,
    IFormFile? ShelterCertificate);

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
