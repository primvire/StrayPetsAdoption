using System.ComponentModel.DataAnnotations;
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

    [Required, Range(0, PetSearchCriteria.MaxAge), Display(Name = "Age (months)")]
    public int? AgeMonths { get; set; }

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

    [Display(Name = "Good with kids")]
    public Compatibility GoodWithKids { get; set; }

    [Display(Name = "Good with cats")]
    public Compatibility GoodWithCats { get; set; }

    [Display(Name = "Good with dogs")]
    public Compatibility GoodWithDogs { get; set; }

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
        Sex = pet.Sex;
        Size = pet.Size;
        HealthStatus = pet.HealthStatus;
        Story = pet.Story;
        Region = pet.Region ?? string.Empty;
        Province = pet.Province ?? string.Empty;
        CityOrMunicipality = pet.CityOrMunicipality ?? string.Empty;
        Traits = Enum.GetValues<PersonalityTraits>().Where(t => t != PersonalityTraits.None && pet.PersonalityTraits.HasFlag(t)).ToList();
        GoodWithKids = pet.GoodWithKids;
        GoodWithCats = pet.GoodWithCats;
        GoodWithDogs = pet.GoodWithDogs;
        IsSpayedNeutered = pet.IsSpayedNeutered;
        VaccinationStatus = pet.VaccinationStatus;
        FivFelvStatus = pet.FivFelvStatus;
        MedicalNotes = pet.MedicalNotes;
        RowVersion = Convert.ToBase64String(pet.RowVersion);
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
        AgeMonths!.Value,
        Sex!.Value,
        Size!.Value,
        HealthStatus.Trim(),
        Story.Trim(),
        Services.Pets.PetLocation.Describe(CityOrMunicipality.Trim(), Province.Trim()))
    {
        Region = Region.Trim(),
        Province = Province.Trim(),
        CityOrMunicipality = CityOrMunicipality.Trim(),
        PersonalityTraits = Traits.Where(Enum.IsDefined).Aggregate(PersonalityTraits.None, (all, trait) => all | trait),
        GoodWithKids = Defined(GoodWithKids),
        GoodWithCats = Defined(GoodWithCats),
        GoodWithDogs = Defined(GoodWithDogs),
        IsSpayedNeutered = IsSpayedNeutered,
        VaccinationStatus = Defined(VaccinationStatus),
        FivFelvStatus = Defined(FivFelvStatus),
        MedicalNotes = string.IsNullOrWhiteSpace(MedicalNotes) ? null : MedicalNotes.Trim(),
    };

    private static T Defined<T>(T value)
        where T : struct, Enum => Enum.IsDefined(value) ? value : default;
}
