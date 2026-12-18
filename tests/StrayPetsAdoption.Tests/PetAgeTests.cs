using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// Age groups that depend on the species, Known / Estimated / Unknown age information with its months box, the
/// server-side checks on Create and Edit, and the age line adopters see on profiles and cards.
/// </summary>
public class PetAgeTests : IDisposable
{
    private readonly TestDatabase _database = new();

    // ---- Age groups by species

    [Fact]
    public void Each_species_gets_its_own_age_groups()
    {
        Assert.Equal([PetAgeGroup.Puppy, PetAgeGroup.Young, PetAgeGroup.Adult, PetAgeGroup.Senior, PetAgeGroup.Unknown], PetAge.GroupsFor(PetSpecies.Dog));
        Assert.Equal([PetAgeGroup.Kitten, PetAgeGroup.Young, PetAgeGroup.Adult, PetAgeGroup.Senior, PetAgeGroup.Unknown], PetAge.GroupsFor(PetSpecies.Cat));
        Assert.Equal([PetAgeGroup.Baby, PetAgeGroup.Young, PetAgeGroup.Adult, PetAgeGroup.Senior, PetAgeGroup.Unknown], PetAge.GroupsFor(PetSpecies.Other));
    }

    [Fact]
    public void Any_other_or_missing_species_falls_back_to_the_general_list()
    {
        Assert.Equal(PetAge.GroupsFor(PetSpecies.Other), PetAge.GroupsFor(null));
        Assert.Equal(PetAge.GroupsFor(PetSpecies.Other), PetAge.GroupsFor((PetSpecies)99));
    }

