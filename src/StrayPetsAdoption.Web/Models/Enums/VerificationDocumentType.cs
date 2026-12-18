namespace StrayPetsAdoption.Web.Models.Enums;

public enum VerificationDocumentType
{
    ValidId = 1,
    ShelterCertificate = 2,

    /// <summary>A photo of the member holding their valid ID beside their face; reviewed together with the ID.</summary>
    IdSelfie = 3,
}
