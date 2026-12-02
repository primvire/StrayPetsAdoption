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
    HappyTailApproved = 10,
    HappyTailHidden = 11,
    HappyTailFeatured = 12,
    HappyTailUnfeatured = 13,
}
