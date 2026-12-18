using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Web.Services.Addresses;

namespace StrayPetsAdoption.Web.Controllers;

/// <summary>
/// Read-only lookups for the cascading address dropdowns: Region > Province > City/Municipality > Barangay.
/// Public, small and cacheable; the data changes only with a new PSGC release.
/// </summary>
[ResponseCache(Duration = 86400, Location = ResponseCacheLocation.Any)]
public class AddressController(IPhilippineAddressDirectory addresses) : Controller
{
    [HttpGet]
    public IActionResult Regions() => Json(addresses.Regions);

    [HttpGet]
    public IActionResult Provinces(string id) => Json(addresses.Provinces(id));

    [HttpGet]
    public IActionResult Cities(string id) => Json(addresses.CitiesAndMunicipalities(id));

    [HttpGet]
    public IActionResult Barangays(string id) => Json(addresses.Barangays(id));

    [HttpGet]
    public IActionResult ZipCode(string? region, string? city) => Json(PhlPostZipCodes.Suggest(region, city));
}
