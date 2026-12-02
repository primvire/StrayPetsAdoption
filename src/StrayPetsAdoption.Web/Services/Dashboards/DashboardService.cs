using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Dashboards;

/// <summary>What a rescuer or shelter should look at next.</summary>
public record RescuerSummary(int PendingApplications, int UnreadMessages, int AvailableCats)
{
    /// <summary>Something is waiting for the rescuer, so the alert banner is shown.</summary>
    public bool NeedsAction => PendingApplications > 0 || UnreadMessages > 0;
}

/// <summary>What the administrators should look at next.</summary>
public record AdminSummary(int PendingHappyTails, int SuspendedUsers, int ActiveListings);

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
                && p.Species == PetSpecies.Cat
                && !p.IsArchived
                && (p.Status == PetStatus.Available || p.Status == PetStatus.NeedsFoster)));

    public async Task<AdminSummary> ForAdminAsync() => new(
        await db.HappyTailStories.AsNoTracking().CountAsync(s => !s.IsApprovedForPublic && s.ReviewedAt == null),
        await db.Users.AsNoTracking().CountAsync(u => u.IsSuspended),
        await db.Pets
            .AsNoTracking()
            .PubliclyVisible()
            .CountAsync(p => p.Status != PetStatus.Adopted && p.Status != PetStatus.Reunited));
}
