using StrayPetsAdoption.Web.Services.Documents;

namespace StrayPetsAdoption.Web.Services.Storage;

/// <summary>
/// Moves files that older versions kept inside the app folder. A plain document is deleted only after
/// its encrypted copy has been read back successfully. Safe to run on every start.
/// </summary>
public class LegacyStorageImporter(
    IWebHostEnvironment environment,
    StoragePaths paths,
    IDocumentEncryptor encryptor,
    ILogger<LegacyStorageImporter> logger)
{
    private static readonly string[] Extensions = [".jpg", ".png", ".webp", ".pdf"];

    public void Import()
    {
        ImportFrom(Path.Combine(environment.WebRootPath, "uploads", "pets"), MovePhoto);
        ImportFrom(Path.Combine(environment.ContentRootPath, "App_Data", "VerificationDocs"), EncryptDocument);
    }

    private void ImportFrom(string folder, Action<string> import)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        var files = Directory.GetFiles(folder).Where(f => Extensions.Contains(Path.GetExtension(f))).ToList();
        foreach (var file in files)
        {
            import(file);
        }

        if (files.Count > 0)
        {
            logger.LogInformation("Moved {Count} files from {Folder} to the storage folder.", files.Count, folder);
        }
    }

    private void MovePhoto(string file) =>
        File.Move(file, Path.Combine(paths.PetPhotos, Path.GetFileName(file)), overwrite: true);

    private void EncryptDocument(string file)
    {
        var name = Path.GetFileName(file);
        var target = LocalVerificationDocumentStorage.PathOf(paths, name);
        var content = File.ReadAllBytes(file);

        File.WriteAllBytes(target, encryptor.Encrypt(content, name));
        if (!encryptor.Decrypt(File.ReadAllBytes(target), name).AsSpan().SequenceEqual(content))
        {
            throw new InvalidOperationException($"The encrypted copy of {name} does not match the original.");
        }

        File.Delete(file);
    }
}
