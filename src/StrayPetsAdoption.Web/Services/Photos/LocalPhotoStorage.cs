using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Web.Services.Photos;

/// <summary>Stores pet photos in the public part of the storage folder using server-generated names.</summary>
public class LocalPhotoStorage(
    StoragePaths paths,
    IPhotoSanitizer sanitizer,
    ILogger<LocalPhotoStorage> logger) : IPhotoStorage
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string RequestPath = "/uploads";

    private const string UrlPrefix = $"{RequestPath}/pets/";

    private static readonly HashSet<string> AllowedExtensions =
        new([".jpg", ".jpeg", ".png", ".webp"], StringComparer.OrdinalIgnoreCase);

    public async Task<PhotoSaveResult> SaveAsync(IFormFile file)
    {
        if (file.Length == 0)
        {
            return PhotoSaveResult.Invalid("The photo is empty.");
        }

        if (file.Length > MaxBytes)
        {
            return PhotoSaveResult.Invalid("The photo must be 5 MB or smaller.");
        }

        // A first check only: the file's content decides below, and the stored name is generated.
        if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName)))
        {
            return PhotoSaveResult.Invalid("The photo must be a .jpg, .jpeg, .png or .webp file.");
        }

        await using var upload = file.OpenReadStream();

        // The content decides the type; the client-supplied name and content type are never trusted.
        var photo = await sanitizer.SanitizeAsync(upload);
        if (photo is null)
        {
            return PhotoSaveResult.Invalid("The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.");
        }

        var fileName = $"{Guid.NewGuid():N}{photo.Extension}";
        await File.WriteAllBytesAsync(Path.Combine(paths.PetPhotos, fileName), photo.Content);

        return PhotoSaveResult.Saved(UrlPrefix + fileName);
    }

    public void Delete(string? url)
    {
        if (url is null || !url.StartsWith(UrlPrefix, StringComparison.Ordinal))
        {
            return;
        }

        // GetFileName strips any directory part, so nothing outside the folder can be deleted.
        var path = Path.Combine(paths.PetPhotos, Path.GetFileName(url));
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete photo {Url}.", url);
        }
    }
}
