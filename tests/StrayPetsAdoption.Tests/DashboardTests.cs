using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Dashboards;
using StrayPetsAdoption.Web.Services.Guides;

namespace StrayPetsAdoption.Tests;

/// <summary>The rescuer and admin status cards, and the How to adopt content.</summary>
public class DashboardTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Rescuer_summary_counts_what_is_waiting()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var cat = await _database.AddPetAsync(rescuer);
        await _database.AddPetAsync(rescuer, "Muning");
        var dog = await _database.AddPetAsync(rescuer, "Bantay");
        var adopter = await _database.AddUserAsync(UserRole.Adopter);
        await using (var db = _database.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE Pets SET Species = 'Dog' WHERE Id = {0}", dog.Id);
            await _database.Applications(db).ApplyAsync(cat.Id, adopter.Id, Samples.Application);
            await _database.Applications(db).ApplyAsync(dog.Id, adopter.Id, Samples.Application);
        }

        await using var context = _database.CreateContext();
        var summary = await Dashboards(context).ForRescuerAsync(rescuer.Id);
        Assert.Equal(new RescuerSummary(PendingApplications: 2, UnreadMessages: 0, AvailableCats: 1), summary);
        Assert.True(summary.NeedsAction);
        Assert.False((await Dashboards(context).ForRescuerAsync(adopter.Id)).NeedsAction);
    }

    [Fact]
    public async Task Admin_summary_counts_suspensions_and_active_listings()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var open = await _database.AddPetAsync(rescuer, "Open");
        var adopted = await _database.AddPetAsync(rescuer, "Adopted");
        var suspended = await _database.AddUserAsync(UserRole.Rescuer, suspended: true);
        await _database.AddPetAsync(suspended, "Hidden");
        await using (var db = _database.CreateContext())
        {
            (await db.Pets.SingleAsync(p => p.Id == adopted.Id)).MarkAdopted();
            await db.SaveChangesAsync();
        }

        await using var context = _database.CreateContext();
        Assert.Equal(new AdminSummary(SuspendedUsers: 1, ActiveListings: 1), await Dashboards(context).ForAdminAsync());
        Assert.NotEqual(0, open.Id);
    }

    [Fact]
    public void The_guide_content_is_complete()
    {
        Assert.Equal(6, AdoptionGuide.Steps.Count);
        Assert.True(AdoptionGuide.Readiness.Count >= 6);
        Assert.Equal(AdoptionGuide.Readiness.Count, AdoptionGuide.Readiness.Select(r => r.Id).Distinct().Count());
        Assert.Contains(AdoptionGuide.CareTips, t => t.Topic.Contains("Kapon"));
        Assert.Contains(AdoptionGuide.CareTips, t => t.Topic.Contains("Indoor"));
        Assert.DoesNotContain(AdoptionGuide.Steps, s => s.Title.Contains("Happy Tail") || s.Text.Contains("Happy Tail"));
    }

    private DashboardService Dashboards(ApplicationDbContext db) =>
        new(db, new ChatService(db, new NoPhotoStorage(), _database.Notifier, _database.Clock));

    public void Dispose() => _database.Dispose();
}
