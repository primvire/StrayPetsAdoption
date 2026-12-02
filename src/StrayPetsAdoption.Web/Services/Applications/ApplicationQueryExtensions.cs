using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Applications;

internal static class ApplicationQueryExtensions
{
    /// <summary>Locks the pet first and only then reads the application, so its status cannot be stale.</summary>
    public static async Task<(Pet Pet, AdoptionApplication Application)?> LockPetOfApplicationAsync(
        this ApplicationDbContext db, int applicationId, Expression<Func<AdoptionApplication, bool>> isAllowed)
    {
        var petId = await db.AdoptionApplications
            .IncludingRemovedPets()
            .Where(a => a.Id == applicationId)
            .Where(isAllowed)
            .Select(a => (int?)a.PetId)
            .SingleOrDefaultAsync();
        if (petId is null || await db.LockPetAsync(petId.Value) is not { } pet)
        {
            return null;
        }

        return (pet, await db.AdoptionApplications.SingleAsync(a => a.Id == applicationId));
    }

    public static Task<bool> HasPendingApplicationsAsync(this ApplicationDbContext db, int petId) =>
        db.AdoptionApplications.AnyAsync(a => a.PetId == petId && a.Status == ApplicationStatus.Pending);
}
