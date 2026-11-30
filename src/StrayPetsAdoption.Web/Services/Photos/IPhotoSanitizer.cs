namespace StrayPetsAdoption.Web.Services.Photos;

public interface IPhotoSanitizer
{
    /// <summary>
    /// Rebuilds an image from its pixels, dropping EXIF, GPS and all other metadata.
    /// Returns null when the content is not a complete JPEG, PNG or WebP image of acceptable dimensions.
    /// </summary>
    Task<SanitizedPhoto?> SanitizeAsync(Stream photo);
}
