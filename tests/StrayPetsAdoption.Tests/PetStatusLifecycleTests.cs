using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>How applications move a pet between Available, Pending and Adopted.</summary>
public class PetStatusLifecycleTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task First_pending_application_makes_the_pet_pending()
    {
        var (pet, adopter) = await ListedPetAndAdopterAsync();
        Assert.Equal(PetStatus.Available, (await _database.GetPetAsync(pet)).Status);

        Assert.Equal(ApplyResult.Success, await ApplyAsync(pet, adopter));

        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet)).Status);
        Assert.Equal(ApplicationStatus.Pending, await _database.GetApplicationStatusAsync(await _database.GetApplicationIdAsync(pet, adopter)));
    }

    [Fact]
    public async Task Withdrawing_the_last_pending_application_makes_the_pet_available_again()
    {
        var (pet, adopter) = await ListedPetAndAdopterAsync();
        await ApplyAsync(pet, adopter);
        var applicationId = await _database.GetApplicationIdAsync(pet, adopter);

        Assert.Equal(ApplicationChangeResult.Success, await WithdrawAsync(applicationId, adopter));

        Assert.Equal(ApplicationStatus.Withdrawn, await _database.GetApplicationStatusAsync(applicationId));
        Assert.Equal(PetStatus.Available, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Withdrawing_one_of_two_pending_applications_keeps_the_pet_pending()
    {
        var (pet, first) = await ListedPetAndAdopterAsync();
        var second = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await ApplyAsync(pet, first);
        await ApplyAsync(pet, second);

        await WithdrawAsync(await _database.GetApplicationIdAsync(pet, first), first);

        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Rejecting_the_last_pending_application_makes_the_pet_available_again()
    {
        var (pet, adopter, rescuer) = await ListedPetAdopterAndRescuerAsync();
        await ApplyAsync(pet, adopter);
        var applicationId = await _database.GetApplicationIdAsync(pet, adopter);

        await using var db = _database.CreateContext();
        Assert.Equal(ApplicationChangeResult.Success, await _database.Reviews(db).RejectAsync(applicationId, rescuer));

        Assert.Equal(ApplicationStatus.Rejected, await _database.GetApplicationStatusAsync(applicationId));
        Assert.Equal(PetStatus.Available, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Approving_adopts_the_pet_and_rejects_competing_applications()
    {
        var (pet, chosen, rescuer) = await ListedPetAdopterAndRescuerAsync();
        var other = (await _database.AddUserAsync(UserRole.Adopter)).Id;
        await ApplyAsync(pet, chosen);
        await ApplyAsync(pet, other);
        var chosenId = await _database.GetApplicationIdAsync(pet, chosen);
        var otherId = await _database.GetApplicationIdAsync(pet, other);

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplicationChangeResult.Success, await _database.Reviews(db).ApproveAsync(chosenId, rescuer));
        }

        Assert.Equal(PetStatus.Adopted, (await _database.GetPetAsync(pet)).Status);
        Assert.Equal(ApplicationStatus.Approved, await _database.GetApplicationStatusAsync(chosenId));
        Assert.Equal(ApplicationStatus.Rejected, await _database.GetApplicationStatusAsync(otherId));

        // Adopted is final: the rejected applicant cannot withdraw, and nobody can apply again.
        Assert.Equal(ApplicationChangeResult.NotPending, await WithdrawAsync(otherId, other));
        Assert.Equal(ApplyResult.PetAdopted, await ApplyAsync(pet, other));
        Assert.Equal(PetStatus.Adopted, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Only_the_owner_can_approve()
    {
        var (pet, adopter) = await ListedPetAndAdopterAsync();
        var stranger = (await _database.AddUserAsync(UserRole.Rescuer)).Id;
        await ApplyAsync(pet, adopter);

        await using var db = _database.CreateContext();
        var result = await _database.Reviews(db).ApproveAsync(await _database.GetApplicationIdAsync(pet, adopter), stranger);

        Assert.Equal(ApplicationChangeResult.NotFound, result);
        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet)).Status);
    }

    [Fact]
    public async Task Marking_reunited_closes_pet_and_pending_applications_with_notifications()
    {
        var (pet, adopter, rescuer) = await ListedPetAdopterAndRescuerAsync();
        var stranger = (await _database.AddUserAsync(UserRole.Rescuer)).Id;
        await ApplyAsync(pet, adopter);
        var appId = await _database.GetApplicationIdAsync(pet, adopter);

        await using (var db = _database.CreateContext())
        {
            var service = ManagePets(db);
            Assert.Equal(PetReuniteResult.NotFound, await service.MarkReunitedAsync(pet, stranger));
            Assert.Equal(PetReuniteResult.Reunited, await service.MarkReunitedAsync(pet, rescuer));
            Assert.Equal(PetReuniteResult.AlreadyClosed, await service.MarkReunitedAsync(pet, rescuer));
        }

        Assert.Equal(PetStatus.Reunited, (await _database.GetPetAsync(pet)).Status);
        Assert.Equal(ApplicationStatus.Rejected, await _database.GetApplicationStatusAsync(appId));
        Assert.Equal([(appId, false)], _database.Notifier.Rejections);
        Assert.Equal(ApplyResult.PetReunited, await ApplyAsync(pet, adopter));
    }

    [Fact]
    public async Task Adopted_or_removed_listings_cannot_be_marked_reunited()
    {
        var (adoptedPet, adopter, rescuer) = await ListedPetAdopterAndRescuerAsync();
        await ApplyAsync(adoptedPet, adopter);
        var appId = await _database.GetApplicationIdAsync(adoptedPet, adopter);
        var removedPet = (await _database.AddPetAsync((await _database.CreateContext().Users.FindAsync(rescuer))!, "Removed")).Id;

        await using (var db = _database.CreateContext())
        {
            Assert.Equal(ApplicationChangeResult.Success, await _database.Reviews(db).ApproveAsync(appId, rescuer));
            var petToRemove = await db.Pets.FindAsync(removedPet);
            petToRemove!.TryRemove("Moderation test");
            await db.SaveChangesAsync();
        }

        await using var verifyDb = _database.CreateContext();
        var service = ManagePets(verifyDb);
        Assert.Equal(PetReuniteResult.AlreadyClosed, await service.MarkReunitedAsync(adoptedPet, rescuer));
        Assert.Equal(PetReuniteResult.NotFound, await service.MarkReunitedAsync(removedPet, rescuer));
    }

    private async Task<(int Pet, string Adopter)> ListedPetAndAdopterAsync()
    {
        var (pet, adopter, _) = await ListedPetAdopterAndRescuerAsync();
        return (pet, adopter);
    }

    private async Task<(int Pet, string Adopter, string Rescuer)> ListedPetAdopterAndRescuerAsync()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        return (pet.Id, adopter.Id, rescuer.Id);
    }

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

    private PetManagementService ManagePets(Web.Data.ApplicationDbContext db) =>
        new(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier);

    public void Dispose() => _database.Dispose();
}
