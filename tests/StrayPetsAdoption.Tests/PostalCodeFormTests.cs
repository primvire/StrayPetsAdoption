using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.ViewModels.Applications;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// The ZIP code fill-in is one behaviour on every address form (IPostalCodeHintForm): Edit Profile and the adoption
/// application, both apply and edit. The format rule is PhilippineZipCode alone; whether a code fits the city is a
/// hint, never a rejection.
/// </summary>
public class PostalCodeFormTests : IDisposable
{
    private static readonly PhlPostPostalCodeCatalog Catalog = PhlPostPostalCodeCatalog.Load(
        Path.Combine(AppContext.BaseDirectory, "Data", "Psgc", "phlpost-zip.json"), TestDatabase.Addresses);

    private readonly TestDatabase _database = new();

    public void Dispose() => _database.Dispose();

    private static IPostalCodeHintForm Form(string kind, string? postalCode = null, bool fromHint = false, string? barangay = "Burol I",
        string region = "CALABARZON", string province = "Cavite", string city = "Dasmariñas") => kind switch
    {
        "profile" => new ProfileEditViewModel
        {
            Region = region, Province = province, CityOrMunicipality = city, Barangay = barangay,
            PostalCode = postalCode, PostalCodeFromHint = fromHint,
        },
        _ => new ApplicationFormViewModel
        {
            Region = region, Province = province, CityOrMunicipality = city, Barangay = barangay ?? string.Empty,
            PostalCode = postalCode ?? string.Empty, PostalCodeFromHint = fromHint,
        },
    };

    // ---- One fill-in rule, whatever the form

    [Theory]
    [InlineData("profile")]
    [InlineData("application")]
    public void Every_form_gets_the_same_hint_and_advice(string kind)
    {
        Assert.Equal(new[] { "4114" }, Form(kind).HintFor(Catalog)!.ZipCodes);
        Assert.Equal(PostalCodeAdviceKind.Fill, Form(kind).AdviceFor(Catalog).Kind);
        Assert.Equal(PostalCodeAdviceKind.Matches, Form(kind, "4114", fromHint: true).AdviceFor(Catalog).Kind);
        Assert.Equal(PostalCodeAdviceKind.Suggest, Form(kind, "4115").AdviceFor(Catalog).Kind);
    }

