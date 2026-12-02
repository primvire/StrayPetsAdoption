using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

public class PetSearchCriteria : IValidatableObject
{
    public const int MaxAge = 360;

    [StringLength(100)]
    public string? Search { get; set; }

    public PetSpecies? Species { get; set; }

    [Range(0, MaxAge), Display(Name = "Min age (months)")]
    public int? MinAgeMonths { get; set; }

    [Range(0, MaxAge), Display(Name = "Max age (months)")]
    public int? MaxAgeMonths { get; set; }

    public PetSize? Size { get; set; }

    public PetSex? Sex { get; set; }

    // Location, from the PSGC lists like listings: any leading levels, such as a region only.
    [StringLength(100)]
    public string? Region { get; set; }

    [StringLength(100), Display(Name = "Province or NCR district")]
    public string? Province { get; set; }

    [StringLength(100), Display(Name = "City or municipality")]
    public string? CityOrMunicipality { get; set; }

    public PetStatus? Status { get; set; }

    [Display(Name = "Spayed or neutered")]
    public bool SpayedNeutered { get; set; }

    /// <summary>Only the signed-in member's saved pets; ignored for visitors.</summary>
    [Display(Name = "My saved only (♥)")]
    public bool SavedOnly { get; set; }

    public int PageNumber { get; set; } = 1;

    public const string LocationMismatch = "Choose the region, province and city or municipality from the lists, in that order.";

    /// <summary>
    /// Replaces the typed or chosen location with the official PSGC spellings, so the filter matches listings
    /// exactly. False when the levels skip one or do not belong together.
    /// </summary>
    public bool NormalizeLocation(Services.Addresses.IPhilippineAddressDirectory addresses)
    {
        var place = addresses.ResolvePlace(Region, Province, CityOrMunicipality, barangay: null);
        if (place is null)
        {
            return false;
        }

        (Region, Province, CityOrMunicipality) = (place.Region, place.Province, place.CityOrMunicipality);
        return true;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (MinAgeMonths > MaxAgeMonths)
        {
            yield return new ValidationResult(
                "Minimum age cannot be greater than maximum age.", [nameof(MinAgeMonths)]);
        }
    }

    /// <summary>Query-string values that repeat this search on another page.</summary>
    public Dictionary<string, string> ToRouteValues(int pageNumber)
    {
        var values = new Dictionary<string, string?>
        {
            [nameof(Search)] = Search,
            [nameof(Species)] = Species?.ToString(),
            [nameof(MinAgeMonths)] = MinAgeMonths?.ToString(),
            [nameof(MaxAgeMonths)] = MaxAgeMonths?.ToString(),
            [nameof(Size)] = Size?.ToString(),
            [nameof(Sex)] = Sex?.ToString(),
            [nameof(Region)] = Region,
            [nameof(Province)] = Province,
            [nameof(CityOrMunicipality)] = CityOrMunicipality,
            [nameof(Status)] = Status?.ToString(),
            [nameof(SpayedNeutered)] = SpayedNeutered ? "true" : null,
            [nameof(SavedOnly)] = SavedOnly ? "true" : null,
            [nameof(PageNumber)] = pageNumber.ToString(),
        };

        return values.Where(v => !string.IsNullOrEmpty(v.Value)).ToDictionary(v => v.Key, v => v.Value!);
    }
}
