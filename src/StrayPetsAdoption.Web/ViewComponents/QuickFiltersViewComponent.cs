using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.ViewModels.Feed;

namespace StrayPetsAdoption.Web.ViewComponents;

/// <summary>
/// The feed's quick filters: a left rail on wide screens, a row of chips on phones. Each one is an ordinary Browse
/// search, so it can be bookmarked and works without JavaScript.
/// </summary>
public class QuickFiltersViewComponent(IUserProfileService profiles) : ViewComponent
{
    /// <param name="layout">"rail" or "chips".</param>
    public async Task<IViewComponentResult> InvokeAsync(string layout = "rail")
    {
        var user = UserClaimsPrincipal;
        var signedIn = user.Identity?.IsAuthenticated == true;
        var isAdmin = user.IsInRole(AppRoles.Admin);
        var browse = Url.Action("Index", "Pets")!;
        var returnUrl = $"{Request.Path}{Request.QueryString}";
        var login = $"/Account/Login?ReturnUrl={Uri.EscapeDataString(returnUrl)}";

        // Near me: the province on the member's profile, wide enough to find rescuers a short trip away.
        string nearMeUrl;
        string? nearMeHint = null;
        string? nearProvince = null;
        if (!signedIn)
        {
            nearMeUrl = login;
            nearMeHint = "Log in to use your address";
        }
        else if (isAdmin)
        {
            nearMeUrl = string.Empty;
        }
        else if ((await profiles.FindForEditAsync(user.GetUserId()!))?.Profile is { Region: { } region, Province: { } province })
        {
            nearProvince = province;
            nearMeUrl = Url.Action("Index", "Pets", new { Region = region, Province = province })!;
            nearMeHint = province;
        }
        else
        {
            nearMeUrl = Url.Action("Edit", "Profile")!;
            nearMeHint = "Add your address to your profile";
        }

        var query = Request.Query;
        var onBrowse = string.Equals(RouteData.Values["controller"] as string, "Pets", StringComparison.OrdinalIgnoreCase)
            && string.Equals(RouteData.Values["action"] as string, "Index", StringComparison.OrdinalIgnoreCase);
        var filtered = query.Keys.Any(k => !string.Equals(k, "PageNumber", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(query[k]));
        bool Is(string key, string value) => onBrowse && string.Equals(query[key], value, StringComparison.OrdinalIgnoreCase);

        var items = new List<QuickFilter>
        {
            new("All pets", "grid", browse, onBrowse && !filtered),
            new("Dogs", "dog", Url.Action("Index", "Pets", new { Species = PetSpecies.Dog })!, Is("Species", nameof(PetSpecies.Dog))),
            new("Cats", "cat", Url.Action("Index", "Pets", new { Species = PetSpecies.Cat })!, Is("Species", nameof(PetSpecies.Cat))),
            new("Urgent fosters", "alert", Url.Action("Index", "Pets", new { Status = PetStatus.NeedsFoster })!, Is("Status", nameof(PetStatus.NeedsFoster)), Tone: "urgent"),
        };
        if (!isAdmin)
        {
            items.Add(new("Saved", "heart", signedIn ? Url.Action("Index", "Pets", new { SavedOnly = true })! : login, Is("SavedOnly", "true"),
                Hint: signedIn ? null : "Log in to save pets"));
            items.Add(new("Near me", "pin", nearMeUrl, nearProvince is not null && Is("Province", nearProvince), Hint: nearMeHint));
        }

        return View(layout == "chips" ? "Chips" : "Default", items);
    }
}
