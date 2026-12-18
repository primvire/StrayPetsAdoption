using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.ViewModels.Applications;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// ZIP code hints from the local copy of the PHLPost ZIP Code Locator: lookups by PSGC code and by names, no hint
/// where PHLPost lists nothing, the data file's integrity, and the rule that keeps the member's own code.
/// </summary>
public class PostalCodeHintTests
{
    private static readonly string DataPath = Path.Combine(AppContext.BaseDirectory, "Data", "Psgc", "phlpost-zip.json");

    // The shipped data, loaded once with the real PSGC directory, as the app does.
    private static readonly PhlPostPostalCodeCatalog Catalog = PhlPostPostalCodeCatalog.Load(DataPath, TestDatabase.Addresses);

    // ---- Lookups on the shipped data

    [Theory]
    [InlineData("042106000", "4114")] // City of Dasmariñas, Cavite
    [InlineData("141102000", "2600")] // City of Baguio, Benguet
    [InlineData("043406000", "4012")] // Calauan, Laguna (the locator spells it "Caluan")
    [InlineData("112317000", "8119")] // Island Garden City of Samal (the locator says "Samal")
    public void A_city_or_municipality_code_gives_its_phlpost_zip_code(string psgcCode, string zipCode)
    {
        var hint = Catalog.ForCode(psgcCode);

        Assert.NotNull(hint);
        Assert.Equal(zipCode, hint.ZipCode);
        Assert.Equal([zipCode], hint.ZipCodes);
    }

    [Theory]
    [InlineData("Region IV-A (CALABARZON)", "Cavite", "City of Dasmariñas", "4114")]
    [InlineData("calabarzon", "cavite", "dasmarinas", "4114")] // loosely typed, as the forms accept
    [InlineData("CAR", "Benguet", "Baguio", "2600")]
    public void Names_typed_or_chosen_give_the_same_hint(string region, string province, string city, string zipCode) =>
        Assert.Equal(zipCode, Catalog.ForPlace(region, province, city)?.ZipCode);

    [Theory]
    [InlineData("NCR", "Second District", "Quezon City")] // the locator lists only one Metro Manila place
    [InlineData("Region III (Central Luzon)", "Bataan", "Samal")] // not the Island Garden City of Samal's code
    [InlineData("CALABARZON", "Cavite", "Nowhere")]
    [InlineData("CALABARZON", "Cavite", null)]
    [InlineData(null, null, null)]
    public void Places_phlpost_does_not_list_get_no_hint(string? region, string? province, string? city) =>
        Assert.Null(Catalog.ForPlace(region, province, city));

    [Theory]
    [InlineData("999999999")]
    [InlineData("")]
    [InlineData(null)]
    public void Unknown_codes_get_no_hint(string? code) => Assert.Null(Catalog.ForCode(code));

    [Fact]
    public void The_source_is_credited_to_phlpost()
    {
        Assert.Contains("PHLPost ZIP Code Locator", Catalog.Source);
        Assert.Contains(PhilippineZipCode.LocatorUrl, Catalog.Source);
        Assert.Equal("2026-12-18", Catalog.Retrieved);
    }

    // ---- The data file

    [Fact]
    public void Every_hint_is_a_valid_zip_code_for_a_real_psgc_place()
    {
        using var stream = File.OpenRead(DataPath);
        var data = JsonSerializer.Deserialize<PhlPostZipData>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        Assert.Equal(Catalog.Count, data.Places.Count);
        Assert.True(data.Places.Count > 800, $"Only {data.Places.Count} places have a hint.");
        foreach (var (code, place) in data.Places)
        {
            Assert.Matches("^[0-9]{9}$", code);
            Assert.NotEmpty(place.Z);
            Assert.All(place.Z, zip => Assert.True(PhilippineZipCode.IsValid(zip) && zip.Length == 4, $"{place.M}: {zip}"));

            // The code really is that city or municipality in the PSGC list the forms use.
            Assert.Contains(TestDatabase.Addresses.CitiesAndMunicipalities(ProvinceCodeOf(code, place.P)), c => c.Code == code && c.Name == place.M);
        }
    }

