using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.Validation;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class ProfileEditViewModel
{
    [StringLength(ProfileLimits.Bio), Display(Name = "About me")]
    public string? Bio { get; set; }

    [StringLength(ProfileLimits.City), Display(Name = "City or municipality")]
    public string? City { get; set; }

    [StringLength(ProfileLimits.ServiceArea), Display(Name = "Service area (where you rescue or serve)")]
    public string? ServiceArea { get; set; }

    [ProfileLink("facebook.com", "fb.com"), Display(Name = "Facebook")]
    public string? FacebookUrl { get; set; }

    [ProfileLink("instagram.com"), Display(Name = "Instagram")]
    public string? InstagramUrl { get; set; }

    [ProfileLink("tiktok.com"), Display(Name = "TikTok")]
    public string? TikTokUrl { get; set; }

    [ProfileLink, Display(Name = "Website")]
    public string? WebsiteUrl { get; set; }

    [Display(Name = "Profile photo (JPEG, PNG or WebP, up to 5 MB)")]
    public IFormFile? Avatar { get; set; }

    [Display(Name = "Remove my profile photo")]
    public bool RemoveAvatar { get; set; }

    /// <summary>Display only; set by the controller.</summary>
    [ValidateNever]
    public string UserId { get; private set; } = string.Empty;

    /// <summary>Display only.</summary>
    [ValidateNever]
    public string? CurrentAvatarUrl { get; private set; }

    /// <summary>Display only: the service area applies to rescuers and shelters.</summary>
    [ValidateNever]
    public bool ManagesPets { get; private set; }

    /// <summary>Display only: changed through shelter verification, never here.</summary>
    [ValidateNever]
    public string? ShelterName { get; private set; }

    [ValidateNever]
    public bool HasPublicPage { get; private set; }

    public static ProfileEditViewModel From(ApplicationUser user, UserProfile? profile)
    {
        var model = new ProfileEditViewModel
        {
            Bio = profile?.Bio,
            City = profile?.City,
            ServiceArea = profile?.ServiceArea,
            FacebookUrl = profile?.FacebookUrl,
            InstagramUrl = profile?.InstagramUrl,
            TikTokUrl = profile?.TikTokUrl,
            WebsiteUrl = profile?.WebsiteUrl,
        };
        model.ShowDisplayValues(user, profile);
        return model;
    }

    public void ShowDisplayValues(ApplicationUser user, UserProfile? profile)
    {
        UserId = user.Id;
        CurrentAvatarUrl = profile?.AvatarUrl;
        ManagesPets = user.Role is UserRole.Rescuer or UserRole.Shelter;
        ShelterName = user.ShelterName;
        HasPublicPage = user.EmailConfirmed && !user.IsSuspended;
    }

    public ProfileDetails ToDetails() =>
        new(Bio, City, ServiceArea, FacebookUrl, InstagramUrl, TikTokUrl, WebsiteUrl);
}
