namespace StrayPetsAdoption.Web.Services.Pets;

public record PetSaveResult(int? PetId, string? PhotoError = null, bool IsUnverified = false, bool IsConflict = false)
{
    public static PetSaveResult NotFound { get; } = new(PetId: null);

    /// <summary>The account may not publish listings until it is verified.</summary>
    public static PetSaveResult Unverified { get; } = new(PetId: null, IsUnverified: true);

    /// <summary>Someone else changed the listing after the form was opened; nothing was saved.</summary>
    public static PetSaveResult Conflict { get; } = new(PetId: null, IsConflict: true);

    public static PetSaveResult InvalidPhoto(string error) => new(null, error);
}

public enum PetDeleteResult
{
    NotFound,
    HasPendingApplications,
    Archived,
    Deleted,
}
