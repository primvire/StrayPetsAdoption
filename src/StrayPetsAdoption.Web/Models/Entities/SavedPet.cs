namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>A member's own label for a saved pet.</summary>
public enum SavedPetTag
{
    None = 0,
    TopChoice = 1,
    Backup = 2,
}

/// <summary>
/// A pet a member saved with the heart button, with an optional private tag and note. Only the member sees it;
/// rescuers see only how many adopters saved their pets.
/// </summary>
public class SavedPet
{
    public const int MaxNoteLength = 300;

    /// <summary>How many visible pets one member may keep saved.</summary>
    public const int MaxPerUser = 50;

    private SavedPet()
    {
    }

    public int Id { get; private set; }

    public string UserId { get; private set; } = string.Empty;

    public ApplicationUser? User { get; private set; }

    public int PetId { get; private set; }

    public Pet? Pet { get; private set; }

    public SavedPetTag Tag { get; private set; }

    /// <summary>Private to the member; shown encoded.</summary>
    public string? Note { get; private set; }

    public DateTimeOffset SavedAt { get; private set; }

    /// <summary>A new save, or one restored by "Undo" with its earlier tag, note and time.</summary>
    public static SavedPet Create(string userId, int petId, DateTimeOffset savedAt, SavedPetTag tag = SavedPetTag.None, string? note = null)
    {
        var saved = new SavedPet { UserId = userId, PetId = petId, SavedAt = savedAt };
        saved.SetTag(tag);
        saved.SetNote(note);
        return saved;
    }

    public void SetTag(SavedPetTag tag) => Tag = Enum.IsDefined(tag) ? tag : SavedPetTag.None;

    /// <returns>False when the note is too long; nothing changes then.</returns>
    public bool SetNote(string? note)
    {
        var cleaned = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (cleaned?.Length > MaxNoteLength)
        {
            return false;
        }

        Note = cleaned;
        return true;
    }
}
