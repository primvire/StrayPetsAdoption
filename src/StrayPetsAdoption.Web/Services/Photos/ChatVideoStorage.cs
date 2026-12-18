using StrayPetsAdoption.Web.Services.Storage;

namespace StrayPetsAdoption.Web.Services.Photos;

public record VideoSaveResult(string? Url, string? Error)
{
    public static VideoSaveResult Saved(string url) => new(url, null);

    public static VideoSaveResult Invalid(string error) => new(null, error);
}

public interface IChatVideoStorage
{
    Task<VideoSaveResult> SaveAsync(IFormFile file);

    void Delete(string? url);

    string? PrivateFilePath(string? url);
}

/// <summary>
/// Stores private chat videos outside wwwroot, validated by extension, size (up to 25 MB), and file header bytes.
/// Served only through MessagesController after verifying conversation access.
/// </summary>
public class LocalChatVideoStorage(StoragePaths paths, ILogger<LocalChatVideoStorage> logger) : IChatVideoStorage
{
    public const long MaxBytes = 25 * 1024 * 1024;
    public const string ChatVideoPath = "/messages/video/";

    private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp4"] = ".mp4",
        [".webm"] = ".webm",
        [".mov"] = ".mov",
    };

    public async Task<VideoSaveResult> SaveAsync(IFormFile file)
    {
        if (file.Length == 0)
        {
            return VideoSaveResult.Invalid("The video file is empty.");
        }

        if (file.Length > MaxBytes)
        {
            return VideoSaveResult.Invalid("The video must be 25 MB or smaller.");
        }

        var ext = Path.GetExtension(file.FileName);
        if (!AllowedExtensions.TryGetValue(ext, out var normalizedExt))
        {
            return VideoSaveResult.Invalid("The video must be an MP4, WebM or MOV file.");
        }

        var header = new byte[16];
        int bytesRead;
        await using (var probe = file.OpenReadStream())
        {
            bytesRead = await probe.ReadAsync(header.AsMemory(0, header.Length));
        }

        if (!HasValidVideoSignature(header, bytesRead, normalizedExt))
        {
            return VideoSaveResult.Invalid("The file does not appear to be a valid MP4, WebM or MOV video.");
        }

        Directory.CreateDirectory(paths.ChatVideos);
        var fileName = $"{Guid.NewGuid():N}{normalizedExt}";
        var fullPath = Path.Combine(paths.ChatVideos, fileName);

        await using (var input = file.OpenReadStream())
        await using (var output = File.Create(fullPath))
        {
            await input.CopyToAsync(output);
        }

        return VideoSaveResult.Saved(ChatVideoPath + fileName);
    }

    public void Delete(string? url)
    {
        var path = PrivateFilePath(url);
        if (path is null)
        {
            return;
        }

        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not delete chat video {Url}.", url);
        }
    }

    public string? PrivateFilePath(string? url)
    {
        if (url?.StartsWith(ChatVideoPath, StringComparison.OrdinalIgnoreCase) != true)
        {
            return null;
        }

        var name = Path.GetFileName(url);
        return name.Length == 0 ? null : Path.Combine(paths.ChatVideos, name);
    }

    /// <summary>Checks MP4/MOV ISO Base Media 'ftyp' box or WebM EBML header (1A 45 DF A3).</summary>
    public static bool HasValidVideoSignature(ReadOnlySpan<byte> header, int length, string extension)
    {
        if (length < 8)
        {
            return false;
        }

        if (extension.Equals(".webm", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0x1A && header[1] == 0x45 && header[2] == 0xDF && header[3] == 0xA3;
        }

        // MP4 / MOV ISO Base Media File Format: bytes 4..7 are ASCII "ftyp" (or "moov"/"mdat"/"wide"/"free" for some MOVs).
        var box = header.Slice(4, 4);
        return box.SequenceEqual("ftyp"u8)
            || box.SequenceEqual("moov"u8)
            || box.SequenceEqual("mdat"u8)
            || box.SequenceEqual("wide"u8)
            || box.SequenceEqual("free"u8);
    }
}
