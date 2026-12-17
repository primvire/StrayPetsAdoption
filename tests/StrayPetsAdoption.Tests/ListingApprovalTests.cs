using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Dashboards;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.SavedPets;

namespace StrayPetsAdoption.Tests;

/// <summary>Admin approval workflow for newly created pet listings before they become publicly visible.</summary>
public class ListingApprovalTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task New_listing_starts_pending_and_is_hidden_publicly_until_admin_approves()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var petId = await CreatePendingListingAsync(rescuer.Id, "Bantay");

        var created = await _database.GetPetAsync(petId);
        Assert.Equal(ListingApprovalStatus.Pending, created.ApprovalStatus);
        Assert.Null(created.ListingReviewedAt);
        Assert.Null(created.ListingReviewedByAdminId);

        await using (var db = _database.CreateContext())
        {
            var catalog = new PetCatalogService(db);
            Assert.Empty((await catalog.SearchAsync(new PetSearchCriteria())).Items);
            Assert.Empty(await catalog.LatestAsync(10));
            Assert.Empty(await catalog.OpenByRescuerAsync(rescuer.Id, 10));
            Assert.Null(await catalog.FindAsync(petId, viewerId: null));
            Assert.Null(await catalog.FindAsync(petId, viewerId: adopter.Id));
            Assert.NotNull(await catalog.FindAsync(petId, viewerId: rescuer.Id));

            Assert.Equal(ApplyResult.PetNotFound, await _database.Applications(db).CheckAsync(petId, adopter.Id));
            Assert.Equal(SaveStatus.NotFound, (await new SavedPetService(db, _database.Clock).SetAsync(adopter.Id, petId, save: true)).Status);

            var questions = new PetQuestionService(db, _database.Notifier, _database.Clock);
            Assert.Equal(QuestionActionStatus.NotFound, (await questions.AskAsync(petId, adopter.Id, "Friendly?")).Status);

            var dashboards = Dashboards(db);
            var adminSummary = await dashboards.ForAdminAsync();
            Assert.Equal(1, adminSummary.PendingListings);
            Assert.Equal(0, adminSummary.ActiveListings);

            var rescuerSummary = await dashboards.ForRescuerAsync(rescuer.Id);
            Assert.Equal(0, rescuerSummary.AvailablePets);
            Assert.Equal(1, rescuerSummary.PendingListings);
        }

        // Admin sees the listing in PendingApproval and approves it.
        await using (var db = _database.CreateContext())
        {
            var moderation = Moderation(db);
            Assert.Equal(1, await moderation.CountPendingApprovalAsync());
            var pendingPage = await moderation.SearchAsync(null, AdminListingFilter.PendingApproval, 1);
            Assert.Equal(petId, Assert.Single(pendingPage.Items).Id);

            Assert.Equal(ModerationResult.Success, await moderation.ApproveAsync(petId, _database.Admin.Id));
            Assert.Equal(0, await moderation.CountPendingApprovalAsync());
        }

        var approved = await _database.GetPetAsync(petId);
        Assert.Equal(ListingApprovalStatus.Approved, approved.ApprovalStatus);
        Assert.Equal(_database.Admin.Id, approved.ListingReviewedByAdminId);
        Assert.Equal(_database.Clock.GetUtcNow(), approved.ListingReviewedAt);
        Assert.Contains((petId, ModerationAction.ListingApproved, "Listing approved.", null), _database.Notifier.ListingModerations);

        // Public browsing, applying, saving, Q&A, audit log and dashboard counts now reflect the approved listing.
        await using (var db = _database.CreateContext())
        {
            var catalog = new PetCatalogService(db);
            Assert.Equal(petId, Assert.Single((await catalog.SearchAsync(new PetSearchCriteria())).Items).Id);
            Assert.Equal(petId, Assert.Single(await catalog.LatestAsync(10)).Id);
            Assert.NotNull(await catalog.FindAsync(petId, viewerId: null));

            Assert.Equal(ApplyResult.Success, await _database.Applications(db).CheckAsync(petId, adopter.Id));
            Assert.Equal(SaveStatus.Saved, (await new SavedPetService(db, _database.Clock).SetAsync(adopter.Id, petId, save: true)).Status);

            var questions = new PetQuestionService(db, _database.Notifier, _database.Clock);
            Assert.Equal(QuestionActionStatus.Succeeded, (await questions.AskAsync(petId, adopter.Id, "House trained?")).Status);

            var history = await new ModerationHistory(db).ForPetAsync(petId);
            Assert.Equal(ModerationAction.ListingApproved, Assert.Single(history).Action);

            var dashboards = Dashboards(db);
            var adminSummary = await dashboards.ForAdminAsync();
            Assert.Equal(0, adminSummary.PendingListings);
            Assert.Equal(1, adminSummary.ActiveListings);
        }
    }

    [Fact]
    public async Task Rejecting_records_feedback_keeps_listing_hidden_and_editing_resubmits_for_review()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var petId = await CreatePendingListingAsync(rescuer.Id, "Brownie");

        await using (var db = _database.CreateContext())
        {
            var moderation = Moderation(db);
            Assert.Equal(ModerationResult.NotAllowed, await moderation.RejectAsync(petId, _database.Admin.Id, "   "));
            Assert.Equal(ModerationResult.Success, await moderation.RejectAsync(petId, _database.Admin.Id, "Upload a clearer photo."));
        }

        var rejected = await _database.GetPetAsync(petId);
        Assert.Equal(ListingApprovalStatus.Rejected, rejected.ApprovalStatus);
        Assert.Equal("Upload a clearer photo.", rejected.ListingRejectionReason);
        Assert.Contains((petId, ModerationAction.ListingRejected, "Upload a clearer photo.", null), _database.Notifier.ListingModerations);

        // Stays invisible publicly while owner can view & edit to resubmit.
        await using (var db = _database.CreateContext())
        {
            Assert.Empty((await new PetCatalogService(db).SearchAsync(new PetSearchCriteria())).Items);
            Assert.Null(await new PetCatalogService(db).FindAsync(petId, adopter.Id));
            Assert.NotNull(await new PetCatalogService(db).FindAsync(petId, rescuer.Id));
            Assert.Equal(1, (await Dashboards(db).ForRescuerAsync(rescuer.Id)).RejectedListings);

            var pets = new PetManagementService(db, new StubPhotos(), TestDatabase.Addresses);
            Assert.Equal(PetReuniteResult.NotFound, await pets.MarkReunitedAsync(petId, rescuer.Id));

            var details = TestDatabase.DetailsOf(rejected, "Brownie Updated");
            var saved = await pets.UpdateAsync(petId, rescuer.Id, details, rejected.RowVersion);
            Assert.True(saved.WasResubmitted);
            Assert.Equal(petId, saved.PetId);
        }

        var resubmitted = await _database.GetPetAsync(petId);
        Assert.Equal(ListingApprovalStatus.Pending, resubmitted.ApprovalStatus);
        Assert.Null(resubmitted.ListingRejectionReason);

        // Admin approves after resubmission; future edits keep it approved.
        await using (var db = _database.CreateContext())
        {
            var moderation = Moderation(db);
            var queue = await moderation.SearchAsync(null, AdminListingFilter.PendingApproval, 1);
            Assert.Equal(petId, Assert.Single(queue.Items).Id);
            Assert.Equal(ModerationResult.Success, await moderation.ApproveAsync(petId, _database.Admin.Id));
            Assert.Equal(ModerationResult.NotAllowed, await moderation.ApproveAsync(petId, _database.Admin.Id));
            Assert.Equal(ModerationResult.NotAllowed, await moderation.RejectAsync(petId, _database.Admin.Id, "Too late"));
        }

        var afterApproval = await _database.GetPetAsync(petId);
        await using (var db = _database.CreateContext())
        {
            var pets = new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses);
            var updatedApproved = await pets.UpdateAsync(petId, rescuer.Id, TestDatabase.DetailsOf(afterApproval, "Brownie v2"), afterApproval.RowVersion);
            Assert.False(updatedApproved.WasResubmitted);
        }

        Assert.Equal(ListingApprovalStatus.Approved, (await _database.GetPetAsync(petId)).ApprovalStatus);
    }

    [Fact]
    public async Task Approval_and_rejection_emails_include_expected_details_and_links()
    {
        var owner = await _database.AddUserAsync(UserRole.Shelter);
        var pet = await _database.AddPetAsync(owner, "Luna", approved: false);
        var composer = new AdoptionEmailComposer("https://furever.example");

        var approvedMail = composer.ListingModerated(pet, owner, ModerationAction.ListingApproved, "Listing approved.", null);
        Assert.Equal("Your listing for Luna was approved", approvedMail.Subject);
        Assert.Contains("https://furever.example/Pets/Details/", approvedMail.Body);

        var rejectedMail = composer.ListingModerated(pet, owner, ModerationAction.ListingRejected, "Add vaccination dates.", null);
        Assert.Equal("Your listing for Luna needs changes", rejectedMail.Subject);
        Assert.Contains("Add vaccination dates.", rejectedMail.Body);
        Assert.Contains($"https://furever.example/MyPets/Edit/{pet.Id}", rejectedMail.Body);
        Assert.DoesNotContain("/Pets/Details/", rejectedMail.Body);
    }

    private async Task<int> CreatePendingListingAsync(string rescuerId, string name)
    {
        await using var db = _database.CreateContext();
        var details = new PetDetails(
            name,
            PetSpecies.Dog,
            "Aspin",
            12,
            PetSex.Male,
            PetSize.Medium,
            "Healthy",
            "Friendly rescue waiting for review",
            "Quezon City, Second District")
        {
            Region = "NCR (National Capital Region)",
            Province = "Second District",
            CityOrMunicipality = "Quezon City",
        };
        var result = await new PetManagementService(db, new StubPhotos(), TestDatabase.Addresses)
            .CreateAsync(rescuerId, details, [DbInitializer.PlaceholderPhoto(name, SKColors.Sienna)]);
        Assert.NotNull(result.PetId);
        return result.PetId!.Value;
    }

    private ListingModerationService Moderation(ApplicationDbContext db) => new(
        db,
        new NoPhotoStorage(),
        TestDatabase.Addresses,
        _database.Notifier,
        _database.Clock,
        new SavedSearchAlertService(db, TestDatabase.Addresses, _database.Notifier, _database.Clock));

    private DashboardService Dashboards(ApplicationDbContext db) =>
        new(db, new ChatService(db, new NoPhotoStorage(), _database.Notifier, _database.Clock));

    public void Dispose() => _database.Dispose();

    private sealed class StubPhotos : IPhotoStorage
    {
        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category) =>
            Task.FromResult(PhotoSaveResult.Saved($"/uploads/pets/{Guid.NewGuid():N}.jpg"));

        public void Delete(string? url)
        {
        }

        public string? PrivateFilePath(string? url) => null;
    }
}
