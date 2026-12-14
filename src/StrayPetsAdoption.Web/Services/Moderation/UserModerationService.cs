using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;

namespace StrayPetsAdoption.Web.Services.Moderation;

public class UserModerationService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IAdoptionNotifier notifier) : IUserModerationService
{
    private const int PageSize = 25;

    public async Task<PagedResult<ApplicationUser>> SearchAsync(string? search, bool suspendedOnly, int pageNumber)
    {
        var query = db.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(u => u.FullName.Contains(text) || u.Email!.Contains(text));
        }

        if (suspendedOnly)
        {
            query = query.Where(u => u.IsSuspended);
        }

        return await query.OrderBy(u => u.Email).ToPagedResultAsync(pageNumber, PageSize);
    }

    public Task<ApplicationUser?> FindAsync(string userId) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);

    public Task<ModerationResult> SuspendAsync(string userId, string adminId, string reason) =>
        ChangeAsync(userId, adminId, reason, ModerationAction.UserSuspended, user => user.TrySuspend(reason));

    public Task<ModerationResult> ReinstateAsync(string userId, string adminId, string reason) =>
        ChangeAsync(userId, adminId, reason, ModerationAction.UserReinstated, user => user.TryReinstate());

    private async Task<ModerationResult> ChangeAsync(
        string userId, string adminId, string reason, ModerationAction action, Func<ApplicationUser, bool> change)
    {
        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return ModerationResult.NotFound;
        }

        // Administrators have no member role and are never subject to suspension.
        if (user.Role is null || !change(user))
        {
            return ModerationResult.NotAllowed;
        }

        db.ModerationLogs.Add(new ModerationLog
        {
            AdminId = adminId,
            Action = action,
            TargetUserId = user.Id,
            Reason = reason,
        });

        // One save: the change, the log and a new security stamp, which invalidates existing cookies.
        var result = await userManager.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            return ModerationResult.Conflict;
        }

        await notifier.UserModeratedAsync(user.Id, suspended: action == ModerationAction.UserSuspended, reason);
        return ModerationResult.Success;
    }
}
