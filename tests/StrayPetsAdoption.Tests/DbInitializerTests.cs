using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;

namespace StrayPetsAdoption.Tests;

/// <summary>The Development demo data: what it creates, and that it never runs twice or on a used database.</summary>
public class DbInitializerTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly CheckingPhotoStorage _photos = new();
    private readonly ServiceProvider _services;

    public DbInitializerTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_database.Clock);
        services.AddScoped(_ => _database.CreateContext());
        services.AddSingleton<IPhotoStorage>(_photos);
        services.AddSingleton<IPhilippineAddressDirectory>(TestDatabase.Addresses);
        services.AddScoped<IPetManagementService, PetManagementService>();
        services.AddIdentity<ApplicationUser, IdentityRole>(o => o.Password.RequiredLength = 8).AddEntityFrameworkStores<ApplicationDbContext>();
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in AppRoles.All)
        {
            roles.CreateAsync(new IdentityRole(role)).GetAwaiter().GetResult();
        }
    }

    [Fact]
    public async Task Seeds_three_verified_members_five_puspin_listings_and_one_pending_application()
    {
        Assert.True(await SeedAsync());

        await using var db = _database.CreateContext();
        var members = await db.Users.Where(u => u.Role != null).OrderBy(u => u.Email).ToListAsync();
        Assert.Equal([DbInitializer.AdopterEmail, DbInitializer.RescuerEmail, DbInitializer.ShelterEmail], members.Select(u => u.Email));
        Assert.All(members, u => Assert.True(u.IsVerified && u.EmailConfirmed && u.TermsVersion == LegalTerms.CurrentVersion));
        Assert.Equal([UserRole.Adopter, UserRole.Rescuer, UserRole.Shelter], members.Select(u => u.Role!.Value));
        Assert.Equal("Pasig Paws Rescue Shelter", members[2].DisplayName);

        using (var scope = _services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            foreach (var member in members)
            {
                var user = await users.FindByEmailAsync(member.Email!);
                Assert.True(await users.CheckPasswordAsync(user!, DbInitializer.DevPassword));
                Assert.True(await users.IsInRoleAsync(user!, member.Role!.Value.ToString()));
            }
        }

        var pets = await db.Pets.Include(p => p.Photos).OrderBy(p => p.Id).ToListAsync();
        Assert.Equal(5, pets.Count);
        Assert.All(pets, p => Assert.Equal((PetSpecies.Cat, "Puspin"), (p.Species, p.Breed)));
        Assert.Equal(["City of Dasmariñas, Cavite", "Quezon City, Second District"], pets.Select(p => p.Location).Distinct());
        Assert.Contains(pets, p => p.Region == "Region IV-A (CALABARZON)");
        Assert.Contains(pets, p => p.Region == "NCR (National Capital Region)");
        Assert.Equal(
            [PetStatus.Available, PetStatus.NeedsFoster, PetStatus.Pending, PetStatus.Available, PetStatus.Available],
            pets.Select(p => p.Status));
        Assert.All(pets, p => Assert.StartsWith("/uploads/pets/", p.PhotoUrl));
        Assert.Equal(5, _photos.ValidJpegs); // each placeholder decoded as a real image

        // New listings need an administrator's approval; the demo ones are approved so there is something to browse.
        Assert.All(pets, p => Assert.Equal(ListingStatus.Approved, p.ListingStatus));
        Assert.Equal(5, await db.Pets.PubliclyVisible().CountAsync());
        Assert.Equal(
            [PetAgeGroup.Kitten, PetAgeGroup.Young, PetAgeGroup.Young, PetAgeGroup.Young, PetAgeGroup.Kitten],
            pets.Select(p => p.AgeGroup));

        var application = await db.AdoptionApplications.SingleAsync();
        Assert.Equal((ApplicationStatus.Pending, "Tisoy", members[0].Id), (application.Status, pets.Single(p => p.Id == application.PetId).Name, application.AdopterId));
    }

    [Fact]
    public async Task Running_it_again_changes_nothing()
    {
        Assert.True(await SeedAsync());
        var before = await CountsAsync();

        Assert.False(await SeedAsync());

        Assert.Equal(before, await CountsAsync());
        Assert.Equal(5, _photos.ValidJpegs);
    }

    [Fact]
    public async Task A_database_with_real_accounts_is_left_alone()
    {
        await _database.AddUserAsync(UserRole.Adopter);

        Assert.False(await SeedAsync());

        await using var db = _database.CreateContext();
        Assert.False(await db.Pets.AnyAsync());
        Assert.False(await db.Users.AnyAsync(u => u.Email == DbInitializer.AdopterEmail));
    }

    [Fact]
    public async Task Without_an_administrator_nothing_is_seeded()
    {
        await using (var db = _database.CreateContext())
        {
            var admin = await db.Users.SingleAsync();
            db.Users.Remove(admin);
            await db.SaveChangesAsync();
        }

        Assert.False(await SeedAsync());
        await using var context = _database.CreateContext();
        Assert.False(await context.Users.AnyAsync());
    }

    private async Task<bool> SeedAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await DbInitializer.SeedAsync(scope.ServiceProvider);
    }

    private async Task<(int Users, int Pets, int Applications, int Profiles)> CountsAsync()
    {
        await using var db = _database.CreateContext();
        return (await db.Users.CountAsync(), await db.Pets.CountAsync(), await db.AdoptionApplications.CountAsync(), await db.UserProfiles.CountAsync());
    }

    public void Dispose()
    {
        _services.Dispose();
        _database.Dispose();
    }

    /// <summary>Runs the real sanitizer on each upload, so a broken placeholder image would fail the test.</summary>
    private sealed class CheckingPhotoStorage : IPhotoStorage
    {
        public int ValidJpegs { get; private set; }

        public async Task<PhotoSaveResult> SaveAsync(IFormFile file, PhotoCategory category)
        {
            await using var stream = file.OpenReadStream();
            var photo = await new SkiaPhotoSanitizer().SanitizeAsync(stream);
            Assert.NotNull(photo);
            Assert.Equal(".jpg", photo.Extension);
            ValidJpegs++;
            return PhotoSaveResult.Saved($"{LocalPhotoStorage.UrlPrefix(category)}{Guid.NewGuid():N}.jpg");
        }

        public void Delete(string? url)
        {
        }

        public string? PrivateFilePath(string? url) => null;
    }
}
