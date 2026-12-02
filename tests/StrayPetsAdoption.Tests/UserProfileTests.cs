using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Tests;

/// <summary>Editing a profile, link rules, avatars and who has a public page.</summary>
public class UserProfileTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly RecordingPhotoStorage _photos = new();

    private static ProfileDetails Details(
        string? bio = "Loves cats", string? city = "Dasmariñas", string? serviceArea = "Cavite",
        string? facebook = null, string? instagram = null, string? tiktok = null, string? website = null) =>
        new(bio, serviceArea, facebook, instagram, tiktok, website)
        {
            Address = string.IsNullOrWhiteSpace(city)
                ? new(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty)
                : new("CALABARZON", "Cavite", city, string.Empty, string.Empty, string.Empty),
        };

    [Fact]
    public async Task Member_saves_and_changes_their_own_profile()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);

        Assert.True((await UpdateAsync(rescuer.Id, Details(facebook: "https://www.facebook.com/catrescue"))).Succeeded);
        Assert.True((await UpdateAsync(rescuer.Id, Details(bio: "  Updated  ", city: " "))).Succeeded);

        await using var db = _database.CreateContext();
        var profile = await db.UserProfiles.AsNoTracking().SingleAsync(p => p.UserId == rescuer.Id);
        Assert.Equal("Updated", profile.Bio);
        Assert.Null(profile.CityOrMunicipality);
        Assert.Equal("Cavite", profile.ServiceArea);
        Assert.Null(profile.FacebookUrl);
    }

    [Fact]
    public async Task Service_area_is_kept_only_for_rescuers_and_shelters()
    {
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var shelter = await _database.AddUserAsync(UserRole.Shelter);

        await UpdateAsync(adopter.Id, Details());
        await UpdateAsync(shelter.Id, Details());

        await using var db = _database.CreateContext();
        Assert.Null((await db.UserProfiles.SingleAsync(p => p.UserId == adopter.Id)).ServiceArea);
        Assert.Equal("Cavite", (await db.UserProfiles.SingleAsync(p => p.UserId == shelter.Id)).ServiceArea);
    }

    [Theory]
    [InlineData("https://www.facebook.com/page", null, null, null, true)]
    [InlineData("https://fb.com/page", null, null, null, true)]
    [InlineData(null, "https://instagram.com/cats", "https://www.tiktok.com/@cats", "https://example.org/about", true)]
    [InlineData("http://www.facebook.com/page", null, null, null, false)]
    [InlineData("javascript:alert(1)", null, null, null, false)]
    [InlineData("https://facebook.com.example.net/page", null, null, null, false)]
    [InlineData("https://facebook.com@example.net/page", null, null, null, false)]
    [InlineData("https://www.facebook.com/a b", null, null, null, false)]
    [InlineData(null, "https://www.facebook.com/cats", null, null, false)]
    [InlineData(null, null, null, "https://localhost/x", false)]
    [InlineData(null, null, null, "https://127.0.0.1/x", false)]
    [InlineData(null, null, null, "ftp://example.org", false)]
    public async Task Links_must_be_https_on_the_right_site(string? facebook, string? instagram, string? tiktok, string? website, bool valid)
    {
        var member = await _database.AddUserAsync(UserRole.Adopter);
        var details = Details(facebook: facebook, instagram: instagram, tiktok: tiktok, website: website);

        // The service checks again, whatever the form did.
        Assert.Equal(valid, (await UpdateAsync(member.Id, details)).Succeeded);

        var model = new ProfileEditViewModel { FacebookUrl = facebook, InstagramUrl = instagram, TikTokUrl = tiktok, WebsiteUrl = website };
        Assert.Equal(valid, Validator.TryValidateObject(model, new ValidationContext(model), [], validateAllProperties: true));
    }

    [Fact]
    public async Task A_new_avatar_replaces_and_deletes_the_old_one()
    {
        var member = await _database.AddUserAsync(UserRole.Adopter);

        await UpdateAsync(member.Id, Details(), new FakeFile(fileName: "a.png"));
        var first = await AvatarOfAsync(member.Id);
        await UpdateAsync(member.Id, Details(), new FakeFile(fileName: "b.png"));
        var second = await AvatarOfAsync(member.Id);

        Assert.All(_photos.Saved, s => Assert.Equal(PhotoCategory.Avatars, s.Category));
        Assert.NotEqual(first, second);
        Assert.Equal([first], _photos.Deleted);

        await UpdateAsync(member.Id, Details(), removeAvatar: true);
        Assert.Null(await AvatarOfAsync(member.Id));
        Assert.Equal([first, second], _photos.Deleted);
    }

    [Fact]
    public async Task A_rejected_avatar_changes_nothing()
    {
        var member = await _database.AddUserAsync(UserRole.Adopter);
        await UpdateAsync(member.Id, Details(bio: "Before"));
        _photos.Reject = true;

        var result = await UpdateAsync(member.Id, Details(bio: "After"), new FakeFile(fileName: "a.png"));

        Assert.Equal(RecordingPhotoStorage.RejectionMessage, result.Error);
        await using var db = _database.CreateContext();
        Assert.Equal("Before", (await db.UserProfiles.SingleAsync(p => p.UserId == member.Id)).Bio);
    }

    [Fact]
    public async Task Public_page_shows_profile_details_but_never_contact_details()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await UpdateAsync(rescuer.Id, Details(website: "https://example.org"));

        await using var db = _database.CreateContext();
        var profile = await new UserProfileService(db, _photos, TestDatabase.Addresses).FindPublicAsync(rescuer.Id);

        Assert.NotNull(profile);
        Assert.Equal(UserRole.Rescuer, profile.Role);
        Assert.Equal("Loves cats", profile.Bio);
        Assert.Equal("https://example.org/", profile.WebsiteUrl);
        Assert.Equal("Verified Rescuer", profile.VerifiedBadge);
        Assert.DoesNotContain(typeof(PublicProfile).GetProperties(), p => p.Name.Contains("Email") || p.Name.Contains("Phone"));
    }

    [Fact]
    public async Task Suspended_unconfirmed_admin_and_unknown_accounts_have_no_public_page()
    {
        var suspended = await _database.AddUserAsync(UserRole.Rescuer, suspended: true);
        var unconfirmed = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            await db.Users.Where(u => u.Id == unconfirmed.Id).ExecuteUpdateAsync(s => s.SetProperty(u => u.EmailConfirmed, false));
        }

        await using var context = _database.CreateContext();
        var service = new UserProfileService(context, _photos, TestDatabase.Addresses);
        Assert.Null(await service.FindPublicAsync(suspended.Id));
        Assert.Null(await service.FindPublicAsync(unconfirmed.Id));
        Assert.Null(await service.FindPublicAsync(_database.Admin.Id));
        Assert.Null(await service.FindPublicAsync("no-such-user"));
    }

    [Fact]
    public async Task Administrators_have_no_profile_to_edit()
    {
        Assert.Equal(ProfileSaveResult.NotFound, await UpdateAsync(_database.Admin.Id, Details()));
    }

    private async Task<ProfileSaveResult> UpdateAsync(string userId, ProfileDetails details, IFormFile? avatar = null, bool removeAvatar = false)
    {
        await using var db = _database.CreateContext();
        return await new UserProfileService(db, _photos, TestDatabase.Addresses).UpdateAsync(userId, details, avatar, removeAvatar);
    }

    private async Task<string?> AvatarOfAsync(string userId)
    {
        await using var db = _database.CreateContext();
        return await db.UserProfiles.Where(p => p.UserId == userId).Select(p => p.AvatarUrl).SingleAsync();
    }

    public void Dispose() => _database.Dispose();

    private sealed class RecordingPhotoStorage : IPhotoStorage
    {
        public const string RejectionMessage = "The photo must be a valid JPEG, PNG or WebP image.";

        public bool Reject { get; set; }

        public List<(string Url, PhotoCategory Category)> Saved { get; } = [];

        public List<string?> Deleted { get; } = [];

        public Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
        {
            if (Reject)
            {
                return Task.FromResult(PhotoSaveResult.Invalid(RejectionMessage));
            }

            var url = $"/uploads/{category.ToString().ToLowerInvariant()}/{Guid.NewGuid():N}.png";
            Saved.Add((url, category));
            return Task.FromResult(PhotoSaveResult.Saved(url));
        }

        public void Delete(string? url) => Deleted.Add(url);

        public string? PrivateFilePath(string? url) => null;
    }
}
