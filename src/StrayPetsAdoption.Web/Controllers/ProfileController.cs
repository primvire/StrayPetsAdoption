using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Verification;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>The member's own profile, verification status and document submissions.</summary>
[Authorize(Roles = AppRoles.Members)]
public class ProfileController(IVerificationSubmissionService verification) : Controller
{
    // Above the 10 MB document limit, so a slightly large file gets a message instead of a dropped request.
    private const int MaxRequestBytes = 15 * 1024 * 1024;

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

    private SubmissionResult InvalidForm() =>
        new(ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage);

    private RedirectToActionResult Finish(SubmissionResult result, string successMessage)
    {
        TempData[TempDataKeys.StatusMessage] = result.Error ?? successMessage;
        return RedirectToAction(nameof(Index));
    }
}
