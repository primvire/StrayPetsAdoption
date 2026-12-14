using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Several photos per pet, exactly one primary, and Pet.PhotoUrl always showing the primary one.</summary>
public class PetPhotoTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly CountingPhotoStorage _files = new();

    [Fact]
    public void First_photo_is_primary_and_becomes_the_listing_photo()
    {
        var pet = NewPet();

        pet.AddPhoto("/uploads/pets/a.jpg");
        pet.AddPhoto("/uploads/pets/b.jpg", "  Sleeping  ");

        Assert.Equal("/uploads/pets/a.jpg", pet.PhotoUrl);
        Assert.Single(pet.Photos, p => p.IsPrimary);
        Assert.Equal([0, 1], pet.Photos.Select(p => p.DisplayOrder));
        Assert.Equal("Sleeping", pet.Photos.Last().Caption);
    }

    [Fact]
    public void A_pet_has_at_most_eight_photos()
    {
        var pet = NewPet();
        for (var i = 0; i < Pet.MaxPhotos; i++)
        {
            pet.AddPhoto($"/uploads/pets/{i}.jpg");
        }

        Assert.False(pet.CanAddPhoto);
        Assert.Throws<InvalidOperationException>(() => pet.AddPhoto("/uploads/pets/extra.jpg"));
    }

    [Fact]
    public async Task Choosing_a_new_primary_photo_updates_the_listing_photo()
    {
        var (rescuer, petId) = await PetWithPhotosAsync(3);
        var second = await PhotoIdAsync(petId, order: 1);

        Assert.True((await Owner().SetPrimaryPhotoAsync(petId, rescuer, second)).Succeeded);

        var pet = await LoadAsync(petId);
        Assert.Equal(second, Assert.Single(pet.Photos, p => p.IsPrimary).Id);
        Assert.Equal(pet.Photos.Single(p => p.Id == second).PhotoUrl, pet.PhotoUrl);
        Assert.Equal(second, pet.PhotosInGalleryOrder().First().Id);
    }

    [Fact]
    public async Task Deleting_the_primary_photo_promotes_the_next_one_and_deletes_the_file()
    {
        var (rescuer, petId) = await PetWithPhotosAsync(3);
        var primary = await PhotoIdAsync(petId, order: 0);
        var next = await PhotoIdAsync(petId, order: 1);
        var primaryUrl = (await LoadAsync(petId)).PhotoUrl;

        Assert.True((await Owner().RemovePhotoAsync(petId, rescuer, primary)).Succeeded);

        var pet = await LoadAsync(petId);
        Assert.Equal(2, pet.Photos.Count);
        Assert.Equal(next, Assert.Single(pet.Photos, p => p.IsPrimary).Id);
        Assert.Equal(pet.Photos.Single(p => p.Id == next).PhotoUrl, pet.PhotoUrl);
        Assert.Equal([primaryUrl], _files.Deleted);
    }

    [Fact]
    public async Task Owners_cannot_delete_the_last_photo()
    {
        var (rescuer, petId) = await PetWithPhotosAsync(1);

        var result = await Owner().RemovePhotoAsync(petId, rescuer, await PhotoIdAsync(petId, 0));

        Assert.False(result.Succeeded);
        Assert.Contains("at least one photo", result.Error);
        Assert.NotNull((await LoadAsync(petId)).PhotoUrl);
    }

    [Fact]
    public async Task Owners_add_photos_with_captions_up_to_the_limit()
    {
        var (rescuer, petId) = await PetWithPhotosAsync(Pet.MaxPhotos - 1);
        var owner = Owner();

        Assert.True((await owner.AddPhotoAsync(petId, rescuer, new FakeFile(fileName: "new.jpg"), "At the vet")).Succeeded);
        var full = await Owner().AddPhotoAsync(petId, rescuer, new FakeFile(fileName: "one-more.jpg"), null);

        Assert.Contains("at most 8 photos", full.Error);
        var pet = await LoadAsync(petId);
        Assert.Equal(Pet.MaxPhotos, pet.Photos.Count);
        Assert.Equal("At the vet", pet.Photos.MaxBy(p => p.DisplayOrder)!.Caption);
        Assert.All(_files.Saved, category => Assert.Equal(PhotoCategory.Pets, category));
    }

    [Fact]
    public async Task Other_rescuers_cannot_change_photos()
    {
        var (_, petId) = await PetWithPhotosAsync(2);
        var stranger = (await _database.AddUserAsync(UserRole.Rescuer)).Id;
        var owner = Owner();

        Assert.True((await owner.RemovePhotoAsync(petId, stranger, await PhotoIdAsync(petId, 1))).IsNotFound);
        Assert.True((await owner.SetPrimaryPhotoAsync(petId, stranger, await PhotoIdAsync(petId, 1))).IsNotFound);
        Assert.Equal(2, (await LoadAsync(petId)).Photos.Count);
    }

    [Fact]
    public async Task Administrators_can_delete_every_photo()
    {
        var (_, petId) = await PetWithPhotosAsync(2);
        var ids = (await LoadAsync(petId)).Photos.Select(p => p.Id).ToList();
        var version = (await LoadAsync(petId)).RowVersion;

        await using (var db = _database.CreateContext())
        {
            var edit = new ListingEdit(TestDatabase.DetailsOf(await LoadAsync(petId)), ModerationNote: null, ids, version);
            Assert.Equal(ModerationResult.Success, await new ListingModerationService(db, _files, TestDatabase.Addresses, _database.Notifier).EditAsync(petId, _database.Admin.Id, edit, "Personal details visible"));
        }

        var pet = await LoadAsync(petId);
        Assert.Empty(pet.Photos);
        Assert.Null(pet.PhotoUrl);
        Assert.Equal(2, _files.Deleted.Count);
    }

    private static Pet NewPet() => new()
    {
        Name = "Mingming", Species = PetSpecies.Cat, AgeMonths = 12, Sex = PetSex.Female, Size = PetSize.Small,
        HealthStatus = "Healthy", Story = "Found in Imus", Location = "Imus", RescuerId = "r",
    };

    private async Task<(string Rescuer, int PetId)> PetWithPhotosAsync(int count)
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        await using var db = _database.CreateContext();
        var tracked = await db.Pets.Include(p => p.Photos).SingleAsync(p => p.Id == pet.Id);
        for (var i = tracked.Photos.Count; i < count; i++)
        {
            tracked.AddPhoto($"/uploads/pets/{Guid.NewGuid():N}.jpg");
        }

        await db.SaveChangesAsync();
        return (rescuer.Id, pet.Id);
    }

    private async Task<int> PhotoIdAsync(int petId, int order)
    {
        await using var db = _database.CreateContext();
        return await db.Set<PetPhoto>().Where(p => p.PetId == petId && p.DisplayOrder == order).Select(p => p.Id).SingleAsync();
    }

    private async Task<Pet> LoadAsync(int petId)
    {
        await using var db = _database.CreateContext();
        return await db.Pets.IncludingRemovedPets().AsNoTracking().Include(p => p.Photos).SingleAsync(p => p.Id == petId);
    }

    /// <summary>A service on a fresh context, as each request gets.</summary>
    private PetManagementService Owner() => new(_database.CreateContext(), _files, TestDatabase.Addresses);

    public void Dispose() => _database.Dispose();

    private sealed class CountingPhotoStorage : IPhotoStorage
    {
        public List<PhotoCategory> Saved { get; } = [];

        public List<string?> Deleted { get; } = [];

        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
        {
            Saved.Add(category);
            return Task.FromResult(PhotoSaveResult.Saved($"/uploads/pets/{Guid.NewGuid():N}.jpg"));
        }

        public void Delete(string? url) => Deleted.Add(url);

        public string? PrivateFilePath(string? url) => null;
    }
}
