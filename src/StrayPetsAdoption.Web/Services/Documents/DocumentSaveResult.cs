namespace StrayPetsAdoption.Web.Services.Documents;

/// <summary>Exactly one of <see cref="FileName"/> and <see cref="Error"/> is set.</summary>
public record DocumentSaveResult
{
    private DocumentSaveResult()
    {
    }

    public string? FileName { get; private init; }

    public string? Error { get; private init; }

    public static DocumentSaveResult Saved(string fileName) => new() { FileName = fileName };

    public static DocumentSaveResult Invalid(string error) => new() { Error = error };
}
