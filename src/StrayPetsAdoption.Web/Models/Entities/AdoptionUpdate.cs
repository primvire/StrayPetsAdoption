using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Models.Entities;

public enum AdoptionMilestone
{
    [Display(Name = "Just sharing")]
    JustSharing = 0,

    [Display(Name = "First week home")]
    FirstWeek = 1,

    [Display(Name = "Vet checkup")]
    VetCheckup = 2,

    [Display(Name = "One month home")]
    OneMonth = 3,

    [Display(Name = "Anniversary")]
    Anniversary = 4,
}

/// <summary>
/// A milestone check-in or photo update shared privately between the adopter and rescuer inside their adoption thread.
/// </summary>
public class AdoptionUpdate
{
    public const int MaxNoteLength = 1000;

    private AdoptionUpdate()
    {
    }

    public int Id { get; private set; }

    public int ConversationId { get; private set; }

    public AdoptionConversation? Conversation { get; private set; }

    public required string AuthorId { get; init; }

    public ApplicationUser? Author { get; private set; }

    public AdoptionMilestone Milestone { get; private set; }

    public string? Note { get; private set; }

    /// <summary>Private photo URL served via /Messages/Photo/{fileName} after participant verification.</summary>
    public string? PhotoUrl { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static AdoptionUpdate Create(
        int conversationId,
        string authorId,
        AdoptionMilestone milestone,
        string? note,
        string? photoUrl,
        DateTimeOffset now) => new()
        {
            ConversationId = conversationId,
            AuthorId = authorId,
            Milestone = milestone,
            Note = note,
            PhotoUrl = photoUrl,
            CreatedAt = now,
        };
}
