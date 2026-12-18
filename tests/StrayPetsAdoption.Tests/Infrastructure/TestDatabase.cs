using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Data.Interceptors;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests.Infrastructure;

/// <summary>One private in-memory SQLite database per test; it lives as long as the open connection.</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public TestDatabase()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new AuditTimestampInterceptor(Clock))
            .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning))
            .Options;

        using var db = CreateContext();
        db.Database.EnsureCreated();

        // Reviews ID documents and moderates listings; administrators have no member role.
        Admin = new ApplicationUser { UserName = "admin@test.example", Email = "admin@test.example", FullName = "Admin" };
        db.Users.Add(Admin);
        db.SaveChanges();
    }

    public ApplicationUser Admin { get; }

    public TestClock Clock { get; } = new();

    /// <summary>The real PSGC list, copied to the test output by the web project.</summary>
    public static PhilippineAddressDirectory Addresses { get; } =
        PhilippineAddressDirectory.Load(Path.Combine(AppContext.BaseDirectory, "Data", "Psgc", "psgc.json"));

    public RecordingNotifier Notifier { get; } = new();

    public AdopterApplicationService Applications(ApplicationDbContext db) => new(db, Addresses, Notifier, Clock);

    public ApplicationReviewService Reviews(ApplicationDbContext db) => new(db, Notifier, Clock);

    /// <summary>A new context, as each web request gets; contexts share the database.</summary>
    public ApplicationDbContext CreateContext() => new TestDbContext(_options);

    /// <summary>A new context that also runs <paramref name="interceptors"/>, for example to record the SQL it sends.</summary>
    public ApplicationDbContext CreateContext(params IInterceptor[] interceptors) =>
        new TestDbContext(new DbContextOptionsBuilder<ApplicationDbContext>(_options).AddInterceptors(interceptors).Options);

    public async Task<ApplicationUser> AddUserAsync(UserRole role, bool verified = true, bool suspended = false)
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        var user = new ApplicationUser
        {
            UserName = $"{id}@test.example",
            Email = $"{id}@test.example",
            FullName = $"{role} {id}",
            Role = role,
            EmailConfirmed = true,
        };

        if (verified)
        {
            user.TrySubmitValidId("id.png");
            user.TryReviewValidId(Admin.Id, rejectionReason: null, Clock.GetUtcNow());
        }

        if (suspended)
        {
            user.TrySuspend("Test");
        }

        await using var db = CreateContext();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    /// <param name="approved">False adds the listing as sent for review but not yet approved, so it is not public.</param>
    public async Task<Pet> AddPetAsync(ApplicationUser rescuer, string name = "Mingming", bool approved = true)
    {
        var pet = new Pet
        {
            RescuerId = rescuer.Id,
            Name = name,
            Species = PetSpecies.Cat,
            AgeMonths = 12,
            Sex = PetSex.Female,
            Size = PetSize.Small,
            HealthStatus = "Vaccinated",
            Story = "Friendly",
            Location = "Quezon City, Second District",
            Region = "NCR (National Capital Region)",
            Province = "Second District",
            CityOrMunicipality = "Quezon City",
        };
        pet.AddPhoto($"/uploads/pets/{Guid.NewGuid():N}.jpg");
        if (!approved)
        {
            pet.StartAsDraft();
            pet.TrySubmitForReview(Clock.GetUtcNow());
        }

        await using var db = CreateContext();
        db.Pets.Add(pet);
        await db.SaveChangesAsync();
        return pet;
    }

    /// <summary>Reads current state with a fresh context, ignoring the query filter.</summary>
    public async Task<Pet> GetPetAsync(int petId)
    {
        await using var db = CreateContext();
        return await db.Pets.IncludingRemovedPets().AsNoTracking().SingleAsync(p => p.Id == petId);
    }

    public async Task<ApplicationStatus> GetApplicationStatusAsync(int applicationId)
    {
        await using var db = CreateContext();
        return await db.AdoptionApplications.Where(a => a.Id == applicationId).Select(a => a.Status).SingleAsync();
    }

    public async Task<int> GetApplicationIdAsync(int petId, string adopterId)
    {
        await using var db = CreateContext();
        return await db.AdoptionApplications
            .Where(a => a.PetId == petId && a.AdopterId == adopterId)
            .OrderByDescending(a => a.Id)
            .Select(a => a.Id)
            .FirstAsync();
    }

    public static PetDetails DetailsOf(Pet pet, string? name = null) => new(
        name ?? pet.Name, pet.Species, pet.Breed, pet.AgeMonths, pet.Sex, pet.Size, pet.HealthStatus, pet.Story, pet.Location)
    {
        Region = pet.Region,
        Province = pet.Province,
        CityOrMunicipality = pet.CityOrMunicipality,
    };

    public void Dispose() => _connection.Dispose();
}

public class TestClock : TimeProvider
{
    private DateTimeOffset _now = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan time) => _now += time;
}
