using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>Read-only access to listings for visitors.</summary>
public interface IPetCatalogService
{
    Task<PagedResult<Pet>> SearchAsync(PetSearchCriteria criteria);

    /// <summary>Finds a publicly visible pet, or any pet owned by the viewer.</summary>
    Task<Pet?> FindAsync(int petId, string? viewerId);
}
