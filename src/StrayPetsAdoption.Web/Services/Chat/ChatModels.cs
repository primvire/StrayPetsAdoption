using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Chat;

/// <summary>How the viewer may use a conversation.</summary>
public enum ChatAccess
{
    /// <summary>The adopter or rescuer, with the other participant active: may read and send.</summary>
    Participant,

    /// <summary>A participant whose counterpart is suspended: past messages only, sending is paused.</summary>
    ParticipantReadOnly,

    /// <summary>An administrator inspecting for safety: read-only, and nothing is marked as read.</summary>
    AdminReadOnly,
}

/// <summary>A conversation as the viewer sees it. Null from the service means no access at all.</summary>
public record ChatThread(
    AdoptionConversation Conversation,
    ChatAccess Access,
    string ViewerId,
    ApplicationUser Adopter,
    ApplicationUser Rescuer,
    Pet Pet)
{
    public bool CanSend => Access == ChatAccess.Participant;

    /// <summary>The person on the other side, or the adopter when an administrator is looking.</summary>
    public ApplicationUser Counterpart => ViewerId == Rescuer.Id ? Adopter : Rescuer;
}

/// <summary>One message as sent to the browser. Text is plain; the page encodes it.</summary>
public record ChatMessageView(long Id, string? SenderId, bool Mine, bool IsSystem, string? Body, string? ImageUrl, DateTimeOffset SentAt, bool IsRead, string? VideoUrl = null)
{
    public static ChatMessageView From(ChatMessage message, string viewerId) => new(
        message.Id, message.SenderId, message.SenderId == viewerId, message.IsSystem, message.Body, message.ImageUrl,
        message.SentAt, message.IsRead, message.VideoUrl);
}

/// <summary>One chronological slice of a conversation's messages, oldest first, plus whether earlier history exists.</summary>
public record ChatMessagePage(IReadOnlyList<ChatMessageView> Messages, bool HasOlder);

/// <summary>One post-adoption milestone or photo update in a conversation.</summary>
public record AdoptionUpdateView(
    int Id,
    string AuthorId,
    string AuthorName,
    string? AuthorVerifiedBadge,
    bool Mine,
    AdoptionMilestone Milestone,
    string? Note,
    string? PhotoUrl,
    DateTimeOffset CreatedAt);

public enum ChatSendStatus
{
    Sent,

    /// <summary>The same ClientMessageId was already stored; the existing message is returned.</summary>
    Duplicate,

    Invalid,
    NotAllowed,
}

public record ChatSendResult(ChatSendStatus Status, ChatMessageView? Message = null, string? Error = null)
{
    public static ChatSendResult NotAllowed { get; } = new(ChatSendStatus.NotAllowed, Error: "You can't send messages in this conversation.");

    public static ChatSendResult Invalid(string error) => new(ChatSendStatus.Invalid, Error: error);
}

/// <summary>One row of the inbox.</summary>
public record InboxItem(
    int ConversationId,
    string PetName,
    string? PetPhotoUrl,
    string CounterpartName,
    string? LastMessagePreview,
    DateTimeOffset LastMessageAt,
    int UnreadCount);
