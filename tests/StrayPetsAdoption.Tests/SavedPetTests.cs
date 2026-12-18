using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.ViewModels.SavedPets;

namespace StrayPetsAdoption.Tests;

/// <summary>Saved pets: hearts, the 50-pet limit, tags and notes, Undo, comparing, badges, visibility and insights.</summary>
public class SavedPetTests : IDisposable
{
    private readonly TestDatabase _database = new();

    // ---- Saving and unsaving

    [Fact]
    public async Task Saving_and_unsaving_are_repeatable_and_counted()
    {
        var (adopter, pet) = await AdopterAndPetAsync();

        var first = await SetAsync(adopter, pet, true);
        var again = await SetAsync(adopter, pet, true);

        Assert.Equal((SaveStatus.Saved, 1), (first.Status, first.Count));
        Assert.Equal((SaveStatus.Saved, 1), (again.Status, again.Count));
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(1, await db.SavedPets.CountAsync());
        }

        Assert.Equal((SaveStatus.Unsaved, 0), ((await SetAsync(adopter, pet, false)).Status, (await SetAsync(adopter, pet, false)).Count));
    }

    [Fact]
    public async Task The_database_refuses_a_second_save_of_the_same_pet()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await SetAsync(adopter, pet, true);

        await using var db = _database.CreateContext();
        db.SavedPets.Add(SavedPet.Create(adopter, pet, _database.Clock.GetUtcNow()));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task A_member_can_keep_at_most_50_saved_pets()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pets = new List<int>();
        for (var i = 0; i < SavedPet.MaxPerUser + 1; i++)
        {
            pets.Add((await _database.AddPetAsync(rescuer, $"Cat {i}")).Id);
        }

        foreach (var pet in pets.Take(SavedPet.MaxPerUser))
        {
            Assert.Equal(SaveStatus.Saved, (await SetAsync(adopter, pet, true)).Status);
        }

        var refused = await SetAsync(adopter, pets[^1], true);
        Assert.Equal((SaveStatus.LimitReached, 50), (refused.Status, refused.Count));
        Assert.Equal("You can save up to 50 pets. Remove some to save more.", refused.Error);

        await SetAsync(adopter, pets[0], false);
        Assert.Equal(SaveStatus.Saved, (await SetAsync(adopter, pets[^1], true)).Status);
    }

    // ---- Who may save

    [Fact]
    public async Task Owners_administrators_and_suspended_members_cannot_save()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = (await _database.AddPetAsync(rescuer)).Id;
        var suspended = (await _database.AddUserAsync(UserRole.Adopter, suspended: true)).Id;
        var otherRescuer = (await _database.AddUserAsync(UserRole.Rescuer)).Id;

        Assert.Equal(SaveStatus.NotAllowed, (await SetAsync(rescuer.Id, pet, true)).Status);
        Assert.Equal(SaveStatus.NotAllowed, (await SetAsync(_database.Admin.Id, pet, true)).Status);
        Assert.Equal(SaveStatus.NotAllowed, (await SetAsync(suspended, pet, true)).Status);
        Assert.Equal(SaveStatus.Saved, (await SetAsync(otherRescuer, pet, true)).Status); // another rescuer's pet is fine
        Assert.Equal(SaveStatus.NotFound, (await SetAsync(otherRescuer, 999, true)).Status);
    }

    [Fact]
    public void Hearts_show_by_viewer()
    {
        var pet = new Pet
        {
            RescuerId = "owner", Name = "Mingming", Species = PetSpecies.Cat, AgeMonths = 1, Sex = PetSex.Female,
            Size = PetSize.Small, HealthStatus = "Ok", Story = "S", Location = "L",
        };

        Assert.Equal(HeartState.SignIn, HeartContext.Anonymous.StateFor(pet));
        Assert.Equal(HeartState.Hidden, new HeartContext("owner", true, new HashSet<int>()).StateFor(pet));
        Assert.Equal(HeartState.Hidden, new HeartContext("admin", false, new HashSet<int>()).StateFor(pet));
        Assert.Equal(HeartState.NotSaved, new HeartContext("member", true, new HashSet<int>()).StateFor(pet));
        Assert.Equal(HeartState.Saved, new HeartContext("member", true, new HashSet<int> { pet.Id }).StateFor(pet));
    }

    // ---- What stays visible

    [Fact]
    public async Task Removed_archived_and_suspended_owners_pets_are_hidden_and_come_back()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var removed = (await _database.AddPetAsync(rescuer, "Removed")).Id;
        var kept = (await _database.AddPetAsync(rescuer, "Kept")).Id;
        await SetAsync(adopter, removed, true);
        await SetAsync(adopter, kept, true);

        await ChangePetAsync(removed, p => p.TryRemove("Test"));
        Assert.Equal(1, await CountAsync(adopter));
        Assert.Equal(["Kept"], (await ListAsync(adopter)).Results.Items.Select(i => i.Pet.Name));
        Assert.Equal(SaveStatus.NotFound, (await SetAsync(adopter, removed, true)).Status);

        await ChangePetAsync(removed, p => p.TryRestore());
        Assert.Equal(2, await CountAsync(adopter));

        await ChangePetAsync(kept, p => p.Archive());
        Assert.Equal(1, await CountAsync(adopter));

        await SetSuspendedAsync(rescuer.Id, true);
        Assert.Equal(0, await CountAsync(adopter));
        await SetSuspendedAsync(rescuer.Id, false);
        Assert.Equal(1, await CountAsync(adopter));
    }

    [Fact]
    public async Task Deleting_a_listing_removes_its_saves()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await SetAsync(adopter, pet, true);

        await using var db = _database.CreateContext();
        db.Pets.Remove(await db.Pets.SingleAsync(p => p.Id == pet));
        await db.SaveChangesAsync();

        Assert.Equal(0, await db.SavedPets.IncludingRemovedPets().CountAsync());
    }

    // ---- Tags and notes

    [Fact]
    public async Task Tags_and_private_notes_are_saved_and_checked()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await SetAsync(adopter, pet, true);

        await using (var db = _database.CreateContext())
        {
            var service = Saved(db);
            Assert.Equal(SaveStatus.Updated, (await service.SetTagAsync(adopter, pet, SavedPetTag.TopChoice)).Status);
            Assert.Equal(SaveStatus.Updated, (await service.SetNoteAsync(adopter, pet, "  <b>Ask</b> about her diet  ")).Status);
            Assert.Equal(SaveStatus.Invalid, (await service.SetNoteAsync(adopter, pet, new string('x', 301))).Status);
            Assert.Equal(SaveStatus.Updated, (await service.SetTagAsync(adopter, pet, (SavedPetTag)42)).Status);
        }

        var saved = await SavedRowAsync(adopter, pet);
        Assert.Equal((SavedPetTag.None, "<b>Ask</b> about her diet"), (saved.Tag, saved.Note));

        await using var context = _database.CreateContext();
        Assert.Equal(SaveStatus.NotFound, (await Saved(context).SetNoteAsync((await _database.AddUserAsync(UserRole.Adopter)).Id, pet, "Hi")).Status);
    }

    // ---- Removing and Undo

    [Fact]
    public async Task Undo_restores_a_removed_save_with_its_tag_note_and_time()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await SetAsync(adopter, pet, true);
        var savedAt = _database.Clock.GetUtcNow();
        _database.Clock.Advance(TimeSpan.FromDays(3));
        await using (var db = _database.CreateContext())
        {
            await Saved(db).SetTagAsync(adopter, pet, SavedPetTag.Backup);
            await Saved(db).SetNoteAsync(adopter, pet, "Shy with dogs");
        }

        IReadOnlyList<SavedSnapshot> removed;
        await using (var db = _database.CreateContext())
        {
            removed = await Saved(db).RemoveAsync(adopter, [pet]);
        }

        Assert.Equal([new SavedSnapshot(pet, SavedPetTag.Backup, "Shy with dogs", savedAt)], removed);
        Assert.Equal(0, await CountAsync(adopter));

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(1, await Saved(db).RestoreAsync(adopter, removed));
            Assert.Equal(0, await Saved(db).RestoreAsync(adopter, removed)); // already back
        }

        var restored = await SavedRowAsync(adopter, pet);
        Assert.Equal((SavedPetTag.Backup, "Shy with dogs", savedAt), (restored.Tag, restored.Note, restored.SavedAt));
    }

    [Fact]
    public async Task Undo_keeps_the_saving_rules()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        var future = _database.Clock.GetUtcNow().AddDays(10);
        var other = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var owner = await _database.AddUserAsync(UserRole.Rescuer);
        var mine = await _database.AddPetAsync(owner);

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(1, await Saved(db).RestoreAsync(adopter, [new SavedSnapshot(pet, SavedPetTag.TopChoice, null, future)]));
            Assert.Equal(0, await Saved(db).RestoreAsync(adopter, [new SavedSnapshot(999, SavedPetTag.None, null, future)]));
            Assert.Equal(0, await Saved(db).RestoreAsync(owner.Id, [new SavedSnapshot(mine.Id, SavedPetTag.None, null, future)]));
            Assert.Equal(0, await Saved(db).RestoreAsync(other, [new SavedSnapshot(pet, SavedPetTag.None, new string('x', 301), future)]));
        }

        Assert.Equal(_database.Clock.GetUtcNow(), (await SavedRowAsync(adopter, pet)).SavedAt); // never in the future
    }

    [Fact]
    public async Task Bulk_remove_and_clear_adopted_affect_only_the_members_own_saves()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var other = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var (a, b, adopted) = ((await _database.AddPetAsync(rescuer, "A")).Id, (await _database.AddPetAsync(rescuer, "B")).Id, (await _database.AddPetAsync(rescuer, "C")).Id);
        foreach (var pet in new[] { a, b, adopted })
        {
            await SetAsync(adopter, pet, true);
            await SetAsync(other, pet, true);
        }

        await ChangePetAsync(adopted, p => p.MarkAdopted());

        await using var db = _database.CreateContext();
        Assert.Equal([adopted], (await Saved(db).ClearAdoptedAsync(adopter)).Select(s => s.PetId));
        Assert.Equal([a, b], (await Saved(db).RemoveAsync(adopter, [a, b, b])).Select(s => s.PetId).Order());
        Assert.Equal(0, await Saved(db).CountAsync(adopter));
        Assert.Equal(3, await Saved(db).CountAsync(other));
    }

    // ---- The Saved pets page

    [Fact]
    public async Task List_search_tags_available_only_and_sorting()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var kitten = (await _database.AddPetAsync(rescuer, "Kitten")).Id;
        var senior = (await _database.AddPetAsync(rescuer, "Senior")).Id;
        var adopted = (await _database.AddPetAsync(rescuer, "Adopted")).Id;
        await ChangePetAsync(kitten, p => p.AgeMonths = 2);
        await ChangePetAsync(senior, p => { p.AgeMonths = 120; p.Breed = "Puspin"; });
        foreach (var pet in new[] { adopted, kitten, senior })
        {
            await SetAsync(adopter, pet, true);
            _database.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        await ChangePetAsync(adopted, p => p.MarkAdopted());
        await using (var db = _database.CreateContext())
        {
            await Saved(db).SetNoteAsync(adopter, kitten, "Loves laps");
            await Saved(db).SetTagAsync(adopter, senior, SavedPetTag.TopChoice);
        }

        async Task<IEnumerable<string>> Names(SavedPetQuery query) => (await ListAsync(adopter, query)).Results.Items.Select(i => i.Pet.Name);

        Assert.Equal(["Senior", "Kitten", "Adopted"], await Names(new()));
        Assert.Equal(["Kitten", "Adopted", "Senior"], await Names(new(Sort: SavedSort.YoungestFirst))); // 2, 12 and 120 months
        Assert.Equal(["Senior", "Kitten", "Adopted"], await Names(new(Sort: SavedSort.AvailableFirst)));
        Assert.Equal(["Senior", "Kitten"], await Names(new(AvailableOnly: true)));
        Assert.Equal(["Senior"], await Names(new(Tag: SavedPetTag.TopChoice)));
        Assert.Equal(["Kitten"], await Names(new("laps")));
        Assert.Equal(["Senior"], await Names(new("Puspin")));
        Assert.Equal(3, (await Names(new("Quezon"))).Count());

        var page = await ListAsync(adopter);
        Assert.Equal(["Senior", "Kitten"], page.OpenPets.Select(p => p.Name));
        Assert.Equal(3, page.TotalSaved);

        await using var context = _database.CreateContext();
        var recent = await Saved(context).RecentAsync(adopter, 2);
        Assert.Equal(["Senior", "Kitten"], recent.Select(p => p.Name));
        Assert.NotNull(recent[0].Rescuer);
    }

    [Fact]
    public async Task Same_city_follows_the_members_profile()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await SetAsync(adopter, pet, true);
        var page = await ListAsync(adopter);
        Assert.False(page.HasProfileCity);
        Assert.False(page.Results.Items[0].SameCity);

        await using (var db = _database.CreateContext())
        {
            db.UserProfiles.Add(new UserProfile { UserId = adopter, Region = "NCR (National Capital Region)", Province = "Second District", CityOrMunicipality = "Quezon City" });
            await db.SaveChangesAsync();
        }

        page = await ListAsync(adopter);
        Assert.True(page.HasProfileCity);
        Assert.True(page.Results.Items[0].SameCity);
    }

    [Fact]
    public async Task Badges_show_the_members_own_application_first()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await SetAsync(adopter, pet, true);
        Assert.Null((await ListAsync(adopter)).Results.Items[0].MyApplication);

        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet, adopter, Samples.Application);
        }

        var item = (await ListAsync(adopter)).Results.Items[0];
        Assert.Equal(ApplicationStatus.Pending, item.MyApplication);
        Assert.Equal(("Application submitted", "bg-primary"), SavedPetDisplay.Badge(item.Pet, item.MyApplication));
        Assert.Equal(("Adopted by you", "bg-success"), SavedPetDisplay.Badge(item.Pet, ApplicationStatus.Approved));

        var adoptedPet = item.Pet;
        adoptedPet.MarkAdopted();
        Assert.Equal(("Already adopted", "bg-secondary"), SavedPetDisplay.Badge(adoptedPet, ApplicationStatus.Rejected));
        Assert.Equal(("Already adopted", "bg-secondary"), SavedPetDisplay.Badge(adoptedPet, null));
    }

    [Fact]
    public async Task Comparing_needs_two_or_three_of_the_members_own_saves()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var ids = new List<int>();
        foreach (var name in new[] { "A", "B", "C", "D" })
        {
            var pet = (await _database.AddPetAsync(rescuer, name)).Id;
            ids.Add(pet);
            await SetAsync(adopter, pet, true);
        }

        var notSaved = (await _database.AddPetAsync(rescuer, "E")).Id;
        await using var db = _database.CreateContext();
        var service = Saved(db);

        Assert.Equal(["C", "A"], (await service.CompareAsync(adopter, [ids[2], ids[0]]))!.Select(i => i.Pet.Name));
        Assert.Equal(3, (await service.CompareAsync(adopter, ids.Take(3).ToList()))!.Count);
        Assert.Null(await service.CompareAsync(adopter, [ids[0]]));
        Assert.Null(await service.CompareAsync(adopter, ids));
        Assert.Null(await service.CompareAsync(adopter, [ids[0], ids[0]]));
        Assert.Null(await service.CompareAsync(adopter, [ids[0], notSaved]));
        Assert.Null(await service.CompareAsync((await _database.AddUserAsync(UserRole.Adopter)).Id, [ids[0], ids[1]]));
    }

    [Fact]
    public async Task Browse_can_show_only_the_members_saved_pets()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer), "Other");
        await SetAsync(adopter, pet, true);

        await using var db = _database.CreateContext();
        var catalog = new PetCatalogService(db);
        Assert.Equal([pet], (await catalog.SearchAsync(new PetSearchCriteria { SavedOnly = true }, adopter)).Items.Select(p => p.Id));
        Assert.Equal(2, (await catalog.SearchAsync(new PetSearchCriteria { SavedOnly = true }, viewerId: null)).TotalCount);
        Assert.Equal(2, (await catalog.SearchAsync(new PetSearchCriteria(), adopter)).TotalCount);
    }

    // ---- Insights for rescuers

    [Fact]
    public async Task Save_counts_include_every_active_member_but_not_the_owner()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var cat = (await _database.AddPetAsync(rescuer, "Popular")).Id;
        var second = (await _database.AddPetAsync(rescuer, "Quiet")).Id;
        var dog = (await _database.AddPetAsync(rescuer, "Bantay")).Id;
        await ChangePetAsync(dog, p => p.Species = PetSpecies.Dog);
        var (a, b) = ((await _database.AddUserAsync(UserRole.Adopter)).Id, (await _database.AddUserAsync(UserRole.Adopter)).Id);
        var otherRescuer = (await _database.AddUserAsync(UserRole.Rescuer)).Id;
        foreach (var user in new[] { a, b, otherRescuer })
        {
            await SetAsync(user, cat, true);
        }

        await SetAsync(a, second, true);
        await SetAsync(a, dog, true);
        await SetAsync(b, dog, true);
        await SetSuspendedAsync(b, true);

        await using var db = _database.CreateContext();

        // The service refuses an owner's save; a row that exists anyway is still never counted.
        db.SavedPets.Add(SavedPet.Create(rescuer.Id, cat, _database.Clock.GetUtcNow()));
        await db.SaveChangesAsync();

        var service = Saved(db);
        // cat: adopter a and the other rescuer (b is suspended); second: a; dog: a.
        Assert.Equal(new Dictionary<int, int> { [cat] = 2, [second] = 1, [dog] = 1 }, await service.SaveCountsAsync([cat, second, dog]));

        await SetSuspendedAsync(b, false);
        var insights = await service.RescuerInsightsAsync(rescuer.Id);
        Assert.Equal(new RescuerSaveInsights(TotalSaves: 6, cat, "Popular", 3), insights); // every species: 3 + 1 + 2
        Assert.Equal(6, await service.PublicSavesForRescuerAsync(rescuer.Id));
        Assert.Equal(new RescuerSaveInsights(0, null, null, 0), await service.RescuerInsightsAsync(otherRescuer));
    }

    // ---- Wording

    [Theory]
    [InlineData(0, "Saved today")]
    [InlineData(1, "Saved yesterday")]
    [InlineData(5, "Saved 5 days ago")]
    [InlineData(45, "Saved 1 month ago")]
    [InlineData(100, "Saved 3 months ago")]
    [InlineData(400, "Saved 1 year ago")]
    [InlineData(800, "Saved 2 years ago")]
    public void Saved_ago(int days, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
        Assert.Equal(expected, SavedPetDisplay.SavedAgo(now.AddDays(-days).AddHours(-1), now));
    }

    [Fact]
    public async Task Summary_text_lists_open_pets_with_links()
    {
        var (adopter, pet) = await AdopterAndPetAsync();
        await SetAsync(adopter, pet, true);
        var page = await ListAsync(adopter);

        var text = SavedPetDisplay.SummaryText(page.OpenPets, "https://site.example/");

        Assert.StartsWith("My saved pets open for adoption (1):", text);
        Assert.Contains("1. Mingming - Cat · 1 year old, Female, Quezon City, Second District", text);
        Assert.Contains($"https://site.example/Pets/Details/{pet}", text);
        Assert.Equal("None of my saved pets is open for adoption right now.", SavedPetDisplay.SummaryText([], "https://site.example"));
        Assert.Equal("Not yet spayed/neutered • Vaccinations: unknown • Vaccinated", SavedPetDisplay.Summary(page.OpenPets[0]));
    }

    // ---- Helpers

    private SavedPetService Saved(ApplicationDbContext db) => new(db, _database.Clock);

    private async Task<(string Adopter, int PetId)> AdopterAndPetAsync()
    {
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var pet = await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer));
        return (adopter, pet.Id);
    }

    private async Task<SaveResult> SetAsync(string userId, int petId, bool save)
    {
        await using var db = _database.CreateContext();
        return await Saved(db).SetAsync(userId, petId, save);
    }

    private async Task<int> CountAsync(string userId)
    {
        await using var db = _database.CreateContext();
        return await Saved(db).CountAsync(userId);
    }

    private async Task<SavedPetsPage> ListAsync(string userId, SavedPetQuery? query = null)
    {
        await using var db = _database.CreateContext();
        return await Saved(db).ListAsync(userId, query ?? new SavedPetQuery());
    }

    private async Task<SavedPet> SavedRowAsync(string userId, int petId)
    {
        await using var db = _database.CreateContext();
        return await db.SavedPets.AsNoTracking().SingleAsync(s => s.UserId == userId && s.PetId == petId);
    }

    private async Task ChangePetAsync(int petId, Action<Pet> change)
    {
        await using var db = _database.CreateContext();
        var pet = await db.Pets.IncludingRemovedPets().SingleAsync(p => p.Id == petId);
        change(pet);
        await db.SaveChangesAsync();
    }

    private async Task SetSuspendedAsync(string userId, bool suspended)
    {
        await using var db = _database.CreateContext();
        var user = await db.Users.SingleAsync(u => u.Id == userId);
        if (suspended)
        {
            user.TrySuspend("Test");
        }
        else
        {
            user.TryReinstate();
        }

        await db.SaveChangesAsync();
    }

    public void Dispose() => _database.Dispose();
}
