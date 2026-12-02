using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Tests;

/// <summary>The admin audit log, and history that must stay reachable after a listing is removed or archived.</summary>
public class AuditAndHistoryTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Audit_log_is_newest_first_25_a_page()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        for (var i = 1; i <= 30; i++)
        {
            await LogAsync(ModerationAction.ListingEdited, $"Edit {i}", petId: pet.Id);
        }

        await using var db = _database.CreateContext();
        var history = new ModerationHistory(db);
        var first = await history.SearchAsync(null, null, 1);
        var second = await history.SearchAsync(null, null, 2);

        Assert.Equal((30, 2, 25), (first.TotalCount, first.TotalPages, first.Items.Count));
        Assert.Equal("Edit 30", first.Items[0].Reason);
        Assert.Equal(["Edit 5", "Edit 4", "Edit 3", "Edit 2", "Edit 1"], second.Items.Select(e => e.Reason));
        Assert.Equal(("admin@test.example", "Mingming"), (first.Items[0].AdminEmail, first.Items[0].PetName));
    }

    [Fact]
    public async Task Audit_log_filters_by_action_and_searches_names_and_reasons()
    {
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, "Bantay");
        await LogAsync(ModerationAction.UserSuspended, "Spam messages", targetUserId: adopter.Id);
        await LogAsync(ModerationAction.UserReinstated, "Appeal accepted", targetUserId: adopter.Id);
        await LogAsync(ModerationAction.ListingRemoved, "Duplicate listing", petId: pet.Id);
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == pet.Id)).TryRemove("Duplicate listing");
            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        var history = new ModerationHistory(context);
        Assert.Equal(["Spam messages"], (await history.SearchAsync(ModerationAction.UserSuspended, null, 1)).Items.Select(e => e.Reason));
        Assert.Equal(2, (await history.SearchAsync(null, adopter.Email, 1)).TotalCount);
        Assert.Equal(["Appeal accepted"], (await history.SearchAsync(null, "Appeal", 1)).Items.Select(e => e.Reason));

        // The removed listing is still named, so the log stays readable.
        var removed = Assert.Single((await history.SearchAsync(null, "Bantay", 1)).Items);
        Assert.Equal((ModerationAction.ListingRemoved, "Bantay", pet.Id), (removed.Action, removed.PetName, removed.PetId));
        Assert.Empty((await history.SearchAsync(ModerationAction.ShelterApproved, null, 1)).Items);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Applications_and_chats_stay_reachable_after_the_listing_is_removed_or_archived(bool removedByAdmin)
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var pet = await _database.AddPetAsync(rescuer, "Mingming");
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application);
            await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(pet.Id, adopter.Id), rescuer.Id);
        }

        await using (var db = _database.CreateContext())
        {
            var listing = await db.Pets.IncludingRemovedPets().SingleAsync(p => p.Id == pet.Id);
            if (removedByAdmin)
            {
                listing.TryRemove("Test");
            }
            else
            {
                listing.Archive();
            }

            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();

        // The adopter's applications, with the pet still loaded.
        var mine = Assert.Single(await _database.Applications(context).ListAsync(adopter.Id));
        Assert.Equal("Mingming", mine.Pet!.Name);
        Assert.NotNull(mine.Conversation);

        // The owner's application review page.
        var owned = await _database.Reviews(context).FindPetWithApplicationsAsync(pet.Id, rescuer.Id);
        Assert.Equal(ApplicationStatus.Approved, Assert.Single(owned!.Applications).Status);

        // The chat opens for both, and the inbox still lists it.
        var chat = new ChatService(context, new NoPhotoStorage(), _database.Notifier, _database.Clock);
        var conversationId = mine.Conversation!.Id;
        Assert.Equal("Mingming", (await chat.OpenAsync(conversationId, adopter.Id, false))!.Pet.Name);
        Assert.NotNull(await chat.OpenAsync(conversationId, rescuer.Id, false));
        Assert.Equal([conversationId], (await chat.InboxAsync(adopter.Id, null, false, 1)).Items.Select(i => i.ConversationId));

        // The public still cannot see the listing.
        Assert.False(await context.Pets.AnyAsync(p => p.Id == pet.Id && !p.IsArchived));
    }

    private async Task LogAsync(ModerationAction action, string reason, string? targetUserId = null, int? petId = null)
    {
        _database.Clock.Advance(TimeSpan.FromMinutes(1));
        await using var db = _database.CreateContext();
        db.ModerationLogs.Add(new ModerationLog { AdminId = _database.Admin.Id, Action = action, Reason = reason, TargetUserId = targetUserId, PetId = petId });
        await db.SaveChangesAsync();
    }

    public void Dispose() => _database.Dispose();
}
