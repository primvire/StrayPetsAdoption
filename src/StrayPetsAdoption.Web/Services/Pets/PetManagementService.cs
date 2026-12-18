using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Pets;

public class PetManagementService(
    ApplicationDbContext db,
    IPhotoStorage photos,
    IPhilippineAddressDirectory addresses,
    IAdoptionNotifier? notifier = null,
    TimeProvider? clock = null)
    : IPetManagementService
{
    private DateTimeOffset Now => (clock ?? TimeProvider.System).GetUtcNow();

    // Owners keep seeing listings an administrator removed, with the moderator's note.
    // Photos are loaded so drafts can say what they still need before review.
    public async Task<IReadOnlyList<Pet>> ListAsync(string rescuerId) => await db.Pets
        .IncludingRemovedPets()
        .AsNoTracking()
        .Include(p => p.Photos)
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

    public async Task<PetSaveResult> CreateAsync(
        string rescuerId, PetDetails details, IReadOnlyList<IFormFile> photoFiles, int primaryIndex = 0, bool fosterNeeded = false,
        ListingSaveMode mode = ListingSaveMode.Submit)
    {
        var isDraft = mode == ListingSaveMode.Draft;

        // A draft may be saved before any photo is chosen, but never with too many.
        if (PhotoCountError(photoFiles.Count, existing: 0) is { } countError && !(isDraft && photoFiles.Count == 0))
        {
            return PetSaveResult.InvalidPhoto(countError);
        }

        if (!await CanPublishAsync(rescuerId))
        {
            return PetSaveResult.Unverified;
        }

        if (Locate(details, allowEmpty: isDraft) is not { } located)
        {
            return PetSaveResult.InvalidLocation;
        }

        details = located;

        // The chosen main photo goes first, so it becomes primary; the rest keep the order they were picked in.
        var primary = primaryIndex >= 0 && primaryIndex < photoFiles.Count ? primaryIndex : 0;
        var ordered = photoFiles.Skip(primary).Take(1).Concat(photoFiles.Where((_, i) => i != primary)).ToList();
        var (urls, photoError) = await SaveAllAsync(ordered);
        if (photoError is not null)
        {
            return PetSaveResult.InvalidPhoto(photoError);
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
        foreach (var url in urls)
        {
            pet.AddPhoto(url);
        }

        // New listings are never public at once: they stay drafts or wait for an administrator's approval.
        // Saved-search alerts go out when the listing is approved.
        pet.StartAsDraft();
        var missing = mode == ListingSaveMode.Submit ? SubmitOrKeepDraft(pet) : [];

        db.Pets.Add(pet);
        await SaveOrDiscardPhotosAsync(urls);

        return new PetSaveResult(pet.Id) { MissingForReview = missing, ListingStatus = pet.ListingStatus };
    }

    public async Task<PetSaveResult> UpdateAsync(
        int petId, string rescuerId, PetDetails details, byte[] rowVersion, bool fosterNeeded = false,
        IReadOnlyList<IFormFile>? newPhotos = null, ListingSaveMode mode = ListingSaveMode.Keep)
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

        // An approved listing stays approved; only unpublished ones move between draft and review.
        if (pet.IsPosted)
        {
            mode = ListingSaveMode.Keep;
        }

        if (Locate(details, allowEmpty: mode == ListingSaveMode.Draft || (mode == ListingSaveMode.Keep && pet.ListingStatus == ListingStatus.Draft)) is not { } located)
        {
            return PetSaveResult.InvalidLocation;
        }

        List<string> addedUrls = [];
        if (newPhotos is { Count: > 0 })
        {
            if (PhotoCountError(newPhotos.Count, pet.Photos.Count) is { } countError)
            {
                return PetSaveResult.InvalidPhoto(countError);
            }

            if (!pet.RowVersion.SequenceEqual(rowVersion))
            {
                return PetSaveResult.Conflict;
            }

            var (urls, photoError) = await SaveAllAsync(newPhotos);
            if (photoError is not null)
            {
                return PetSaveResult.InvalidPhoto(photoError);
            }

            addedUrls = urls;
        }

        located.ApplyTo(pet);
        pet.SetFosterNeeded(fosterNeeded, await db.HasPendingApplicationsAsync(pet.Id));
        foreach (var url in addedUrls)
        {
            pet.AddPhoto(url);
        }

        IReadOnlyList<string> missing = [];
        if (mode == ListingSaveMode.Draft)
        {
            pet.TrySaveAsDraft();
        }
        else if (mode == ListingSaveMode.Submit)
        {
            missing = SubmitOrKeepDraft(pet);
        }
        else if (pet.ListingStatus == ListingStatus.PendingReview && pet.MissingForReview().Count > 0)
        {
            // A listing waiting for review must stay complete; an incomplete save takes it back to draft.
            missing = pet.MissingForReview();
            pet.TrySaveAsDraft();
        }

        // The save succeeds only if nobody changed the listing since the form was opened.
        db.Entry(pet).Property(p => p.RowVersion).OriginalValue = rowVersion;
        try
        {
            await SaveOrDiscardPhotosAsync(addedUrls);
        }
        catch (DbUpdateConcurrencyException)
        {
            addedUrls.ForEach(photos.Delete);
            return PetSaveResult.Conflict;
        }

        return new PetSaveResult(pet.Id) { MissingForReview = missing, ListingStatus = pet.ListingStatus };
    }

    public async Task<(PetSubmitResult Result, IReadOnlyList<string> Missing)> SubmitForReviewAsync(int petId, string rescuerId)
    {
        var pet = await FindEditableAsync(petId, rescuerId);
        if (pet is null || pet.IsRemovedByAdmin)
        {
            return (PetSubmitResult.NotFound, []);
        }

        if (!await CanPublishAsync(rescuerId))
        {
            return (PetSubmitResult.Unverified, []);
        }

        if (pet.IsPosted)
        {
            return (PetSubmitResult.AlreadyPosted, []);
        }

        var missing = pet.MissingForReview();
        if (missing.Count > 0)
        {
            return (PetSubmitResult.Incomplete, missing);
        }

        pet.TrySubmitForReview(Now);
        await db.SaveChangesAsync();
        return (PetSubmitResult.Submitted, []);
    }

    /// <summary>Sends a complete listing for review; an incomplete one stays a draft and the gaps are returned.</summary>
    private IReadOnlyList<string> SubmitOrKeepDraft(Pet pet)
    {
        var missing = pet.MissingForReview();
        if (missing.Count == 0)
        {
            pet.TrySubmitForReview(Now);
        }
        else
        {
            pet.TrySaveAsDraft();
        }

        return missing;
    }

    /// <summary>
    /// The details with an official location, or null when it is not valid. A draft may leave all three levels
    /// empty; a partly filled location must still be valid.
    /// </summary>
    private PetDetails? Locate(PetDetails details, bool allowEmpty)
    {
        if (allowEmpty
            && string.IsNullOrWhiteSpace(details.Region)
            && string.IsNullOrWhiteSpace(details.Province)
            && string.IsNullOrWhiteSpace(details.CityOrMunicipality))
        {
            return details with { Region = null, Province = null, CityOrMunicipality = null, Location = string.Empty };
        }

        return PetLocation.Normalize(details, addresses);
    }

    public async Task<PhotoChangeResult> AddPhotosAsync(int petId, string rescuerId, IReadOnlyList<IFormFile> files)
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

        if (files.Count == 0)
        {
            return PhotoChangeResult.Success;
        }

        if (PhotoCountError(files.Count, pet.Photos.Count) is { } countError)
        {
            return PhotoChangeResult.Failed(countError);
        }

        var (urls, photoError) = await SaveAllAsync(files);
        if (photoError is not null)
        {
            return PhotoChangeResult.Failed(photoError);
        }

        foreach (var url in urls)
        {
            pet.AddPhoto(url);
        }

        await SaveOrDiscardPhotosAsync(urls);
        return PhotoChangeResult.Success;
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
        var pendingApplications = await applications.Where(a => a.Status == ApplicationStatus.Pending).ToListAsync();
        if (pendingApplications.Count > 0 && !pet.IsRemovedByAdmin)
        {
            return PetDeleteResult.HasPendingApplications;
        }

        // Application history and moderation records must survive, so those listings are archived instead.
        if (pet.IsRemovedByAdmin
            || await applications.AnyAsync()
            || await db.ModerationLogs.AnyAsync(l => l.PetId == petId))
        {
            var closedIds = RejectPendingApplications(pendingApplications);

            if (closedIds.Count > 0)
            {
                pet.SyncStatusWithApplications(hasPendingApplications: false);
            }

            pet.Archive();
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            await NotifyRejectedAsync(closedIds);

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

    public async Task<PetReuniteResult> MarkReunitedAsync(int petId, string rescuerId)
    {
        if (!await CanPublishAsync(rescuerId))
        {
            return PetReuniteResult.Unverified;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();

        var pet = await db.LockPetAsync(petId);
        if (pet is null || pet.RescuerId != rescuerId || pet.IsArchived || pet.IsRemovedByAdmin || !pet.IsPosted)
        {
            return PetReuniteResult.NotFound;
        }

        if (!pet.TryMarkReunited())
        {
            return PetReuniteResult.AlreadyClosed;
        }

        var pending = await db.AdoptionApplications
            .Where(a => a.PetId == petId && a.Status == ApplicationStatus.Pending)
            .ToListAsync();
        var closedIds = RejectPendingApplications(pending);

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        await NotifyRejectedAsync(closedIds);

        return PetReuniteResult.Reunited;
    }

    private static List<int> RejectPendingApplications(IEnumerable<AdoptionApplication> pendingApplications)
    {
        var closedIds = new List<int>();
        foreach (var pending in pendingApplications)
        {
            if (pending.TryReject())
            {
                closedIds.Add(pending.Id);
            }
        }

        return closedIds;
    }

    private async Task NotifyRejectedAsync(IEnumerable<int> applicationIds)
    {
        if (notifier is null)
        {
            return;
        }

        foreach (var id in applicationIds)
        {
            await notifier.RejectedAsync(id, adoptedByAnother: false);
        }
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

    /// <summary>Null when a listing that has <paramref name="existing"/> photos may take <paramref name="adding"/> more.</summary>
    public static string? PhotoCountError(int adding, int existing) =>
        existing == 0 && adding == 0 ? "Choose at least one photo."
        : existing + adding > Pet.MaxPhotos
            ? existing == 0
                ? $"Choose up to {Pet.MaxPhotos} photos."
                : $"A listing can have at most {Pet.MaxPhotos} photos. It has {existing}, so you can add {Math.Max(Pet.MaxPhotos - existing, 0)} more."
            : null;

    /// <summary>
    /// Checks and stores every file (type, size and a re-encode, by <see cref="IPhotoStorage"/>). If one is refused,
    /// the ones already stored are deleted and the error names the file.
    /// </summary>
    private async Task<(List<string> Urls, string? Error)> SaveAllAsync(IReadOnlyList<IFormFile> files)
    {
        var urls = new List<string>();
        foreach (var file in files)
        {
            var upload = await photos.SaveAsync(file, PhotoCategory.Pets);
            if (upload.Error is not null)
            {
                urls.ForEach(photos.Delete);
                return ([], $"{Path.GetFileName(file.FileName)}: {upload.Error}");
            }

            urls.Add(upload.Url!);
        }

        return (urls, null);
    }

    private async Task SaveOrDiscardPhotosAsync(IReadOnlyList<string> newPhotoUrls)
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch
        {
            foreach (var url in newPhotoUrls)
            {
                photos.Delete(url);
            }

            throw;
        }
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
