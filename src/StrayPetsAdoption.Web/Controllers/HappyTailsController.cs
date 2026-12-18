using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.HappyTails;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.ViewModels.HappyTails;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>The public Happy Tails gallery and stories, and the adopter's page to share or edit theirs.</summary>
public class HappyTailsController(IHappyTailService stories, IOptions<SiteOptions> site, TimeProvider timeProvider) : Controller
{
    // Above the 5 MB photo limit, so a slightly large photo gets a message instead of a dropped request.
    private const int MaxRequestBytes = 10 * 1024 * 1024;

    private DateOnly Today => PhilippineTime.Today(timeProvider);

    [HttpGet("/happy-tails")]
    public async Task<IActionResult> Index(string? search, string? province, string? city, int pageNumber = 1)
    {
        var criteria = new HappyTailSearch(Trim(search, 100), Trim(province, 100), Trim(city, 100), pageNumber);
        return View(new HappyTailGalleryViewModel(await stories.SearchAsync(criteria), criteria, Today));
    }

    [HttpGet("/happy-tails/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var story = await stories.FindPublicAsync(id);
        if (story is null)
        {
            return NotFound();
        }

        // Absolute addresses from settings, never from the request's Host header.
        var baseUrl = site.Value.BaseUrl.TrimEnd('/');
        var image = story.AfterPhotoUrl ?? story.BeforePhotoUrl;
        return View(new HappyTailDetailsViewModel(
            story, Today, $"{baseUrl}{AdoptionNotifier.HappyTailPath(id)}", image is null ? null : baseUrl + image));
    }

    [HttpGet("/happy-tails/share/{applicationId:int}"), Authorize(Roles = AppRoles.Adopter)]
    public async Task<IActionResult> Share(int applicationId)
    {
        var draft = await stories.FindDraftAsync(applicationId, User.GetUserId()!);
        return draft is null ? NotFound() : View(HappyTailFormViewModel.For(draft, Today));
    }

    [HttpPost("/happy-tails/share/{applicationId:int}"), Authorize(Roles = AppRoles.Adopter), RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Share(int applicationId, HappyTailFormViewModel model)
    {
        var adopterId = User.GetUserId()!;
        if (ModelState.IsValid)
        {
            var result = await stories.SaveAsync(
                applicationId, adopterId, new HappyTailInput(model.Title, model.StoryBody, model.AdoptedDate!.Value), model.Photo);
            if (result.Succeeded)
            {
                TempData[TempDataKeys.StatusMessage] =
                    "Thank you! Your Happy Tail was sent to the administrators and will appear once it is approved.";
                return RedirectToAction("Index", "AdoptionApplications");
            }

            ModelState.AddModelError(string.Empty, result.Error!);
        }

        // Shown again with what the adopter typed; the rest comes from the database.
        var draft = await stories.FindDraftAsync(applicationId, adopterId);
        if (draft is null)
        {
            return NotFound();
        }

        model.ShowDisplayValues(draft, Today);
        return View(model);
    }

    private static string? Trim(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
