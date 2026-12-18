namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>
/// The private chat between an approved adopter and the pet's rescuer or shelter. Created in the same transaction
/// as the approval, one per approved application.
/// </summary>
public class AdoptionConversation
{
    public const string PendingWelcomeText =
        "An adoption application is pending review. Use this private chat to ask questions, discuss care details, " +
        "or arrange a meet-and-greet. Never send money before you meet.";

    public const string WelcomeText =
        "Congratulations on the adoption! Use this chat to arrange the handover: agree on a day, time and a safe, " +
        "public meeting place, and ask about food, vaccinations and medicines. Never send money before you meet.";

    private readonly List<ChatMessage> _messages = [];

    public int Id { get; private set; }

    public required int AdoptionApplicationId { get; init; }

    public AdoptionApplication? Application { get; private set; }

    public required int PetId { get; init; }

    public Pet? Pet { get; private set; }

    public required string AdopterId { get; init; }

    public ApplicationUser? Adopter { get; private set; }

    public required string RescuerId { get; init; }

    public ApplicationUser? Rescuer { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset LastMessageAt { get; private set; }

    public IReadOnlyCollection<ChatMessage> Messages => _messages;

    /// <summary>A conversation for a pending application, opened with a pre-approval welcome message.</summary>
    public static AdoptionConversation StartPendingFor(AdoptionApplication application, string rescuerId, DateTimeOffset now)
    {
        var conversation = new AdoptionConversation
        {
            AdoptionApplicationId = application.Id,
            PetId = application.PetId,
            AdopterId = application.AdopterId,
            RescuerId = rescuerId,
            CreatedAt = now,
            LastMessageAt = now,
        };
        conversation._messages.Add(ChatMessage.System(PendingWelcomeText, now));
        return conversation;
    }

    /// <summary>A conversation for a just-approved application, opened with the welcome message.</summary>
    public static AdoptionConversation StartFor(AdoptionApplication application, string rescuerId, DateTimeOffset now)
    {
        var conversation = new AdoptionConversation
        {
            AdoptionApplicationId = application.Id,
            PetId = application.PetId,
            AdopterId = application.AdopterId,
            RescuerId = rescuerId,
            CreatedAt = now,
            LastMessageAt = now,
        };
        conversation._messages.Add(ChatMessage.System(WelcomeText, now));
        return conversation;
    }

    /// <summary>Appends a platform notice (for example when a pending application is approved).</summary>
    public void AddSystemMessage(string body, DateTimeOffset now)
    {
        _messages.Add(ChatMessage.System(body, now));
        LastMessageAt = now;
    }

    public bool IsParticipant(string userId) => userId == AdopterId || userId == RescuerId;

    public string OtherParticipantId(string userId) => userId == AdopterId ? RescuerId : AdopterId;

    /// <summary>Adds a member's message and moves the conversation to the top of both inboxes.</summary>
    public ChatMessage Post(string senderId, string? body, string? imageUrl, string? clientMessageId, DateTimeOffset now, string? videoUrl = null)
    {
        if (!IsParticipant(senderId))
        {
            throw new InvalidOperationException("Only the adopter and the rescuer can post in this conversation.");
        }

        var message = ChatMessage.From(senderId, body, imageUrl, clientMessageId, now, videoUrl);
        _messages.Add(message);
        LastMessageAt = now;
        return message;
    }
}

/// <summary>One chat message. Text is stored as typed and encoded wherever it is shown.</summary>
public class ChatMessage
{
    public const int MaxBodyLength = 1000;
    public const int MaxClientMessageIdLength = 64;

    private ChatMessage()
    {
    }

    public long Id { get; private set; }

    public int ConversationId { get; private set; }

    /// <summary>Null for messages from the platform itself, such as the welcome message.</summary>
    public string? SenderId { get; private set; }

    public string? Body { get; private set; }

    /// <summary>A <c>/Messages/Photo/{file}</c> address, served to the conversation's participants and admins only.</summary>
    public string? ImageUrl { get; private set; }

    /// <summary>A <c>/messages/video/{file}</c> address, served to the conversation's participants and admins only.</summary>
    public string? VideoUrl { get; private set; }

    /// <summary>Chosen by the sender's browser; a retried send with the same value is stored once.</summary>
    public string? ClientMessageId { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    /// <summary>Whether the recipient has seen it. Platform messages start read.</summary>
    public bool IsRead { get; private set; }

    public bool IsSystem => SenderId is null;

    public void MarkRead() => IsRead = true;

    internal static ChatMessage System(string body, DateTimeOffset now) =>
        new() { Body = body, SentAt = now, IsRead = true };

    internal static ChatMessage From(string senderId, string? body, string? imageUrl, string? clientMessageId, DateTimeOffset now, string? videoUrl = null)
    {
        var text = string.IsNullOrWhiteSpace(body) ? null : body.Trim();
        if (text is null && imageUrl is null && videoUrl is null)
        {
            throw new ArgumentException("A message needs text, a photo, or a video.");
        }

        if (text?.Length > MaxBodyLength)
        {
            throw new ArgumentException($"A message can have at most {MaxBodyLength} characters.");
        }

        return new ChatMessage
        {
            SenderId = senderId,
            Body = text,
            ImageUrl = imageUrl,
            VideoUrl = videoUrl,
            ClientMessageId = string.IsNullOrWhiteSpace(clientMessageId) ? null : clientMessageId,
            SentAt = now,
        };
    }
}
