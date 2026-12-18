using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Guides;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.ViewModels.Feed;

/// <summary>One quick filter in the feed's left rail.</summary>
/// <param name="Icon">A <see cref="FeedDisplay.Icon"/> name.</param>
/// <param name="Hint">A second line, such as the province "Near me" uses.</param>
/// <param name="Tone">A colour for the icon: "urgent" or null.</param>
public record QuickFilter(string Label, string Icon, string Url, bool IsActive, string? Hint = null, string? Tone = null);

/// <summary>The feed's right rail.</summary>
public record CommunityRailViewModel(
    IReadOnlyList<Pet> NeedingFoster,
    IReadOnlyList<FeaturedRescuer> Rescuers,
    IReadOnlyList<CareTip> Tips,
    IReadOnlyList<RescueAlert>? RescueAlerts = null);
