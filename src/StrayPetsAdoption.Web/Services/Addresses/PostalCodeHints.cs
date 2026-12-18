using System.Text.Json;

namespace StrayPetsAdoption.Web.Services.Addresses;

/// <summary>
/// The PHLPost ZIP code(s) listed for a city or municipality. A hint only: the member's own entry always wins, and
/// edge cases (areas, institutions and post office boxes with their own code) are checked on the PHLPost ZIP Code
/// Locator. <see cref="ZipCode"/> is set only when the city or municipality has exactly one code, so a form never
/// fills in a guess between several.
/// </summary>
public record PostalCodeHint(string Province, string CityOrMunicipality, IReadOnlyList<string> ZipCodes)
{
    /// <summary>The one code to suggest or fill in; null when the locator lists several.</summary>
    public string? ZipCode => ZipCodes.Count == 1 ? ZipCodes[0] : null;
}

/// <summary>
/// Suggests ZIP codes for a place chosen on an address form. Works from local data only: nothing is fetched at run
/// time. Returns null when there is no hint (the place is not in the data, or the input does not name a place).
/// </summary>
public interface IPostalCodeHintService
{
    /// <summary>Where the hints come from, for the note shown next to them.</summary>
    string Source { get; }

    /// <summary>By PSGC city or municipality code, as the address dropdowns carry it.</summary>
    PostalCodeHint? ForCode(string? cityOrMunicipalityCode);

    /// <summary>By names, typed or chosen; matched to the PSGC list as the address forms are.</summary>
    PostalCodeHint? ForPlace(string? region, string? province, string? cityOrMunicipality);
}

/// <summary>
/// Hints from the PHLPost ZIP Code Locator, read once from <c>Data/Psgc/phlpost-zip.json</c> (built by
/// <c>tools/phlpost/build_zip_hints.py</c>, keyed by PSGC code). The locator lists cities and municipalities, so
/// hints are per city or municipality; places it leaves out simply have no hint.
/// </summary>
public sealed class PhlPostPostalCodeCatalog : IPostalCodeHintService
{
    private readonly IReadOnlyDictionary<string, PostalCodeHint> _byCode;
    private readonly IReadOnlyDictionary<(string Province, string City), PostalCodeHint> _byName;
    private readonly IPhilippineAddressDirectory _addresses;

    public PhlPostPostalCodeCatalog(PhlPostZipData data, IPhilippineAddressDirectory addresses)
    {
        _addresses = addresses;
        Source = data.Source;
        Retrieved = data.Retrieved;
        _byCode = data.Places.ToDictionary(
            p => p.Key,
            p => new PostalCodeHint(p.Value.P, p.Value.M, p.Value.Z.Where(PhilippineZipCode.IsValid).Distinct().ToList()));
        _byName = _byCode.Values
            .GroupBy(h => (Key(h.Province), Key(h.CityOrMunicipality)))
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());
    }

    public string Source { get; }

    public string Retrieved { get; }

    public int Count => _byCode.Count;

    public static PhlPostPostalCodeCatalog Load(string path, IPhilippineAddressDirectory addresses)
    {
        using var stream = File.OpenRead(path);
        var data = JsonSerializer.Deserialize<PhlPostZipData>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException($"{path} holds no ZIP code data.");
        return new PhlPostPostalCodeCatalog(data, addresses);
    }

    public PostalCodeHint? ForCode(string? cityOrMunicipalityCode) =>
        !string.IsNullOrWhiteSpace(cityOrMunicipalityCode) && _byCode.TryGetValue(cityOrMunicipalityCode.Trim(), out var hint) && hint.ZipCodes.Count > 0
            ? hint
            : null;

    public PostalCodeHint? ForPlace(string? region, string? province, string? cityOrMunicipality)
    {
        // The same matching as the forms: official spellings, ignoring case, accents and "City of" wording.
        var place = _addresses.ResolvePlace(region, province, cityOrMunicipality, barangay: null);
        if (place?.Province is null || place.CityOrMunicipality is null)
        {
            return null;
        }

        return _byName.TryGetValue((Key(place.Province), Key(place.CityOrMunicipality)), out var hint) && hint.ZipCodes.Count > 0
            ? hint
            : null;
    }

    private static string Key(string name) => name.Trim().ToUpperInvariant();
}

