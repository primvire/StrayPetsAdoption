using System.Security.Cryptography;

namespace StrayPetsAdoption.Web.Services.Storage;

/// <summary>Refuses to start with a key other than the one the stored documents were encrypted with.</summary>
public class EncryptionKeyCheck(StoragePaths paths, IDocumentEncryptor encryptor)
{
    private const string FileName = "keycheck";

    public void Verify()
    {
        var path = Path.Combine(paths.VerificationDocs, FileName);
        if (!File.Exists(path))
        {
            File.WriteAllBytes(path, encryptor.Encrypt("ok"u8.ToArray(), FileName));
            return;
        }

        try
        {
            encryptor.Decrypt(File.ReadAllBytes(path), FileName);
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                "Storage:EncryptionKey does not match the key used for the documents in Storage:Root. Restore the original key.",
                ex);
        }
    }
}
