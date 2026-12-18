using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.ViewModels.Account;

namespace StrayPetsAdoption.Web.Controllers;

public class AccountController(IAccountService accounts) : Controller
{
    // Room for an ID, a photo holding it and a certificate of 10 MB each.
    public const int MaxRegistrationBytes = 35 * 1024 * 1024;

    private const string VerificationEmailKey = "VerificationEmail";

    /// <summary>Set when the login email has no account; the login page then offers registration in a popup.</summary>
    public const string AccountNotFoundKey = "AccountNotFound";

    /// <summary>The login page's "Register" button passes the email it was given.</summary>
    [HttpGet("/register")]
    public IActionResult Register(string? email = null) => IsSignedIn
        ? RedirectHome()
        : View(new RegisterViewModel { Email = email?.Trim() is { Length: <= 256 } prefill ? prefill : string.Empty });

    [HttpPost("/register"), RequestSizeLimit(MaxRegistrationBytes)]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await accounts.RegisterAsync(model.ToRequest());
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        return RedirectToVerification(
            model.Email,
            result.EmailSent
                ? "We sent a 6-digit code to your email."
                : "Your account was created, but the code could not be sent. Request a new one in a minute.",
            startResendTimer: result.EmailSent);
    }

    [HttpGet("/verify-email")]
    public IActionResult VerifyEmail() => View(new VerifyEmailViewModel
    {
        Email = TempData.Peek(VerificationEmailKey) as string ?? string.Empty,
    });

    [HttpPost("/verify-email"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> VerifyEmail(VerifyEmailViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!await accounts.VerifyEmailAsync(model.Email, model.Code))
        {
            ModelState.AddModelError(string.Empty, "The code is invalid or has expired. Check it or request a new one.");
            return View(model);
        }

        TempData.Remove(VerificationEmailKey);
        TempData[TempDataKeys.StatusMessage] = "Your email is verified. You can now log in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost("/resend-code"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> ResendCode(ResendCodeViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData[TempDataKeys.StatusMessage] = "Enter a valid email address to receive a new code.";
            return RedirectToAction(nameof(VerifyEmail));
        }

        await accounts.ResendVerificationCodeAsync(model.Email);
        return RedirectToVerification(
            model.Email,
            "If this account still needs verification, a new code is on its way. Wait a minute between requests (up to 5 per hour).",
            startResendTimer: true);
    }

    [HttpGet("/login")]
    public IActionResult Login(string? returnUrl = null) =>
        IsSignedIn ? RedirectHome() : View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost("/login"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        switch (await accounts.LoginAsync(model.Email, model.Password, model.RememberMe))
        {
            case LoginResult.Success:
                return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : RedirectHome();
            case LoginResult.AccountNotFound:
                ViewData[AccountNotFoundKey] = true;
                break;
            case LoginResult.VerificationCodeSent:
                return RedirectToVerification(
                    model.Email, "Your email is not verified yet. We sent a new 6-digit verification code to your email.",
                    startResendTimer: true);
            case LoginResult.EmailNotConfirmed:
                return RedirectToVerification(
                    model.Email,
                    "Your email is not verified yet. Use the latest code we sent you. A new one can be sent a minute after the last (up to 5 per hour).");
            case LoginResult.Suspended:
                ModelState.AddModelError(string.Empty, "This account is suspended. Contact an administrator.");
                break;
            case LoginResult.LockedOut:
                ModelState.AddModelError(string.Empty, "Too many failed attempts. Try again later.");
                break;
            default:
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                break;
        }

        return View(model);
    }

    [HttpPost("/logout"), Authorize]
    public async Task<IActionResult> Logout()
    {
        await accounts.LogoutAsync();
        return RedirectHome();
    }

    [HttpGet("/access-denied")]
    public IActionResult AccessDenied() => View();

    private bool IsSignedIn => User.Identity?.IsAuthenticated == true;

    private RedirectToActionResult RedirectHome() => RedirectToAction(nameof(HomeController.Index), "Home");

    private const string VerificationCooldownKey = "VerificationResendSeconds";

    private RedirectToActionResult RedirectToVerification(string email, string message, bool startResendTimer = false)
    {
        TempData[VerificationEmailKey] = email;
        TempData[TempDataKeys.StatusMessage] = message;
        if (startResendTimer)
        {
            TempData[VerificationCooldownKey] = 120;
        }
        return RedirectToAction(nameof(VerifyEmail));
    }
}
