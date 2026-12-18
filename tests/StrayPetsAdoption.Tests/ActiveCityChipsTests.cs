using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Live city chips and saved profile location lookup for "Near my city".</summary>
public class ActiveCityChipsTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task ActiveCities_counts_only_publicly_visible_open_pets_and_orders_by_count_then_name()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var suspended = await _database.AddUserAsync(UserRole.Rescuer, suspended: true);

        // 2 open approved pets in Quezon City
        await _database.AddPetAsync(rescuer, "QcOne");
        await _database.AddPetAsync(rescuer, "QcTwo");

        // 1 open approved pet in City of Dasmariñas
        var cavitePet = new Pet
        {
            RescuerId = rescuer.Id,
            Name = "CaviteOne",
            Species = PetSpecies.Dog,
            AgeMonths = 12,
            Sex = PetSex.Male,
            Size = PetSize.Medium,
            HealthStatus = "Healthy",
            Story = "Friendly",
            Location = "City of Dasmariñas, Cavite",
            Region = "Region IV-A (CALABARZON)",
            Province = "Cavite",
            CityOrMunicipality = "City of Dasmariñas",
        };
        // A listing made directly (not through the listing service) is approved, like those from before review.

        // Excluded: pending approval, adopted, archived, admin-removed, suspended owner.
        var pending = await _database.AddPetAsync(rescuer, "PendingOnly", approved: false);
        var adopted = await _database.AddPetAsync(rescuer, "AdoptedOne");
        adopted.MarkAdopted();
        var archived = await _database.AddPetAsync(rescuer, "ArchivedOne");
        archived.Archive();
        var removed = await _database.AddPetAsync(rescuer, "RemovedOne");
        removed.TryRemove("Removed");
        await _database.AddPetAsync(suspended, "SuspendedOwnerPet");

        await using (var db = _database.CreateContext())
        {
            db.Pets.Add(cavitePet);
            db.Pets.UpdateRange(adopted, archived, removed);
            await db.SaveChangesAsync();
        }

        Assert.Equal(ListingStatus.PendingReview, pending.ListingStatus);

        await using var queryDb = _database.CreateContext();
        var cities = await new PetCatalogService(queryDb).ActiveCitiesAsync();

        Assert.Equal(2, cities.Count);
        Assert.Equal(new ActiveCityCount("NCR (National Capital Region)", "Second District", "Quezon City", 2), cities[0]);
        Assert.Equal(new ActiveCityCount("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", 1), cities[1]);
    }

    [Fact]
    public async Task ViewerLocation_returns_complete_saved_city_and_null_when_missing()
    {
        var withCity = await _database.AddUserAsync(UserRole.Adopter);
        var withoutCity = await _database.AddUserAsync(UserRole.Adopter);

        await using (var db = _database.CreateContext())
        {
            db.UserProfiles.Add(new UserProfile
            {
                UserId = withCity.Id,
                Region = "Region IV-A (CALABARZON)",
                Province = "Cavite",
                CityOrMunicipality = "City of Dasmariñas",
            });
            db.UserProfiles.Add(new UserProfile
            {
                UserId = withoutCity.Id,
                Region = "Region IV-A (CALABARZON)",
                Province = null,
                CityOrMunicipality = null,
            });
            await db.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateContext();
        var catalog = new PetCatalogService(queryDb);

        Assert.Equal(
            new ViewerLocation("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas"),
            await catalog.ViewerLocationAsync(withCity.Id));
        Assert.Null(await catalog.ViewerLocationAsync(withoutCity.Id));
    }

    public void Dispose() => _database.Dispose();
}
