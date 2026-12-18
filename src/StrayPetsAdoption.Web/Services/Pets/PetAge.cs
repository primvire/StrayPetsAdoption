using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>
/// The age rules shared by the listing forms, validation and every page that shows a pet's age.
/// wwwroot/js/pet-form.js mirrors <see cref="GroupsFor"/>, <see cref="MonthsLabel"/> and <see cref="AgeText"/>.
/// </summary>
public static class PetAge
{
    public const string Separator = " · ";

    private static readonly PetAgeGroup[] DogGroups =
        [PetAgeGroup.Puppy, PetAgeGroup.Young, PetAgeGroup.Adult, PetAgeGroup.Senior, PetAgeGroup.Unknown];

    private static readonly PetAgeGroup[] CatGroups =
        [PetAgeGroup.Kitten, PetAgeGroup.Young, PetAgeGroup.Adult, PetAgeGroup.Senior, PetAgeGroup.Unknown];

    private static readonly PetAgeGroup[] OtherGroups =
        [PetAgeGroup.Baby, PetAgeGroup.Young, PetAgeGroup.Adult, PetAgeGroup.Senior, PetAgeGroup.Unknown];

    /// <summary>The age groups that fit a species, in form order. Any species but Dog and Cat gets the general list.</summary>
    public static IReadOnlyList<PetAgeGroup> GroupsFor(PetSpecies? species) => species switch
    {
        PetSpecies.Dog => DogGroups,
        PetSpecies.Cat => CatGroups,
        _ => OtherGroups,
    };

    /// <summary>False for combinations such as Puppy for a cat or Kitten for a dog.</summary>
    public static bool Fits(PetSpecies species, PetAgeGroup group) => GroupsFor(species).Contains(group);

    public static string MismatchMessage(PetSpecies species) =>
        $"Choose an age group for a {species.ToString().ToLowerInvariant()}: {string.Join(", ", GroupsFor(species))}.";

    /// <summary>Known and Estimated ages take a number of months; Unknown takes none.</summary>
    public static bool NeedsMonths(AgeInformation information) =>
        information is AgeInformation.Known or AgeInformation.Estimated;

    public static string MonthsLabel(AgeInformation? information) =>
        information == AgeInformation.Estimated ? "Estimated age (months)" : "Age (months)";

    public static string MonthsRequiredMessage(AgeInformation? information) =>
        $"Enter the {(information == AgeInformation.Estimated ? "estimated age" : "age")} in months.";

    /// <summary>"2 months old", "1 month old" or "1 year 3 months old".</summary>
    public static string MonthsOld(int months) => $"{ViewModels.Pets.PetDisplay.Age(months)} old";

    /// <summary>
    /// The age part of a listing, for adopters: "Puppy · 2 months old", "Puppy · Approximately 2 months old",
    /// "Puppy · Exact age unknown", or "Age unknown" when neither the stage nor the age is known.
    /// </summary>
    public static string AgeText(PetAgeGroup group, AgeInformation information, int? months)
    {
        var parts = new List<string>(2);
        if (group != PetAgeGroup.Unknown)
        {
            parts.Add(group.ToString());
        }

        if (NeedsMonths(information) && months is { } m and >= 0)
        {
            parts.Add(information == AgeInformation.Estimated ? $"Approximately {MonthsOld(m)}" : MonthsOld(m));
        }
        else
        {
            parts.Add(parts.Count == 0 && information == AgeInformation.Unknown ? "Age unknown" : "Exact age unknown");
        }

        return string.Join(Separator, parts);
    }

    /// <summary>
    /// The full line for a profile or card: "Dog · Puppy · 2 months old", "Dog · Puppy · Exact age unknown" or,
    /// when neither the stage nor the age is known, "Dog · Exact age unknown".
    /// </summary>
    public static string Describe(PetSpecies species, PetAgeGroup group, AgeInformation information, int? months)
    {
        var age = AgeText(group, information, months);
        return $"{species}{Separator}{(age == "Age unknown" ? "Exact age unknown" : age)}";
    }

    public static string Describe(Pet pet) => Describe(pet.Species, pet.AgeGroup, pet.AgeInformation, pet.AgeMonths);

    public static string AgeText(Pet pet) => AgeText(pet.AgeGroup, pet.AgeInformation, pet.AgeMonths);

    /// <summary>
    /// A stage that fits a known age: under a year is the species' baby stage, then Young to 3 years, Adult to 8 and
    /// Senior after. Used to fill in listings made before age groups existed.
    /// </summary>
    public static PetAgeGroup GroupForMonths(PetSpecies species, int months) => months switch
    {
        < 12 => GroupsFor(species)[0],
        < 36 => PetAgeGroup.Young,
        < 96 => PetAgeGroup.Adult,
        _ => PetAgeGroup.Senior,
    };
}
