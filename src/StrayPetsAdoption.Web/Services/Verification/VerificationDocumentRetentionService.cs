using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;

namespace StrayPetsAdoption.Web.Services.Verification;

public interface IVerificationDocumentRetentionService
{
    /// <summary>
    /// Purges reviewed valid ID files (Approved/Rejected) with their ID selfies, and rejected shelter certificates older than
    /// <see cref="RetentionWindow"/> while retaining verification status and audit logs.
    /// </summary>
    Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default);
}

public class VerificationDocumentRetentionService(
    ApplicationDbContext db,
    IVerificationDocumentStorage documents,
    TimeProvider clock) : IVerificationDocumentRetentionService
{
    public static readonly TimeSpan RetentionWindow = TimeSpan.FromDays(30);

    public async Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = clock.GetUtcNow() - RetentionWindow;

        var candidates = await db.Users
            .Where(u =>
                ((u.ValidIdFileName != null || u.IdSelfieFileName != null)
                    && (u.IdVerificationStatus == IdVerificationStatus.Approved || u.IdVerificationStatus == IdVerificationStatus.Rejected)
                    && u.IdReviewedAt != null
                    && u.IdReviewedAt <= cutoff)
                || (u.ShelterCertificateFileName != null
                    && u.ShelterVerificationStatus == ShelterVerificationStatus.Rejected
                    && u.ShelterReviewedAt != null
                    && u.ShelterReviewedAt <= cutoff))
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return 0;
        }

        var filesToDelete = new List<string>();
        foreach (var user in candidates)
        {
            if ((user.ValidIdFileName is not null || user.IdSelfieFileName is not null)
                && user.IdVerificationStatus is IdVerificationStatus.Approved or IdVerificationStatus.Rejected
                && user.IdReviewedAt <= cutoff)
            {
                // The selfie was reviewed with the ID, so it goes with it.
                if (user.ClearValidIdFile() is { } idFile)
                {
                    filesToDelete.Add(idFile);
                }

                if (user.ClearIdSelfieFile() is { } selfieFile)
                {
                    filesToDelete.Add(selfieFile);
                }
            }

            if (user.ShelterCertificateFileName is not null
                && user.ShelterVerificationStatus == ShelterVerificationStatus.Rejected
                && user.ShelterReviewedAt <= cutoff)
            {
                if (user.ClearShelterCertificateFile() is { } certFile)
                {
                    filesToDelete.Add(certFile);
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var file in filesToDelete)
        {
            documents.Delete(file);
        }

        return filesToDelete.Count;
    }
}

/// <summary>Runs <see cref="IVerificationDocumentRetentionService"/> once on startup and daily thereafter.</summary>
public class VerificationDocumentCleanupWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<VerificationDocumentCleanupWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RunOnceAsync(stoppingToken);

        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var retention = scope.ServiceProvider.GetRequiredService<IVerificationDocumentRetentionService>();
            var removed = await retention.PurgeExpiredAsync(cancellationToken);
            if (removed > 0)
            {
                logger.LogInformation("Purged {Count} expired verification document(s) past the 30-day retention window.", removed);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Verification document retention cleanup run failed; will retry on next schedule.");
        }
    }
}
