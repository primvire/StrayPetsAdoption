using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>Public gallery and pet details.</summary>
public class PetsController(IPetCatalogService catalog) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(PetSearchCriteria criteria)
    {
        var results = ModelState.IsValid ? await catalog.SearchAsync(criteria) : PagedResult<Pet>.Empty;
        return View(new PetBrowseViewModel(criteria, results));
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
            && pet.Status != PetStatus.Adopted
            && (userId is null || User.IsInRole(AppRoles.Adopter));

        return View(new PetDetailsViewModel(pet, isOwner, canApply));
    }
}
