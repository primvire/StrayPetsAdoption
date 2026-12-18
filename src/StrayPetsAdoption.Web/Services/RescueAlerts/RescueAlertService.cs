using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Web.Services.RescueAlerts;

public class RescueAlertService(
    ApplicationDbContext db,
    IPhotoStorage photos,
    IAdoptionNotifier? notifier = null) : IRescueAlertService
{
    public async Task<RescueAlertCreateResult> CreateAsync(
        CreateRescueAlertInput input,
        string? reportedByUserId,
        CancellationToken cancellationToken = default)
    {
        var species = NormalizeSpecies(input.Species);
        var condition = TrimToMax(input.ConditionSummary, RescueAlert.MaxConditionLength);
        var description = TrimToMax(input.Description, RescueAlert.MaxDescriptionLength);
        var city = TrimToMax(input.City, RescueAlert.MaxCityLength);
        var landmark = TrimToMax(input.Landmark, RescueAlert.MaxLandmarkLength);

        if (string.IsNullOrWhiteSpace(condition)
            || string.IsNullOrWhiteSpace(description)
            || string.IsNullOrWhiteSpace(city)
            || string.IsNullOrWhiteSpace(landmark))
        {
            return RescueAlertCreateResult.Fail("Please fill in the pet's condition, description, city, and landmark.");
        }

        // Prevent accidental or spam duplicate submissions for the same city & condition within 30 minutes.
        var recentCutoff = DateTimeOffset.UtcNow.AddMinutes(-30);
        var recentSameCity = await db.RescueAlerts
            .AsNoTracking()
            .Where(a => a.Status == RescueAlertStatus.Open && a.City == city && a.ConditionSummary == condition)
            .ToListAsync(cancellationToken);
        if (recentSameCity.Any(a => a.CreatedAt >= recentCutoff))
        {
            return RescueAlertCreateResult.Fail("A similar rescue alert for this location was already submitted recently.");
        }

        string? photoUrl = null;
        if (input.Photo is not null && input.Photo.Length > 0)
        {
            var saved = await photos.SaveAsync(input.Photo, PhotoCategory.RescueAlerts);
            if (saved.Url is null)
            {
                return RescueAlertCreateResult.Fail(saved.Error ?? "The uploaded photo could not be saved.");
            }
            photoUrl = saved.Url;
        }

        var alert = new RescueAlert
        {
            Species = species,
            Urgency = input.Urgency,
            Status = RescueAlertStatus.Open,
            ConditionSummary = condition,
            Description = description,
            City = city,
            Barangay = NullIfEmpty(input.Barangay, RescueAlert.MaxBarangayLength),
            Landmark = landmark,
            PhotoUrl = photoUrl,
            ReporterName = NullIfEmpty(input.ReporterName, RescueAlert.MaxReporterNameLength),
            GuardianContact = NullIfEmpty(input.GuardianContact, RescueAlert.MaxGuardianContactLength),
            ReportedByUserId = reportedByUserId,
            CreatedAt = DateTimeOffset.UtcNow,
        };

        db.RescueAlerts.Add(alert);
        await db.SaveChangesAsync(cancellationToken);

        if (notifier is not null)
        {
            await notifier.RescueAlertSubmittedAsync(alert.Id);
        }

        return RescueAlertCreateResult.Ok(alert);
    }

    public async Task<IReadOnlyList<RescueAlert>> ListForRespondersAsync(
        string? city = null,
        RescueAlertStatus? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.RescueAlerts
            .AsNoTracking()
            .Include(a => a.ClaimedByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(city))
        {
            var term = city.Trim();
            query = query.Where(a => a.City.Contains(term));
        }

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(cancellationToken);

        // Sort in memory so string-stored enums follow logical priority rather than alphabetical order.
        return items
            .OrderBy(a => StatusSortOrder(a.Status))
            .ThenByDescending(a => a.Urgency)
            .ThenByDescending(a => a.CreatedAt)
            .ToList();
    }

    public async Task<IReadOnlyList<RescueAlert>> ListActiveAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        var staleCutoff = DateTimeOffset.UtcNow.AddHours(-72);
        var items = await db.RescueAlerts
            .AsNoTracking()
            .Where(a => a.Status == RescueAlertStatus.Open || a.Status == RescueAlertStatus.InProgress)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync(cancellationToken);

        return items
            .Where(a => a.Status == RescueAlertStatus.InProgress || a.CreatedAt >= staleCutoff)
            .OrderBy(a => StatusSortOrder(a.Status))
            .ThenByDescending(a => a.Urgency)
            .ThenByDescending(a => a.CreatedAt)
            .Take(limit)
            .ToList();
    }

    public Task<RescueAlert?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
        db.RescueAlerts
            .AsNoTracking()
            .Include(a => a.ClaimedByUser)
            .FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<RescueAlertActionResult> ClaimAsync(
        int id,
        string responderUserId,
        CancellationToken cancellationToken = default)
    {
        var alert = await db.RescueAlerts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (alert is null)
        {
            return RescueAlertActionResult.Fail("Rescue alert not found.");
        }

        if (alert.Status != RescueAlertStatus.Open)
        {
            return RescueAlertActionResult.Fail("This alert has already been claimed or resolved.");
        }

        alert.Status = RescueAlertStatus.InProgress;
        alert.ClaimedByUserId = responderUserId;
        alert.ClaimedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(cancellationToken);
        return RescueAlertActionResult.Ok();
    }

    public async Task<RescueAlertActionResult> ResolveAsync(
        int id,
        string responderUserId,
        bool isAdmin,
        RescueAlertStatus targetStatus,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        if (targetStatus is not (RescueAlertStatus.Rescued or RescueAlertStatus.Closed))
        {
            return RescueAlertActionResult.Fail("Invalid resolution status.");
        }

        var alert = await db.RescueAlerts.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (alert is null)
        {
            return RescueAlertActionResult.Fail("Rescue alert not found.");
        }

        if (alert.Status is RescueAlertStatus.Rescued or RescueAlertStatus.Closed)
        {
            return RescueAlertActionResult.Fail("This alert is already resolved.");
        }

        if (!isAdmin && alert.ClaimedByUserId is not null && alert.ClaimedByUserId != responderUserId)
        {
            return RescueAlertActionResult.Fail("Only the responder who claimed this alert or an administrator can resolve it.");
        }

        alert.Status = targetStatus;
        alert.ClaimedByUserId ??= responderUserId;
        alert.ClaimedAt ??= DateTimeOffset.UtcNow;
        alert.ResolvedAt = DateTimeOffset.UtcNow;
        alert.ResolutionNotes = NullIfEmpty(notes, RescueAlert.MaxResolutionNotesLength);

        await db.SaveChangesAsync(cancellationToken);
        return RescueAlertActionResult.Ok();
    }

    private static int StatusSortOrder(RescueAlertStatus status) => status switch
    {
        RescueAlertStatus.Open => 0,
        RescueAlertStatus.InProgress => 1,
        RescueAlertStatus.Rescued => 2,
        _ => 3,
    };

    private static string NormalizeSpecies(string? value)
    {
        var trimmed = value?.Trim();
        if (string.Equals(trimmed, "Dog", StringComparison.OrdinalIgnoreCase)) return "Dog";
        if (string.Equals(trimmed, "Cat", StringComparison.OrdinalIgnoreCase)) return "Cat";
        return "Other";
    }

    private static string TrimToMax(string? value, int maxLength)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string? NullIfEmpty(string? value, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
