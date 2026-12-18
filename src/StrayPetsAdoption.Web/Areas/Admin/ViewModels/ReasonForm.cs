using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public class ReasonForm
{
    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;
}

/// <summary>Rejecting a listing: the reason is optional, and shown to the listing's author.</summary>
public class OptionalReasonForm
{
    [StringLength(500)]
    public string? Reason { get; set; }
}
