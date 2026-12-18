using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

public static class PetQueryExtensions
{
    /// <summary>
    /// The one definition of what the public may see: approved by an administrator, not removed or archived, and
    /// from an owner in good standing. Listings of a suspended owner reappear on reinstatement.
    /// </summary>
    public static IQueryable<Pet> PubliclyVisible(this IQueryable<Pet> pets) =>
        pets.Where(p => p.ListingStatus == ListingStatus.Approved && !p.IsRemovedByAdmin && !p.IsArchived && !p.Rescuer!.IsSuspended);

    /// <summary>The same rule as <see cref="PubliclyVisible"/> for a loaded pet; its rescuer must be loaded.</summary>
    public static bool IsPubliclyVisible(this Pet pet) =>
        pet.IsPosted && !pet.IsRemovedByAdmin && !pet.IsArchived && pet.Rescuer is { IsSuspended: false };
}
