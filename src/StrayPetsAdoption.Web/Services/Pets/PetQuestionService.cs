using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Notifications;

namespace StrayPetsAdoption.Web.Services.Pets;

public enum QuestionActionStatus
{
    Succeeded,
    NotFound,
    NotAllowed,
    Invalid,
    LimitReached,
}

public record QuestionActionResult(QuestionActionStatus Status, string? Error = null)
{
    public static QuestionActionResult Success { get; } = new(QuestionActionStatus.Succeeded);

    public static QuestionActionResult NotFound { get; } = new(QuestionActionStatus.NotFound);

    public static QuestionActionResult NotAllowed(string? error = null) => new(QuestionActionStatus.NotAllowed, error);

    public static QuestionActionResult Invalid(string error) => new(QuestionActionStatus.Invalid, error);

    public static QuestionActionResult LimitReached { get; } = new(
        QuestionActionStatus.LimitReached,
        $"You can ask up to {PetQuestion.MaxPerMemberPerPet} questions per listing.");
}

public interface IPetQuestionService
{
    Task<IReadOnlyList<PetQuestion>> ListForPetAsync(int petId, string? viewerId);

    Task<QuestionActionResult> AskAsync(int petId, string askerId, string? questionText);

    Task<QuestionActionResult> AnswerAsync(int petId, int questionId, string rescuerId, string? answerText);

    Task<bool> DeleteAsync(int petId, int questionId, string actorId, bool actorIsAdmin);
}

public class PetQuestionService(
    ApplicationDbContext db,
    IAdoptionNotifier notifier,
    TimeProvider clock) : IPetQuestionService
{
    public async Task<IReadOnlyList<PetQuestion>> ListForPetAsync(int petId, string? viewerId)
    {
        var pet = await db.Pets
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(p => p.Rescuer)
            .SingleOrDefaultAsync(p => p.Id == petId);
        if (pet is null)
        {
            return [];
        }

        var isOwner = viewerId is not null && pet.RescuerId == viewerId;
        var isPublic = !pet.IsRemovedByAdmin
            && !pet.IsArchived
            && pet.ApprovalStatus == ListingApprovalStatus.Approved
            && pet.Rescuer is { IsSuspended: false };
        if (!isOwner && !isPublic)
        {
            return [];
        }

        return await db.PetQuestions
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(q => q.Asker)
            .Where(q => q.PetId == petId && q.Asker != null && !q.Asker.IsSuspended)
            .OrderByDescending(q => q.AskedAt)
            .ThenByDescending(q => q.Id)
            .ToListAsync();
    }

    public async Task<QuestionActionResult> AskAsync(int petId, string askerId, string? questionText)
    {
        var asker = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == askerId);
        if (asker is null || asker.IsSuspended || !asker.EmailConfirmed || asker.Role is null)
        {
            return QuestionActionResult.NotAllowed("Your account cannot post questions right now.");
        }

        var pet = await db.Pets
            .AsNoTracking()
            .Include(p => p.Rescuer)
            .SingleOrDefaultAsync(p => p.Id == petId);
        if (pet is null
            || pet.IsArchived
            || pet.ApprovalStatus != ListingApprovalStatus.Approved
            || pet.Rescuer is not { IsSuspended: false })
        {
            return QuestionActionResult.NotFound;
        }

        if (pet.RescuerId == askerId)
        {
            return QuestionActionResult.NotAllowed("You cannot ask questions on your own listing.");
        }

        if (pet.IsClosed)
        {
            return QuestionActionResult.NotAllowed("Questions are closed because this pet is no longer open for adoption.");
        }

        var trimmed = string.IsNullOrWhiteSpace(questionText) ? null : questionText.Trim();
        if (trimmed is null)
        {
            return QuestionActionResult.Invalid("Enter your question before posting.");
        }

        if (trimmed.Length > PetQuestion.MaxQuestionLength)
        {
            return QuestionActionResult.Invalid($"A question can have at most {PetQuestion.MaxQuestionLength} characters.");
        }

        var existingCount = await db.PetQuestions.CountAsync(q => q.PetId == petId && q.AskerId == askerId);
        if (existingCount >= PetQuestion.MaxPerMemberPerPet)
        {
            return QuestionActionResult.LimitReached;
        }

        var question = PetQuestion.Ask(petId, askerId, trimmed, clock.GetUtcNow());
        db.PetQuestions.Add(question);
        await db.SaveChangesAsync();

        await notifier.ListingQuestionAskedAsync(question.Id);
        return QuestionActionResult.Success;
    }

    public async Task<QuestionActionResult> AnswerAsync(int petId, int questionId, string rescuerId, string? answerText)
    {
        var rescuer = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == rescuerId);
        if (rescuer is null || rescuer.IsSuspended || !rescuer.IsVerified)
        {
            return QuestionActionResult.NotAllowed("Your account must be active and verified to answer questions.");
        }

        var question = await db.PetQuestions
            .Include(q => q.Pet)
            .SingleOrDefaultAsync(q => q.Id == questionId && q.PetId == petId);
        if (question?.Pet is null
            || question.Pet.RescuerId != rescuerId
            || question.Pet.IsArchived
            || question.Pet.ApprovalStatus != ListingApprovalStatus.Approved)
        {
            return QuestionActionResult.NotFound;
        }

        var trimmed = string.IsNullOrWhiteSpace(answerText) ? null : answerText.Trim();
        if (trimmed is null)
        {
            return QuestionActionResult.Invalid("Enter an answer before saving.");
        }

        if (trimmed.Length > PetQuestion.MaxAnswerLength)
        {
            return QuestionActionResult.Invalid($"An answer can have at most {PetQuestion.MaxAnswerLength} characters.");
        }

        question.Answer(rescuerId, trimmed, clock.GetUtcNow());
        await db.SaveChangesAsync();

        await notifier.ListingQuestionAnsweredAsync(question.Id);
        return QuestionActionResult.Success;
    }

    public async Task<bool> DeleteAsync(int petId, int questionId, string actorId, bool actorIsAdmin)
    {
        var question = await db.PetQuestions
            .IncludingRemovedPets()
            .Include(q => q.Pet)
            .SingleOrDefaultAsync(q => q.Id == questionId && q.PetId == petId);
        if (question?.Pet is null)
        {
            return false;
        }

        var mayDelete = actorIsAdmin
            || question.Pet.RescuerId == actorId
            || question.AskerId == actorId;
        if (!mayDelete)
        {
            return false;
        }

        db.PetQuestions.Remove(question);
        await db.SaveChangesAsync();
        return true;
    }
}
