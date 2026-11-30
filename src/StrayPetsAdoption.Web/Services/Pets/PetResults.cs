namespace StrayPetsAdoption.Web.Services.Pets;

public record PetSaveResult(int? PetId, string? PhotoError = null, bool IsUnverified = false)
{
    public static PetSaveResult NotFound { get; } = new(PetId: null);

    /// <summary>The account may not publish listings until it is verified.</summary>
    public static PetSaveResult Unverified { get; } = new(PetId: null, IsUnverified: true);

    public static PetSaveResult InvalidPhoto(string error) => new(null, error);
}

public enum PetDeleteResult
{
    NotFound,
    HasPendingApplications,
    Archived,
    Deleted,
}
