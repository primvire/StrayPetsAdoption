namespace StrayPetsAdoption.Web.Services.Moderation;

public enum ModerationResult
{
    Success,
    NotFound,
    NotAllowed,

    /// <summary>The item changed since the administrator opened it.</summary>
    Conflict,
}
