namespace StrayPetsAdoption.Web.Services.Photos;

/// <summary>Stores pet photos under wwwroot/uploads/pets using server-generated names.</summary>
public class LocalPhotoStorage(IWebHostEnvironment environment, ILogger<LocalPhotoStorage> logger) : IPhotoStorage
{
    public const long MaxBytes = 5 * 1024 * 1024;
    public const string UploadsFolder = "uploads";

    private const string UrlPrefix = $"/{UploadsFolder}/pets/";
    private const int SignatureLength = 12;

    private string Folder => Path.Combine(environment.WebRootPath, UploadsFolder, "pets");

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
        var signature = new byte[SignatureLength];
        var read = await upload.ReadAtLeastAsync(signature, SignatureLength, throwOnEndOfStream: false);
        var extension = DetectExtension(signature.AsSpan(0, read));
        if (extension is null)
        {
            return PhotoSaveResult.Invalid("The photo must be a JPEG, PNG or WebP image.");
        }

        upload.Position = 0;
        Directory.CreateDirectory(Folder);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await using var target = new FileStream(Path.Combine(Folder, fileName), FileMode.CreateNew, FileAccess.Write);
        await upload.CopyToAsync(target);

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

    private static string? DetectExtension(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return ".jpg";
        }

        if (header.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return ".png";
        }

        return header.Length >= SignatureLength && header.StartsWith("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8)
            ? ".webp"
            : null;
    }
}
