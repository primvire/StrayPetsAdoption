using StrayPetsAdoption.Web.Models.Common;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>
/// The public, member-editable part of an account, one per user. Identity and verification data stay on
/// <see cref="ApplicationUser"/>; the email address is never part of a profile.
/// </summary>
public class UserProfile : IHasUpdatedAt
{
    public required string UserId { get; init; }

    public ApplicationUser? User { get; private set; }

    public string? Bio { get; set; }

    /// <summary>A server-generated <c>/uploads/avatars/...</c> address, never one supplied by the member.</summary>
    public string? AvatarUrl { get; set; }

    public string? City { get; set; }

    /// <summary>Rescuers and shelters only: the areas they rescue in or serve.</summary>
    public string? ServiceArea { get; set; }

    public string? FacebookUrl { get; set; }

    public string? InstagramUrl { get; set; }

    public string? TikTokUrl { get; set; }

    public string? WebsiteUrl { get; set; }

    public DateTimeOffset UpdatedAt { get; private set; }
}
