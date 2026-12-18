using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.Common;

public record StatusTab(string Key, string Label, int Count, bool IsActive, string Url);

/// <summary>Shared status-tab filtering and badge counting for management lists.</summary>
public static class StatusTabs
{
    public const string ViewDataKey = "StatusTabs";
    public const string FilteredAppsKey = "FilteredApplications";

    /// <summary>The My pets tab that shows the author's drafts.</summary>
    public const string DraftsKey = "drafts";

    public static IReadOnlyList<(string Key, string Label, Func<Pet, bool> Match)> PetGroups { get; } =
    [
        ("open", "Open", p => !p.IsArchived && p.IsPosted && !p.IsClosed),
        ("closed", "Adopted / Reunited", p => !p.IsArchived && p.IsClosed),
        ("archived", "Archived", p => p.IsArchived),

        // Not public yet: only the author sees these (see PetQueryExtensions.PubliclyVisible).
        (DraftsKey, "Drafts", p => !p.IsArchived && p.ListingStatus == ListingStatus.Draft),
        ("review", "Pending review", p => !p.IsArchived && p.ListingStatus == ListingStatus.PendingReview),
        ("rejected", "Rejected", p => !p.IsArchived && p.ListingStatus == ListingStatus.Rejected),
    ];

    public static IReadOnlyList<(string Key, string Label, Func<AdoptionApplication, bool> Match)> ApplicationGroups { get; } =
    [
        ("pending", "Pending", a => a.Status == ApplicationStatus.Pending),
        ("approved", "Approved", a => a.Status == ApplicationStatus.Approved),
        ("rejected", "Rejected", a => a.Status == ApplicationStatus.Rejected),
        ("withdrawn", "Withdrawn", a => a.Status == ApplicationStatus.Withdrawn),
    ];

    public static IReadOnlyList<T> Filter<T>(
        IEnumerable<T> items,
        string? activeKey,
        IReadOnlyList<(string Key, string Label, Func<T, bool> Match)> groups,
        Func<string?, string> urlFor,
        out IReadOnlyList<StatusTab> tabs)
    {
        var all = items as IReadOnlyList<T> ?? items.ToList();
        var selected = groups.FirstOrDefault(g => string.Equals(g.Key, activeKey, StringComparison.OrdinalIgnoreCase));
        var normalizedKey = selected.Match is null ? "all" : selected.Key;

        var list = new List<StatusTab>(groups.Count + 1)
        {
            new("all", "All", all.Count, normalizedKey == "all", urlFor(null)),
        };
        foreach (var group in groups)
        {
            list.Add(new StatusTab(group.Key, group.Label, all.Count(group.Match), normalizedKey == group.Key, urlFor(group.Key)));
        }

        tabs = list;
        return selected.Match is null ? all : all.Where(selected.Match).ToList();
    }
}
