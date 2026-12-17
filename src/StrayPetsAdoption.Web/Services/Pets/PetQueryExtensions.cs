using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

public static class PetQueryExtensions
{
    /// <summary>
    /// The one definition of what the public may see. Listings of a suspended owner reappear on reinstatement.
    /// </summary>
    public static IQueryable<Pet> PubliclyVisible(this IQueryable<Pet> pets) =>
        pets.Where(p => !p.IsRemovedByAdmin
            && !p.IsArchived
            && p.ApprovalStatus == ListingApprovalStatus.Approved
            && !p.Rescuer!.IsSuspended);
}
