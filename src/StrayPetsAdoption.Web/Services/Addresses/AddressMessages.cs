namespace StrayPetsAdoption.Web.Services.Addresses;

/// <summary>Messages and checks shared by every form with a Philippine address.</summary>
public static class AddressMessages
{
    public const string Mismatch =
        "This region, province, city or municipality and barangay do not belong together. Choose them from the lists, or check the spelling.";

    public const string PostalCode = PhilippineZipCode.Message;

    /// <summary>Four digits once normalized; see <see cref="PhilippineZipCode"/>.</summary>
    public static bool IsPostalCode(string value) => PhilippineZipCode.IsValid(value);
}
