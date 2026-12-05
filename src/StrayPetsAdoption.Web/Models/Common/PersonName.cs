namespace StrayPetsAdoption.Web.Models.Common;

/// <summary>
/// A member's name in parts, as Philippine IDs write it: given name(s), surname and an optional suffix. The parts are
/// joined into <see cref="Entities.ApplicationUser.FullName"/>, which the rest of the site shows and searches.
/// </summary>
public static class PersonName
{
    public const int MaxGivenName = 100;
    public const int MaxSurname = 100;
    public const int MaxSuffix = 10;

    /// <summary>The suffixes the forms offer, in the usual written form.</summary>
    public static IReadOnlyList<string> Suffixes { get; } = ["Jr.", "Sr.", "II", "III", "IV", "V"];

    /// <summary>"Juan", "Dela Cruz", "Jr." is "Juan Dela Cruz Jr."; blank parts are left out and spaces tidied.</summary>
    public static string Compose(string? givenName, string? surname, string? suffix) =>
        string.Join(' ', new[] { givenName, surname, suffix }
            .Select(Tidy)
            .Where(part => part.Length > 0));

    /// <summary>The listed spelling of a suffix typed in another case or without its period; null if blank or not listed.</summary>
    public static string? NormalizeSuffix(string? suffix)
    {
        var text = Tidy(suffix).TrimEnd('.');
        return text.Length == 0 ? null : Suffixes.FirstOrDefault(s => string.Equals(s.TrimEnd('.'), text, StringComparison.OrdinalIgnoreCase));
    }

    public static string Tidy(string? part) =>
        string.Join(' ', (part ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
