using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Email;

namespace StrayPetsAdoption.Web.Services.Notifications;

/// <summary>Emails about adoptions, verification, and moderation. Called after saving; a failed email never undoes it.</summary>
public interface IAdoptionNotifier
{
    /// <summary>Tells the pet's rescuer or shelter about a new application.</summary>
    Task<bool> NewApplicationAsync(int applicationId);

    /// <summary>Congratulates the adopter whose application was approved.</summary>
    Task<bool> ApprovedAsync(int applicationId);

    /// <summary>Tells an adopter their application was rejected, or closed because the pet went to someone else.</summary>
    Task<bool> RejectedAsync(int applicationId, bool adoptedByAnother);

    /// <summary>Tells the other participant that a chat message is waiting. The caller limits how often.</summary>
    Task<bool> NewChatMessageAsync(long messageId);

    /// <summary>Tells a member the outcome of their valid ID or shelter certificate review.</summary>
    Task<bool> VerificationReviewedAsync(string userId, VerificationDocumentType type, bool approved, string? rejectionReason);

    /// <summary>Tells a member that their account was suspended or reinstated.</summary>
    Task<bool> UserModeratedAsync(string userId, bool suspended, string reason);

    /// <summary>Tells a listing owner when an administrator edits, removes, or restores a listing.</summary>
    Task<bool> ListingModeratedAsync(int petId, ModerationAction action, string reason, string? moderationNote);

    /// <summary>Tells a member when a newly published pet matches one of their saved-search alerts.</summary>
    Task<bool> SavedSearchMatchAsync(int petId, string subscriberUserId, string alertName);

    /// <summary>Tells a listing owner when a member asks a pre-application question on their pet.</summary>
    Task<bool> ListingQuestionAskedAsync(int questionId);

    /// <summary>Tells the asker when the pet owner replies to their listing question.</summary>
    Task<bool> ListingQuestionAnsweredAsync(int questionId);

    /// <summary>Tells the counterpart when a post-adoption check-in or photo update is shared.</summary>
    Task<bool> AdoptionUpdatePostedAsync(int updateId);

    /// <summary>Tells administrators when a member reports another account.</summary>
    Task<bool> AccountReportedAsync(int reportId);

    /// <summary>Tells a member that an administrator issued a formal warning on their account.</summary>
    Task<bool> UserWarnedAsync(string userId, string reason);

    /// <summary>Tells the adopter when their Happy Tail story is approved or hidden.</summary>
    Task<bool> HappyTailReviewedAsync(int storyId);

    /// <summary>Tells all verified rescuers and shelters when a new stray rescue alert is submitted.</summary>
    Task<bool> RescueAlertSubmittedAsync(int alertId);
}

