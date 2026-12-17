using System.Security.Claims;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Web.ViewModels.SavedPets;

public enum HeartState
{
    /// <summary>Administrators, and owners looking at their own pet: no heart.</summary>
    Hidden,

    /// <summary>Signed out: the heart links to the login page and back.</summary>
    SignIn,
    NotSaved,
    Saved,
}

/// <summary>Who is looking and which pets on the page they saved, so each card can draw its heart.</summary>
public record HeartContext(string? ViewerId, bool CanSave, IReadOnlySet<int> Saved)
{
    public static HeartContext Anonymous { get; } = new(null, false, new HashSet<int>());

    public HeartState StateFor(Pet pet) =>
        ViewerId is null ? HeartState.SignIn
        : !CanSave || pet.RescuerId == ViewerId ? HeartState.Hidden
        : Saved.Contains(pet.Id) ? HeartState.Saved
        : HeartState.NotSaved;

    /// <summary>Members (not administrators) get hearts; signed-out visitors get a login link.</summary>
    public static async Task<HeartContext> LoadAsync(ISavedPetService saved, ClaimsPrincipal user, IEnumerable<int> petIds)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return Anonymous;
        }

        var userId = user.GetUserId()!;
        var canSave = !user.IsInRole(AppRoles.Admin);
        return new HeartContext(userId, canSave, canSave ? await saved.SavedAmongAsync(userId, petIds) : new HashSet<int>());
    }
}

/// <param name="SavedStrip">The member's most recently saved pets, for "Continue reviewing".</param>
public record HomeViewModel(
    IReadOnlyList<Pet> Latest,
    IReadOnlyList<Pet> SavedStrip,
    int SavedCount,
    HeartContext Hearts,
    IReadOnlyList<ActiveCityCount>? ActiveCities = null,
    ViewerLocation? ViewerLocation = null);

/// <param name="TotalSaves">Saves by active members across the rescuer's public listings.</param>
public record RescuerPetsViewModel(string RescuerId, IReadOnlyList<Pet> Pets, HeartContext Hearts, int TotalSaves);

/// <summary>One pet card with its heart; used by Browse, Home and rescuer profiles.</summary>
public record PetCardModel(Pet Pet, HeartContext Hearts);

public record SavedPetsViewModel(SavedPetsPage Page, SavedPetQuery Query, DateTimeOffset Now, string SummaryText, string BaseUrl)
{
    public Dictionary<string, string?> RouteFor(int pageNumber, SavedPetTag? tag = null, bool keepTag = true) => new()
    {
        ["search"] = Query.Search,
        ["tag"] = (keepTag ? Query.Tag : tag)?.ToString(),
        ["availableOnly"] = Query.AvailableOnly ? "true" : null,
        ["sort"] = Query.Sort == SavedSort.RecentlySaved ? null : Query.Sort.ToString(),
        ["pageNumber"] = pageNumber.ToString(),
    };
}

public record SavedCompareViewModel(IReadOnlyList<SavedPetItem> Items);

/// <summary>Wording and badges for saved pets.</summary>
public static class SavedPetDisplay
{
    public static string SavedAgo(DateTimeOffset savedAt, DateTimeOffset now)
    {
        var days = (int)Math.Floor((now - savedAt).TotalDays);
        return days switch
        {
            < 1 => "Saved today",
            1 => "Saved yesterday",
            < 30 => $"Saved {days} days ago",
            < 60 => "Saved 1 month ago",
            < 365 => $"Saved {days / 30} months ago",
            _ => days < 730 ? "Saved 1 year ago" : $"Saved {days / 365} years ago",
        };
    }

    /// <summary>A one-line health summary, such as "Spayed/neutered • Vaccinations up to date • Healthy".</summary>
    public static string Summary(Pet pet) => string.Join(" • ", new[]
    {
        pet.IsSpayedNeutered ? "Spayed/neutered" : "Not yet spayed/neutered",
        pet.VaccinationStatus == VaccinationStatus.UpToDate ? "Vaccinations up to date" : $"Vaccinations: {PetDisplay.Name(pet.VaccinationStatus).ToLowerInvariant()}",
        pet.HealthStatus,
    });

    /// <summary>The badge on a saved card: the member's own application first, then the pet's status.</summary>
    public static (string Text, string CssClass) Badge(Pet pet, ApplicationStatus? myApplication) => myApplication switch
    {
        ApplicationStatus.Approved => ("Adopted by you", "bg-success"),
        ApplicationStatus.Pending => ("Application submitted", "bg-primary"),
        _ => pet.Status switch
        {
            PetStatus.Adopted => ("Already adopted", "bg-secondary"),
            PetStatus.Reunited => ("Back with its owner", "bg-secondary"),
            _ => (PetDisplay.Name(pet.Status), PetDisplay.BadgeClass(pet.Status)),
        },
    };

    public static bool CanApply(Pet pet, ApplicationStatus? myApplication, ClaimsPrincipal user) =>
        user.IsInRole(AppRoles.Adopter)
        && !pet.IsClosed
        && myApplication is not (ApplicationStatus.Pending or ApplicationStatus.Approved);

    public static string TagName(SavedPetTag tag) => tag switch
    {
        SavedPetTag.TopChoice => "Top Choice",
        SavedPetTag.Backup => "Backup",
        _ => "None",
    };

    /// <summary>The plain text for "Copy summary text", ready to paste into Messenger or Viber.</summary>
    public static string SummaryText(IReadOnlyList<Pet> pets, string baseUrl)
    {
        if (pets.Count == 0)
        {
            return "None of my saved pets is open for adoption right now.";
        }

        var lines = new List<string> { $"My saved pets open for adoption ({pets.Count}):", string.Empty };
        lines.AddRange(pets.Select((p, i) =>
            $"{i + 1}. {p.Name} - {p.Species}, {PetDisplay.Age(p.AgeMonths)}, {p.Sex}, {p.Location}{Environment.NewLine}   {baseUrl.TrimEnd('/')}/Pets/Details/{p.Id}"));
        return string.Join(Environment.NewLine, lines);
    }
}
