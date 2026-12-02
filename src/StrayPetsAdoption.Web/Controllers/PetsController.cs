using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.SavedPets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Public gallery and pet details.</summary>
public class PetsController(IPetCatalogService catalog, ISavedPetService saved, IPhilippineAddressDirectory addresses) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(PetSearchCriteria criteria)
    {
        if (ModelState.IsValid && !criteria.NormalizeLocation(addresses))
        {
            ModelState.AddModelError(nameof(criteria.CityOrMunicipality), PetSearchCriteria.LocationMismatch);
        }

        var results = ModelState.IsValid ? await catalog.SearchAsync(criteria, User.GetUserId()) : PagedResult<Pet>.Empty;
        return View(new PetBrowseViewModel(criteria, results, await HeartContext.LoadAsync(saved, User, results.Items.Select(p => p.Id))));
    }

    [HttpGet]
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
            && !pet.IsClosed
            && (userId is null || User.IsInRole(AppRoles.Adopter));

        var saveCounts = await saved.SaveCountsAsync([pet.Id]);
        return View(new PetDetailsViewModel(
            pet, isOwner, canApply, await HeartContext.LoadAsync(saved, User, [pet.Id]), saveCounts.GetValueOrDefault(pet.Id)));
    }
}
