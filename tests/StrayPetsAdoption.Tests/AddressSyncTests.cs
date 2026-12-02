using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.ViewModels.Applications;

namespace StrayPetsAdoption.Tests;

/// <summary>The address on profiles, and how it moves between profiles and adoption applications.</summary>
public class AddressSyncTests : IDisposable
{
    private static readonly PhilippineAddress Empty = new("", "", "", "", "", "");

    private readonly TestDatabase _database = new();

    [Theory]
    [InlineData("calabarzon", "", "", "", "Region IV-A (CALABARZON)", null, null, null)]
    [InlineData("Region IV-A", "cavite", "imus", "", "Region IV-A (CALABARZON)", "Cavite", "City of Imus", null)]
    [InlineData("CALABARZON", "Cavite", "Dasmarinas", "burol i", "Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I")]
    public async Task Profile_address_may_stop_at_any_level_and_is_stored_with_official_spelling(
        string region, string province, string city, string barangay,
        string expectedRegion, string? expectedProvince, string? expectedCity, string? expectedBarangay)
    {
        var member = await _database.AddUserAsync(UserRole.Adopter);

        var result = await SaveProfileAsync(member.Id, new(region, province, city, barangay, "", ""));

        Assert.True(result.Succeeded, result.Error);
        var profile = await ProfileAsync(member.Id);
        Assert.Equal((expectedRegion, expectedProvince, expectedCity, expectedBarangay),
            (profile.Region, profile.Province, profile.CityOrMunicipality, profile.Barangay));
    }

    [Theory]
    [InlineData("CALABARZON", "Laguna", "Dasmariñas", "", "", "", "do not belong together")]
    [InlineData("CALABARZON", "", "Dasmariñas", "", "", "", "do not belong together")]
    [InlineData("CALABARZON", "Cavite", "Imus", "", "1 Main St", "", "Choose your barangay")]
    [InlineData("CALABARZON", "Cavite", "Imus", "Alapan I-A", "1 Main St", "41", "4-digit postal code")]
    public async Task Invalid_profile_addresses_are_refused(
        string region, string province, string city, string barangay, string street, string postal, string error)
    {
        var member = await _database.AddUserAsync(UserRole.Adopter);

        var result = await SaveProfileAsync(member.Id, new(region, province, city, barangay, street, postal));

        Assert.Contains(error, result.Error);
        await using var db = _database.CreateContext();
        Assert.False(await db.UserProfiles.AnyAsync());
    }

    [Fact]
    public async Task Public_profile_shows_only_city_and_province()
    {
        var member = await _database.AddUserAsync(UserRole.Rescuer);
        await SaveProfileAsync(member.Id, Samples.Address, contactNumber: "09171234567");

        await using var db = _database.CreateContext();
        var page = await new UserProfileService(db, new NoPhotoStorage(), TestDatabase.Addresses).FindPublicAsync(member.Id);

        Assert.Equal("City of Dasmariñas, Cavite", page!.Location);
        var shown = string.Join("|", typeof(PublicProfile).GetProperties().Select(p => p.GetValue(page)?.ToString()));
        Assert.DoesNotContain("Burol", shown);
        Assert.DoesNotContain("Mabini", shown);
        Assert.DoesNotContain("4114", shown);
        Assert.DoesNotContain("0917", shown);
    }

    [Fact]
    public async Task Application_form_prefers_the_profile_and_never_mixes_addresses()
    {
        var (petId, adopterId) = await SetUpAsync();
        await ApplyAsync(petId, adopterId, Samples.Application);

        // A profile address that stops at the city still replaces the last application's address as a whole.
        await SaveProfileAsync(adopterId, new("CALABARZON", "Cavite", "Imus", "", "", ""), contactNumber: "0918 765 4321");

        var model = await PrefilledFormAsync(adopterId);
        Assert.Equal(
            ("0918 765 4321", "Region IV-A (CALABARZON)", "Cavite", "City of Imus", "", "", "", false),
            (model.ContactNumber, model.Region, model.Province, model.CityOrMunicipality, model.Barangay, model.StreetAddress, model.PostalCode, model.SaveToProfile));
    }

