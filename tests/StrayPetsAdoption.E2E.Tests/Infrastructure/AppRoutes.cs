namespace StrayPetsAdoption.E2E.Tests.Infrastructure;

/// <summary>
/// The app's account and password routes. They are attribute routes now (/register, /login, ...): the old
/// /Account/... and /Password/... addresses return 404, so page objects and URL checks use these instead.
/// </summary>
public static class AppRoutes
{
    public const string Register = "/register";
    public const string VerifyEmail = "/verify-email";
    public const string Login = "/login";
    public const string AccessDenied = "/access-denied";
    public const string ForgotPassword = "/forgot-password";
    public const string VerifyReset = "/verify-reset";
    public const string ResetPassword = "/reset-password";
    public const string Profile = "/profile";

    /// <summary>Form actions, for selectors such as <c>form[action*='...']</c>.</summary>
    public const string SubmitIdAction = "/profile/submit-id";
    public const string SubmitShelterAction = "/profile/submit-shelter";
}
