namespace StrayPetsAdoption.Web.Services.Pets;

public record PetSaveResult(int? PetId, string? PhotoError = null)
{
    public static PetSaveResult NotFound { get; } = new(PetId: null);

    public static PetSaveResult InvalidPhoto(string error) => new(null, error);
}

public enum PetDeleteResult
{
    NotFound,
    HasPendingApplications,
    Archived,
    Deleted,
}
