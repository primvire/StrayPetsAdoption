using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.ViewComponents;
using StrayPetsAdoption.Web.ViewModels.Feed;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// The Browse page's quick filters for each kind of visitor, and the "List a pet" box, which only pre-fills the
/// listing form and is open to verified rescuers and shelters alone.
/// </summary>
public class FeedFiltersAndComposerTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Visitors_get_every_filter_with_saved_and_near_me_asking_them_to_log_in()
    {
        var filters = await FiltersAsync(user: null, profile: null, path: "/Pets");

        Assert.Equal(["All pets", "Dogs", "Cats", "Urgent fosters", "Saved", "Near me"], filters.Select(f => f.Label));
        Assert.StartsWith("/Account/Login?ReturnUrl=", Filter(filters, "Saved").Url);
        Assert.StartsWith("/Account/Login?ReturnUrl=", Filter(filters, "Near me").Url);
        Assert.True(Filter(filters, "All pets").IsActive);
    }

    [Fact]
    public async Task Administrators_get_no_saved_or_near_me()
    {
        var filters = await FiltersAsync(Member("admin-1", AppRoles.Admin), profile: null, path: "/Pets");

        Assert.Equal(["All pets", "Dogs", "Cats", "Urgent fosters"], filters.Select(f => f.Label));
    }

    [Fact]
    public async Task Near_me_searches_the_members_province_and_lights_up_when_used()
    {
        var profile = new UserProfile { UserId = "adopter-1", Region = "Region IV-A (CALABARZON)", Province = "Cavite", CityOrMunicipality = "City of Imus" };

        var filters = await FiltersAsync(Member("adopter-1", AppRoles.Adopter), profile, "/Pets", "?Region=Region+IV-A+(CALABARZON)&Province=Cavite");

        var nearMe = Filter(filters, "Near me");
        Assert.Equal("/Pets/Index?Region=Region IV-A (CALABARZON)&Province=Cavite", nearMe.Url);
        Assert.Equal("Cavite", nearMe.Hint);
        Assert.True(nearMe.IsActive);
        Assert.False(Filter(filters, "All pets").IsActive);
        Assert.Equal("/Pets/Index?SavedOnly=True", Filter(filters, "Saved").Url);
    }

    [Fact]
    public async Task Near_me_without_an_address_leads_to_the_profile_form()
    {
        var filters = await FiltersAsync(Member("adopter-2", AppRoles.Adopter), profile: null, path: "/Pets");

        var nearMe = Filter(filters, "Near me");
        Assert.Equal("/Profile/Edit", nearMe.Url);
        Assert.Equal("Add your address to your profile", nearMe.Hint);
    }

    [Theory]
    [InlineData("?Species=Dog", "Dogs")]
    [InlineData("?Species=cat", "Cats")]
    [InlineData("?Status=NeedsFoster", "Urgent fosters")]
    [InlineData("?SavedOnly=true", "Saved")]
    public async Task Exactly_one_filter_is_active_for_its_search(string query, string active)
    {
        var filters = await FiltersAsync(Member("adopter-3", AppRoles.Adopter), profile: null, "/Pets", query);

        Assert.Equal([active], filters.Where(f => f.IsActive).Select(f => f.Label));
    }

    [Fact]
    public async Task No_filter_is_active_away_from_browse_and_phones_get_the_chip_layout()
    {
        var component = Component(user: null, profile: null, "/", "", controller: "Home");
        var result = Assert.IsType<ViewViewComponentResult>(await component.InvokeAsync("chips"));

        Assert.Equal("Chips", result.ViewName);
        Assert.DoesNotContain(Assert.IsAssignableFrom<IReadOnlyList<QuickFilter>>(result.ViewData!.Model), f => f.IsActive);
    }

    [Fact]
    public void Only_rescuers_and_shelters_reach_the_listing_form()
    {
        var authorize = typeof(MyPetsController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: true)
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>().Single();

        Assert.Equal(AppRoles.PetManagers, authorize.Roles);
        Assert.DoesNotContain(AppRoles.Adopter, authorize.Roles!.Split(','));
        Assert.DoesNotContain(AppRoles.Admin, authorize.Roles!.Split(','));
    }

    [Fact]
    public async Task The_list_a_pet_box_only_prefills_the_form()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);

        await using var db = _database.CreateContext();
        var result = await MyPets(db, rescuer.Id).Create("  Found near the market.  ", PetSpecies.Cat, urgent: true, vaccinated: true);

        var model = Assert.IsType<OwnerPetFormViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.Equal("Found near the market.", model.Story);
        Assert.Equal(PetSpecies.Cat, model.Species);
        Assert.True(model.FosterNeeded);
        Assert.Equal(VaccinationStatus.UpToDate, model.VaccinationStatus);
        Assert.Empty(db.Pets); // nothing is listed until the rescuer adds a photo and saves the form
    }

    [Fact]
    public async Task Unverified_rescuers_are_sent_to_verification_instead_of_the_form()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer, verified: false);

        await using var db = _database.CreateContext();
        var result = await MyPets(db, rescuer.Id).Create("Story", PetSpecies.Dog, urgent: false, vaccinated: false);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(("Index", "Profile"), (redirect.ActionName, redirect.ControllerName));
    }

    private static QuickFilter Filter(IEnumerable<QuickFilter> filters, string label) => filters.Single(f => f.Label == label);

    private static ClaimsPrincipal Member(string id, string role) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role)], "Test"));

    private static async Task<IReadOnlyList<QuickFilter>> FiltersAsync(ClaimsPrincipal? user, UserProfile? profile, string path, string query = "")
    {
        var result = Assert.IsType<ViewViewComponentResult>(await Component(user, profile, path, query, "Pets").InvokeAsync());
        Assert.Equal("Default", result.ViewName);
        return Assert.IsAssignableFrom<IReadOnlyList<QuickFilter>>(result.ViewData!.Model);
    }

    private static QuickFiltersViewComponent Component(ClaimsPrincipal? user, UserProfile? profile, string path, string query, string controller)
    {
        var http = new DefaultHttpContext { User = user ?? new ClaimsPrincipal(new ClaimsIdentity()) };
        http.Request.Path = path;
        http.Request.QueryString = new QueryString(query);
        var routeData = new RouteData();
        routeData.Values["controller"] = controller;
        routeData.Values["action"] = "Index";
        var actionContext = new ActionContext(http, routeData, new ActionDescriptor());
        var viewContext = new ViewContext { HttpContext = http, RouteData = routeData };
        return new QuickFiltersViewComponent(new FakeProfiles(profile))
        {
            ViewComponentContext = new ViewComponentContext { ViewContext = viewContext },
            Url = new PathUrlHelper(actionContext),
        };
    }

    private MyPetsController MyPets(Web.Data.ApplicationDbContext db, string userId)
    {
        var http = new DefaultHttpContext { User = Member(userId, AppRoles.Rescuer) };
        return new MyPetsController(new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses), null!, null!)
        {
            ControllerContext = new ControllerContext(new ActionContext(http, new RouteData(), new ControllerActionDescriptor())),
            TempData = new TempDataDictionary(http, new EmptyTempData()),
        };
    }

    public void Dispose() => _database.Dispose();

    /// <summary>"/{controller}/{action}?name=value", in the order the values were given.</summary>
    private sealed class PathUrlHelper(ActionContext context) : UrlHelperBase(context)
    {
        public override string? Action(UrlActionContext action)
        {
            var values = new RouteValueDictionary(action.Values);
            var query = string.Join("&", values.Select(v => $"{v.Key}={v.Value}"));
            return $"/{action.Controller}/{action.Action}{(query.Length > 0 ? "?" + query : "")}";
        }

        public override string? RouteUrl(UrlRouteContext routeContext) => null;
    }

    private sealed class FakeProfiles(UserProfile? profile) : IUserProfileService
    {
        public Task<(ApplicationUser User, UserProfile? Profile)?> FindForEditAsync(string userId) =>
            Task.FromResult<(ApplicationUser, UserProfile?)?>((new ApplicationUser { FullName = "Member", Id = userId }, profile));

        public Task<ProfileSaveResult> UpdateAsync(string userId, ProfileDetails details, IFormFile? avatar, bool removeAvatar) =>
            throw new NotSupportedException();

        public Task<PublicProfile?> FindPublicAsync(string userId) => throw new NotSupportedException();
    }

    private sealed class EmptyTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
