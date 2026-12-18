using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public enum AccountReportActionStatus
{
    Succeeded,
    NotFound,
    NotAllowed,
    Invalid,
    Duplicate,
}

public record AccountReportResult(AccountReportActionStatus Status, string? Error = null, int? ReportId = null)
{
    public static AccountReportResult Success(int reportId) => new(AccountReportActionStatus.Succeeded, ReportId: reportId);

    public static AccountReportResult NotFound { get; } = new(AccountReportActionStatus.NotFound, "Account not found.");

    public static AccountReportResult NotAllowed(string error) => new(AccountReportActionStatus.NotAllowed, error);

    public static AccountReportResult Invalid(string error) => new(AccountReportActionStatus.Invalid, error);

    public static AccountReportResult Duplicate { get; } = new(
        AccountReportActionStatus.Duplicate,
        "You have already reported this account. Our administrators are reviewing your report.");
}

public static class AccountReportDisplay
{
    public static string ReasonLabel(AccountReportReason reason) => reason switch
    {
        AccountReportReason.SpamOrScam => "Spam or scam",
        AccountReportReason.HarassmentOrAbuse => "Harassment or abusive behavior",
        AccountReportReason.FakeOrImpersonation => "Fake profile or impersonation",
        AccountReportReason.AnimalWelfareConcern => "Animal welfare or cruelty concern",
        AccountReportReason.MisleadingInformation => "Misleading or false information",
        AccountReportReason.Other => "Other inappropriate behavior",
        _ => reason.ToString(),
    };
}

public interface IAccountReportService
{
    Task<AccountReportResult> SubmitAsync(string reporterId, string reportedUserId, AccountReportReason reason, string? details);

    Task<bool> HasOpenReportAsync(string reporterId, string reportedUserId);

    Task<PagedResult<AccountReport>> ListForAdminAsync(AccountReportStatus? status, int pageNumber);

    Task<ModerationResult> ResolveAsync(int reportId, string adminId, AccountReportStatus resolution, string? resolutionNote);
}

