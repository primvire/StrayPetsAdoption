using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>A member's report about another account's inappropriate behavior, queued for administrator review.</summary>
public class AccountReport
{
    public const int MinDetailsLength = 10;
    public const int MaxDetailsLength = 1000;
    public const int MaxResolutionNoteLength = 500;

    private AccountReport()
    {
    }

    public int Id { get; private set; }

    public string ReporterId { get; private set; } = string.Empty;

    public ApplicationUser? Reporter { get; private set; }

    public string ReportedUserId { get; private set; } = string.Empty;

    public ApplicationUser? ReportedUser { get; private set; }

    public AccountReportReason Reason { get; private set; }

    public string Details { get; private set; } = string.Empty;

    public AccountReportStatus Status { get; private set; } = AccountReportStatus.Open;

    public DateTimeOffset CreatedAt { get; private set; }

    public string? ReviewedByAdminId { get; private set; }

    public ApplicationUser? ReviewedByAdmin { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? ResolutionNote { get; private set; }

    public bool IsOpen => Status == AccountReportStatus.Open;

    public static AccountReport Create(
        string reporterId,
        string reportedUserId,
        AccountReportReason reason,
        string details,
        DateTimeOffset now) => new()
    {
        ReporterId = reporterId,
        ReportedUserId = reportedUserId,
        Reason = reason,
        Details = details,
        Status = AccountReportStatus.Open,
        CreatedAt = now,
    };

    public bool TryResolve(string adminId, AccountReportStatus resolution, string? resolutionNote, DateTimeOffset now)
    {
        if (!IsOpen || resolution is not (AccountReportStatus.Reviewed or AccountReportStatus.Dismissed or AccountReportStatus.Warned or AccountReportStatus.Suspended))
        {
            return false;
        }

        Status = resolution;
        ReviewedByAdminId = adminId;
        ReviewedAt = now;
        ResolutionNote = string.IsNullOrWhiteSpace(resolutionNote) ? null : resolutionNote.Trim();
        return true;
    }
}
