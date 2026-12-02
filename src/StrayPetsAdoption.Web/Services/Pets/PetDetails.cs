using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>The listing fields a rescuer or administrator may edit. Photos and status have their own operations.</summary>
public record PetDetails(
    string Name,
    PetSpecies Species,
    string? Breed,
    int AgeMonths,
    PetSex Sex,
    PetSize Size,
    string HealthStatus,
    string Story,
    string Location)
{
    public PersonalityTraits PersonalityTraits { get; init; }

    public Compatibility GoodWithKids { get; init; }

    public Compatibility GoodWithCats { get; init; }

    public Compatibility GoodWithDogs { get; init; }

    public bool IsSpayedNeutered { get; init; }

    public VaccinationStatus VaccinationStatus { get; init; }

    /// <summary>Kept for cats only; every other species is stored as Not tested.</summary>
    public FivFelvStatus FivFelvStatus { get; init; }

    public string? MedicalNotes { get; init; }

    public string? Region { get; init; }

    public string? Province { get; init; }

    public string? CityOrMunicipality { get; init; }

    public void ApplyTo(Pet pet)
    {
        pet.Name = Name;
        pet.Species = Species;
        pet.Breed = Breed;
        pet.AgeMonths = AgeMonths;
        pet.Sex = Sex;
        pet.Size = Size;
        pet.HealthStatus = HealthStatus;
        pet.Story = Story;
        pet.Location = Location;
        pet.Region = Region;
        pet.Province = Province;
        pet.CityOrMunicipality = CityOrMunicipality;
        pet.PersonalityTraits = PersonalityTraits;
        pet.GoodWithKids = GoodWithKids;
        pet.GoodWithCats = GoodWithCats;
        pet.GoodWithDogs = GoodWithDogs;
        pet.IsSpayedNeutered = IsSpayedNeutered;
        pet.VaccinationStatus = VaccinationStatus;
        pet.FivFelvStatus = Species == PetSpecies.Cat ? FivFelvStatus : FivFelvStatus.NotTested;
        pet.MedicalNotes = MedicalNotes;
    }
}