public class AdoptionNotifier(
    ApplicationDbContext db,
    IEmailSender emailSender,
    IOptions<SiteOptions> site,
    ILogger<AdoptionNotifier> logger) : IAdoptionNotifier
{
    /// <summary>Where an approved adopter continues when, unusually, the adoption has no chat.</summary>
    public const string FallbackFollowUpPath = "/applications";

    /// <summary>The approval email's link: the adoption's chat, created with the approval.</summary>
    public static string ApprovedFollowUpPath(int? conversationId) =>
        conversationId is null ? FallbackFollowUpPath : ChatPath(conversationId.Value);

    public static string ChatPath(int conversationId) => $"/messages/{conversationId}";

    public static string HappyTailPath(int storyId) => $"/happy-tails/{storyId}";

    private AdoptionEmailComposer Composer => new(site.Value.BaseUrl);

    public async Task<bool> NewApplicationAsync(int applicationId)
    {
        var application = await LoadAsync(applicationId);
        return application is not null && await SendAsync(
            Composer.NewApplication(application, application.Pet!, application.Pet!.Rescuer!, application.Adopter!),
            "New application", applicationId);
    }

    public async Task<bool> ApprovedAsync(int applicationId)
    {
        var application = await LoadAsync(applicationId);
        return application is not null && await SendAsync(
            Composer.Approved(application.Pet!, application.Pet!.Rescuer!, application.Adopter!, ApprovedFollowUpPath(application.Conversation?.Id)),
            "Approval", applicationId);
    }

    public async Task<bool> RejectedAsync(int applicationId, bool adoptedByAnother)
    {
        var application = await LoadAsync(applicationId);
        return application is not null && await SendAsync(
            Composer.Rejected(application.Pet!, application.Pet!.Rescuer!, application.Adopter!, adoptedByAnother),
            "Rejection", applicationId);
    }

    private Task<Models.Entities.AdoptionApplication?> LoadAsync(int applicationId) => db.AdoptionApplications
        .IncludingRemovedPets()
        .AsNoTracking()
        .Include(a => a.Adopter)
        .Include(a => a.Pet!.Rescuer)
        .Include(a => a.Conversation)
        .SingleOrDefaultAsync(a => a.Id == applicationId);

    public async Task<bool> NewChatMessageAsync(long messageId)
    {
        var message = await db.ChatMessages.AsNoTracking().SingleOrDefaultAsync(m => m.Id == messageId);
        if (message?.SenderId is null)
        {
            return false;
        }

        var conversation = await db.AdoptionConversations
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(c => c.Pet)
            .Include(c => c.Adopter)
            .Include(c => c.Rescuer)
            .SingleAsync(c => c.Id == message.ConversationId);
        var (sender, recipient) = message.SenderId == conversation.AdopterId
            ? (conversation.Adopter!, conversation.Rescuer!)
            : (conversation.Rescuer!, conversation.Adopter!);
        if (recipient.IsSuspended)
        {
            return false;
        }

        return await SendAsync(
            Composer.NewChatMessage(conversation.Pet!, sender, recipient, ChatPath(conversation.Id)),
            "Chat", conversation.AdoptionApplicationId);
    }

    public Task<bool> VerificationReviewedAsync(string userId, VerificationDocumentType type, bool approved, string? rejectionReason) =>
        TryNotifyAsync(async () =>
        {
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
            if (user is null || string.IsNullOrWhiteSpace(user.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.VerificationReviewed(user, type, approved, rejectionReason));
            return true;
        }, $"Verification ({type}) email for user {userId}");

    public Task<bool> UserModeratedAsync(string userId, bool suspended, string reason) =>
        TryNotifyAsync(async () =>
        {
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
            if (user is null || string.IsNullOrWhiteSpace(user.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.UserModerated(user, suspended, reason));
            return true;
        }, $"{(suspended ? "Suspension" : "Reinstatement")} email for user {userId}");

    public Task<bool> ListingModeratedAsync(int petId, ModerationAction action, string reason, string? moderationNote) =>
        TryNotifyAsync(async () =>
        {
            var pet = await db.Pets
                .IncludingRemovedPets()
                .AsNoTracking()
                .Include(p => p.Rescuer)
                .SingleOrDefaultAsync(p => p.Id == petId);
            if (pet?.Rescuer is null || string.IsNullOrWhiteSpace(pet.Rescuer.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.ListingModerated(pet, pet.Rescuer, action, reason, moderationNote));
            return true;
        }, $"Listing moderation ({action}) email for listing {petId}");

    public Task<bool> SavedSearchMatchAsync(int petId, string subscriberUserId, string alertName) =>
        TryNotifyAsync(async () =>
        {
            var pet = await db.Pets.AsNoTracking().SingleOrDefaultAsync(p => p.Id == petId);
            var subscriber = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == subscriberUserId);
            if (pet is null || subscriber is null || subscriber.IsSuspended || !subscriber.EmailConfirmed || string.IsNullOrWhiteSpace(subscriber.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.SavedSearchMatch(pet, subscriber, alertName));
            return true;
        }, $"Saved search alert email for listing {petId} to user {subscriberUserId}");

    public Task<bool> ListingQuestionAskedAsync(int questionId) =>
        TryNotifyAsync(async () =>
        {
            var question = await db.PetQuestions
                .AsNoTracking()
                .Include(q => q.Pet!.Rescuer)
                .Include(q => q.Asker)
                .SingleOrDefaultAsync(q => q.Id == questionId);
            if (question?.Pet?.Rescuer is not { } rescuer || question.Asker is null
                || rescuer.IsSuspended || !rescuer.EmailConfirmed || string.IsNullOrWhiteSpace(rescuer.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.ListingQuestionAsked(question.Pet, rescuer, question.Asker, question.QuestionText));
            return true;
        }, $"Question notification email for question {questionId}");

    public Task<bool> ListingQuestionAnsweredAsync(int questionId) =>
        TryNotifyAsync(async () =>
        {
            var question = await db.PetQuestions
                .AsNoTracking()
                .Include(q => q.Pet!.Rescuer)
                .Include(q => q.Asker)
                .SingleOrDefaultAsync(q => q.Id == questionId);
            if (question?.Pet?.Rescuer is not { } rescuer || question.Asker is not { } asker
                || question.AnswerText is null || asker.IsSuspended || !asker.EmailConfirmed || string.IsNullOrWhiteSpace(asker.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.ListingQuestionAnswered(question.Pet, rescuer, asker, question.QuestionText, question.AnswerText));
            return true;
        }, $"Question answer email for question {questionId}");

    public Task<bool> AdoptionUpdatePostedAsync(int updateId) =>
        TryNotifyAsync(async () =>
        {
            var update = await db.AdoptionUpdates
                .AsNoTracking()
                .Include(u => u.Author)
                .Include(u => u.Conversation!.Pet)
                .Include(u => u.Conversation!.Adopter)
                .Include(u => u.Conversation!.Rescuer)
                .SingleOrDefaultAsync(u => u.Id == updateId);
            if (update?.Author is null || update.Conversation?.Pet is null)
            {
                return false;
            }

            var recipient = update.AuthorId == update.Conversation.AdopterId
                ? update.Conversation.Rescuer
                : update.Conversation.Adopter;
            if (recipient is null || recipient.IsSuspended || !recipient.EmailConfirmed || string.IsNullOrWhiteSpace(recipient.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.AdoptionUpdatePosted(
                update.Conversation.Pet,
                update.Author,
                recipient,
                update.Milestone,
                update.Note,
                ChatPath(update.ConversationId)));
            return true;
        }, $"Adoption update email for update {updateId}");

    public Task<bool> AccountReportedAsync(int reportId) =>
        TryNotifyAsync(async () =>
        {
            var report = await db.AccountReports
                .AsNoTracking()
                .Include(r => r.Reporter)
                .Include(r => r.ReportedUser)
                .SingleOrDefaultAsync(r => r.Id == reportId);
            if (report?.Reporter is null || report.ReportedUser is null)
            {
                return false;
            }

            var admins = await db.Users
                .AsNoTracking()
                .Where(u => u.Role == null && !u.IsSuspended && u.Email != null && u.Email != "")
                .ToListAsync();
            if (admins.Count == 0)
            {
                return false;
            }

            var anySent = false;
            foreach (var admin in admins)
            {
                var sent = await TryNotifyAsync(async () =>
                {
                    await emailSender.SendAsync(Composer.AccountReported(report, report.Reporter, report.ReportedUser, admin));
                    return true;
                }, $"Account report email #{reportId} to {admin.Email}");
                anySent |= sent;
            }

            return anySent;
        }, $"Account report email for report {reportId}");

    public Task<bool> UserWarnedAsync(string userId, string reason) =>
        TryNotifyAsync(async () =>
        {
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
            if (user is null || string.IsNullOrWhiteSpace(user.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.UserWarned(user, reason));
            return true;
        }, $"Account warning email for user {userId}");

    public Task<bool> HappyTailReviewedAsync(int storyId) =>
        TryNotifyAsync(async () =>
        {
            var story = await db.HappyTailStories
                .AsNoTracking()
                .Include(s => s.SubmittedBy)
                .Include(s => s.Pet)
                .SingleOrDefaultAsync(s => s.Id == storyId);
            if (story?.SubmittedBy is null || story.ReviewedAt is null || story.SubmittedBy.IsSuspended || string.IsNullOrWhiteSpace(story.SubmittedBy.Email))
            {
                return false;
            }

            await emailSender.SendAsync(Composer.HappyTailReviewed(story, story.SubmittedBy));
            return true;
        }, $"Happy Tail review email for story {storyId}");

    public Task<bool> RescueAlertSubmittedAsync(int alertId) =>
        TryNotifyAsync(async () =>
        {
            var alert = await db.RescueAlerts
                .AsNoTracking()
                .SingleOrDefaultAsync(a => a.Id == alertId);
            if (alert is null)
            {
                return false;
            }

            var candidates = await db.Users
                .AsNoTracking()
                .Where(u => (u.Role == UserRole.Rescuer || u.Role == UserRole.Shelter)
                    && !u.IsSuspended
                    && u.Email != null && u.Email != "")
                .ToListAsync();

            var responders = candidates.Where(u => u.IsVerified).ToList();
            if (responders.Count == 0)
            {
                return false;
            }

            var sentCount = 0;
            await Parallel.ForEachAsync(
                responders,
                new ParallelOptions { MaxDegreeOfParallelism = 5 },
                async (responder, _) =>
                {
                    var sent = await TryNotifyAsync(async () =>
                    {
                        await emailSender.SendAsync(Composer.RescueAlertSubmitted(alert, responder));
                        return true;
                    }, $"Urgent rescue alert email #{alertId} to {responder.Email}");
                    if (sent)
                    {
                        Interlocked.Increment(ref sentCount);
                    }
                });

            return sentCount > 0;
        }, $"Urgent rescue alert email for alert {alertId}");

    private async Task<bool> TryNotifyAsync(Func<Task<bool>> send, string description)
    {
        try
        {
            return await send();
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogWarning(ex, "{Description} could not be delivered.", description);
            return false;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "{Description} failed unexpectedly.", description);
            return false;
        }
    }

    private async Task<bool> SendAsync(EmailMessage message, string kind, int applicationId)
    {
        try
        {
            await emailSender.SendAsync(message);
            return true;
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogWarning(ex, "{Kind} email for application {ApplicationId} could not be delivered.", kind, applicationId);
            return false;
        }
    }
}
