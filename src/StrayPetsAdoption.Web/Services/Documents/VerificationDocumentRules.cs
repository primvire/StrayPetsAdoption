using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Documents;

/// <summary>
/// What each kind of verification document may be, and how to say so when an upload is refused. Storage and the
/// upload forms read the same rules, so the browser hint, the form check and the stored file cannot disagree.
/// </summary>
public sealed record VerificationDocumentRules(string Name, bool AllowsPdf)
{
    public const long MaxBytes = 10 * 1024 * 1024;

    /// <summary>The image formats every document may be; they are re-encoded before storage.</summary>
    public static IReadOnlyList<string> ImageExtensions { get; } = [".jpg", ".jpeg", ".png", ".webp"];

    public static IReadOnlyList<string> ImageContentTypes { get; } = ["image/jpeg", "image/png", "image/webp"];

    /// <summary>The value for an upload input's <c>accept</c> attribute.</summary>
    public string Accept => string.Join(",", AllowsPdf ? [.. ImageContentTypes, "application/pdf"] : ImageContentTypes);

    public string TooLargeMessage => $"{Capitalized} must not be empty or larger than 10 MB.";

    public string WrongTypeMessage => AllowsPdf
        ? $"{Capitalized} must be a PDF or a valid JPEG, PNG or WebP image."
        : $"{Capitalized} must be a valid JPEG, PNG or WebP image.";

    private string Capitalized => char.ToUpperInvariant(Name[0]) + Name[1..];

    public static VerificationDocumentRules For(VerificationDocumentType type) => type switch
    {
        VerificationDocumentType.ValidId => ValidId,
        VerificationDocumentType.IdSelfie => IdSelfie,
        VerificationDocumentType.ShelterCertificate => ShelterCertificate,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown verification document."),
    };

    public static VerificationDocumentRules ValidId { get; } = new("the ID", AllowsPdf: false);

    public static VerificationDocumentRules IdSelfie { get; } = new("the photo of you holding your ID", AllowsPdf: false);

    public static VerificationDocumentRules ShelterCertificate { get; } = new("the certificate", AllowsPdf: true);
}