    // ---- Several codes, and bad codes in the data

    [Fact]
    public void A_place_with_several_codes_offers_them_all_and_fills_none()
    {
        var catalog = new PhlPostPostalCodeCatalog(
            new PhlPostZipData("test", "2026-12-18", new Dictionary<string, PhlPostZipPlace>
            {
                ["042106000"] = new("Cavite", "City of Dasmariñas", ["4114", "4115"]),
                ["141102000"] = new("Benguet", "City of Baguio", ["26OO", "2600"]), // a letter O, as a typo would have it
            }),
            TestDatabase.Addresses);

        var several = catalog.ForCode("042106000")!;
        Assert.Null(several.ZipCode);
        Assert.Equal(["4114", "4115"], several.ZipCodes);
        Assert.Equal(PostalCodeAdviceKind.Choose, PostalCodeAdvice.For("", currentFromHint: false, several).Kind);

        Assert.Equal(["2600"], catalog.ForCode("141102000")!.ZipCodes);
    }

    // ---- The member's code always wins

    private static readonly PostalCodeHint Dasmarinas = new("Cavite", "City of Dasmariñas", ["4114"]);

    [Theory]
    [InlineData("", false, PostalCodeAdviceKind.Fill)] // empty: fill in the hint
    [InlineData("   ", false, PostalCodeAdviceKind.Fill)]
    [InlineData("4114", false, PostalCodeAdviceKind.Matches)]
    [InlineData(" 4 1 1 4 ", false, PostalCodeAdviceKind.Matches)] // normalized before comparing
    [InlineData("4115", false, PostalCodeAdviceKind.Suggest)] // typed: keep it, only offer the hint
    [InlineData("4101", true, PostalCodeAdviceKind.Fill)] // an earlier hint the member never edited: replace it
    public void The_hint_fills_only_an_empty_field_or_an_earlier_hint(string current, bool fromHint, PostalCodeAdviceKind expected)
    {
        var advice = PostalCodeAdvice.For(current, fromHint, Dasmarinas);

        Assert.Equal(expected, advice.Kind);
        Assert.Equal(expected == PostalCodeAdviceKind.Fill ? "4114" : null, advice.FillWith);
    }

    [Fact]
    public void Without_a_hint_nothing_changes()
    {
        Assert.Equal(PostalCodeAdviceKind.NoHint, PostalCodeAdvice.For("4115", false, null).Kind);
        Assert.Null(PostalCodeAdvice.For("", false, null).FillWith);
    }

    [Fact]
    public void Opening_a_form_prefills_only_an_empty_field()
    {
        Assert.Equal("4114", PostalCodeAdvice.PrefillEmpty(null, Dasmarinas));
        Assert.Equal("4114", PostalCodeAdvice.PrefillEmpty("", Dasmarinas));
        Assert.Null(PostalCodeAdvice.PrefillEmpty("4115", Dasmarinas)); // a saved or typed code is never replaced
        Assert.Null(PostalCodeAdvice.PrefillEmpty("", null));
    }

    [Fact]
    public void The_application_form_fills_an_empty_zip_from_the_prefilled_city_and_keeps_a_typed_one()
    {
        var empty = ApplicationForm(postalCode: "");
        empty.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("4114", true), (empty.PostalCode, empty.PostalCodeFromHint));

