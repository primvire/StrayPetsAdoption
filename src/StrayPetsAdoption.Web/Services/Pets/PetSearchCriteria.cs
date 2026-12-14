using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

public enum PetSortOrder
{
    [Display(Name = "Newest first")]
    Newest = 0,

    [Display(Name = "Urgent foster first")]
    NeedsFosterFirst = 1,

    [Display(Name = "Youngest first")]
    Youngest = 2,

    [Display(Name = "Oldest first")]
    Oldest = 3,

    [Display(Name = "Most saved")]
    MostSaved = 4,
}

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

    [Display(Name = "Sort by")]
    public PetSortOrder Sort { get; set; } = PetSortOrder.Newest;

    [Display(Name = "Personality traits")]
    public List<PersonalityTraits> Traits { get; set; } = [];

    /// <summary>Only the signed-in member's saved pets; ignored for visitors.</summary>
    [Display(Name = "My saved only (♥)")]
    public bool SavedOnly { get; set; }

    public int PageNumber { get; set; } = 1;

    public PersonalityTraits SelectedTraitsMask => Traits
        .Where(t => t != PersonalityTraits.None && Enum.IsDefined(t))
        .Aggregate(PersonalityTraits.None, (acc, t) => acc | t);

    public bool HasAlertableFilters =>
        !string.IsNullOrWhiteSpace(Search)
        || Species is not null
        || MinAgeMonths is not null
        || MaxAgeMonths is not null
        || Size is not null
        || Sex is not null
        || !string.IsNullOrEmpty(Region)
        || Status == PetStatus.NeedsFoster
        || SpayedNeutered
        || SelectedTraitsMask != PersonalityTraits.None;

    /// <summary>
    /// Words in the search box that mean a species, in English and Filipino, so "dogs" or "kuting" finds every dog
    /// or cat even when the word is not in its listing.
    /// </summary>
    private static readonly Dictionary<string, PetSpecies> SpeciesWords = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dog"] = PetSpecies.Dog, ["dogs"] = PetSpecies.Dog, ["puppy"] = PetSpecies.Dog, ["puppies"] = PetSpecies.Dog,
        ["aso"] = PetSpecies.Dog, ["tuta"] = PetSpecies.Dog,
        ["cat"] = PetSpecies.Cat, ["cats"] = PetSpecies.Cat, ["kitten"] = PetSpecies.Cat, ["kittens"] = PetSpecies.Cat,
        ["pusa"] = PetSpecies.Cat, ["kuting"] = PetSpecies.Cat,
    };

    /// <summary>The species a whole search means, such as "Puppies"; null for any other text.</summary>
    public static PetSpecies? SpeciesFromText(string? text) =>
        text is not null && SpeciesWords.TryGetValue(text.Trim(), out var species) ? species : null;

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
            [nameof(Sort)] = Sort != PetSortOrder.Newest && Enum.IsDefined(Sort) ? Sort.ToString() : null,
            [nameof(PageNumber)] = pageNumber.ToString(),
        };

        var distinctTraits = Traits.Where(t => t != PersonalityTraits.None && Enum.IsDefined(t)).Distinct().ToList();
        for (var i = 0; i < distinctTraits.Count; i++)
        {
            values[$"{nameof(Traits)}[{i}]"] = distinctTraits[i].ToString();
        }

        return values.Where(v => !string.IsNullOrEmpty(v.Value)).ToDictionary(v => v.Key, v => v.Value!);
    }

    /// <summary>Individual active filter chips with route dictionaries that clear just that chip.</summary>
    public IReadOnlyList<(string Label, Dictionary<string, string> ClearRoute)> GetActiveFilterChips()
    {
        var chips = new List<(string Label, Dictionary<string, string> ClearRoute)>();

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(Search));
            chips.Add(($"Search: {Search.Trim()}", route));
        }

        if (Species is { } species)
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(Species));
            chips.Add(($"Species: {species}", route));
        }

        if (!string.IsNullOrEmpty(Region))
        {
            var place = string.IsNullOrEmpty(CityOrMunicipality)
                ? string.IsNullOrEmpty(Province) ? Region : Province
                : $"{CityOrMunicipality}, {Province}";
            var route = ToRouteValues(1);
            route.Remove(nameof(Region));
            route.Remove(nameof(Province));
            route.Remove(nameof(CityOrMunicipality));
            chips.Add(($"Location: {place}", route));
        }

        if (MinAgeMonths is not null || MaxAgeMonths is not null)
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(MinAgeMonths));
            route.Remove(nameof(MaxAgeMonths));
            chips.Add(($"Age: {MinAgeMonths?.ToString() ?? "0"}–{MaxAgeMonths?.ToString() ?? "any"} mo", route));
        }

        if (Size is { } size)
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(Size));
            chips.Add(($"Size: {size}", route));
        }

        if (Sex is { } sex)
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(Sex));
            chips.Add(($"Sex: {sex}", route));
        }

        if (Status is { } status)
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(Status));
            chips.Add(($"Status: {ViewModels.Pets.PetDisplay.Name(status)}", route));
        }

        if (SpayedNeutered)
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(SpayedNeutered));
            chips.Add(("Spayed / neutered", route));
        }

        if (SavedOnly)
        {
            var route = ToRouteValues(1);
            route.Remove(nameof(SavedOnly));
            chips.Add(("Saved only", route));
        }

        var activeTraits = Traits.Where(t => t != PersonalityTraits.None && Enum.IsDefined(t)).Distinct().ToList();
        foreach (var trait in activeTraits)
        {
            var remaining = activeTraits.Where(t => t != trait).ToList();
            var clone = new PetSearchCriteria
            {
                Search = Search,
                Species = Species,
                MinAgeMonths = MinAgeMonths,
                MaxAgeMonths = MaxAgeMonths,
                Size = Size,
                Sex = Sex,
                Region = Region,
                Province = Province,
                CityOrMunicipality = CityOrMunicipality,
                Status = Status,
                SpayedNeutered = SpayedNeutered,
                SavedOnly = SavedOnly,
                Sort = Sort,
                Traits = remaining,
            };
            chips.Add(($"Trait: {ViewModels.Pets.PetDisplay.Name(trait)}", clone.ToRouteValues(1)));
        }

        return chips;
    }
}
