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

    [StringLength(200)]
    public string? Location { get; set; }

    public PetStatus? Status { get; set; }

    [Display(Name = "Spayed or neutered")]
    public bool SpayedNeutered { get; set; }

    [Display(Name = "Good with kids")]
    public bool GoodWithKids { get; set; }

    [Display(Name = "Good with cats")]
    public bool GoodWithCats { get; set; }

    [Display(Name = "Good with dogs")]
    public bool GoodWithDogs { get; set; }

    public int PageNumber { get; set; } = 1;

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
            [nameof(Location)] = Location,
            [nameof(Status)] = Status?.ToString(),
            [nameof(SpayedNeutered)] = SpayedNeutered ? "true" : null,
            [nameof(GoodWithKids)] = GoodWithKids ? "true" : null,
            [nameof(GoodWithCats)] = GoodWithCats ? "true" : null,
            [nameof(GoodWithDogs)] = GoodWithDogs ? "true" : null,
            [nameof(PageNumber)] = pageNumber.ToString(),
        };

        return values.Where(v => !string.IsNullOrEmpty(v.Value)).ToDictionary(v => v.Key, v => v.Value!);
    }
}
