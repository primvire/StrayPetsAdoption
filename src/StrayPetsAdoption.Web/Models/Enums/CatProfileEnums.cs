using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Models.Enums;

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

    [Display(Name = "Lap pet")]
    LapCat = 4,

    Shy = 8,
    Calm = 16,
    Curious = 32,
    Independent = 64,
    Vocal = 128,
    Energetic = 256,
    Loyal = 512,
    Protective = 1024,
    Gentle = 2048,
    Friendly = 4096,
    Obedient = 8192,

    [Display(Name = "Food-motivated")]
    FoodMotivated = 16384,

    Clingy = 32768,

    [Display(Name = "Easily startled")]
    EasilyStartled = 65536,
}
