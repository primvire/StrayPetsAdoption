using StrayPetsAdoption.Web.Services.Addresses;

namespace StrayPetsAdoption.Web.Services.Applications;

/// <param name="Address">As typed or chosen; the service checks it against the PSGC and stores the official spelling.</param>
public record ApplicationDetails(
    string Reason,
    string LivingSituation,
    string? OtherPets,
    string ContactNumber,
    PhilippineAddress Address)
{
    /// <summary>Also store the address, and the contact number if the profile has none, on the adopter's profile.</summary>
    public bool SaveToProfile { get; init; }
}

/// <summary>Values to start a new application form with: the profile first, then the adopter's last application.</summary>
/// <param name="ProfileHasAddress">When false, "Save this address to my profile" starts ticked.</param>
public record ApplicationPrefill(string? ContactNumber, PhilippineAddress? Address, bool ProfileHasAddress);
