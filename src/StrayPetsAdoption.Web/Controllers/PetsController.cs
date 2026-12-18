using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.RescueAlerts;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.SavedPets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Public gallery and pet details.</summary>
public class PetsController(
    IPetCatalogService catalog,
    ISavedPetService saved,
    IPhilippineAddressDirectory addresses,
    IPetQuestionService? questions = null,
    IRescueAlertService? rescueAlerts = null) : Controller
{
    [HttpGet("/pets")]
    public async Task<IActionResult> Index(PetSearchCriteria criteria)
    {
        if (!Enum.IsDefined(criteria.Sort))
        {
            criteria.Sort = PetSortOrder.Newest;
        }

        ModelState.Remove(nameof(criteria.Sort));

        if (ModelState.IsValid && !criteria.NormalizeLocation(addresses))
        {
            ModelState.AddModelError(nameof(criteria.CityOrMunicipality), PetSearchCriteria.LocationMismatch);
        }

        var userId = User.GetUserId();
        var results = ModelState.IsValid ? await catalog.SearchAsync(criteria, userId) : PagedResult<Pet>.Empty;
        var activeCities = await catalog.ActiveCitiesAsync();
        var viewerLocation = userId is not null && !User.IsInRole(AppRoles.Admin)
            ? await catalog.ViewerLocationAsync(userId)
            : null;
        var activeAlerts = criteria.Status == PetStatus.NeedsFoster && rescueAlerts is not null
            ? await rescueAlerts.ListActiveAsync(12)
            : [];
        return View(new PetBrowseViewModel(
            criteria,
            results,
            await HeartContext.LoadAsync(saved, User, results.Items.Select(p => p.Id)),
            activeCities,
            viewerLocation,
            activeAlerts));
    }

    [HttpGet("/pets/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var userId = User.GetUserId();
        var pet = await catalog.FindAsync(id, userId);
        if (pet is null)
        {
            return NotFound();
        }

        // Anonymous visitors see the action too; it sends them to log in first.
        var isOwner = userId is not null && pet.RescuerId == userId;
        var canApply = !isOwner
            && pet.IsPosted
            && !pet.IsClosed
            && (userId is null || User.IsInRole(AppRoles.Adopter));

        var saveCounts = await saved.SaveCountsAsync([pet.Id]);
        var listingQuestions = questions is null ? [] : await questions.ListForPetAsync(pet.Id, userId);
        var viewer = userId is not null && questions is not null
            ? await questions.FindViewerAsync(userId)
            : null;
        return View(new PetDetailsViewModel(
            pet, isOwner, canApply, await HeartContext.LoadAsync(saved, User, [pet.Id]), saveCounts.GetValueOrDefault(pet.Id), listingQuestions, viewer));
    }

    [Authorize(Roles = AppRoles.Members)]
    [HttpPost("/pets/{id:int}/questions"), EnableRateLimiting(AuthRateLimiting.ChatPolicyName)]
    public async Task<IActionResult> AskQuestion(int id, string? question)
    {
        if (questions is null)
        {
            return NotFound();
        }

        var result = await questions.AskAsync(id, User.GetUserId()!, question);
        if (result.Status == QuestionActionStatus.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result.Status == QuestionActionStatus.Succeeded
            ? "Your question was posted and the rescuer has been notified."
            : result.Error ?? "Your question could not be posted.";
        return Redirect($"{Url.Action(nameof(Details), new { id })}#questions");
    }

    [Authorize(Roles = AppRoles.PetManagers)]
    [HttpPost("/pets/{id:int}/questions/{questionId:int}/answer"), EnableRateLimiting(AuthRateLimiting.ChatPolicyName)]
    public async Task<IActionResult> AnswerQuestion(int id, int questionId, string? answer)
    {
        if (questions is null)
        {
            return NotFound();
        }

        var result = await questions.AnswerAsync(id, questionId, User.GetUserId()!, answer);
        if (result.Status == QuestionActionStatus.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result.Status == QuestionActionStatus.Succeeded
            ? "Reply saved and the member was notified."
            : result.Error ?? "Reply could not be saved.";
        return Redirect($"{Url.Action(nameof(Details), new { id })}#questions");
    }

    [Authorize]
    [HttpPost("/pets/{id:int}/questions/{questionId:int}/delete")]
    public async Task<IActionResult> DeleteQuestion(int id, int questionId)
    {
        if (questions is null || !await questions.DeleteAsync(id, questionId, User.GetUserId()!, User.IsInRole(AppRoles.Admin)))
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = "Question removed.";
        return Redirect($"{Url.Action(nameof(Details), new { id })}#questions");
    }
}
