using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>Listing management. Every operation is limited to pets owned by the given rescuer.</summary>
public interface IPetManagementService
{
    Task<IReadOnlyList<Pet>> ListAsync(string rescuerId);

    /// <summary>The pet with its photos; null when it does not exist, is archived or belongs to someone else.</summary>
    Task<Pet?> FindEditableAsync(int petId, string rescuerId);

    /// <summary>The location from the rescuer's profile, to start a new listing with; any part may be null.</summary>
    Task<(string? Region, string? Province, string? CityOrMunicipality)> GetDefaultLocationAsync(string rescuerId);

    /// <summary>Only verified accounts may create or edit listings.</summary>
    Task<bool> CanPublishAsync(string rescuerId);

    /// <summary>
    /// Creates a listing with 1 to <see cref="Pet.MaxPhotos"/> photos; the one at <paramref name="primaryIndex"/> becomes
    /// the main photo. Every photo is checked first: if any is refused, nothing is saved. The location must come from
    /// the PSGC lists.
    /// </summary>
    /// <remarks>
    /// The listing is never public at once: <see cref="ListingSaveMode.Draft"/> keeps it as a draft (photos and
    /// location may be missing) and <see cref="ListingSaveMode.Submit"/> sends it for an administrator's review.
    /// </remarks>
    Task<PetSaveResult> CreateAsync(
        string rescuerId, PetDetails details, IReadOnlyList<IFormFile> photos, int primaryIndex = 0, bool fosterNeeded = false,
        ListingSaveMode mode = ListingSaveMode.Submit);

    /// <summary>Fails with a conflict when the listing changed after <paramref name="rowVersion"/> was read. New photos are checked before any change is saved.</summary>
    /// <remarks><paramref name="mode"/> applies only to unpublished listings; an approved listing stays approved.</remarks>
    Task<PetSaveResult> UpdateAsync(
        int petId, string rescuerId, PetDetails details, byte[] rowVersion, bool fosterNeeded = false,
        IReadOnlyList<IFormFile>? newPhotos = null, ListingSaveMode mode = ListingSaveMode.Keep);

    /// <summary>Sends a draft or rejected listing for review, if it is complete.</summary>
    Task<(PetSubmitResult Result, IReadOnlyList<string> Missing)> SubmitForReviewAsync(int petId, string rescuerId);

    /// <summary>Adds photos at the end of the gallery, up to <see cref="Pet.MaxPhotos"/> in all; all or none.</summary>
    Task<PhotoChangeResult> AddPhotosAsync(int petId, string rescuerId, IReadOnlyList<IFormFile> files);

    /// <summary>Adds a photo at the end of the gallery, up to <see cref="Pet.MaxPhotos"/>.</summary>
    Task<PhotoChangeResult> AddPhotoAsync(int petId, string rescuerId, IFormFile file, string? caption);

    /// <summary>The last photo cannot be removed; a removed primary photo is replaced by the next one.</summary>
    Task<PhotoChangeResult> RemovePhotoAsync(int petId, string rescuerId, int photoId);

    Task<PhotoChangeResult> SetPrimaryPhotoAsync(int petId, string rescuerId, int photoId);

    Task<PhotoChangeResult> SetPhotoCaptionAsync(int petId, string rescuerId, int photoId, string? caption);

    /// <summary>Marks an open, active listing as reunited with its owner and closes any pending applications.</summary>
    Task<PetReuniteResult> MarkReunitedAsync(int petId, string rescuerId);

    Task<PetDeleteResult> DeleteAsync(int petId, string rescuerId);
}
