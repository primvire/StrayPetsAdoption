using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Web.Services.Photos;

/// <summary>Stores photos in the public part of the storage folder, one folder per category, using server-generated names.</summary>
public class LocalPhotoStorage(
    StoragePaths paths,
    IPhotoSanitizer sanitizer,
    ILogger<LocalPhotoStorage> logger) : IPhotoStorage
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string RequestPath = "/uploads";

    private static readonly HashSet<string> AllowedExtensions =
        new([".jpg", ".jpeg", ".png", ".webp"], StringComparer.OrdinalIgnoreCase);

    public async Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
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
        await File.WriteAllBytesAsync(Path.Combine(paths.PhotoFolder(category), fileName), photo.Content);

        return PhotoSaveResult.Saved($"{UrlPrefix(category)}{fileName}");
    }

    public void Delete(string? url)
    {
        // Only addresses this class generated are accepted, so nothing outside the photo folders can be deleted.
        var category = Enum.GetValues<PhotoCategory>()
            .Cast<PhotoCategory?>()
            .FirstOrDefault(c => url?.StartsWith(UrlPrefix(c!.Value), StringComparison.Ordinal) == true);
        if (category is null)
        {
            return;
        }

        // GetFileName strips any directory part.
        var path = Path.Combine(paths.PhotoFolder(category.Value), Path.GetFileName(url!));
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete photo {Url}.", url);
        }
    }

    /// <summary>Chat photos are not under <see cref="RequestPath"/>: MessagesController serves them after checking access.</summary>
    public const string ChatPhotoPath = "/Messages/Photo/";

    public static string UrlPrefix(PhotoCategory category) => category == PhotoCategory.Chat
        ? ChatPhotoPath
        : $"{RequestPath}/{StoragePaths.FolderName(category)}/";

    public string? PrivateFilePath(string? url)
    {
        if (url?.StartsWith(ChatPhotoPath, StringComparison.Ordinal) != true)
        {
            return null;
        }

        // GetFileName strips any directory part, so nothing outside the chat folder can be opened.
        var name = Path.GetFileName(url);
        return name.Length == 0 ? null : Path.Combine(paths.PhotoFolder(PhotoCategory.Chat), name);
    }
}
