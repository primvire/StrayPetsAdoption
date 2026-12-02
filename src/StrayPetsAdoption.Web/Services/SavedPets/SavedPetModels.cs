using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.SavedPets;

public enum SaveStatus
{
    Saved,
    Unsaved,
    Updated,
    NotFound,

    /// <summary>Administrators, suspended members and owners of the pet cannot save it.</summary>
    NotAllowed,
    LimitReached,
    Invalid,
}

/// <param name="Count">The member's saved pets after the change, for the navbar badge.</param>
public record SaveResult(SaveStatus Status, int Count, string? Error = null)
{
    public bool Succeeded => Status is SaveStatus.Saved or SaveStatus.Unsaved or SaveStatus.Updated;

    public static string MessageFor(SaveStatus status) => status switch
    {
        SaveStatus.LimitReached => $"You can save up to {SavedPet.MaxPerUser} pets. Remove some to save more.",
        SaveStatus.NotFound => "This pet is no longer listed.",
        SaveStatus.Invalid => $"A note can have at most {SavedPet.MaxNoteLength} characters.",
        _ => "You can't save this pet.",
    };
}

/// <summary>What "Undo" needs to put a removed save back exactly as it was.</summary>
public record SavedSnapshot(int PetId, SavedPetTag Tag, string? Note, DateTimeOffset SavedAt);

public enum SavedSort
{
    RecentlySaved,
    AvailableFirst,
    YoungestFirst,
}

public record SavedPetQuery(
    string? Search = null,
    SavedPetTag? Tag = null,
    bool AvailableOnly = false,
    SavedSort Sort = SavedSort.RecentlySaved,
    int PageNumber = 1);

/// <param name="MyApplication">The member's latest application for this pet, if any.</param>
/// <param name="SameCity">The pet is in the city or municipality of the member's profile.</param>
public record SavedPetItem(SavedPet Saved, Pet Pet, ApplicationStatus? MyApplication, bool SameCity);

/// <param name="HasProfileCity">False prompts the member to add a city to their profile.</param>
/// <param name="OpenPets">Every saved pet still open for adoption, for "Copy summary text".</param>
public record SavedPetsPage(PagedResult<SavedPetItem> Results, bool HasProfileCity, IReadOnlyList<Pet> OpenPets, int TotalSaved);

/// <summary>For the rescuer's cards: saves by active members across all of their pets, and the most saved one.</summary>
public record RescuerSaveInsights(int TotalSaves, int? MostSavedPetId, string? MostSavedPetName, int MostSavedCount);
