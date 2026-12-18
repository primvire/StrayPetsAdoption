using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;

namespace StrayPetsAdoption.Web.ViewModels.Applications;

public class ApplicationFormViewModel : IValidatableObject
{
    /// <summary>Edit only; set by the controller.</summary>
    [ValidateNever]
    public int? ApplicationId { get; set; }

    public int PetId { get; set; }

    /// <summary>Display only; set by the controller.</summary>
    [ValidateNever]
    public string PetName { get; set; } = string.Empty;

    [Required, StringLength(2000), Display(Name = "Why do you want to adopt this pet?")]
    public string Reason { get; set; } = string.Empty;

    [Required, StringLength(1000), Display(Name = "Describe your living situation")]
    public string LivingSituation { get; set; } = string.Empty;

    [StringLength(500), Display(Name = "Other pets (optional)")]
    public string? OtherPets { get; set; }

    [Required(ErrorMessage = PhilippineMobileNumber.RequiredMessage), StringLength(PhilippineMobileNumber.Length, MinimumLength = PhilippineMobileNumber.Length, ErrorMessage = PhilippineMobileNumber.InvalidMessage), Display(Name = "Contact number")]
    [RegularExpression(PhilippineMobileNumber.Pattern, ErrorMessage = PhilippineMobileNumber.InvalidMessage)]
    public string ContactNumber { get; set; } = string.Empty;

    // Names, not codes: the dropdowns send the official spelling, and the plain text boxes shown without
    // JavaScript accept the same names. The service checks them against the PSGC list.
    [Required(ErrorMessage = "Choose your region."), StringLength(100)]
    public string Region { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose your province (or NCR district)."), StringLength(100), Display(Name = "Province or NCR district")]
    public string Province { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose your city or municipality."), StringLength(100), Display(Name = "City or municipality")]
    public string CityOrMunicipality { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose your barangay."), StringLength(150)]
    public string Barangay { get; set; } = string.Empty;

    [Required, StringLength(200), Display(Name = "House number, street, subdivision")]
    public string StreetAddress { get; set; } = string.Empty;

    [Required(ErrorMessage = PhilippineZipCode.Message), PhilippineZipCode, Display(Name = "ZIP code")]
    public string PostalCode { get; set; } = string.Empty;

    /// <summary>
    /// True while the ZIP code is one a PHLPost hint filled in and the member has not edited. Posted back with the
    /// form, so a returned form (validation errors) and the hint script both know a typed code from a suggested one.
    /// </summary>
    public bool PostalCodeFromHint { get; set; }

    [Display(Name = "Save this address to my profile")]
    public bool SaveToProfile { get; set; }

    /// <summary>
    /// Fills empty fields from the profile, or else the last application. The save-to-profile box starts ticked when
    /// the profile has no address yet.
    /// </summary>
    public void Prefill(ApplicationPrefill prefill)
    {
        if (string.IsNullOrEmpty(ContactNumber))
        {
            ContactNumber = prefill.ContactNumber ?? string.Empty;
        }

        if (prefill.Address is { } address && string.IsNullOrEmpty(Region))
        {
            (Region, Province, CityOrMunicipality, Barangay, StreetAddress, PostalCode) =
                (address.Region, address.Province, address.CityOrMunicipality, address.Barangay, address.StreetAddress, address.PostalCode);
        }

        SaveToProfile = !prefill.ProfileHasAddress;
    }

    /// <summary>
    /// Fills an empty ZIP code from the PHLPost hint for the prefilled city, marked as from the hint so the member
    /// sees it is a suggestion and the script may update it if they change the city. A code already there is kept.
    /// </summary>
    public void ApplyPostalCodeHint(IPostalCodeHintService hints)
    {
        if (PostalCodeAdvice.PrefillEmpty(PostalCode, hints.ForPlace(Region, Province, CityOrMunicipality)) is { } zipCode)
        {
            (PostalCode, PostalCodeFromHint) = (zipCode, true);
        }
    }

    /// <summary>Copies an existing pending application into the form for editing.</summary>
    public void CopyFrom(AdoptionApplication application)
    {
        ApplicationId = application.Id;
        PetId = application.PetId;
        PetName = application.Pet?.Name ?? string.Empty;
        Reason = application.Reason;
        LivingSituation = application.LivingSituation;
        OtherPets = application.OtherPets;
        ContactNumber = application.ContactNumber;
        Region = application.Region ?? string.Empty;
        Province = application.Province ?? string.Empty;
        CityOrMunicipality = application.CityOrMunicipality ?? string.Empty;
        Barangay = application.Barangay ?? string.Empty;
        StreetAddress = application.StreetAddress ?? string.Empty;
        PostalCode = application.PostalCode ?? string.Empty;
        SaveToProfile = false;
    }

    /// <summary>Call only when model validation has passed.</summary>
    public ApplicationDetails ToDetails() => new(
        Reason.Trim(),
        LivingSituation.Trim(),
        string.IsNullOrWhiteSpace(OtherPets) ? null : OtherPets.Trim(),
        ContactNumber.Trim(),
        new PhilippineAddress(Region.Trim(), Province.Trim(), CityOrMunicipality.Trim(), Barangay.Trim(), StreetAddress.Trim(), PhilippineZipCode.Normalize(PostalCode) ?? string.Empty))
    {
        SaveToProfile = SaveToProfile,
    };

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(PostalCode) && !PhlPostZipCodes.IsValidForRegion(PostalCode, Region, out var zipError))
        {
            yield return new ValidationResult(zipError!, [nameof(PostalCode)]);
        }
    }
}
