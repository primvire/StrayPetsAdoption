using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Areas.Admin.Controllers;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Dashboards;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// Drafts and admin review: rescuers save drafts or send listings for review, nothing is public until an
/// administrator approves it, rejected listings stay private and can be resubmitted, and only administrators decide.
/// </summary>
public class ListingReviewTests : IDisposable
{
    private readonly TestDatabase _database = new();

    // ---- Drafts

    [Fact]
    public async Task A_draft_can_be_saved_without_photos_story_or_location_and_stays_private()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var details = Details() with { Story = string.Empty, HealthStatus = string.Empty, Region = null, Province = null, CityOrMunicipality = null, AgeMonths = null };

        PetSaveResult result;
        await using (var db = _database.CreateContext())
        {
            result = await Manager(db).CreateAsync(rescuer.Id, details, [], mode: ListingSaveMode.Draft);
        }

        Assert.NotNull(result.PetId);
        Assert.Equal(ListingStatus.Draft, result.ListingStatus);
        var pet = await _database.GetPetAsync(result.PetId!.Value);
        Assert.Equal((ListingStatus.Draft, string.Empty, (string?)null), (pet.ListingStatus, pet.Location, pet.Region));
        await AssertPublicAsync(pet.Id, visible: false);
        Assert.NotNull(await Catalog().FindAsync(pet.Id, rescuer.Id)); // its author can still open it
    }

    [Fact]
    public async Task A_draft_with_a_partial_location_is_still_refused()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await using var db = _database.CreateContext();

        var result = await Manager(db).CreateAsync(rescuer.Id, Details() with { CityOrMunicipality = "Nowhere" }, [], mode: ListingSaveMode.Draft);

        Assert.True(result.IsInvalidLocation);
    }

    [Fact]
    public async Task The_save_as_draft_button_skips_the_completeness_rules()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await using var db = _database.CreateContext();
        var controller = PetAgeTests.MyPets(db, rescuer.Id, _database);
        var form = new OwnerPetFormViewModel
        {
            Name = "Bantay", Species = PetSpecies.Dog, AgeGroup = PetAgeGroup.Puppy, AgeInformation = AgeInformation.Known,
            Sex = PetSex.Male, Size = PetSize.Small, Intent = OwnerPetFormViewModel.DraftIntent,
        };
        // What model binding reports for the empty required fields.
        controller.ModelState.AddModelError(nameof(form.Story), "Required");
        controller.ModelState.AddModelError(nameof(form.HealthStatus), "Required");
        controller.ModelState.AddModelError(nameof(form.Region), "Required");

        var result = await controller.Create(form);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(MyPetsController.DraftSavedMessage, controller.TempData[TempDataKeys.StatusMessage]);
        Assert.Equal(ListingStatus.Draft, (await db.Pets.SingleAsync()).ListingStatus);
    }

    [Fact]
    public async Task Submitting_from_the_form_still_needs_a_photo()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await using var db = _database.CreateContext();
        var controller = PetAgeTests.MyPets(db, rescuer.Id, _database);
        var form = new OwnerPetFormViewModel
        {
            Name = "Bantay", Species = PetSpecies.Dog, AgeGroup = PetAgeGroup.Puppy, AgeInformation = AgeInformation.Known, AgeMonths = 2,
            Sex = PetSex.Male, Size = PetSize.Small, HealthStatus = "ok", Story = "s", Region = "NCR (National Capital Region)",
            Province = "Second District", CityOrMunicipality = "Quezon City", Intent = OwnerPetFormViewModel.SubmitIntent,
        };

        Assert.IsType<ViewResult>(await controller.Create(form));
        Assert.True(controller.ModelState.ContainsKey(nameof(form.Photos)));
        Assert.Empty(db.Pets);
    }

    [Fact]
    public async Task A_complete_draft_can_be_submitted_and_an_incomplete_one_says_what_is_missing()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var draftId = await CreateAsync(rescuer, ListingSaveMode.Draft, Details() with { Story = string.Empty });

        await using (var db = _database.CreateContext())
        {
            var (result, missing) = await Manager(db).SubmitForReviewAsync(draftId, rescuer.Id);
            Assert.Equal(PetSubmitResult.Incomplete, result);
            Assert.Equal(["the story"], missing);
        }

        await EditAsync(rescuer, draftId, d => d with { Story = "Found near the market." }, ListingSaveMode.Draft);
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(PetSubmitResult.Submitted, (await Manager(db).SubmitForReviewAsync(draftId, rescuer.Id)).Result);
        }

        var pet = await _database.GetPetAsync(draftId);
        Assert.Equal(ListingStatus.PendingReview, pet.ListingStatus);
        Assert.Equal(_database.Clock.GetUtcNow(), pet.SubmittedForReviewAt);
        await AssertPublicAsync(draftId, visible: false);
    }

    [Fact]
    public async Task Only_the_author_can_submit_edit_or_see_a_draft()
    {
        var author = await _database.AddUserAsync(UserRole.Rescuer);
        var other = await _database.AddUserAsync(UserRole.Rescuer);
        var draftId = await CreateAsync(author, ListingSaveMode.Draft);

        await using var db = _database.CreateContext();
        Assert.Equal(PetSubmitResult.NotFound, (await Manager(db).SubmitForReviewAsync(draftId, other.Id)).Result);
        Assert.Null(await Manager(db).FindEditableAsync(draftId, other.Id));
        Assert.Null(await Catalog().FindAsync(draftId, other.Id));
        Assert.Null(await Catalog().FindAsync(draftId, viewerId: null));
    }

    [Fact]
    public async Task An_author_can_delete_a_draft()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var draftId = await CreateAsync(rescuer, ListingSaveMode.Draft);

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(PetDeleteResult.Deleted, await Manager(db).DeleteAsync(draftId, rescuer.Id));
        }

        await using var check = _database.CreateContext();
        Assert.False(await check.Pets.IncludingRemovedPets().AnyAsync(p => p.Id == draftId));
    }

    [Fact]
    public async Task A_pending_listing_can_be_moved_back_to_draft()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var petId = await CreateAsync(rescuer, ListingSaveMode.Submit);

        await EditAsync(rescuer, petId, d => d, ListingSaveMode.Draft);

        Assert.Equal(ListingStatus.Draft, (await _database.GetPetAsync(petId)).ListingStatus);
    }

    // ---- Review

    [Fact]
    public async Task A_new_listing_waits_for_review_and_is_public_only_after_approval()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var petId = await CreateAsync(rescuer, ListingSaveMode.Submit);
        Assert.Equal(ListingStatus.PendingReview, (await _database.GetPetAsync(petId)).ListingStatus);
        await AssertPublicAsync(petId, visible: false);

        await using (var db = _database.CreateContext())
        {
            var queue = await Moderation(db).ReviewQueueAsync(1);
            Assert.Equal([petId], queue.Items.Select(p => p.Id));
            Assert.Equal(1, (await new DashboardService(db, new ChatService(db, new NoPhotoStorage(), _database.Notifier, _database.Clock)).ForAdminAsync()).ListingsAwaitingReview);

            Assert.Equal(ModerationResult.Success, await Moderation(db).ApproveAsync(petId, _database.Admin.Id));
        }

        var pet = await _database.GetPetAsync(petId);
        Assert.Equal((ListingStatus.Approved, _database.Admin.Id), (pet.ListingStatus, pet.ListingReviewedById));
        Assert.NotNull(pet.ListingReviewedAt);
        await AssertPublicAsync(petId, visible: true);
        Assert.Contains(_database.Notifier.ListingModerations, m => m.PetId == petId && m.Action == ModerationAction.ListingApproved);

        await using var check = _database.CreateContext();
        Assert.True(await check.ModerationLogs.AnyAsync(l => l.PetId == petId && l.Action == ModerationAction.ListingApproved && l.AdminId == _database.Admin.Id));
        Assert.Empty((await Moderation(check).ReviewQueueAsync(1)).Items);
    }

    [Fact]
    public async Task A_rejected_listing_stays_private_with_its_reason_and_can_be_resubmitted()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var petId = await CreateAsync(rescuer, ListingSaveMode.Submit);

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ModerationResult.Success, await Moderation(db).RejectAsync(petId, _database.Admin.Id, "  Photos are unclear  "));
        }

        var rejected = await _database.GetPetAsync(petId);
        Assert.Equal((ListingStatus.Rejected, "Photos are unclear"), (rejected.ListingStatus, rejected.RejectionReason));
        await AssertPublicAsync(petId, visible: false);
        Assert.Contains(_database.Notifier.ListingModerations, m => m.Action == ModerationAction.ListingRejected && m.Reason == "Photos are unclear");

        await EditAsync(rescuer, petId, d => d with { Story = "New, clearer story." }, ListingSaveMode.Submit);

        var resubmitted = await _database.GetPetAsync(petId);
        Assert.Equal((ListingStatus.PendingReview, (string?)null), (resubmitted.ListingStatus, resubmitted.RejectionReason));
        await AssertPublicAsync(petId, visible: false);
    }

    [Fact]
    public async Task A_rejection_reason_is_optional()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var petId = await CreateAsync(rescuer, ListingSaveMode.Submit);

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ModerationResult.Success, await Moderation(db).RejectAsync(petId, _database.Admin.Id, "   "));
        }

        Assert.Null((await _database.GetPetAsync(petId)).RejectionReason);
        await using var check = _database.CreateContext();
        Assert.Equal(ListingModerationService.RejectedLogReason, (await check.ModerationLogs.SingleAsync(l => l.PetId == petId)).Reason);
    }

    [Fact]
    public async Task Only_pending_listings_can_be_approved_or_rejected()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var draftId = await CreateAsync(rescuer, ListingSaveMode.Draft);
        var posted = await _database.AddPetAsync(rescuer, "Posted");

        await using var db = _database.CreateContext();
        Assert.Equal(ModerationResult.NotAllowed, await Moderation(db).ApproveAsync(draftId, _database.Admin.Id));
        Assert.Equal(ModerationResult.NotAllowed, await Moderation(db).RejectAsync(posted.Id, _database.Admin.Id, "no"));
        Assert.Equal(ModerationResult.NotAllowed, await Moderation(db).ApproveAsync(posted.Id, _database.Admin.Id));
        Assert.Equal(ModerationResult.NotFound, await Moderation(db).ApproveAsync(9999, _database.Admin.Id));
        Assert.Equal(ListingStatus.Draft, (await _database.GetPetAsync(draftId)).ListingStatus);
    }

    [Fact]
    public async Task An_approved_listing_stays_posted_when_its_author_edits_it()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);

        await EditAsync(rescuer, pet.Id, d => d with { Story = "Update" }, ListingSaveMode.Draft);

        Assert.Equal(ListingStatus.Approved, (await _database.GetPetAsync(pet.Id)).ListingStatus);
        await using var db = _database.CreateContext();
        Assert.Equal(PetSubmitResult.AlreadyPosted, (await Manager(db).SubmitForReviewAsync(pet.Id, rescuer.Id)).Result);
    }

    // ---- Who decides

    [Fact]
    public void Only_administrators_reach_the_review_actions()
    {
        var authorize = typeof(ListingsController).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true).Cast<AuthorizeAttribute>().Single();
        Assert.Equal(AppRoles.Admin, authorize.Roles);

        foreach (var name in new[] { nameof(ListingsController.Approve), nameof(ListingsController.Reject), nameof(ListingsController.Review) })
        {
            var method = typeof(ListingsController).GetMethod(name)!;
            Assert.Empty(method.GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true));
        }

        Assert.NotEmpty(typeof(ListingsController).GetMethod(nameof(ListingsController.Approve))!.GetCustomAttributes(typeof(HttpPostAttribute), inherit: true));
        Assert.NotEmpty(typeof(ListingsController).GetMethod(nameof(ListingsController.Reject))!.GetCustomAttributes(typeof(HttpPostAttribute), inherit: true));

        // Rescuers can send listings for review but have no way to approve them.
        Assert.Null(typeof(MyPetsController).GetMethod("Approve"));
        Assert.NotEmpty(typeof(MyPetsController).GetMethod(nameof(MyPetsController.Submit))!.GetCustomAttributes(typeof(HttpPostAttribute), inherit: true));
    }

    // ---- Public pages

    [Fact]
    public async Task Unposted_listings_never_reach_public_pages_or_questions()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var draftId = await CreateAsync(rescuer, ListingSaveMode.Draft);
        var pendingId = await CreateAsync(rescuer, ListingSaveMode.Submit);
        var posted = await _database.AddPetAsync(rescuer, "Posted");

        var catalog = Catalog();
        var results = await catalog.SearchAsync(new PetSearchCriteria());
        Assert.Equal([posted.Id], results.Items.Select(p => p.Id));
        Assert.Equal([posted.Id], (await catalog.LatestAsync(10)).Select(p => p.Id));
        Assert.Equal([posted.Id], (await catalog.OpenByRescuerAsync(rescuer.Id, 10)).Select(p => p.Id));

        await using var db = _database.CreateContext();
        var questions = new PetQuestionService(db, _database.Notifier, _database.Clock);
        Assert.Equal(QuestionActionStatus.NotFound, (await questions.AskAsync(pendingId, adopter.Id, "Is she good with kids?")).Status);
        Assert.Empty(await questions.ListForPetAsync(draftId, adopter.Id));
        Assert.Equal(Web.Services.Applications.ApplyResult.PetNotFound, await _database.Applications(db).CheckAsync(pendingId, adopter.Id));
    }

    [Fact]
    public async Task My_pets_tabs_separate_drafts_from_listings_in_review()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await CreateAsync(rescuer, ListingSaveMode.Draft);
        await CreateAsync(rescuer, ListingSaveMode.Submit);
        await _database.AddPetAsync(rescuer, "Posted");

        await using var db = _database.CreateContext();
        var all = await Manager(db).ListAsync(rescuer.Id);
        var drafts = Web.ViewModels.Common.StatusTabs.Filter(all, "drafts", Web.ViewModels.Common.StatusTabs.PetGroups, k => $"/MyPets?status={k}", out var tabs);

        Assert.Equal([ListingStatus.Draft], drafts.Select(p => p.ListingStatus));
        Assert.Equal((1, 1, 1, 0), (tabs.Single(t => t.Key == "open").Count, tabs.Single(t => t.Key == "drafts").Count,
            tabs.Single(t => t.Key == "review").Count, tabs.Single(t => t.Key == "rejected").Count));
    }

    // ---- Helpers

    private PetManagementService Manager(ApplicationDbContext db) =>
        new(db, new OnePhotoStorage(), TestDatabase.Addresses, _database.Notifier, _database.Clock);

    private ListingModerationService Moderation(ApplicationDbContext db) =>
        new(db, new OnePhotoStorage(), TestDatabase.Addresses, _database.Notifier, _database.Clock);

    private PetCatalogService Catalog() => new(_database.CreateContext(), TestDatabase.Addresses);

    private static PetDetails Details() => new(
        "Bantay", PetSpecies.Dog, null, 2, PetSex.Male, PetSize.Small, "Healthy", "Found near the market.", "Quezon City, Second District")
    {
        AgeGroup = PetAgeGroup.Puppy,
        AgeInformation = AgeInformation.Known,
        Region = "NCR (National Capital Region)",
        Province = "Second District",
        CityOrMunicipality = "Quezon City",
    };

    private async Task<int> CreateAsync(ApplicationUser rescuer, ListingSaveMode mode, PetDetails? details = null)
    {
        await using var db = _database.CreateContext();
        IReadOnlyList<IFormFile> photos = [new FakeFile(fileName: "dog.jpg")];
        var result = await Manager(db).CreateAsync(rescuer.Id, details ?? Details(), photos, mode: mode);
        return result.PetId!.Value;
    }

    private async Task EditAsync(ApplicationUser rescuer, int petId, Func<PetDetails, PetDetails> change, ListingSaveMode mode)
    {
        var pet = await _database.GetPetAsync(petId);
        var details = change(TestDatabase.DetailsOf(pet) with { AgeGroup = pet.AgeGroup, AgeInformation = pet.AgeInformation });
        await using var db = _database.CreateContext();
        var result = await Manager(db).UpdateAsync(petId, rescuer.Id, details, pet.RowVersion, mode: mode);
        Assert.Equal(petId, result.PetId);
    }

    private async Task AssertPublicAsync(int petId, bool visible)
    {
        await using var db = _database.CreateContext();
        Assert.Equal(visible, await db.Pets.PubliclyVisible().AnyAsync(p => p.Id == petId));
        Assert.Equal(visible, await Catalog().FindAsync(petId, viewerId: null) is not null);
    }

    public void Dispose() => _database.Dispose();

    private sealed class OnePhotoStorage : Web.Services.Photos.IPhotoStorage
    {
        public Task<Web.Services.Photos.PhotoSaveResult> SaveAsync(IFormFile file, Web.Services.Photos.PhotoCategory category) =>
            Task.FromResult(Web.Services.Photos.PhotoSaveResult.Saved($"/uploads/pets/{Guid.NewGuid():N}.jpg"));

        public void Delete(string? url)
        {
        }

        public string? PrivateFilePath(string? url) => null;
    }
}
