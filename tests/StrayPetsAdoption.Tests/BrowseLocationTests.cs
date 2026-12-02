using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>The Browse page's Region > Province > City or municipality filter, from the same PSGC lists as listings.</summary>
public class BrowseLocationTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public void Typed_names_become_the_official_spellings()
    {
        var criteria = new PetSearchCriteria { Region = "calabarzon", Province = "CAVITE", CityOrMunicipality = "dasmarinas" };

        Assert.True(criteria.NormalizeLocation(TestDatabase.Addresses));

        Assert.Equal(("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas"), (criteria.Region, criteria.Province, criteria.CityOrMunicipality));
    }

    [Theory]
    [InlineData("CALABARZON", "Laguna", "Dasmariñas")] // the city is not in that province
    [InlineData("", "Cavite", "")] // a level was skipped
    [InlineData("Atlantis", "", "")]
    public void Mismatched_or_skipped_levels_are_refused(string region, string province, string city)
    {
        Assert.False(new PetSearchCriteria { Region = region, Province = province, CityOrMunicipality = city }.NormalizeLocation(TestDatabase.Addresses));
    }

    [Fact]
    public void No_location_means_every_location()
    {
        var criteria = new PetSearchCriteria();

        Assert.True(criteria.NormalizeLocation(TestDatabase.Addresses));
        Assert.Null(criteria.Region);
    }

    [Fact]
    public async Task Each_level_narrows_the_results()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var quezonCity = (await _database.AddPetAsync(rescuer, "Quezon")).Id; // NCR, Second District, Quezon City
        var dasma = await PetInAsync(rescuer, "Dasma", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas");
        var imus = await PetInAsync(rescuer, "Imus", "Region IV-A (CALABARZON)", "Cavite", "City of Imus");
        var calamba = await PetInAsync(rescuer, "Calamba", "Region IV-A (CALABARZON)", "Laguna", "City of Calamba");

        Assert.Equal([dasma, imus, calamba], await FindAsync("calabarzon"));
        Assert.Equal([dasma, imus], await FindAsync("calabarzon", "cavite"));
        Assert.Equal([dasma], await FindAsync("calabarzon", "cavite", "dasmarinas"));
        Assert.Equal([quezonCity], await FindAsync("NCR", "Second District", "Quezon City"));
        Assert.Equal(4, (await FindAsync()).Count);
    }

    [Fact]
    public async Task Listings_from_before_psgc_locations_still_match_by_name()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var old = (await _database.AddPetAsync(rescuer, "Old")).Id;
        await using (var db = _database.CreateContext())
        {
            var pet = await db.Pets.SingleAsync(p => p.Id == old);
            (pet.Region, pet.Province, pet.CityOrMunicipality, pet.Location) = (null, null, null, "Near the market, Dasmariñas, Cavite");
            await db.SaveChangesAsync();
        }

        Assert.Equal([old], await FindAsync("calabarzon", "cavite"));
        Assert.Equal([old], await FindAsync("calabarzon", "cavite", "City of Dasmariñas")); // "City of" is not in the old text
        Assert.Equal([old], await FindAsync("calabarzon")); // a region alone: by a city or province in it
        Assert.Empty(await FindAsync("NCR"));
    }

    [Theory]
    [InlineData("Near the market, Dasmariñas, Cavite", true)] // a city, with accents
    [InlineData("Brgy. Salitran, dasmarinas", true)] // typed without accents or capitals
    [InlineData("Somewhere in Laguna", true)] // a province, found as a whole word
    [InlineData("Lucena, Quezon", true)] // the province of Quezon
    [InlineData("Calamba, Laguna", true)] // "City of Calamba" without "City of"
    [InlineData("CALABARZON", true)] // the region itself
    [InlineData("Calamba", false)] // also a municipality in Misamis Occidental: ambiguous, so not guessed
    [InlineData("Seawall along Manila Bay", false)] // Manila (NCR), not the Laguna municipality of Bay
    [InlineData("Imusan Street, Quezon City", false)] // Quezon City is in NCR, not the province of Quezon
    [InlineData("Cebu City, Cebu", false)] // another region
    [InlineData("", false)]
    public async Task A_region_alone_matches_older_free_text_listings_by_its_places(string location, bool matches)
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var old = (await _database.AddPetAsync(rescuer, "Old")).Id;
        await using (var db = _database.CreateContext())
        {
            var pet = await db.Pets.SingleAsync(p => p.Id == old);
            (pet.Region, pet.Province, pet.CityOrMunicipality, pet.Location) = (null, null, null, location);
            await db.SaveChangesAsync();
        }

        Assert.Equal(matches, (await FindAsync("Region IV-A (CALABARZON)")).Contains(old));
    }

    [Theory]
    [InlineData("Near the market, Dasmariñas, Cavite", "Cavite", "City of Dasmariñas")]
    [InlineData("Quezon City", "Second District", "Quezon City")]
    [InlineData("Lucena, Quezon", "Quezon", "City of Lucena")]
    [InlineData("San Jose, Batangas", "Batangas", "San Jose")] // San Jose exists in many provinces; Batangas settles it
    public void Older_text_is_placed_by_its_parts(string location, string province, string city)
    {
        var place = Web.Services.Addresses.LegacyLocationResolver.For(TestDatabase.Addresses).Resolve(location);

        Assert.Equal((province, city), (place?.Province, place?.CityOrMunicipality));
    }

    [Fact]
    public async Task Province_and_city_filters_use_the_same_placing()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var quezonCity = (await _database.AddPetAsync(rescuer, "Old QC")).Id;
        var lucena = (await _database.AddPetAsync(rescuer, "Old Lucena")).Id;
        await using (var db = _database.CreateContext())
        {
            foreach (var (id, text) in new[] { (quezonCity, "Quezon City"), (lucena, "Lucena, Quezon") })
            {
                var pet = await db.Pets.SingleAsync(p => p.Id == id);
                (pet.Region, pet.Province, pet.CityOrMunicipality, pet.Location) = (null, null, null, text);
            }

            await db.SaveChangesAsync();
        }

        Assert.Equal([lucena], await FindAsync("calabarzon", "quezon"));
        Assert.Equal([lucena], await FindAsync("calabarzon", "quezon", "lucena"));
        Assert.Equal([quezonCity], await FindAsync("NCR", "Second District", "Quezon City"));
    }

    [Fact]
    public void Paging_links_keep_the_location()
    {
        var values = new PetSearchCriteria { Region = "Region IV-A (CALABARZON)", Province = "Cavite", CityOrMunicipality = "City of Imus" }.ToRouteValues(2);

        Assert.Equal(("Region IV-A (CALABARZON)", "Cavite", "City of Imus", "2"),
            (values["Region"], values["Province"], values["CityOrMunicipality"], values["PageNumber"]));
    }

    private async Task<int> PetInAsync(Web.Models.Entities.ApplicationUser rescuer, string name, string region, string province, string city)
    {
        var id = (await _database.AddPetAsync(rescuer, name)).Id;
        await using var db = _database.CreateContext();
        var pet = await db.Pets.SingleAsync(p => p.Id == id);
        (pet.Region, pet.Province, pet.CityOrMunicipality, pet.Location) = (region, province, city, PetLocation.Describe(city, province));
        await db.SaveChangesAsync();
        return id;
    }

    private async Task<List<int>> FindAsync(string? region = null, string? province = null, string? city = null)
    {
        var criteria = new PetSearchCriteria { Region = region, Province = province, CityOrMunicipality = city };
        Assert.True(criteria.NormalizeLocation(TestDatabase.Addresses));
        await using var db = _database.CreateContext();
        return (await new PetCatalogService(db, TestDatabase.Addresses).SearchAsync(criteria)).Items.Select(p => p.Id).Order().ToList();
    }

    public void Dispose() => _database.Dispose();
}