    [Theory]
    [InlineData("profile")]
    [InlineData("application")]
    public void Every_form_fills_an_empty_field_and_marks_it_as_the_hint(string kind)
    {
        var form = Form(kind);
        form.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("4114", true), (form.PostalCode, form.PostalCodeFromHint));
    }

    [Theory]
    [InlineData("profile", "4115")]
    [InlineData("application", "4115")]
    [InlineData("profile", " 4 1 1 5 ")]
    [InlineData("application", "４１１５")]
    public void A_code_the_member_typed_is_never_replaced(string kind, string typed)
    {
        var form = Form(kind, typed);
        form.ApplyPostalCodeHint(Catalog);
        Assert.Equal((typed, false), (form.PostalCode, form.PostalCodeFromHint));
        Assert.Equal(PostalCodeAdviceKind.Suggest, form.AdviceFor(Catalog).Kind); // offered as "Use 4114" instead
    }

    [Theory]
    [InlineData("profile")]
    [InlineData("application")]
    public void A_place_without_a_hint_falls_back_to_the_plain_field(string kind)
    {
        // Metro Manila is barely in the PHLPost locator: no guess is made, and nothing the member typed is touched.
        var empty = Form(kind, region: "NCR", province: "Second District", city: "Quezon City");
        empty.ApplyPostalCodeHint(Catalog);
        Assert.True(string.IsNullOrEmpty(empty.PostalCode));
        Assert.False(empty.PostalCodeFromHint);
        Assert.Equal(PostalCodeAdviceKind.NoHint, empty.AdviceFor(Catalog).Kind);

        var typed = Form(kind, "1109", region: "NCR", province: "Second District", city: "Quezon City");
        typed.ApplyPostalCodeHint(Catalog);
        Assert.Equal("1109", typed.PostalCode);
    }

    [Fact]
    public void Only_the_profile_waits_for_a_barangay()
    {
        // The profile saves a ZIP code only with a barangay; the application always asks for one.
        Assert.True(Form("profile").PostalCodeHintNeedsBarangay);
        Assert.False(Form("application").PostalCodeHintNeedsBarangay);

        var profile = Form("profile", barangay: null);
        profile.ApplyPostalCodeHint(Catalog);
        Assert.Null(profile.PostalCode);

        var application = Form("application", barangay: null);
        application.ApplyPostalCodeHint(Catalog);
        Assert.Equal("4114", application.PostalCode);
    }

    [Fact]
    public void Editing_an_application_fills_only_a_missing_zip_code()
    {
        var saved = new AdoptionApplication
        {
            PetId = 1, AdopterId = "adopter", Reason = "Yard", LivingSituation = "House", ContactNumber = "09171234567",
            Region = "CALABARZON", Province = "Cavite", CityOrMunicipality = "Dasmariñas", Barangay = "Burol I", PostalCode = "4115",
        };
        var form = new ApplicationFormViewModel();
        form.CopyFrom(saved);
        form.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("4115", false), (form.PostalCode, form.PostalCodeFromHint));

        saved.PostalCode = null; // applications from before the ZIP code was required
        form = new ApplicationFormViewModel();
        form.CopyFrom(saved);
        form.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("4114", true), (form.PostalCode, form.PostalCodeFromHint));
    }

    // ---- One format rule: four digits in PHLPost's range, nothing about the region

    [Theory]
    [InlineData("0400", true)]
    [InlineData("1011", true)]
    [InlineData("9811", true)]
    [InlineData("9899", true)]
    [InlineData("0399", false)]
    [InlineData("9900", false)]
    [InlineData("0000", false)]
    [InlineData(" 4 1 1 4 ", true)]
    [InlineData("４１１４", true)]
    [InlineData("411", false)]
    [InlineData("41145", false)]
    [InlineData("41a4", false)]
    public void The_format_is_four_digits_within_phlpost_range(string value, bool valid) =>
        Assert.Equal(valid, PhilippineZipCode.IsValid(value));

    [Fact]
    public void Every_code_in_the_phlpost_table_passes_the_format_rule()
    {
        var codes = TestDatabase.Addresses.Regions
            .SelectMany(r => TestDatabase.Addresses.Provinces(r.Code))
            .SelectMany(p => TestDatabase.Addresses.CitiesAndMunicipalities(p.Code))
            .Select(c => Catalog.ForCode(c.Code))
            .OfType<PostalCodeHint>()
            .SelectMany(h => h.ZipCodes)
            .ToList();
        Assert.Equal(899, codes.Count);
        Assert.All(codes, code => Assert.True(PhilippineZipCode.IsValid(code), code));
    }

    // These were refused by the region-range check that matched "Region VIII" as VII, "XII" as XI and "XIII" as CAR,
    // and had the wrong ranges for Romblon, Masbate, Misamis Occidental and Davao de Oro.
    [Theory]
    [InlineData("MIMAROPA Region", "Romblon", "Calatrava", "Balogo", "5503")]
    [InlineData("Region V (Bicol Region)", "Masbate", "Aroroy", "Ambolong", "5414")]
    [InlineData("Region VIII (Eastern Visayas)", "Samar", "City of Calbayog", "Acedillo", "6710")]
    [InlineData("Region X (Northern Mindanao)", "Misamis Occidental", "Aloran", "Balintonga", "7206")]
    [InlineData("Region XI (Davao Region)", "Davao De Oro", "Compostela", "Aurora", "8803")]
    [InlineData("Region XII (SOCCSKSARGEN)", "Cotabato", "City of Kidapawan", "Amas", "9400")]
    [InlineData("Region XIII (Caraga)", "Agusan Del Norte", "City of Butuan", "Agao Pob.", "8600")]
    public async Task PHLPost_codes_save_on_the_profile_in_every_region(string region, string province, string city, string barangay, string zip)
    {
        Assert.Equal(new[] { zip }, Catalog.ForPlace(region, province, city)!.ZipCodes); // the hint agrees with what is saved
        var member = await _database.AddUserAsync(UserRole.Adopter);

        await using (var db = _database.CreateContext())
        {
            var details = new ProfileDetails(Bio: null, ServiceArea: null, null, null, null, null)
            {
                Address = new PhilippineAddress(region, province, city, barangay, "12 Mabini St", zip),
            };
            var result = await new UserProfileService(db, new NoPhotoStorage(), TestDatabase.Addresses)
                .UpdateAsync(member.Id, details, avatar: null, removeAvatar: false);
            Assert.Null(result.Error);
        }

        await using var check = _database.CreateContext();
        Assert.Equal(zip, (await check.UserProfiles.SingleAsync(p => p.UserId == member.Id)).PostalCode);
    }

    // ---- Editing a pending application checks and normalizes the ZIP code as applying does

    [Theory]
    [InlineData(" 4 1 1 5 ", "4115")]
    [InlineData("４１１５", "4115")]
    [InlineData("8600", "8600")] // any valid code: a code that differs from the city's hint is the member's choice
    public async Task Editing_an_application_stores_the_normalized_code(string typed, string stored)
    {
        var applicationId = await PendingApplicationAsync();

        await using (var db = _database.CreateContext())
        {
            var edited = Samples.Application with { Address = Samples.Address with { PostalCode = typed } };
            Assert.Equal(ApplicationChangeResult.Success, await _database.Applications(db).UpdateAsync(applicationId, _adopterId!, edited));
        }

        Assert.Equal(stored, await StoredZipAsync(applicationId));
    }

    [Theory]
    [InlineData("41a5")]
    [InlineData("0000")]
    [InlineData("411")]
    [InlineData("")]
    public async Task Editing_an_application_with_a_bad_code_changes_nothing(string typed)
    {
        var applicationId = await PendingApplicationAsync();

        await using (var db = _database.CreateContext())
        {
            var edited = Samples.Application with { Reason = "Changed", Address = Samples.Address with { PostalCode = typed } };
            Assert.Equal(ApplicationChangeResult.InvalidPostalCode, await _database.Applications(db).UpdateAsync(applicationId, _adopterId!, edited));
        }

        Assert.Equal("4114", await StoredZipAsync(applicationId));
        await using var check = _database.CreateContext();
        Assert.NotEqual("Changed", (await check.AdoptionApplications.SingleAsync()).Reason);
    }

    private string? _adopterId;

    private async Task<int> PendingApplicationAsync()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        _adopterId = adopter.Id;
        var pet = await _database.AddPetAsync(rescuer, "Bantay");
        await using var db = _database.CreateContext();
        Assert.Equal(ApplyResult.Success, await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application));
        return (await db.AdoptionApplications.SingleAsync()).Id;
    }

    private async Task<string?> StoredZipAsync(int applicationId)
    {
        await using var db = _database.CreateContext();
        return (await db.AdoptionApplications.SingleAsync(a => a.Id == applicationId)).PostalCode;
    }
}
