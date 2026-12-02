using StrayPetsAdoption.Web.Services.Addresses;

namespace StrayPetsAdoption.Web.Services.Pets;

/// <summary>A listing's location: a region, province and city or municipality from the PSGC lists.</summary>
public static class PetLocation
{
    public const string Required = "Choose the region, province and city or municipality where the pet is.";

    /// <summary>
    /// Returns the details with official spellings and <see cref="PetDetails.Location"/> set to "City, Province",
    /// so browse filters match; null when the three levels are incomplete or do not belong together.
    /// </summary>
    public static PetDetails? Normalize(PetDetails details, IPhilippineAddressDirectory addresses)
    {
        var place = addresses.ResolvePlace(details.Region, details.Province, details.CityOrMunicipality, barangay: null);
        if (place?.CityOrMunicipality is null)
        {
            return null;
        }

        return details with
        {
            Region = place.Region,
            Province = place.Province,
            CityOrMunicipality = place.CityOrMunicipality,
            Location = Describe(place.CityOrMunicipality, place.Province!),
        };
    }

    public static string Describe(string cityOrMunicipality, string province) => $"{cityOrMunicipality}, {province}";
}
