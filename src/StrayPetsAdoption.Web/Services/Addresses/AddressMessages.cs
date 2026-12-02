using System.Text.RegularExpressions;

namespace StrayPetsAdoption.Web.Services.Addresses;

/// <summary>Messages and checks shared by every form with a Philippine address.</summary>
public static partial class AddressMessages
{
    public const string Mismatch =
        "This region, province, city or municipality and barangay do not belong together. Choose them from the lists, or check the spelling.";

    public const string PostalCode = "Enter the 4-digit postal code.";

    public const string PostalCodePattern = "^[0-9]{4}$";

    public static bool IsPostalCode(string value) => PostalCodeRegex().IsMatch(value);

    [GeneratedRegex(PostalCodePattern)]
    private static partial Regex PostalCodeRegex();
}
