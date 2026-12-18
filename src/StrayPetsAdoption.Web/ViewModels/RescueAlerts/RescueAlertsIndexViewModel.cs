using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.RescueAlerts;

public class RescueAlertsIndexViewModel
{
    public IReadOnlyList<RescueAlert> Alerts { get; init; } = [];

    public string? CityFilter { get; init; }

    public RescueAlertStatus? StatusFilter { get; init; }

    public bool IsVerifiedResponder { get; init; }
}
