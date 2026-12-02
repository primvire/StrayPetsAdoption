using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Profiles;

/// <summary>Member profiles. Members change only their own; anyone may read the public part.</summary>
public interface IUserProfileService
{
    /// <summary>The member and their profile, which is null until first saved.</summary>
    Task<(ApplicationUser User, UserProfile? Profile)?> FindForEditAsync(string userId);

    /// <summary>
    /// Saves the signed-in member's own profile. A new avatar replaces the old one; <paramref name="removeAvatar"/>
    /// deletes it. The service area is kept only for rescuers and shelters.
    /// </summary>
    Task<ProfileSaveResult> UpdateAsync(string userId, ProfileDetails details, IFormFile? avatar, bool removeAvatar);

    /// <summary>Null for unknown, unconfirmed, suspended and administrator accounts, so their pages are 404s.</summary>
    Task<PublicProfile?> FindPublicAsync(string userId);
}
