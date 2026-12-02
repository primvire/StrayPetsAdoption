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
        Description = pet.Description;
        Location = pet.Location;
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
