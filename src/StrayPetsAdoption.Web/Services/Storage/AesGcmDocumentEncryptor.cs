using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace StrayPetsAdoption.Web.Services.Storage;

/// <summary>AES-256-GCM. Layout: header, nonce, tag, ciphertext.</summary>
public class AesGcmDocumentEncryptor : IDocumentEncryptor
{
    private const int KeySize = 32;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public AesGcmDocumentEncryptor(IOptions<StorageOptions> options) => _key = ParseKey(options.Value.EncryptionKey);

    // "SPA" and a format version, so the format can change later.
    private static ReadOnlySpan<byte> Header => "SPA1"u8;

    public byte[] Encrypt(byte[] content, string fileName)
    {
        var result = new byte[Header.Length + NonceSize + TagSize + content.Length];
        var output = result.AsSpan();
        Header.CopyTo(output);
        var nonce = output.Slice(Header.Length, NonceSize);
        var tag = output.Slice(Header.Length + NonceSize, TagSize);
        RandomNumberGenerator.Fill(nonce);

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, content, output[(Header.Length + NonceSize + TagSize)..], tag, Encoding.UTF8.GetBytes(fileName));
        return result;
    }

    public byte[] Decrypt(byte[] encrypted, string fileName)
    {
        var input = encrypted.AsSpan();
        var prefix = Header.Length + NonceSize + TagSize;
        if (input.Length < prefix || !input.StartsWith(Header))
        {
            throw new CryptographicException("The file is not an encrypted document.");
        }

        var content = new byte[input.Length - prefix];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(
            input.Slice(Header.Length, NonceSize),
            input[prefix..],
            input.Slice(Header.Length + NonceSize, TagSize),
            content,
            Encoding.UTF8.GetBytes(fileName));
        return content;
    }

    private static byte[] ParseKey(string? base64)
    {
        var key = new byte[KeySize];
        if (string.IsNullOrWhiteSpace(base64)
            || !Convert.TryFromBase64String(base64.Trim(), key, out var length)
            || length != KeySize)
        {
            throw new InvalidOperationException(
                "Storage:EncryptionKey is missing or invalid. Set it to the Base64 text of 32 random bytes.");
        }

        return key;
    }
}