        var typed = ApplicationForm(postalCode: "4115");
        typed.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("4115", false), (typed.PostalCode, typed.PostalCodeFromHint));

        var noHint = ApplicationForm(postalCode: "", region: "NCR", province: "Second District", city: "Quezon City");
        noHint.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("", false), (noHint.PostalCode, noHint.PostalCodeFromHint));
    }

    [Fact]
    public void The_profile_fills_an_empty_zip_only_once_a_barangay_is_chosen()
    {
        // A profile cannot save a ZIP code without a barangay; filling one earlier would block unrelated saves.
        var noBarangay = new ProfileEditViewModel { Region = "CALABARZON", Province = "Cavite", CityOrMunicipality = "Dasmariñas" };
        noBarangay.ApplyPostalCodeHint(Catalog);
        Assert.Equal((null, false), (noBarangay.PostalCode, noBarangay.PostalCodeFromHint));

        var withBarangay = new ProfileEditViewModel { Region = "CALABARZON", Province = "Cavite", CityOrMunicipality = "Dasmariñas", Barangay = "Burol I" };
        withBarangay.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("4114", true), (withBarangay.PostalCode, withBarangay.PostalCodeFromHint));

        var typed = new ProfileEditViewModel { Region = "CALABARZON", Province = "Cavite", CityOrMunicipality = "Dasmariñas", Barangay = "Burol I", PostalCode = "4115" };
        typed.ApplyPostalCodeHint(Catalog);
        Assert.Equal(("4115", false), (typed.PostalCode, typed.PostalCodeFromHint));
    }

    [Fact]
    public void A_hinted_zip_code_is_normalized_and_checked_like_a_typed_one()
    {
        var form = ApplicationForm(postalCode: " 4 1 1 4 ");
        form.PostalCodeFromHint = true;

        Assert.Equal("4114", form.ToDetails().Address.PostalCode);
        Assert.False(new PhilippineZipCodeAttribute().IsValid("41a4"));
    }

    // ---- The endpoint

    [Fact]
    public void The_endpoint_answers_by_code_and_by_names_and_says_when_there_is_no_hint()
    {
        var controller = new AddressController(TestDatabase.Addresses, Catalog);

        var byCode = Response(controller.PostalCode("042106000", null, null, null));
        Assert.Equal((true, "4114", "City of Dasmariñas"), (byCode.Found, byCode.ZipCode, byCode.CityOrMunicipality));
        Assert.Equal(PhilippineZipCode.LocatorUrl, byCode.LocatorUrl);

        var byNames = Response(controller.PostalCode(null, "CALABARZON", "Cavite", "Dasmariñas"));
        Assert.Equal(["4114"], byNames.ZipCodes);

        var none = Response(controller.PostalCode(null, "NCR", "Second District", "Quezon City"));
        Assert.Equal((false, (string?)null, 0), (none.Found, none.ZipCode, none.ZipCodes.Count));
        Assert.Contains("PHLPost", none.Source);

        // Without the hint service the forms still work: the endpoint simply has nothing to suggest.
        Assert.False(Response(new AddressController(TestDatabase.Addresses).PostalCode("042106000", null, null, null)).Found);

        static PostalCodeHintResponse Response(IActionResult result) =>
            Assert.IsType<PostalCodeHintResponse>(Assert.IsType<JsonResult>(result).Value);
    }

    private static ApplicationFormViewModel ApplicationForm(
        string postalCode, string region = "CALABARZON", string province = "Cavite", string city = "Dasmariñas") => new()
    {
        PetId = 1,
        Reason = "r",
        LivingSituation = "l",
        ContactNumber = "09171234567",
        Region = region,
        Province = province,
        CityOrMunicipality = city,
        Barangay = "Burol I",
        StreetAddress = "1 Main St",
        PostalCode = postalCode,
    };

    /// <summary>The PSGC province (or NCR district) code that holds the city, found through the directory's lists.</summary>
    private static string ProvinceCodeOf(string cityCode, string provinceName) =>
        TestDatabase.Addresses.Regions
            .SelectMany(r => TestDatabase.Addresses.Provinces(r.Code))
            .Single(p => p.Name == provinceName && TestDatabase.Addresses.CitiesAndMunicipalities(p.Code).Any(c => c.Code == cityCode))
            .Code;
}
