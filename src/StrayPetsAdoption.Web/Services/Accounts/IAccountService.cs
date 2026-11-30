namespace StrayPetsAdoption.Web.Services.Accounts;

public interface IAccountService
{
    Task<RegistrationResult> RegisterAsync(RegistrationRequest request);

    Task<bool> VerifyEmailAsync(string email, string code);

    /// <summary>Completes silently for unknown, confirmed or rate-limited accounts so callers cannot probe for emails.</summary>
    Task ResendVerificationCodeAsync(string email);

    Task<LoginResult> LoginAsync(string email, string password, bool rememberMe);

    Task LogoutAsync();
}
