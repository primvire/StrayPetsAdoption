using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Dashboards;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.Common;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// Drafts in My pets, as the signed-in author uses them: the Drafts tab and its count, Continue editing, Submit for
/// review and Delete, only ever on the author's own drafts, and never on public pages.
/// </summary>
public class MyPetsDraftsTests : IDisposable
{
    private readonly TestDatabase _database = new();

    // ---- The Drafts tab

    [Fact]
    public async Task The_drafts_tab_lists_only_the_authors_drafts_with_a_count()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var other = await _database.AddUserAsync(UserRole.Rescuer);
        var draft1 = await DraftAsync(author, "Draftie");
        var draft2 = await DraftAsync(author, "Second");
        await SubmittedAsync(author, "Waiting");
        await _database.AddPetAsync(author, "Posted");
        await DraftAsync(other, "Not mine");

        await using var db = _database.CreateContext();
        var controller = MyPets(db, author.Id);
        var result = Assert.IsType<ViewResult>(await controller.Index(StatusTabs.DraftsKey));

        var shown = Assert.IsAssignableFrom<IReadOnlyList<Pet>>(result.Model);
        Assert.Equal([draft2, draft1], shown.Select(p => p.Id)); // newest first
        Assert.All(shown, p => Assert.Equal(ListingStatus.Draft, p.ListingStatus));

