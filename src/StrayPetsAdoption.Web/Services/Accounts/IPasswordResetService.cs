namespace StrayPetsAdoption.Web.Services.Accounts;

public interface IPasswordResetService
{
    /// <summary>Completes silently for unknown, ineligible or rate-limited accounts so callers cannot probe for emails.</summary>
    Task RequestAsync(string email);

    /// <summary>Consumes the emailed code and returns a short-lived reset token, or null when the code is not valid.</summary>
    Task<string?> VerifyCodeAsync(string email, string code);

    Task<PasswordResetResult> ResetAsync(string email, string token, string newPassword);
}
