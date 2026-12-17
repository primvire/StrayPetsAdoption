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

    [HttpGet]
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
            key => Url?.Action(nameof(Index), new { status = key }) ?? (key is null ? "/MyPets" : $"/MyPets?status={key}"),
            out var tabs);
        ViewData[StatusTabs.ViewDataKey] = tabs;
        return View(filtered);
    }

    /// <summary>
    /// The listing form. The feed's "List a stray" box sends what was typed and tagged there, which only fills in
    /// the form: nothing is saved until the rescuer adds a photo and submits.
    /// </summary>
    [HttpGet]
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

    [HttpPost, RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> Create(OwnerPetFormViewModel model)
    {
        if (PetManagementService.PhotoCountError(model.Photos.Count, existing: 0) is { } countError)
        {
            ModelState.AddModelError(nameof(model.Photos), countError);
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await pets.CreateAsync(RescuerId, model.ToDetails(), model.Photos, model.PrimaryPhotoIndex, model.FosterNeeded);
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

        return RedirectWithMessage("Listing submitted for admin approval. It will appear publicly once approved.");
    }

    [HttpGet]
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

    [HttpPost, RequestSizeLimit(MaxRequestBytes)]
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

        if (!ModelState.IsValid)
        {
            return View(WithPhotos(model, pet));
        }

        var result = await pets.UpdateAsync(id, RescuerId, model.ToDetails(), model.GetRowVersion(), model.FosterNeeded, model.Photos);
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

        var message = result.WasResubmitted
            ? "Listing updated and resubmitted for admin approval."
            : pet.IsPendingApproval
                ? "Listing updated. It will appear publicly once approved by an administrator."
                : model.Photos.Count > 0 ? "Listing and photos updated." : "Listing updated.";
        return RedirectWithMessage(message);
    }

    private static OwnerPetFormViewModel WithPhotos(OwnerPetFormViewModel model, Pet pet)
    {
        model.PetId = pet.Id;
        model.ExistingPhotos = pet.PhotosInGalleryOrder().ToList();
        model.ApprovalStatus = pet.ApprovalStatus;
        model.RejectionReason = pet.ListingRejectionReason;
        return model;
    }

    [HttpGet]
    public async Task<IActionResult> Photos(int id)
    {
        var pet = await pets.FindEditableAsync(id, RescuerId);
        return pet is null ? NotFound() : View(pet);
    }

    [HttpPost, RequestSizeLimit(MaxRequestBytes)]
    public async Task<IActionResult> AddPhoto(int id, IFormFile? photo, string? caption) => FinishPhoto(
        photo is null
            ? PhotoChangeResult.Failed("Choose a photo.")
            : await pets.AddPhotoAsync(id, RescuerId, photo, caption),
        id, "Photo added.");

    /// <param name="returnTo">"Edit" to go back to the Edit listing page rather than the Photos page.</param>
    [HttpPost]
    public async Task<IActionResult> RemovePhoto(int id, int photoId, string? returnTo = null) =>
        FinishPhoto(await pets.RemovePhotoAsync(id, RescuerId, photoId), id, "Photo deleted.", returnTo);

    [HttpPost]
    public async Task<IActionResult> SetPrimaryPhoto(int id, int photoId, string? returnTo = null) =>
        FinishPhoto(await pets.SetPrimaryPhotoAsync(id, RescuerId, photoId), id, "Main photo changed.", returnTo);

    [HttpPost]
    public async Task<IActionResult> SetPhotoCaption(int id, int photoId, string? caption) =>
        FinishPhoto(await pets.SetPhotoCaptionAsync(id, RescuerId, photoId, caption), id, "Caption saved.");

    [HttpPost]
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

    [HttpPost]
    public async Task<IActionResult> Resubmit(int id, string? returnTo = null)
    {
        if (!await pets.CanPublishAsync(RescuerId))
        {
            return RedirectToVerification();
        }

        if (!await pets.ResubmitForApprovalAsync(id, RescuerId))
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = "Listing resubmitted for admin approval.";
        return returnTo == "Details"
            ? RedirectToAction(nameof(PetsController.Details), "Pets", new { id })
            : RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Delete(int id)
    {
        var pet = await pets.FindEditableAsync(id, RescuerId);
        return pet is null ? NotFound() : View(pet);
    }

    [HttpPost, ActionName("Delete")]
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

    private RedirectToActionResult RedirectWithMessage(string message)
    {
        TempData[TempDataKeys.StatusMessage] = message;
        return RedirectToAction(nameof(Index));
    }
}
