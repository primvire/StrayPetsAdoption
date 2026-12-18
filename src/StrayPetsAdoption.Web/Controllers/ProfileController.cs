using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Moderation;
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
    IAccountReportService? reports = null,
    IUserReviewService? reviews = null,
    Services.Addresses.IPostalCodeHintService? postalCodes = null) : Controller
{
    // Above the 10 MB document limit, so a slightly large file gets a message instead of a dropped request.
    private const int MaxRequestBytes = 15 * 1024 * 1024;

    // An ID and the photo of the member holding it, 10 MB each.
    public const int MaxIdRequestBytes = 25 * 1024 * 1024;

    public const string IsOwnProfileKey = "IsOwnProfile";

    public const string CanReportProfileKey = "CanReportProfile";

    public const string HasReportedProfileKey = "HasReportedProfile";

    public const string ProfileReviewsKey = "ProfileReviews";

    // Above the 5 MB photo limit, for the same reason.
    private const int MaxAvatarRequestBytes = 10 * 1024 * 1024;

    private string UserId => User.GetUserId()!;

    [HttpGet("/profile")]
    public async Task<IActionResult> Index()
    {
        var user = await verification.FindAsync(UserId);
        return user is null
            ? NotFound()
            : View(new ProfileViewModel(user, new ShelterFormViewModel { ShelterName = user.ShelterName ?? string.Empty }));
    }

    [HttpPost("/profile/submit-id"), RequestSizeLimit(MaxIdRequestBytes)]
    public async Task<IActionResult> SubmitValidId(ValidIdFormViewModel form) => Finish(
        ModelState.IsValid
            ? await verification.SubmitValidIdAsync(UserId, form.ValidId!, form.IdSelfie!)
            : InvalidForm(),
        "Your ID was submitted for review.");

    /// <summary>
    /// The signed-in member's own ID, photo holding it, or certificate. The account comes from the sign-in, so a
    /// member can never open someone else's; the response is never cached.
    /// </summary>
    [HttpGet("/profile/verification-document/{type}")]
    public async Task<IActionResult> VerificationDocument(VerificationDocumentType type)
    {
        if (!ModelState.IsValid || await verification.OpenOwnDocumentAsync(UserId, type) is not { } document)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(document.Content, document.ContentType);
    }

    [HttpPost("/profile/submit-shelter"), RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> SubmitShelter(ShelterFormViewModel form) => Finish(
        ModelState.IsValid
            ? await verification.SubmitShelterAsync(UserId, form.ShelterName.Trim(), form.ShelterCertificate!)
            : InvalidForm(),
        "Your shelter documents were submitted for review.");

    [HttpGet("/profile/edit")]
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

    [HttpPost("/profile/edit"), RequestSizeLimit(MaxAvatarRequestBytes)]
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
    [HttpGet("/profile/{id}"), AllowAnonymous]
    public async Task<IActionResult> Details(string id)
    {
        var profile = await profiles.FindPublicAsync(id);
        if (profile is null)
        {
            return NotFound();
        }

        // The navbar's name link lands here; the owner gets the way on to their settings.
        var viewerId = User.GetUserId();
        var isOwn = viewerId == id;
        var canReport = viewerId is not null && !isOwn && !User.IsInRole(AppRoles.Admin);
        ViewData[IsOwnProfileKey] = isOwn;
        ViewData[CanReportProfileKey] = canReport;
        ViewData[HasReportedProfileKey] = canReport && reports is not null
            && await reports.HasOpenReportAsync(viewerId!, id);
        ViewData[ProfileReviewsKey] = reviews is null
            ? UserReviewSummary.Empty
            : await reviews.ListForUserAsync(id, viewerId);
        return View(profile);
    }

    [HttpPost("/profile/{id}/reviews"), EnableRateLimiting(AuthRateLimiting.ChatPolicyName)]
    public async Task<IActionResult> Review(string id, UserReviewFormViewModel form)
    {
        if (reviews is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            TempData[TempDataKeys.StatusMessage] = InvalidForm().Error;
            return Redirect($"{Url.Action(nameof(Details), new { id })}#reviews");
        }

        var result = await reviews.SubmitOrUpdateAsync(UserId, id, form.Rating, form.Comment);
        if (result.Status == UserReviewActionStatus.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result.Status == UserReviewActionStatus.Succeeded
            ? (result.Updated ? "Your review was updated." : "Thank you! Your review has been posted.")
            : result.Error ?? "Your review could not be posted.";
        return Redirect($"{Url.Action(nameof(Details), new { id })}#reviews");
    }

    [HttpPost("/profile/{id}/reviews/{reviewId:int}/delete"), Authorize]
    public async Task<IActionResult> DeleteReview(string id, int reviewId)
    {
        if (reviews is null || !await reviews.DeleteAsync(reviewId, UserId, User.IsInRole(AppRoles.Admin)))
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = "Review removed.";
        return Redirect($"{Url.Action(nameof(Details), new { id })}#reviews");
    }

    [HttpPost("/profile/report/{id}"), EnableRateLimiting(AuthRateLimiting.ChatPolicyName)]
    public async Task<IActionResult> Report(string id, AccountReportFormViewModel form)
    {
        if (reports is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            TempData[TempDataKeys.StatusMessage] = InvalidForm().Error;
            return RedirectToAction(nameof(Details), new { id });
        }

        var result = await reports.SubmitAsync(UserId, id, form.Reason!.Value, form.Details);
        if (result.Status == AccountReportActionStatus.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result.Status == AccountReportActionStatus.Succeeded
            ? "Thank you. Your report has been submitted and our administrators have been notified."
            : result.Error ?? "Your report could not be submitted.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private SubmissionResult InvalidForm() =>
        new(ModelState.Values.SelectMany(v => v.Errors).First().ErrorMessage);

    private RedirectToActionResult Finish(SubmissionResult result, string successMessage)
    {
        TempData[TempDataKeys.StatusMessage] = result.Error ?? successMessage;
        return RedirectToAction(nameof(Index));
    }
}
