using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.Chat;

/// <summary>Post-adoption chat. Every rule about who may read, send or mark as read lives here.</summary>
public interface IChatService
{
    /// <summary>Null when the viewer may not see the conversation at all.</summary>
    Task<ChatThread?> OpenAsync(int conversationId, string viewerId, bool viewerIsAdmin);

    /// <summary>Latest <paramref name="pageSize"/> messages (or those strictly before <paramref name="beforeId"/>), oldest first; null without access.</summary>
    Task<ChatMessagePage?> GetPageAsync(int conversationId, string viewerId, bool viewerIsAdmin, long? beforeId = null, int pageSize = ChatService.MessagePageSize);

    /// <summary>Messages after <paramref name="afterId"/>, oldest first; null without access.</summary>
    Task<IReadOnlyList<ChatMessageView>?> GetMessagesAsync(int conversationId, string viewerId, bool viewerIsAdmin, long afterId = 0);

    /// <summary>Text, a photo, and/or a video. A repeated <paramref name="clientMessageId"/> returns the stored message instead.</summary>
    Task<ChatSendResult> SendAsync(int conversationId, string senderId, string? body, IFormFile? photo, string? clientMessageId, IFormFile? video = null);

    /// <summary>Marks the other participant's messages as read. Administrators never mark anything.</summary>
    Task<int> MarkReadAsync(int conversationId, string viewerId);

    /// <summary>The newest of the viewer's own messages that the other participant has read, for "Seen"; 0 if none.</summary>
    Task<long> SeenUpToAsync(int conversationId, string viewerId);

    /// <summary>Unread messages from others across all of the member's conversations, for the navbar badge.</summary>
    Task<int> UnreadCountAsync(string userId);

    Task<PagedResult<InboxItem>> InboxAsync(string userId, string? search, bool unreadOnly, int pageNumber);

    /// <summary>The conversation of a pet's approved adoption, for the admin inspection page.</summary>
    Task<int?> FindConversationIdForPetAsync(int petId);

    /// <summary>The file behind a chat photo if the viewer may see it; null otherwise.</summary>
    Task<string?> FindPhotoFileAsync(string fileName, string viewerId, bool viewerIsAdmin);

    /// <summary>The file behind a chat video if the viewer may see it; null otherwise.</summary>
    Task<string?> FindVideoFileAsync(string fileName, string viewerId, bool viewerIsAdmin);
}

