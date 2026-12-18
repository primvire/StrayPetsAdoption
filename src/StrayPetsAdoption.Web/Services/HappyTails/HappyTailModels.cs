using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.HappyTails;

/// <summary>What the adopter types. Lengths and the date are checked again by the service.</summary>
public record HappyTailInput(string? Title, string? StoryBody, DateOnly AdoptedDate);

/// <summary>An approved adoption the adopter may write about, with the story if there is one.</summary>
/// <param name="EarliestDate">The first day the adoption date may be: the day the adopter applied.</param>
/// <param name="ApprovedDate">The day the application was approved, the suggested adoption date.</param>
public record HappyTailDraft(AdoptionApplication Application, Pet Pet, HappyTailStory? Story, DateOnly EarliestDate, DateOnly ApprovedDate);

public record HappyTailSaveResult(int? StoryId, string? Error)
{
    public static HappyTailSaveResult NotFound { get; } = new(null, "This adoption could not be found.");

    public bool Succeeded => Error is null;
}

/// <summary>A published story as the public sees it. Holds nothing private: no email, phone or address.</summary>
/// <param name="RescuerId">Null when the rescuer's profile is not public (suspended).</param>
/// <param name="Location">"City, Province" of the original listing.</param>
public record HappyTailCard(
    int Id,
    string Title,
    string StoryBody,
    string PetName,
    string? BeforePhotoUrl,
    string? AfterPhotoUrl,
    DateOnly AdoptedDate,
    string AdopterFirstName,
    string RescuerName,
    string? RescuerId,
    string Location,
    bool IsFeatured);

/// <summary>Gallery filters. Province "Metro Manila" covers the four NCR districts.</summary>
public record HappyTailSearch(string? Search, string? Province, string? City, int PageNumber = 1)
{
    public bool IsFiltered => !string.IsNullOrWhiteSpace(Search) || !string.IsNullOrWhiteSpace(Province) || !string.IsNullOrWhiteSpace(City);
}

public record ImpactStats(int CatsAdopted, int ActiveRescuers, int PublishedHappyTails);

public record HappyTailGallery(
    PagedResult<HappyTailCard> Results,
    HappyTailCard? Featured,
    ImpactStats Stats,
    IReadOnlyList<string> Provinces,
    IReadOnlyList<string> Cities);
