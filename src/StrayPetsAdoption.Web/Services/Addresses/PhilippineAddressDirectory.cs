using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StrayPetsAdoption.Web.Services.Addresses;

public record AddressOption(string Code, string Name);

/// <summary>Official spellings for the levels given; later levels are null when they were left empty.</summary>
public record PlaceMatch(string? Region, string? Province, string? CityOrMunicipality, string? Barangay)
{
    public static PlaceMatch Empty { get; } = new(null, null, null, null);

    public bool IsEmpty => Region is null;
}

/// <summary>An address whose region, province, city or municipality and barangay are spelled as in the PSGC.</summary>
public record PhilippineAddress(
    string Region,
    string Province,
    string CityOrMunicipality,
    string Barangay,
    string StreetAddress,
    string PostalCode);

/// <summary>
/// Regions, provinces (or NCR districts), cities and municipalities, and barangays from the Philippine Standard
/// Geographic Code, read once from <c>Data/Psgc/psgc.json</c>. Rebuild that file with <c>tools/psgc/build_psgc.py</c>.
/// </summary>
public interface IPhilippineAddressDirectory
{
    string Source { get; }

    IReadOnlyList<AddressOption> Regions { get; }

    /// <summary>Empty for an unknown code.</summary>
    IReadOnlyList<AddressOption> Provinces(string regionCode);

    IReadOnlyList<AddressOption> CitiesAndMunicipalities(string provinceCode);

    IReadOnlyList<string> Barangays(string cityOrMunicipalityCode);

    /// <summary>
    /// Matches typed or selected names level by level, ignoring case, accents (ñ = n) and "City of" wording, and
    /// returns the official spelling. Null when a level does not belong to the one above it.
    /// </summary>
    (string Region, string Province, string CityOrMunicipality, string Barangay)? Resolve(
        string? region, string? province, string? cityOrMunicipality, string? barangay);

    /// <summary>
    /// Like <see cref="Resolve"/>, but the address may stop at any level: region only, region and province, and so on.
    /// Null when a level does not match or one is skipped; <see cref="PlaceMatch.Empty"/> when all are empty.
    /// </summary>
    PlaceMatch? ResolvePlace(string? region, string? province, string? cityOrMunicipality, string? barangay);
}

public sealed class PhilippineAddressDirectory : IPhilippineAddressDirectory
{
    private readonly Dictionary<string, Region> _regions;
    private readonly Dictionary<string, Province> _provinces;
    private readonly Dictionary<string, Place> _places;

    private PhilippineAddressDirectory(Dataset dataset)
    {
        Source = $"{dataset.Source}, retrieved {dataset.Retrieved}";
        _regions = dataset.Regions.ToDictionary(r => r.Code);
        _provinces = dataset.Regions.SelectMany(r => r.Provinces).ToDictionary(p => p.Code);
        _places = _provinces.Values.SelectMany(p => p.Places).ToDictionary(m => m.Code);
        Regions = dataset.Regions.Select(r => new AddressOption(r.Code, r.Name)).ToList();
    }

    public string Source { get; }

    public IReadOnlyList<AddressOption> Regions { get; }

    public static PhilippineAddressDirectory Load(string path)
    {
        using var stream = File.OpenRead(path);
        var dataset = JsonSerializer.Deserialize<Dataset>(stream)
            ?? throw new InvalidOperationException($"{path} is empty.");
        return new PhilippineAddressDirectory(dataset);
    }

    public IReadOnlyList<AddressOption> Provinces(string regionCode) =>
        _regions.TryGetValue(regionCode, out var region)
            ? region.Provinces
                .OrderBy(p => ProvinceSortKey(p.Name))
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .Select(p => new AddressOption(p.Code, p.Name))
                .ToList()
            : [];

    /// <summary>Orders ordinal districts ("First District" .. "Fourth District") numerically, leaving provinces alphabetical.</summary>
    private static int ProvinceSortKey(string name) => name switch
    {
        "First District" => 1,
        "Second District" => 2,
        "Third District" => 3,
        "Fourth District" => 4,
        _ => 100,
    };

    public IReadOnlyList<AddressOption> CitiesAndMunicipalities(string provinceCode) =>
        _provinces.TryGetValue(provinceCode, out var province) ? province.Places.Select(m => new AddressOption(m.Code, m.Name)).ToList() : [];

