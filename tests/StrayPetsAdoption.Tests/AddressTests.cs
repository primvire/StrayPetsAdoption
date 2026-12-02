using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.ViewModels.Applications;
using Microsoft.EntityFrameworkCore;

namespace StrayPetsAdoption.Tests;

/// <summary>The PSGC address list, its lookups and matching, and the address on adoption applications.</summary>
public class AddressTests : IDisposable
{
    private static readonly PhilippineAddressDirectory Directory = TestDatabase.Addresses;

    private readonly TestDatabase _database = new();

    [Fact]
    public void Dataset_covers_the_whole_country()
    {
        Assert.Equal(17, Directory.Regions.Count);
        var places = Directory.Regions.SelectMany(r => Directory.Provinces(r.Code)).SelectMany(p => Directory.CitiesAndMunicipalities(p.Code)).ToList();
        Assert.Equal(1634, places.Count);
        Assert.Equal(42046, places.Sum(p => Directory.Barangays(p.Code).Count));
        Assert.All(places, p => Assert.NotEmpty(Directory.Barangays(p.Code)));
        Assert.Contains("PSGC", Directory.Source);
    }

    [Theory]
    [InlineData("CALABARZON", "Cavite", new[] { "City of Dasmariñas", "City of Imus", "City of Bacoor", "City of Tagaytay" })]
    [InlineData("CALABARZON", "Laguna", new[] { "City of Santa Rosa", "City of Calamba" })]
    [InlineData("CALABARZON", "Batangas", new[] { "City of Lipa" })]
    [InlineData("Central Luzon", "Pampanga", new[] { "City of San Fernando" })]
    public void Lookups_cascade_from_region_to_city(string region, string province, string[] cities)
    {
        var regionCode = Directory.Regions.Single(r => r.Name.Contains(region)).Code;
        var provinceCode = Directory.Provinces(regionCode).Single(p => p.Name == province).Code;
        var names = Directory.CitiesAndMunicipalities(provinceCode).Select(c => c.Name).ToList();
        Assert.All(cities, city => Assert.Contains(city, names));
    }

    [Fact]
    public void Ncr_uses_districts_and_manila_barangays_name_their_district()
    {
        var ncr = Directory.Regions.Single(r => r.Name.StartsWith("NCR"));
        var districts = Directory.Provinces(ncr.Code).Select(p => p.Name).ToList();
        Assert.Equal(["First District", "Fourth District", "Second District", "Third District"], districts);

        var first = Directory.Provinces(ncr.Code).Single(p => p.Name == "First District");
        var manila = Directory.CitiesAndMunicipalities(first.Code).Single(c => c.Name == "City of Manila");
        Assert.Equal("Barangay 1 (Tondo I/ii)", Directory.Barangays(manila.Code)[0]);
        Assert.Equal(897, Directory.Barangays(manila.Code).Count);
    }

    [Theory]
    [InlineData("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I")]
    [InlineData("calabarzon", "cavite", "Dasmarinas", "burol i")]
    [InlineData("Region IV-A", "Cavite", "Dasmariñas City", "Burol I")]
    [InlineData("NCR", "Second District", "Quezon City", "Bagong Silangan")]
    [InlineData("National Capital Region", "Second District", "quezon", "Bagong Silangan")]
    public void Names_match_regardless_of_case_accents_and_city_wording(string region, string province, string city, string barangay)
    {
        var match = Directory.Resolve(region, province, city, barangay);
        Assert.NotNull(match);
        Assert.Contains(match.Value.Region, new[] { "Region IV-A (CALABARZON)", "NCR (National Capital Region)" });
    }

    [Theory]
    [InlineData("CALABARZON", "Laguna", "Dasmariñas", "Burol I")]
    [InlineData("CALABARZON", "Cavite", "Dasmariñas", "Not A Barangay")]
    [InlineData("Central Luzon", "Cavite", "Dasmariñas", "Burol I")]
    [InlineData("", "Cavite", "Dasmariñas", "Burol I")]
    public void Places_must_belong_to_the_level_above(string region, string province, string city, string barangay)
    {
        Assert.Null(Directory.Resolve(region, province, city, barangay));
    }

    [Fact]
    public async Task Application_stores_the_official_spelling_of_the_address()
    {
        var (petId, adopterId) = await SetUpAsync();
        var typed = Samples.Application with
        {
            Address = new PhilippineAddress("calabarzon", "cavite", "dasmarinas", "burol i", "Blk 1 Lot 2", "4114"),
        };

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(petId, adopterId, typed));
        }

        await using var context = _database.CreateContext();
        var saved = await context.AdoptionApplications.AsNoTracking().SingleAsync();
        Assert.Equal(
            ("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I", "Blk 1 Lot 2", "4114"),
            (saved.Region, saved.Province, saved.CityOrMunicipality, saved.Barangay, saved.StreetAddress, saved.PostalCode));
    }

    [Fact]
    public async Task Application_with_a_mismatched_address_is_refused_and_nothing_is_sent()
    {
        var (petId, adopterId) = await SetUpAsync();
        var wrong = Samples.Application with { Address = Samples.Address with { Province = "Laguna" } };

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.InvalidAddress, await _database.Applications(db).ApplyAsync(petId, adopterId, wrong));
        }

        await using var context = _database.CreateContext();
        Assert.False(await context.AdoptionApplications.AnyAsync());
        Assert.Empty(_database.Notifier.NewApplications);
    }

    [Fact]
    public async Task New_form_is_prefilled_from_the_last_application_or_the_profile_city()
    {
        var (petId, adopterId) = await SetUpAsync();
        await using (var db = _database.CreateContext())
        {
            db.UserProfiles.Add(new() { UserId = adopterId, City = "Imus" });
            await db.SaveChangesAsync();
            var model = new ApplicationFormViewModel();
            model.Prefill(await _database.Applications(db).GetPrefillAsync(adopterId));
            Assert.Equal(("Imus", "", ""), (model.CityOrMunicipality, model.Region, model.ContactNumber));
        }

        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(petId, adopterId, Samples.Application);
            var model = new ApplicationFormViewModel { Reason = "Kept" };
            model.Prefill(await _database.Applications(db).GetPrefillAsync(adopterId));
            Assert.Equal(
                ("09171234567", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I", "Blk 1 Lot 2, Mabini St.", "4114", "Kept"),
                (model.ContactNumber, model.Region, model.Province, model.CityOrMunicipality, model.Barangay, model.StreetAddress, model.PostalCode, model.Reason));
        }
    }

    [Theory]
    [InlineData("4114", true)]
    [InlineData("411", false)]
    [InlineData("41145", false)]
    [InlineData("ABCD", false)]
    public void Postal_code_must_have_four_digits(string postalCode, bool valid)
    {
        var model = new ApplicationFormViewModel
        {
            Reason = "R", LivingSituation = "L", ContactNumber = "09171234567", Region = "CALABARZON", Province = "Cavite",
            CityOrMunicipality = "Imus", Barangay = "Alapan I-A", StreetAddress = "1 Main St", PostalCode = postalCode,
        };
        Assert.Equal(valid, System.ComponentModel.DataAnnotations.Validator.TryValidateObject(
            model, new(model), [], validateAllProperties: true));
    }

    private async Task<(int PetId, string AdopterId)> SetUpAsync()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        return (pet.Id, (await _database.AddUserAsync(UserRole.Adopter)).Id);
    }

    public void Dispose() => _database.Dispose();
}
