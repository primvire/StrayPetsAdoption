namespace StrayPetsAdoption.Web.Services.Photos;

/// <summary>Exactly one of <see cref="Url"/> and <see cref="Error"/> is set.</summary>
public record PhotoSaveResult
{
    private PhotoSaveResult()
    {
    }

    public string? Url { get; private init; }

    public string? Error { get; private init; }

    public static PhotoSaveResult Saved(string url) => new() { Url = url };

    public static PhotoSaveResult Invalid(string error) => new() { Error = error };
}
