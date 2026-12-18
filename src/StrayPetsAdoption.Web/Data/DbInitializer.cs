using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Data;

/// <summary>
/// Demo data for local development only: three verified members, five Puspin listings in real PSGC places and one
/// pending application. It runs only while the database has nothing but the administrator, so it never touches a
/// database someone is using, and running it again changes nothing.
/// </summary>
public static class DbInitializer
{
    public const string DevPassword = "DevPass123!";
    public const string AdopterEmail = "adopter@test.local";
    public const string RescuerEmail = "rescuer@test.local";
    public const string ShelterEmail = "shelter@test.local";

    private const string DemoIdFile = "seed-demo-id-not-a-real-document.png";

    /// <returns>True when demo data was added; false when it was skipped.</returns>
    public static async Task<bool> SeedAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbInitializer));

        // AdminSeed creates the administrator, so more than one account means real use: leave it alone.
        if (await db.Users.CountAsync() > 1 || await db.Users.AnyAsync(u => u.Email == AdopterEmail))
        {
            return false;
        }

        // Verifications must name the administrator who approved them.
        var adminId = await db.Users.Where(u => u.Role == null).Select(u => u.Id).FirstOrDefaultAsync();
        if (adminId is null)
        {
            logger.LogWarning("Demo data skipped: configure AdminSeed so the demo accounts can be verified by an administrator.");
            return false;
        }

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var pets = services.GetRequiredService<IPetManagementService>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();

        var adopter = await CreateMemberAsync(users, AdopterEmail, ("Maria", "Santos"), UserRole.Adopter, adminId, now);
        var rescuer = await CreateMemberAsync(users, RescuerEmail, ("Jose", "Reyes"), UserRole.Rescuer, adminId, now);
        var shelter = await CreateMemberAsync(users, ShelterEmail, ("Ana", "Cruz"), UserRole.Shelter, adminId, now, "Pasig Paws Rescue Shelter");

        // The adopter lives in Dasmariñas, so the rescuer's cats show "Same City as You" on Saved pets.
        db.UserProfiles.Add(new UserProfile
        {
            UserId = adopter.Id,
            Region = "Region IV-A (CALABARZON)",
            Province = "Cavite",
            CityOrMunicipality = "City of Dasmariñas",
            Bio = "Demo adopter account for local development.",
        });
        db.UserProfiles.Add(new UserProfile { UserId = rescuer.Id, Region = "Region IV-A (CALABARZON)", Province = "Cavite", CityOrMunicipality = "City of Dasmariñas" });
        db.UserProfiles.Add(new UserProfile { UserId = shelter.Id, Region = "NCR (National Capital Region)", Province = "Second District", CityOrMunicipality = "Quezon City" });
        await db.SaveChangesAsync();

        var dasmarinas = ("CALABARZON", "Cavite", "City of Dasmariñas");
        var quezonCity = ("NCR", "Second District", "Quezon City");
        await ListAsync(pets, rescuer.Id, "Mingming", 8, PetSex.Female, PetSize.Small, dasmarinas, new SKColor(238, 154, 73),
            "Found as a kitten under a jeepney terminal bench. Loves sunny windowsills and chasing paper balls.",
            PersonalityTraits.Playful | PersonalityTraits.Curious, spayed: false, VaccinationStatus.Partial);
        await ListAsync(pets, rescuer.Id, "Kahel", 30, PetSex.Male, PetSize.Medium, dasmarinas, new SKColor(214, 120, 40),
            "An orange tabby who waited out a typhoon in a sari-sari store. Needs a quiet foster home while his skin heals.",
            PersonalityTraits.Calm | PersonalityTraits.LapCat, spayed: true, VaccinationStatus.UpToDate, fosterNeeded: true);
        var tisoy = await ListAsync(pets, rescuer.Id, "Tisoy", 14, PetSex.Male, PetSize.Medium, dasmarinas, new SKColor(230, 225, 215),
            "A white Puspin rescued from a subdivision drainage canal. Gentle with children and other cats.",
            PersonalityTraits.Affectionate, spayed: true, VaccinationStatus.UpToDate);
        await ListAsync(pets, shelter.Id, "Muning", 24, PetSex.Female, PetSize.Small, quezonCity, new SKColor(120, 110, 100),
            "A tricolor lady from a Quezon City wet market. Shy at first, then follows you everywhere.",
            PersonalityTraits.Shy | PersonalityTraits.Affectionate, spayed: true, VaccinationStatus.UpToDate);
        await ListAsync(pets, shelter.Id, "Itim", 6, PetSex.Male, PetSize.Small, quezonCity, new SKColor(40, 40, 45),
            "A black kitten found near a barangay hall. Endless energy and a loud purr.",
            PersonalityTraits.Energetic | PersonalityTraits.Vocal, spayed: false, VaccinationStatus.NotVaccinated);

        // New listings wait for review; the demo ones are approved by the seeded administrator so the site has pets
        // to browse. Done directly, like the application below, so seeding sends no email.
        foreach (var listed in await db.Pets.Where(p => p.ListingStatus == ListingStatus.PendingReview).ToListAsync())
        {
            listed.TryApproveListing(adminId, now);
        }

        await db.SaveChangesAsync();

        // One pending application, added directly so seeding sends no email.
        db.AdoptionApplications.Add(new AdoptionApplication
        {
            PetId = tisoy,
            AdopterId = adopter.Id,
            Reason = "We lost our old cat last year and have room for a gentle companion.",
            LivingSituation = "House with a screened porch; two adults, one child.",
            ContactNumber = "0917 000 0000",
            Region = "Region IV-A (CALABARZON)",
            Province = "Cavite",
            CityOrMunicipality = "City of Dasmariñas",
            Barangay = "Burol I",
        });
        var pending = await db.Pets.SingleAsync(p => p.Id == tisoy);
        pending.SyncStatusWithApplications(hasPendingApplications: true);
        await db.SaveChangesAsync();

        logger.LogInformation("Demo data added: {Adopter}, {Rescuer} and {Shelter} with the development password.", AdopterEmail, RescuerEmail, ShelterEmail);
        return true;
    }

    private static async Task<ApplicationUser> CreateMemberAsync(
        UserManager<ApplicationUser> users, string email, (string Given, string Surname) name, UserRole role, string adminId, DateTimeOffset now, string? shelterName = null)
    {
        // A shelter starts as a verified rescuer and becomes a shelter when its certificate is approved, as in the app.
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = string.Empty, // set from the parts just below
            Role = role == UserRole.Shelter ? UserRole.Rescuer : role,
        };
        user.SetName(name.Given, name.Surname, suffix: null);
        user.AcceptTerms(LegalTerms.CurrentVersion, now);
        Check(user.TrySubmitValidId(DemoIdFile) && user.TryReviewValidId(adminId, rejectionReason: null, now), "verify the ID");
        if (shelterName is not null)
        {
            Check(user.TrySubmitShelterCertificate(shelterName, DemoIdFile) && user.TryReviewShelter(adminId, rejectionReason: null, now), "verify the shelter");
        }

        Check((await users.CreateAsync(user, DevPassword)).Succeeded, $"create {email}");
        Check((await users.AddToRoleAsync(user, user.Role!.Value.ToString())).Succeeded, $"give {email} its role");
        return user;
    }

    private static async Task<int> ListAsync(
        IPetManagementService pets, string ownerId, string name, int ageMonths, PetSex sex, PetSize size,
        (string Region, string Province, string City) place, SKColor color, string story, PersonalityTraits traits,
        bool spayed, VaccinationStatus vaccination, bool fosterNeeded = false)
    {
        var details = new PetDetails(name, PetSpecies.Cat, "Puspin", ageMonths, sex, size, "Healthy, dewormed", story, string.Empty)
        {
            AgeGroup = PetAge.GroupForMonths(PetSpecies.Cat, ageMonths),
            AgeInformation = AgeInformation.Known,
            Region = place.Region,
            Province = place.Province,
            CityOrMunicipality = place.City,
            PersonalityTraits = traits,
            IsSpayedNeutered = spayed,
            VaccinationStatus = vaccination,
            FivFelvStatus = FivFelvStatus.NotTested,
        };

        // Saved through the normal listing service, so locations and the photo get the usual checks.
        var result = await pets.CreateAsync(ownerId, details, [PlaceholderPhoto(name, color)], fosterNeeded: fosterNeeded);
        Check(result.PetId is not null, $"list {name} ({result.PhotoError ?? (result.IsInvalidLocation ? "invalid location" : result.IsUnverified ? "owner not verified" : "refused")})");
        return result.PetId!.Value;
    }

    /// <summary>A small solid-colour JPEG, so seeded cards have a real image and no broken links.</summary>
    public static IFormFile PlaceholderPhoto(string name, SKColor color)
    {
        using var bitmap = new SKBitmap(320, 240);
        bitmap.Erase(color);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Jpeg, 80);
        var bytes = data.ToArray();
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Photo", $"{name.ToLowerInvariant()}.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg",
        };
    }

    private static void Check(bool ok, string action)
    {
        if (!ok)
        {
            throw new InvalidOperationException($"Demo data could not {action}.");
        }
    }
}
