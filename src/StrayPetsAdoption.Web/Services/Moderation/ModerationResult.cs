namespace StrayPetsAdoption.Web.Services.Moderation;

public enum ModerationResult
{
    Success,
    NotFound,
    NotAllowed,

    /// <summary>The item changed since the administrator opened it.</summary>
    Conflict,

    /// <summary>The listing's region, province and city or municipality do not belong together.</summary>
    InvalidLocation,
}
