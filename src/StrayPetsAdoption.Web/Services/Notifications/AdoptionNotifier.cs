using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Services.Email;

namespace StrayPetsAdoption.Web.Services.Notifications;

/// <summary>Emails about adoption applications. Called after the change is saved; a failed email never undoes it.</summary>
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

    /// <summary>Tells the adopter their Happy Tail was published or needs changes.</summary>
    Task<bool> HappyTailReviewedAsync(int storyId);
}

public class AdoptionNotifier(
    ApplicationDbContext db,
    IEmailSender emailSender,
    IOptions<SiteOptions> site,
    ILogger<AdoptionNotifier> logger) : IAdoptionNotifier
{
    /// <summary>Where an approved adopter continues when, unusually, the adoption has no chat.</summary>
    public const string FallbackFollowUpPath = "/AdoptionApplications";

    /// <summary>The approval email's link: the adoption's chat, created with the approval.</summary>
    public static string ApprovedFollowUpPath(int? conversationId) =>
        conversationId is null ? FallbackFollowUpPath : ChatPath(conversationId.Value);

    public static string ChatPath(int conversationId) => $"/Messages/{conversationId}";

    public static string ShareHappyTailPath(int applicationId) => $"/HappyTails/Share/{applicationId}";

    public static string HappyTailPath(int storyId) => $"/HappyTails/{storyId}";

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
            Composer.Approved(
                application.Pet!, application.Pet!.Rescuer!, application.Adopter!,
                ApprovedFollowUpPath(application.Conversation?.Id), ShareHappyTailPath(application.Id)),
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

    public async Task<bool> HappyTailReviewedAsync(int storyId)
    {
        var story = await db.HappyTailStories
            .IncludingRemovedPets()
            .AsNoTracking()
            .Include(s => s.Pet)
            .Include(s => s.SubmittedBy)
            .SingleOrDefaultAsync(s => s.Id == storyId);
        if (story is null || story.Status == Models.Entities.HappyTailStatus.PendingReview || story.SubmittedBy!.IsSuspended)
        {
            return false;
        }

        var link = story.IsApprovedForPublic ? HappyTailPath(story.Id) : ShareHappyTailPath(story.AdoptionApplicationId);
        return await SendAsync(
            Composer.HappyTailReviewed(story, story.Pet!, story.SubmittedBy, link), "Happy Tail", story.AdoptionApplicationId);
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
