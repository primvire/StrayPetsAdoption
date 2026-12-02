using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>The cat profile fields, the Needs foster and Reunited statuses, and the new browse filters.</summary>
public class CatProfileTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Profile_fields_are_saved_and_fiv_felv_is_kept_for_cats_only()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var cat = await _database.AddPetAsync(rescuer);
        var dog = await _database.AddPetAsync(rescuer, "Bantay");

        await UpdateAsync(rescuer.Id, cat.Id, Rich(TestDatabase.DetailsOf(cat)));
        await UpdateAsync(rescuer.Id, dog.Id, Rich(TestDatabase.DetailsOf(dog) with { Species = PetSpecies.Dog }));

        var savedCat = await _database.GetPetAsync(cat.Id);
        Assert.Equal(PersonalityTraits.Playful | PersonalityTraits.LapCat, savedCat.PersonalityTraits);
        Assert.Equal(Compatibility.Yes, savedCat.GoodWithKids);
        Assert.Equal(Compatibility.No, savedCat.GoodWithDogs);
        Assert.True(savedCat.IsSpayedNeutered);
        Assert.Equal(VaccinationStatus.UpToDate, savedCat.VaccinationStatus);
        Assert.Equal(FivFelvStatus.Negative, savedCat.FivFelvStatus);
        Assert.Equal("Dewormed in May", savedCat.MedicalNotes);
        Assert.Equal(FivFelvStatus.NotTested, (await _database.GetPetAsync(dog.Id)).FivFelvStatus);
    }

    [Fact]
    public void Form_turns_ticked_traits_into_one_value_and_ignores_unknown_ones()
    {
        var form = new PetFormViewModel
        {
            Name = "Mingming", Species = PetSpecies.Cat, AgeMonths = 12, Sex = PetSex.Female, Size = PetSize.Small,
            HealthStatus = "Healthy", Story = "Story", Region = "CALABARZON", Province = "Cavite", CityOrMunicipality = "Imus",
            Traits = [PersonalityTraits.Shy, PersonalityTraits.Calm, (PersonalityTraits)4096],
            GoodWithCats = (Compatibility)42,
        };

        var details = form.ToDetails();

        Assert.Equal(PersonalityTraits.Shy | PersonalityTraits.Calm, details.PersonalityTraits);
        Assert.Equal(Compatibility.Unknown, details.GoodWithCats);
    }

    [Fact]
    public async Task Needs_foster_returns_after_applications_end()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);

        await UpdateAsync(rescuer.Id, pet.Id, TestDatabase.DetailsOf(pet), fosterNeeded: true);
        Assert.Equal(PetStatus.NeedsFoster, (await _database.GetPetAsync(pet.Id)).Status);

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application));
        }

        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet.Id)).Status);

        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).WithdrawAsync(await _database.GetApplicationIdAsync(pet.Id, adopter.Id), adopter.Id);
        }

        Assert.Equal(PetStatus.NeedsFoster, (await _database.GetPetAsync(pet.Id)).Status);

        await UpdateAsync(rescuer.Id, pet.Id, TestDatabase.DetailsOf(pet), fosterNeeded: false);
        Assert.Equal(PetStatus.Available, (await _database.GetPetAsync(pet.Id)).Status);
    }

    [Fact]
    public async Task Reunited_is_final_and_closes_applications()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var first = await _database.AddUserAsync(UserRole.Adopter);
        var second = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, first.Id, Samples.Application);
            var tracked = await db.Pets.SingleAsync(p => p.Id == pet.Id);
            Assert.True(tracked.TryMarkReunited());
            Assert.False(tracked.TryMarkReunited());
            tracked.SyncStatusWithApplications(hasPendingApplications: false);
            await db.SaveChangesAsync();
        }

        Assert.Equal(PetStatus.Reunited, (await _database.GetPetAsync(pet.Id)).Status);
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.PetReunited, await _database.Applications(db).ApplyAsync(pet.Id, second.Id, Samples.Application));
            Assert.Equal(ApplicationChangeResult.PetUnavailable,
                await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(pet.Id, first.Id), rescuer.Id));
        }
    }

    [Fact]
    public async Task Browse_filters_by_spayed_neutered_and_compatibility()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var friendly = await _database.AddPetAsync(rescuer, "Friendly");
        await _database.AddPetAsync(rescuer, "Unknown");
        await UpdateAsync(rescuer.Id, friendly.Id, Rich(TestDatabase.DetailsOf(friendly)));

        await using var db = _database.CreateContext();
        var catalog = new PetCatalogService(db);
        async Task<string[]> NamesAsync(PetSearchCriteria criteria) =>
            (await catalog.SearchAsync(criteria)).Items.Select(p => p.Name).ToArray();

        Assert.Equal(2, (await NamesAsync(new PetSearchCriteria())).Length);
        Assert.Equal(["Friendly"], await NamesAsync(new PetSearchCriteria { SpayedNeutered = true }));
        Assert.Equal(["Friendly"], await NamesAsync(new PetSearchCriteria { GoodWithKids = true, GoodWithCats = true }));
        Assert.Empty(await NamesAsync(new PetSearchCriteria { GoodWithDogs = true }));
        Assert.Equal("true", new PetSearchCriteria { GoodWithKids = true }.ToRouteValues(2)["GoodWithKids"]);
    }

    [Fact]
    public async Task Details_load_every_photo_in_gallery_order()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        await using (var db = _database.CreateContext())
        {
            var tracked = await db.Pets.Include(p => p.Photos).SingleAsync(p => p.Id == pet.Id);
            tracked.AddPhoto("/uploads/pets/second.jpg", "Second");
            await db.SaveChangesAsync();
            tracked.SetPrimaryPhoto(tracked.Photos.Single(p => p.Caption == "Second").Id);
            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        var details = await new PetCatalogService(context).FindAsync(pet.Id, viewerId: null);

        Assert.NotNull(details);
        Assert.Equal(["/uploads/pets/second.jpg", pet.PhotoUrl], details.PhotosInGalleryOrder().Select(p => p.PhotoUrl));
        Assert.Equal("/uploads/pets/second.jpg", details.PhotoUrl);
    }

    private static PetDetails Rich(PetDetails details) => details with
    {
        PersonalityTraits = PersonalityTraits.Playful | PersonalityTraits.LapCat,
        GoodWithKids = Compatibility.Yes,
        GoodWithCats = Compatibility.Yes,
        GoodWithDogs = Compatibility.No,
        IsSpayedNeutered = true,
        VaccinationStatus = VaccinationStatus.UpToDate,
        FivFelvStatus = FivFelvStatus.Negative,
        MedicalNotes = "Dewormed in May",
    };

    private async Task UpdateAsync(string rescuerId, int petId, PetDetails details, bool fosterNeeded = false)
    {
        var version = (await _database.GetPetAsync(petId)).RowVersion;
        await using var db = _database.CreateContext();
        var result = await new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses).UpdateAsync(petId, rescuerId, details, version, fosterNeeded);
        Assert.Equal(petId, result.PetId);
    }

    public void Dispose() => _database.Dispose();
}
