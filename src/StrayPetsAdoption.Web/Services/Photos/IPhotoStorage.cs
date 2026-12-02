namespace StrayPetsAdoption.Web.Services.Photos;

public interface IPhotoStorage
{
    /// <summary>Validates, sanitizes and stores an uploaded photo in the category's public folder.</summary>
    Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category);

    /// <summary>Removes a stored photo. Missing files are ignored.</summary>
    void Delete(string? url);

    /// <summary>
    /// The file behind a private (chat) photo address, for a controller that has already checked who may see it;
    /// null for public photos and addresses this storage did not generate.
    /// </summary>
    string? PrivateFilePath(string? url);
}
