using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace StrayPetsAdoption.Web.Services.Addresses;

/// <summary>
/// Works out where an older listing is from its free-text location, typed before locations were chosen from the
/// PSGC lists, so the Browse filter can still find it. Text is read the way people write addresses, "place, city,
/// province", from the last part: each part is matched exactly against region, province and city or municipality
/// names (ignoring case, accents and "City of"). Only when no part matches are whole-word names searched,
/// longest first. A name that exists in more than one region and nothing else settles stays unresolved, so a
/// listing is never shown under the wrong region.
/// </summary>
public sealed class LegacyLocationResolver
{
    private static readonly ConditionalWeakTable<IPhilippineAddressDirectory, LegacyLocationResolver> Cache = new();

    /// <summary>Lowercased, unaccented name -> every place it can mean.</summary>
    private readonly Dictionary<string, List<PlaceMatch>> _names = new(StringComparer.Ordinal);

    /// <summary>The keys from longest to shortest, for the whole-word search.</summary>
    private readonly List<string> _byLength;

    private LegacyLocationResolver(IPhilippineAddressDirectory addresses)
    {
        foreach (var region in addresses.Regions)
        {
            var regionOnly = new PlaceMatch(region.Name, null, null, null);
            foreach (var alias in RegionAliases(region.Name))
            {
                Add(alias, regionOnly);
            }

            foreach (var province in addresses.Provinces(region.Code))
            {
                Add(province.Name, new PlaceMatch(region.Name, province.Name, null, null));
                foreach (var city in addresses.CitiesAndMunicipalities(province.Code))
                {
                    Add(city.Name, new PlaceMatch(region.Name, province.Name, city.Name, null));
                }
            }
        }

        _byLength = _names.Keys.OrderByDescending(k => k.Length).ToList();
    }

    public static LegacyLocationResolver For(IPhilippineAddressDirectory addresses) =>
        Cache.GetValue(addresses, a => new LegacyLocationResolver(a));

    /// <summary>The most specific place the text settles on, or null when it names none or is ambiguous.</summary>
    public PlaceMatch? Resolve(string? location)
    {
        if (string.IsNullOrWhiteSpace(location))
        {
            return null;
        }

        PlaceMatch? result = null;
        foreach (var part in location.Split(',').Reverse())
        {
            if (!_names.TryGetValue(Key(part), out var meanings))
            {
                continue;
            }

            var fitting = meanings.Where(m => Fits(m, result)).ToList();
            result = Narrow(result, fitting) ?? result;
        }

        return result ?? ResolveByWords(location);
    }

    private PlaceMatch? ResolveByWords(string location)
    {
        var text = $" {Key(location)} ";
        var longest = _byLength.FirstOrDefault(name => text.Contains($" {name} ", StringComparison.Ordinal));
        return longest is null ? null : Narrow(null, _names[longest]);
    }

    /// <summary>What all the fitting meanings agree on, more specific than <paramref name="current"/>; null if they disagree.</summary>
    private static PlaceMatch? Narrow(PlaceMatch? current, List<PlaceMatch> fitting)
    {
        if (fitting.Count == 0)
        {
            return null;
        }

        string? Shared(Func<PlaceMatch, string?> level) => fitting.Select(level).Distinct().Count() == 1 ? level(fitting[0]) : null;

        var region = Shared(m => m.Region);
        if (region is null)
        {
            return null; // the name exists in more than one region
        }

        var province = Shared(m => m.Province) ?? current?.Province;
        var city = province is null ? null : Shared(m => m.CityOrMunicipality) ?? current?.CityOrMunicipality;
        return new PlaceMatch(region, province, city, null);
    }

    private static bool Fits(PlaceMatch meaning, PlaceMatch? known) =>
        known is null
        || (meaning.Region == known.Region
            && (known.Province is null || meaning.Province is null || meaning.Province == known.Province)
            && (known.CityOrMunicipality is null || meaning.CityOrMunicipality is null || meaning.CityOrMunicipality == known.CityOrMunicipality));

    private void Add(string name, PlaceMatch place)
    {
        foreach (var key in new[] { Key(name), Key(name.StartsWith("City of ", StringComparison.Ordinal) ? name[8..] : name) }.Distinct())
        {
            if (key.Length == 0)
            {
                continue;
            }

            if (!_names.TryGetValue(key, out var list))
            {
                _names[key] = list = [];
            }

            if (!list.Contains(place))
            {
                list.Add(place);
            }
        }
    }

    /// <summary>"Region IV-A (CALABARZON)" is also written "Region IV-A" or "CALABARZON"; NCR is also "Metro Manila".</summary>
    private static IEnumerable<string> RegionAliases(string name)
    {
        yield return name;
        var open = name.IndexOf(" (", StringComparison.Ordinal);
        if (open > 0 && name.EndsWith(')'))
        {
            yield return name[..open];
            yield return name[(open + 2)..^1];
        }

        if (name.StartsWith("NCR", StringComparison.Ordinal))
        {
            yield return "Metro Manila";
        }
    }

    /// <summary>Lowercase, without accents, full stops or extra spaces, so "Brgy. Salitran, DASMARINAS" compares cleanly.</summary>
    private static string Key(string text)
    {
        var plain = new StringBuilder(text.Length);
        foreach (var c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                plain.Append(c is '.' ? ' ' : char.ToLowerInvariant(c));
            }
        }

        var key = string.Join(' ', plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return key.StartsWith("city of ", StringComparison.Ordinal) ? key[8..] : key;
    }
}
