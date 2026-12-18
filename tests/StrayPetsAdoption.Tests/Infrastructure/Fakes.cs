using Microsoft.AspNetCore.Http;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Tests.Infrastructure;

/// <summary>The tests change listings without new photos, so storing one would be a test error.</summary>
public class NoPhotoStorage : IPhotoStorage
{
    public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category) =>
        throw new InvalidOperationException("No photo is expected in this test.");

    public void Delete(string? url)
    {
    }

    public string? PrivateFilePath(string? url) => null;
}

public static class Samples
{
    public static PhilippineAddress Address { get; } =
        new("CALABARZON", "Cavite", "Dasmariñas", "Burol I", "Blk 1 Lot 2, Mabini St.", "4114");

    public static ApplicationDetails Application { get; } =
        new("We have a fenced yard.", "House with a yard", OtherPets: null, "09171234567", Address);
}

/// <summary>Records which notifications were asked for instead of sending email.</summary>
public class RecordingNotifier : IAdoptionNotifier
{
    public List<int> NewApplications { get; } = [];

    public List<int> Approvals { get; } = [];

    public List<(int ApplicationId, bool AdoptedByAnother)> Rejections { get; } = [];

    public Task<bool> NewApplicationAsync(int applicationId)
    {
        NewApplications.Add(applicationId);
        return Task.FromResult(true);
    }

    public Task<bool> ApprovedAsync(int applicationId)
    {
        Approvals.Add(applicationId);
        return Task.FromResult(true);
    }

    public Task<bool> RejectedAsync(int applicationId, bool adoptedByAnother)
    {
        Rejections.Add((applicationId, adoptedByAnother));
        return Task.FromResult(true);
    }

    public List<long> ChatMessages { get; } = [];

    public List<(string UserId, VerificationDocumentType Type, bool Approved, string? RejectionReason)> VerificationReviews { get; } = [];

    public List<(string UserId, bool Suspended, string Reason)> UserModerations { get; } = [];

    public List<(int PetId, ModerationAction Action, string Reason, string? ModerationNote)> ListingModerations { get; } = [];

    public List<(int PetId, string UserId, string AlertName)> SavedSearchMatches { get; } = [];

    public List<int> QuestionsAsked { get; } = [];

    public List<int> QuestionsAnswered { get; } = [];

    public List<int> AdoptionUpdatesPosted { get; } = [];

    public List<int> AccountReports { get; } = [];

    public List<(string UserId, string Reason)> UserWarnings { get; } = [];

    public List<int> HappyTailReviews { get; } = [];

    public List<int> RescueAlertsSubmitted { get; } = [];

    public Task<bool> NewChatMessageAsync(long messageId)
    {
        ChatMessages.Add(messageId);
        return Task.FromResult(true);
    }

    public Task<bool> VerificationReviewedAsync(string userId, VerificationDocumentType type, bool approved, string? rejectionReason)
    {
        VerificationReviews.Add((userId, type, approved, rejectionReason));
        return Task.FromResult(true);
    }

    public Task<bool> UserModeratedAsync(string userId, bool suspended, string reason)
    {
        UserModerations.Add((userId, suspended, reason));
        return Task.FromResult(true);
    }

    public Task<bool> ListingModeratedAsync(int petId, ModerationAction action, string reason, string? moderationNote)
    {
        ListingModerations.Add((petId, action, reason, moderationNote));
        return Task.FromResult(true);
    }

    public Task<bool> SavedSearchMatchAsync(int petId, string subscriberUserId, string alertName)
    {
        SavedSearchMatches.Add((petId, subscriberUserId, alertName));
        return Task.FromResult(true);
    }

    public Task<bool> ListingQuestionAskedAsync(int questionId)
    {
        QuestionsAsked.Add(questionId);
        return Task.FromResult(true);
    }

    public Task<bool> ListingQuestionAnsweredAsync(int questionId)
    {
        QuestionsAnswered.Add(questionId);
        return Task.FromResult(true);
    }

    public Task<bool> AdoptionUpdatePostedAsync(int updateId)
    {
        AdoptionUpdatesPosted.Add(updateId);
        return Task.FromResult(true);
    }

    public Task<bool> AccountReportedAsync(int reportId)
    {
        AccountReports.Add(reportId);
        return Task.FromResult(true);
    }

    public Task<bool> UserWarnedAsync(string userId, string reason)
    {
        UserWarnings.Add((userId, reason));
        return Task.FromResult(true);
    }

    public Task<bool> HappyTailReviewedAsync(int storyId)
    {
        HappyTailReviews.Add(storyId);
        return Task.FromResult(true);
    }

    public Task<bool> RescueAlertSubmittedAsync(int alertId)
    {
        RescueAlertsSubmitted.Add(alertId);
        return Task.FromResult(true);
    }
}