/// <summary>The shape of <c>phlpost-zip.json</c>: places keyed by PSGC code, with short keys to keep it small.</summary>
public sealed record PhlPostZipData(string Source, string Retrieved, IReadOnlyDictionary<string, PhlPostZipPlace> Places);

/// <param name="P">Province (PSGC spelling).</param>
/// <param name="M">City or municipality (PSGC spelling).</param>
/// <param name="Z">The locator's ZIP code(s) for it.</param>
public sealed record PhlPostZipPlace(string P, string M, IReadOnlyList<string> Z);

/// <summary>What the hint endpoint returns. <see cref="ZipCode"/> is null when there are several codes to choose from.</summary>
public sealed record PostalCodeHintResponse(
    bool Found,
    string? ZipCode,
    IReadOnlyList<string> ZipCodes,
    string? Province,
    string? CityOrMunicipality,
    string? Source,
    string LocatorUrl)
{
    public static PostalCodeHintResponse From(PostalCodeHint? hint, string? source) => hint is null
        ? new(false, null, [], null, null, source, PhilippineZipCode.LocatorUrl)
        : new(true, hint.ZipCode, hint.ZipCodes, hint.Province, hint.CityOrMunicipality, source, PhilippineZipCode.LocatorUrl);
}

public enum PostalCodeAdviceKind
{
    /// <summary>No hint for this place: leave the field alone.</summary>
    NoHint,

    /// <summary>The field is empty, or still holds an earlier hint the member never edited: fill in the hint.</summary>
    Fill,

    /// <summary>The member's code is the one PHLPost lists.</summary>
    Matches,

    /// <summary>The member typed another code: keep it, and offer the hint to apply if they want.</summary>
    Suggest,

    /// <summary>PHLPost lists several codes for the place: offer them, fill in none.</summary>
    Choose,
}

/// <summary>
/// What to do with the ZIP code field for a place's hint. The member's own entry always wins: a hint only fills an
/// empty field or replaces an earlier hint they never edited (<paramref name="currentFromHint"/>), never a code they
/// typed. wwwroot/js/postal-hint.js mirrors <see cref="For"/>.
/// </summary>
public sealed record PostalCodeAdvice(PostalCodeAdviceKind Kind, PostalCodeHint? Hint)
{
    public static PostalCodeAdvice For(string? current, bool currentFromHint, PostalCodeHint? hint)
    {
        if (hint is null || hint.ZipCodes.Count == 0)
        {
            return new(PostalCodeAdviceKind.NoHint, null);
        }

        var typed = PhilippineZipCode.Normalize(current);
        if (typed is not null && hint.ZipCodes.Contains(typed))
        {
            return new(PostalCodeAdviceKind.Matches, hint);
        }

        if (hint.ZipCode is null)
        {
            return new(PostalCodeAdviceKind.Choose, hint);
        }

        return typed is null || currentFromHint
            ? new(PostalCodeAdviceKind.Fill, hint)
            : new(PostalCodeAdviceKind.Suggest, hint);
    }

    /// <summary>The code to put in the field for <see cref="PostalCodeAdviceKind.Fill"/>; otherwise null.</summary>
    public string? FillWith => Kind == PostalCodeAdviceKind.Fill ? Hint!.ZipCode : null;

    /// <summary>
    /// For a form being opened: the hint's code when the field is empty (and the place has exactly one code),
    /// otherwise null. A code already there, typed or saved, is never replaced.
    /// </summary>
    public static string? PrefillEmpty(string? current, PostalCodeHint? hint) =>
        string.IsNullOrWhiteSpace(current) ? For(current, currentFromHint: false, hint).FillWith : null;
}
