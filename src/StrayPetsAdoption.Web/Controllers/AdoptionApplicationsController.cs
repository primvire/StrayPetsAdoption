using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewModels.Applications;
using StrayPetsAdoption.Web.ViewModels.Common;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Applying for pets and "My Applications" for the signed-in adopter.</summary>
[Authorize(Roles = AppRoles.Adopter)]
public class AdoptionApplicationsController(
    IAdopterApplicationService applications,
    IPetCatalogService catalog,
    Services.Addresses.IPostalCodeHintService? postalCodes = null) : Controller
{
    private string AdopterId => User.GetUserId()!;

    [HttpGet]
    public async Task<IActionResult> Index(string? status = null)
    {
        var all = await applications.ListAsync(AdopterId);
        var filtered = StatusTabs.Filter(
            all,
            status,
            StatusTabs.ApplicationGroups,
            key => Url?.Action(nameof(Index), new { status = key }) ?? (key is null ? "/AdoptionApplications" : $"/AdoptionApplications?status={key}"),
            out var tabs);
        ViewData[StatusTabs.ViewDataKey] = tabs;
        return View(filtered);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int petId)
    {
        var result = await applications.CheckAsync(petId, AdopterId);
        if (result != ApplyResult.Success)
        {
            return Refuse(result, petId);
        }

        var model = new ApplicationFormViewModel { PetId = petId };
        model.Prefill(await applications.GetPrefillAsync(AdopterId));
        if (postalCodes is not null)
        {
            model.ApplyPostalCodeHint(postalCodes); // only an empty ZIP code; the applicant sees it before submitting
        }
        return await FormAsync(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(ApplicationFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return await FormAsync(model);
        }

        var result = await applications.ApplyAsync(model.PetId, AdopterId, model.ToDetails());
        if (result == ApplyResult.InvalidAddress)
        {
            ModelState.AddModelError(nameof(model.Barangay), Services.Addresses.AddressMessages.Mismatch);
            return await FormAsync(model);
        }

        if (result == ApplyResult.InvalidPostalCode)
        {
            ModelState.AddModelError(nameof(model.PostalCode), Services.Addresses.PhilippineZipCode.Message);
            return await FormAsync(model);
        }

        if (result != ApplyResult.Success)
        {
            return Refuse(result, model.PetId);
        }

        TempData[TempDataKeys.StatusMessage] = "Your application was submitted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Withdraw(int id)
    {
        var result = await applications.WithdrawAsync(id, AdopterId);
        if (result == ApplicationChangeResult.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result == ApplicationChangeResult.Success
            ? "Your application was withdrawn."
            : "Only pending applications can be withdrawn.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> FormAsync(ApplicationFormViewModel model)
    {
        var pet = await catalog.FindAsync(model.PetId, viewerId: null);
        if (pet is null)
        {
            return NotFound();
        }

        model.PetName = pet.Name;
        return View(nameof(Create), model);
    }

    private IActionResult Refuse(ApplyResult result, int petId)
    {
        if (result == ApplyResult.PetNotFound)
        {
            return NotFound();
        }

        if (result == ApplyResult.AdopterNotVerified)
        {
            TempData[TempDataKeys.StatusMessage] = "Your ID must be approved before you can apply to adopt.";
            return RedirectToAction(nameof(ProfileController.Index), "Profile");
        }

        TempData[TempDataKeys.StatusMessage] = result switch
        {
            ApplyResult.OwnPet => "You cannot apply to adopt your own pet.",
            ApplyResult.PetAdopted => "This pet has already been adopted.",
            ApplyResult.PetReunited => "This pet went home to its owner and is no longer up for adoption.",
            _ => "You already have a pending application for this pet.",
        };
        return RedirectToAction(nameof(PetsController.Details), "Pets", new { id = petId });
    }
}
