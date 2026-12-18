using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

public class PetFormViewModel
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public PetSpecies? Species { get; set; }

    [StringLength(100)]
    public string? Breed { get; set; }

    /// <summary>Required for a Known or Estimated age (see <see cref="ValidateListing"/>); cleared for an Unknown one.</summary>
    [Range(0, PetSearchCriteria.MaxAge), Display(Name = "Age (months)")]
    public int? AgeMonths { get; set; }

    /// <summary>Must fit <see cref="Species"/>: <see cref="PetAge.GroupsFor"/>.</summary>
    [Required(ErrorMessage = "Choose an age group, or Unknown."), Display(Name = "Age group")]
    public PetAgeGroup? AgeGroup { get; set; }

    [Required(ErrorMessage = "Choose whether the age is known, estimated or unknown."), Display(Name = "Age information")]
    public AgeInformation? AgeInformation { get; set; } = Models.Enums.AgeInformation.Known;

    [Required]
    public PetSex? Sex { get; set; }

    [Required]
    public PetSize? Size { get; set; }

    [Required, StringLength(250), Display(Name = "Health summary")]
    public string HealthStatus { get; set; } = string.Empty;

    [Required, StringLength(4000), Display(Name = "Story")]
    public string Story { get; set; } = string.Empty;

    // Location, from the PSGC lists (typed when JavaScript is off). Stored as "City, Province" for browsing.
    [Required(ErrorMessage = "Choose the region."), StringLength(100)]
    public string Region { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose the province (or NCR district)."), StringLength(100), Display(Name = "Province or NCR district")]
    public string Province { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose the city or municipality."), StringLength(100), Display(Name = "City or municipality")]
    public string CityOrMunicipality { get; set; } = string.Empty;

    /// <summary>Ticked personality traits; combined into one flags value.</summary>
    [Display(Name = "Personality")]
    public List<PersonalityTraits> Traits { get; set; } = [];

    [Display(Name = "Spayed or neutered")]
    public bool IsSpayedNeutered { get; set; }

    [Display(Name = "Vaccinations")]
    public VaccinationStatus VaccinationStatus { get; set; }

    [Display(Name = "FIV/FeLV test (cats)")]
    public FivFelvStatus FivFelvStatus { get; set; }

    [StringLength(1000), Display(Name = "Medical notes")]
    public string? MedicalNotes { get; set; }

    /// <summary>The listing's version when the form was opened, in Base64; empty for a new listing.</summary>
    public string? RowVersion { get; set; }

    public void CopyFrom(Pet pet)
    {
        Name = pet.Name;
        Species = pet.Species;
        Breed = pet.Breed;
        AgeMonths = pet.AgeMonths;
        AgeGroup = pet.AgeGroup;
        AgeInformation = pet.AgeInformation;
        Sex = pet.Sex;
        Size = pet.Size;
        HealthStatus = pet.HealthStatus;
        Story = pet.Story;
        Region = pet.Region ?? string.Empty;
        Province = pet.Province ?? string.Empty;
        CityOrMunicipality = pet.CityOrMunicipality ?? string.Empty;
        Traits = Enum.GetValues<PersonalityTraits>().Where(t => t != PersonalityTraits.None && pet.PersonalityTraits.HasFlag(t)).ToList();
        IsSpayedNeutered = pet.IsSpayedNeutered;
        VaccinationStatus = pet.VaccinationStatus;
        FivFelvStatus = pet.FivFelvStatus;
        MedicalNotes = pet.MedicalNotes;
        RowVersion = Convert.ToBase64String(pet.RowVersion);
    }

    /// <summary>
    /// The checks that span fields, run after model binding. The age group must fit the species, and a Known or
    /// Estimated age needs its months; an Unknown age drops any months typed. A draft may leave the health summary,
    /// story, location and months empty (what is filled in is still checked); everything else is required as usual.
    /// </summary>
    public void ValidateListing(ModelStateDictionary modelState, bool isDraft)
    {
        if (isDraft)
        {
            RelaxIfEmpty(modelState, nameof(HealthStatus), HealthStatus);
            RelaxIfEmpty(modelState, nameof(Story), Story);
            RelaxIfEmpty(modelState, nameof(Region), Region);
            RelaxIfEmpty(modelState, nameof(Province), Province);
            RelaxIfEmpty(modelState, nameof(CityOrMunicipality), CityOrMunicipality);
        }

        if (Species is { } species && AgeGroup is { } group && !PetAge.Fits(species, group))
        {
            modelState.AddModelError(nameof(AgeGroup), PetAge.MismatchMessage(species));
        }

        if (AgeInformation == Models.Enums.AgeInformation.Unknown)
        {
            // Nothing to give: whatever was in the box is dropped, with any error it had.
            AgeMonths = null;
            modelState.Remove(nameof(AgeMonths));
        }
        else if (AgeInformation is { } information && AgeMonths is null && !isDraft
            && modelState.GetValidationState(nameof(AgeMonths)) != ModelValidationState.Invalid)
        {
            modelState.AddModelError(nameof(AgeMonths), PetAge.MonthsRequiredMessage(information));
        }
    }

    private static void RelaxIfEmpty(ModelStateDictionary modelState, string key, string? value)
    {
        // Empty means the only possible error is "required"; a too-long value keeps its error.
        if (string.IsNullOrWhiteSpace(value))
        {
            modelState.Remove(key);
        }
    }

    /// <summary>A missing or altered value never matches, so the save is refused as a conflict.</summary>
    public byte[] GetRowVersion()
    {
        try
        {
            return Convert.FromBase64String(RowVersion ?? string.Empty);
        }
        catch (FormatException)
        {
            return [];
        }
    }

    /// <summary>Call only when model validation has passed. Unknown trait values are ignored.</summary>
    public PetDetails ToDetails() => new(
        Name.Trim(),
        Species!.Value,
        string.IsNullOrWhiteSpace(Breed) ? null : Breed.Trim(),
        AgeInformation == Models.Enums.AgeInformation.Unknown ? null : AgeMonths,
        Sex!.Value,
        Size!.Value,
        HealthStatus?.Trim() ?? string.Empty,
        Story?.Trim() ?? string.Empty,
        Services.Pets.PetLocation.Describe(CityOrMunicipality?.Trim() ?? string.Empty, Province?.Trim() ?? string.Empty))
    {
        AgeGroup = AgeGroup is { } group && Enum.IsDefined(group) ? group : PetAgeGroup.Unknown,
        AgeInformation = AgeInformation is { } information && Enum.IsDefined(information) ? information : Models.Enums.AgeInformation.Known,
        Region = Region?.Trim(),
        Province = Province?.Trim(),
        CityOrMunicipality = CityOrMunicipality?.Trim(),
        PersonalityTraits = Traits.Where(Enum.IsDefined).Aggregate(PersonalityTraits.None, (all, trait) => all | trait),
        IsSpayedNeutered = IsSpayedNeutered,
        VaccinationStatus = Defined(VaccinationStatus),
        FivFelvStatus = Defined(FivFelvStatus),
        MedicalNotes = string.IsNullOrWhiteSpace(MedicalNotes) ? null : MedicalNotes.Trim(),
    };

    private static T Defined<T>(T value)
        where T : struct, Enum => Enum.IsDefined(value) ? value : default;
}
