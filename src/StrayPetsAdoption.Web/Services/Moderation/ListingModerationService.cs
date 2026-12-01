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
        var query = db.Pets.AsNoTracking().Include(p => p.Rescuer).AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = TextSearch.Contains(search);
            query = query.Where(p => EF.Functions.ILike(p.Name, text, TextSearch.Escape)
                || EF.Functions.ILike(p.Description, text, TextSearch.Escape)
                || EF.Functions.ILike(p.Rescuer!.Email!, text, TextSearch.Escape));
        }

        if (removedOnly)
        {
            query = query.Where(p => p.IsRemovedByAdmin);
        }

        return await query.OrderByDescending(p => p.Id).ToPagedResultAsync(pageNumber, PageSize);
    }

    public Task<Pet?> FindAsync(int petId) =>
        db.Pets.AsNoTracking().Include(p => p.Rescuer).SingleOrDefaultAsync(p => p.Id == petId);

    public async Task<ModerationResult> EditAsync(int petId, string adminId, ListingEdit edit, string reason)
    {
        string? removedPhoto = null;
        var result = await ChangeAsync(petId, adminId, reason, ModerationAction.ListingEdited, pet =>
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
        ChangeAsync(petId, adminId, reason, ModerationAction.ListingRemoved, pet => pet.TryRemove(reason));

    public Task<ModerationResult> RestoreAsync(int petId, string adminId, string reason) =>
        ChangeAsync(petId, adminId, reason, ModerationAction.ListingRestored, pet => pet.TryRestore());

    private async Task<ModerationResult> ChangeAsync(
        int petId, string adminId, string reason, ModerationAction action, Func<Pet, bool> change)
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

        db.ModerationLogs.Add(new ModerationLog
        {
            AdminId = adminId,
            Action = action,
            PetId = pet.Id,
            Reason = reason,
        });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return ModerationResult.Success;
    }
}
