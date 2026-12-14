using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Listing a pet with several photos at once, and adding several to a listing later.</summary>
public class MultiPhotoListingTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly RecordingPhotoStorage _storage = new();

    [Fact]
    public async Task All_photos_are_saved_and_the_chosen_cover_becomes_the_main_photo()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);

        var result = await CreateAsync(rescuer.Id, [Photo("a.jpg"), Photo("b.jpg"), Photo("c.jpg")], primaryIndex: 1);

        var pet = await WithPhotosAsync(result.PetId!.Value);
        var gallery = pet.PhotosInGalleryOrder().Select(p => p.PhotoUrl).ToList();
        Assert.Equal(["/uploads/pets/b.jpg", "/uploads/pets/a.jpg", "/uploads/pets/c.jpg"], gallery);
        Assert.Equal("/uploads/pets/b.jpg", pet.PhotoUrl);
    }

    [Fact]
    public async Task One_refused_photo_saves_nothing_and_names_the_file()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);

        var result = await CreateAsync(rescuer.Id, [Photo("a.jpg"), Photo("notes.pdf"), Photo("c.jpg")]);

        Assert.Null(result.PetId);
        Assert.StartsWith("notes.pdf:", result.PhotoError);
        Assert.Equal(["/uploads/pets/a.jpg"], _storage.Deleted); // the one already stored is cleaned up
        await using var db = _database.CreateContext();
        Assert.Empty(db.Pets);
    }

    [Theory]
    [InlineData(0, "Choose at least one photo.")]
    [InlineData(Pet.MaxPhotos + 1, "Choose up to 8 photos.")]
    public async Task A_listing_needs_one_to_eight_photos(int count, string error)
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);

        var result = await CreateAsync(rescuer.Id, Enumerable.Range(0, count).Select(i => Photo($"{i}.jpg")).ToList());

        Assert.Equal(error, result.PhotoError);
        Assert.Empty(_storage.Saved);
    }

    [Fact]
    public async Task Photos_added_later_go_after_the_current_ones_up_to_the_limit()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer); // one photo

        Assert.True((await AddAsync(pet.Id, rescuer.Id, [Photo("x.jpg"), Photo("y.jpg")])).Succeeded);
        var tooMany = await AddAsync(pet.Id, rescuer.Id, Enumerable.Range(0, 6).Select(i => Photo($"more{i}.jpg")).ToList());

        var saved = await WithPhotosAsync(pet.Id);
        Assert.Equal(3, saved.Photos.Count);
        Assert.Equal(pet.PhotoUrl, saved.PhotoUrl); // the main photo stays
        Assert.False(tooMany.Succeeded);
        Assert.Contains("you can add 5 more", tooMany.Error);
    }

    [Fact]
    public async Task Only_the_owner_can_add_photos()
    {
        var owner = await _database.AddUserAsync(UserRole.Rescuer);
        var other = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(owner);

        Assert.True((await AddAsync(pet.Id, other.Id, [Photo("x.jpg")])).IsNotFound);
        Assert.Empty(_storage.Saved);
    }

    [Fact]
    public async Task Edit_saves_nothing_when_any_new_photo_is_refused()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, "OldName");
        var version = (await _database.GetPetAsync(pet.Id)).RowVersion;
        var updatedDetails = TestDatabase.DetailsOf(await _database.GetPetAsync(pet.Id), "NewName");

        await using (var db = _database.CreateContext())
        {
            var result = await new PetManagementService(db, _storage, TestDatabase.Addresses)
                .UpdateAsync(pet.Id, rescuer.Id, updatedDetails, version, fosterNeeded: true, [Photo("good.jpg"), Photo("bad.pdf")]);

            Assert.Null(result.PetId);
            Assert.StartsWith("bad.pdf:", result.PhotoError);
        }

        var unchanged = await WithPhotosAsync(pet.Id);
        Assert.Equal("OldName", unchanged.Name);
        Assert.False(unchanged.IsFosterNeeded);
        Assert.Single(unchanged.Photos);
        Assert.Equal(["/uploads/pets/good.jpg"], _storage.Deleted);
    }

    private async Task<PetSaveResult> CreateAsync(string rescuerId, IReadOnlyList<IFormFile> photos, int primaryIndex = 0)
    {
        var template = new Pet
        {
            RescuerId = rescuerId, Name = "Mingming", Species = PetSpecies.Cat, AgeMonths = 12, Sex = PetSex.Female, Size = PetSize.Small,
            HealthStatus = "Healthy", Story = "Friendly", Location = "x",
            Region = "Region IV-A (CALABARZON)", Province = "Cavite", CityOrMunicipality = "City of Imus",
        };
        await using var db = _database.CreateContext();
        return await new PetManagementService(db, _storage, TestDatabase.Addresses)
            .CreateAsync(rescuerId, TestDatabase.DetailsOf(template), photos, primaryIndex);
    }

    private async Task<PhotoChangeResult> AddAsync(int petId, string rescuerId, IReadOnlyList<IFormFile> photos)
    {
        await using var db = _database.CreateContext();
        return await new PetManagementService(db, _storage, TestDatabase.Addresses).AddPhotosAsync(petId, rescuerId, photos);
    }

    private async Task<Pet> WithPhotosAsync(int petId)
    {
        await using var db = _database.CreateContext();
        return await db.Pets.IncludingRemovedPets().AsNoTracking().Include(p => p.Photos).SingleAsync(p => p.Id == petId);
    }

    private static FakeFile Photo(string name) => new(fileName: name);

    public void Dispose() => _database.Dispose();

    /// <summary>Accepts .jpg files as /uploads/pets/{name} and refuses anything else, recording what happens.</summary>
    private sealed class RecordingPhotoStorage : IPhotoStorage
    {
        public List<string> Saved { get; } = [];

        public List<string> Deleted { get; } = [];

        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
        {
            if (!file.FileName.EndsWith(".jpg", StringComparison.Ordinal))
            {
                return Task.FromResult(PhotoSaveResult.Invalid("Use a JPEG, PNG or WebP photo."));
            }

            var url = $"/uploads/pets/{file.FileName}";
            Saved.Add(url);
            return Task.FromResult(PhotoSaveResult.Saved(url));
        }

        public void Delete(string? url)
        {
            if (url is not null)
            {
                Deleted.Add(url);
            }
        }

        public string? PrivateFilePath(string? url) => null;
    }
}
