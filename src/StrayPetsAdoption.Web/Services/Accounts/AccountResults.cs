using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Accounts;

public record RegistrationRequest(string FullName, string Email, string Password, UserRole Role);

public record RegistrationResult(IReadOnlyList<string> Errors, bool EmailSent)
{
    public bool Succeeded => Errors.Count == 0;
}

public enum LoginResult
{
    Success,
    InvalidCredentials,
    LockedOut,
    Suspended,
    EmailNotConfirmed,
}