        var tabs = Assert.IsAssignableFrom<IReadOnlyList<StatusTab>>(result.ViewData[StatusTabs.ViewDataKey]);
        var drafts = tabs.Single(t => t.Key == StatusTabs.DraftsKey);
        Assert.Equal(("Drafts", 2, true), (drafts.Label, drafts.Count, drafts.IsActive));
        Assert.Equal((4, 1, 1), (tabs[0].Count, tabs.Single(t => t.Key == "open").Count, tabs.Single(t => t.Key == "review").Count));
    }

    [Fact]
    public async Task All_listings_keep_drafts_with_their_draft_status()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var draft = await DraftAsync(author, "Draftie");
        await _database.AddPetAsync(author, "Posted");

        await using var db = _database.CreateContext();
        var result = Assert.IsType<ViewResult>(await MyPets(db, author.Id).Index());

        var shown = Assert.IsAssignableFrom<IReadOnlyList<Pet>>(result.Model);
        Assert.Equal(2, shown.Count);
        Assert.Equal(ListingStatus.Draft, shown.Single(p => p.Id == draft).ListingStatus);
        Assert.Equal("Draft", PetDisplay.Name(ListingStatus.Draft));
    }

    [Fact]
    public async Task The_open_tab_never_shows_drafts()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        await DraftAsync(author, "Draftie");
        var posted = await _database.AddPetAsync(author, "Posted");

        await using var db = _database.CreateContext();
        var result = Assert.IsType<ViewResult>(await MyPets(db, author.Id).Index("open"));

        Assert.Equal([posted.Id], Assert.IsAssignableFrom<IReadOnlyList<Pet>>(result.Model).Select(p => p.Id));
    }

    [Fact]
    public async Task A_draft_says_what_it_still_needs_before_review()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie", withPhoto: false, story: string.Empty);

        await using var db = _database.CreateContext();
        var listed = (await Manager(db).ListAsync(author.Id)).Single(p => p.Id == id);

        Assert.Equal(["at least one photo", "the story"], listed.MissingForReview());
    }

    [Fact]
    public async Task Saving_a_draft_opens_the_drafts_tab()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        await using var db = _database.CreateContext();
        var controller = MyPets(db, author.Id);

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Create(DraftForm("Draftie")));

        Assert.Equal(nameof(MyPetsController.Index), redirect.ActionName);
        Assert.Equal(StatusTabs.DraftsKey, redirect.RouteValues!["status"]);
        Assert.Equal(MyPetsController.DraftSavedMessage, controller.TempData[TempDataKeys.StatusMessage]);
    }

    // ---- Continue editing

    [Fact]
    public async Task Continue_editing_opens_the_draft_with_its_saved_values()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie");

        await using var db = _database.CreateContext();
        var model = Assert.IsType<OwnerPetFormViewModel>(Assert.IsType<ViewResult>(await MyPets(db, author.Id).Edit(id)).Model);

        Assert.Equal(("Draftie", ListingStatus.Draft, PetSpecies.Dog, PetAgeGroup.Puppy), (model.Name, model.ListingStatus!.Value, model.Species!.Value, model.AgeGroup!.Value));
    }

    [Fact]
    public async Task A_draft_returned_with_errors_keeps_its_draft_state_and_choices()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie");

        await using var db = _database.CreateContext();
        var controller = MyPets(db, author.Id);
        var form = new OwnerPetFormViewModel();
        form.CopyFrom(await _database.GetPetAsync(id));
        form.Species = PetSpecies.Cat; // still a Puppy: refused
        form.AgeInformation = AgeInformation.Estimated;
        form.AgeMonths = 3;
        form.Intent = OwnerPetFormViewModel.DraftIntent;

        var model = Assert.IsType<OwnerPetFormViewModel>(Assert.IsType<ViewResult>(await controller.Edit(id, form)).Model);

        Assert.Equal(ListingStatus.Draft, model.ListingStatus); // the page still shows Draft and its draft buttons
        Assert.Equal(OwnerPetFormViewModel.DraftIntent, model.Intent);
        Assert.Equal((PetSpecies.Cat, PetAgeGroup.Puppy, AgeInformation.Estimated, (int?)3), (model.Species!.Value, model.AgeGroup!.Value, model.AgeInformation!.Value, model.AgeMonths));
        Assert.Equal(ListingStatus.Draft, (await _database.GetPetAsync(id)).ListingStatus);
        Assert.Equal(PetSpecies.Dog, (await _database.GetPetAsync(id)).Species); // nothing was saved
    }

    [Fact]
    public async Task Saving_a_draft_again_keeps_it_a_draft_and_stays_on_the_drafts_tab()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie");

        await using var db = _database.CreateContext();
        var controller = MyPets(db, author.Id);
        var form = new OwnerPetFormViewModel();
        form.CopyFrom(await _database.GetPetAsync(id));
        form.Name = "Renamed";
        form.Intent = OwnerPetFormViewModel.DraftIntent;

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Edit(id, form));

        Assert.Equal(StatusTabs.DraftsKey, redirect.RouteValues!["status"]);
        var saved = await _database.GetPetAsync(id);
        Assert.Equal(("Renamed", ListingStatus.Draft), (saved.Name, saved.ListingStatus));
    }

    // ---- Submit for review

    [Fact]
    public async Task Submit_for_review_moves_a_complete_draft_out_of_drafts()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie");

        await using var db = _database.CreateContext();
        var controller = MyPets(db, author.Id);
        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Submit(id));

        Assert.Null(redirect.RouteValues);
        Assert.Equal(MyPetsController.SubmittedMessage, controller.TempData[TempDataKeys.StatusMessage]);
        Assert.Equal(ListingStatus.PendingReview, (await _database.GetPetAsync(id)).ListingStatus);
    }

    [Fact]
    public async Task Submitting_an_incomplete_draft_keeps_it_and_returns_to_drafts()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie", withPhoto: false);

        await using var db = _database.CreateContext();
        var controller = MyPets(db, author.Id);
        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Submit(id));

        Assert.Equal(StatusTabs.DraftsKey, redirect.RouteValues!["status"]);
        Assert.Equal("Before this listing can be sent for review, add at least one photo.", controller.TempData[TempDataKeys.StatusMessage]);
        Assert.Equal(ListingStatus.Draft, (await _database.GetPetAsync(id)).ListingStatus);
    }

    // ---- Delete

    [Fact]
    public async Task Delete_removes_a_draft_for_good()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie");

        await using (var db = _database.CreateContext())
        {
            var controller = MyPets(db, author.Id);
            Assert.Equal(id, Assert.IsType<Pet>(Assert.IsType<ViewResult>(await controller.Delete(id)).Model).Id);
            Assert.IsType<RedirectToActionResult>(await controller.DeleteConfirmed(id));
            Assert.Equal("Listing deleted.", controller.TempData[TempDataKeys.StatusMessage]);
        }

        await using var check = _database.CreateContext();
        Assert.False(await check.Pets.IncludingRemovedPets().AnyAsync(p => p.Id == id));
    }

    // ---- Only the author

    [Fact]
    public async Task Nobody_else_can_open_edit_submit_or_delete_a_draft()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var stranger = await _database.AddUserAsync(UserRole.Rescuer);
        var id = await DraftAsync(author, "Draftie");
        var form = new OwnerPetFormViewModel();
        form.CopyFrom(await _database.GetPetAsync(id));
        form.Name = "Hijacked";
        form.Intent = OwnerPetFormViewModel.SubmitIntent;

        await using (var db = _database.CreateContext())
        {
            var controller = MyPets(db, stranger.Id);
            Assert.IsType<NotFoundResult>(await controller.Edit(id));
            Assert.IsType<NotFoundResult>(await controller.Edit(id, form));
            Assert.IsType<NotFoundResult>(await controller.Submit(id));
            Assert.IsType<NotFoundResult>(await controller.Delete(id));
            Assert.IsType<NotFoundResult>(await controller.DeleteConfirmed(id));
            Assert.IsType<NotFoundResult>(await controller.Photos(id));

            var strangersList = Assert.IsAssignableFrom<IReadOnlyList<Pet>>(Assert.IsType<ViewResult>(await controller.Index(StatusTabs.DraftsKey)).Model);
            Assert.Empty(strangersList);
        }

        var unchanged = await _database.GetPetAsync(id);
        Assert.Equal(("Draftie", ListingStatus.Draft), (unchanged.Name, unchanged.ListingStatus));
    }

    // ---- Public pages

    [Fact]
    public async Task Drafts_never_reach_browse_search_or_the_pet_page()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var id = await DraftAsync(author, "Draftie");

        await using var db = _database.CreateContext();
        var catalog = new PetCatalogService(db, TestDatabase.Addresses);
        Assert.Empty((await catalog.SearchAsync(new PetSearchCriteria { Search = "Draftie" })).Items);
        Assert.Empty((await catalog.SearchAsync(new PetSearchCriteria { Species = PetSpecies.Dog }, adopter.Id)).Items);
        Assert.Empty(await catalog.LatestAsync(10));
        Assert.Empty(await catalog.OpenByRescuerAsync(author.Id, 10));
        Assert.Null(await catalog.FindAsync(id, adopter.Id));
        Assert.Null(await catalog.FindAsync(id, viewerId: null));
        Assert.NotNull(await catalog.FindAsync(id, author.Id));
    }

    // ---- Helpers

    private PetManagementService Manager(ApplicationDbContext db) =>
        new(db, new StoredPhotos(), TestDatabase.Addresses, _database.Notifier, _database.Clock);

    private MyPetsController MyPets(ApplicationDbContext db, string userId)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Role, AppRoles.Rescuer)], "Test")),
        };
        var dashboards = new DashboardService(db, new ChatService(db, new NoPhotoStorage(), _database.Notifier, _database.Clock));
        return new MyPetsController(Manager(db), dashboards, new SavedPetService(db, _database.Clock))
        {
            ControllerContext = new ControllerContext(new ActionContext(http, new RouteData(), new ControllerActionDescriptor())),
            TempData = new TempDataDictionary(http, new PetAgeTests.NullTempData()),
        };
    }

    private static OwnerPetFormViewModel DraftForm(string name) => new()
    {
        Name = name,
        Species = PetSpecies.Dog,
        AgeGroup = PetAgeGroup.Puppy,
        AgeInformation = AgeInformation.Known,
        Sex = PetSex.Male,
        Size = PetSize.Small,
        Intent = OwnerPetFormViewModel.DraftIntent,
    };

    private Task<int> DraftAsync(ApplicationUser author, string name, bool withPhoto = true, string story = "Found near the market.") =>
        CreateAsync(author, name, ListingSaveMode.Draft, withPhoto, story);

    private Task<int> SubmittedAsync(ApplicationUser author, string name) => CreateAsync(author, name, ListingSaveMode.Submit, withPhoto: true);

    private async Task<int> CreateAsync(ApplicationUser author, string name, ListingSaveMode mode, bool withPhoto, string story = "Found near the market.")
    {
        var details = new PetDetails(name, PetSpecies.Dog, null, 2, PetSex.Male, PetSize.Small, "Healthy", story, "Quezon City, Second District")
        {
            AgeGroup = PetAgeGroup.Puppy,
            AgeInformation = AgeInformation.Known,
            Region = "NCR (National Capital Region)",
            Province = "Second District",
            CityOrMunicipality = "Quezon City",
        };
        IReadOnlyList<IFormFile> photos = withPhoto ? [new FakeFile(fileName: "dog.jpg")] : [];

        await using var db = _database.CreateContext();
        var result = await Manager(db).CreateAsync(author.Id, details, photos, mode: mode);
        _database.Clock.Advance(TimeSpan.FromMinutes(1)); // distinct CreatedAt for ordering
        return result.PetId!.Value;
    }

    public void Dispose() => _database.Dispose();

    private sealed class StoredPhotos : Web.Services.Photos.IPhotoStorage
    {
        public Task<Web.Services.Photos.PhotoSaveResult> SaveAsync(IFormFile file, Web.Services.Photos.PhotoCategory category) =>
            Task.FromResult(Web.Services.Photos.PhotoSaveResult.Saved($"/uploads/pets/{Guid.NewGuid():N}.jpg"));

        public void Delete(string? url)
        {
        }

        public string? PrivateFilePath(string? url) => null;
    }
}
