using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Pets;

public static class PetQueryExtensions
{
    /// <summary>
    /// The one definition of what the public may see. Listings of a suspended owner reappear on reinstatement.
    /// </summary>
    public static IQueryable<Pet> PubliclyVisible(this IQueryable<Pet> pets) =>
        pets.Where(p => !p.IsRemovedByAdmin && !p.IsArchived && !p.Rescuer!.IsSuspended);
}
