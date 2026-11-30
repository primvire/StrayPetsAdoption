using Microsoft.Extensions.Options;

namespace StrayPetsAdoption.Web.Services.Storage;

/// <summary>Resolves the storage folders and guarantees they are outside the app folder.</summary>
public class StoragePaths
{
    public StoragePaths(IOptions<StorageOptions> options, IWebHostEnvironment environment)
    {
        Root = ResolveRoot(options.Value.Root, environment);
        Uploads = Path.Combine(Root, "uploads");
        PetPhotos = Path.Combine(Uploads, "pets");
        VerificationDocs = Path.Combine(Root, "VerificationDocs");
        DataProtectionKeys = Path.Combine(Root, "DataProtectionKeys");
    }

    public string Root { get; }

    /// <summary>The only folder served publicly.</summary>
    public string Uploads { get; }

    public string PetPhotos { get; }

    public string VerificationDocs { get; }

    public string DataProtectionKeys { get; }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(PetPhotos);
        Directory.CreateDirectory(VerificationDocs);
    }

    private static string ResolveRoot(string? configured, IWebHostEnvironment environment)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (environment.IsProduction() || localData.Length == 0)
            {
                throw new InvalidOperationException(
                    "Storage:Root is not configured. Set it to a folder outside the app that survives deployments.");
            }

            configured = Path.Combine(localData, "StrayPetsAdoption");
        }

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(configured, environment.ContentRootPath));
        if (IsInside(root, environment.ContentRootPath) || IsInside(root, environment.WebRootPath))
        {
            throw new InvalidOperationException(
                "Storage:Root must be outside the app folder, where deployments could delete or publish its files.");
        }

        return root;
    }

    private static bool IsInside(string path, string? folder)
    {
        if (string.IsNullOrEmpty(folder))
        {
            return false;
        }

        var relative = Path.GetRelativePath(folder, path);
        return relative == "."
            || (!Path.IsPathRooted(relative)
                && relative != ".."
                && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal));
    }
}
