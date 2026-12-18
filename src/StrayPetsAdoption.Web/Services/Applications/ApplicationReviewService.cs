using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Notifications;

namespace StrayPetsAdoption.Web.Services.Applications;

public class ApplicationReviewService(ApplicationDbContext db, IAdoptionNotifier notifier, TimeProvider timeProvider)
    : IApplicationReviewService
{
    // Owners still review applications for a listing an administrator removed.
    public Task<Pet?> FindPetWithApplicationsAsync(int petId, string rescuerId) => db.Pets
        .IncludingRemovedPets()
        .AsNoTracking()
        .Include(p => p.Photos)
        .Include(p => p.Applications.OrderByDescending(a => a.CreatedAt))
        .ThenInclude(a => a.Adopter)
        .Include(p => p.Applications)
        .ThenInclude(a => a.Conversation)
        .SingleOrDefaultAsync(p => p.Id == petId && p.RescuerId == rescuerId);

    public async Task<ApplicationChangeResult> ApproveAsync(int applicationId, string rescuerId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var target = await db.LockPetOfApplicationAsync(applicationId, a => a.Pet!.RescuerId == rescuerId);
        if (target is not var (pet, application))
        {
            return ApplicationChangeResult.NotFound;
        }

        if (pet.IsRemovedByAdmin || pet.IsArchived || pet.Status == PetStatus.Reunited)
        {
            return ApplicationChangeResult.PetUnavailable;
        }

        // Adopted is final, so a pet must not go to an account that cannot act. Rejecting stays possible.
        if (await db.Users.AnyAsync(u => u.Id == application.AdopterId && u.IsSuspended))
        {
            return ApplicationChangeResult.AdopterSuspended;
        }

        if (!application.TryApprove())
        {
            return ApplicationChangeResult.NotPending;
        }

        var competing = await db.AdoptionApplications
            .Where(a => a.PetId == pet.Id && a.Id != applicationId && a.Status == ApplicationStatus.Pending)
            .ToListAsync();
        foreach (var other in competing)
        {
            other.TryReject();
        }

        var closedIds = competing.Select(a => a.Id).ToList();

        pet.MarkAdopted();

        // Reuse the pending-application chat if it was already opened; otherwise start one now.
        var existingConversation = await db.AdoptionConversations
            .SingleOrDefaultAsync(c => c.AdoptionApplicationId == application.Id);
        if (existingConversation is not null)
        {
            existingConversation.AddSystemMessage(AdoptionConversation.WelcomeText, timeProvider.GetUtcNow());
        }
        else
        {
            db.AdoptionConversations.Add(AdoptionConversation.StartFor(application, pet.RescuerId, timeProvider.GetUtcNow()));
        }
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // The database's one-approval-per-pet rule decided.
            return ApplicationChangeResult.NotPending;
        }

        await transaction.CommitAsync();

        // After the commit: the adoption stands even if an email cannot be sent.
        await notifier.ApprovedAsync(applicationId);
        foreach (var closedId in closedIds)
        {
            await notifier.RejectedAsync(closedId, adoptedByAnother: true);
        }
        return ApplicationChangeResult.Success;
    }

    public async Task<ApplicationChangeResult> RejectAsync(int applicationId, string rescuerId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var target = await db.LockPetOfApplicationAsync(applicationId, a => a.Pet!.RescuerId == rescuerId);
        if (target is not var (pet, application))
        {
            return ApplicationChangeResult.NotFound;
        }

        if (!application.TryReject())
        {
            return ApplicationChangeResult.NotPending;
        }

        await db.SaveChangesAsync();
        pet.SyncStatusWithApplications(await db.HasPendingApplicationsAsync(pet.Id));
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        // After the commit: the rejection stands even if the email cannot be sent.
        await notifier.RejectedAsync(applicationId, adoptedByAnother: false);
        return ApplicationChangeResult.Success;
    }
}