public class AccountReportService(
    ApplicationDbContext db,
    IAdoptionNotifier notifier,
    TimeProvider clock,
    IUserModerationService? userModeration = null) : IAccountReportService
{
    public const int AdminPageSize = 20;

    public async Task<AccountReportResult> SubmitAsync(
        string reporterId,
        string reportedUserId,
        AccountReportReason reason,
        string? details)
    {
        if (string.Equals(reporterId, reportedUserId, StringComparison.Ordinal))
        {
            return AccountReportResult.NotAllowed("You cannot report your own account.");
        }

        var reporter = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == reporterId);
        if (reporter is null || reporter.IsSuspended || !reporter.EmailConfirmed || reporter.Role is null)
        {
            return AccountReportResult.NotAllowed("Your account cannot submit reports right now.");
        }

        var reported = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == reportedUserId);
        if (reported is null || reported.Role is null || !reported.EmailConfirmed || reported.IsSuspended)
        {
            return AccountReportResult.NotFound;
        }

        if (!Enum.IsDefined(reason))
        {
            return AccountReportResult.Invalid("Choose a valid reason for your report.");
        }

        var trimmed = string.IsNullOrWhiteSpace(details) ? string.Empty : details.Trim();
        if (trimmed.Length < AccountReport.MinDetailsLength)
        {
            return AccountReportResult.Invalid($"Please provide at least {AccountReport.MinDetailsLength} characters explaining the issue.");
        }

        if (trimmed.Length > AccountReport.MaxDetailsLength)
        {
            return AccountReportResult.Invalid($"Report details can have at most {AccountReport.MaxDetailsLength} characters.");
        }

        var alreadyOpen = await db.AccountReports.AsNoTracking().AnyAsync(r =>
            r.ReporterId == reporterId
            && r.ReportedUserId == reportedUserId
            && r.Status == AccountReportStatus.Open);
        if (alreadyOpen)
        {
            return AccountReportResult.Duplicate;
        }

        var report = AccountReport.Create(reporterId, reportedUserId, reason, trimmed, clock.GetUtcNow());
        db.AccountReports.Add(report);
        await db.SaveChangesAsync();

        await notifier.AccountReportedAsync(report.Id);
        return AccountReportResult.Success(report.Id);
    }

    public Task<bool> HasOpenReportAsync(string reporterId, string reportedUserId) =>
        db.AccountReports.AsNoTracking().AnyAsync(r =>
            r.ReporterId == reporterId
            && r.ReportedUserId == reportedUserId
            && r.Status == AccountReportStatus.Open);

    public Task<PagedResult<AccountReport>> ListForAdminAsync(AccountReportStatus? status, int pageNumber)
    {
        var query = db.AccountReports
            .AsNoTracking()
            .Include(r => r.Reporter)
            .Include(r => r.ReportedUser)
            .Include(r => r.ReviewedByAdmin)
            .AsQueryable();

        if (status is { } filter)
        {
            query = query.Where(r => r.Status == filter);
        }

        return query
            .OrderByDescending(r => r.Status == AccountReportStatus.Open)
            .ThenByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToPagedResultAsync(pageNumber, AdminPageSize);
    }

    public async Task<ModerationResult> ResolveAsync(
        int reportId,
        string adminId,
        AccountReportStatus resolution,
        string? resolutionNote)
    {
        if (resolution is not (AccountReportStatus.Reviewed or AccountReportStatus.Dismissed or AccountReportStatus.Warned or AccountReportStatus.Suspended))
        {
            return ModerationResult.NotAllowed;
        }

        var note = string.IsNullOrWhiteSpace(resolutionNote) ? null : resolutionNote.Trim();
        if (note is { Length: > AccountReport.MaxResolutionNoteLength })
        {
            return ModerationResult.NotAllowed;
        }

        if (resolution is AccountReportStatus.Warned or AccountReportStatus.Suspended && note is null)
        {
            return ModerationResult.NotAllowed;
        }

        var report = await db.AccountReports
            .Include(r => r.ReportedUser)
            .SingleOrDefaultAsync(r => r.Id == reportId);
        if (report is null)
        {
            return ModerationResult.NotFound;
        }

        if (!report.IsOpen)
        {
            return ModerationResult.Conflict;
        }

        if (resolution == AccountReportStatus.Suspended)
        {
            if (report.ReportedUser is null || report.ReportedUser.Role is null)
            {
                return ModerationResult.NotAllowed;
            }

            if (!report.ReportedUser.IsSuspended)
            {
                if (userModeration is null)
                {
                    return ModerationResult.NotAllowed;
                }

                var suspendResult = await userModeration.SuspendAsync(report.ReportedUserId, adminId, note!);
                if (suspendResult != ModerationResult.Success)
                {
                    return suspendResult;
                }
            }
        }

        if (!report.TryResolve(adminId, resolution, note, clock.GetUtcNow()))
        {
            return ModerationResult.Conflict;
        }

        var action = resolution switch
        {
            AccountReportStatus.Dismissed => ModerationAction.AccountReportDismissed,
            AccountReportStatus.Warned => ModerationAction.UserWarned,
            _ => ModerationAction.AccountReportReviewed,
        };
        var reasonSummary = note is null
            ? $"Report #{report.Id} ({AccountReportDisplay.ReasonLabel(report.Reason)})"
            : $"Report #{report.Id} ({AccountReportDisplay.ReasonLabel(report.Reason)}): {note}";

        db.ModerationLogs.Add(new ModerationLog
        {
            AdminId = adminId,
            TargetUserId = report.ReportedUserId,
            Action = action,
            Reason = reasonSummary.Length > 500 ? reasonSummary[..500] : reasonSummary,
        });

        await db.SaveChangesAsync();

        if (resolution == AccountReportStatus.Warned)
        {
            await notifier.UserWarnedAsync(report.ReportedUserId, note!);
        }

        return ModerationResult.Success;
    }
}
