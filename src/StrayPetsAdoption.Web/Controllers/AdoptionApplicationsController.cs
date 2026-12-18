using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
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

    [HttpGet("/applications")]
    public async Task<IActionResult> Index(string? status = null)
    {
        var all = await applications.ListAsync(AdopterId);
        var filtered = StatusTabs.Filter(
            all,
            status,
            StatusTabs.ApplicationGroups,
            key => Url?.Action(nameof(Index), new { status = key }) ?? (key is null ? "/applications" : $"/applications?status={key}"),
            out var tabs);
        ViewData[StatusTabs.ViewDataKey] = tabs;
        return View(filtered);
    }

    [HttpGet("/applications/apply")]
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

    [HttpPost("/applications/apply")]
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

    [HttpGet("/applications/{id:int}/edit")]
    public async Task<IActionResult> Edit(int id)
    {
        var application = await applications.FindForEditAsync(id, AdopterId);
        if (application is null)
        {
            return NotFound();
        }

        if (application.Status != ApplicationStatus.Pending)
        {
            TempData[TempDataKeys.StatusMessage] = "Only pending applications can be edited.";
            return RedirectToAction(nameof(Index));
        }

        var model = new ApplicationFormViewModel();
        model.CopyFrom(application);
        if (postalCodes is not null)
        {
            model.ApplyPostalCodeHint(postalCodes); // as on apply: only an empty ZIP code, never the saved one
        }
        return View(model);
    }

    [HttpPost("/applications/{id:int}/edit")]
    public async Task<IActionResult> Edit(int id, ApplicationFormViewModel model)
    {
        var existing = await applications.FindForEditAsync(id, AdopterId);
        if (existing is null)
        {
            return NotFound();
        }

        if (existing.Status != ApplicationStatus.Pending)
        {
            TempData[TempDataKeys.StatusMessage] = "Only pending applications can be edited.";
            return RedirectToAction(nameof(Index));
        }

        model.ApplicationId = existing.Id;
        model.PetId = existing.PetId;
        model.PetName = existing.Pet?.Name ?? string.Empty;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await applications.UpdateAsync(id, AdopterId, model.ToDetails());
        if (result == ApplicationChangeResult.InvalidAddress)
        {
            ModelState.AddModelError(nameof(model.Barangay), Services.Addresses.AddressMessages.Mismatch);
            return View(model);
        }

        if (result == ApplicationChangeResult.InvalidPostalCode)
        {
            ModelState.AddModelError(nameof(model.PostalCode), Services.Addresses.PhilippineZipCode.Message);
            return View(model);
        }

        if (result == ApplicationChangeResult.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result == ApplicationChangeResult.Success
            ? "Your application was updated."
            : "Only pending applications can be edited.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/applications/{id:int}/withdraw")]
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
