using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.SavedPets;

namespace StrayPetsAdoption.Tests;

/// <summary>Saved Browse search alerts and automatic email triggers when matching pets are listed.</summary>
public class SavedSearchAlertTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Create_enforces_filters_location_duplicates_limit_and_owner_rules()
    {
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var other = await _database.AddUserAsync(UserRole.Adopter);

        await using var db = _database.CreateContext();
        var service = Alerts(db);

        Assert.Equal(SavedAlertCreateStatus.NotAllowed, (await service.CreateAsync(_database.Admin.Id, new PetSearchCriteria { Species = PetSpecies.Cat })).Status);
        Assert.Equal(SavedAlertCreateStatus.NoFilters, (await service.CreateAsync(adopter.Id, new PetSearchCriteria())).Status);
        Assert.Equal(SavedAlertCreateStatus.InvalidLocation, (await service.CreateAsync(adopter.Id, new PetSearchCriteria
        {
            Region = "CALABARZON",
            Province = "Laguna",
            CityOrMunicipality = "Dasmariñas",
        })).Status);

        var criteria = new PetSearchCriteria
        {
            Species = PetSpecies.Cat,
            Region = "calabarzon",
            Province = "cavite",
            Traits = [PersonalityTraits.Playful, PersonalityTraits.Calm],
        };
        var first = await service.CreateAsync(adopter.Id, criteria);
        Assert.Equal(SavedAlertCreateStatus.Created, first.Status);
        Assert.NotNull(first.Alert);
        Assert.True(await service.SetActiveAsync(adopter.Id, first.Alert!.Id, false));

        // Duplicate resumes the existing paused alert instead of counting twice.
        var dup = await service.CreateAsync(adopter.Id, criteria);
        Assert.Equal(SavedAlertCreateStatus.Duplicate, dup.Status);
        Assert.True(dup.Alert!.IsActive);

        // Other member cannot toggle or delete the alert.
        Assert.False(await service.SetActiveAsync(other.Id, first.Alert.Id, false));
        Assert.False(await service.DeleteAsync(other.Id, first.Alert.Id));

        for (var i = 1; i < SavedSearchAlert.MaxPerUser; i++)
        {
            var added = await service.CreateAsync(adopter.Id, new PetSearchCriteria { Search = $"tag-{i}" });
            Assert.Equal(SavedAlertCreateStatus.Created, added.Status);
        }

        Assert.Equal(SavedAlertCreateStatus.LimitReached,
            (await service.CreateAsync(adopter.Id, new PetSearchCriteria { Search = "overflow" })).Status);
    }

    [Fact]
    public async Task Creating_matching_pet_notifies_active_matching_subscribers_once_and_skips_owner_paused_and_suspended()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var subscriber = await _database.AddUserAsync(UserRole.Adopter);
        var suspended = await _database.AddUserAsync(UserRole.Adopter, suspended: true);

        await using (var setupDb = _database.CreateContext())
        {
            var alerts = Alerts(setupDb);
            // Two overlapping alerts for subscriber: should produce ONE email per newly listed pet.
            await alerts.CreateAsync(subscriber.Id, new PetSearchCriteria
            {
                Species = PetSpecies.Cat,
                Traits = [PersonalityTraits.Playful],
                Region = "Region IV-A (CALABARZON)",
                Province = "Cavite",
            });
            await alerts.CreateAsync(subscriber.Id, new PetSearchCriteria { Search = "pusa" });

            // Rescuer's own alert should NOT fire for their own listing.
            await alerts.CreateAsync(rescuer.Id, new PetSearchCriteria { Species = PetSpecies.Cat });

            // Paused alert should NOT fire.
            var paused = await alerts.CreateAsync(subscriber.Id, new PetSearchCriteria { Species = PetSpecies.Dog });
            await alerts.SetActiveAsync(subscriber.Id, paused.Alert!.Id, false);

            // Suspended account alert should NOT fire.
            setupDb.SavedSearchAlerts.Add(SavedSearchAlert.FromCriteria(suspended.Id, new PetSearchCriteria { Species = PetSpecies.Cat }, _database.Clock.GetUtcNow()));
            await setupDb.SaveChangesAsync();
        }

        int petId;
        await using (var createDb = _database.CreateContext())
        {
            var pets = new PetManagementService(
                createDb,
                new StubPhotos(),
                TestDatabase.Addresses,
                _database.Notifier);

            var details = new PetDetails(
                "Tala",
                PetSpecies.Cat,
                "Puspin",
                6,
                PetSex.Female,
                PetSize.Small,
                "Vaccinated",
                "Playful indoor rescue",
                "City of Imus, Cavite")
            {
                Region = "Region IV-A (CALABARZON)",
                Province = "Cavite",
                CityOrMunicipality = "City of Imus",
                PersonalityTraits = PersonalityTraits.Playful | PersonalityTraits.Calm,
                IsSpayedNeutered = true,
                VaccinationStatus = VaccinationStatus.UpToDate,
                FivFelvStatus = FivFelvStatus.Negative,
            };

            var saved = await pets.CreateAsync(rescuer.Id, details, [new FakeFile(fileName: "cat.jpg")]);
            Assert.NotNull(saved.PetId);
            petId = saved.PetId!.Value;

            // Pending listings are not public yet, so alerts must not fire before admin approval.
            Assert.Empty(_database.Notifier.SavedSearchMatches);
        }

        await using (var approveDb = _database.CreateContext())
        {
            var moderation = new Web.Services.Moderation.ListingModerationService(
                approveDb,
                new NoPhotoStorage(),
                TestDatabase.Addresses,
                _database.Notifier,
                _database.Clock,
                Alerts(approveDb));
            Assert.Equal(Web.Services.Moderation.ModerationResult.Success,
                await moderation.ApproveAsync(petId, _database.Admin.Id));

            var match = Assert.Single(_database.Notifier.SavedSearchMatches);
            Assert.Equal((petId, subscriber.Id), (match.PetId, match.UserId));
        }

        await using var checkDb = _database.CreateContext();
        var subscriberAlerts = await Alerts(checkDb).ListAsync(subscriber.Id);
        Assert.Equal(2, subscriberAlerts.Count(a => a.LastNotifiedAt is not null));
    }

    private SavedSearchAlertService Alerts(ApplicationDbContext db) =>
        new(db, TestDatabase.Addresses, _database.Notifier, _database.Clock);

    public void Dispose() => _database.Dispose();

    private sealed class StubPhotos : Web.Services.Photos.IPhotoStorage
    {
        public Task<Web.Services.Photos.PhotoSaveResult> SaveAsync(IFormFile file, Web.Services.Photos.PhotoCategory category) =>
            Task.FromResult(Web.Services.Photos.PhotoSaveResult.Saved($"/uploads/pets/{Guid.NewGuid():N}.jpg"));

        public void Delete(string? url)
        {
        }

        public string? PrivateFilePath(string? url) => null;
    }
}
