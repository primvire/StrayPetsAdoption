using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Models.Enums;

/// <summary>
/// A pet's life stage. The baby stage is named for the species (Puppy, Kitten or Baby); the rest are shared.
/// <see cref="Services.Pets.PetAge.GroupsFor"/> lists the ones that fit each species.
/// </summary>
public enum PetAgeGroup
{
    Unknown = 0,
    Puppy = 1,
    Kitten = 2,
    Baby = 3,
    Young = 4,
    Adult = 5,
    Senior = 6,
}

/// <summary>How sure the rescuer is of <see cref="Entities.Pet.AgeMonths"/>.</summary>
public enum AgeInformation
{
    Known = 1,
    Estimated = 2,

    [Display(Name = "Unknown")]
    Unknown = 3,
}
