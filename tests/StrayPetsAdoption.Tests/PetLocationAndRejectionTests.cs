using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Pet locations from the PSGC lists, photo captions, and the email to rejected applicants.</summary>
public class PetLocationAndRejectionTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Pet_location_is_stored_with_official_names_and_a_browsable_description()
    {
        var (rescuer, pet) = await ListedPetAsync();

        var result = await UpdateAsync(rescuer, pet, Located(pet, "calabarzon", "cavite", "dasmarinas"));

        Assert.Equal(pet.Id, result.PetId);
        var saved = await _database.GetPetAsync(pet.Id);
        Assert.Equal(("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "City of Dasmariñas, Cavite"),
            (saved.Region, saved.Province, saved.CityOrMunicipality, saved.Location));

        await using var db = _database.CreateContext();
        var criteria = new PetSearchCriteria { Region = "calabarzon", Province = "cavite", CityOrMunicipality = "dasmarinas" };
        Assert.True(criteria.NormalizeLocation(TestDatabase.Addresses));
        var found = await new PetCatalogService(db).SearchAsync(criteria);
        Assert.Single(found.Items);
    }

    [Theory]
    [InlineData("CALABARZON", "Laguna", "Dasmariñas")]
    [InlineData("CALABARZON", "Cavite", "")]
    [InlineData("", "", "")]
    public async Task Incomplete_or_mismatched_locations_are_refused(string region, string province, string city)
    {
        var (rescuer, pet) = await ListedPetAsync();

        var result = await UpdateAsync(rescuer, pet, Located(pet, region, province, city));

        Assert.True(result.IsInvalidLocation);
        Assert.Equal("Quezon City", (await _database.GetPetAsync(pet.Id)).CityOrMunicipality);
    }

    [Fact]
    public async Task Admin_edits_check_the_location_too()
    {
        var (_, pet) = await ListedPetAsync();
        var version = (await _database.GetPetAsync(pet.Id)).RowVersion;

        await using var db = _database.CreateContext();
        var edit = new ListingEdit(Located(pet, "CALABARZON", "Laguna", "Dasmariñas"), ModerationNote: null, RemovePhotoIds: [], version);
        var result = await new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier).EditAsync(pet.Id, _database.Admin.Id, edit, "Fix location");

        Assert.Equal(ModerationResult.InvalidLocation, result);
    }

    [Fact]
    public async Task New_listing_form_starts_with_the_rescuer_profile_location()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await using (var db = _database.CreateContext())
        {
            db.UserProfiles.Add(new UserProfile { UserId = rescuer.Id, Region = "Region IV-A (CALABARZON)", Province = "Cavite", CityOrMunicipality = "City of Imus", Barangay = "Alapan I-A" });
            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        var owner = new PetManagementService(context, new NoPhotoStorage(), TestDatabase.Addresses);
        Assert.Equal(("Region IV-A (CALABARZON)", "Cavite", "City of Imus"), await owner.GetDefaultLocationAsync(rescuer.Id));
        Assert.Equal((null, null, null), await owner.GetDefaultLocationAsync(_database.Admin.Id));
    }

    [Fact]
    public void Form_builds_the_location_from_the_three_fields()
    {
        var form = new PetFormViewModel
        {
            Name = "Mingming", Species = PetSpecies.Cat, AgeMonths = 12, Sex = PetSex.Female, Size = PetSize.Small,
            HealthStatus = "Healthy", Story = "Story", Region = " CALABARZON ", Province = "Cavite ", CityOrMunicipality = " Imus",
        };

        var details = form.ToDetails();

        Assert.Equal(("CALABARZON", "Cavite", "Imus", "Imus, Cavite"), (details.Region, details.Province, details.CityOrMunicipality, details.Location));
    }

    [Fact]
    public async Task Owners_change_photo_captions()
    {
        var (rescuer, pet) = await ListedPetAsync();
        var photoId = (await PhotosAsync(pet.Id)).Single().Id;

        await using (var db = _database.CreateContext())
        {
            var owner = new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses);
            Assert.True((await owner.SetPhotoCaptionAsync(pet.Id, rescuer, photoId, "  First day home  ")).Succeeded);
        }

        Assert.Equal("First day home", (await PhotosAsync(pet.Id)).Single().Caption);

        await using (var db = _database.CreateContext())
        {
            var owner = new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses);
            await owner.SetPhotoCaptionAsync(pet.Id, rescuer, photoId, new string('x', 500));
            Assert.True((await owner.SetPhotoCaptionAsync(pet.Id, "someone-else", photoId, "Hacked")).IsNotFound);
        }

        Assert.Equal(PetPhoto.MaxCaptionLength, (await PhotosAsync(pet.Id)).Single().Caption!.Length);

        await using (var db = _database.CreateContext())
        {
            await new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses).SetPhotoCaptionAsync(pet.Id, rescuer, photoId, " ");
        }

        Assert.Null((await PhotosAsync(pet.Id)).Single().Caption);
    }

    [Fact]
    public async Task Rejecting_notifies_the_adopter_and_approving_notifies_every_closed_applicant()
    {
        var (rescuer, pet) = await ListedPetAsync();
        var a = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var b = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var c = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await using (var db = _database.CreateContext())
        {
            foreach (var adopter in new[] { a, b, c })
            {
                await _database.Applications(db).ApplyAsync(pet.Id, adopter, Samples.Application);
            }
        }

        var (idA, idB, idC) = (await _database.GetApplicationIdAsync(pet.Id, a), await _database.GetApplicationIdAsync(pet.Id, b), await _database.GetApplicationIdAsync(pet.Id, c));
        await using (var db = _database.CreateContext())
        {
            await _database.Reviews(db).RejectAsync(idA, rescuer);
            await _database.Reviews(db).ApproveAsync(idB, rescuer);
            Assert.Equal(ApplicationChangeResult.NotPending, await _database.Reviews(db).RejectAsync(idA, rescuer));
        }

        Assert.Equal([(idA, false), (idC, true)], _database.Notifier.Rejections);
        Assert.Equal([idB], _database.Notifier.Approvals);
    }

    [Theory]
    [InlineData(false, "has decided not to go ahead")]
    [InlineData(true, "has been adopted by another applicant")]
    public async Task Rejection_email_is_polite_and_encoded(bool adoptedByAnother, string wording)
    {
        var (rescuer, pet) = await ListedPetAsync("Mingming <i>");
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application);
        }

        var sender = new Capture();
        var notifier = new AdoptionNotifier(_database.CreateContext(), sender, Options.Create(new SiteOptions { BaseUrl = "https://site.example" }), NullLogger<AdoptionNotifier>.Instance);
        Assert.True(await notifier.RejectedAsync(await _database.GetApplicationIdAsync(pet.Id, adopter.Id), adoptedByAnother));

        var email = Assert.Single(sender.Sent);
        Assert.Equal(adopter.Email, email.To);
        Assert.Equal("Update on your application for Mingming <i>", email.Subject);
        Assert.Contains(wording, email.Body);
        Assert.Contains("Thank you for offering a home", email.Body);
        Assert.Contains("https://site.example/Pets", email.Body);
        Assert.Contains("Mingming &lt;i&gt;", email.HtmlBody);
        Assert.DoesNotContain("<i>", email.HtmlBody);
        Assert.DoesNotContain(rescuer, email.Body); // the rescuer's id never appears
    }

    private static PetDetails Located(Pet pet, string region, string province, string city) =>
        TestDatabase.DetailsOf(pet) with { Region = region, Province = province, CityOrMunicipality = city };

    private async Task<(string Rescuer, Pet Pet)> ListedPetAsync(string name = "Mingming")
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        return (rescuer.Id, await _database.AddPetAsync(rescuer, name));
    }

    private async Task<PetSaveResult> UpdateAsync(string rescuerId, Pet pet, PetDetails details)
    {
        var version = (await _database.GetPetAsync(pet.Id)).RowVersion;
        await using var db = _database.CreateContext();
        return await new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses).UpdateAsync(pet.Id, rescuerId, details, version);
    }

    private async Task<List<PetPhoto>> PhotosAsync(int petId)
    {
        await using var db = _database.CreateContext();
        return await db.Set<PetPhoto>().AsNoTracking().Where(p => p.PetId == petId).ToListAsync();
    }

    public void Dispose() => _database.Dispose();

    private sealed class Capture : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
