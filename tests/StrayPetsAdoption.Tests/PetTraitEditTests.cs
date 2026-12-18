using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Areas.Admin.ViewModels;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.ViewModels.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// Editing a listing's personality traits the way the Edit form does: the saved traits fill the checkboxes, the
/// rescuer or an administrator changes them, and the new set is what the database holds afterwards.
/// </summary>
public class PetTraitEditTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Saved_traits_fill_the_form_and_edits_replace_them()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await PetWithTraitsAsync(rescuer, PersonalityTraits.Playful | PersonalityTraits.Shy);

        var form = await OpenEditFormAsync(pet.Id);
        Assert.Equal([PersonalityTraits.Playful, PersonalityTraits.Shy], form.Traits);

        // Untick Shy, tick Calm and Curious, as the checkboxes would post them.
        form.Traits = [PersonalityTraits.Playful, PersonalityTraits.Calm, PersonalityTraits.Curious];
        await SaveAsync(rescuer.Id, pet.Id, form);

        Assert.Equal(
            PersonalityTraits.Playful | PersonalityTraits.Calm | PersonalityTraits.Curious,
            (await _database.GetPetAsync(pet.Id)).PersonalityTraits);
        Assert.Equal([PersonalityTraits.Playful, PersonalityTraits.Calm, PersonalityTraits.Curious], (await OpenEditFormAsync(pet.Id)).Traits);
    }

    [Fact]
    public async Task Unticking_every_trait_clears_them()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await PetWithTraitsAsync(rescuer, PersonalityTraits.Vocal | PersonalityTraits.Energetic);

        var form = await OpenEditFormAsync(pet.Id);
        form.Traits = []; // no Traits field is posted when no box is ticked
        await SaveAsync(rescuer.Id, pet.Id, form);

        Assert.Equal(PersonalityTraits.None, (await _database.GetPetAsync(pet.Id)).PersonalityTraits);
    }

    [Fact]
    public async Task Editing_other_fields_keeps_the_traits()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await PetWithTraitsAsync(rescuer, PersonalityTraits.LapCat | PersonalityTraits.Independent);

        var form = await OpenEditFormAsync(pet.Id);
        form.Story = "Now sleeps through the night.";
        await SaveAsync(rescuer.Id, pet.Id, form);

        var saved = await _database.GetPetAsync(pet.Id);
        Assert.Equal(PersonalityTraits.LapCat | PersonalityTraits.Independent, saved.PersonalityTraits);
        Assert.Equal("Now sleeps through the night.", saved.Story);
    }

    [Fact]
    public async Task Administrators_edit_traits_through_the_same_form()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await PetWithTraitsAsync(rescuer, PersonalityTraits.Affectionate);

        var form = new ListingEditViewModel { Reason = "Owner asked by email" };
        form.CopyFrom(await _database.GetPetAsync(pet.Id));
        form.Traits = [PersonalityTraits.Affectionate, PersonalityTraits.Energetic];
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ModerationResult.Success, await new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier)
                .EditAsync(pet.Id, _database.Admin.Id, form.ToEdit(), form.Reason));
        }

        Assert.Equal(PersonalityTraits.Affectionate | PersonalityTraits.Energetic, (await _database.GetPetAsync(pet.Id)).PersonalityTraits);
    }

    [Fact]
    public void Every_trait_has_a_species_neutral_name()
    {
        // Traits apply to cats and dogs alike, so no option is named for one species.
        var names = PetDisplay.AllTraits.Select(t => PetDisplay.Name(t)).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.DoesNotContain(names, n => n.Contains("cat", StringComparison.OrdinalIgnoreCase) || n.Contains("dog", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Lap pet", names);
        Assert.Contains("Loyal", names);
        Assert.Contains("Protective", names);
        Assert.Contains("Gentle", names);
        Assert.Contains("Friendly", names);
        Assert.Contains("Obedient", names);
        Assert.Contains("Food-motivated", names);
        Assert.Contains("Clingy", names);
        Assert.Contains("Easily startled", names);
    }

    private async Task<Web.Models.Entities.Pet> PetWithTraitsAsync(Web.Models.Entities.ApplicationUser rescuer, PersonalityTraits traits)
    {
        var pet = await _database.AddPetAsync(rescuer);
        var form = await OpenEditFormAsync(pet.Id);
        form.Traits = PetDisplay.AllTraits.Where(t => traits.HasFlag(t)).ToList();
        await SaveAsync(rescuer.Id, pet.Id, form);
        return pet;
    }

    /// <summary>What MyPets/Edit (GET) puts in the form.</summary>
    private async Task<OwnerPetFormViewModel> OpenEditFormAsync(int petId)
    {
        var form = new OwnerPetFormViewModel();
        form.CopyFrom(await _database.GetPetAsync(petId));
        return form;
    }

    /// <summary>What MyPets/Edit (POST) does with a valid form.</summary>
    private async Task SaveAsync(string rescuerId, int petId, OwnerPetFormViewModel form)
    {
        await using var db = _database.CreateContext();
        var result = await new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses)
            .UpdateAsync(petId, rescuerId, form.ToDetails(), form.GetRowVersion(), form.FosterNeeded);
        Assert.Equal(petId, result.PetId);
    }

    public void Dispose() => _database.Dispose();
}
