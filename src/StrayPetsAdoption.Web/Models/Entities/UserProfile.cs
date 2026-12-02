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

    // Address, from the PSGC lists; it may stop at any level. Only the city or municipality and province are
    // public; the rest pre-fills adoption applications.
    public string? Region { get; set; }

    public string? Province { get; set; }

    public string? CityOrMunicipality { get; set; }

    public string? Barangay { get; set; }

    public string? StreetAddress { get; set; }

    public string? PostalCode { get; set; }

    /// <summary>Private: pre-fills adoption applications and is never shown on the public page.</summary>
    public string? ContactNumber { get; set; }

    public bool HasAddress => Region is not null;

    /// <summary>Rescuers and shelters only: the areas they rescue in or serve.</summary>
    public string? ServiceArea { get; set; }

    public string? FacebookUrl { get; set; }

    public string? InstagramUrl { get; set; }

    public string? TikTokUrl { get; set; }

    public string? WebsiteUrl { get; set; }

    public DateTimeOffset UpdatedAt { get; private set; }
}
