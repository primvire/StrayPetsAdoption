using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;

namespace StrayPetsAdoption.Web.Services.Profiles;

/// <summary>The fields a member edits. Links and the address are checked again by the service, whatever the caller did.</summary>
public record ProfileDetails(
    string? Bio,
    string? ServiceArea,
    string? FacebookUrl,
    string? InstagramUrl,
    string? TikTokUrl,
    string? WebsiteUrl)
{
    /// <summary>Any leading levels, from region down to barangay; street and postal code need a barangay.</summary>
    public PhilippineAddress Address { get; init; } = new(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

    public string? ContactNumber { get; init; }
}

/// <param name="Error">Null when the profile was saved.</param>
public record ProfileSaveResult(string? Error)
{
    public static ProfileSaveResult Saved { get; } = new(Error: null);

    public static ProfileSaveResult NotFound { get; } = new("Your account could not be found.");

    public bool Succeeded => Error is null;
}

/// <summary>What anyone may see about a member. It has no email, phone, street address or verification documents.</summary>
/// <param name="Location">The city or municipality and province, such as "City of Dasmariñas, Cavite".</param>
public record PublicProfile(
    string UserId,
    string DisplayName,
    UserRole Role,
    string? VerifiedBadge,
    DateTimeOffset MemberSince,
    string? Bio,
    string? AvatarUrl,
    string? Location,
    string? ServiceArea,
    string? FacebookUrl,
    string? InstagramUrl,
    string? TikTokUrl,
    string? WebsiteUrl);
