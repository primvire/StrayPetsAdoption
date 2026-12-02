using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Profiles;

/// <summary>The fields a member edits. Links are checked again by the service, whatever the caller did.</summary>
public record ProfileDetails(
    string? Bio,
    string? City,
    string? ServiceArea,
    string? FacebookUrl,
    string? InstagramUrl,
    string? TikTokUrl,
    string? WebsiteUrl);

/// <param name="Error">Null when the profile was saved.</param>
public record ProfileSaveResult(string? Error)
{
    public static ProfileSaveResult Saved { get; } = new(Error: null);

    public static ProfileSaveResult NotFound { get; } = new("Your account could not be found.");

    public bool Succeeded => Error is null;
}

/// <summary>What anyone may see about a member. It has no email, phone or verification documents.</summary>
public record PublicProfile(
    string UserId,
    string DisplayName,
    UserRole Role,
    string? VerifiedBadge,
    DateTimeOffset MemberSince,
    string? Bio,
    string? AvatarUrl,
    string? City,
    string? ServiceArea,
    string? FacebookUrl,
    string? InstagramUrl,
    string? TikTokUrl,
    string? WebsiteUrl);
