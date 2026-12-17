using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Browse sorting options and personality trait filters.</summary>
public class BrowseSortAndTraitTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Sort_orders_youngest_oldest_foster_first_and_most_saved()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var saver1 = await _database.AddUserAsync(UserRole.Adopter);
        var saver2 = await _database.AddUserAsync(UserRole.Adopter);
        var suspendedSaver = await _database.AddUserAsync(UserRole.Adopter, suspended: true);

        var young = await CreatePetAsync(rescuer.Id, "Youngest", ageMonths: 3);
        _database.Clock.Advance(TimeSpan.FromMinutes(1));
        var middleFoster = await CreatePetAsync(rescuer.Id, "Foster", ageMonths: 18, foster: true);
        _database.Clock.Advance(TimeSpan.FromMinutes(1));
        var oldestPopular = await CreatePetAsync(rescuer.Id, "Oldest", ageMonths: 48);

        await using (var db = _database.CreateContext())
        {
            db.SavedPets.AddRange(
                SavedPet.Create(saver1.Id, oldestPopular.Id, _database.Clock.GetUtcNow()),
                SavedPet.Create(saver2.Id, oldestPopular.Id, _database.Clock.GetUtcNow()),
                SavedPet.Create(saver1.Id, young.Id, _database.Clock.GetUtcNow()),
                // Saves by suspended accounts do not count toward popularity.
                SavedPet.Create(suspendedSaver.Id, young.Id, _database.Clock.GetUtcNow()),
                SavedPet.Create(suspendedSaver.Id, middleFoster.Id, _database.Clock.GetUtcNow()));
            await db.SaveChangesAsync();
        }

        await using var queryDb = _database.CreateContext();
        var catalog = new PetCatalogService(queryDb, TestDatabase.Addresses);

        var youngestFirst = (await catalog.SearchAsync(new PetSearchCriteria { Sort = PetSortOrder.Youngest })).Items;
        Assert.Equal([young.Id, middleFoster.Id, oldestPopular.Id], youngestFirst.Select(p => p.Id));

        var oldestFirst = (await catalog.SearchAsync(new PetSearchCriteria { Sort = PetSortOrder.Oldest })).Items;
        Assert.Equal([oldestPopular.Id, middleFoster.Id, young.Id], oldestFirst.Select(p => p.Id));

        var fosterFirst = (await catalog.SearchAsync(new PetSearchCriteria { Sort = PetSortOrder.NeedsFosterFirst })).Items;
        Assert.Equal(middleFoster.Id, fosterFirst[0].Id);

        var mostSaved = (await catalog.SearchAsync(new PetSearchCriteria { Sort = PetSortOrder.MostSaved })).Items;
        Assert.Equal(oldestPopular.Id, mostSaved[0].Id);
        Assert.Equal(young.Id, mostSaved[1].Id);
        Assert.Equal(middleFoster.Id, mostSaved[2].Id);
    }

    [Fact]
    public async Task Trait_filter_requires_every_selected_trait_and_preserves_route_values()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var playfulCalm = await CreatePetAsync(rescuer.Id, "Both", ageMonths: 10, traits: PersonalityTraits.Playful | PersonalityTraits.Calm);
        var playfulOnly = await CreatePetAsync(rescuer.Id, "PlayfulOnly", ageMonths: 10, traits: PersonalityTraits.Playful | PersonalityTraits.Energetic);
        await CreatePetAsync(rescuer.Id, "Shy", ageMonths: 10, traits: PersonalityTraits.Shy);

        await using var db = _database.CreateContext();
        var catalog = new PetCatalogService(db, TestDatabase.Addresses);

        var singleTrait = (await catalog.SearchAsync(new PetSearchCriteria { Traits = [PersonalityTraits.Playful] })).Items;
        Assert.Equal([playfulOnly.Id, playfulCalm.Id], singleTrait.Select(p => p.Id));

        var multiCriteria = new PetSearchCriteria
        {
            Traits = [PersonalityTraits.Playful, PersonalityTraits.Calm],
            Sort = PetSortOrder.Youngest,
        };
        var bothTraits = (await catalog.SearchAsync(multiCriteria)).Items;
        Assert.Equal([playfulCalm.Id], bothTraits.Select(p => p.Id));

        var route = multiCriteria.ToRouteValues(2);
        Assert.Equal("Youngest", route["Sort"]);
        Assert.Equal("Playful", route["Traits[0]"]);
        Assert.Equal("Calm", route["Traits[1]"]);
        Assert.Equal("2", route["PageNumber"]);
    }

    [Fact]
    public void Active_filter_chips_remove_only_their_own_filter_and_keep_rest()
    {
        var criteria = new PetSearchCriteria
        {
            Species = PetSpecies.Cat,
            Traits = [PersonalityTraits.Playful, PersonalityTraits.Calm],
            SpayedNeutered = true,
            Sort = PetSortOrder.Youngest,
        };

        var chips = criteria.GetActiveFilterChips();
        Assert.Equal(4, chips.Count);

        var clearPlayful = chips.Single(c => c.Label == "Trait: Playful").ClearRoute;
        Assert.Equal("Cat", clearPlayful["Species"]);
        Assert.Equal("Youngest", clearPlayful["Sort"]);
        Assert.Equal("Calm", clearPlayful["Traits[0]"]);
        Assert.False(clearPlayful.ContainsKey("Traits[1]"));
    }

    private async Task<Pet> CreatePetAsync(string rescuerId, string name, int ageMonths, bool foster = false, PersonalityTraits traits = PersonalityTraits.None)
    {
        var pet = new Pet
        {
            RescuerId = rescuerId,
            Name = name,
            Species = PetSpecies.Cat,
            AgeMonths = ageMonths,
            Sex = PetSex.Female,
            Size = PetSize.Small,
            HealthStatus = "Vaccinated",
            Story = "Friendly rescue",
            Location = "Quezon City, Second District",
            Region = "NCR (National Capital Region)",
            Province = "Second District",
            CityOrMunicipality = "Quezon City",
            PersonalityTraits = traits,
        };
        pet.SetFosterNeeded(foster, hasPendingApplications: false);
        pet.AddPhoto($"/uploads/pets/{Guid.NewGuid():N}.jpg");
        pet.TryApproveListing(_database.Admin.Id, _database.Clock.GetUtcNow());

        await using var db = _database.CreateContext();
        db.Pets.Add(pet);
        await db.SaveChangesAsync();
        return pet;
    }

    public void Dispose() => _database.Dispose();
}
