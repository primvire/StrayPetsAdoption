using System.ComponentModel.DataAnnotations;

namespace StrayPetsAdoption.Web.Models.Enums;

public enum PetStatus
{
    Available = 1,
    Pending = 2,
    Adopted = 3,

    /// <summary>Open for adoption, and the rescuer is also looking for a foster home.</summary>
    [Display(Name = "Needs foster")]
    NeedsFoster = 4,

    /// <summary>Returned to its verified owner. Final, like Adopted.</summary>
    Reunited = 5,
}
