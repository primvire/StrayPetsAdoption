namespace StrayPetsAdoption.Web.Services.Photos;

/// <summary>Stores pet photos under wwwroot/uploads/pets using server-generated names.</summary>
public class LocalPhotoStorage(
    IWebHostEnvironment environment,
    IPhotoSanitizer sanitizer,
    ILogger<LocalPhotoStorage> logger) : IPhotoStorage
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string UploadsFolder = "uploads";

    private const string UrlPrefix = $"/{UploadsFolder}/pets/";

    private string Folder => FolderIn(environment);

    public static string FolderIn(IWebHostEnvironment environment) =>
        Path.Combine(environment.WebRootPath, UploadsFolder, "pets");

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

        await using var upload = file.OpenReadStream();

        // The content decides the type; the client-supplied name and content type are never trusted.
        var photo = await sanitizer.SanitizeAsync(upload);
        if (photo is null)
        {
            return PhotoSaveResult.Invalid("The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.");
        }

        Directory.CreateDirectory(Folder);
        var fileName = $"{Guid.NewGuid():N}{photo.Extension}";
        await File.WriteAllBytesAsync(Path.Combine(Folder, fileName), photo.Content);

        return PhotoSaveResult.Saved(UrlPrefix + fileName);
    }

    public void Delete(string? url)
    {
        if (url is null || !url.StartsWith(UrlPrefix, StringComparison.Ordinal))
        {
            return;
        }

        // GetFileName strips any directory part, so nothing outside the folder can be deleted.
        var path = Path.Combine(Folder, Path.GetFileName(url));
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
