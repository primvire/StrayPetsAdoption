using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>The listing fields a rescuer may edit.</summary>
public record PetDetails(
    string Name,
    PetSpecies Species,
    string? Breed,
    int AgeMonths,
    PetSex Sex,
    PetSize Size,
    string HealthStatus,
    string Description,
    string Location);