    public IReadOnlyList<string> Barangays(string cityOrMunicipalityCode) =>
        _places.TryGetValue(cityOrMunicipalityCode, out var place) ? place.Barangays : [];

    public (string Region, string Province, string CityOrMunicipality, string Barangay)? Resolve(
        string? region, string? province, string? cityOrMunicipality, string? barangay)
    {
        var r = Find(_regions.Values, region, RegionNames);
        var p = r is null ? null : Find(r.Provinces, province, x => [x.Name]);
        var m = p is null ? null : Find(p.Places, cityOrMunicipality, x => [x.Name]);
        var b = m is null ? null : Find(m.Barangays, barangay, x => [x]);
        return b is null ? null : (r!.Name, p!.Name, m!.Name, b);
    }

    /// <summary>"Region IV-A (CALABARZON)" is also found as "Region IV-A" or "CALABARZON"; "NCR (National Capital Region)" as either part.</summary>
    private static string[] RegionNames(Region region)
    {
        var open = region.Name.IndexOf(" (", StringComparison.Ordinal);
        return open < 0 || !region.Name.EndsWith(')')
            ? [region.Name]
            : [region.Name, region.Name[..open], region.Name[(open + 2)..^1]];
    }

    public PlaceMatch? ResolvePlace(string? region, string? province, string? cityOrMunicipality, string? barangay)
    {
        string?[] typed = [region, province, cityOrMunicipality, barangay];
        var given = typed.TakeWhile(t => !string.IsNullOrWhiteSpace(t)).Count();
        if (typed.Skip(given).Any(t => !string.IsNullOrWhiteSpace(t)))
        {
            return null; // a level was skipped
        }

        if (given == 0)
        {
            return PlaceMatch.Empty;
        }

        var r = Find(_regions.Values, region, RegionNames);
        var p = given < 2 || r is null ? null : Find(r.Provinces, province, x => [x.Name]);
        var m = given < 3 || p is null ? null : Find(p.Places, cityOrMunicipality, x => [x.Name]);
        var b = given < 4 || m is null ? null : Find(m.Barangays, barangay, x => [x]);
        var found = new object?[] { r, p, m, b }.TakeWhile(x => x is not null).Count();
        return found < given ? null : new PlaceMatch(r?.Name, p?.Name, m?.Name, b);
    }

    private static T? Find<T>(IEnumerable<T> items, string? typed, Func<T, string[]> names)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(typed))
        {
            return null;
        }

        // The official spelling wins; looser matches count only when they point to exactly one place.
        var exact = items.FirstOrDefault(i => names(i).Any(n => string.Equals(n, typed.Trim(), StringComparison.OrdinalIgnoreCase)));
        if (exact is not null)
        {
            return exact;
        }

        var key = Key(typed);
        var matches = items.Where(i => names(i).Any(n => Key(n) == key)).Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    /// <summary>"City of Dasmariñas", "Dasmarinas City" and "dasmarinas" all become "dasmarinas".</summary>
    internal static string Key(string name)
    {
        var text = new string(name.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray()).ToLowerInvariant().Trim();
        text = text.StartsWith("city of ", StringComparison.Ordinal) ? text["city of ".Length..] : text;
        text = text.EndsWith(" city", StringComparison.Ordinal) ? text[..^" city".Length] : text;
        return string.Join(' ', text.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private sealed record Dataset(
        [property: JsonPropertyName("source")] string Source,
        [property: JsonPropertyName("retrieved")] string Retrieved,
        [property: JsonPropertyName("regions")] List<Region> Regions);

    private sealed record Region(
        [property: JsonPropertyName("c")] string Code,
        [property: JsonPropertyName("n")] string Name,
        [property: JsonPropertyName("p")] List<Province> Provinces);

    private sealed record Province(
        [property: JsonPropertyName("c")] string Code,
        [property: JsonPropertyName("n")] string Name,
        [property: JsonPropertyName("m")] List<Place> Places);

    private sealed record Place(
        [property: JsonPropertyName("c")] string Code,
        [property: JsonPropertyName("n")] string Name,
        [property: JsonPropertyName("b")] List<string> Barangays);
}
