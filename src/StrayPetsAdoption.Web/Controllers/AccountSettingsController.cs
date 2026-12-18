using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>
/// Self-service password change and OTP-confirmed email change for the signed-in member.
/// </summary>
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountSettingsController(IAccountSettingsService settings) : Controller
{
    private string UserId => User.GetUserId()!;

    [HttpGet("/profile/password")]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost("/profile/password"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await settings.ChangePasswordAsync(UserId, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData[TempDataKeys.StatusMessage] = result.Message ?? "Your password was changed.";
        return User.IsInRole(AppRoles.Admin)
            ? RedirectToAction(nameof(HomeController.Index), "Home")
            : RedirectToAction(nameof(ProfileController.Index), "Profile");
    }

    [HttpGet("/profile/email")]
    public async Task<IActionResult> ChangeEmail()
    {
        var user = await settings.FindAsync(UserId);
        if (user is null)
        {
            return NotFound();
        }

        return View(new ChangeEmailViewModel
        {
            CurrentEmail = user.Email ?? string.Empty,
            PendingEmail = user.PendingEmail,
        });
    }

    [HttpPost("/profile/email"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> ChangeEmail(ChangeEmailViewModel model)
    {
        var user = await settings.FindAsync(UserId);
        if (user is null)
        {
            return NotFound();
        }

        model.CurrentEmail = user.Email ?? string.Empty;
        model.PendingEmail = user.PendingEmail;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await settings.RequestEmailChangeAsync(UserId, model.CurrentPassword, model.NewEmail);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData[TempDataKeys.StatusMessage] = result.Message;
        return RedirectToAction(nameof(VerifyEmailChange));
    }

    [HttpGet("/profile/verify-email-change")]
    public async Task<IActionResult> VerifyEmailChange()
    {
        var user = await settings.FindAsync(UserId);
        if (user?.PendingEmail is null)
        {
            return RedirectToAction(nameof(ChangeEmail));
        }

        return View(new VerifyEmailChangeViewModel { PendingEmail = user.PendingEmail });
    }

    [HttpPost("/profile/verify-email-change"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> VerifyEmailChange(VerifyEmailChangeViewModel model)
    {
        var user = await settings.FindAsync(UserId);
        if (user?.PendingEmail is null)
        {
            return RedirectToAction(nameof(ChangeEmail));
        }

        model.PendingEmail = user.PendingEmail;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await settings.ConfirmEmailChangeAsync(UserId, model.Code);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData[TempDataKeys.StatusMessage] = result.Message;
        return User.IsInRole(AppRoles.Admin)
            ? RedirectToAction(nameof(HomeController.Index), "Home")
            : RedirectToAction(nameof(ProfileController.Index), "Profile");
    }

    [Authorize(Roles = AppRoles.Members)]
    [HttpGet("/profile/delete")]
    public IActionResult Delete() => View(new DeleteAccountViewModel());

    [Authorize(Roles = AppRoles.Members)]
    [HttpPost("/profile/delete"), EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> Delete(DeleteAccountViewModel model)
    {
        if (!string.Equals(model.ConfirmationText?.Trim(), "DELETE", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.ConfirmationText), "Type DELETE to confirm.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await settings.DeleteAccountAsync(UserId, model.CurrentPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error);
            }

            return View(model);
        }

        TempData[TempDataKeys.StatusMessage] = result.Message;
        return RedirectToAction(nameof(HomeController.Index), "Home");
    }
}
