using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Pets;

public class PetManagementService(ApplicationDbContext db, IPhotoStorage photos) : IPetManagementService
{
    // Owners keep seeing listings an administrator removed, with the moderator's note.
    public async Task<IReadOnlyList<Pet>> ListAsync(string rescuerId) => await db.Pets
        .IncludingRemovedPets()
        .AsNoTracking()
        .Where(p => p.RescuerId == rescuerId)
        .OrderBy(p => p.IsArchived)
        .ThenByDescending(p => p.CreatedAt)
        .ToListAsync();

    public Task<Pet?> FindEditableAsync(int petId, string rescuerId) => db.Pets
        .IncludingRemovedPets()
        .SingleOrDefaultAsync(p => p.Id == petId && p.RescuerId == rescuerId && !p.IsArchived);

    public async Task<bool> CanPublishAsync(string rescuerId) =>
        await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == rescuerId)
            is { IsVerified: true, IsSuspended: false };

    public async Task<PetSaveResult> CreateAsync(string rescuerId, PetDetails details, IFormFile photo)
    {
        if (!await CanPublishAsync(rescuerId))
        {
            return PetSaveResult.Unverified;
        }

        var upload = await photos.SaveAsync(photo, PhotoCategory.Pets);
        if (upload.Error is not null)
        {
            return PetSaveResult.InvalidPhoto(upload.Error);
        }

        var pet = new Pet
        {
            RescuerId = rescuerId,
            Name = details.Name,
            Species = details.Species,
            Breed = details.Breed,
            AgeMonths = details.AgeMonths,
            Sex = details.Sex,
            Size = details.Size,
            HealthStatus = details.HealthStatus,
            Description = details.Description,
            Location = details.Location,
            PhotoUrl = upload.Url,
        };
        db.Pets.Add(pet);
        await SaveOrDiscardPhotoAsync(upload.Url);

        return new PetSaveResult(pet.Id);
    }

    public async Task<PetSaveResult> UpdateAsync(
        int petId, string rescuerId, PetDetails details, IFormFile? photo, byte[] rowVersion)
    {
        var pet = await FindEditableAsync(petId, rescuerId);
        if (pet is null)
        {
            return PetSaveResult.NotFound;
        }

        if (!await CanPublishAsync(rescuerId))
        {
            return PetSaveResult.Unverified;
        }

        string? newUrl = null;
        if (photo is not null)
        {
            var upload = await photos.SaveAsync(photo, PhotoCategory.Pets);
            if (upload.Error is not null)
            {
                return PetSaveResult.InvalidPhoto(upload.Error);
            }

            newUrl = upload.Url;
        }

        var previousUrl = pet.PhotoUrl;
        details.ApplyTo(pet);
        pet.PhotoUrl = newUrl ?? previousUrl;

        // The save succeeds only if nobody changed the listing since the form was opened.
        db.Entry(pet).Property(p => p.RowVersion).OriginalValue = rowVersion;
        try
        {
            await SaveOrDiscardPhotoAsync(newUrl);
        }
        catch (DbUpdateConcurrencyException)
        {
            return PetSaveResult.Conflict;
        }

        if (newUrl is not null)
        {
            photos.Delete(previousUrl);
        }

        return new PetSaveResult(pet.Id);
    }

    public async Task<PetDeleteResult> DeleteAsync(int petId, string rescuerId)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        // Locked, so no application can arrive between the checks and the delete.
        var pet = await db.LockPetAsync(petId);
        if (pet is null || pet.RescuerId != rescuerId || pet.IsArchived)
        {
            return PetDeleteResult.NotFound;
        }

        var applications = db.AdoptionApplications.Where(a => a.PetId == petId);
        if (await applications.AnyAsync(a => a.Status == ApplicationStatus.Pending))
        {
            return PetDeleteResult.HasPendingApplications;
        }

        // Application history and moderation records must survive, so those listings are archived instead.
        if (pet.IsRemovedByAdmin
            || await applications.AnyAsync()
            || await db.ModerationLogs.AnyAsync(l => l.PetId == petId))
        {
            pet.Archive();
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return PetDeleteResult.Archived;
        }

        db.Pets.Remove(pet);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        photos.Delete(pet.PhotoUrl);
        return PetDeleteResult.Deleted;
    }

    private async Task SaveOrDiscardPhotoAsync(string? newPhotoUrl)
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch
        {
            photos.Delete(newPhotoUrl);
            throw;
        }
    }
}
