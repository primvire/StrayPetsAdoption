using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Tests;

public class EncryptionKeyCheckTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "spap-keycheck-" + Guid.NewGuid().ToString("N"));
    private readonly StoragePaths _paths;

    public EncryptionKeyCheckTests()
    {
        var app = Path.Combine(_root, "app");
        Directory.CreateDirectory(app);
        _paths = new StoragePaths(
            Options.Create(new StorageOptions { Root = Path.Combine(_root, "storage") }),
            new StubEnvironment(app));
        _paths.EnsureCreated();
    }

    [Fact]
    public void Creates_enc_sentinel_and_accepts_same_key()
    {
        var encryptor = new AesGcmDocumentEncryptor(NewKeyOptions());
        var check = new EncryptionKeyCheck(_paths, encryptor);

        check.Verify();

        var files = Directory.GetFiles(_paths.VerificationDocs);
        Assert.Single(files);
        Assert.Equal("keycheck.enc", Path.GetFileName(files[0]));

        check.Verify();
    }

    [Fact]
    public void Refuses_mismatched_key()
    {
        new EncryptionKeyCheck(_paths, new AesGcmDocumentEncryptor(NewKeyOptions())).Verify();

        var wrongCheck = new EncryptionKeyCheck(_paths, new AesGcmDocumentEncryptor(NewKeyOptions()));
        Assert.Throws<InvalidOperationException>(() => wrongCheck.Verify());
    }

    [Fact]
    public void Migrates_legacy_unextensioned_keycheck_to_enc_after_verifying()
    {
        var key = NewKeyOptions();
        var encryptor = new AesGcmDocumentEncryptor(key);
        var legacyPath = Path.Combine(_paths.VerificationDocs, "keycheck");
        File.WriteAllBytes(legacyPath, encryptor.Encrypt("ok"u8.ToArray(), "keycheck"));

        new EncryptionKeyCheck(_paths, encryptor).Verify();

        Assert.False(File.Exists(legacyPath));
        Assert.True(File.Exists(Path.Combine(_paths.VerificationDocs, "keycheck.enc")));
    }

    private static IOptions<StorageOptions> NewKeyOptions() =>
        Options.Create(new StorageOptions
        {
            EncryptionKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        });

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            try { Directory.Delete(_root, recursive: true); } catch { /* best effort */ }
        }
    }

    private sealed class StubEnvironment(string contentRoot) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(contentRoot, "wwwroot");
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = contentRoot;
        public string EnvironmentName { get; set; } = "Development";
    }
}
