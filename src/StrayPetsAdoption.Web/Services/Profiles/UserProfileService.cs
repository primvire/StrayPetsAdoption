using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Profiles;

public class UserProfileService(ApplicationDbContext db, IPhotoStorage photos, IPhilippineAddressDirectory addresses)
    : IUserProfileService
{
    public async Task<(ApplicationUser User, UserProfile? Profile)?> FindForEditAsync(string userId)
    {
        var user = await db.Users.AsNoTracking().Include(u => u.Profile).SingleOrDefaultAsync(u => u.Id == userId);
        return user is null ? null : (user, user.Profile);
    }

    public async Task<ProfileSaveResult> UpdateAsync(string userId, ProfileDetails details, IFormFile? avatar, bool removeAvatar)
    {
        var user = await db.Users.Include(u => u.Profile).SingleOrDefaultAsync(u => u.Id == userId);
        if (user is null || user.Role is null)
        {
            return ProfileSaveResult.NotFound;
        }

        if (CheckLinks(details) is { } linkError)
        {
            return new ProfileSaveResult(linkError);
        }

        var address = details.Address;
        var place = addresses.ResolvePlace(address.Region, address.Province, address.CityOrMunicipality, address.Barangay);
        if (place is null)
        {
            return new ProfileSaveResult(AddressMessages.Mismatch);
        }

        var street = Clean(address.StreetAddress, 200);
        // Normalized (spaces removed, digits made ASCII) before it is checked and stored.
        var postalCode = PhilippineZipCode.Normalize(address.PostalCode);
        string? zipError = AddressMessages.PostalCode;
        if (postalCode is not null && (!PhilippineZipCode.IsValid(postalCode) || !PhlPostZipCodes.IsValidForRegion(postalCode, place.Region, out zipError)))
        {
            return new ProfileSaveResult(zipError!);
        }

        if (place.Barangay is null && (street is not null || postalCode is not null))
        {
            return new ProfileSaveResult("Choose your barangay before adding a street address or postal code.");
        }

        string? newAvatar = null;
        if (avatar is not null)
        {
            var upload = await photos.SaveAsync(avatar, PhotoCategory.Avatars);
            if (upload.Error is not null)
            {
                return new ProfileSaveResult(upload.Error);
            }

            newAvatar = upload.Url;
        }

        var profile = user.Profile ?? db.UserProfiles.Add(new UserProfile { UserId = userId }).Entity;
        var oldAvatar = profile.AvatarUrl;

        profile.Bio = Clean(details.Bio, ProfileLimits.Bio);
        profile.Region = place.Region;
        profile.Province = place.Province;
        profile.CityOrMunicipality = place.CityOrMunicipality;
        profile.Barangay = place.Barangay;
        profile.StreetAddress = street;
        profile.PostalCode = postalCode;
        profile.ContactNumber = Clean(details.ContactNumber, 30);
        profile.ServiceArea = user.Role is UserRole.Rescuer or UserRole.Shelter
            ? Clean(details.ServiceArea, ProfileLimits.ServiceArea)
            : null;
        profile.FacebookUrl = ProfileLinks.Normalize(details.FacebookUrl, ProfileLinks.Facebook);
        profile.InstagramUrl = ProfileLinks.Normalize(details.InstagramUrl, ProfileLinks.Instagram);
        profile.TikTokUrl = ProfileLinks.Normalize(details.TikTokUrl, ProfileLinks.TikTok);
        profile.WebsiteUrl = ProfileLinks.Normalize(details.WebsiteUrl);
        profile.AvatarUrl = newAvatar ?? (removeAvatar ? null : oldAvatar);

        try
        {
            await db.SaveChangesAsync();
        }
        catch
        {
            photos.Delete(newAvatar);
            throw;
        }

        // Only after the save, so a failed save never leaves the profile pointing at a deleted file.
        if (oldAvatar is not null && profile.AvatarUrl != oldAvatar)
        {
            photos.Delete(oldAvatar);
        }

        return ProfileSaveResult.Saved;
    }

    public async Task<PublicProfile?> FindPublicAsync(string userId)
    {
        var user = await db.Users
            .AsNoTracking()
            .Include(u => u.Profile)
            .SingleOrDefaultAsync(u => u.Id == userId && u.Role != null && u.EmailConfirmed && !u.IsSuspended);
        if (user is null)
        {
            return null;
        }

        var profile = user.Profile;
        return new PublicProfile(
            user.Id,
            user.DisplayName,
            user.Role!.Value,
            user.VerifiedBadge,
            user.CreatedAt,
            profile?.Bio,
            profile?.AvatarUrl,
            profile?.CityOrMunicipality is null ? null : $"{profile.CityOrMunicipality}, {profile.Province}",
            profile?.ServiceArea,
            profile?.FacebookUrl,
            profile?.InstagramUrl,
            profile?.TikTokUrl,
            profile?.WebsiteUrl);
    }

    /// <summary>Every link must be empty or a valid https:// address on the expected site.</summary>
    private static string? CheckLinks(ProfileDetails details)
    {
        (string? Value, string Name, string[] Hosts)[] links =
        [
            (details.FacebookUrl, "Facebook", ProfileLinks.Facebook),
            (details.InstagramUrl, "Instagram", ProfileLinks.Instagram),
            (details.TikTokUrl, "TikTok", ProfileLinks.TikTok),
            (details.WebsiteUrl, "Website", []),
        ];

        foreach (var (value, name, hosts) in links)
        {
            if (!string.IsNullOrWhiteSpace(value) && ProfileLinks.Normalize(value, hosts) is null)
            {
                return $"The {name} link must be an https:// address{(hosts.Length > 0 ? $" on {hosts[0]}" : string.Empty)}.";
            }
        }

        return null;
    }

    private static string? Clean(string? text, int maxLength)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
