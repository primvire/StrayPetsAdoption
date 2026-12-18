namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>What a listing save does to its review state.</summary>
public enum ListingSaveMode
{
    /// <summary>Leave the review state as it is (always the case for approved listings).</summary>
    Keep,

    /// <summary>Save as a draft: incomplete details are allowed and nothing is sent for review.</summary>
    Draft,

    /// <summary>Send for an administrator's review; the listing must be complete.</summary>
    Submit,
}

public record PetSaveResult(
    int? PetId, string? PhotoError = null, bool IsUnverified = false, bool IsConflict = false, bool IsInvalidLocation = false)
{
    /// <summary>Set when the listing was saved but could not be sent for review; lists what it still needs.</summary>
    public IReadOnlyList<string> MissingForReview { get; init; } = [];

    /// <summary>The listing's review state after the save.</summary>
    public Models.Enums.ListingStatus? ListingStatus { get; init; }

    /// <summary>The region, province and city or municipality are missing or do not belong together.</summary>
    public static PetSaveResult InvalidLocation { get; } = new(PetId: null, IsInvalidLocation: true);

    public static PetSaveResult NotFound { get; } = new(PetId: null);

    /// <summary>The account may not publish listings until it is verified.</summary>
    public static PetSaveResult Unverified { get; } = new(PetId: null, IsUnverified: true);

    /// <summary>Someone else changed the listing after the form was opened; nothing was saved.</summary>
    public static PetSaveResult Conflict { get; } = new(PetId: null, IsConflict: true);

    public static PetSaveResult InvalidPhoto(string error) => new(null, error);
}

/// <param name="Error">A message for the owner; null on success.</param>
public record PhotoChangeResult(bool Succeeded, string? Error = null, bool IsNotFound = false, bool IsUnverified = false)
{
    public static PhotoChangeResult Success { get; } = new(Succeeded: true);

    public static PhotoChangeResult NotFound { get; } = new(Succeeded: false, IsNotFound: true);

    public static PhotoChangeResult Unverified { get; } = new(Succeeded: false, IsUnverified: true);

    public static PhotoChangeResult Failed(string error) => new(Succeeded: false, error);
}

public enum PetDeleteResult
{
    NotFound,
    HasPendingApplications,
    Archived,
    Deleted,
}

public enum PetSubmitResult
{
    NotFound,
    Unverified,

    /// <summary>Required details are missing; see the result's messages.</summary>
    Incomplete,

    /// <summary>Already approved; there is nothing to submit.</summary>
    AlreadyPosted,
    Submitted,
}

public enum PetReuniteResult
{
    NotFound,
    Unverified,
    AlreadyClosed,
    Reunited,
}
