using System.Security.Cryptography;

namespace StrayPetsAdoption.Web.Services.Storage;

/// <summary>Encrypts document contents. The file name is authenticated, so encrypted files cannot be swapped.</summary>
public interface IDocumentEncryptor
{
    byte[] Encrypt(byte[] content, string fileName);

    /// <exception cref="CryptographicException">The data was changed, renamed or encrypted with another key.</exception>
    byte[] Decrypt(byte[] encrypted, string fileName);
}
