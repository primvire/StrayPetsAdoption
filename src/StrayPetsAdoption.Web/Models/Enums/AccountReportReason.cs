using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Models.Enums;

public enum AccountReportReason
{
    [Display(Name = "Spam or scam")]
    SpamOrScam = 1,

    [Display(Name = "Harassment or abusive behavior")]
    HarassmentOrAbuse = 2,

    [Display(Name = "Fake profile or impersonation")]
    FakeOrImpersonation = 3,

    [Display(Name = "Animal welfare or cruelty concern")]
    AnimalWelfareConcern = 4,

    [Display(Name = "Misleading or false information")]
    MisleadingInformation = 5,

    [Display(Name = "Other inappropriate behavior")]
    Other = 6,
}
