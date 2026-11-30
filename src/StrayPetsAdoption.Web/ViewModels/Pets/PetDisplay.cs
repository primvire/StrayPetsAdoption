using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

public static class PetDisplay
{
    public static string Age(int months)
    {
        var (years, rest) = (months / 12, months % 12);
        var parts = new List<string>();
        if (years > 0)
        {
            parts.Add(years == 1 ? "1 year" : $"{years} years");
        }

        if (rest > 0 || years == 0)
        {
            parts.Add(rest == 1 ? "1 month" : $"{rest} months");
        }

        return string.Join(" ", parts);
    }

    public static string BadgeClass(PetStatus status) => status switch
    {
        PetStatus.Available => "bg-success",
        PetStatus.Pending => "bg-warning text-dark",
        _ => "bg-secondary",
    };
}
