namespace StrayPetsAdoption.Web.Models.Enums;

public enum ModerationAction
{
    UserSuspended = 1,
    UserReinstated = 2,
    ListingEdited = 3,
    ListingRemoved = 4,
    ListingRestored = 5,
    ValidIdApproved = 6,
    ValidIdRejected = 7,
    ShelterApproved = 8,
    ShelterRejected = 9,
    ListingApproved = 10,
    ListingRejected = 11,
    AccountReportReviewed = 12,
    AccountReportDismissed = 13,
    UserWarned = 14,
    HappyTailApproved = 15,
    HappyTailHidden = 16,
    HappyTailFeatured = 17,
    HappyTailUnfeatured = 18,
}
