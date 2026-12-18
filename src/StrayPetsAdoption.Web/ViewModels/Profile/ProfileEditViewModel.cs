using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.Validation;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class ProfileEditViewModel : IValidatableObject
{
    [StringLength(ProfileLimits.Bio), Display(Name = "About me")]
    public string? Bio { get; set; }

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

    // Address: names from the PSGC lists, or typed when JavaScript is off. Any leading levels may be given.
    [StringLength(100)]
    public string? Region { get; set; }

    [StringLength(100), Display(Name = "Province or NCR district")]
    public string? Province { get; set; }

    [StringLength(ProfileLimits.City), Display(Name = "City or municipality")]
    public string? CityOrMunicipality { get; set; }

    [StringLength(150)]
    public string? Barangay { get; set; }

    [StringLength(200), Display(Name = "House number, street, subdivision")]
    public string? StreetAddress { get; set; }

    [PhilippineZipCode, Display(Name = "ZIP code")]
    public string? PostalCode { get; set; }

    /// <summary>
    /// True while the ZIP code is one a PHLPost hint filled in and the member has not edited. Posted back with the
    /// form, so a returned form (validation errors) and the hint script both know a typed code from a suggested one.
    /// </summary>
    public bool PostalCodeFromHint { get; set; }

    [StringLength(PhilippineMobileNumber.Length, MinimumLength = PhilippineMobileNumber.Length, ErrorMessage = PhilippineMobileNumber.InvalidMessage), Display(Name = "Contact number")]
    [RegularExpression(PhilippineMobileNumber.Pattern, ErrorMessage = PhilippineMobileNumber.InvalidMessage)]
    public string? ContactNumber { get; set; }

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

    /// <summary>
    /// Fills an empty ZIP code from the PHLPost hint for the saved city, marked as from the hint; see
    /// <see cref="PostalCodeAdvice.PrefillEmpty"/>. Only once a barangay is chosen: a profile cannot save a ZIP code
    /// without one, so filling it earlier would stop the member saving an unrelated change.
    /// </summary>
    public void ApplyPostalCodeHint(IPostalCodeHintService hints)
    {
        if (!string.IsNullOrWhiteSpace(Barangay) && PostalCodeAdvice.PrefillEmpty(PostalCode, hints.ForPlace(Region, Province, CityOrMunicipality)) is { } zipCode)
        {
            (PostalCode, PostalCodeFromHint) = (zipCode, true);
        }
    }

    public static ProfileEditViewModel From(ApplicationUser user, UserProfile? profile)
    {
        var model = new ProfileEditViewModel
        {
            Bio = profile?.Bio,
            ServiceArea = profile?.ServiceArea,
            FacebookUrl = profile?.FacebookUrl,
            InstagramUrl = profile?.InstagramUrl,
            TikTokUrl = profile?.TikTokUrl,
            WebsiteUrl = profile?.WebsiteUrl,
            Region = profile?.Region,
            Province = profile?.Province,
            CityOrMunicipality = profile?.CityOrMunicipality,
            Barangay = profile?.Barangay,
            StreetAddress = profile?.StreetAddress,
            PostalCode = profile?.PostalCode,
            ContactNumber = profile?.ContactNumber,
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
    }

    public ProfileDetails ToDetails() => new(Bio, ServiceArea, FacebookUrl, InstagramUrl, TikTokUrl, WebsiteUrl)
    {
        Address = new PhilippineAddress(
            Region?.Trim() ?? string.Empty,
            Province?.Trim() ?? string.Empty,
            CityOrMunicipality?.Trim() ?? string.Empty,
            Barangay?.Trim() ?? string.Empty,
            StreetAddress?.Trim() ?? string.Empty,
            PhilippineZipCode.Normalize(PostalCode) ?? string.Empty),
        ContactNumber = ContactNumber,
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(PostalCode) && !PhlPostZipCodes.IsValidForRegion(PostalCode, Region, out var zipError))
        {
            yield return new ValidationResult(zipError!, [nameof(PostalCode)]);
        }
    }
}
