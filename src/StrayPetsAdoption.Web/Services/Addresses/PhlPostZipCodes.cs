namespace StrayPetsAdoption.Web.Services.Addresses;

/// <summary>
/// Philippine Postal Corporation (PHLPost) 4-digit ZIP code ranges and major city suggestions,
/// aligned with the official PHLPost ZIP Code Locator (https://phlpost.gov.ph/zip-code-locator/).
/// </summary>
public static class PhlPostZipCodes
{
    public const string LocatorUrl = "https://phlpost.gov.ph/zip-code-locator/";

    public const int MinValidZip = 400;   // 0400 (NCR starts at 0400)
    public const int MaxValidZip = 9899;  // 9811 (Region XII ends around 9811)

    public record ZipSuggestion(string? SuggestedZip, string? RangeLabel, string LocatorUrl);

    private static readonly (string RegionKey, (int Min, int Max)[] Ranges, string Label)[] RegionRanges =
    [
        ("NCR", [(400, 1899)], "0400–1899"),
        ("CAR", [(2600, 3899)], "2600–3899"),
        ("REGION I ", [(2400, 2999)], "2400–2999"),
        ("ILOCOS", [(2400, 2999)], "2400–2999"),
        ("REGION II ", [(3300, 3999)], "3300–3999"),
        ("CAGAYAN VALLEY", [(3300, 3999)], "3300–3999"),
        ("REGION III", [(2000, 3299)], "2000–3299"),
        ("CENTRAL LUZON", [(2000, 3299)], "2000–3299"),
        ("REGION IV-A", [(1850, 1999), (4000, 4399)], "1850–1999 or 4000–4399"),
        ("CALABARZON", [(1850, 1999), (4000, 4399)], "1850–1999 or 4000–4399"),
        ("MIMAROPA", [(4900, 5399)], "4900–5399"),
        ("REGION IV-B", [(4900, 5399)], "4900–5399"),
        ("REGION V ", [(4400, 4899)], "4400–4899"),
        ("BICOL", [(4400, 4899)], "4400–4899"),
        ("REGION VI ", [(5000, 5899)], "5000–5899"),
        ("WESTERN VISAYAS", [(5000, 5899)], "5000–5899"),
        ("NEGROS ISLAND", [(6100, 6299)], "6100–6299"),
        ("REGION VII", [(6000, 6399)], "6000–6399"),
        ("CENTRAL VISAYAS", [(6000, 6399)], "6000–6399"),
        ("REGION VIII", [(6400, 6899)], "6400–6899"),
        ("EASTERN VISAYAS", [(6400, 6899)], "6400–6899"),
        ("REGION IX", [(7000, 7399)], "7000–7399"),
        ("ZAMBOANGA", [(7000, 7399)], "7000–7399"),
        ("REGION X ", [(8700, 9299)], "8700–9299"),
        ("NORTHERN MINDANAO", [(8700, 9299)], "8700–9299"),
        ("REGION XI", [(8000, 8299)], "8000–8299"),
        ("DAVAO", [(8000, 8299)], "8000–8299"),
        ("REGION XII", [(9400, 9899)], "9400–9899"),
        ("SOCCSKSARGEN", [(9400, 9899)], "9400–9899"),
        ("REGION XIII", [(8300, 8699)], "8300–8699"),
        ("CARAGA", [(8300, 8699)], "8300–8699"),
        ("BARMM", [(7300, 7599), (9300, 9799)], "7300–7599 or 9300–9799"),
        ("BANGSAMORO", [(7300, 7599), (9300, 9799)], "7300–7599 or 9300–9799"),
    ];

    private static readonly Dictionary<string, string> CityDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["City of Manila"] = "1000",
        ["Quezon City"] = "1100",
        ["City of Makati"] = "1200",
        ["City of Pasig"] = "1600",
        ["City of Taguig"] = "1630",
        ["City of Parañaque"] = "1700",
        ["City of Las Piñas"] = "1740",
        ["City of Muntinlupa"] = "1770",
        ["Pasay City"] = "1300",
        ["City of Mandaluyong"] = "1550",
        ["City of San Juan"] = "1500",
        ["City of Marikina"] = "1800",
        ["City of Caloocan"] = "1400",
        ["City of Valenzuela"] = "1440",
        ["City of Malabon"] = "1470",
        ["City of Navotas"] = "1485",
        ["Pateros"] = "1620",
        ["City of Dasmariñas"] = "4114",
        ["City of Bacoor"] = "4102",
        ["City of Imus"] = "4103",
        ["Cavite City"] = "4100",
        ["City of General Trias"] = "4107",
        ["Tagaytay City"] = "4120",
        ["City of Antipolo"] = "1870",
        ["City of Calamba"] = "4027",
        ["City of Santa Rosa"] = "4026",
        ["City of Biñan"] = "4024",
        ["City of San Pedro"] = "4023",
        ["Batangas City"] = "4200",
        ["City of Lipa"] = "4217",
        ["City of Lucena"] = "4301",
        ["City of San Fernando"] = "2000",
        ["City of Angeles"] = "2009",
        ["City of Malolos"] = "3000",
        ["City of Baguio"] = "2600",
        ["City of Cebu"] = "6000",
        ["City of Mandaue"] = "6014",
        ["City of Lapu-Lapu"] = "6015",
        ["City of Iloilo"] = "5000",
        ["City of Bacolod"] = "6100",
        ["City of Tacloban"] = "6500",
        ["City of Naga"] = "4400",
        ["City of Legazpi"] = "4500",
        ["City of Puerto Princesa"] = "5300",
        ["City of Davao"] = "8000",
        ["City of Cagayan de Oro"] = "9000",
        ["City of Zamboanga"] = "7000",
        ["City of General Santos"] = "9500",
    };

    /// <summary>Checks that the 4-digit postal code is a valid PHLPost code and matches the selected region when known.</summary>
    public static bool IsValidForRegion(string? postalCode, string? region, out string? error)
    {
        var trimmed = (postalCode ?? string.Empty).Trim();
        if (!AddressMessages.IsPostalCode(trimmed) || !int.TryParse(trimmed, out var numeric) || numeric < MinValidZip || numeric > MaxValidZip)
        {
            error = "Enter a valid 4-digit postal code (PHLPost ZIP 0400–9899).";
            return false;
        }

        var regionEntry = FindRegion(region);
        if (regionEntry is not null && !regionEntry.Value.Ranges.Any(r => numeric >= r.Min && numeric <= r.Max))
        {
            error = $"Postal code {trimmed} does not match the PHLPost range for this region ({regionEntry.Value.Label}). Check the PHLPost ZIP Code Locator.";
            return false;
        }

        error = null;
        return true;
    }

    public static ZipSuggestion Suggest(string? region, string? city)
    {
        var suggested = !string.IsNullOrWhiteSpace(city) && CityDefaults.TryGetValue(city.Trim(), out var zip) ? zip : null;
        var rangeLabel = FindRegion(region)?.Label;
        return new ZipSuggestion(suggested, rangeLabel, LocatorUrl);
    }

    private static ((int Min, int Max)[] Ranges, string Label)? FindRegion(string? region)
    {
        if (string.IsNullOrWhiteSpace(region))
        {
            return null;
        }

        var upper = region.Trim().ToUpperInvariant();
        foreach (var (key, ranges, label) in RegionRanges)
        {
            if (upper.Contains(key, StringComparison.Ordinal))
            {
                return (ranges, label);
            }
        }

        return null;
    }
}
