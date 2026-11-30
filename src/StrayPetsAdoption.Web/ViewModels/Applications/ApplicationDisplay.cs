using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.Applications;

public static class ApplicationDisplay
{
    public static string BadgeClass(ApplicationStatus status) => status switch
    {
        ApplicationStatus.Pending => "bg-warning text-dark",
        ApplicationStatus.Approved => "bg-success",
        ApplicationStatus.Rejected => "bg-danger",
        _ => "bg-secondary",
    };
}
