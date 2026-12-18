using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Identity;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.RescueAlerts;
using StrayPetsAdoption.Web.ViewModels.RescueAlerts;

namespace StrayPetsAdoption.Web.Controllers;

public class RescueAlertsController(IRescueAlertService alerts) : Controller
{
    private const string ResponderRoles = $"{AppRoles.Rescuer},{AppRoles.Shelter},{AppRoles.Admin}";

    [AllowAnonymous]
    [HttpGet("/report-stray")]
    public IActionResult Create()
    {
        return View(new ReportStrayViewModel());
    }

    [AllowAnonymous]
    [HttpPost("/report-stray")]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(AuthRateLimiting.PolicyName)]
    public async Task<IActionResult> Create(ReportStrayViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await alerts.CreateAsync(
            new CreateRescueAlertInput(
                model.Species,
                model.Urgency,
                model.ConditionSummary,
                model.Description,
                model.City,
                model.Barangay,
                model.Landmark,
                model.ReporterName,
                model.GuardianContact,
                model.Photo),
            User.GetUserId(),
            cancellationToken);

        if (!result.Succeeded || result.Alert is null)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Could not submit your rescue alert.");
            return View(model);
        }

        return RedirectToAction(nameof(Confirmation), new { id = result.Alert.Id });
    }

    [AllowAnonymous]
    [HttpGet("/report-stray/sent/{id:int}")]
    public async Task<IActionResult> Confirmation(int id, CancellationToken cancellationToken)
    {
        var alert = await alerts.GetByIdAsync(id, cancellationToken);
        if (alert is null)
        {
            return NotFound();
        }

        return View(alert);
    }

    [Authorize(Roles = ResponderRoles)]
    [HttpGet("/rescue-alerts")]
    public async Task<IActionResult> Index(string? city, RescueAlertStatus? status, CancellationToken cancellationToken)
    {
        var isVerified = IsVerifiedResponder();
        var list = isVerified
            ? await alerts.ListForRespondersAsync(city, status, cancellationToken)
            : [];

        return View(new RescueAlertsIndexViewModel
        {
            Alerts = list,
            CityFilter = city,
            StatusFilter = status,
            IsVerifiedResponder = isVerified,
        });
    }

    [Authorize(Roles = ResponderRoles)]
    [HttpPost("/rescue-alerts/{id:int}/claim")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Claim(int id, CancellationToken cancellationToken)
    {
        if (!IsVerifiedResponder())
        {
            TempData[TempDataKeys.StatusMessage] = "Complete your account verification before claiming rescue alerts.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.GetUserId();
        if (userId is null)
        {
            return Challenge();
        }

        var result = await alerts.ClaimAsync(id, userId, cancellationToken);
        TempData[TempDataKeys.StatusMessage] = result.Succeeded
            ? $"Alert #{id} marked as In Progress under your name."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = ResponderRoles)]
    [HttpPost("/rescue-alerts/{id:int}/resolve")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(int id, RescueAlertStatus status, string? notes, CancellationToken cancellationToken)
    {
        if (!IsVerifiedResponder())
        {
            TempData[TempDataKeys.StatusMessage] = "Complete your account verification before updating rescue alerts.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.GetUserId();
        if (userId is null)
        {
            return Challenge();
        }

        var isAdmin = User.IsInRole(AppRoles.Admin);
        var result = await alerts.ResolveAsync(id, userId, isAdmin, status, notes, cancellationToken);
        TempData[TempDataKeys.StatusMessage] = result.Succeeded
            ? $"Alert #{id} updated to {status}."
            : result.ErrorMessage;

        return RedirectToAction(nameof(Index));
    }

    private bool IsVerifiedResponder() =>
        User.IsInRole(AppRoles.Admin) || User.HasClaim(c => c.Type == AppClaimTypes.VerifiedBadge);
}
