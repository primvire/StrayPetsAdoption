using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Moderation;

public class ListingModerationService(ApplicationDbContext db, IPhotoStorage photos) : IListingModerationService
{
    private const int PageSize = 25;

    public async Task<PagedResult<Pet>> SearchAsync(string? search, bool removedOnly, int pageNumber)
    {
        var query = db.Pets.IncludingRemovedPets().AsNoTracking().Include(p => p.Rescuer).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(p => p.Name.Contains(text)
                || p.Description.Contains(text)
                || p.Rescuer!.Email!.Contains(text));
        }

        if (removedOnly)
        {
            query = query.Where(p => p.IsRemovedByAdmin);
        }

        return await query.OrderByDescending(p => p.Id).ToPagedResultAsync(pageNumber, PageSize);
    }

    public Task<Pet?> FindAsync(int petId) =>
        db.Pets.IncludingRemovedPets().AsNoTracking().Include(p => p.Rescuer).SingleOrDefaultAsync(p => p.Id == petId);

    public async Task<ModerationResult> EditAsync(int petId, string adminId, ListingEdit edit, string reason)
    {
        string? removedPhoto = null;
        var result = await ChangeAsync(petId, adminId, reason, ModerationAction.ListingEdited, edit.RowVersion, pet =>
        {
            edit.Details.ApplyTo(pet);
            pet.SetModerationNote(edit.ModerationNote);
            if (edit.RemovePhoto)
            {
                removedPhoto = pet.PhotoUrl;
                pet.PhotoUrl = null;
            }

            return true;
        });

        if (result == ModerationResult.Success)
        {
            photos.Delete(removedPhoto);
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
        return ModerationResult.Success;
    }
}
