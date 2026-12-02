using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Pets;

public class PetManagementService(ApplicationDbContext db, IPhotoStorage photos, IPhilippineAddressDirectory addresses)
    : IPetManagementService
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
        .Include(p => p.Photos)
        .SingleOrDefaultAsync(p => p.Id == petId && p.RescuerId == rescuerId && !p.IsArchived);

    public async Task<(string? Region, string? Province, string? CityOrMunicipality)> GetDefaultLocationAsync(string rescuerId) =>
        await db.UserProfiles
            .Where(p => p.UserId == rescuerId)
            .Select(p => new ValueTuple<string?, string?, string?>(p.Region, p.Province, p.CityOrMunicipality))
            .SingleOrDefaultAsync();

    public async Task<bool> CanPublishAsync(string rescuerId) =>
        await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == rescuerId)
            is { IsVerified: true, IsSuspended: false };

    public async Task<PetSaveResult> CreateAsync(string rescuerId, PetDetails details, IFormFile photo, bool fosterNeeded = false)
    {
        if (!await CanPublishAsync(rescuerId))
        {
            return PetSaveResult.Unverified;
        }

        if (PetLocation.Normalize(details, addresses) is not { } located)
        {
            return PetSaveResult.InvalidLocation;
        }

        details = located;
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
            AgeMonths = details.AgeMonths,
            Sex = details.Sex,
            Size = details.Size,
            HealthStatus = details.HealthStatus,
            Story = details.Story,
            Location = details.Location,
        };
        details.ApplyTo(pet);
        pet.SetFosterNeeded(fosterNeeded, hasPendingApplications: false);
        pet.AddPhoto(upload.Url!);
        db.Pets.Add(pet);
        await SaveOrDiscardPhotoAsync(upload.Url);

        return new PetSaveResult(pet.Id);
    }

    public async Task<PetSaveResult> UpdateAsync(
        int petId, string rescuerId, PetDetails details, byte[] rowVersion, bool fosterNeeded = false)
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

        if (PetLocation.Normalize(details, addresses) is not { } located)
        {
            return PetSaveResult.InvalidLocation;
        }

        located.ApplyTo(pet);
        pet.SetFosterNeeded(fosterNeeded, await db.HasPendingApplicationsAsync(pet.Id));

        // The save succeeds only if nobody changed the listing since the form was opened.
        db.Entry(pet).Property(p => p.RowVersion).OriginalValue = rowVersion;
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return PetSaveResult.Conflict;
        }

        return new PetSaveResult(pet.Id);
    }

    public async Task<PhotoChangeResult> AddPhotoAsync(int petId, string rescuerId, IFormFile file, string? caption)
    {
        var pet = await FindEditableAsync(petId, rescuerId);
        if (pet is null)
        {
            return PhotoChangeResult.NotFound;
        }

        if (!await CanPublishAsync(rescuerId))
        {
            return PhotoChangeResult.Unverified;
        }

        if (!pet.CanAddPhoto)
        {
            return PhotoChangeResult.Failed($"A listing can have at most {Pet.MaxPhotos} photos.");
        }

        var upload = await photos.SaveAsync(file, PhotoCategory.Pets);
        if (upload.Error is not null)
        {
            return PhotoChangeResult.Failed(upload.Error);
        }

        pet.AddPhoto(upload.Url!, caption);
        await SaveOrDiscardPhotoAsync(upload.Url);
        return PhotoChangeResult.Success;
    }

    public async Task<PhotoChangeResult> RemovePhotoAsync(int petId, string rescuerId, int photoId)
    {
        var pet = await FindEditableAsync(petId, rescuerId);
        if (pet is null || pet.Photos.All(p => p.Id != photoId))
        {
            return PhotoChangeResult.NotFound;
        }

        // Every listing keeps at least one photo; only an administrator can remove the last one.
        if (pet.Photos.Count == 1)
        {
            return PhotoChangeResult.Failed("A listing needs at least one photo. Add another before deleting this one.");
        }

        var url = pet.RemovePhoto(photoId);
        await db.SaveChangesAsync();
        photos.Delete(url);
        return PhotoChangeResult.Success;
    }

    public Task<PhotoChangeResult> SetPrimaryPhotoAsync(int petId, string rescuerId, int photoId) =>
        ChangePhotoAsync(petId, rescuerId, pet => pet.SetPrimaryPhoto(photoId));

    public Task<PhotoChangeResult> SetPhotoCaptionAsync(int petId, string rescuerId, int photoId, string? caption) =>
        ChangePhotoAsync(petId, rescuerId, pet => pet.SetPhotoCaption(photoId, caption));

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

        await db.Entry(pet).Collection(p => p.Photos).LoadAsync();
        var files = pet.Photos.Select(p => p.PhotoUrl).ToList();
        db.Pets.Remove(pet);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        files.ForEach(photos.Delete);
        return PetDeleteResult.Deleted;
    }

    private async Task<PhotoChangeResult> ChangePhotoAsync(int petId, string rescuerId, Func<Pet, bool> change)
    {
        var pet = await FindEditableAsync(petId, rescuerId);
        if (pet is null || !change(pet))
        {
            return PhotoChangeResult.NotFound;
        }

        await db.SaveChangesAsync();
        return PhotoChangeResult.Success;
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
