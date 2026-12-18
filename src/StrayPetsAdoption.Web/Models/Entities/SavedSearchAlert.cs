using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>
/// A member's saved Browse search that triggers an email notice when a newly listed matching pet appears.
/// </summary>
public class SavedSearchAlert
{
    public const int MaxPerUser = 10;
    public const int MaxNameLength = 80;

    private SavedSearchAlert()
    {
    }

    public int Id { get; private set; }

    public required string UserId { get; init; }

    public ApplicationUser? User { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string? Search { get; private set; }

    public PetSpecies? Species { get; private set; }

    public int? MinAgeMonths { get; private set; }

    public int? MaxAgeMonths { get; private set; }

    public PetSize? Size { get; private set; }

    public PetSex? Sex { get; private set; }

    public string? Region { get; private set; }

    public string? Province { get; private set; }

    public string? CityOrMunicipality { get; private set; }

    public bool FosterOnly { get; private set; }

    public bool SpayedNeutered { get; private set; }

    public PersonalityTraits Traits { get; private set; }

    public bool IsActive { get; private set; } = true;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastNotifiedAt { get; private set; }

    public static SavedSearchAlert FromCriteria(string userId, PetSearchCriteria criteria, DateTimeOffset now)
    {
        var alert = new SavedSearchAlert
        {
            UserId = userId,
            Search = string.IsNullOrWhiteSpace(criteria.Search) ? null : criteria.Search.Trim(),
            Species = criteria.Species,
            MinAgeMonths = criteria.MinAgeMonths,
            MaxAgeMonths = criteria.MaxAgeMonths,
            Size = criteria.Size,
            Sex = criteria.Sex,
            Region = string.IsNullOrWhiteSpace(criteria.Region) ? null : criteria.Region,
            Province = string.IsNullOrWhiteSpace(criteria.Province) ? null : criteria.Province,
            CityOrMunicipality = string.IsNullOrWhiteSpace(criteria.CityOrMunicipality) ? null : criteria.CityOrMunicipality,
            FosterOnly = criteria.Status == PetStatus.NeedsFoster,
            SpayedNeutered = criteria.SpayedNeutered,
            Traits = criteria.SelectedTraitsMask,
            IsActive = true,
            CreatedAt = now,
        };
        alert.Name = alert.BuildSummaryName();
        return alert;
    }

    public void SetActive(bool active) => IsActive = active;

    public void MarkNotified(DateTimeOffset now) => LastNotifiedAt = now;

    public bool Matches(Pet pet)
    {
        if (!pet.IsPosted || pet.IsRemovedByAdmin || pet.IsArchived || pet.IsClosed)
        {
            return false;
        }

        if (Species is { } species && pet.Species != species)
        {
            return false;
        }

        // An unknown age matches no age filter, as in browse.
        if ((MinAgeMonths is not null || MaxAgeMonths is not null) && pet.AgeMonths is null)
        {
            return false;
        }

        if (MinAgeMonths is { } minAge && pet.AgeMonths < minAge)
        {
            return false;
        }

        if (MaxAgeMonths is { } maxAge && pet.AgeMonths > maxAge)
        {
            return false;
        }

        if (Size is { } size && pet.Size != size)
        {
            return false;
        }

        if (Sex is { } sex && pet.Sex != sex)
        {
            return false;
        }

        if (FosterOnly && pet.Status != PetStatus.NeedsFoster)
        {
            return false;
        }

        if (SpayedNeutered && !pet.IsSpayedNeutered)
        {
            return false;
        }

        if (Traits != PersonalityTraits.None && (pet.PersonalityTraits & Traits) != Traits)
        {
            return false;
        }

        if (CityOrMunicipality is { } city && (pet.CityOrMunicipality != city || pet.Province != Province))
        {
            return false;
        }
        else if (Province is { } province && (pet.Province != province || pet.Region != Region))
        {
            return false;
        }
        else if (Region is { } region && pet.Region != region)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var text = Search.Trim();
            var spoken = PetSearchCriteria.SpeciesFromText(text);
            var textMatched = (spoken is { } wanted && pet.Species == wanted)
                || pet.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
                || (pet.Breed?.Contains(text, StringComparison.OrdinalIgnoreCase) == true)
                || pet.Story.Contains(text, StringComparison.OrdinalIgnoreCase)
                || pet.Location.Contains(text, StringComparison.OrdinalIgnoreCase);
            if (!textMatched)
            {
                return false;
            }
        }

        return true;
    }

    public PetSearchCriteria ToCriteria()
    {
        var criteria = new PetSearchCriteria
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
            Status = FosterOnly ? PetStatus.NeedsFoster : null,
            SpayedNeutered = SpayedNeutered,
        };
        foreach (var trait in Enum.GetValues<PersonalityTraits>())
        {
            if (trait != PersonalityTraits.None && Traits.HasFlag(trait))
            {
                criteria.Traits.Add(trait);
            }
        }

        return criteria;
    }

    public bool HasSameFiltersAs(SavedSearchAlert other) =>
        string.Equals(Search, other.Search, StringComparison.OrdinalIgnoreCase)
        && Species == other.Species
        && MinAgeMonths == other.MinAgeMonths
        && MaxAgeMonths == other.MaxAgeMonths
        && Size == other.Size
        && Sex == other.Sex
        && Region == other.Region
        && Province == other.Province
        && CityOrMunicipality == other.CityOrMunicipality
        && FosterOnly == other.FosterOnly
        && SpayedNeutered == other.SpayedNeutered
        && Traits == other.Traits;

    private string BuildSummaryName()
    {
        var parts = new List<string>();
        if (Species is { } species)
        {
            parts.Add(species.ToString());
        }
        if (FosterOnly)
        {
            parts.Add("Urgent foster");
        }
        if (Sex is { } sex)
        {
            parts.Add(sex.ToString());
        }
        if (Size is { } size)
        {
            parts.Add(size.ToString());
        }
        if (SpayedNeutered)
        {
            parts.Add("Fixed");
        }
        if (MinAgeMonths is not null || MaxAgeMonths is not null)
        {
            parts.Add($"{MinAgeMonths?.ToString() ?? "0"}–{MaxAgeMonths?.ToString() ?? "∞"} mo");
        }
        if (Traits != PersonalityTraits.None)
        {
            parts.Add(string.Join(", ", ViewModels.Pets.PetDisplay.TraitNames(Traits)));
        }
        if (CityOrMunicipality is not null)
        {
            parts.Add(CityOrMunicipality);
        }
        else if (Province is not null)
        {
            parts.Add(Province);
        }
        else if (Region is not null)
        {
            parts.Add(Region);
        }
        if (!string.IsNullOrWhiteSpace(Search))
        {
            parts.Add($"\"{Search}\"");
        }

        var summary = string.Join(" · ", parts);
        if (string.IsNullOrWhiteSpace(summary))
        {
            summary = "Saved search";
        }

        return summary.Length <= MaxNameLength ? summary : summary[..(MaxNameLength - 1)] + "…";
    }
}
