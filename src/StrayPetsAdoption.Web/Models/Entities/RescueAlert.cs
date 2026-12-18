using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>
/// A community report for a stray or injured animal in need of rescue.
/// Anyone (including minors without an account) can submit an alert; only verified rescuers,
/// verified shelters, and administrators can view reporter contact details and respond.
/// </summary>
public class RescueAlert
{
    public const int MaxSpeciesLength = 40;
    public const int MaxConditionLength = 150;
    public const int MaxDescriptionLength = 2000;
    public const int MaxCityLength = 120;
    public const int MaxBarangayLength = 120;
    public const int MaxLandmarkLength = 300;
    public const int MaxPhotoUrlLength = 300;
    public const int MaxReporterNameLength = 100;
    public const int MaxGuardianContactLength = 30;
    public const int MaxResolutionNotesLength = 500;

    public int Id { get; set; }

    public string Species { get; set; } = string.Empty;

    public RescueAlertUrgency Urgency { get; set; } = RescueAlertUrgency.Urgent;

    public RescueAlertStatus Status { get; set; } = RescueAlertStatus.Open;

    public string ConditionSummary { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string City { get; set; } = string.Empty;

    public string? Barangay { get; set; }

    public string Landmark { get; set; } = string.Empty;

    public string? PhotoUrl { get; set; }

    public string? ReporterName { get; set; }

    /// <summary>Optional parent, guardian, or trusted adult contact number; hidden from public pages.</summary>
    public string? GuardianContact { get; set; }

    public string? ReportedByUserId { get; set; }

    public ApplicationUser? ReportedByUser { get; set; }

    public string? ClaimedByUserId { get; set; }

    public ApplicationUser? ClaimedByUser { get; set; }

    public DateTimeOffset? ClaimedAt { get; set; }

    public DateTimeOffset? ResolvedAt { get; set; }

    public string? ResolutionNotes { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
