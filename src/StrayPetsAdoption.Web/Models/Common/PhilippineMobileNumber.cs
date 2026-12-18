using System.Text.RegularExpressions;

namespace StrayPetsAdoption.Web.Models.Common;

/// <summary>Philippine mobile number validation (exactly 11 digits starting with 09, e.g. 09171234567).</summary>
public static partial class PhilippineMobileNumber
{
    public const int Length = 11;

    public const string Pattern = @"^09\d{9}$";

    public const string RequiredMessage = "Enter your telephone number.";

    public const string InvalidMessage = "Enter a valid 11-digit Philippine mobile number (e.g. 09171234567).";

    public static string Normalize(string? value) => (value ?? string.Empty).Trim();

    public static bool IsValid(string? value) => MobileRegex().IsMatch(Normalize(value));

    [GeneratedRegex(Pattern)]
    private static partial Regex MobileRegex();
}
