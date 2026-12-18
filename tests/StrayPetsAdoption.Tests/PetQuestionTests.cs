using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Pre-application Q&A rules: asking, replying, notifications, moderation and closures.</summary>
public class PetQuestionTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Members_can_ask_questions_owners_can_answer_and_notifications_are_queued()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer, "Koko");

        await using (var db = _database.CreateContext())
        {
            var service = Questions(db);
            Assert.Equal(QuestionActionStatus.Succeeded, (await service.AskAsync(pet.Id, adopter.Id, "Is she litter trained?")).Status);
            Assert.Single(_database.Notifier.QuestionsAsked);
        }

        int questionId;
        await using (var db = _database.CreateContext())
        {
            var list = await Questions(db).ListForPetAsync(pet.Id, viewerId: null);
            var item = Assert.Single(list);
            questionId = item.Id;
            Assert.Equal("Is she litter trained?", item.QuestionText);
            Assert.False(item.IsAnswered);

            // Stranger cannot answer, only the listing owner.
            Assert.Equal(QuestionActionStatus.NotFound, (await Questions(db).AnswerAsync(pet.Id, questionId, adopter.Id, "Yes")).Status);
            Assert.Equal(QuestionActionStatus.Succeeded, (await Questions(db).AnswerAsync(pet.Id, questionId, rescuer.Id, "Yes, fully litter trained!")).Status);
            Assert.Equal([questionId], _database.Notifier.QuestionsAnswered);
        }

        await using var verifyDb = _database.CreateContext();
        var updated = Assert.Single(await Questions(verifyDb).ListForPetAsync(pet.Id, viewerId: null));
        Assert.Equal("Yes, fully litter trained!", updated.AnswerText);
    }

    [Fact]
    public async Task Closed_pets_own_pets_blank_questions_suspended_askers_and_limits_are_enforced()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var suspended = await _database.AddUserAsync(UserRole.Adopter, suspended: true);
        var pet = await _database.AddPetAsync(rescuer, "Toby");

        await using (var db = _database.CreateContext())
        {
            var service = Questions(db);
            Assert.Equal(QuestionActionStatus.NotAllowed, (await service.AskAsync(pet.Id, rescuer.Id, "Self question")).Status);
            Assert.Equal(QuestionActionStatus.NotAllowed, (await service.AskAsync(pet.Id, _database.Admin.Id, "Admin question")).Status);
            Assert.Equal(QuestionActionStatus.NotAllowed, (await service.AskAsync(pet.Id, suspended.Id, "Suspended question")).Status);
            Assert.Equal(QuestionActionStatus.Invalid, (await service.AskAsync(pet.Id, adopter.Id, "   ")).Status);

            for (var i = 1; i <= PetQuestion.MaxPerMemberPerPet; i++)
            {
                Assert.Equal(QuestionActionStatus.Succeeded, (await service.AskAsync(pet.Id, adopter.Id, $"Question {i}")).Status);
            }

            Assert.Equal(QuestionActionStatus.LimitReached, (await service.AskAsync(pet.Id, adopter.Id, "Question 6")).Status);
        }

        // Closing the pet blocks new questions while keeping answered Q&A readable.
        await using (var closeDb = _database.CreateContext())
        {
            var tracked = await closeDb.Pets.FindAsync(pet.Id);
            tracked!.TryMarkReunited();
            await closeDb.SaveChangesAsync();

            var secondAdopter = await _database.AddUserAsync(UserRole.Adopter);
            Assert.Equal(QuestionActionStatus.NotAllowed, (await Questions(closeDb).AskAsync(pet.Id, secondAdopter.Id, "Still available?")).Status);
        }
    }

    [Fact]
    public async Task Only_asker_owner_or_admin_can_delete_a_question()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var asker = await _database.AddUserAsync(UserRole.Adopter);
        var stranger = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer);

        await using (var db = _database.CreateContext())
        {
            await Questions(db).AskAsync(pet.Id, asker.Id, "Friendly with kids?");
        }

        await using var checkDb = _database.CreateContext();
        var service = Questions(checkDb);
        var qId = (await service.ListForPetAsync(pet.Id, null)).Single().Id;

        Assert.False(await service.DeleteAsync(pet.Id, qId, stranger.Id, actorIsAdmin: false));
        Assert.True(await service.DeleteAsync(pet.Id, qId, asker.Id, actorIsAdmin: false));
        Assert.Empty(await service.ListForPetAsync(pet.Id, null));
    }

    [Fact]
    public async Task Questions_viewer_and_pet_details_load_profile_avatars()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var asker = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer, "Milo");

        await using (var db = _database.CreateContext())
        {
            db.UserProfiles.AddRange(
                new UserProfile { UserId = rescuer.Id, AvatarUrl = "/uploads/avatars/rescuer.png" },
                new UserProfile { UserId = asker.Id, AvatarUrl = "/uploads/avatars/asker.png" });
            await db.SaveChangesAsync();

            Assert.Equal(QuestionActionStatus.Succeeded, (await Questions(db).AskAsync(pet.Id, asker.Id, "Is he friendly?")).Status);
        }

        await using var readDb = _database.CreateContext();
        var questions = Questions(readDb);
        var item = Assert.Single(await questions.ListForPetAsync(pet.Id, viewerId: asker.Id));
        var viewer = await questions.FindViewerAsync(asker.Id);
        var loadedPet = await new PetCatalogService(readDb).FindAsync(pet.Id, asker.Id);

        Assert.Equal("/uploads/avatars/asker.png", item.Asker?.Profile?.AvatarUrl);
        Assert.Equal("/uploads/avatars/asker.png", viewer?.Profile?.AvatarUrl);
        Assert.Equal("/uploads/avatars/rescuer.png", loadedPet?.Rescuer?.Profile?.AvatarUrl);
    }

    private PetQuestionService Questions(ApplicationDbContext db) => new(db, _database.Notifier, _database.Clock);

    public void Dispose() => _database.Dispose();
}
