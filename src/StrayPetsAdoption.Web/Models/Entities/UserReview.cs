namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>A member's rating (1–5 stars) and review comment on another member's public profile.</summary>
public class UserReview
{
    public const int MinRating = 1;
    public const int MaxRating = 5;
    public const int MinCommentLength = 5;
    public const int MaxCommentLength = 1000;

    private UserReview()
    {
    }

    public int Id { get; private set; }

    public string ReviewerId { get; private set; } = string.Empty;

    public ApplicationUser? Reviewer { get; private set; }

    public string ReviewedUserId { get; private set; } = string.Empty;

    public ApplicationUser? ReviewedUser { get; private set; }

    public int Rating { get; private set; }

    public string Comment { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? UpdatedAt { get; private set; }

    public static UserReview Create(string reviewerId, string reviewedUserId, int rating, string comment, DateTimeOffset now) => new()
    {
        ReviewerId = reviewerId,
        ReviewedUserId = reviewedUserId,
        Rating = rating,
        Comment = comment,
        CreatedAt = now,
    };

    public void Update(int rating, string comment, DateTimeOffset now)
    {
        Rating = rating;
        Comment = comment;
        UpdatedAt = now;
    }
}
