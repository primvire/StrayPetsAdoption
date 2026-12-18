using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Services.Guides;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.RescueAlerts;
using StrayPetsAdoption.Web.ViewModels.Feed;

namespace StrayPetsAdoption.Web.ViewComponents;

/// <summary>The feed's right rail: pets that urgently need a foster, featured rescuers and shelters, and care tips.</summary>
public class CommunityRailViewComponent(
    IPetCatalogService catalog,
    TimeProvider clock,
    IRescueAlertService? rescueAlerts = null) : ViewComponent
{
    private const int FosterCount = 3;
    private const int RescuerCount = 4;
    private const int TipCount = 2;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var foster = await catalog.NeedingFosterAsync(FosterCount);
        var rescuers = await catalog.FeaturedRescuersAsync(RescuerCount);
        var alerts = rescueAlerts is not null
            ? await rescueAlerts.ListActiveAsync(FosterCount)
            : [];
        return View(new CommunityRailViewModel(foster, rescuers, TipsFor(clock.GetLocalNow().DayOfYear), alerts));
    }

    /// <summary>A different pair of care tips each day, from the How to adopt page.</summary>
    public static IReadOnlyList<CareTip> TipsFor(int day)
    {
        var tips = AdoptionGuide.CareTips;
        return Enumerable.Range(0, Math.Min(TipCount, tips.Count)).Select(i => tips[(day * TipCount + i) % tips.Count]).ToList();
    }
}
