using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// A pet's whole adoption lifecycle in one run, and the edges around it: withdrawing, re-applying after a rejection
/// or withdrawal, approval closing every competing application, and nothing reopening a closed adoption.
/// </summary>
public class AdoptionLifecycleEdgeCaseTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Available_pending_withdrawn_available_then_adopted()
    {
        var (pet, rescuer) = await ListedPetAsync();
        var maria = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var jose = (await _database.AddUserAsync(UserRole.Adopter)).Id;

        Assert.Equal(PetStatus.Available, await StatusAsync(pet));

        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, maria));
        Assert.Equal(PetStatus.Pending, await StatusAsync(pet));

        Assert.Equal(ApplicationChangeResult.Success, await WithdrawAsync(await _database.GetApplicationIdAsync(pet, maria), maria));
        Assert.Equal(PetStatus.Available, await StatusAsync(pet));

        // Maria changes her mind; Jose applies too. Rejecting Jose leaves Maria's application pending.
        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, maria));
        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, jose));
        var joseApplication = await _database.GetApplicationIdAsync(pet, jose);
        Assert.Equal(ApplicationChangeResult.Success, await RejectAsync(joseApplication, rescuer));
        Assert.Equal(PetStatus.Pending, await StatusAsync(pet));

        var mariaApplication = await _database.GetApplicationIdAsync(pet, maria);
        Assert.Equal(ApplicationChangeResult.Success, await ApproveAsync(mariaApplication, rescuer));

        Assert.Equal(PetStatus.Adopted, await StatusAsync(pet));
        Assert.Equal(ApplicationStatus.Approved, await _database.GetApplicationStatusAsync(mariaApplication));
        Assert.Equal(ApplicationStatus.Rejected, await _database.GetApplicationStatusAsync(joseApplication));
    }

    [Fact]
    public async Task Approval_rejects_every_competing_pending_application()
    {
        var (pet, rescuer) = await ListedPetAsync();
        var adopters = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
            Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, adopter));
            adopters.Add(adopter);
        }

        Assert.Equal(ApplicationChangeResult.Success, await ApproveAsync(await _database.GetApplicationIdAsync(pet, adopters[1]), rescuer));

        Assert.Equal(
            [ApplicationStatus.Rejected, ApplicationStatus.Approved, ApplicationStatus.Rejected],
            await Task.WhenAll(adopters.Select(async a => await _database.GetApplicationStatusAsync(await _database.GetApplicationIdAsync(pet, a)))));
    }

    [Fact]
    public async Task An_adopted_pet_takes_no_new_applications_even_from_rejected_applicants()
    {
        var (pet, rescuer) = await ListedPetAsync();
        var winner = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var other = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var newcomer = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await ApplyAsync(pet, winner);
        await ApplyAsync(pet, other);
        await ApproveAsync(await _database.GetApplicationIdAsync(pet, winner), rescuer);

        Assert.Equal(ApplyResult.PetAdopted, await ApplyAsync(pet, other));
        Assert.Equal(ApplyResult.PetAdopted, await ApplyAsync(pet, newcomer));
        Assert.Equal(PetStatus.Adopted, await StatusAsync(pet));
    }

    [Fact]
    public async Task Rejected_and_withdrawn_applicants_can_apply_again_while_the_pet_is_open()
    {
        var (pet, rescuer) = await ListedPetAsync();
        var rejected = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var withdrawn = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await ApplyAsync(pet, rejected);
        await ApplyAsync(pet, withdrawn);
        await RejectAsync(await _database.GetApplicationIdAsync(pet, rejected), rescuer);
        await WithdrawAsync(await _database.GetApplicationIdAsync(pet, withdrawn), withdrawn);
        Assert.Equal(PetStatus.Available, await StatusAsync(pet));

        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, rejected));
        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, withdrawn));
        Assert.Equal(ApplyResult.AlreadyPending, await ApplyAsync(pet, withdrawn));
        Assert.Equal(PetStatus.Pending, await StatusAsync(pet));
    }

    [Fact]
    public async Task Only_the_applicant_can_withdraw_and_only_while_pending()
    {
        var (pet, rescuer) = await ListedPetAsync();
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        var stranger = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await ApplyAsync(pet, adopter);
        var application = await _database.GetApplicationIdAsync(pet, adopter);

        Assert.NotEqual(ApplicationChangeResult.Success, await WithdrawAsync(application, stranger));
        Assert.Equal(ApplicationStatus.Pending, await _database.GetApplicationStatusAsync(application));

        await ApproveAsync(application, rescuer);
        Assert.NotEqual(ApplicationChangeResult.Success, await WithdrawAsync(application, adopter));
        Assert.Equal(ApplicationStatus.Approved, await _database.GetApplicationStatusAsync(application));
    }

    [Fact]
    public async Task A_decided_application_cannot_be_decided_again()
    {
        var (pet, rescuer) = await ListedPetAsync();
        var adopter = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await ApplyAsync(pet, adopter);
        var application = await _database.GetApplicationIdAsync(pet, adopter);
        await RejectAsync(application, rescuer);

        Assert.NotEqual(ApplicationChangeResult.Success, await ApproveAsync(application, rescuer));
        Assert.Equal(ApplicationStatus.Rejected, await _database.GetApplicationStatusAsync(application));
        Assert.Equal(PetStatus.Available, await StatusAsync(pet));
    }

    private async Task<(int Pet, string Rescuer)> ListedPetAsync()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        return ((await _database.AddPetAsync(rescuer)).Id, rescuer.Id);
    }

    private async Task<PetStatus> StatusAsync(int pet) => (await _database.GetPetAsync(pet)).Status;

    private async Task<ApplyResult> ApplyAsync(int petId, string adopterId)
    {
        await using var db = _database.CreateContext();
        return await _database.Applications(db).ApplyAsync(petId, adopterId, Samples.Application);
    }

    private async Task<ApplicationChangeResult> WithdrawAsync(int applicationId, string adopterId)
    {
        await using var db = _database.CreateContext();
        return await _database.Applications(db).WithdrawAsync(applicationId, adopterId);
    }

    private async Task<ApplicationChangeResult> ApproveAsync(int applicationId, string rescuerId)
    {
        await using var db = _database.CreateContext();
        return await _database.Reviews(db).ApproveAsync(applicationId, rescuerId);
    }

    private async Task<ApplicationChangeResult> RejectAsync(int applicationId, string rescuerId)
    {
        await using var db = _database.CreateContext();
        return await _database.Reviews(db).RejectAsync(applicationId, rescuerId);
    }

    public void Dispose() => _database.Dispose();
}
