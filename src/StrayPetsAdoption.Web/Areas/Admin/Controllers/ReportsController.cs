using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;

namespace StrayPetsAdoption.Web.Areas.Admin.Controllers;

public class ReportsController(IAccountReportService reports) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Index(AccountReportStatus? status = AccountReportStatus.Open, bool showAll = false, int pageNumber = 1)
    {
        var filter = showAll ? null : status;
        var results = await reports.ListForAdminAsync(filter, pageNumber);
        return View(new AccountReportsViewModel(filter, results));
    }

    [HttpPost]
    public async Task<IActionResult> Resolve(int id, AccountReportStatus resolution, string? resolutionNote)
    {
        var result = await reports.ResolveAsync(id, AdminId, resolution, resolutionNote);
        if (result == ModerationResult.NotFound)
        {
            return NotFound();
        }

        TempData[TempDataKeys.StatusMessage] = result switch
        {
            ModerationResult.Success => resolution switch
            {
                AccountReportStatus.Warned => "Warning sent to the reported account and report resolved.",
                AccountReportStatus.Suspended => "Reported account suspended and report resolved.",
                AccountReportStatus.Dismissed => "Report dismissed.",
                _ => "Report marked as reviewed.",
            },
            ModerationResult.Conflict => "This report has already been resolved.",
            _ => resolution is AccountReportStatus.Warned or AccountReportStatus.Suspended
                ? "Enter a reason or warning note before warning or suspending an account."
                : "Could not update report. Check your resolution choice and note length.",
        };
        return RedirectToAction(nameof(Index));
    }
}
