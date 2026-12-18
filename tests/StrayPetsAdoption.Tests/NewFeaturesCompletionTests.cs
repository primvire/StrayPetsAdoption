using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.ViewModels.Account;
using StrayPetsAdoption.Web.ViewModels.Applications;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Tests;

/// <summary>Tests for age requirement (18+), PHLPost ZIP codes, pending-application chat, and user reviews.</summary>
public class NewFeaturesCompletionTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Underage_registration_is_rejected_and_adult_date_of_birth_is_saved()
    {
        using var host = new AccountTestHost(_database);
        var today = DateOnly.FromDateTime(_database.Clock.GetUtcNow().UtcDateTime);
        var minorDob = today.AddYears(-17);
        var adultDob = today.AddYears(-21);

        var minorResult = await host.Accounts().RegisterAsync(
            AccountTestHost.Registration("minor@test.example", dateOfBirth: minorDob));
        Assert.False(minorResult.Succeeded);
        Assert.Equal(AgeRequirement.UnderageMessage, Assert.Single(minorResult.Errors));
        Assert.Empty(host.SentEmails);

        var adultResult = await host.Accounts().RegisterAsync(
            AccountTestHost.Registration("adult@test.example", dateOfBirth: adultDob));
        Assert.True(adultResult.Succeeded);

        await using var db = _database.CreateContext();
        var saved = await db.Users.AsNoTracking().SingleAsync(u => u.Email == "adult@test.example");
        Assert.Equal(adultDob, saved.DateOfBirth);
    }

    // The format rule is the same everywhere (PhilippineZipCode): four digits in the range PHLPost assigns. Whether
    // the code fits the city is a hint (IPostalCodeHintService), never a rejection: see PostalCodeHintTests.
    [Theory]
    [InlineData("4114", true)]
    [InlineData("1100", true)]
    [InlineData("8000", true)]
    [InlineData("0000", false)]
    [InlineData("9999", false)]
    public void PhlPost_zip_validation_checks_format_and_range(string zip, bool expected)
    {
        Assert.Equal(expected, PhilippineZipCode.IsValid(zip));
    }

    [Fact]
    public void PhlPost_suggests_city_zip_and_profile_and_application_forms_enforce_11_digit_mobile()
    {
        var hints = PhlPostPostalCodeCatalog.Load(
            Path.Combine(AppContext.BaseDirectory, "Data", "Psgc", "phlpost-zip.json"), TestDatabase.Addresses);
        Assert.Equal("4114", hints.ForPlace("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas")?.ZipCode);

        var badProfile = new ProfileEditViewModel { ContactNumber = "0917123456" };
        Assert.False(Validator.TryValidateObject(badProfile, new ValidationContext(badProfile), [], validateAllProperties: true));

        var goodProfile = new ProfileEditViewModel { ContactNumber = "09171234567" };
        Assert.True(Validator.TryValidateObject(goodProfile, new ValidationContext(goodProfile), [], validateAllProperties: true));

        var badApp = new ApplicationFormViewModel
        {
            Reason = "Good home", LivingSituation = "House", ContactNumber = "0917-123-4567",
            Region = "CALABARZON", Province = "Cavite", CityOrMunicipality = "City of Dasmariñas",
            Barangay = "Burol I", StreetAddress = "123 St", PostalCode = "4114",
        };
        Assert.False(Validator.TryValidateObject(badApp, new ValidationContext(badApp), [], validateAllProperties: true));
    }

    [Fact]
    public async Task Pending_application_opens_private_chat_and_approval_reuses_same_conversation()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer, "Bantay");

        int conversationId;
        int applicationId;
        await using (var db = _database.CreateContext())
        {
            var service = new AdopterApplicationService(db, TestDatabase.Addresses, _database.Notifier, _database.Clock);
            Assert.Equal(ApplyResult.Success, await service.ApplyAsync(pet.Id, adopter.Id, Samples.Application));

            var application = await db.AdoptionApplications.Include(a => a.Conversation).SingleAsync();
            applicationId = application.Id;
            Assert.NotNull(application.Conversation);
            conversationId = application.Conversation!.Id;
        }

        await using (var db = _database.CreateContext())
        {
            var chat = new ChatService(db, new NoPhotoStorage(), _database.Notifier, _database.Clock);
            var thread = await chat.OpenAsync(conversationId, adopter.Id, viewerIsAdmin: false);
            Assert.NotNull(thread);

            var send = await chat.SendAsync(conversationId, adopter.Id, "Hi! Can we meet this weekend?", null, "m1");
            Assert.Equal(ChatSendStatus.Sent, send.Status);

            var review = new ApplicationReviewService(db, _database.Notifier, _database.Clock);
            Assert.Equal(ApplicationChangeResult.Success, await review.ApproveAsync(applicationId, rescuer.Id));
        }

        await using var checkDb = _database.CreateContext();
        Assert.Equal(1, await checkDb.AdoptionConversations.CountAsync());
        var messages = await checkDb.ChatMessages.Where(m => m.ConversationId == conversationId).OrderBy(m => m.Id).ToListAsync();
        Assert.Contains(messages, m => m.Body == AdoptionConversation.PendingWelcomeText);
        Assert.Contains(messages, m => m.Body == "Hi! Can we meet this weekend?");
        Assert.Contains(messages, m => m.Body == AdoptionConversation.WelcomeText);
    }

    [Fact]
    public async Task User_reviews_support_create_update_average_self_block_and_delete()
    {
        var reviewer = await _database.AddUserAsync(UserRole.Adopter);
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);

        await using (var db = _database.CreateContext())
        {
            db.UserProfiles.Add(new UserProfile { UserId = reviewer.Id, AvatarUrl = "/uploads/avatars/rev.png" });
            await db.SaveChangesAsync();

            var reviews = new UserReviewService(db, _database.Clock);
            Assert.Equal(UserReviewActionStatus.NotAllowed, (await reviews.SubmitOrUpdateAsync(reviewer.Id, reviewer.Id, 5, "Self review")).Status);
            Assert.Equal(UserReviewActionStatus.Invalid, (await reviews.SubmitOrUpdateAsync(reviewer.Id, rescuer.Id, 6, "Invalid stars")).Status);
            Assert.Equal(UserReviewActionStatus.Invalid, (await reviews.SubmitOrUpdateAsync(reviewer.Id, rescuer.Id, 5, "Hi")).Status);

            var created = await reviews.SubmitOrUpdateAsync(reviewer.Id, rescuer.Id, 4, "Very responsive and caring rescuer.");
            Assert.Equal(UserReviewActionStatus.Succeeded, created.Status);
            Assert.False(created.Updated);

            var updated = await reviews.SubmitOrUpdateAsync(reviewer.Id, rescuer.Id, 5, "Updated: smooth handover and healthy pet!");
            Assert.Equal(UserReviewActionStatus.Succeeded, updated.Status);
            Assert.True(updated.Updated);
        }

        await using (var db = _database.CreateContext())
        {
            var reviews = new UserReviewService(db, _database.Clock);
            var summary = await reviews.ListForUserAsync(rescuer.Id, reviewer.Id);
            Assert.Equal(1, summary.TotalCount);
            Assert.Equal(5.0, summary.AverageRating);
            Assert.Equal("/uploads/avatars/rev.png", summary.Reviews[0].Reviewer?.Profile?.AvatarUrl);

            Assert.True(await reviews.DeleteAsync(summary.Reviews[0].Id, reviewer.Id, actorIsAdmin: false));
            Assert.Equal(0, (await reviews.ListForUserAsync(rescuer.Id, reviewer.Id)).TotalCount);
        }
    }

    [Fact]
    public async Task Adopted_pets_leave_active_browse_and_move_to_adopted_archive()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var openPet = await _database.AddPetAsync(rescuer, "OpenCat");
        var adoptedPet = await _database.AddPetAsync(rescuer, "AdoptedCat");

        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(adoptedPet.Id, adopter.Id, Samples.Application);
            var appId = await _database.GetApplicationIdAsync(adoptedPet.Id, adopter.Id);
            Assert.Equal(ApplicationChangeResult.Success, await _database.Reviews(db).ApproveAsync(appId, rescuer.Id));
        }

        await using var readDb = _database.CreateContext();
        var catalog = new Web.Services.Pets.PetCatalogService(readDb);

        var activeIds = (await catalog.SearchAsync(new Web.Services.Pets.PetSearchCriteria())).Items.Select(p => p.Id).ToList();
        Assert.Contains(openPet.Id, activeIds);
        Assert.DoesNotContain(adoptedPet.Id, activeIds);

        var archivedIds = (await catalog.SearchAsync(new Web.Services.Pets.PetSearchCriteria { Status = PetStatus.Adopted })).Items.Select(p => p.Id).ToList();
        Assert.Equal([adoptedPet.Id], archivedIds);
    }

    public void Dispose() => _database.Dispose();
}
