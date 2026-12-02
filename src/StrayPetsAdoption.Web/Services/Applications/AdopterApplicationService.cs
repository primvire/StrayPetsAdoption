using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Applications;

public class AdopterApplicationService(ApplicationDbContext db) : IAdopterApplicationService
{
    public async Task<ApplyResult> CheckAsync(int petId, string adopterId) => await EvaluateAsync(
        await db.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId), adopterId);

    public async Task<ApplyResult> ApplyAsync(int petId, string adopterId, ApplicationDetails details)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var pet = await db.LockPetAsync(petId);
        var result = await EvaluateAsync(pet, adopterId);
        if (result != ApplyResult.Success)
        {
            return result;
        }

        db.AdoptionApplications.Add(new AdoptionApplication
        {
            PetId = petId,
            AdopterId = adopterId,
            Reason = details.Reason,
            LivingSituation = details.LivingSituation,
            OtherPets = details.OtherPets,
            ContactNumber = details.ContactNumber,
        });
        pet!.SyncStatusWithApplications(hasPendingApplications: true);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // The database's one-pending-application rule decided; the lock makes this a last line of defense.
            return ApplyResult.AlreadyPending;
        }

        await transaction.CommitAsync();
        return ApplyResult.Success;
    }

    public async Task<ApplicationChangeResult> WithdrawAsync(int applicationId, string adopterId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var target = await db.LockPetOfApplicationAsync(applicationId, a => a.AdopterId == adopterId);
        if (target is not var (pet, application))
        {
            return ApplicationChangeResult.NotFound;
        }

        if (!application.TryWithdraw())
        {
            return ApplicationChangeResult.NotPending;
        }

        await db.SaveChangesAsync();
        pet.SyncStatusWithApplications(await db.HasPendingApplicationsAsync(pet.Id));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ApplicationChangeResult.Success;
    }

    /// <summary>Includes applications for listings removed since, so the adopter keeps their history.</summary>
    public async Task<IReadOnlyList<AdoptionApplication>> ListAsync(string adopterId) => await db.AdoptionApplications
        .IncludingRemovedPets()
        .AsNoTracking()
        .Include(a => a.Pet!.Rescuer)
        .Where(a => a.AdopterId == adopterId)
        .OrderByDescending(a => a.CreatedAt)
        .ToListAsync();

    private async Task<ApplyResult> EvaluateAsync(Pet? pet, string adopterId)
    {
        if (pet is null || !await db.Pets.PubliclyVisible().AnyAsync(p => p.Id == pet.Id))
        {
            return ApplyResult.PetNotFound;
        }

        var adopter = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == adopterId);
        if (adopter is not { IsVerified: true, IsSuspended: false })
        {
            return ApplyResult.AdopterNotVerified;
        }

        if (pet.RescuerId == adopterId)
        {
            return ApplyResult.OwnPet;
        }

        if (pet.Status == PetStatus.Adopted)
        {
            return ApplyResult.PetAdopted;
        }

        // Rejected and Withdrawn applications do not block a new one.
        return await db.AdoptionApplications.AnyAsync(a =>
            a.PetId == pet.Id && a.AdopterId == adopterId && a.Status == ApplicationStatus.Pending)
            ? ApplyResult.AlreadyPending
            : ApplyResult.Success;
    }
}
