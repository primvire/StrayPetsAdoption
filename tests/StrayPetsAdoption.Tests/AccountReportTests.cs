using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Tests;

/// <summary>Account reporting: validation, duplicate prevention, admin review queue, and admin email notification.</summary>
public class AccountReportTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Member_can_report_another_account_and_admins_are_notified()
    {
        var reporter = await _database.AddUserAsync(UserRole.Adopter);
        var target = await _database.AddUserAsync(UserRole.Rescuer);

        await using (var db = _database.CreateContext())
        {
            var service = Reports(db);
            var result = await service.SubmitAsync(
                reporter.Id,
                target.Id,
                AccountReportReason.SpamOrScam,
                "Repeatedly asking adopters for unauthorized upfront fees.");

            Assert.Equal(AccountReportActionStatus.Succeeded, result.Status);
            Assert.NotNull(result.ReportId);
            Assert.Equal([result.ReportId!.Value], _database.Notifier.AccountReports);
            Assert.True(await service.HasOpenReportAsync(reporter.Id, target.Id));
        }

        await using var readDb = _database.CreateContext();
        var saved = Assert.Single(await readDb.AccountReports.AsNoTracking().ToListAsync());
        Assert.Equal(AccountReportStatus.Open, saved.Status);
        Assert.Equal(AccountReportReason.SpamOrScam, saved.Reason);
        Assert.Equal("Repeatedly asking adopters for unauthorized upfront fees.", saved.Details);
    }

    [Fact]
    public async Task Duplicate_open_report_from_same_member_is_blocked_until_resolved()
    {
        var reporter = await _database.AddUserAsync(UserRole.Adopter);
        var target = await _database.AddUserAsync(UserRole.Rescuer);

        int firstReportId;
        await using (var db = _database.CreateContext())
        {
            var service = Reports(db);
            var first = await service.SubmitAsync(
                reporter.Id,
                target.Id,
                AccountReportReason.HarassmentOrAbuse,
                "Sent hostile messages during an adoption inquiry.");
            Assert.Equal(AccountReportActionStatus.Succeeded, first.Status);
            firstReportId = first.ReportId!.Value;

            var duplicate = await service.SubmitAsync(
                reporter.Id,
                target.Id,
                AccountReportReason.SpamOrScam,
                "Trying to submit a second report while the first is open.");
            Assert.Equal(AccountReportActionStatus.Duplicate, duplicate.Status);
            Assert.Single(_database.Notifier.AccountReports);
        }

        // Once an administrator resolves the first report, a new incident can be reported again.
        await using (var db = _database.CreateContext())
        {
            var service = Reports(db);
            var resolved = await service.ResolveAsync(firstReportId, _database.Admin.Id, AccountReportStatus.Reviewed, "Warned the account.");
            Assert.Equal(ModerationResult.Success, resolved);
            Assert.False(await service.HasOpenReportAsync(reporter.Id, target.Id));

            var reReport = await service.SubmitAsync(
                reporter.Id,
                target.Id,
                AccountReportReason.HarassmentOrAbuse,
                "Continued sending abusive messages after warning.");
            Assert.Equal(AccountReportActionStatus.Succeeded, reReport.Status);
        }
    }

    [Fact]
    public async Task Self_report_invalid_inputs_and_ineligible_accounts_are_rejected()
    {
        var reporter = await _database.AddUserAsync(UserRole.Adopter);
        var target = await _database.AddUserAsync(UserRole.Rescuer);
        var suspended = await _database.AddUserAsync(UserRole.Adopter, suspended: true);

        await using var db = _database.CreateContext();
        var service = Reports(db);

        Assert.Equal(AccountReportActionStatus.NotAllowed, (await service.SubmitAsync(reporter.Id, reporter.Id, AccountReportReason.Other, "Reporting myself should never work.")).Status);
        Assert.Equal(AccountReportActionStatus.NotAllowed, (await service.SubmitAsync(suspended.Id, target.Id, AccountReportReason.Other, "Suspended member cannot report.")).Status);
        Assert.Equal(AccountReportActionStatus.NotAllowed, (await service.SubmitAsync(_database.Admin.Id, target.Id, AccountReportReason.Other, "Admin uses moderation tools directly.")).Status);
        Assert.Equal(AccountReportActionStatus.NotFound, (await service.SubmitAsync(reporter.Id, _database.Admin.Id, AccountReportReason.Other, "Cannot report administrator account.")).Status);
        Assert.Equal(AccountReportActionStatus.NotFound, (await service.SubmitAsync(reporter.Id, suspended.Id, AccountReportReason.Other, "Cannot report already suspended account.")).Status);
        Assert.Equal(AccountReportActionStatus.Invalid, (await service.SubmitAsync(reporter.Id, target.Id, (AccountReportReason)999, "Invalid enum reason value.")).Status);
        Assert.Equal(AccountReportActionStatus.Invalid, (await service.SubmitAsync(reporter.Id, target.Id, AccountReportReason.Other, "Too short")).Status);
        Assert.Equal(AccountReportActionStatus.Invalid, (await service.SubmitAsync(reporter.Id, target.Id, AccountReportReason.Other, new string('x', AccountReport.MaxDetailsLength + 1))).Status);
    }

    [Theory]
    [InlineData(AccountReportReason.SpamOrScam, "Valid details with enough characters.", true)]
    [InlineData(null, "Valid details with enough characters.", false)]
    [InlineData(AccountReportReason.Other, "Short", false)]
    public void Report_form_model_validates_reason_and_details(AccountReportReason? reason, string details, bool expectedValid)
    {
        var form = new AccountReportFormViewModel { Reason = reason, Details = details };
        var results = new List<ValidationResult>();
        Assert.Equal(expectedValid, Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true));
    }

    [Fact]
    public async Task Admin_resolution_logs_audit_entry_and_blocks_double_resolution()
    {
        var reporter = await _database.AddUserAsync(UserRole.Adopter);
        var target = await _database.AddUserAsync(UserRole.Rescuer);

        int reportId;
        await using (var db = _database.CreateContext())
        {
            reportId = (await Reports(db).SubmitAsync(
                reporter.Id,
                target.Id,
                AccountReportReason.FakeOrImpersonation,
                "Using photos stolen from another animal shelter.")).ReportId!.Value;
        }

        await using (var db = _database.CreateContext())
        {
            var service = Reports(db);
            var openPage = await service.ListForAdminAsync(AccountReportStatus.Open, 1);
            Assert.Single(openPage.Items);

            var resolved = await service.ResolveAsync(reportId, _database.Admin.Id, AccountReportStatus.Dismissed, "Verified authentic shelter.");
            Assert.Equal(ModerationResult.Success, resolved);

            var secondAttempt = await service.ResolveAsync(reportId, _database.Admin.Id, AccountReportStatus.Reviewed, null);
            Assert.Equal(ModerationResult.Conflict, secondAttempt);
        }

        await using var checkDb = _database.CreateContext();
        var log = Assert.Single(await checkDb.ModerationLogs.AsNoTracking().ToListAsync());
        Assert.Equal(ModerationAction.AccountReportDismissed, log.Action);
        Assert.Equal(target.Id, log.TargetUserId);
        Assert.Contains("Verified authentic shelter.", log.Reason);
    }

    [Fact]
    public async Task Notifier_emails_administrators_when_an_account_is_reported()
    {
        var reporter = await _database.AddUserAsync(UserRole.Adopter);
        var target = await _database.AddUserAsync(UserRole.Rescuer);
        var sent = new List<EmailMessage>();

        int reportId;
        await using (var db = _database.CreateContext())
        {
            var report = AccountReport.Create(
                reporter.Id,
                target.Id,
                AccountReportReason.AnimalWelfareConcern,
                "Unsafe living conditions described on listing.",
                _database.Clock.GetUtcNow());
            db.AccountReports.Add(report);
            await db.SaveChangesAsync();
            reportId = report.Id;
        }

        await using (var db = _database.CreateContext())
        {
            var notifier = new AdoptionNotifier(
                db,
                new CapturingSender(sent),
                Options.Create(new SiteOptions { BaseUrl = "https://furever.example" }),
                NullLogger<AdoptionNotifier>.Instance);

            Assert.True(await notifier.AccountReportedAsync(reportId));
        }

        var email = Assert.Single(sent);
        Assert.Equal(_database.Admin.Email, email.To);
        Assert.Contains(target.DisplayName, email.Subject);
        Assert.Contains("Animal welfare or cruelty concern", email.Body);
        Assert.Contains("Unsafe living conditions described on listing.", email.Body);
        Assert.Contains("https://furever.example/admin/reports", email.Body);
    }

    [Fact]
    public async Task Admin_can_warn_reported_user_and_warning_email_is_sent()
    {
        var reporter = await _database.AddUserAsync(UserRole.Adopter);
        var target = await _database.AddUserAsync(UserRole.Rescuer);
        var sent = new List<EmailMessage>();

        int reportId;
        await using (var db = _database.CreateContext())
        {
            reportId = (await Reports(db).SubmitAsync(
                reporter.Id,
                target.Id,
                AccountReportReason.HarassmentOrAbuse,
                "Repeatedly sending rude replies to potential adopters.")).ReportId!.Value;
        }

        await using (var db = _database.CreateContext())
        {
            var service = Reports(db);
            Assert.Equal(ModerationResult.NotAllowed, await service.ResolveAsync(reportId, _database.Admin.Id, AccountReportStatus.Warned, "   "));

            var warned = await service.ResolveAsync(reportId, _database.Admin.Id, AccountReportStatus.Warned, "Please keep all messages respectful.");
            Assert.Equal(ModerationResult.Success, warned);
            Assert.Equal([(target.Id, "Please keep all messages respectful.")], _database.Notifier.UserWarnings);
        }

        await using (var db = _database.CreateContext())
        {
            var report = await db.AccountReports.AsNoTracking().SingleAsync(r => r.Id == reportId);
            Assert.Equal(AccountReportStatus.Warned, report.Status);
            var log = await db.ModerationLogs.AsNoTracking().SingleAsync();
            Assert.Equal(ModerationAction.UserWarned, log.Action);

            var notifier = new AdoptionNotifier(
                db,
                new CapturingSender(sent),
                Options.Create(new SiteOptions { BaseUrl = "https://furever.example" }),
                NullLogger<AdoptionNotifier>.Instance);
            Assert.True(await notifier.UserWarnedAsync(target.Id, "Please keep all messages respectful."));
        }

        var warningEmail = Assert.Single(sent);
        Assert.Equal(target.Email, warningEmail.To);
        Assert.Contains("warning", warningEmail.Subject, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Please keep all messages respectful.", warningEmail.Body);
    }

    [Fact]
    public async Task Admin_can_suspend_reported_account_directly_from_report()
    {
        var reporter = await _database.AddUserAsync(UserRole.Adopter);
        var target = await _database.AddUserAsync(UserRole.Rescuer);
        var moderation = new StubUserModeration();

        int reportId;
        await using (var db = _database.CreateContext())
        {
            reportId = (await Reports(db, moderation).SubmitAsync(
                reporter.Id,
                target.Id,
                AccountReportReason.SpamOrScam,
                "Requesting fraudulent adoption fees outside the platform.")).ReportId!.Value;
        }

        await using (var db = _database.CreateContext())
        {
            var service = Reports(db, moderation);
            Assert.Equal(ModerationResult.NotAllowed, await service.ResolveAsync(reportId, _database.Admin.Id, AccountReportStatus.Suspended, ""));

            var suspended = await service.ResolveAsync(reportId, _database.Admin.Id, AccountReportStatus.Suspended, "Confirmed scam solicitation.");
            Assert.Equal(ModerationResult.Success, suspended);
            Assert.Equal([(target.Id, _database.Admin.Id, "Confirmed scam solicitation.")], moderation.Suspensions);
        }

        await using var checkDb = _database.CreateContext();
        var report = await checkDb.AccountReports.AsNoTracking().SingleAsync(r => r.Id == reportId);
        Assert.Equal(AccountReportStatus.Suspended, report.Status);
        Assert.Equal("Confirmed scam solicitation.", report.ResolutionNote);
    }

    private AccountReportService Reports(ApplicationDbContext db, IUserModerationService? moderation = null) =>
        new(db, _database.Notifier, _database.Clock, moderation);

    public void Dispose() => _database.Dispose();

    private sealed class CapturingSender(List<EmailMessage> sent) : IEmailSender
    {
        public Task SendAsync(EmailMessage message)
        {
            sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class StubUserModeration : IUserModerationService
    {
        public List<(string UserId, string AdminId, string Reason)> Suspensions { get; } = [];

        public Task<Web.Services.Pets.PagedResult<ApplicationUser>> SearchAsync(string? search, bool suspendedOnly, int pageNumber) =>
            throw new NotImplementedException();

        public Task<ApplicationUser?> FindAsync(string userId) => throw new NotImplementedException();

        public Task<ModerationResult> SuspendAsync(string userId, string adminId, string reason)
        {
            Suspensions.Add((userId, adminId, reason));
            return Task.FromResult(ModerationResult.Success);
        }

        public Task<ModerationResult> ReinstateAsync(string userId, string adminId, string reason) =>
            throw new NotImplementedException();
    }
}
