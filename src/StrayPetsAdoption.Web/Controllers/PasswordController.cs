using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.ViewModels.Password;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Forgot password: request a code, verify it, then choose a new password.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PasswordController(IPasswordResetService passwordReset) : Controller
{
    // Kept in TempData (an encrypted, HttpOnly cookie), so the reset token never appears in a page or URL.
    private const string EmailKey = "PasswordResetEmail";
    private const string TokenKey = "PasswordResetToken";

    [HttpGet("/forgot-password")]
    public IActionResult Forgot() => View(new ForgotPasswordViewModel());

    [HttpPost("/forgot-password"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> Forgot(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await passwordReset.RequestAsync(model.Email);
        TempData.Remove(TokenKey);
        TempData[EmailKey] = model.Email;
        TempData["ResetResendSeconds"] = 120;
        TempData[TempDataKeys.StatusMessage] =
            "If the account can be reset, a 6-digit code is on its way. Wait a minute between requests (up to 5 per hour).";
        return RedirectToAction(nameof(VerifyCode));
    }

    [HttpGet("/verify-reset")]
    public IActionResult VerifyCode() => View(new VerifyResetCodeViewModel
    {
        Email = TempData.Peek(EmailKey) as string ?? string.Empty,
    });

    [HttpPost("/verify-reset"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> VerifyCode(VerifyResetCodeViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var token = await passwordReset.VerifyCodeAsync(model.Email, model.Code);
        if (token is null)
        {
            ModelState.AddModelError(string.Empty, "The code is invalid or has expired. Check it or request a new one.");
            return View(model);
        }

        TempData[EmailKey] = model.Email;
        TempData[TokenKey] = token;
        return RedirectToAction(nameof(Reset));
    }

    [HttpGet("/reset-password")]
    public IActionResult Reset() => TempData.Peek(TokenKey) is string
        ? View(new ResetPasswordViewModel())
        : RedirectToAction(nameof(Forgot));

    [HttpPost("/reset-password"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> Reset(ResetPasswordViewModel model)
    {
        if (TempData.Peek(TokenKey) is not string token || TempData.Peek(EmailKey) is not string email)
        {
            return RedirectToAction(nameof(Forgot));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await passwordReset.ResetAsync(email, token, model.NewPassword);
        foreach (var error in result.PasswordErrors)
        {
            ModelState.AddModelError(string.Empty, error);
        }

        if (!result.Succeeded && !result.TokenRejected)
        {
            return View(model);
        }

        TempData.Remove(TokenKey);
        TempData.Remove(EmailKey);
        TempData[TempDataKeys.StatusMessage] = result.Succeeded
            ? "Your password was changed. You can now log in."
            : "Your reset session has expired. Request a new code.";
        return result.Succeeded
            ? RedirectToAction(nameof(AccountController.Login), "Account")
            : RedirectToAction(nameof(Forgot));
    }
}
