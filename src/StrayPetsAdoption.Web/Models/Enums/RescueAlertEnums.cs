namespace StrayPetsAdoption.Web.Models.Enums;

/// <summary>Severity reported for a stray animal needing rescue.</summary>
public enum RescueAlertUrgency
{
    Low = 0,
    Moderate = 1,
    Urgent = 2,
    Critical = 3,
}

/// <summary>Lifecycle status of a public rescue alert.</summary>
public enum RescueAlertStatus
{
    Open = 0,
    InProgress = 1,
    Rescued = 2,
    Closed = 3,
}
