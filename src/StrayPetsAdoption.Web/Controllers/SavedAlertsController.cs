using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Saved Browse search alerts for adopters, rescuers and shelters.</summary>
[Authorize(Roles = AppRoles.Members)]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public class SavedAlertsController(ISavedSearchAlertService alerts) : Controller
{
    private string UserId => User.GetUserId()!;

    [HttpGet("/saved-alerts")]
    public async Task<IActionResult> Index() => View(await alerts.ListAsync(UserId));

    [HttpPost("/saved-alerts/create")]
    public async Task<IActionResult> Create(PetSearchCriteria criteria)
    {
        var result = await alerts.CreateAsync(UserId, criteria);
        TempData[TempDataKeys.StatusMessage] = result.Status switch
        {
            SavedAlertCreateStatus.Created => "Search alert saved. We'll email you when matching pets are listed.",
            SavedAlertCreateStatus.Duplicate => "You already have an alert saved for this search.",
            SavedAlertCreateStatus.NoFilters => "Choose at least one search word or filter before saving an alert.",
            SavedAlertCreateStatus.InvalidLocation => PetSearchCriteria.LocationMismatch,
            SavedAlertCreateStatus.LimitReached => $"You can save up to {SavedSearchAlert.MaxPerUser} search alerts. Remove one to add another.",
            _ => "Search alert could not be saved.",
        };

        return RedirectToAction(nameof(PetsController.Index), "Pets", criteria.ToRouteValues(1));
    }

    [HttpPost("/saved-alerts/{id:int}/toggle")]
    public async Task<IActionResult> Toggle(int id, bool active)
    {
        if (!await alerts.SetActiveAsync(UserId, id, active))
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = active ? "Search alert resumed." : "Search alert paused.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/saved-alerts/{id:int}/delete")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await alerts.DeleteAsync(UserId, id))
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = "Search alert removed.";
        return RedirectToAction(nameof(Index));
    }
}
