using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.SavedPets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public class ListingModerationService(
    ApplicationDbContext db,
    IPhotoStorage photos,
    IPhilippineAddressDirectory addresses,
    IAdoptionNotifier notifier,
    TimeProvider? clock = null,
    ISavedSearchAlertService? alerts = null)
    : IListingModerationService
{
    private const int PageSize = 25;

    public const string ApprovedLogReason = "Listing approved for public view.";

    public const string RejectedLogReason = "Listing not approved.";

    private DateTimeOffset Now => (clock ?? TimeProvider.System).GetUtcNow();

    public async Task<PagedResult<Pet>> ReviewQueueAsync(int pageNumber) => await db.Pets
        .IncludingRemovedPets()
        .AsNoTracking()
        .Include(p => p.Rescuer)
        .Include(p => p.Photos)
        .Where(p => p.ListingStatus == ListingStatus.PendingReview && !p.IsArchived && !p.IsRemovedByAdmin)
        .OrderBy(p => p.SubmittedForReviewAt) // oldest first: first come, first reviewed
        .ThenBy(p => p.Id)
        .ToPagedResultAsync(pageNumber, PageSize);

    public async Task<ModerationResult> ApproveAsync(int petId, string adminId)
    {
        var now = Now;
        var result = await ChangeAsync(
            petId, adminId, ApprovedLogReason, ModerationAction.ListingApproved, rowVersion: null,
            pet => !pet.IsArchived && !pet.IsRemovedByAdmin && pet.MissingForReview().Count == 0 && pet.TryApproveListing(adminId, now));

        if (result == ModerationResult.Success && alerts is not null)
        {
            try
            {
                await alerts.NotifyMatchingAsync(petId);
            }
            catch
            {
                // Email alerts must never undo an approval.
            }
        }

        return result;
    }

    public Task<ModerationResult> RejectAsync(int petId, string adminId, string? reason)
    {
        var now = Now;
        var cleaned = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        return ChangeAsync(
            petId, adminId, cleaned ?? RejectedLogReason, ModerationAction.ListingRejected, rowVersion: null,
            pet => !pet.IsArchived && pet.TryRejectListing(adminId, now, cleaned));
    }

    public async Task<PagedResult<Pet>> SearchAsync(string? search, bool removedOnly, int pageNumber)
    {
        var query = db.Pets.IncludingRemovedPets().AsNoTracking().Include(p => p.Rescuer).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(p => p.Name.Contains(text)
                || p.Story.Contains(text)
                || p.Rescuer!.Email!.Contains(text));
        }

        if (removedOnly)
        {
            query = query.Where(p => p.IsRemovedByAdmin);
        }

        return await query.OrderByDescending(p => p.Id).ToPagedResultAsync(pageNumber, PageSize);
    }

    public Task<Pet?> FindAsync(int petId) =>
        db.Pets.IncludingRemovedPets().AsNoTracking().Include(p => p.Rescuer).Include(p => p.Photos).SingleOrDefaultAsync(p => p.Id == petId);

    public async Task<ModerationResult> EditAsync(int petId, string adminId, ListingEdit edit, string reason)
    {
        if (PetLocation.Normalize(edit.Details, addresses) is not { } located)
        {
            return ModerationResult.InvalidLocation;
        }

        edit = edit with { Details = located };
        var removedPhotos = new List<string?>();
        var result = await ChangeAsync(petId, adminId, reason, ModerationAction.ListingEdited, edit.RowVersion, pet =>
        {
            edit.Details.ApplyTo(pet);
            pet.SetModerationNote(edit.ModerationNote);
            removedPhotos.AddRange(edit.RemovePhotoIds.Distinct().Select(pet.RemovePhoto).Where(url => url is not null));
            return true;
        });

        // Files go only once the change is saved.
        if (result == ModerationResult.Success)
        {
            removedPhotos.ForEach(photos.Delete);
        }

        return result;
    }

    public Task<ModerationResult> RemoveAsync(int petId, string adminId, string reason) =>
        ChangeAsync(petId, adminId, reason, ModerationAction.ListingRemoved, rowVersion: null, pet => pet.TryRemove(reason));

    public Task<ModerationResult> RestoreAsync(int petId, string adminId, string reason) =>
        ChangeAsync(petId, adminId, reason, ModerationAction.ListingRestored, rowVersion: null, pet => pet.TryRestore());

    private async Task<ModerationResult> ChangeAsync(
        int petId, string adminId, string reason, ModerationAction action, byte[]? rowVersion, Func<Pet, bool> change)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var pet = await db.LockPetAsync(petId);
        if (pet is null)
        {
            return ModerationResult.NotFound;
        }

        await db.Entry(pet).Collection(p => p.Photos).LoadAsync();

        if (!change(pet))
        {
            return ModerationResult.NotAllowed;
        }

        // An edit form carries the version it was opened with; a newer change wins over a stale form.
        if (rowVersion is not null)
        {
            db.Entry(pet).Property(p => p.RowVersion).OriginalValue = rowVersion;
        }

        db.ModerationLogs.Add(new ModerationLog
        {
            AdminId = adminId,
            Action = action,
            PetId = pet.Id,
            Reason = reason,
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ModerationResult.Conflict;
        }

        await transaction.CommitAsync();
        await notifier.ListingModeratedAsync(pet.Id, action, reason, pet.ModerationNote);
        return ModerationResult.Success;
    }
}
