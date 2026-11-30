using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>The listing fields a rescuer or administrator may edit.</summary>
public record PetDetails(
    string Name,
    PetSpecies Species,
    string? Breed,
    int AgeMonths,
    PetSex Sex,
    PetSize Size,
    string HealthStatus,
    string Description,
    string Location)
{
    public void ApplyTo(Pet pet)
    {
        pet.Name = Name;
        pet.Species = Species;
        pet.Breed = Breed;
        pet.AgeMonths = AgeMonths;
        pet.Sex = Sex;
        pet.Size = Size;
        pet.HealthStatus = HealthStatus;
        pet.Description = Description;
        pet.Location = Location;
    }
}
