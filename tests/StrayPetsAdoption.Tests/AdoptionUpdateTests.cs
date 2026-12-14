using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Tests;

/// <summary>Post-adoption updates: participant checks, private photo storage, suspensions and notifications.</summary>
public class AdoptionUpdateTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly UpdatePhotos _photos = new();

    [Fact]
    public async Task Participants_can_share_updates_and_private_photo_access_is_restricted()
    {
        var (conversationId, adopter, rescuer) = await ApprovedAdoptionAsync();
        var stranger = (await _database.AddUserAsync(UserRole.Adopter)).Id;

        await using (var db = _database.CreateContext())
        {
            var service = Updates(db);
            var result = await service.PostAsync(
                conversationId,
                adopter,
                AdoptionMilestone.FirstWeek,
                "Settling in well!",
                new FakeFile(fileName: "home.png"));

            Assert.Equal(AdoptionUpdateStatus.Posted, result.Status);
            Assert.Equal(PhotoCategory.Chat, Assert.Single(_photos.Categories));
            Assert.Single(_database.Notifier.AdoptionUpdatesPosted);
        }

        await using var readDb = _database.CreateContext();
        var list = await Updates(readDb).ListAsync(conversationId, rescuer, viewerIsAdmin: false);
        var item = Assert.Single(list!);
        Assert.Equal(AdoptionMilestone.FirstWeek, item.Milestone);
        Assert.Equal("Settling in well!", item.Note);
        var fileName = Path.GetFileName(item.PhotoUrl!);

        var chat = Chat(readDb);
        Assert.NotNull(await chat.FindPhotoFileAsync(fileName, adopter, false));
        Assert.NotNull(await chat.FindPhotoFileAsync(fileName, rescuer, false));
        Assert.NotNull(await chat.FindPhotoFileAsync(fileName, _database.Admin.Id, true));
        Assert.Null(await chat.FindPhotoFileAsync(fileName, stranger, false));
        Assert.Null(await Updates(readDb).ListAsync(conversationId, stranger, false));
    }

    [Fact]
    public async Task Admins_strangers_suspended_counterparts_and_bad_uploads_are_blocked()
    {
        var (conversationId, adopter, rescuer) = await ApprovedAdoptionAsync();
        var stranger = (await _database.AddUserAsync(UserRole.Adopter)).Id;

        await using (var db = _database.CreateContext())
        {
            var service = Updates(db);
            Assert.Equal(AdoptionUpdateStatus.NotAllowed, (await service.PostAsync(conversationId, stranger, AdoptionMilestone.JustSharing, "Hi", null)).Status);
            Assert.Equal(AdoptionUpdateStatus.NotAllowed, (await service.PostAsync(conversationId, _database.Admin.Id, AdoptionMilestone.JustSharing, "Hi", null)).Status);
            Assert.Equal(AdoptionUpdateStatus.Invalid, (await service.PostAsync(conversationId, adopter, AdoptionMilestone.JustSharing, "   ", null)).Status);
            Assert.Equal(AdoptionUpdateStatus.Invalid, (await service.PostAsync(conversationId, adopter, AdoptionMilestone.JustSharing, new string('x', AdoptionUpdate.MaxNoteLength + 1), null)).Status);

            _photos.Reject = true;
            var badPhoto = await service.PostAsync(conversationId, adopter, AdoptionMilestone.JustSharing, "Note", new FakeFile(fileName: "bad.gif"));
            Assert.Equal(AdoptionUpdateStatus.Invalid, badPhoto.Status);
            Assert.Empty(await service.ListAsync(conversationId, adopter, false) ?? []);
        }

        // Suspending the counterpart pauses new updates while keeping read access.
        await using (var suspendDb = _database.CreateContext())
        {
            (await suspendDb.Users.SingleAsync(u => u.Id == rescuer)).TrySuspend("Test");
            await suspendDb.SaveChangesAsync();

            Assert.Equal(AdoptionUpdateStatus.NotAllowed, (await Updates(suspendDb).PostAsync(conversationId, adopter, AdoptionMilestone.OneMonth, "Paused check", null)).Status);
        }
    }

    private ChatService Chat(ApplicationDbContext db) => new(db, _photos, _database.Notifier, _database.Clock);

    private AdoptionUpdateService Updates(ApplicationDbContext db) => new(db, Chat(db), _photos, _database.Notifier, _database.Clock);

    private async Task<(int ConversationId, string Adopter, string Rescuer)> ApprovedAdoptionAsync()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, "Coco");
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await using var db = _database.CreateContext();
        Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(pet.Id, adopter, Samples.Application));
        Assert.Equal(ApplicationChangeResult.Success, await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(pet.Id, adopter), rescuer.Id));
        var convId = await db.AdoptionConversations.Where(c => c.PetId == pet.Id).Select(c => c.Id).SingleAsync();
        return (convId, adopter, rescuer.Id);
    }

    public void Dispose() => _database.Dispose();

    private sealed class UpdatePhotos : IPhotoStorage
    {
        public bool Reject { get; set; }

        public List<PhotoCategory> Categories { get; } = [];

        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
        {
            if (Reject)
            {
                return Task.FromResult(PhotoSaveResult.Invalid("The photo must be a .jpg, .jpeg, .png or .webp file."));
            }

            Categories.Add(category);
            return Task.FromResult(PhotoSaveResult.Saved($"{LocalPhotoStorage.UrlPrefix(category)}{Guid.NewGuid():N}.png"));
        }

        public void Delete(string? url)
        {
        }

        public string? PrivateFilePath(string? url) =>
            url?.StartsWith(LocalPhotoStorage.ChatPhotoPath, StringComparison.Ordinal) == true ? "C:/chat/" + Path.GetFileName(url) : null;
    }
}
