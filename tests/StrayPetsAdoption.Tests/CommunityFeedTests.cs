using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Guides;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewComponents;
using StrayPetsAdoption.Web.ViewModels.Feed;

namespace StrayPetsAdoption.Tests;

/// <summary>The community feed: the top bar's search, the side rails and the post wording.</summary>
public class CommunityFeedTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Theory]
    [InlineData("dog", PetSpecies.Dog)]
    [InlineData(" Puppies ", PetSpecies.Dog)]
    [InlineData("aso", PetSpecies.Dog)]
    [InlineData("CATS", PetSpecies.Cat)]
    [InlineData("kuting", PetSpecies.Cat)]
    [InlineData("pusa", PetSpecies.Cat)]
    [InlineData("tabby cat", null)] // only a whole search names a species
    [InlineData("Brownie", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Species_words_are_recognised(string? text, PetSpecies? expected)
    {
        Assert.Equal(expected, PetSearchCriteria.SpeciesFromText(text));
    }

    [Fact]
    public async Task Search_finds_species_and_places_as_well_as_names()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var cat = await _database.AddPetAsync(rescuer, "Mingming"); // a cat in Quezon City
        var dog = await _database.AddPetAsync(rescuer, "Bantay");
        await using (var db = _database.CreateContext())
        {
            var pet = await db.Pets.SingleAsync(p => p.Id == dog.Id);
            (pet.Species, pet.Location, pet.CityOrMunicipality) = (PetSpecies.Dog, "City of Imus, Cavite", "City of Imus");
            await db.SaveChangesAsync();
        }

        Assert.Equal([dog.Id], await FindAsync("dogs"));
        Assert.Equal([cat.Id], await FindAsync("kuting"));
        Assert.Equal([dog.Id], await FindAsync("Imus"));
        Assert.Equal([cat.Id], await FindAsync("Quezon City"));
        Assert.Equal([dog.Id], await FindAsync("Bantay"));
    }

    [Fact]
    public async Task Featured_rescuers_are_verified_with_the_most_open_pets()
    {
        var busy = await _database.AddUserAsync(UserRole.Rescuer);
        var quiet = await _database.AddUserAsync(UserRole.Shelter); // a shelter without an approved certificate
        var unverified = await _database.AddUserAsync(UserRole.Rescuer, verified: false);
        var suspended = await _database.AddUserAsync(UserRole.Rescuer, suspended: true);
        var other = await _database.AddUserAsync(UserRole.Rescuer);
        foreach (var (owner, count) in new[] { (busy, 3), (quiet, 5), (unverified, 4), (suspended, 4), (other, 1) })
        {
            for (var i = 0; i < count; i++)
            {
                await _database.AddPetAsync(owner);
            }
        }

        var adopted = await _database.AddPetAsync(other);
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == adopted.Id)).MarkAdopted(); // closed listings do not count
            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        var featured = await new PetCatalogService(context).FeaturedRescuersAsync(4);

        Assert.Equal([(busy.Id, 3), (other.Id, 1)], featured.Select(f => (f.User.Id, f.OpenPets)));
    }

    [Fact]
    public async Task The_foster_rail_lists_only_pets_needing_a_foster()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await _database.AddPetAsync(rescuer, "Settled");
        var urgent = await _database.AddPetAsync(rescuer, "Urgent");
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == urgent.Id)).SetFosterNeeded(true, hasPendingApplications: false);
            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        var pets = await new PetCatalogService(context).NeedingFosterAsync(3);

        Assert.Equal(["Urgent"], pets.Select(p => p.Name));
    }

    [Theory]
    [InlineData(0.5, "Just now")]
    [InlineData(5, "5 min")]
    [InlineData(3 * 60, "3 h")]
    [InlineData(30 * 60, "Yesterday")]
    [InlineData(4 * 24 * 60, "4 d")]
    public void Post_times_are_short(double minutesAgo, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal(expected, FeedDisplay.Ago(now.AddMinutes(-minutesAgo), now));
    }

    [Fact]
    public void Older_posts_show_the_date()
    {
        var now = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal("Nov 2", FeedDisplay.Ago(new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero), now));
        Assert.Equal("Mar 3, 2025", FeedDisplay.Ago(new DateTimeOffset(2025, 3, 3, 9, 0, 0, TimeSpan.Zero), now));
    }

    [Theory]
    [InlineData("Juan Dela Cruz", "JC")]
    [InlineData("paws of manila", "PM")]
    [InlineData("Cher", "C")]
    [InlineData("  ", "?")]
    [InlineData(null, "?")]
    public void Avatars_without_a_photo_show_initials(string? name, string expected)
    {
        Assert.Equal(expected, FeedDisplay.Initials(name));
    }

    [Fact]
    public void Icons_are_decorative_unless_labelled_and_encode_the_label()
    {
        Assert.Contains("aria-hidden=\"true\"", FeedDisplay.Icon("heart").ToString());
        var labelled = FeedDisplay.Icon("shield", "Verified <Shelter>").ToString()!;
        Assert.Contains("aria-label=\"Verified &lt;Shelter&gt;\"", labelled);
    }

    [Fact]
    public void Tips_change_daily_and_come_from_the_guide()
    {
        var today = CommunityRailViewComponent.TipsFor(10);

        Assert.Equal(2, today.Count);
        Assert.All(today, tip => Assert.Contains(tip, AdoptionGuide.CareTips));
        Assert.NotEqual(today, CommunityRailViewComponent.TipsFor(11));
    }

    private async Task<List<int>> FindAsync(string search)
    {
        await using var db = _database.CreateContext();
        var results = await new PetCatalogService(db).SearchAsync(new PetSearchCriteria { Search = search });
        return results.Items.Select(p => p.Id).Order().ToList();
    }

    public void Dispose() => _database.Dispose();
}
