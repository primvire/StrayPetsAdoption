using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.ViewModels.Messages;

public record InboxViewModel(PagedResult<InboxItem> Results, string? Search, bool UnreadOnly);

public record ConversationViewModel(
    ChatThread Thread,
    IReadOnlyList<ChatMessageView> Messages,
    bool HasOlder = false,
    long? BeforeId = null,
    IReadOnlyList<AdoptionUpdateView>? Updates = null)
{
    public static IReadOnlyList<string> QuickReplies { get; } =
    [
        "Hi! When would be a good day and time for the handover?",
        "Could we meet at a safe, public place near you?",
        "What food and supplies should I prepare?",
    ];

    public long? OldestMessageId => Messages.Count == 0 ? null : Messages[0].Id;

    /// <summary>The highest id of the viewer's own messages the other side has read, for "Seen".</summary>
    public long SeenUpTo => Messages.Where(m => m.Mine && m.IsRead).Select(m => m.Id).DefaultIfEmpty(0).Max();
}

public class SendMessageForm
{
    [StringLength(ChatMessage.MaxBodyLength, ErrorMessage = "A message can have at most 1000 characters.")]
    public string? Body { get; set; }

    public IFormFile? Photo { get; set; }

    public IFormFile? Video { get; set; }

    [StringLength(ChatMessage.MaxClientMessageIdLength)]
    public string? ClientMessageId { get; set; }
}
