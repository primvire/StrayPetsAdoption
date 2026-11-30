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
    InvalidCredentials,
    LockedOut,
    Suspended,
    EmailNotConfirmed,
}
