using System.IO.Compression;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Tests;

/// <summary>The real photo storage and sanitizer, in a temporary folder.</summary>
public class PhotoStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "spap-tests-" + Guid.NewGuid().ToString("N"));
    private readonly StoragePaths _paths;
    private readonly LocalPhotoStorage _storage;

    public PhotoStorageTests()
    {
        var app = Path.Combine(_root, "app");
        Directory.CreateDirectory(app);
        _paths = new StoragePaths(Options.Create(new StorageOptions { Root = Path.Combine(_root, "storage") }), new TestEnvironment(app));
        _paths.EnsureCreated();
        _storage = new LocalPhotoStorage(_paths, new SkiaPhotoSanitizer(), NullLogger<LocalPhotoStorage>.Instance);
    }

    [Theory]
    [InlineData(PhotoCategory.Pets, "/uploads/pets/")]
    [InlineData(PhotoCategory.Avatars, "/uploads/avatars/")]
    [InlineData(PhotoCategory.Stories, "/uploads/stories/")]
    public async Task Each_category_has_its_own_public_folder(PhotoCategory category, string prefix)
    {
        var result = await _storage.SaveAsync(new FakeFile(Png(), "photo.png"), category);

        Assert.Null(result.Error);
        Assert.StartsWith(prefix, result.Url);
        Assert.Matches("^[0-9a-f]{32}\\.png$", Path.GetFileName(result.Url!));
        var file = Path.Combine(_paths.PhotoFolder(category), Path.GetFileName(result.Url!));
        Assert.True(File.Exists(file));

        _storage.Delete(result.Url);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public async Task Chat_photos_are_kept_outside_the_public_folder()
    {
        var result = await _storage.SaveAsync(new FakeFile(Png(), "chat.png"), PhotoCategory.Chat);

        Assert.StartsWith("/Messages/Photo/", result.Url);
        var path = _storage.PrivateFilePath(result.Url);
        Assert.True(File.Exists(path));
        Assert.False(path!.StartsWith(_paths.Uploads, StringComparison.OrdinalIgnoreCase));
        Assert.Null(_storage.PrivateFilePath("/uploads/pets/a.png"));
        Assert.Equal(Path.Combine(_paths.PhotoFolder(PhotoCategory.Chat), "x.png"), _storage.PrivateFilePath("/Messages/Photo/../../x.png"));

        _storage.Delete(result.Url);
        Assert.False(File.Exists(path));
    }

    [Theory]
    [InlineData("photo.gif", "The photo must be a .jpg, .jpeg, .png or .webp file.")]
    [InlineData("photo", "The photo must be a .jpg, .jpeg, .png or .webp file.")]
    public async Task Avatar_names_must_have_an_allowed_extension(string name, string error)
    {
        Assert.Equal(error, (await _storage.SaveAsync(new FakeFile(Png(), name), PhotoCategory.Avatars)).Error);
    }

    [Fact]
    public async Task Avatar_content_must_be_a_real_image()
    {
        var result = await _storage.SaveAsync(new FakeFile("not an image"u8.ToArray(), "fake.png"), PhotoCategory.Avatars);

        Assert.StartsWith("The photo must be a valid JPEG, PNG or WebP image", result.Error);
        Assert.Empty(Directory.GetFiles(_paths.PhotoFolder(PhotoCategory.Avatars)));
    }

    [Fact]
    public async Task Avatars_over_5_MB_are_refused()
    {
        var result = await _storage.SaveAsync(new FakeFile(new byte[LocalPhotoStorage.MaxBytes + 1], "big.png"), PhotoCategory.Avatars);

        Assert.Equal("The photo must be 5 MB or smaller.", result.Error);
    }

    [Fact]
    public void Delete_ignores_addresses_it_did_not_generate()
    {
        var outside = Path.Combine(_paths.Root, "keep.txt");
        File.WriteAllText(outside, "x");

        _storage.Delete("/uploads/../keep.txt");
        _storage.Delete("/uploads/avatars/../../keep.txt");
        _storage.Delete("https://example.org/uploads/avatars/keep.txt");

        Assert.True(File.Exists(outside));
    }

    /// <summary>A valid 8×8 PNG.</summary>
    private static byte[] Png()
    {
        static byte[] Chunk(string type, byte[] data)
        {
            var typed = System.Text.Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
            var length = BitConverter.GetBytes(data.Length).Reverse();
            var crc = BitConverter.GetBytes(Crc32(typed)).Reverse();
            return length.Concat(typed).Concat(crc).ToArray();
        }

        var header = new byte[] { 0, 0, 0, 8, 0, 0, 0, 8, 8, 2, 0, 0, 0 };
        var rows = Enumerable.Range(0, 8).SelectMany(_ => new byte[] { 0 }.Concat(Enumerable.Repeat(new byte[] { 200, 120, 40 }, 8).SelectMany(p => p))).ToArray();
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal))
        {
            zlib.Write(rows);
        }

        return new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }
            .Concat(Chunk("IHDR", header)).Concat(Chunk("IDAT", compressed.ToArray())).Concat(Chunk("IEND", [])).ToArray();
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private sealed class TestEnvironment(string contentRoot) : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.Combine(contentRoot, "wwwroot");

        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();

        public string ApplicationName { get; set; } = "Tests";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        public string ContentRootPath { get; set; } = contentRoot;

        public string EnvironmentName { get; set; } = "Development";
    }
}
