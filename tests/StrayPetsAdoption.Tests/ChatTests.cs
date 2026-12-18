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

/// <summary>The post-adoption chat: when it exists, who may use it, sending, reading and the inbox.</summary>
public class ChatTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly ChatPhotos _photos = new();

    [Fact]
    public async Task Approval_opens_a_chat_with_a_welcome_message_in_the_same_transaction()
    {
        var (conversationId, adopter, rescuer, petId) = await ApprovedAdoptionAsync();

        await using var db = _database.CreateContext();
        var conversation = await db.AdoptionConversations.Include(c => c.Messages).SingleAsync(c => c.Id == conversationId);
        Assert.Equal((adopter, rescuer, petId), (conversation.AdopterId, conversation.RescuerId, conversation.PetId));
        var messages = conversation.Messages.OrderBy(m => m.Id).ToList();
        Assert.Equal(2, messages.Count);
        Assert.All(messages, m => { Assert.True(m.IsSystem); Assert.True(m.IsRead); });
        Assert.Equal(AdoptionConversation.PendingWelcomeText, messages[0].Body);
        Assert.Equal(AdoptionConversation.WelcomeText, messages[1].Body);
        Assert.Equal(0, await Chat(db).UnreadCountAsync(adopter));
    }

    [Fact]
    public async Task Pending_rejected_and_withdrawn_applications_have_no_chat()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var (a, b, c) = (await _database.AddUserAsync(UserRole.Adopter), await _database.AddUserAsync(UserRole.Adopter), await _database.AddUserAsync(UserRole.Adopter));
        await using (var db = _database.CreateContext())
        {
            foreach (var adopter in new[] { a, b, c })
            {
                await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application);
            }

            await _database.Reviews(db).RejectAsync(await _database.GetApplicationIdAsync(pet.Id, a.Id), rescuer.Id);
            await _database.Applications(db).WithdrawAsync(await _database.GetApplicationIdAsync(pet.Id, b.Id), b.Id);
        }

        await using var context = _database.CreateContext();
        // Rejected and withdrawn applications cannot be opened in chat, while pending application c has an active chat.
        Assert.Empty((await Chat(context).InboxAsync(a.Id, null, false, 1)).Items);
        Assert.Empty((await Chat(context).InboxAsync(b.Id, null, false, 1)).Items);
        Assert.Single((await Chat(context).InboxAsync(c.Id, null, false, 1)).Items);
    }

    [Fact]
    public async Task Only_the_two_participants_and_admins_can_open_it()
    {
        var (id, adopter, rescuer, _) = await ApprovedAdoptionAsync();
        var stranger = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await using var db = _database.CreateContext();
        var chat = Chat(db);

        Assert.Equal(ChatAccess.Participant, (await chat.OpenAsync(id, adopter, false))!.Access);
        Assert.Equal(ChatAccess.Participant, (await chat.OpenAsync(id, rescuer, false))!.Access);
        Assert.Null(await chat.OpenAsync(id, stranger, false));
        Assert.Null(await chat.GetMessagesAsync(id, stranger, false));
        Assert.Equal(ChatAccess.AdminReadOnly, (await chat.OpenAsync(id, _database.Admin.Id, true))!.Access);
        Assert.Null(await chat.OpenAsync(id, _database.Admin.Id, false));
        Assert.Null(await chat.OpenAsync(999, adopter, false));
    }

    [Fact]
    public async Task Administrators_read_but_cannot_send_or_mark_as_read()
    {
        var (id, adopter, rescuer, _) = await ApprovedAdoptionAsync();
        await SendAsync(id, rescuer, "Hello!");

        await using var db = _database.CreateContext();
        var chat = Chat(db);
        Assert.Equal(3, (await chat.GetMessagesAsync(id, _database.Admin.Id, true))!.Count);
        Assert.Equal(ChatSendStatus.NotAllowed, (await chat.SendAsync(id, _database.Admin.Id, "Hi", null, null)).Status);
        Assert.Equal(0, await chat.MarkReadAsync(id, _database.Admin.Id));
        Assert.Equal(1, await chat.UnreadCountAsync(adopter));
    }

    [Fact]
    public async Task A_suspended_counterpart_pauses_sending_but_keeps_history()
    {
        var (id, adopter, rescuer, _) = await ApprovedAdoptionAsync();
        await SendAsync(id, adopter, "Thank you!");
        await SetSuspendedAsync(rescuer, true);

        await using (var db = _database.CreateContext())
        {
            var chat = Chat(db);
            var thread = await chat.OpenAsync(id, adopter, false);
            Assert.Equal(ChatAccess.ParticipantReadOnly, thread!.Access);
            Assert.False(thread.CanSend);
            Assert.Equal(3, (await chat.GetMessagesAsync(id, adopter, false))!.Count);
            Assert.Equal(ChatSendStatus.NotAllowed, (await chat.SendAsync(id, adopter, "Still there?", null, null)).Status);
            Assert.Null(await chat.OpenAsync(id, rescuer, false)); // the suspended member has no access
        }

        await SetSuspendedAsync(rescuer, false);
        await using var context = _database.CreateContext();
        Assert.True((await Chat(context).OpenAsync(id, adopter, false))!.CanSend);
    }

    [Theory]
    [InlineData("  Hello there  ", "Hello there", null)]
    [InlineData("", null, "Type a message or choose a photo.")]
    [InlineData("   ", null, "Type a message or choose a photo.")]
    public async Task Text_is_trimmed_and_empty_messages_are_refused(string body, string? stored, string? error)
    {
        var (id, adopter, _, _) = await ApprovedAdoptionAsync();

        var result = await SendAsync(id, adopter, body);

        Assert.Equal(error, result.Error);
        Assert.Equal(stored, result.Message?.Body);
    }

    [Fact]
    public async Task Messages_are_limited_to_1000_characters()
    {
        var (id, adopter, _, _) = await ApprovedAdoptionAsync();

        Assert.Equal(ChatSendStatus.Sent, (await SendAsync(id, adopter, new string('a', 1000))).Status);
        Assert.Equal("A message can have at most 1000 characters.", (await SendAsync(id, adopter, new string('a', 1001))).Error);
    }

    [Fact]
    public async Task A_retried_send_is_stored_once()
    {
        var (id, adopter, _, _) = await ApprovedAdoptionAsync();

        var first = await SendAsync(id, adopter, "Saturday at 10?", clientId: "abc-123");
        var retry = await SendAsync(id, adopter, "Saturday at 10?", clientId: "abc-123");
        var other = await SendAsync(id, adopter, "Saturday at 10?", clientId: "abc-124");

        Assert.Equal(ChatSendStatus.Sent, first.Status);
        Assert.Equal(ChatSendStatus.Duplicate, retry.Status);
        Assert.Equal(first.Message!.Id, retry.Message!.Id);
        Assert.Equal(ChatSendStatus.Sent, other.Status);
        await using var db = _database.CreateContext();
        Assert.Equal(4, await db.ChatMessages.CountAsync(m => m.ConversationId == id));
        Assert.Single(_database.Notifier.ChatMessages); // one email for the batch
    }

    [Fact]
    public async Task Database_refuses_a_second_message_with_the_same_client_id()
    {
        var (id, adopter, _, _) = await ApprovedAdoptionAsync();
        await SendAsync(id, adopter, "One", clientId: "same");

        await using var db = _database.CreateContext();
        var conversation = await db.AdoptionConversations.SingleAsync(c => c.Id == id);
        conversation.Post(adopter, "Two", null, "same", _database.Clock.GetUtcNow());

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Photos_go_to_the_private_chat_category()
    {
        var (id, adopter, _, _) = await ApprovedAdoptionAsync();

        var result = await SendAsync(id, adopter, null, photo: new FakeFile(fileName: "cat.png"));

        Assert.Equal(ChatSendStatus.Sent, result.Status);
        Assert.StartsWith(LocalPhotoStorage.ChatPhotoPath, result.Message!.ImageUrl);
        Assert.Equal([PhotoCategory.Chat], _photos.Categories);
        _photos.Reject = true;
        Assert.Equal(ChatPhotos.Error, (await SendAsync(id, adopter, "with photo", photo: new FakeFile(fileName: "bad.png"))).Error);
    }

    [Fact]
    public async Task Chat_photos_are_served_only_to_participants_and_admins()
    {
        var (id, adopter, rescuer, _) = await ApprovedAdoptionAsync();
        var stranger = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var url = (await SendAsync(id, adopter, null, photo: new FakeFile(fileName: "cat.png"))).Message!.ImageUrl!;
        var file = Path.GetFileName(url);

        await using var db = _database.CreateContext();
        var chat = Chat(db);
        Assert.NotNull(await chat.FindPhotoFileAsync(file, rescuer, false));
        Assert.NotNull(await chat.FindPhotoFileAsync(file, _database.Admin.Id, true));
        Assert.Null(await chat.FindPhotoFileAsync(file, stranger, false));
        Assert.Null(await chat.FindPhotoFileAsync("../" + file, stranger, false));
        Assert.Null(await chat.FindPhotoFileAsync("unknown.png", rescuer, false));
    }

    [Fact]
    public async Task Reading_marks_only_the_other_side_and_shows_seen()
    {
        var (id, adopter, rescuer, _) = await ApprovedAdoptionAsync();
        var mine = await SendAsync(id, adopter, "Are you free Saturday?");
        await SendAsync(id, rescuer, "Yes!");

        await using var db = _database.CreateContext();
        var chat = Chat(db);
        Assert.Equal(1, await chat.UnreadCountAsync(adopter));
        Assert.Equal(1, await chat.UnreadCountAsync(rescuer));
        Assert.Equal(0, await chat.SeenUpToAsync(id, adopter));

        Assert.Equal(1, await chat.MarkReadAsync(id, rescuer));
        Assert.Equal(0, await chat.UnreadCountAsync(rescuer));
        Assert.Equal(1, await chat.UnreadCountAsync(adopter));
        Assert.Equal(mine.Message!.Id, await chat.SeenUpToAsync(id, adopter));
    }

    [Fact]
    public async Task One_email_per_batch_of_unread_messages()
    {
        var (id, adopter, rescuer, _) = await ApprovedAdoptionAsync();

        var first = await SendAsync(id, adopter, "Hi!");
        await SendAsync(id, adopter, "Are you there?");
        Assert.Equal([first.Message!.Id], _database.Notifier.ChatMessages);

        var reply = await SendAsync(id, rescuer, "Yes, hello!");
        Assert.Equal([first.Message.Id, reply.Message!.Id], _database.Notifier.ChatMessages);

        await using (var db = _database.CreateContext())
        {
            await Chat(db).MarkReadAsync(id, rescuer);
        }

        var later = await SendAsync(id, adopter, "See you Saturday");
        Assert.Equal(later.Message!.Id, _database.Notifier.ChatMessages[^1]);
        Assert.Equal(3, _database.Notifier.ChatMessages.Count);
    }

    [Fact]
    public async Task Inbox_lists_newest_first_with_previews_search_and_unread_filter()
    {
        var (first, adopter, _, _) = await ApprovedAdoptionAsync("Mingming");
        _database.Clock.Advance(TimeSpan.FromMinutes(1));
        var (second, _, otherRescuer, _) = await ApprovedAdoptionAsync("Bantay", adopter);
        _database.Clock.Advance(TimeSpan.FromMinutes(1));
        await SendAsync(first, adopter, null, photo: new FakeFile(fileName: "cat.png"));
        _database.Clock.Advance(TimeSpan.FromMinutes(1));
        await SendAsync(second, otherRescuer, "Bantay misses you\nalready");

        await using var db = _database.CreateContext();
        var chat = Chat(db);
        var all = (await chat.InboxAsync(adopter, null, false, 1)).Items;
        Assert.Equal([second, first], all.Select(i => i.ConversationId));
        Assert.Equal(("Bantay", "Bantay misses you already", 1), (all[0].PetName, all[0].LastMessagePreview, all[0].UnreadCount));
        Assert.Equal(("Photo", 0), (all[1].LastMessagePreview, all[1].UnreadCount));

        Assert.Equal([second], (await chat.InboxAsync(adopter, null, true, 1)).Items.Select(i => i.ConversationId));
        Assert.Equal([first], (await chat.InboxAsync(adopter, "ming", false, 1)).Items.Select(i => i.ConversationId));
        Assert.Equal(2, (await chat.InboxAsync(adopter, "Rescuer", false, 1)).TotalCount);
        Assert.Empty((await chat.InboxAsync(adopter, "nobody", false, 1)).Items);
    }

    [Fact]
    public async Task Admin_page_finds_the_chat_of_an_adopted_pet()
    {
        var (id, _, _, petId) = await ApprovedAdoptionAsync();
        var otherPet = await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer));

        await using var db = _database.CreateContext();
        Assert.Equal(id, await Chat(db).FindConversationIdForPetAsync(petId));
        Assert.Null(await Chat(db).FindConversationIdForPetAsync(otherPet.Id));
    }

    [Theory]
    [InlineData("<script>alert(1)</script>", "&lt;script&gt;alert(1)&lt;/script&gt;")]
    [InlineData("See https://example.org/pets?a=1&b=2.", "See <a href=\"https://example.org/pets?a=1&amp;b=2\" target=\"_blank\" rel=\"nofollow noopener noreferrer ugc\">https://example.org/pets?a=1&amp;b=2</a>.")]
    [InlineData("http://example.org stays text", "http://example.org stays text")]
    [InlineData("javascript:alert(1)", "javascript:alert(1)")]
    [InlineData("https://user@evil.example", "https://user@evil.example")]
    [InlineData("https://x.example/\"onmouseover=\"alert(1)", "<a href=\"https://x.example/\" target=\"_blank\" rel=\"nofollow noopener noreferrer ugc\">https://x.example/</a>&quot;onmouseover=&quot;alert(1)")]
    [InlineData("line one\nline two", "line one<br>line two")]
    public void Message_text_is_encoded_and_only_https_links_are_linked(string text, string html)
    {
        Assert.Equal(html, ChatText.ToHtml(text).ToString());
    }

    [Fact]
    public async Task Conversation_loads_latest_200_messages_and_paginates_older_history()
    {
        var (id, adopter, rescuer, _) = await ApprovedAdoptionAsync();
        await using (var seedDb = _database.CreateContext())
        {
            var conversation = await seedDb.AdoptionConversations.SingleAsync(c => c.Id == id);
            for (var i = 1; i <= 205; i++)
            {
                conversation.Post(i % 2 == 0 ? adopter : rescuer, $"Message {i}", null, $"seed-{i}", _database.Clock.GetUtcNow().AddSeconds(i));
            }
            await seedDb.SaveChangesAsync();
        }

        var stranger = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await using var db = _database.CreateContext();
        var chat = Chat(db);

        Assert.Null(await chat.GetPageAsync(id, stranger, false));

        // 2 system messages (pending + approved) + 205 seeded = 207 total. Opening the page gets the newest 200 (ending with Message 205).
        var latest = await chat.GetPageAsync(id, adopter, false);
        Assert.NotNull(latest);
        Assert.True(latest!.HasOlder);
        Assert.Equal(ChatService.MessagePageSize, latest.Messages.Count);
        Assert.Equal("Message 6", latest.Messages[0].Body);
        Assert.Equal("Message 205", latest.Messages[^1].Body);

        var older = await chat.GetPageAsync(id, adopter, false, beforeId: latest.Messages[0].Id);
        Assert.NotNull(older);
        Assert.False(older!.HasOlder);
        Assert.Equal(7, older.Messages.Count);
        Assert.Equal(AdoptionConversation.PendingWelcomeText, older.Messages[0].Body);
        Assert.Equal(AdoptionConversation.WelcomeText, older.Messages[1].Body);
        Assert.Equal("Message 5", older.Messages[^1].Body);
    }

    private ChatService Chat(ApplicationDbContext db) => new(db, _photos, _database.Notifier, _database.Clock);

    private async Task<ChatSendResult> SendAsync(int conversationId, string senderId, string? body, string? clientId = null, IFormFile? photo = null)
    {
        await using var db = _database.CreateContext();
        return await Chat(db).SendAsync(conversationId, senderId, body, photo, clientId);
    }

    /// <returns>The conversation, adopter, rescuer and pet of a fresh approved adoption.</returns>
    private async Task<(int ConversationId, string Adopter, string Rescuer, int PetId)> ApprovedAdoptionAsync(string petName = "Mingming", string? adopterId = null)
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, petName);
        adopterId ??= (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(pet.Id, adopterId, Samples.Application));
            Assert.Equal(ApplicationChangeResult.Success, await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(pet.Id, adopterId), rescuer.Id));
        }

        await using var context = _database.CreateContext();
        var id = await context.AdoptionConversations.Where(c => c.PetId == pet.Id).Select(c => c.Id).SingleAsync();
        return (id, adopterId, rescuer.Id, pet.Id);
    }

    private async Task SetSuspendedAsync(string userId, bool suspended)
    {
        await using var db = _database.CreateContext();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        if (suspended)
        {
            user.TrySuspend("Test");
        }
        else
        {
            user.TryReinstate();
        }

        await db.SaveChangesAsync();
    }

    public void Dispose() => _database.Dispose();

    private sealed class ChatPhotos : IPhotoStorage
    {
        public const string Error = "The photo must be a valid JPEG, PNG or WebP image of up to 40 megapixels.";

        public bool Reject { get; set; }

        public List<PhotoCategory> Categories { get; } = [];

        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
        {
            if (Reject)
            {
                return Task.FromResult(PhotoSaveResult.Invalid(Error));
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
