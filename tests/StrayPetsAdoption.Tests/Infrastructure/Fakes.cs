using Microsoft.AspNetCore.Http;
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

    public Task<bool> NewChatMessageAsync(long messageId)
    {
        ChatMessages.Add(messageId);
        return Task.FromResult(true);
    }

    public List<int> HappyTailReviews { get; } = [];

    public Task<bool> HappyTailReviewedAsync(int storyId)
    {
        HappyTailReviews.Add(storyId);
        return Task.FromResult(true);
    }
}