    [Theory]
    [InlineData(PetSpecies.Cat, PetAgeGroup.Puppy)]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Kitten)]
    [InlineData(PetSpecies.Other, PetAgeGroup.Puppy)]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Baby)]
    public void Baby_stages_of_another_species_do_not_fit(PetSpecies species, PetAgeGroup group) =>
        Assert.False(PetAge.Fits(species, group));

    [Theory]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Puppy)]
    [InlineData(PetSpecies.Cat, PetAgeGroup.Kitten)]
    [InlineData(PetSpecies.Other, PetAgeGroup.Baby)]
    [InlineData(PetSpecies.Cat, PetAgeGroup.Senior)]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Unknown)]
    public void Matching_and_shared_stages_fit(PetSpecies species, PetAgeGroup group) =>
        Assert.True(PetAge.Fits(species, group));

    // ---- What adopters see

    [Theory]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Known, 2, "Dog · Puppy · 2 months old")]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Known, 1, "Dog · Puppy · 1 month old")]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Estimated, 2, "Dog · Puppy · Approximately 2 months old")]
    [InlineData(PetSpecies.Cat, PetAgeGroup.Kitten, AgeInformation.Estimated, 1, "Cat · Kitten · Approximately 1 month old")]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Unknown, null, "Dog · Puppy · Exact age unknown")]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Unknown, AgeInformation.Unknown, null, "Dog · Exact age unknown")]
    [InlineData(PetSpecies.Cat, PetAgeGroup.Unknown, AgeInformation.Known, 2, "Cat · 2 months old")]
    [InlineData(PetSpecies.Cat, PetAgeGroup.Adult, AgeInformation.Known, 15, "Cat · Adult · 1 year 3 months old")]
    [InlineData(PetSpecies.Other, PetAgeGroup.Baby, AgeInformation.Known, 0, "Other · Baby · 0 months old")]
    public void The_profile_line_reads_naturally(PetSpecies species, PetAgeGroup group, AgeInformation information, int? months, string expected) =>
        Assert.Equal(expected, PetAge.Describe(species, group, information, months));

    [Fact]
    public void The_short_age_text_says_age_unknown_when_nothing_is_known()
    {
        Assert.Equal("Age unknown", PetAge.AgeText(PetAgeGroup.Unknown, AgeInformation.Unknown, null));
        Assert.Equal("Puppy · Exact age unknown", PetAge.AgeText(PetAgeGroup.Puppy, AgeInformation.Unknown, null));
        Assert.Equal("Young · Approximately 2 years old", PetAge.AgeText(PetAgeGroup.Young, AgeInformation.Estimated, 24));
    }

    [Fact]
    public void Months_never_show_for_an_unknown_age()
    {
        // Even if stale months were stored, an Unknown age shows no number.
        Assert.Equal("Dog · Puppy · Exact age unknown", PetAge.Describe(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Unknown, 5));
    }

    [Theory]
    [InlineData(PetSpecies.Dog, 3, PetAgeGroup.Puppy)]
    [InlineData(PetSpecies.Cat, 11, PetAgeGroup.Kitten)]
    [InlineData(PetSpecies.Other, 0, PetAgeGroup.Baby)]
    [InlineData(PetSpecies.Cat, 12, PetAgeGroup.Young)]
    [InlineData(PetSpecies.Dog, 36, PetAgeGroup.Adult)]
    [InlineData(PetSpecies.Dog, 96, PetAgeGroup.Senior)]
    public void Older_listings_get_the_stage_that_fits_their_age(PetSpecies species, int months, PetAgeGroup expected) =>
        Assert.Equal(expected, PetAge.GroupForMonths(species, months));

    [Fact]
    public void The_months_label_follows_the_age_information()
    {
        Assert.Equal("Age (months)", PetAge.MonthsLabel(AgeInformation.Known));
        Assert.Equal("Estimated age (months)", PetAge.MonthsLabel(AgeInformation.Estimated));
        Assert.True(PetAge.NeedsMonths(AgeInformation.Known));
        Assert.True(PetAge.NeedsMonths(AgeInformation.Estimated));
        Assert.False(PetAge.NeedsMonths(AgeInformation.Unknown));
    }

    // ---- Form validation (shared by Create and Edit)

    [Theory]
    [InlineData(PetSpecies.Cat, PetAgeGroup.Puppy)]
    [InlineData(PetSpecies.Dog, PetAgeGroup.Kitten)]
    public void A_mismatched_species_and_age_group_is_refused(PetSpecies species, PetAgeGroup group)
    {
        var form = Form(species, group, AgeInformation.Known, 2);
        var state = new ModelStateDictionary();

        form.ValidateListing(state, isDraft: false);

        Assert.Contains(state[nameof(PetFormViewModel.AgeGroup)]!.Errors, e => e.ErrorMessage.StartsWith($"Choose an age group for a {species.ToString().ToLowerInvariant()}"));
    }

    [Fact]
    public void A_mismatch_is_refused_on_drafts_too()
    {
        var state = new ModelStateDictionary();
        Form(PetSpecies.Cat, PetAgeGroup.Puppy, AgeInformation.Unknown, null).ValidateListing(state, isDraft: true);

        Assert.False(state.IsValid);
    }

    [Theory]
    [InlineData(AgeInformation.Known, "Enter the age in months.")]
    [InlineData(AgeInformation.Estimated, "Enter the estimated age in months.")]
    public void Known_and_estimated_ages_need_months(AgeInformation information, string message)
    {
        var state = new ModelStateDictionary();
        Form(PetSpecies.Dog, PetAgeGroup.Puppy, information, null).ValidateListing(state, isDraft: false);

        Assert.Equal(message, Assert.Single(state[nameof(PetFormViewModel.AgeMonths)]!.Errors).ErrorMessage);
    }

    [Fact]
    public void An_unknown_age_needs_no_months_and_drops_any_typed()
    {
        var form = Form(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Unknown, 7);
        var state = new ModelStateDictionary();
        state.AddModelError(nameof(PetFormViewModel.AgeMonths), "The value 'abc' is not valid."); // whatever was in the hidden box

        form.ValidateListing(state, isDraft: false);

        Assert.True(state.IsValid);
        Assert.Null(form.AgeMonths);
        Assert.Null(form.ToDetails().AgeMonths);
        Assert.Equal(PetAgeGroup.Puppy, form.ToDetails().AgeGroup);
    }

    [Fact]
    public void A_puppy_may_have_an_estimated_or_unknown_age_and_unknown_is_a_valid_group()
    {
        foreach (var form in new[]
        {
            Form(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Estimated, 2),
            Form(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Unknown, null),
            Form(PetSpecies.Cat, PetAgeGroup.Unknown, AgeInformation.Unknown, null),
        })
        {
            var state = new ModelStateDictionary();
            form.ValidateListing(state, isDraft: false);
            Assert.True(state.IsValid);
        }
    }

    [Fact]
    public void Drafts_may_leave_the_story_health_location_and_months_empty_but_not_send_too_much_text()
    {
        var form = Form(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Known, null);
        form.Story = string.Empty;
        form.HealthStatus = string.Empty;
        form.Region = form.Province = form.CityOrMunicipality = string.Empty;
        var state = new ModelStateDictionary();
        foreach (var key in new[] { "Story", "HealthStatus", "Region", "Province", "CityOrMunicipality" })
        {
            state.AddModelError(key, "Required."); // as model binding reports empty required fields
        }

        form.ValidateListing(state, isDraft: true);
        Assert.True(state.IsValid);

        var tooLong = Form(PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Known, 2);
        tooLong.Story = new string('a', 4001);
        var longState = new ModelStateDictionary();
        longState.AddModelError("Story", "Too long.");
        tooLong.ValidateListing(longState, isDraft: true);
        Assert.False(longState.IsValid);
    }

    [Fact]
    public void The_edit_form_is_filled_with_the_saved_age_fields()
    {
        var pet = new Pet
        {
            RescuerId = "r", Name = "Bantay", Species = PetSpecies.Dog, AgeMonths = null, AgeGroup = PetAgeGroup.Puppy,
            AgeInformation = AgeInformation.Unknown, Sex = PetSex.Male, Size = PetSize.Small, HealthStatus = "ok", Story = "s", Location = "x",
        };
        var form = new OwnerPetFormViewModel();
        form.CopyFrom(pet);

        Assert.Equal((PetSpecies.Dog, PetAgeGroup.Puppy, AgeInformation.Unknown, (int?)null), (form.Species!.Value, form.AgeGroup!.Value, form.AgeInformation!.Value, form.AgeMonths));
    }

    // ---- Create and Edit, as the controller runs them

    [Fact]
    public async Task Create_returns_the_form_with_an_error_for_a_puppy_that_is_a_cat_and_keeps_the_choices()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        await using var db = _database.CreateContext();
        var controller = MyPets(db, rescuer.Id);
        var form = OwnerForm(PetSpecies.Cat, PetAgeGroup.Puppy, AgeInformation.Estimated, 2);

        var result = await controller.Create(form);

        var model = Assert.IsType<OwnerPetFormViewModel>(Assert.IsType<ViewResult>(result).Model);
        Assert.False(controller.ModelState.IsValid);
        Assert.True(controller.ModelState.ContainsKey(nameof(PetFormViewModel.AgeGroup)));
        Assert.Equal((PetSpecies.Cat, PetAgeGroup.Puppy, AgeInformation.Estimated, (int?)2), (model.Species!.Value, model.AgeGroup!.Value, model.AgeInformation!.Value, model.AgeMonths));
        Assert.Empty(db.Pets);
    }

    [Fact]
    public async Task Edit_refuses_a_kitten_that_is_a_dog()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer); // a cat
        await using var db = _database.CreateContext();
        var controller = MyPets(db, rescuer.Id);
        var form = new OwnerPetFormViewModel();
        form.CopyFrom(await _database.GetPetAsync(pet.Id));
        form.Species = PetSpecies.Dog;
        form.AgeGroup = PetAgeGroup.Kitten;

        var result = await controller.Edit(pet.Id, form);

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState.ContainsKey(nameof(PetFormViewModel.AgeGroup)));
        Assert.Equal(PetSpecies.Cat, (await _database.GetPetAsync(pet.Id)).Species);
    }

    [Fact]
    public async Task Saving_an_unknown_age_stores_no_months_and_shows_the_stage()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        await using (var db = _database.CreateContext())
        {
            var form = new OwnerPetFormViewModel();
            form.CopyFrom(await _database.GetPetAsync(pet.Id));
            form.AgeGroup = PetAgeGroup.Kitten;
            form.AgeInformation = AgeInformation.Unknown;
            form.AgeMonths = 4;
            var controller = MyPets(db, rescuer.Id);

            Assert.IsType<RedirectToActionResult>(await controller.Edit(pet.Id, form));
        }

        var saved = await _database.GetPetAsync(pet.Id);
        Assert.Equal((PetAgeGroup.Kitten, AgeInformation.Unknown, (int?)null), (saved.AgeGroup, saved.AgeInformation, saved.AgeMonths));
        Assert.Equal("Cat · Kitten · Exact age unknown", PetAge.Describe(saved));
    }

    [Fact]
    public async Task An_age_group_that_does_not_fit_is_never_stored_even_past_the_form()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var details = TestDatabase.DetailsOf(await _database.GetPetAsync(pet.Id)) with { AgeGroup = PetAgeGroup.Puppy }; // a cat

        await using (var db = _database.CreateContext())
        {
            var version = (await _database.GetPetAsync(pet.Id)).RowVersion;
            await new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses).UpdateAsync(pet.Id, rescuer.Id, details, version);
        }

        Assert.Equal(PetAgeGroup.Unknown, (await _database.GetPetAsync(pet.Id)).AgeGroup);
    }

    private static PetFormViewModel Form(PetSpecies species, PetAgeGroup group, AgeInformation information, int? months) =>
        OwnerForm(species, group, information, months);

    private static OwnerPetFormViewModel OwnerForm(PetSpecies species, PetAgeGroup group, AgeInformation information, int? months) => new()
    {
        Name = "Bantay",
        Species = species,
        AgeGroup = group,
        AgeInformation = information,
        AgeMonths = months,
        Sex = PetSex.Male,
        Size = PetSize.Small,
        HealthStatus = "Healthy",
        Story = "Found near the market.",
        Region = "NCR (National Capital Region)",
        Province = "Second District",
        CityOrMunicipality = "Quezon City",
        Intent = OwnerPetFormViewModel.SubmitIntent,
    };

    internal static MyPetsController MyPets(Web.Data.ApplicationDbContext db, string userId, TestDatabase? database = null)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId), new Claim(ClaimTypes.Role, AppRoles.Rescuer)], "Test")),
        };
        return new MyPetsController(new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses, clock: database?.Clock), null!, null!)
        {
            ControllerContext = new ControllerContext(new ActionContext(http, new RouteData(), new ControllerActionDescriptor())),
            TempData = new TempDataDictionary(http, new NullTempData()),
        };
    }

    public void Dispose() => _database.Dispose();

    internal sealed class NullTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }
}
