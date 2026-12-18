using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.RescueAlerts;

public record CreateRescueAlertInput(
    string Species,
    RescueAlertUrgency Urgency,
    string ConditionSummary,
    string Description,
    string City,
    string? Barangay,
    string Landmark,
    string? ReporterName,
    string? GuardianContact,
    IFormFile? Photo);

public record RescueAlertCreateResult(bool Succeeded, RescueAlert? Alert, string? ErrorMessage)
{
    public static RescueAlertCreateResult Ok(RescueAlert alert) => new(true, alert, null);
    public static RescueAlertCreateResult Fail(string error) => new(false, null, error);
}

public record RescueAlertActionResult(bool Succeeded, string? ErrorMessage)
{
    public static RescueAlertActionResult Ok() => new(true, null);
    public static RescueAlertActionResult Fail(string error) => new(false, error);
}

public interface IRescueAlertService
{
    Task<RescueAlertCreateResult> CreateAsync(CreateRescueAlertInput input, string? reportedByUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RescueAlert>> ListForRespondersAsync(string? city = null, RescueAlertStatus? status = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RescueAlert>> ListActiveAsync(int limit = 10, CancellationToken cancellationToken = default);

    Task<RescueAlert?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<RescueAlertActionResult> ClaimAsync(int id, string responderUserId, CancellationToken cancellationToken = default);

    Task<RescueAlertActionResult> ResolveAsync(int id, string responderUserId, bool isAdmin, RescueAlertStatus targetStatus, string? notes, CancellationToken cancellationToken = default);
}
