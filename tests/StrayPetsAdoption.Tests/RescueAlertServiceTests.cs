using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.RescueAlerts;

namespace StrayPetsAdoption.Tests;

public class RescueAlertServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Anonymous_user_can_create_rescue_alert_as_open()
    {
        int createdId;
        await using (var db = _database.CreateContext())
        {
            var service = new RescueAlertService(db, new NoPhotoStorage());
            var result = await service.CreateAsync(
                new CreateRescueAlertInput(
                    Species: "Cat",
                    Urgency: RescueAlertUrgency.Critical,
                    ConditionSummary: "Limping kitten near gate",
                    Description: "Small orange kitten cannot put weight on its back leg.",
                    City: "Quezon City",
                    Barangay: "Commonwealth",
                    Landmark: "Beside the bakery near North Susana gate",
                    ReporterName: "Alex",
                    GuardianContact: "09171234567",
                    Photo: null),
                reportedByUserId: null);

            Assert.True(result.Succeeded);
            Assert.NotNull(result.Alert);
            Assert.Equal(RescueAlertStatus.Open, result.Alert!.Status);
            Assert.Equal("Cat", result.Alert.Species);
            createdId = result.Alert.Id;
        }

        await using var readDb = _database.CreateContext();
        var saved = await readDb.RescueAlerts.AsNoTracking().SingleAsync(a => a.Id == createdId);
        Assert.Null(saved.ReportedByUserId);
        Assert.Equal("Quezon City", saved.City);
        Assert.Equal("09171234567", saved.GuardianContact);
    }

    [Fact]
    public async Task Verified_responder_can_claim_open_alert_and_double_claim_is_rejected()
    {
        var rescuer1 = await _database.AddUserAsync(UserRole.Rescuer);
        var rescuer2 = await _database.AddUserAsync(UserRole.Rescuer);

        int alertId;
        await using (var db = _database.CreateContext())
        {
            var service = new RescueAlertService(db, new NoPhotoStorage());
            var created = await service.CreateAsync(
                new CreateRescueAlertInput(
                    "Dog", RescueAlertUrgency.Urgent, "Stray dog with wound",
                    "Friendly brown aspin sitting by the sari-sari store.",
                    "Manila", null, " corner Taft Ave", null, null, null),
                null);
            alertId = created.Alert!.Id;
        }

        await using (var db = _database.CreateContext())
        {
            var service = new RescueAlertService(db, new NoPhotoStorage());
            var claim1 = await service.ClaimAsync(alertId, rescuer1.Id);
            Assert.True(claim1.Succeeded);

            var claim2 = await service.ClaimAsync(alertId, rescuer2.Id);
            Assert.False(claim2.Succeeded);
        }

        await using var readDb = _database.CreateContext();
        var alert = await readDb.RescueAlerts.AsNoTracking().SingleAsync(a => a.Id == alertId);
        Assert.Equal(RescueAlertStatus.InProgress, alert.Status);
        Assert.Equal(rescuer1.Id, alert.ClaimedByUserId);
        Assert.NotNull(alert.ClaimedAt);
    }

    [Fact]
    public async Task Claiming_responder_or_admin_can_resolve_alert_as_rescued_or_closed()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var otherRescuer = await _database.AddUserAsync(UserRole.Rescuer);
        var admin = _database.Admin;

        int alert1Id;
        int alert2Id;
        await using (var db = _database.CreateContext())
        {
            var service = new RescueAlertService(db, new NoPhotoStorage());
            alert1Id = (await service.CreateAsync(
                new CreateRescueAlertInput("Cat", RescueAlertUrgency.Urgent, "Trapped kitten", "Under parked van", "Pasig", null, "Kapitolyo", null, null, null),
                null)).Alert!.Id;
            alert2Id = (await service.CreateAsync(
                new CreateRescueAlertInput("Dog", RescueAlertUrgency.Low, "Lost puppy", "Sitting outside gate", "Makati", null, "Poblacion", null, null, null),
                null)).Alert!.Id;
            Assert.True((await service.ClaimAsync(alert1Id, rescuer.Id)).Succeeded);
            Assert.True((await service.ClaimAsync(alert2Id, rescuer.Id)).Succeeded);
        }

        await using (var db = _database.CreateContext())
        {
            var service = new RescueAlertService(db, new NoPhotoStorage());

            var unauthorized = await service.ResolveAsync(alert1Id, otherRescuer.Id, isAdmin: false, RescueAlertStatus.Rescued, "Attempt");
            Assert.False(unauthorized.Succeeded);

            var resolvedByClaimer = await service.ResolveAsync(alert1Id, rescuer.Id, isAdmin: false, RescueAlertStatus.Rescued, "Brought to vet clinic.");
            Assert.True(resolvedByClaimer.Succeeded);

            var closedByAdmin = await service.ResolveAsync(alert2Id, admin.Id, isAdmin: true, RescueAlertStatus.Closed, "Resolved by admin.");
            Assert.True(closedByAdmin.Succeeded);
        }

        await using var readDb = _database.CreateContext();
        var a1 = await readDb.RescueAlerts.AsNoTracking().SingleAsync(a => a.Id == alert1Id);
        var a2 = await readDb.RescueAlerts.AsNoTracking().SingleAsync(a => a.Id == alert2Id);
        Assert.Equal(RescueAlertStatus.Rescued, a1.Status);
        Assert.NotNull(a1.ResolvedAt);
        Assert.Equal("Brought to vet clinic.", a1.ResolutionNotes);
        Assert.Equal(RescueAlertStatus.Closed, a2.Status);
        Assert.NotNull(a2.ResolvedAt);
    }

    [Fact]
    public async Task ListActive_returns_only_open_and_in_progress_alerts_prioritized_by_urgency()
    {
        var rescuer = await _database.AddUserAsync(UserRole.Rescuer);

        await using (var db = _database.CreateContext())
        {
            var service = new RescueAlertService(db, new NoPhotoStorage());
            var low = (await service.CreateAsync(new CreateRescueAlertInput("Dog", RescueAlertUrgency.Low, "Low alert", "Details", "Pasig", null, "Gate", null, null, null), null)).Alert!.Id;
            var critical = (await service.CreateAsync(new CreateRescueAlertInput("Cat", RescueAlertUrgency.Critical, "Critical alert", "Details", "Quezon City", null, "Gate", null, null, null), null)).Alert!.Id;
            var closed = (await service.CreateAsync(new CreateRescueAlertInput("Cat", RescueAlertUrgency.Urgent, "Closed alert", "Details", "Manila", null, "Gate", null, null, null), null)).Alert!.Id;

            Assert.True((await service.ClaimAsync(low, rescuer.Id)).Succeeded);
            Assert.True((await service.ResolveAsync(closed, rescuer.Id, isAdmin: false, RescueAlertStatus.Rescued, "Safe")).Succeeded);

            var active = await service.ListActiveAsync(10);
            Assert.Equal(2, active.Count);
            Assert.Equal(critical, active[0].Id);
            Assert.Equal(low, active[1].Id);
        }
    }

    [Fact]
    public async Task Duplicate_alert_within_30_minutes_is_rejected_and_stale_open_alerts_expire()
    {
        await using (var db = _database.CreateContext())
        {
            var service = new RescueAlertService(db, new NoPhotoStorage());
            var input = new CreateRescueAlertInput("Cat", RescueAlertUrgency.Urgent, "Injured cat", "Limping", "Makati", null, "Ayala Ave", null, null, null);
            Assert.True((await service.CreateAsync(input, null)).Succeeded);

            var duplicate = await service.CreateAsync(input, null);
            Assert.False(duplicate.Succeeded);

            var stale = new StrayPetsAdoption.Web.Models.Entities.RescueAlert
            {
                Species = "Dog",
                Urgency = RescueAlertUrgency.Low,
                Status = RescueAlertStatus.Open,
                ConditionSummary = "Old stray alert",
                Description = "Older than 72 hours",
                City = "Pasay",
                Landmark = "EDSA",
                CreatedAt = DateTimeOffset.UtcNow.AddHours(-73),
            };
            db.RescueAlerts.Add(stale);
            await db.SaveChangesAsync();

            var active = await service.ListActiveAsync(10);
            Assert.DoesNotContain(active, a => a.Id == stale.Id);
        }
    }

    [Fact]
    public async Task Creating_rescue_alert_emails_all_verified_rescuers_and_shelters_only()
    {
        var verifiedRescuer = await _database.AddUserAsync(UserRole.Rescuer, verified: true, suspended: false);
        var verifiedShelter = await _database.AddUserAsync(UserRole.Shelter, verified: true, suspended: false);
        await using (var setupDb = _database.CreateContext())
        {
            var shelterEntity = await setupDb.Users.SingleAsync(u => u.Id == verifiedShelter.Id);
            shelterEntity.TrySubmitShelterCertificate("Paws Shelter", "cert.pdf");
            shelterEntity.TryReviewShelter(_database.Admin.Id, rejectionReason: null, _database.Clock.GetUtcNow());
            await setupDb.SaveChangesAsync();
        }
        var unverifiedRescuer = await _database.AddUserAsync(UserRole.Rescuer, verified: false, suspended: false);
        var suspendedRescuer = await _database.AddUserAsync(UserRole.Rescuer, verified: true, suspended: true);
        var verifiedAdopter = await _database.AddUserAsync(UserRole.Adopter, verified: true, suspended: false);

        var sender = new CapturingEmailSender();
        await using var db = _database.CreateContext();
        var notifier = new AdoptionNotifier(
            db,
            sender,
            Options.Create(new SiteOptions { BaseUrl = "https://furever.example" }),
            NullLogger<AdoptionNotifier>.Instance);
        var service = new RescueAlertService(db, new NoPhotoStorage(), notifier);

        var result = await service.CreateAsync(
            new CreateRescueAlertInput("Cat", RescueAlertUrgency.Critical, "Bleeding kitten", "Needs vet care", "Quezon City", "Commonwealth", "Near market", "Alex", "09171234567", null),
            null);

        Assert.True(result.Succeeded);
        Assert.Equal(2, sender.Messages.Count);
        Assert.Contains(sender.Messages, m => m.To == verifiedRescuer.Email && m.Subject.Contains("[URGENT]", StringComparison.Ordinal));
        Assert.Contains(sender.Messages, m => m.To == verifiedShelter.Email && m.Body.Contains("Needs vet care", StringComparison.Ordinal));
        Assert.DoesNotContain(sender.Messages, m => m.To == unverifiedRescuer.Email);
        Assert.DoesNotContain(sender.Messages, m => m.To == suspendedRescuer.Email);
        Assert.DoesNotContain(sender.Messages, m => m.To == verifiedAdopter.Email);
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        public List<EmailMessage> Messages { get; } = [];

        public Task SendAsync(EmailMessage message)
        {
            lock (Messages)
            {
                Messages.Add(message);
            }
            return Task.CompletedTask;
        }
    }

    public void Dispose() => _database.Dispose();
}
