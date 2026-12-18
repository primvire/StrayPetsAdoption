using System.Text;
using SkiaSharp;

namespace StrayPetsAdoption.E2E.Tests.Infrastructure;

/// <summary>
/// Generates valid, non-personal sample images, oversized/invalid test files, EXIF-tagged JPEGs, and PDFs for upload tests.
/// </summary>
public sealed class SampleFiles : IDisposable
{
    public string DirectoryPath { get; }
    public string ValidIdPng { get; }
    public string ValidIdReplacementPng { get; }

    /// <summary>A photo standing in for the member holding their ID beside their face (registration requires one).</summary>
    public string IdSelfiePng { get; }

    public string IdSelfieReplacementJpg { get; }
    public string PetJpg { get; }
    public string PetGif { get; }
    public string Pet2Jpg { get; }
    public string Pet3Png { get; }
    public string TallJpg { get; }
    public string FakeJpg { get; }
    public string Over5MbJpg { get; }
    public string Big6Jpg { get; }
    public string Big11Jpg { get; }
    public string ExifGpsJpg { get; }
    public string ShelterCertPdf { get; }
    public string ShelterCertPng { get; }

    public SampleFiles()
    {
        DirectoryPath = Path.Combine(Path.GetTempPath(), $"spap-e2e-files-{Guid.NewGuid():N}");
        Directory.CreateDirectory(DirectoryPath);

        ValidIdPng = CreateImage(Path.Combine(DirectoryPath, "sample-id.png"), SKEncodedImageFormat.Png, SKColors.SteelBlue);
        ValidIdReplacementPng = CreateImage(Path.Combine(DirectoryPath, "sample-id-v2.png"), SKEncodedImageFormat.Png, SKColors.DarkSeaGreen);
        IdSelfiePng = CreateImage(Path.Combine(DirectoryPath, "sample-id-selfie.png"), SKEncodedImageFormat.Png, SKColors.Peru, 200, 240);
        IdSelfieReplacementJpg = CreateImage(Path.Combine(DirectoryPath, "sample-id-selfie-v2.jpg"), SKEncodedImageFormat.Jpeg, SKColors.Tan, 200, 240);
        PetJpg = CreateImage(Path.Combine(DirectoryPath, "pet.jpg"), SKEncodedImageFormat.Jpeg, SKColors.SandyBrown);
        PetGif = CopyAs(PetJpg, Path.Combine(DirectoryPath, "pet.gif"));
        Pet2Jpg = CreateImage(Path.Combine(DirectoryPath, "pet2.jpg"), SKEncodedImageFormat.Jpeg, SKColors.CornflowerBlue, 180, 130);
        Pet3Png = CreateImage(Path.Combine(DirectoryPath, "pet3.png"), SKEncodedImageFormat.Png, SKColors.Goldenrod, 200, 140);
        TallJpg = CreateImage(Path.Combine(DirectoryPath, "tall.jpg"), SKEncodedImageFormat.Jpeg, SKColors.CadetBlue, 120, 480);
        FakeJpg = CreateFakeJpg(Path.Combine(DirectoryPath, "fake.jpg"));
        Over5MbJpg = CreateOversizedJpg(Path.Combine(DirectoryPath, "over5mb.jpg"), 5 * 1024 * 1024 + 256 * 1024);
        Big6Jpg = CreateOversizedJpg(Path.Combine(DirectoryPath, "big6.jpg"), 6 * 1024 * 1024);
        Big11Jpg = CreateOversizedJpg(Path.Combine(DirectoryPath, "big11.jpg"), 11 * 1024 * 1024);
        ExifGpsJpg = CreateJpegWithExifGps(Path.Combine(DirectoryPath, "phone-gps.jpg"));
        ShelterCertPng = CreateImage(Path.Combine(DirectoryPath, "sample-cert.png"), SKEncodedImageFormat.Png, SKColors.MediumPurple);
        ShelterCertPdf = CreateMinimalPdf(Path.Combine(DirectoryPath, "cert.pdf"));
    }

    public IReadOnlyList<string> CreatePetCopies(int count)
    {
        var paths = new List<string>(count);
        for (var i = 1; i <= count; i++)
        {
            var color = new SKColor((byte)(40 + i * 20), (byte)(120 + i * 10), (byte)(200 - i * 12));
            paths.Add(CreateImage(Path.Combine(DirectoryPath, $"pet-copy-{i}.jpg"), SKEncodedImageFormat.Jpeg, color, 150 + i * 4, 110 + i * 3));
        }

        return paths;
    }

    private static string CreateImage(string path, SKEncodedImageFormat format, SKColor color, int width = 160, int height = 120)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(color);
        using var paint = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawRect(width * 0.15f, height * 0.15f, width * 0.7f, height * 0.7f, paint);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        using var stream = File.OpenWrite(path);
        data.SaveTo(stream);
        return path;
    }

    private static string CopyAs(string sourcePath, string destinationPath)
    {
        File.Copy(sourcePath, destinationPath, overwrite: true);
        return destinationPath;
    }

    private static string CreateFakeJpg(string path)
    {
        File.WriteAllText(path, "sample non-image text\n", Encoding.UTF8);
        return path;
    }

    private static string CreateOversizedJpg(string path, int totalBytes)
    {
        var bytes = new byte[totalBytes];
        bytes[0] = 0xFF;
        bytes[1] = 0xD8;
        bytes[2] = 0xFF;
        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>
    /// Creates a valid JPEG containing an APP1 EXIF/GPS metadata segment right after SOI (FF D8)
    /// so tests can confirm SkiaPhotoSanitizer strips EXIF and GPS tags on upload.
    /// </summary>
    private static string CreateJpegWithExifGps(string path)
    {
        var basePath = Path.Combine(Path.GetDirectoryName(path)!, "exif-base.jpg");
        CreateImage(basePath, SKEncodedImageFormat.Jpeg, SKColors.Coral, 180, 120);
        var jpeg = File.ReadAllBytes(basePath);
        File.Delete(basePath);

        // Minimal APP1 marker carrying identifiable EXIF + GPS + camera strings.
        var payload = Encoding.ASCII.GetBytes("Exif\0\0MM\0*\0\0\0\x08GPS_LAT_14_31_N_CAMERA_PHONE_MODEL");
        var segmentLength = payload.Length + 2;
        using var ms = new MemoryStream(jpeg.Length + segmentLength + 2);
        ms.Write(jpeg, 0, 2); // SOI: FF D8
        ms.WriteByte(0xFF);
        ms.WriteByte(0xE1); // APP1
        ms.WriteByte((byte)(segmentLength >> 8));
        ms.WriteByte((byte)(segmentLength & 0xFF));
        ms.Write(payload, 0, payload.Length);
        ms.Write(jpeg, 2, jpeg.Length - 2);
        File.WriteAllBytes(path, ms.ToArray());
        return path;
    }

    private static string CreateMinimalPdf(string path)
    {
        const string body = "%PDF-1.4\n"
            + "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n"
            + "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n"
            + "3 0 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>\nendobj\n"
            + "xref\n0 4\n0000000000 65535 f \n0000000009 00000 n \n0000000058 00000 n \n0000000115 00000 n \n"
            + "trailer\n<< /Size 4 /Root 1 0 R >>\nstartxref\n190\n%%EOF\n";
        File.WriteAllText(path, body, Encoding.ASCII);
        return path;
    }

    public void Dispose()
    {
        if (Directory.Exists(DirectoryPath))
        {
            try { Directory.Delete(DirectoryPath, recursive: true); } catch { /* best-effort cleanup */ }
        }
    }
}
