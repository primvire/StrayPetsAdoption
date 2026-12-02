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
}

public class AdoptionNotifier(
    ApplicationDbContext db,
    IEmailSender emailSender,
    IOptions<SiteOptions> site,
    ILogger<AdoptionNotifier> logger) : IAdoptionNotifier
{
    /// <summary>Where an approved adopter continues; the post-adoption chat replaces it when it exists.</summary>
    public const string ApprovedFollowUpPath = "/AdoptionApplications";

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
            Composer.Approved(application.Pet!, application.Pet!.Rescuer!, application.Adopter!, ApprovedFollowUpPath),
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
        .SingleOrDefaultAsync(a => a.Id == applicationId);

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
