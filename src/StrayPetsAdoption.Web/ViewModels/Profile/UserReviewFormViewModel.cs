using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Entities;

namespace StrayPetsAdoption.Web.ViewModels.Profile;

public class UserReviewFormViewModel
{
    [Range(UserReview.MinRating, UserReview.MaxRating, ErrorMessage = "Choose a star rating between 1 and 5.")]
    public int Rating { get; set; }

    [Required(ErrorMessage = "Please write a short review comment.")]
    [StringLength(
        UserReview.MaxCommentLength,
        MinimumLength = UserReview.MinCommentLength,
        ErrorMessage = "Your review must be between 5 and 1000 characters.")]
    public string Comment { get; set; } = string.Empty;
}
