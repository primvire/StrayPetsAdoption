using System.ComponentModel.DataAnnotations;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.ViewModels.RescueAlerts;

public class ReportStrayViewModel
{
    [Required(ErrorMessage = "Please choose the animal type.")]
    [StringLength(RescueAlert.MaxSpeciesLength)]
    public string Species { get; set; } = "Cat";

    [Required(ErrorMessage = "Please select how urgent the situation is.")]
    public RescueAlertUrgency Urgency { get; set; } = RescueAlertUrgency.Urgent;

    [Required(ErrorMessage = "Please describe the animal's condition briefly.")]
    [StringLength(RescueAlert.MaxConditionLength)]
    [Display(Name = "Condition summary")]
    public string ConditionSummary { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please share what happened and how the animal looks or behaves.")]
    [StringLength(RescueAlert.MaxDescriptionLength)]
    [Display(Name = "Details")]
    public string Description { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter the city or municipality.")]
    [StringLength(RescueAlert.MaxCityLength)]
    [Display(Name = "City / Municipality")]
    public string City { get; set; } = string.Empty;

    [StringLength(RescueAlert.MaxBarangayLength)]
    [Display(Name = "Barangay (optional)")]
    public string? Barangay { get; set; }

    [Required(ErrorMessage = "Please share an exact landmark or street so rescuers can find the animal.")]
    [StringLength(RescueAlert.MaxLandmarkLength)]
    [Display(Name = "Exact street / landmark")]
    public string Landmark { get; set; } = string.Empty;

    [Display(Name = "Photo of the stray (optional)")]
    public IFormFile? Photo { get; set; }

    [StringLength(RescueAlert.MaxReporterNameLength)]
    [Display(Name = "Your first name or nickname (optional)")]
    public string? ReporterName { get; set; }

    [StringLength(RescueAlert.MaxGuardianContactLength)]
    [Display(Name = "Parent, guardian, or trusted adult mobile number (optional)")]
    public string? GuardianContact { get; set; }
}
