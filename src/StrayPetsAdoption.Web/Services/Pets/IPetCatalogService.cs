using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>Read-only access to listings for visitors.</summary>
public interface IPetCatalogService
{
    /// <param name="viewerId">The signed-in member, for "My saved only"; null for visitors.</param>
    Task<PagedResult<Pet>> SearchAsync(PetSearchCriteria criteria, string? viewerId = null);

    /// <summary>The newest public listings still open for adoption, for the home page.</summary>
    Task<IReadOnlyList<Pet>> LatestAsync(int count);

    /// <summary>A rescuer's public listings still open for adoption, newest first, for their profile.</summary>
    Task<IReadOnlyList<Pet>> OpenByRescuerAsync(string rescuerId, int count);

    /// <summary>The newest public listings whose rescuer is looking for a foster home, for the feed's side rail.</summary>
    Task<IReadOnlyList<Pet>> NeedingFosterAsync(int count);

    /// <summary>Verified rescuers and shelters with the most public listings still open, for the feed's side rail.</summary>
    Task<IReadOnlyList<FeaturedRescuer>> FeaturedRescuersAsync(int count);

    /// <summary>Cities and municipalities with the most publicly visible open pets, for quick location chips.</summary>
    Task<IReadOnlyList<ActiveCityCount>> ActiveCitiesAsync(int maxCount = 8);

    /// <summary>The signed-in member's saved profile location, or null when incomplete.</summary>
    Task<ViewerLocation?> ViewerLocationAsync(string userId);

    /// <summary>Finds a publicly visible pet, or any pet owned by the viewer.</summary>
    Task<Pet?> FindAsync(int petId, string? viewerId);
}

/// <param name="OpenPets">Their public listings still open for adoption.</param>
public record FeaturedRescuer(ApplicationUser User, int OpenPets);

/// <summary>An active PSGC location with at least one publicly visible open pet.</summary>
public record ActiveCityCount(string Region, string Province, string CityOrMunicipality, int OpenPets);

/// <summary>A member's saved PSGC location for one-click "Near my city" filtering.</summary>
public record ViewerLocation(string Region, string Province, string CityOrMunicipality);
