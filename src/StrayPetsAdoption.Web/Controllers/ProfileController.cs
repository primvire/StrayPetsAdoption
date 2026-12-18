using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.Services.Verification;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>
/// The member's own profile, verification status and document submissions, plus every member's public page.
/// Members edit only their own profile: the account always comes from the sign-in, never from the request.
/// </summary>
[Authorize(Roles = AppRoles.Members)]
public class ProfileController(
    IVerificationSubmissionService verification,
    IUserProfileService profiles,
    Services.Addresses.IPostalCodeHintService? postalCodes = null) : Controller
{
    // Above the 10 MB document limit, so a slightly large file gets a message instead of a dropped request.
    private const int MaxRequestBytes = 15 * 1024 * 1024;

    public const string IsOwnProfileKey = "IsOwnProfile";

    // Above the 5 MB photo limit, for the same reason.
    private const int MaxAvatarRequestBytes = 10 * 1024 * 1024;

    private string UserId => User.GetUserId()!;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await verification.FindAsync(UserId);
        return user is null
            ? NotFound()
            : View(new ProfileViewModel(user, new ShelterFormViewModel { ShelterName = user.ShelterName ?? string.Empty }));
    }

    [HttpPost, RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> SubmitValidId(ValidIdFormViewModel form) => Finish(
        ModelState.IsValid
            ? await verification.SubmitValidIdAsync(UserId, form.ValidId!)
            : InvalidForm(),
        "Your ID was submitted for review.");

    [HttpPost, RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> SubmitShelter(ShelterFormViewModel form) => Finish(
        ModelState.IsValid
            ? await verification.SubmitShelterAsync(UserId, form.ShelterName.Trim(), form.ShelterCertificate!)
            : InvalidForm(),
        "Your shelter documents were submitted for review.");

    [HttpGet]
    public async Task<IActionResult> Edit()
    {
        if (await profiles.FindForEditAsync(UserId) is not var (user, profile))
        {
            return NotFound();
        }

        var model = ProfileEditViewModel.From(user, profile);
        if (postalCodes is not null)
        {
            model.ApplyPostalCodeHint(postalCodes); // only an empty ZIP code; the member sees it before saving
        }

        return View(model);
    }

    [HttpPost, RequestSizeLimit(MaxAvatarRequestBytes)]
    public async Task<IActionResult> Edit(ProfileEditViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await profiles.UpdateAsync(UserId, model.ToDetails(), model.Avatar, model.RemoveAvatar);
            if (result.Succeeded)
            {
                TempData[TempDataKeys.StatusMessage] = "Your profile was saved.";
                return RedirectToAction(nameof(Edit));
            }

            ModelState.AddModelError(string.Empty, result.Error!);
        }

        // Shown again with what the member typed; display-only values come from the database.
        if (await profiles.FindForEditAsync(UserId) is not var (user, profile))
        {
            return NotFound();
        }

        model.ShowDisplayValues(user, profile);
        return View(model);
    }

    /// <summary>Public page; unknown, unconfirmed, suspended and administrator accounts are 404s.</summary>
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> Details(string id)
    {
        var profile = await profiles.FindPublicAsync(id);
        if (profile is null)
        {
            return NotFound();
        }

        // The navbar's name link lands here; the owner gets the way on to their settings.
        ViewData[IsOwnProfileKey] = User.GetUserId() == id;
        return View(profile);
    }

    private SubmissionResult InvalidForm() =>
        new(ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage);

    private RedirectToActionResult Finish(SubmissionResult result, string successMessage)
    {
        TempData[TempDataKeys.StatusMessage] = result.Error ?? successMessage;
        return RedirectToAction(nameof(Index));
    }
}
