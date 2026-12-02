namespace StrayPetsAdoption.Web.Services.Photos;

public interface IPhotoStorage
{
    /// <summary>Validates, sanitizes and stores an uploaded photo in the category's public folder.</summary>
    Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category);

    /// <summary>Removes a stored photo. Missing files are ignored.</summary>
    void Delete(string? url);
}
