using System.ComponentModel.DataAnnotations;
using System.Reflection;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.Pets;

public static class PetDisplay
{
    public static IReadOnlyList<PersonalityTraits> AllTraits { get; } =
        Enum.GetValues<PersonalityTraits>().Where(t => t != PersonalityTraits.None).ToList();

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
        PetStatus.NeedsFoster => "bg-info text-dark",
        PetStatus.Reunited => "bg-primary",
        _ => "bg-secondary",
    };

    /// <summary>An enum value's [Display] name, or its own name.</summary>
    public static string Name<T>(T value)
        where T : struct, Enum =>
        typeof(T).GetField(value.ToString())?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();

    public static IEnumerable<string> TraitNames(PersonalityTraits traits) =>
        AllTraits.Where(t => traits.HasFlag(t)).Select(t => Name(t));

    /// <summary>Badge text for a compatibility value, or null when unknown.</summary>
    public static string? Compatibility(Compatibility value, string with) => value switch
    {
        Models.Enums.Compatibility.Yes => $"Good with {with}",
        Models.Enums.Compatibility.No => $"Not good with {with}",
        _ => null,
    };
}
