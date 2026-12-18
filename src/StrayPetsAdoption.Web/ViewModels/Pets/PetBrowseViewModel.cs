using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

public record PetBrowseViewModel(
    PetSearchCriteria Criteria,
    PagedResult<Pet> Results,
    SavedPets.HeartContext Hearts,
    IReadOnlyList<ActiveCityCount>? ActiveCities = null,
    ViewerLocation? ViewerLocation = null,
    IReadOnlyList<RescueAlert>? RescueAlerts = null);
