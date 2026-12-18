using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Dashboards;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.Common;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Listing management for the signed-in rescuer or shelter.</summary>
[Authorize(Roles = AppRoles.PetManagers)]
public class MyPetsController(IPetManagementService pets, IDashboardService dashboards, ISavedPetService saved) : Controller
{
    // Room for a full set of photos at the 5 MB limit each, plus the form, so an oversized photo gets a form error
    // instead of a dropped request.
    private const int MaxRequestBytes = (Pet.MaxPhotos * 5 + 5) * 1024 * 1024;

    public const string SaveCountsKey = "SaveCounts";

    private string RescuerId => User.GetUserId()!;

    [HttpGet("/my-pets")]
    public async Task<IActionResult> Index(string? status = null)
    {
        ViewData[nameof(RescuerSummary)] = await dashboards.ForRescuerAsync(RescuerId);
        ViewData[nameof(RescuerSaveInsights)] = await saved.RescuerInsightsAsync(RescuerId);
        var all = await pets.ListAsync(RescuerId);
        ViewData[SaveCountsKey] = await saved.SaveCountsAsync(all.Select(p => p.Id));
        var filtered = StatusTabs.Filter(
            all,
            status,
            StatusTabs.PetGroups,
            key => Url?.Action(nameof(Index), new { status = key }) ?? (key is null ? "/my-pets" : $"/my-pets?status={key}"),
            out var tabs);
        ViewData[StatusTabs.ViewDataKey] = tabs;
        return View(filtered);
    }

    /// <summary>
    /// The listing form. The feed's "List a stray" box sends what was typed and tagged there, which only fills in
    /// the form: nothing is saved until the rescuer adds a photo and submits.
    /// </summary>
    [HttpGet("/my-pets/new")]
    public async Task<IActionResult> Create(string? story, PetSpecies? species, bool urgent = false, bool vaccinated = false)
    {
        if (!await pets.CanPublishAsync(RescuerId))
        {
            return RedirectToVerification();
        }

        // Starts with the location saved on the rescuer's profile.
        var (region, province, city) = await pets.GetDefaultLocationAsync(RescuerId);
        ModelState.Clear(); // the composer's values are suggestions, not a submitted form to validate
        return View(new OwnerPetFormViewModel
        {
            Region = region ?? string.Empty,
            Province = province ?? string.Empty,
            CityOrMunicipality = city ?? string.Empty,
            Story = story?.Trim() ?? string.Empty,
            Species = species,
            FosterNeeded = urgent,
            VaccinationStatus = vaccinated ? VaccinationStatus.UpToDate : VaccinationStatus.Unknown,
        });
    }

