namespace StrayPetsAdoption.Web.Services.Accounts;

/// <param name="TokenRejected">The token expired, was already used or no longer matches the account.</param>
/// <param name="PasswordErrors">Why the new password was refused; the token stays usable.</param>
public record PasswordResetResult(bool TokenRejected, IReadOnlyList<string> PasswordErrors)
{
    public bool Succeeded => !TokenRejected && PasswordErrors.Count == 0;

    public static PasswordResetResult Success { get; } = new(false, []);

    public static PasswordResetResult InvalidToken { get; } = new(true, []);
}