public class ChatService(
    ApplicationDbContext db,
    IPhotoStorage photos,
    IAdoptionNotifier notifier,
    TimeProvider timeProvider,
    IChatVideoStorage? videos = null) : IChatService
{
    public const int InboxPageSize = 20;
    public const int MessagePageSize = 200;
    private const int PreviewLength = 80;

    public async Task<ChatThread?> OpenAsync(int conversationId, string viewerId, bool viewerIsAdmin)
    {
        var conversation = await db.AdoptionConversations
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(c => c.Application)
            .Include(c => c.Pet)
            .Include(c => c.Adopter)
            .Include(c => c.Rescuer)
            .SingleOrDefaultAsync(c => c.Id == conversationId);
        if (conversation is null || conversation.Application!.Status is not (ApplicationStatus.Pending or ApplicationStatus.Approved))
        {
            return null;
        }

        ChatAccess access;
        if (conversation.IsParticipant(viewerId))
        {
            var viewer = viewerId == conversation.AdopterId ? conversation.Adopter! : conversation.Rescuer!;
            var other = viewerId == conversation.AdopterId ? conversation.Rescuer! : conversation.Adopter!;
            if (viewer.IsSuspended)
            {
                return null;
            }

            access = other.IsSuspended ? ChatAccess.ParticipantReadOnly : ChatAccess.Participant;
        }
        else if (viewerIsAdmin)
        {
            access = ChatAccess.AdminReadOnly;
        }
        else
        {
            return null;
        }

        return new ChatThread(conversation, access, viewerId, conversation.Adopter!, conversation.Rescuer!, conversation.Pet!);
    }

    public async Task<ChatMessagePage?> GetPageAsync(int conversationId, string viewerId, bool viewerIsAdmin, long? beforeId = null, int pageSize = MessagePageSize)
    {
        if (await OpenAsync(conversationId, viewerId, viewerIsAdmin) is null)
        {
            return null;
        }

        var limit = Math.Clamp(pageSize, 1, MessagePageSize);
        var query = db.ChatMessages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId);
        if (beforeId is long cutoff)
        {
            query = query.Where(m => m.Id < cutoff);
        }

        var raw = await query
            .OrderByDescending(m => m.Id)
            .Take(limit + 1)
            .ToListAsync();
        var hasOlder = raw.Count > limit;
        if (hasOlder)
        {
            raw.RemoveAt(raw.Count - 1);
        }

        raw.Reverse();
        return new ChatMessagePage(raw.Select(m => ChatMessageView.From(m, viewerId)).ToList(), hasOlder);
    }

    public async Task<IReadOnlyList<ChatMessageView>?> GetMessagesAsync(int conversationId, string viewerId, bool viewerIsAdmin, long afterId = 0)
    {
        if (await OpenAsync(conversationId, viewerId, viewerIsAdmin) is null)
        {
            return null;
        }

        var messages = await db.ChatMessages
            .AsNoTracking()
            .Where(m => m.ConversationId == conversationId && m.Id > afterId)
            .OrderBy(m => m.Id)
            .Take(MessagePageSize)
            .ToListAsync();
        return messages.Select(m => ChatMessageView.From(m, viewerId)).ToList();
    }

    public async Task<ChatSendResult> SendAsync(int conversationId, string senderId, string? body, IFormFile? photo, string? clientMessageId, IFormFile? video = null)
    {
        var thread = await OpenAsync(conversationId, senderId, viewerIsAdmin: false);
        if (thread is not { CanSend: true })
        {
            return ChatSendResult.NotAllowed;
        }

        var text = string.IsNullOrWhiteSpace(body) ? null : body.Trim();
        if (text is null && photo is null && video is null)
        {
            return ChatSendResult.Invalid("Type a message or choose a photo.");
        }

        if (text?.Length > ChatMessage.MaxBodyLength)
        {
            return ChatSendResult.Invalid($"A message can have at most {ChatMessage.MaxBodyLength} characters.");
        }

        var clientId = string.IsNullOrWhiteSpace(clientMessageId) ? null : clientMessageId.Trim();
        if (clientId?.Length > ChatMessage.MaxClientMessageIdLength)
        {
            return ChatSendResult.Invalid("The message could not be sent. Reload the page and try again.");
        }

        // A browser retry after a lost response: return what was stored, and store nothing new.
        if (clientId is not null && await FindByClientIdAsync(conversationId, clientId) is { } earlier)
        {
            return new ChatSendResult(ChatSendStatus.Duplicate, ChatMessageView.From(earlier, senderId));
        }

        string? imageUrl = null;
        if (photo is not null)
        {
            var upload = await photos.SaveAsync(photo, PhotoCategory.Chat);
            if (upload.Error is not null)
            {
                return ChatSendResult.Invalid(upload.Error);
            }

            imageUrl = upload.Url;
        }

        string? videoUrl = null;
        if (video is not null)
        {
            if (videos is null)
            {
                photos.Delete(imageUrl);
                return ChatSendResult.Invalid("Video sharing is not configured.");
            }

            var videoUpload = await videos.SaveAsync(video);
            if (videoUpload.Error is not null)
            {
                photos.Delete(imageUrl);
                return ChatSendResult.Invalid(videoUpload.Error);
            }

            videoUrl = videoUpload.Url;
        }

        var recipientId = thread.Conversation.OtherParticipantId(senderId);

        // Email only when this starts a fresh batch: the recipient had nothing unread here.
        var recipientHadUnread = await db.ChatMessages.AnyAsync(m =>
            m.ConversationId == conversationId && !m.IsRead && m.SenderId != null && m.SenderId != recipientId);

        var conversation = await db.AdoptionConversations.SingleAsync(c => c.Id == conversationId);
        var message = conversation.Post(senderId, text, imageUrl, clientId, timeProvider.GetUtcNow(), videoUrl);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation() && clientId is not null)
        {
            // Two copies of the same send arrived together; the first one won.
            photos.Delete(imageUrl);
            videos?.Delete(videoUrl);
            db.ChangeTracker.Clear();
            var stored = await FindByClientIdAsync(conversationId, clientId);
            return new ChatSendResult(ChatSendStatus.Duplicate, stored is null ? null : ChatMessageView.From(stored, senderId));
        }
        catch
        {
            photos.Delete(imageUrl);
            videos?.Delete(videoUrl);
            throw;
        }

        if (!recipientHadUnread)
        {
            await notifier.NewChatMessageAsync(message.Id);
        }

        return new ChatSendResult(ChatSendStatus.Sent, ChatMessageView.From(message, senderId));
    }

    public async Task<int> MarkReadAsync(int conversationId, string viewerId)
    {
        var thread = await OpenAsync(conversationId, viewerId, viewerIsAdmin: false);
        if (thread is null || thread.Access == ChatAccess.AdminReadOnly)
        {
            return 0;
        }

        return await db.ChatMessages
            .Where(m => m.ConversationId == conversationId && !m.IsRead && m.SenderId != null && m.SenderId != viewerId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsRead, true));
    }

    public async Task<long> SeenUpToAsync(int conversationId, string viewerId) =>
        await db.ChatMessages
            .Where(m => m.ConversationId == conversationId && m.SenderId == viewerId && m.IsRead)
            .MaxAsync(m => (long?)m.Id) ?? 0;

    public Task<int> UnreadCountAsync(string userId) => db.ChatMessages
        .Where(m => !m.IsRead && m.SenderId != null && m.SenderId != userId)
        .Where(m => db.AdoptionConversations.Any(c => c.Id == m.ConversationId && (c.AdopterId == userId || c.RescuerId == userId)))
        .CountAsync();

    public async Task<PagedResult<InboxItem>> InboxAsync(string userId, string? search, bool unreadOnly, int pageNumber)
    {
        var query = db.AdoptionConversations
            .IncludingRemovedPets()
            .AsNoTracking()
            .Where(c => c.AdopterId == userId || c.RescuerId == userId)
            .Where(c => c.Application!.Status == ApplicationStatus.Approved || c.Application!.Status == ApplicationStatus.Pending);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(c => c.Pet!.Name.Contains(text)
                || (c.AdopterId == userId ? c.Rescuer!.FullName : c.Adopter!.FullName).Contains(text)
                || (c.AdopterId == userId && c.Rescuer!.ShelterName != null && c.Rescuer.ShelterName.Contains(text)));
        }

        var rows = query.Select(c => new
        {
            c.Id,
            PetName = c.Pet!.Name,
            c.Pet.PhotoUrl,
            Counterpart = c.AdopterId == userId ? c.Rescuer! : c.Adopter!,
            Last = c.Messages.OrderByDescending(m => m.Id).Select(m => new { m.Body, m.ImageUrl, m.VideoUrl }).FirstOrDefault(),
            c.LastMessageAt,
            Unread = c.Messages.Count(m => !m.IsRead && m.SenderId != null && m.SenderId != userId),
        });

        if (unreadOnly)
        {
            rows = rows.Where(r => r.Unread > 0);
        }

        var page = await rows.OrderByDescending(r => r.LastMessageAt).ThenByDescending(r => r.Id)
            .ToPagedResultAsync(pageNumber, InboxPageSize);

        return new PagedResult<InboxItem>(
            page.Items.Select(r => new InboxItem(
                r.Id, r.PetName, r.PhotoUrl, r.Counterpart.DisplayName, Preview(r.Last?.Body, r.Last?.ImageUrl, r.Last?.VideoUrl), r.LastMessageAt, r.Unread)).ToList(),
            page.TotalCount, page.PageNumber, page.TotalPages);
    }

    public Task<int?> FindConversationIdForPetAsync(int petId) => db.AdoptionConversations
        .IncludingRemovedPets()
        .Where(c => c.PetId == petId)
        .Select(c => (int?)c.Id)
        .FirstOrDefaultAsync();

    public async Task<string?> FindPhotoFileAsync(string fileName, string viewerId, bool viewerIsAdmin)
    {
        var url = LocalPhotoStorage.ChatPhotoPath + Path.GetFileName(fileName);
        var conversationId = await db.ChatMessages.Where(m => m.ImageUrl == url).Select(m => (int?)m.ConversationId).FirstOrDefaultAsync()
            ?? await db.AdoptionUpdates.Where(u => u.PhotoUrl == url).Select(u => (int?)u.ConversationId).FirstOrDefaultAsync();
        if (conversationId is null || await OpenAsync(conversationId.Value, viewerId, viewerIsAdmin) is null)
        {
            return null;
        }

        return photos.PrivateFilePath(url);
    }

    public async Task<string?> FindVideoFileAsync(string fileName, string viewerId, bool viewerIsAdmin)
    {
        if (videos is null)
        {
            return null;
        }

        var url = LocalChatVideoStorage.ChatVideoPath + Path.GetFileName(fileName);
        var conversationId = await db.ChatMessages.Where(m => m.VideoUrl == url).Select(m => (int?)m.ConversationId).FirstOrDefaultAsync();
        if (conversationId is null || await OpenAsync(conversationId.Value, viewerId, viewerIsAdmin) is null)
        {
            return null;
        }

        return videos.PrivateFilePath(url);
    }

    private Task<ChatMessage?> FindByClientIdAsync(int conversationId, string clientId) => db.ChatMessages
        .AsNoTracking()
        .SingleOrDefaultAsync(m => m.ConversationId == conversationId && m.ClientMessageId == clientId);

    private static string? Preview(string? body, string? imageUrl, string? videoUrl = null)
    {
        if (body is null)
        {
            return imageUrl is not null ? "Photo" : videoUrl is not null ? "Video" : null;
        }

        var line = string.Join(' ', body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= PreviewLength ? line : line[..(PreviewLength - 1)] + "…";
    }
}