    [HttpPost("/my-pets/new"), RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Create(OwnerPetFormViewModel model)
    {
        var mode = model.SaveMode(isNew: true);
        var isDraft = mode == ListingSaveMode.Draft;

        // A draft may wait for its photos; a listing sent for review needs at least one.
        if (PetManagementService.PhotoCountError(model.Photos.Count, existing: 0) is { } countError && !(isDraft && model.Photos.Count == 0))
        {
            ModelState.AddModelError(nameof(model.Photos), countError);
        }

        model.ValidateListing(ModelState, isDraft);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await pets.CreateAsync(RescuerId, model.ToDetails(), model.Photos, model.PrimaryPhotoIndex, model.FosterNeeded, mode);
        if (result.IsUnverified)
        {
            return RedirectToVerification();
        }

        if (result.IsInvalidLocation)
        {
            ModelState.AddModelError(nameof(model.CityOrMunicipality), Services.Pets.PetLocation.Required);
            return View(model);
        }

        if (result.PhotoError is not null)
        {
            ModelState.AddModelError(nameof(model.Photos), result.PhotoError);
            return View(model);
        }

        return RedirectWithMessage(SavedMessage(result), DraftsTabIf(result.ListingStatus));
    }

    [HttpGet("/my-pets/{id:int}/edit")]
    public async Task<IActionResult> Edit(int id)
    {
        var pet = await pets.FindEditableAsync(id, RescuerId);
        if (pet is null)
        {
            return NotFound();
        }

        if (!await pets.CanPublishAsync(RescuerId))
        {
            return RedirectToVerification();
        }

        var model = new OwnerPetFormViewModel { FosterNeeded = pet.IsFosterNeeded };
        model.CopyFrom(pet);
        return View(WithPhotos(model, pet));
    }

    /// <summary>The save mode for an edit: approved listings keep their state whatever was posted.</summary>
    private static ListingSaveMode EditMode(OwnerPetFormViewModel model, Pet pet) =>
        pet.IsPosted ? ListingSaveMode.Keep : model.SaveMode(isNew: false);

    [HttpPost("/my-pets/{id:int}/edit"), RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Edit(int id, OwnerPetFormViewModel model)
    {
        if (await pets.FindEditableAsync(id, RescuerId) is not { } pet)
        {
            return NotFound();
        }

        if (PetManagementService.PhotoCountError(model.Photos.Count, pet.Photos.Count) is { } countError && model.Photos.Count > 0)
        {
            ModelState.AddModelError(nameof(model.Photos), countError);
        }

        var mode = EditMode(model, pet);
        var isDraft = mode == ListingSaveMode.Draft || (mode == ListingSaveMode.Keep && pet.ListingStatus == ListingStatus.Draft);
        if (mode == ListingSaveMode.Submit && pet.Photos.Count + model.Photos.Count == 0)
        {
            ModelState.AddModelError(nameof(model.Photos), "Choose at least one photo before sending the listing for review.");
        }

        model.ValidateListing(ModelState, isDraft);
        if (!ModelState.IsValid)
        {
            return View(WithPhotos(model, pet));
        }

        var result = await pets.UpdateAsync(id, RescuerId, model.ToDetails(), model.GetRowVersion(), model.FosterNeeded, model.Photos, mode);
        if (result.IsUnverified)
        {
            return RedirectToVerification();
        }

        if (result.IsInvalidLocation)
        {
            ModelState.AddModelError(nameof(model.CityOrMunicipality), Services.Pets.PetLocation.Required);
            return View(WithPhotos(model, pet));
        }

        if (result.PhotoError is not null)
        {
            ModelState.AddModelError(nameof(model.Photos), result.PhotoError);
            return View(WithPhotos(model, pet));
        }

        if (result.IsConflict)
        {
            // Reopen the form with the current values instead of overwriting the other change.
            TempData[TempDataKeys.StatusMessage] =
                "This listing changed after you opened it, so your changes were not saved. Review it and save again.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (result.PetId is null)
        {
            return NotFound();
        }

        return RedirectWithMessage(mode == ListingSaveMode.Keep && result.MissingForReview.Count == 0
            ? (model.Photos.Count > 0 ? "Listing and photos updated." : "Listing updated.")
            : SavedMessage(result), DraftsTabIf(result.ListingStatus));
    }

    /// <summary>A saved draft opens the Drafts tab, where it is listed with its actions.</summary>
    private static string? DraftsTabIf(ListingStatus? status) =>
        status == ListingStatus.Draft ? StatusTabs.DraftsKey : null;

    /// <summary>Sends a draft or rejected listing for an administrator's review.</summary>
    [HttpPost("/my-pets/{id:int}/submit")]
    public async Task<IActionResult> Submit(int id)
    {
        var (result, missing) = await pets.SubmitForReviewAsync(id, RescuerId);
        return result switch
        {
            PetSubmitResult.NotFound => NotFound(),
            PetSubmitResult.Unverified => RedirectToVerification(),
            PetSubmitResult.AlreadyPosted => RedirectWithMessage("This listing is already posted."),
            PetSubmitResult.Incomplete => RedirectWithMessage($"Before this listing can be sent for review, add {JoinMissing(missing)}.", StatusTabs.DraftsKey),
            _ => RedirectWithMessage(SubmittedMessage),
        };
    }

    public const string DraftSavedMessage = "Draft saved. Only you can see it until you send it for review.";

    public const string SubmittedMessage = "Listing sent for review. It will be posted publicly once an administrator approves it.";

    private static string SavedMessage(PetSaveResult result) =>
        result.MissingForReview.Count > 0
            ? $"Saved as a draft. Before it can be sent for review, add {JoinMissing(result.MissingForReview)}."
            : result.ListingStatus switch
            {
                ListingStatus.PendingReview => SubmittedMessage,
                ListingStatus.Draft => DraftSavedMessage,
                _ => "Listing updated.",
            };

    private static string JoinMissing(IReadOnlyList<string> missing) => missing.Count switch
    {
        0 => string.Empty,
        1 => missing[0],
        _ => $"{string.Join(", ", missing.Take(missing.Count - 1))} and {missing[^1]}",
    };

    private static OwnerPetFormViewModel WithPhotos(OwnerPetFormViewModel model, Pet pet)
    {
        model.PetId = pet.Id;
        model.ExistingPhotos = pet.PhotosInGalleryOrder().ToList();
        model.ListingStatus = pet.ListingStatus;
        model.RejectionReason = pet.RejectionReason;
        return model;
    }

    [HttpGet("/my-pets/{id:int}/photos")]
    public async Task<IActionResult> Photos(int id)
    {
        var pet = await pets.FindEditableAsync(id, RescuerId);
        return pet is null ? NotFound() : View(pet);
    }

    [HttpPost("/my-pets/{id:int}/photos/add"), RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> AddPhoto(int id, IFormFile? photo, string? caption) => FinishPhoto(
        photo is null
            ? PhotoChangeResult.Failed("Choose a photo.")
            : await pets.AddPhotoAsync(id, RescuerId, photo, caption),
        id, "Photo added.");

    /// <param name="returnTo">"Edit" to go back to the Edit listing page rather than the Photos page.</param>
    [HttpPost("/my-pets/{id:int}/photos/remove")]
    public async Task<IActionResult> RemovePhoto(int id, int photoId, string? returnTo = null) =>
        FinishPhoto(await pets.RemovePhotoAsync(id, RescuerId, photoId), id, "Photo deleted.", returnTo);

    [HttpPost("/my-pets/{id:int}/photos/primary")]
    public async Task<IActionResult> SetPrimaryPhoto(int id, int photoId, string? returnTo = null) =>
        FinishPhoto(await pets.SetPrimaryPhotoAsync(id, RescuerId, photoId), id, "Main photo changed.", returnTo);

    [HttpPost("/my-pets/{id:int}/photos/caption")]
    public async Task<IActionResult> SetPhotoCaption(int id, int photoId, string? caption) =>
        FinishPhoto(await pets.SetPhotoCaptionAsync(id, RescuerId, photoId, caption), id, "Caption saved.");

    [HttpPost("/my-pets/{id:int}/reunited")]
    public async Task<IActionResult> MarkReunited(int id, string? returnTo = null)
    {
        var result = await pets.MarkReunitedAsync(id, RescuerId);
        if (result == PetReuniteResult.NotFound)
        {
            return NotFound();
        }

        if (result == PetReuniteResult.Unverified)
        {
            return RedirectToVerification();
        }

        TempData[TempDataKeys.StatusMessage] = result == PetReuniteResult.Reunited
            ? "Pet marked as reunited with its owner."
            : "This listing is already closed.";
        return returnTo == "Details"
            ? RedirectToAction(nameof(PetsController.Details), "Pets", new { id })
            : RedirectToAction(nameof(Index));
    }

    [HttpGet("/my-pets/{id:int}/delete")]
    public async Task<IActionResult> Delete(int id)
    {
        var pet = await pets.FindEditableAsync(id, RescuerId);
        return pet is null ? NotFound() : View(pet);
    }

    [HttpPost("/my-pets/{id:int}/delete"), ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(int id) => await pets.DeleteAsync(id, RescuerId) switch
    {
        PetDeleteResult.Deleted => RedirectWithMessage("Listing deleted."),
        PetDeleteResult.Archived => RedirectWithMessage("Listing archived to preserve its history."),
        PetDeleteResult.HasPendingApplications => RedirectWithMessage(
            "This pet has pending applications. Resolve them before deleting the listing."),
        _ => NotFound(),
    };

    private IActionResult FinishPhoto(PhotoChangeResult result, int petId, string successMessage, string? returnTo = null)
    {
        if (result.IsNotFound)
        {
            return NotFound();
        }

        if (result.IsUnverified)
        {
            return RedirectToVerification();
        }

        TempData[TempDataKeys.StatusMessage] = result.Error ?? successMessage;
        return RedirectToAction(returnTo == nameof(Edit) ? nameof(Edit) : nameof(Photos), new { id = petId });
    }

    private RedirectToActionResult RedirectToVerification()
    {
        TempData[TempDataKeys.StatusMessage] = "Your account must be verified before you can create or edit listings.";
        return RedirectToAction(nameof(ProfileController.Index), "Profile");
    }

    private RedirectToActionResult RedirectWithMessage(string message, string? status = null)
    {
        TempData[TempDataKeys.StatusMessage] = message;
        return status is null ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Index), new { status });
    }
}
