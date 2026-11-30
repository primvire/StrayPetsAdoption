using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Areas.Admin.ViewModels;

public class ReviewDecision
{
    [Required, EnumDataType(typeof(VerificationDocumentType))]
    public VerificationDocumentType? Type { get; set; }

    /// <summary>The document the administrator was looking at.</summary>
    [Required, StringLength(100)]
    public string FileName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Reason { get; set; }
}
