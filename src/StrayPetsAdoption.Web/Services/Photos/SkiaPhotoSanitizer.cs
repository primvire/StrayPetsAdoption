using SkiaSharp;

namespace StrayPetsAdoption.Web.Services.Photos;

public class SkiaPhotoSanitizer : IPhotoSanitizer
{
    private const long MaxPixels = 40_000_000;
    private const int MaxSide = 2048;
    private const int Quality = 85;

    // Decoding can take up to 160 MB per photo, so only a couple run at once.
    private readonly SemaphoreSlim _decoding = new(2);

    public async Task<SanitizedPhoto?> SanitizeAsync(Stream photo)
    {
        using var buffer = new MemoryStream();
        await photo.CopyToAsync(buffer);

        await _decoding.WaitAsync();
        try
        {
            return Sanitize(buffer.ToArray());
        }
        finally
        {
            _decoding.Release();
        }
    }

    private static SanitizedPhoto? Sanitize(byte[] content)
    {
        if (!HasSupportedSignature(content))
        {
            return null;
        }

        using var data = SKData.CreateCopy(content);
        using var codec = SKCodec.Create(data);
        if (codec is null || GetExtension(codec.EncodedFormat) is not { } extension)
        {
            return null;
        }

        // The header is checked before any pixel memory is allocated (decompression bombs).
        var size = codec.Info.Size;
        if (size.Width <= 0 || size.Height <= 0 || (long)size.Width * size.Height > MaxPixels)
        {
            return null;
        }

        using var colorSpace = SKColorSpace.CreateSrgb();
        using var decoded = new SKBitmap(
            new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul, colorSpace));
        if (codec.GetPixels(decoded.Info, decoded.GetPixels()) != SKCodecResult.Success)
        {
            return null;
        }

        using var upright = Redraw(decoded, codec.EncodedOrigin);
        using var encoded = upright.Encode(codec.EncodedFormat, Quality);
        return encoded is null ? null : new SanitizedPhoto(encoded.ToArray(), extension);
    }

    /// <summary>Applies the EXIF rotation to the pixels (the tag itself is lost) and shrinks oversized photos.</summary>
    private static SKBitmap Redraw(SKBitmap source, SKEncodedOrigin origin)
    {
        int w = source.Width, h = source.Height;
        var swapsSides = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = swapsSides ? (h, w) : (w, h);
        var scale = Math.Min(1f, MaxSide / (float)Math.Max(width, height));

        var target = new SKBitmap(new SKImageInfo(
            Math.Max(1, (int)(width * scale)), Math.Max(1, (int)(height * scale)),
            source.ColorType, source.AlphaType, source.ColorSpace));
        using var canvas = new SKCanvas(target);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(target.Width / (float)width, target.Height / (float)height);

        // Rows are x and y outputs: x = a*srcX + c*srcY + tx, y = b*srcX + d*srcY + ty.
        var (a, c, tx, b, d, ty) = origin switch
        {
            SKEncodedOrigin.TopRight => (-1, 0, w, 0, 1, 0),
            SKEncodedOrigin.BottomRight => (-1, 0, w, 0, -1, h),
            SKEncodedOrigin.BottomLeft => (1, 0, 0, 0, -1, h),
            SKEncodedOrigin.LeftTop => (0, 1, 0, 1, 0, 0),
            SKEncodedOrigin.RightTop => (0, -1, h, 1, 0, 0),
            SKEncodedOrigin.RightBottom => (0, -1, h, -1, 0, w),
            SKEncodedOrigin.LeftBottom => (0, 1, 0, -1, 0, w),
            _ => (1, 0, 0, 0, 1, 0),
        };
        canvas.Concat(new SKMatrix(a, c, tx, b, d, ty, 0, 0, 1));

        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        using var image = SKImage.FromBitmap(source);
        canvas.DrawImage(image, 0, 0, sampling);
        canvas.Flush();

        return target;
    }

    private static string? GetExtension(SKEncodedImageFormat format) => format switch
    {
        SKEncodedImageFormat.Jpeg => ".jpg",
        SKEncodedImageFormat.Png => ".png",
        SKEncodedImageFormat.Webp => ".webp",
        _ => null,
    };

    /// <summary>Keeps every other image format away from the native decoder.</summary>
    private static bool HasSupportedSignature(ReadOnlySpan<byte> content) =>
        content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])
        || content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
        || (content.Length >= 12 && content.StartsWith("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8));
}
