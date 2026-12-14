namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>
/// A pre-application question asked by a member on an open pet listing, with the listing owner's reply.
/// Text is stored as typed and rendered plain-text encoded.
/// </summary>
public class PetQuestion
{
    public const int MaxQuestionLength = 500;
    public const int MaxAnswerLength = 1000;
    public const int MaxPerMemberPerPet = 5;

    private PetQuestion()
    {
    }

    public int Id { get; private set; }

    public int PetId { get; private set; }

    public Pet? Pet { get; private set; }

    public required string AskerId { get; init; }

    public ApplicationUser? Asker { get; private set; }

    public string QuestionText { get; private set; } = string.Empty;

    public DateTimeOffset AskedAt { get; private set; }

    public string? AnswerText { get; private set; }

    public DateTimeOffset? AnsweredAt { get; private set; }

    public string? AnsweredById { get; private set; }

    public bool IsAnswered => AnswerText is not null;

    public static PetQuestion Ask(int petId, string askerId, string questionText, DateTimeOffset now) => new()
    {
        PetId = petId,
        AskerId = askerId,
        QuestionText = questionText,
        AskedAt = now,
    };

    public void Answer(string responderId, string answerText, DateTimeOffset now)
    {
        AnsweredById = responderId;
        AnswerText = answerText;
        AnsweredAt = now;
    }
}
