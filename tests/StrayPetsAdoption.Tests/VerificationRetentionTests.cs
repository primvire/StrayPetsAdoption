using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Tests;

/// <summary>30-day automatic deletion of reviewed ID documents and rejected shelter certificates.</summary>
public class VerificationRetentionTests : IDisposable
{
    private readonly TestDatabase _database = new();

    [Fact]
    public async Task Purge_deletes_reviewed_ids_and_rejected_certificates_older_than_30_days_while_keeping_status_and_approved_shelters()
    {
        var oldApprovedMember = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        var oldRejectedMember = await _database.AddUserAsync(UserRole.Rescuer, verified: false);
        var recentMember = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        var pendingMember = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        var approvedShelter = await _database.AddUserAsync(UserRole.Shelter, verified: false);

        var docs = new TrackingDocumentStorage();
        var t0 = _database.Clock.GetUtcNow();

        await using (var db = _database.CreateContext())
        {
            var u1 = await db.Users.SingleAsync(u => u.Id == oldApprovedMember.Id);
            u1.TrySubmitValidId("old-approved.png");
            u1.TryReviewValidId(_database.Admin.Id, rejectionReason: null, t0);

            var u2 = await db.Users.SingleAsync(u => u.Id == oldRejectedMember.Id);
            u2.TrySubmitValidId("old-rejected.png");
            u2.TryReviewValidId(_database.Admin.Id, rejectionReason: "Blurry", t0);
            u2.TryReviewValidId(_database.Admin.Id, rejectionReason: null, t0); // no-op already rejected
            // Also give rescuer a rejected shelter cert at t0.
            var rescuerApproved = await db.Users.SingleAsync(u => u.Id == approvedShelter.Id);
            rescuerApproved.TrySubmitValidId("shelter-id.png");
            rescuerApproved.TryReviewValidId(_database.Admin.Id, rejectionReason: null, t0);
            rescuerApproved.TrySubmitShelterCertificate("Paws Shelter", "shelter-cert.pdf");
            rescuerApproved.TryReviewShelter(_database.Admin.Id, rejectionReason: null, t0);

            var uPending = await db.Users.SingleAsync(u => u.Id == pendingMember.Id);
            uPending.TrySubmitValidId("still-pending.png");

            await db.SaveChangesAsync();
        }

        // Advance 20 days and review recentMember + reject oldRejectedMember's shelter cert.
        _database.Clock.Advance(TimeSpan.FromDays(20));
        var t20 = _database.Clock.GetUtcNow();
        await using (var db = _database.CreateContext())
        {
            var uRecent = await db.Users.SingleAsync(u => u.Id == recentMember.Id);
            uRecent.TrySubmitValidId("recent-approved.png");
            uRecent.TryReviewValidId(_database.Admin.Id, rejectionReason: null, t20);
            await db.SaveChangesAsync();
        }

        // Advance 11 more days (total 31 days from t0; 11 days from t20).
        _database.Clock.Advance(TimeSpan.FromDays(11));

        await using (var purgeDb = _database.CreateContext())
        {
            var retention = new VerificationDocumentRetentionService(purgeDb, docs, _database.Clock);
            var purgedCount = await retention.PurgeExpiredAsync();
            Assert.Equal(3, purgedCount);
        }

        Assert.Equal(["old-approved.png", "old-rejected.png", "shelter-id.png"], docs.DeletedFiles.OrderBy(f => f).ToArray());

        await using var checkDb = _database.CreateContext();
        var reloadedApproved = await checkDb.Users.AsNoTracking().SingleAsync(u => u.Id == oldApprovedMember.Id);
        Assert.Null(reloadedApproved.ValidIdFileName);
        Assert.Equal(IdVerificationStatus.Approved, reloadedApproved.IdVerificationStatus);
        Assert.True(reloadedApproved.IsVerified);

        var reloadedShelter = await checkDb.Users.AsNoTracking().SingleAsync(u => u.Id == approvedShelter.Id);
        Assert.Null(reloadedShelter.ValidIdFileName);
        Assert.Equal("shelter-cert.pdf", reloadedShelter.ShelterCertificateFileName);

        var reloadedRecent = await checkDb.Users.AsNoTracking().SingleAsync(u => u.Id == recentMember.Id);
        Assert.Equal("recent-approved.png", reloadedRecent.ValidIdFileName);

        var reloadedPending = await checkDb.Users.AsNoTracking().SingleAsync(u => u.Id == pendingMember.Id);
        Assert.Equal("still-pending.png", reloadedPending.ValidIdFileName);
    }

    public void Dispose() => _database.Dispose();

    private sealed class TrackingDocumentStorage : IVerificationDocumentStorage
    {
        public List<string> DeletedFiles { get; } = [];

        public Task<DocumentSaveResult> SaveAsync(Microsoft.AspNetCore.Http.IFormFile file, VerificationDocumentType type) =>
            throw new NotSupportedException();

        public StoredDocument? Open(string fileName) => null;

        public void Delete(string? fileName)
        {
            if (fileName is not null)
            {
                DeletedFiles.Add(fileName);
            }
        }
    }
}
