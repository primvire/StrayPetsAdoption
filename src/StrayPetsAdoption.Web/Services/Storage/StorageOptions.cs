namespace StrayPetsAdoption.Web.Services.Storage;

/// <summary>Bound from "Storage". Supply the key with user-secrets, environment variables or server-only settings.</summary>
public class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>
    /// Folder for uploads, documents and keys; relative paths start at the app folder.
    /// Optional outside Production, where it defaults to a folder in the user's local application data.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>Base64 of 32 random bytes. Losing it makes every stored document unreadable.</summary>
    public string? EncryptionKey { get; set; }
}
