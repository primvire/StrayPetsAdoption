using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Documents;

/// <summary>Stores documents under App_Data/VerificationDocs, outside the web root.</summary>
public class LocalVerificationDocumentStorage(
    IWebHostEnvironment environment,
    IPhotoSanitizer sanitizer,
    ILogger<LocalVerificationDocumentStorage> logger) : IVerificationDocumentStorage
{
    public const long MaxBytes = 10 * 1024 * 1024;
    public const string PdfExtension = ".pdf";

    private string Folder => FolderIn(environment);

    public static string FolderIn(IWebHostEnvironment environment) =>
        Path.Combine(environment.ContentRootPath, "App_Data", "VerificationDocs");

    public async Task<DocumentSaveResult> SaveAsync(IFormFile file, VerificationDocumentType type)
    {
        if (file.Length is 0 or > MaxBytes)
        {
            return DocumentSaveResult.Invalid("The document must not be empty or larger than 10 MB.");
        }

        await using var upload = file.OpenReadStream();
        if (type == VerificationDocumentType.ShelterCertificate && await IsPdfAsync(upload))
        {
            var pdfName = NewFileName(PdfExtension);
            await using var target = new FileStream(PathOf(pdfName), FileMode.CreateNew, FileAccess.Write);
            await upload.CopyToAsync(target);
            return DocumentSaveResult.Saved(pdfName);
        }

        var image = await sanitizer.SanitizeAsync(upload);
        if (image is null)
        {
            return DocumentSaveResult.Invalid(type == VerificationDocumentType.ValidId
                ? "The ID must be a valid JPEG, PNG or WebP image."
                : "The certificate must be a PDF or a valid JPEG, PNG or WebP image.");
        }

        var imageName = NewFileName(image.Extension);
        await File.WriteAllBytesAsync(PathOf(imageName), image.Content);
        return DocumentSaveResult.Saved(imageName);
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
        var path = PathOf(fileName);

        return contentType is not null && File.Exists(path)
            ? new StoredDocument(File.OpenRead(path), contentType)
            : null;
    }

    public void Delete(string? fileName)
    {
        if (fileName is null)
        {
            return;
        }

        try
        {
            File.Delete(PathOf(fileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete verification document {FileName}.", fileName);
        }
    }

    private string NewFileName(string extension)
    {
        Directory.CreateDirectory(Folder);
        return $"{Guid.NewGuid():N}{extension}";
    }

    // GetFileName strips any directory part, so nothing outside the folder can be touched.
    private string PathOf(string fileName) => Path.Combine(Folder, Path.GetFileName(fileName));

    private static async Task<bool> IsPdfAsync(Stream stream)
    {
        var header = new byte[5];
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
        stream.Position = 0;
        return read == header.Length && header.AsSpan().SequenceEqual("%PDF-"u8);
    }
}
