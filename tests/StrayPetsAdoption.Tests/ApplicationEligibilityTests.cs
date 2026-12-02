using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;

namespace StrayPetsAdoption.Tests;

/// <summary>Who may apply, and the database rules behind it.</summary>
public class ApplicationEligibilityTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task A_second_pending_application_for_the_same_pet_is_refused()
    {
        var (pet, adopter, _) = await SetUpAsync();
        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, adopter));

        Assert.Equal(ApplyResult.AlreadyPending, await ApplyAsync(pet, adopter));
        Assert.Equal(1, await CountApplicationsAsync(pet, adopter));
    }

    [Fact]
    public async Task Adopter_can_apply_again_after_withdrawing()
    {
        var (pet, adopter, _) = await SetUpAsync();
        await ApplyAsync(pet, adopter);
        await using (var db = _database.CreateContext())
        {
            await new AdopterApplicationService(db).WithdrawAsync(await _database.GetApplicationIdAsync(pet, adopter), adopter);
        }

        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, adopter));
        Assert.Equal(2, await CountApplicationsAsync(pet, adopter));
        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Adopter_can_apply_again_after_a_rejection()
    {
        var (pet, adopter, rescuer) = await SetUpAsync();
        await ApplyAsync(pet, adopter);
        await using (var db = _database.CreateContext())
        {
            await new ApplicationReviewService(db).RejectAsync(await _database.GetApplicationIdAsync(pet, adopter), rescuer);
        }

        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, adopter));
        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Rescuer_cannot_adopt_their_own_pet()
    {
        var (pet, _, rescuer) = await SetUpAsync();

        Assert.Equal(ApplyResult.OwnPet, await ApplyAsync(pet, rescuer));
        Assert.Equal(PetStatus.Available, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Unverified_and_suspended_adopters_cannot_apply()
    {
        var (pet, _, _) = await SetUpAsync();
        var unverified = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        var suspended = await _database.AddUserAsync(UserRole.Adopter, suspended: true);

        Assert.Equal(ApplyResult.AdopterNotVerified, await ApplyAsync(pet, unverified.Id));
        Assert.Equal(ApplyResult.AdopterNotVerified, await ApplyAsync(pet, suspended.Id));
    }

    [Fact]
    public async Task Database_allows_only_one_pending_application_per_adopter_and_pet()
    {
        var (pet, adopter, _) = await SetUpAsync();
        await using var db = _database.CreateContext();
        db.AdoptionApplications.Add(NewApplication(pet, adopter));
        db.AdoptionApplications.Add(NewApplication(pet, adopter));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_allows_only_one_approved_application_per_pet()
    {
        var (pet, first, _) = await SetUpAsync();
        var second = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await using var db = _database.CreateContext();
        var a = NewApplication(pet, first);
        var b = NewApplication(pet, second);
        a.TryApprove();
        b.TryApprove();
        db.AdoptionApplications.AddRange(a, b);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    private async Task<(int Pet, string Adopter, string Rescuer)> SetUpAsync()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        return (pet.Id, adopter.Id, rescuer.Id);
    }

    private async Task<ApplyResult> ApplyAsync(int petId, string adopterId)
    {
        await using var db = _database.CreateContext();
        return await new AdopterApplicationService(db).ApplyAsync(petId, adopterId, Samples.Application);
    }

    private async Task<int> CountApplicationsAsync(int petId, string adopterId)
    {
        await using var db = _database.CreateContext();
        return await db.AdoptionApplications.CountAsync(a => a.PetId == petId && a.AdopterId == adopterId);
    }

    private static AdoptionApplication NewApplication(int petId, string adopterId) => new()
    {
        PetId = petId,
        AdopterId = adopterId,
        Reason = "Reason",
        LivingSituation = "House",
        ContactNumber = "09171234567",
    };

    public void Dispose() => _database.Dispose();
}
