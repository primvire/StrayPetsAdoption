using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.SavedPets;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>
/// The member's saved pets. Every change answers JSON to the page's script and redirects back for plain forms,
/// so the page works without JavaScript too. The member always comes from the sign-in, never the request.
/// </summary>
[Authorize(Roles = AppRoles.Members)]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public class SavedPetsController(ISavedPetService saved, IOptions<SiteOptions> site, TimeProvider timeProvider) : Controller
{
    private string UserId => User.GetUserId()!;

    private bool WantsJson => Request.Headers.Accept.Any(a => a?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);

    [HttpGet("/SavedPets")]
    public async Task<IActionResult> Index(string? search, SavedPetTag? tag, bool availableOnly, SavedSort sort = SavedSort.RecentlySaved, int pageNumber = 1)
    {
        var query = new SavedPetQuery(
            string.IsNullOrWhiteSpace(search) ? null : search.Trim()[..Math.Min(search.Trim().Length, 100)],
            tag is { } t && Enum.IsDefined(t) ? t : null,
            availableOnly,
            Enum.IsDefined(sort) ? sort : SavedSort.RecentlySaved,
            pageNumber);
        var page = await saved.ListAsync(UserId, query);
        var baseUrl = site.Value.BaseUrl.TrimEnd('/');
        return View(new SavedPetsViewModel(page, query, timeProvider.GetUtcNow(), SavedPetDisplay.SummaryText(page.OpenPets, baseUrl), baseUrl));
    }

    /// <summary>
    /// Read-only. POST too, because the page's checkboxes share one form with "Remove selected", so comparing
    /// works without JavaScript and without putting the form's antiforgery token in an address.
    /// </summary>
    [HttpGet("/SavedPets/Compare"), HttpPost("/SavedPets/Compare")]
    public async Task<IActionResult> Compare(int[] petIds)
    {
        var items = await saved.CompareAsync(UserId, petIds);
        if (items is null)
        {
            TempData[TempDataKeys.StatusMessage] = "Choose 2 or 3 of your saved pets to compare.";
            return RedirectToAction(nameof(Index));
        }

        return View(new SavedCompareViewModel(items));
    }

    /// <summary>Saves (save=true) or unsaves a pet: the desired state, so repeating a request is harmless.</summary>
    [HttpPost("/SavedPets/Set/{petId:int}"), EnableRateLimiting(AuthRateLimiting.SavesPolicyName)]
    public async Task<IActionResult> Set(int petId, bool save, string? returnUrl)
    {
        var result = await saved.SetAsync(UserId, petId, save);
        if (WantsJson)
        {
            return result.Succeeded
                ? Json(new { saved = result.Status == SaveStatus.Saved, count = result.Count })
                : StatusCode(result.Status == SaveStatus.NotFound ? 404 : 400, new { error = result.Error, count = result.Count });
        }

        TempData[TempDataKeys.StatusMessage] = result.Error ?? (save ? "Saved to your saved pets." : "Removed from your saved pets.");
        return BackTo(returnUrl);
    }

    [HttpPost("/SavedPets/Tag/{petId:int}"), EnableRateLimiting(AuthRateLimiting.SavesPolicyName)]
    public async Task<IActionResult> Tag(int petId, SavedPetTag tag, string? returnUrl) =>
        Finish(await saved.SetTagAsync(UserId, petId, tag), "Tag saved.", returnUrl);

    [HttpPost("/SavedPets/Note/{petId:int}"), EnableRateLimiting(AuthRateLimiting.SavesPolicyName)]
    public async Task<IActionResult> Note(int petId, string? note, string? returnUrl) =>
        Finish(await saved.SetNoteAsync(UserId, petId, note), "Note saved.", returnUrl);

    [HttpPost("/SavedPets/Remove"), EnableRateLimiting(AuthRateLimiting.SavesPolicyName)]
    public async Task<IActionResult> Remove([FromForm] int[] petIds, string? returnUrl) =>
        await RemovedAsync(await saved.RemoveAsync(UserId, petIds), returnUrl);

    [HttpPost("/SavedPets/ClearAdopted"), EnableRateLimiting(AuthRateLimiting.SavesPolicyName)]
    public async Task<IActionResult> ClearAdopted(string? returnUrl) =>
        await RemovedAsync(await saved.ClearAdoptedAsync(UserId), returnUrl);

    /// <summary>"Undo": the page sends back the saves it was told were removed.</summary>
    [HttpPost("/SavedPets/Restore"), EnableRateLimiting(AuthRateLimiting.SavesPolicyName)]
    public async Task<IActionResult> Restore([FromBody] SavedSnapshot[] snapshots)
    {
        var restored = await saved.RestoreAsync(UserId, snapshots ?? []);
        return Json(new { restored, count = await saved.CountAsync(UserId) });
    }

    private async Task<IActionResult> RemovedAsync(IReadOnlyList<SavedSnapshot> removed, string? returnUrl)
    {
        if (WantsJson)
        {
            return Json(new { removed, count = await saved.CountAsync(UserId) });
        }

        TempData[TempDataKeys.StatusMessage] = removed.Count switch
        {
            0 => "Nothing was removed.",
            1 => "Removed 1 pet from your saved pets.",
            var n => $"Removed {n} pets from your saved pets.",
        };
        return BackTo(returnUrl);
    }

    private IActionResult Finish(SaveResult result, string message, string? returnUrl)
    {
        if (WantsJson)
        {
            return result.Succeeded ? Json(new { ok = true }) : BadRequest(new { error = result.Error });
        }

        TempData[TempDataKeys.StatusMessage] = result.Error ?? message;
        return BackTo(returnUrl);
    }

    /// <summary>Only addresses on this site, so a crafted link cannot send the member elsewhere.</summary>
    private IActionResult BackTo(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
}
