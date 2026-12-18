using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.Services.Profiles;

public enum UserReviewActionStatus
{
    Succeeded,
    NotFound,
    NotAllowed,
    Invalid,
}

public record UserReviewResult(UserReviewActionStatus Status, string? Error = null, bool Updated = false)
{
    public static UserReviewResult Created { get; } = new(UserReviewActionStatus.Succeeded, Updated: false);

    public static UserReviewResult UpdatedResult { get; } = new(UserReviewActionStatus.Succeeded, Updated: true);

    public static UserReviewResult NotFound { get; } = new(UserReviewActionStatus.NotFound, "Account not found.");

    public static UserReviewResult NotAllowed(string error) => new(UserReviewActionStatus.NotAllowed, error);

    public static UserReviewResult Invalid(string error) => new(UserReviewActionStatus.Invalid, error);
}

public record UserReviewSummary(
    IReadOnlyList<UserReview> Reviews,
    double AverageRating,
    int TotalCount,
    UserReview? ViewerReview)
{
    public static UserReviewSummary Empty { get; } = new([], 0, 0, null);
}

public interface IUserReviewService
{
    Task<UserReviewSummary> ListForUserAsync(string reviewedUserId, string? viewerId);

    Task<UserReviewResult> SubmitOrUpdateAsync(string reviewerId, string reviewedUserId, int rating, string? comment);

    Task<bool> DeleteAsync(int reviewId, string actorId, bool actorIsAdmin);
}

public class UserReviewService(ApplicationDbContext db, TimeProvider clock) : IUserReviewService
{
    public async Task<UserReviewSummary> ListForUserAsync(string reviewedUserId, string? viewerId)
    {
        var reviews = await db.UserReviews
            .AsNoTracking()
            .Include(r => r.Reviewer)
                .ThenInclude(u => u!.Profile)
            .Where(r => r.ReviewedUserId == reviewedUserId && r.Reviewer != null && !r.Reviewer.IsSuspended)
            .OrderByDescending(r => r.UpdatedAt ?? r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .ToListAsync();

        var average = reviews.Count == 0 ? 0 : Math.Round(reviews.Average(r => r.Rating), 1);
        var viewerReview = viewerId is null ? null : reviews.FirstOrDefault(r => r.ReviewerId == viewerId);
        return new UserReviewSummary(reviews, average, reviews.Count, viewerReview);
    }

    public async Task<UserReviewResult> SubmitOrUpdateAsync(string reviewerId, string reviewedUserId, int rating, string? comment)
    {
        if (string.Equals(reviewerId, reviewedUserId, StringComparison.Ordinal))
        {
            return UserReviewResult.NotAllowed("You cannot review your own account.");
        }

        var reviewer = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == reviewerId);
        if (reviewer is null || reviewer.IsSuspended || !reviewer.EmailConfirmed || reviewer.Role is null)
        {
            return UserReviewResult.NotAllowed("Your account cannot post reviews right now.");
        }

        var target = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == reviewedUserId);
        if (target is null || target.Role is null || !target.EmailConfirmed || target.IsSuspended)
        {
            return UserReviewResult.NotFound;
        }

        if (rating is < UserReview.MinRating or > UserReview.MaxRating)
        {
            return UserReviewResult.Invalid($"Choose a star rating between {UserReview.MinRating} and {UserReview.MaxRating}.");
        }

        var trimmed = string.IsNullOrWhiteSpace(comment) ? string.Empty : comment.Trim();
        if (trimmed.Length < UserReview.MinCommentLength)
        {
            return UserReviewResult.Invalid($"Please write at least {UserReview.MinCommentLength} characters for your review.");
        }

        if (trimmed.Length > UserReview.MaxCommentLength)
        {
            return UserReviewResult.Invalid($"A review can have at most {UserReview.MaxCommentLength} characters.");
        }

        var now = clock.GetUtcNow();
        var existing = await db.UserReviews.SingleOrDefaultAsync(r =>
            r.ReviewerId == reviewerId && r.ReviewedUserId == reviewedUserId);
        if (existing is not null)
        {
            existing.Update(rating, trimmed, now);
            await db.SaveChangesAsync();
            return UserReviewResult.UpdatedResult;
        }

        db.UserReviews.Add(UserReview.Create(reviewerId, reviewedUserId, rating, trimmed, now));
        await db.SaveChangesAsync();
        return UserReviewResult.Created;
    }

    public async Task<bool> DeleteAsync(int reviewId, string actorId, bool actorIsAdmin)
    {
        var review = await db.UserReviews.SingleOrDefaultAsync(r => r.Id == reviewId);
        if (review is null)
        {
            return false;
        }

        if (!actorIsAdmin && !string.Equals(review.ReviewerId, actorId, StringComparison.Ordinal))
        {
            return false;
        }

        db.UserReviews.Remove(review);
        await db.SaveChangesAsync();
        return true;
    }
}
