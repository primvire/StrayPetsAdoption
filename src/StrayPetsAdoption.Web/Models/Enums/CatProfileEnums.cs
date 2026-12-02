using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Models.Enums;

/// <summary>Whether a pet gets along with kids, cats or dogs. Unknown until the rescuer has seen it.</summary>
public enum Compatibility
{
    Unknown = 0,
    Yes = 1,
    No = 2,
}

public enum VaccinationStatus
{
    Unknown = 0,

    [Display(Name = "Not vaccinated")]
    NotVaccinated = 1,

    [Display(Name = "Partly vaccinated")]
    Partial = 2,

    [Display(Name = "Up to date")]
    UpToDate = 3,
}

/// <summary>Feline immunodeficiency virus / feline leukemia virus test result.</summary>
public enum FivFelvStatus
{
    [Display(Name = "Not tested")]
    NotTested = 0,

    Negative = 1,
    Positive = 2,
}

/// <summary>Any combination; stored as one number.</summary>
[Flags]
public enum PersonalityTraits
{
    None = 0,
    Playful = 1,
    Affectionate = 2,

    [Display(Name = "Lap cat")]
    LapCat = 4,

    Shy = 8,
    Calm = 16,
    Curious = 32,
    Independent = 64,
    Vocal = 128,
    Energetic = 256,
}
