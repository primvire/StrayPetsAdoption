using StrayPetsAdoption.Web.Services.Addresses;

namespace StrayPetsAdoption.Web.Services.Applications;

/// <param name="Address">As typed or chosen; the service checks it against the PSGC and stores the official spelling.</param>
public record ApplicationDetails(
    string Reason,
    string LivingSituation,
    string? OtherPets,
    string ContactNumber,
    PhilippineAddress Address);

/// <summary>Values to start a new application form with, from the adopter's last application or profile.</summary>
public record ApplicationPrefill(string? ContactNumber, PhilippineAddress? Address, string? City);
