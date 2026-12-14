using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>Optimistic concurrency on pets, and the global filter that hides removed listings.</summary>
public class ConcurrencyAndVisibilityTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Saving_a_pet_with_an_old_version_fails()
    {
        var pet = await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer));
        await using var first = _database.CreateContext();
        await using var second = _database.CreateContext();
        var a = await first.Pets.SingleAsync(p => p.Id == pet.Id);
        var b = await second.Pets.SingleAsync(p => p.Id == pet.Id);

        a.Name = "First";
        await first.SaveChangesAsync();
        b.Name = "Second";

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());
        Assert.Equal("First", (await _database.GetPetAsync(pet.Id)).Name);
    }

    [Fact]
    public async Task Owner_edit_from_a_stale_form_is_refused_and_a_current_one_is_saved()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var formVersion = (await _database.GetPetAsync(pet.Id)).RowVersion;

        // Someone else changes the listing after the form was opened.
        await using (var db = _database.CreateContext())
        {
            var result = await Owner(db).UpdateAsync(pet.Id, rescuer.Id, TestDatabase.DetailsOf(pet, "Other change"), formVersion);
            Assert.Equal(pet.Id, result.PetId);
        }

        await using (var db = _database.CreateContext())
        {
            var stale = await Owner(db).UpdateAsync(pet.Id, rescuer.Id, TestDatabase.DetailsOf(pet, "Stale"), formVersion);
            Assert.True(stale.IsConflict);
        }

        Assert.Equal("Other change", (await _database.GetPetAsync(pet.Id)).Name);

        var current = (await _database.GetPetAsync(pet.Id)).RowVersion;
        await using (var db = _database.CreateContext())
        {
            var result = await Owner(db).UpdateAsync(pet.Id, rescuer.Id, TestDatabase.DetailsOf(pet, "Current"), current);
            Assert.False(result.IsConflict);
        }

        Assert.Equal("Current", (await _database.GetPetAsync(pet.Id)).Name);
    }

    [Fact]
    public async Task A_status_change_makes_an_open_edit_form_stale()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var formVersion = (await _database.GetPetAsync(pet.Id)).RowVersion;
        var adopter = await _database.AddUserAsync(UserRole.Adopter);

        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application);
        }

        await using (var db = _database.CreateContext())
        {
            var result = await Owner(db).UpdateAsync(pet.Id, rescuer.Id, TestDatabase.DetailsOf(pet, "Stale"), formVersion);
            Assert.True(result.IsConflict);
        }

        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet.Id)).Status);
    }

    [Fact]
    public async Task Admin_edit_from_a_stale_form_is_refused()
    {
        var pet = await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer));
        var admin = _database.Admin;
        var formVersion = (await _database.GetPetAsync(pet.Id)).RowVersion;
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == pet.Id)).Name = "Changed by owner";
            await db.SaveChangesAsync();
        }

        await using (var db = _database.CreateContext())
        {
            var edit = new ListingEdit(TestDatabase.DetailsOf(pet, "Admin"), ModerationNote: null, RemovePhotoIds: [], formVersion);
            var result = await new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier).EditAsync(pet.Id, admin.Id, edit, "Typo");
            Assert.Equal(ModerationResult.Conflict, result);
        }

        Assert.Equal("Changed by owner", (await _database.GetPetAsync(pet.Id)).Name);
    }

    [Fact]
    public async Task Removed_listing_is_hidden_from_the_public_but_not_from_its_owner_adopters_or_admins()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        var admin = _database.Admin;
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application);
        }

        await using (var db = _database.CreateContext())
        {
            var removed = await new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier).RemoveAsync(pet.Id, admin.Id, "Duplicate");
            Assert.Equal(ModerationResult.Success, removed);
        }

        await using var context = _database.CreateContext();
        var catalog = new PetCatalogService(context);

        // Public: the filter hides it everywhere, including a plain query.
        Assert.Empty((await catalog.SearchAsync(new PetSearchCriteria())).Items);
        Assert.Null(await catalog.FindAsync(pet.Id, viewerId: null));
        Assert.Null(await catalog.FindAsync(pet.Id, viewerId: adopter.Id));
        Assert.False(await context.Pets.AnyAsync(p => p.Id == pet.Id));
        Assert.Equal(ApplyResult.PetNotFound, await _database.Applications(context).CheckAsync(pet.Id, adopter.Id));

        // Owner: still listed, viewable, editable and reviewable.
        Assert.NotNull(await catalog.FindAsync(pet.Id, viewerId: rescuer.Id));
        Assert.Contains(await Owner(context).ListAsync(rescuer.Id), p => p.Id == pet.Id && p.IsRemovedByAdmin);
        Assert.NotNull(await Owner(context).FindEditableAsync(pet.Id, rescuer.Id));
        Assert.NotNull(await _database.Reviews(context).FindPetWithApplicationsAsync(pet.Id, rescuer.Id));

        // Adopter: the application stays in their history.
        var history = await _database.Applications(context).ListAsync(adopter.Id);
        Assert.Contains(history, a => a.PetId == pet.Id && a.Pet!.Name == pet.Name);

        // Admin: listed and found.
        var admins = new ListingModerationService(context, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier);
        Assert.Contains((await admins.SearchAsync(search: null, removedOnly: true, pageNumber: 1)).Items, p => p.Id == pet.Id);
        Assert.NotNull(await admins.FindAsync(pet.Id));
    }

    [Fact]
    public async Task Owner_can_still_reject_but_not_approve_applications_for_a_removed_listing()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var first = await _database.AddUserAsync(UserRole.Adopter);
        var second = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            var applications = _database.Applications(db);
            await applications.ApplyAsync(pet.Id, first.Id, Samples.Application);
            await applications.ApplyAsync(pet.Id, second.Id, Samples.Application);
        }

        await using (var db = _database.CreateContext())
        {
            await new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier).RemoveAsync(pet.Id, _database.Admin.Id, "Check");
        }

        await using (var db = _database.CreateContext())
        {
            var reviews = _database.Reviews(db);
            Assert.Equal(ApplicationChangeResult.PetUnavailable,
                await reviews.ApproveAsync(await _database.GetApplicationIdAsync(pet.Id, first.Id), rescuer.Id));
            Assert.Equal(ApplicationChangeResult.Success,
                await reviews.RejectAsync(await _database.GetApplicationIdAsync(pet.Id, second.Id), rescuer.Id));
        }

        Assert.Equal(PetStatus.Pending, (await _database.GetPetAsync(pet.Id)).Status);
    }

    [Fact]
    public async Task Restored_listing_is_public_again()
    {
        var pet = await _database.AddPetAsync(await _database.AddUserAsync(UserRole.Rescuer));
        var admin = _database.Admin;
        await using (var db = _database.CreateContext())
        {
            var admins = new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier);
            await admins.RemoveAsync(pet.Id, admin.Id, "Check");
            Assert.Equal(ModerationResult.Success, await admins.RestoreAsync(pet.Id, admin.Id, "Fine"));
        }

        await using var context = _database.CreateContext();
        Assert.Single((await new PetCatalogService(context).SearchAsync(new PetSearchCriteria())).Items);
    }

    [Fact]
    public async Task Owner_can_archive_an_admin_removed_listing_with_pending_applications()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application);
        }

        await using (var db = _database.CreateContext())
        {
            await new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier)
                .RemoveAsync(pet.Id, _database.Admin.Id, "Policy violation");
        }

        var applicationId = await _database.GetApplicationIdAsync(pet.Id, adopter.Id);
        await using (var db = _database.CreateContext())
        {
            var manager = new PetManagementService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier);
            Assert.Equal(PetDeleteResult.Archived, await manager.DeleteAsync(pet.Id, rescuer.Id));
        }

        var archived = await _database.GetPetAsync(pet.Id);
        Assert.True(archived.IsArchived);
        Assert.Equal(PetStatus.Available, archived.Status);
        Assert.Equal(ApplicationStatus.Rejected, await _database.GetApplicationStatusAsync(applicationId));
        Assert.Contains((applicationId, false), _database.Notifier.Rejections);
    }

    private static PetManagementService Owner(ApplicationDbContext db) => new(db, new NoPhotoStorage(), TestDatabase.Addresses);

    public void Dispose() => _database.Dispose();
}
