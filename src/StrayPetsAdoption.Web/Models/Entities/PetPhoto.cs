using StrayPetsAdoption.Web.Models.Common;

namespace StrayPetsAdoption.Web.Models.Entities;

/// <summary>One photo of a pet. Created and changed only through <see cref="Pet"/>, which keeps one primary photo.</summary>
public class PetPhoto : BaseEntity
{
    public const int MaxCaptionLength = 200;

    internal PetPhoto()
    {
    }

    public int PetId { get; private set; }

    /// <summary>A server-generated <c>/uploads/pets/...</c> address.</summary>
    public string PhotoUrl { get; internal set; } = string.Empty;

    public bool IsPrimary { get; internal set; }

    /// <summary>Order in the gallery, starting at 0; the primary photo is always shown first.</summary>
    public int DisplayOrder { get; internal set; }

    public string? Caption { get; internal set; }
}
