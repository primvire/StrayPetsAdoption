using System.Security.Cryptography;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Web.Services.Documents;

/// <summary>Stores encrypted documents in the private part of the storage folder.</summary>
public class LocalVerificationDocumentStorage(
    StoragePaths paths,
    IDocumentEncryptor encryptor,
    IPhotoSanitizer sanitizer,
    ILogger<LocalVerificationDocumentStorage> logger) : IVerificationDocumentStorage
{
    public const long MaxBytes = 10 * 1024 * 1024;
    public const string PdfExtension = ".pdf";

    private const string EncryptedSuffix = ".enc";

    /// <summary>GetFileName strips any directory part, so nothing outside the folder can be touched.</summary>
    public static string PathOf(StoragePaths paths, string fileName) =>
        Path.Combine(paths.VerificationDocs, Path.GetFileName(fileName) + EncryptedSuffix);

    public async Task<DocumentSaveResult> SaveAsync(IFormFile file, VerificationDocumentType type)
    {
        if (file.Length is 0 or > MaxBytes)
        {
            return DocumentSaveResult.Invalid("The document must not be empty or larger than 10 MB.");
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer);

        // PDFs cannot be rebuilt like images, so they are kept as uploaded.
        if (type == VerificationDocumentType.ShelterCertificate && IsPdf(buffer.ToArray()))
        {
            return await StoreAsync(buffer.ToArray(), PdfExtension);
        }

        buffer.Position = 0;
        var image = await sanitizer.SanitizeAsync(buffer);
        if (image is null)
        {
            return DocumentSaveResult.Invalid(type == VerificationDocumentType.ValidId
                ? "The ID must be a valid JPEG, PNG or WebP image."
                : "The certificate must be a PDF or a valid JPEG, PNG or WebP image.");
        }

        return await StoreAsync(image.Content, image.Extension);
    }

    public StoredDocument? Open(string fileName)
    {
        var contentType = Path.GetExtension(fileName) switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            PdfExtension => "application/pdf",
            _ => null,
        };
        var path = PathOf(paths, fileName);
        if (contentType is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return new StoredDocument(
                new MemoryStream(encryptor.Decrypt(File.ReadAllBytes(path), Path.GetFileName(fileName))), contentType);
        }
        catch (CryptographicException ex)
        {
            logger.LogError(ex, "Verification document {FileName} was changed or cannot be decrypted.", fileName);
            return null;
        }
    }

    public void Delete(string? fileName)
    {
        if (fileName is null)
        {
            return;
        }

        try
        {
            File.Delete(PathOf(paths, fileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete verification document {FileName}.", fileName);
        }
    }

    private async Task<DocumentSaveResult> StoreAsync(byte[] content, string extension)
    {
        // Encrypted in memory, so the plain document is never written by this class.
        var fileName = $"{Guid.NewGuid():N}{extension}";
        await File.WriteAllBytesAsync(PathOf(paths, fileName), encryptor.Encrypt(content, fileName));
        return DocumentSaveResult.Saved(fileName);
    }

    private static bool IsPdf(ReadOnlySpan<byte> content) => content.StartsWith("%PDF-"u8);
}