    [Fact]
    public async Task Empty_profile_falls_back_to_the_last_application_and_offers_to_save()
    {
        var (petId, adopterId) = await SetUpAsync();
        var model = await PrefilledFormAsync(adopterId);
        Assert.True(model.SaveToProfile);
        Assert.Equal("", model.Region);

        await ApplyAsync(petId, adopterId, Samples.Application);
        model = await PrefilledFormAsync(adopterId);

        Assert.Equal(("09171234567", "City of Dasmariñas", "Burol I", true), (model.ContactNumber, model.CityOrMunicipality, model.Barangay, model.SaveToProfile));
    }

    [Fact]
    public async Task Ticked_box_saves_the_address_and_contact_number_to_an_empty_profile()
    {
        var (petId, adopterId) = await SetUpAsync();

        await ApplyAsync(petId, adopterId, Samples.Application with { SaveToProfile = true });

        var profile = await ProfileAsync(adopterId);
        Assert.Equal(
            ("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "Burol I", "Blk 1 Lot 2, Mabini St.", "4114", "09171234567"),
            (profile.Region, profile.Province, profile.CityOrMunicipality, profile.Barangay, profile.StreetAddress, profile.PostalCode, profile.ContactNumber));
    }

    [Fact]
    public async Task Ticked_box_replaces_the_address_but_keeps_the_profile_contact_number()
    {
        var (petId, adopterId) = await SetUpAsync();
        await SaveProfileAsync(adopterId, new("CALABARZON", "Cavite", "Imus", "", "", ""), contactNumber: "0918 765 4321");

        await ApplyAsync(petId, adopterId, Samples.Application with { SaveToProfile = true });

        var profile = await ProfileAsync(adopterId);
        Assert.Equal(("City of Dasmariñas", "Burol I", "0918 765 4321"), (profile.CityOrMunicipality, profile.Barangay, profile.ContactNumber));
    }

    [Fact]
    public async Task Unticked_box_leaves_the_profile_alone()
    {
        var (petId, adopterId) = await SetUpAsync();
        var other = await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer), "Second");
        await SaveProfileAsync(adopterId, new("CALABARZON", "Cavite", "Imus", "", "", ""));

        await ApplyAsync(petId, adopterId, Samples.Application with { SaveToProfile = false });

        Assert.Equal("City of Imus", (await ProfileAsync(adopterId)).CityOrMunicipality);

        // Unticked with an empty profile: the adopter's choice is respected, and nothing is created.
        var fresh = await _database.AddUserAsync(UserRole.Adopter);
        await ApplyAsync(other.Id, fresh.Id, Samples.Application with { SaveToProfile = false });
        await using var db = _database.CreateContext();
        Assert.False(await db.UserProfiles.AnyAsync(p => p.UserId == fresh.Id));
    }

    [Fact]
    public async Task A_refused_application_saves_nothing_to_the_profile()
    {
        var (petId, adopterId) = await SetUpAsync();
        var wrong = Samples.Application with { Address = Samples.Address with { Province = "Laguna" }, SaveToProfile = true };

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplyResult.InvalidAddress, await _database.Applications(db).ApplyAsync(petId, adopterId, wrong));
        }

        await using var context = _database.CreateContext();
        Assert.False(await context.UserProfiles.AnyAsync());
    }

    private async Task<ProfileSaveResult> SaveProfileAsync(string userId, PhilippineAddress address, string? contactNumber = null)
    {
        await using var db = _database.CreateContext();
        var details = new ProfileDetails(Bio: null, ServiceArea: null, null, null, null, null) { Address = address, ContactNumber = contactNumber };
        return await new UserProfileService(db, new NoPhotoStorage(), TestDatabase.Addresses).UpdateAsync(userId, details, avatar: null, removeAvatar: false);
    }

    private async Task<UserProfile> ProfileAsync(string userId)
    {
        await using var db = _database.CreateContext();
        return await db.UserProfiles.AsNoTracking().SingleAsync(p => p.UserId == userId);
    }

    private async Task<ApplicationFormViewModel> PrefilledFormAsync(string adopterId)
    {
        await using var db = _database.CreateContext();
        var model = new ApplicationFormViewModel();
        model.Prefill(await _database.Applications(db).GetPrefillAsync(adopterId));
        return model;
    }

    private async Task ApplyAsync(int petId, string adopterId, ApplicationDetails details)
    {
        await using var db = _database.CreateContext();
        Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(petId, adopterId, details));
    }

    private async Task<(int PetId, string AdopterId)> SetUpAsync()
    {
        var pet = await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer));
        return (pet.Id, (await _database.AddUserAsync(UserRole.Adopter)).Id);
    }

    public void Dispose() => _database.Dispose();
}
