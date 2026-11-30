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

    [Required, StringLength(250), Display(Name = "Health status")]
    public string HealthStatus { get; set; } = string.Empty;

    [Required, StringLength(4000), Display(Name = "Story and details")]
    public string Description { get; set; } = string.Empty;

    [Required, StringLength(200)]
    public string Location { get; set; } = string.Empty;

    [Display(Name = "Photo (JPEG, PNG or WebP, up to 5 MB)")]
    public IFormFile? Photo { get; set; }

    public static PetFormViewModel From(Pet pet) => new()
    {
        Name = pet.Name,
        Species = pet.Species,
        Breed = pet.Breed,
        AgeMonths = pet.AgeMonths,
        Sex = pet.Sex,
        Size = pet.Size,
        HealthStatus = pet.HealthStatus,
        Description = pet.Description,
        Location = pet.Location,
    };

    /// <summary>Call only when model validation has passed.</summary>
    public PetDetails ToDetails() => new(
        Name.Trim(),
        Species!.Value,
        string.IsNullOrWhiteSpace(Breed) ? null : Breed.Trim(),
        AgeMonths!.Value,
        Sex!.Value,
        Size!.Value,
        HealthStatus.Trim(),
        Description.Trim(),
        Location.Trim());
}
