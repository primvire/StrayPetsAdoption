namespace StrayPetsAdoption.Web.Services.Photos;

public interface IPhotoStorage
{
    /// <summary>Validates and stores an uploaded photo.</summary>
    Task<PhotoSaveResult> SaveAsync(IFormFile file);

    /// <summary>Removes a stored photo. Missing files are ignored.</summary>
    void Delete(string? url);
}
