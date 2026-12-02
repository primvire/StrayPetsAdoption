using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.SavedPets;

namespace StrayPetsAdoption.Web.ViewComponents;

/// <summary>A rescuer's open listings, with hearts, and how often adopters saved their pets, for the public profile.</summary>
public class RescuerPetsViewComponent(IPetCatalogService catalog, ISavedPetService saved) : ViewComponent
{
    private const int Count = 8;

    public async Task<IViewComponentResult> InvokeAsync(string rescuerId)
    {
        var pets = await catalog.OpenByRescuerAsync(rescuerId, Count);
        var hearts = await HeartContext.LoadAsync(saved, UserClaimsPrincipal, pets.Select(p => p.Id));
        return View(new RescuerPetsViewModel(rescuerId, pets, hearts, await saved.PublicSavesForRescuerAsync(rescuerId)));
    }
}
