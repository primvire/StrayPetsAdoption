using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// Suspension ends sessions that are already open, and an administrator's removal takes a listing off every
/// public place: search, the home carousel, the feed's foster and featured-rescuer rails, and new applications.
/// </summary>
public class SuspensionAndListingRemovalTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Suspending_a_member_rejects_the_session_they_already_have()
    {
        using var host = new AccountTestHost(_database);
        var member = await host.CreateUserAsync("signed-in@test.example");
        using (var scope = host.Scope())
        {
            // Confirmed, so the only thing that can end the session below is the suspension.
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await users.FindByIdAsync(member.Id);
            user!.EmailConfirmed = true;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }

        var cookie = await host.PrincipalForAsync(member.Id); // what their open session carries

        using (var scope = host.Scope())
        {
            var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            Assert.NotNull(await signIn.ValidateSecurityStampAsync(cookie));
        }

        using (var scope = host.Scope())
        {
            var moderation = new UserModerationService(
                scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
                scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
                _database.Notifier);
            Assert.Equal(ModerationResult.Success, await moderation.SuspendAsync(member.Id, _database.Admin.Id, "Spam"));
        }

        using (var scope = host.Scope())
        {
            var signIn = scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>();
            Assert.Null(await signIn.ValidateSecurityStampAsync(cookie));
            var user = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(member.Id);
            Assert.False(await signIn.CanSignInAsync(user!));
        }
    }

    [Fact]
    public async Task A_suspension_alone_ends_the_session_even_without_a_new_security_stamp()
    {
        // The admin flow above also changes the security stamp. This checks the second line of defence on its own:
        // ApplicationSignInManager refuses a suspended member on every request, whatever the stamp says.
        using var host = new AccountTestHost(_database);
        var member = await host.CreateUserAsync("stamp-kept@test.example");
        await using (var db = _database.CreateContext())
        {
            var user = await db.Users.SingleAsync(u => u.Id == member.Id);
            user.EmailConfirmed = true;
            await db.SaveChangesAsync();
        }

        var cookie = await host.PrincipalForAsync(member.Id);
        await using (var db = _database.CreateContext())
        {
            var user = await db.Users.SingleAsync(u => u.Id == member.Id);
            var stamp = user.SecurityStamp;
            Assert.True(user.TrySuspend("Spam"));
            await db.SaveChangesAsync();
            Assert.Equal(stamp, (await db.Users.AsNoTracking().SingleAsync(u => u.Id == member.Id)).SecurityStamp);
        }

        using var scope = host.Scope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>().ValidateSecurityStampAsync(cookie));
    }

    [Fact]
    public async Task Reinstating_lets_the_member_sign_in_again()
    {
        using var host = new AccountTestHost(_database);
        var member = await host.CreateUserAsync("returning@test.example");
        using (var scope = host.Scope())
        {
            var moderation = new UserModerationService(
                scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
                scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
                _database.Notifier);
            await moderation.SuspendAsync(member.Id, _database.Admin.Id, "Spam");
            Assert.Equal(ModerationResult.Success, await moderation.ReinstateAsync(member.Id, _database.Admin.Id, "Appeal accepted"));
        }

        using var check = host.Scope();
        var user = await check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(member.Id);
        user!.EmailConfirmed = true; // the test account skipped email confirmation
        Assert.True(await check.ServiceProvider.GetRequiredService<SignInManager<ApplicationUser>>().CanSignInAsync(user));
    }

    [Fact]
    public async Task A_removed_listing_leaves_search_the_carousel_and_the_feed_rails_until_restored()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer, "Bantay");
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == pet.Id)).SetFosterNeeded(true, hasPendingApplications: false);
            await db.SaveChangesAsync();
        }

        Assert.True(await IsEverywhereAsync(pet.Id, rescuer.Id));

        Assert.Equal(ModerationResult.Success, await ModerateAsync(m => m.RemoveAsync(pet.Id, _database.Admin.Id, "Duplicate listing")));
        Assert.True(await IsNowhereAsync(pet.Id, rescuer.Id));
        var removed = await _database.GetPetAsync(pet.Id);
        Assert.True(removed.IsRemovedByAdmin);
        Assert.Equal("Duplicate listing", removed.ModerationNote); // shown to the owner

        Assert.Equal(ModerationResult.Success, await ModerateAsync(m => m.RestoreAsync(pet.Id, _database.Admin.Id, "Owner fixed it")));
        Assert.True(await IsEverywhereAsync(pet.Id, rescuer.Id));
        Assert.Null((await _database.GetPetAsync(pet.Id)).ModerationNote);
    }

    [Fact]
    public async Task Nobody_can_apply_for_a_removed_listing()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var pet = await _database.AddPetAsync(rescuer);
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        await ModerateAsync(m => m.RemoveAsync(pet.Id, _database.Admin.Id, "Fake listing"));

        await using var db = _database.CreateContext();
        Assert.Equal(ApplyResult.PetNotFound, await _database.Applications(db).ApplyAsync(pet.Id, adopter.Id, Samples.Application));
    }

    [Fact]
    public async Task A_suspended_owners_listings_leave_the_feed_rails()
    {
        var owner = await _database.AddUserAsync(UserRole.Rescuer, suspended: true);
        var pet = await _database.AddPetAsync(owner);
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == pet.Id)).SetFosterNeeded(true, hasPendingApplications: false);
            await db.SaveChangesAsync();
        }

        Assert.True(await IsNowhereAsync(pet.Id, owner.Id));
    }

    private async Task<bool> IsEverywhereAsync(int petId, string rescuerId)
    {
        var (search, latest, foster, featured) = await PlacesAsync(rescuerId);
        return search.Contains(petId) && latest.Contains(petId) && foster.Contains(petId) && featured;
    }

    private async Task<bool> IsNowhereAsync(int petId, string rescuerId)
    {
        var (search, latest, foster, featured) = await PlacesAsync(rescuerId);
        return !search.Contains(petId) && !latest.Contains(petId) && !foster.Contains(petId) && !featured;
    }

    /// <summary>Every public place a listing can show: Browse, the home carousel and the feed's two rails.</summary>
    private async Task<(List<int> Search, List<int> Latest, List<int> Foster, bool Featured)> PlacesAsync(string rescuerId)
    {
        await using var db = _database.CreateContext();
        var catalog = new PetCatalogService(db);
        return (
            (await catalog.SearchAsync(new PetSearchCriteria())).Items.Select(p => p.Id).ToList(),
            (await catalog.LatestAsync(10)).Select(p => p.Id).ToList(),
            (await catalog.NeedingFosterAsync(10)).Select(p => p.Id).ToList(),
            (await catalog.FeaturedRescuersAsync(10)).Any(f => f.User.Id == rescuerId));
    }

    private async Task<ModerationResult> ModerateAsync(Func<ListingModerationService, Task<ModerationResult>> action)
    {
        await using var db = _database.CreateContext();
        return await action(new ListingModerationService(db, new NoPhotoStorage(), TestDatabase.Addresses, _database.Notifier));
    }

    public void Dispose() => _database.Dispose();
}
