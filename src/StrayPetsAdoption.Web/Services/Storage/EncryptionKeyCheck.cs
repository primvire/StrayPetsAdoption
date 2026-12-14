using System.Security.Cryptography;

namespace StrayPetsAdoption.Web.Services.Storage;

/// <summary>Refuses to start with a key other than the one the stored documents were encrypted with.</summary>
public class EncryptionKeyCheck(StoragePaths paths, IDocumentEncryptor encryptor)
{
    private const string Purpose = "keycheck";
    private const string FileName = "keycheck.enc";
    private const string LegacyFileName = "keycheck";

    public void Verify()
    {
        var path = Path.Combine(paths.VerificationDocs, FileName);
        var legacyPath = Path.Combine(paths.VerificationDocs, LegacyFileName);

        if (!File.Exists(path) && File.Exists(legacyPath))
        {
            DecryptSentinel(legacyPath);
            File.Move(legacyPath, path);
            return;
        }

        if (!File.Exists(path))
        {
            File.WriteAllBytes(path, encryptor.Encrypt("ok"u8.ToArray(), Purpose));
            return;
        }

        DecryptSentinel(path);
        if (File.Exists(legacyPath))
        {
            File.Delete(legacyPath);
        }
    }

    private void DecryptSentinel(string sentinelPath)
    {
        try
        {
            encryptor.Decrypt(File.ReadAllBytes(sentinelPath), Purpose);
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                "Storage:EncryptionKey does not match the key used for the documents in Storage:Root. Restore the original key.",
                ex);
        }
    }
}
