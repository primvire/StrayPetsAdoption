using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Dashboards;

/// <summary>What a rescuer or shelter should look at next.</summary>
public record RescuerSummary(
    int PendingApplications,
    int UnreadMessages,
    int AvailablePets,
    int PendingListings = 0,
    int RejectedListings = 0)
{
    /// <summary>Something is waiting for the rescuer, so the alert banner is shown.</summary>
    public bool NeedsAction => PendingApplications > 0 || UnreadMessages > 0;
}

/// <summary>What the administrators should look at next.</summary>
/// <param name="PendingVerifications">Members with an ID or shelter certificate waiting for review.</param>
/// <param name="PendingApplications">Applications waiting for a rescuer's decision, across the platform.</param>
/// <param name="PendingListings">Pet listings waiting for an administrator's approval before becoming public.</param>
public record AdminSummary(
    int SuspendedUsers,
    int ActiveListings,
    int PendingVerifications,
    int PendingApplications,
    int PendingListings = 0);

/// <summary>Counts for the status cards. Read-only queries; nothing is tracked or changed.</summary>
public interface IDashboardService
{
    Task<RescuerSummary> ForRescuerAsync(string rescuerId);

    Task<AdminSummary> ForAdminAsync();
}

public class DashboardService(ApplicationDbContext db, IChatService chat) : IDashboardService
{
    public async Task<RescuerSummary> ForRescuerAsync(string rescuerId) => new(
        // Owners still decide on applications for a listing an administrator removed.
        await db.AdoptionApplications
            .IncludingRemovedPets()
            .AsNoTracking()
            .CountAsync(a => a.Status == ApplicationStatus.Pending && a.Pet!.RescuerId == rescuerId),
        await chat.UnreadCountAsync(rescuerId),
        await db.Pets
            .AsNoTracking()
            .CountAsync(p => p.RescuerId == rescuerId
                && !p.IsArchived
                && p.ApprovalStatus == ListingApprovalStatus.Approved
                && (p.Status == PetStatus.Available || p.Status == PetStatus.NeedsFoster)),
        await db.Pets
            .AsNoTracking()
            .CountAsync(p => p.RescuerId == rescuerId && !p.IsArchived && p.ApprovalStatus == ListingApprovalStatus.Pending),
        await db.Pets
            .AsNoTracking()
            .CountAsync(p => p.RescuerId == rescuerId && !p.IsArchived && p.ApprovalStatus == ListingApprovalStatus.Rejected));

    public async Task<AdminSummary> ForAdminAsync() => new(
        await db.Users.AsNoTracking().CountAsync(u => u.IsSuspended),
        await db.Pets
            .AsNoTracking()
            .PubliclyVisible()
            .CountAsync(p => p.Status != PetStatus.Adopted && p.Status != PetStatus.Reunited),
        // The same rule as the verification queue.
        await db.Users
            .AsNoTracking()
            .CountAsync(u => (u.IdVerificationStatus == IdVerificationStatus.Pending && u.ValidIdFileName != null)
                || u.ShelterVerificationStatus == ShelterVerificationStatus.Pending),
        await db.AdoptionApplications
            .IncludingRemovedPets()
            .AsNoTracking()
            .CountAsync(a => a.Status == ApplicationStatus.Pending),
        await db.Pets
            .AsNoTracking()
            .CountAsync(p => p.ApprovalStatus == ListingApprovalStatus.Pending && !p.Rescuer!.IsSuspended));
}
