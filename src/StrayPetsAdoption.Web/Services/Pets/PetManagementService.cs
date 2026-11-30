using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Pets;

public class PetManagementService(ApplicationDbContext db, IPhotoStorage photos) : IPetManagementService
{
    private const int ForeignKeyViolation = 547;

    public async Task<IReadOnlyList<Pet>> ListAsync(string rescuerId) => await db.Pets
        .AsNoTracking()
        .Where(p => p.RescuerId == rescuerId)
        .OrderBy(p => p.IsArchived)
        .ThenByDescending(p => p.CreatedAt)
        .ToListAsync();

    public Task<Pet?> FindEditableAsync(int petId, string rescuerId) => db.Pets
        .SingleOrDefaultAsync(p => p.Id == petId && p.RescuerId == rescuerId && !p.IsArchived);

    public async Task<PetSaveResult> CreateAsync(string rescuerId, PetDetails details, IFormFile photo)
    {
        var upload = await photos.SaveAsync(photo);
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

    public async Task<PetSaveResult> UpdateAsync(int petId, string rescuerId, PetDetails details, IFormFile? photo)
    {
        var pet = await FindEditableAsync(petId, rescuerId);
        if (pet is null)
        {
            return PetSaveResult.NotFound;
        }

        string? newUrl = null;
        if (photo is not null)
        {
            var upload = await photos.SaveAsync(photo);
            if (upload.Error is not null)
            {
                return PetSaveResult.InvalidPhoto(upload.Error);
            }

            newUrl = upload.Url;
        }

        var previousUrl = pet.PhotoUrl;
        pet.Name = details.Name;
        pet.Species = details.Species;
        pet.Breed = details.Breed;
        pet.AgeMonths = details.AgeMonths;
        pet.Sex = details.Sex;
        pet.Size = details.Size;
        pet.HealthStatus = details.HealthStatus;
        pet.Description = details.Description;
        pet.Location = details.Location;
        pet.PhotoUrl = newUrl ?? previousUrl;
        await SaveOrDiscardPhotoAsync(newUrl);

        if (newUrl is not null)
        {
            photos.Delete(previousUrl);
        }

        return new PetSaveResult(pet.Id);
    }

    public async Task<PetDeleteResult> DeleteAsync(int petId, string rescuerId)
    {
        var pet = await FindEditableAsync(petId, rescuerId);
        if (pet is null)
        {
            return PetDeleteResult.NotFound;
        }

        var applications = db.AdoptionApplications.Where(a => a.PetId == petId);
        if (await applications.AnyAsync(a => a.Status == ApplicationStatus.Pending))
        {
            return PetDeleteResult.HasPendingApplications;
        }

        // Application history and moderation records must survive, so those listings are archived instead.
        if (pet.IsRemovedByAdmin || await applications.AnyAsync())
        {
            pet.Archive();
            await db.SaveChangesAsync();
            return PetDeleteResult.Archived;
        }

        db.Pets.Remove(pet);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: ForeignKeyViolation })
        {
            // An application arrived between the check and the delete.
            return PetDeleteResult.HasPendingApplications;
        }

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
