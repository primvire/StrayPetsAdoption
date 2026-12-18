using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace StrayPetsAdoption.Web.Services.Addresses;

/// <summary>
/// PHLPost ZIP codes: exactly four ASCII digits, as listed by the PHLPost ZIP Code Locator. Values are normalized
/// before they are checked or stored: spaces anywhere (including non-breaking ones from copy and paste) are removed,
/// and full-width digits from some phone keyboards become ASCII. wwwroot/js/zip-code.js mirrors <see cref="Normalize"/>.
/// </summary>
public static class PhilippineZipCode
{
    public const int Length = 4;

    public const string Message = "Enter the 4-digit ZIP code (PHLPost), for example 1100.";

    /// <summary>What the field accepts as typed, before normalization: four digits with any spaces around or between them.</summary>
    public const string ClientPattern = @"^\s*(?:[0-9０-９]\s*){4}$";

    /// <summary>The official locator, linked next to every ZIP code field.</summary>
    public const string LocatorUrl = "https://phlpost.gov.ph/zip-code-locator/";

    /// <summary>The value with whitespace removed and digits made ASCII; null when nothing is left.</summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var c in value.Normalize(NormalizationForm.FormKC))
        {
            if (!char.IsWhiteSpace(c))
            {
                builder.Append(c);
            }
        }

        return builder.Length == 0 ? null : builder.ToString();
    }

    /// <summary>
    /// The lowest and highest codes PHLPost assigns. The locator's own table runs from 1011 to 9811; these bounds,
    /// kept from the first PHLPost check, only turn away codes such as 0000 or 9999 that no post office uses.
    /// </summary>
    public const int MinValue = 400;
    public const int MaxValue = 9899;

    /// <summary>True for exactly four ASCII digits once normalized, within the range PHLPost assigns.</summary>
    public static bool IsValid(string? value) =>
        Normalize(value) is { Length: Length } normalized
        && normalized.All(char.IsAsciiDigit)
        && int.Parse(normalized, System.Globalization.CultureInfo.InvariantCulture) is >= MinValue and <= MaxValue;

    /// <summary>The normalized code, or null when the value is empty or not a valid ZIP code.</summary>
    public static string? NormalizeOrNull(string? value) => IsValid(value) ? Normalize(value) : null;
}

/// <summary>
/// Validates a PHLPost ZIP code on the server (after normalization) and gives the browser a matching, space-tolerant
/// pattern, so the client never refuses what the server would accept. Empty values pass: add [Required] when needed.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class PhilippineZipCodeAttribute : ValidationAttribute, IClientModelValidator
{
    public PhilippineZipCodeAttribute()
        : base(PhilippineZipCode.Message)
    {
    }

    public override bool IsValid(object? value) =>
        value is null || (value is string text && (string.IsNullOrWhiteSpace(text) || PhilippineZipCode.IsValid(text)));

    public void AddValidation(ClientModelValidationContext context)
    {
        Merge(context.Attributes, "data-val", "true");
        Merge(context.Attributes, "data-val-regex", FormatErrorMessage(context.ModelMetadata.GetDisplayName()));
        Merge(context.Attributes, "data-val-regex-pattern", PhilippineZipCode.ClientPattern);
    }

    private static void Merge(IDictionary<string, string> attributes, string key, string value) => attributes.TryAdd(key, value);
}
