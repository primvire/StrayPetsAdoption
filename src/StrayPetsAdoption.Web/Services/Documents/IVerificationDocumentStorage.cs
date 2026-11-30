using StrayPetsAdoption.Web.Models.Enums;

namespace StrayPetsAdoption.Web.Services.Documents;

/// <summary>Private storage for IDs and certificates. Nothing stored here is reachable by URL.</summary>
public interface IVerificationDocumentStorage
{
    Task<DocumentSaveResult> SaveAsync(IFormFile file, VerificationDocumentType type);

    StoredDocument? Open(string fileName);

    /// <summary>Removes a stored document. Missing files are ignored.</summary>
    void Delete(string? fileName);
}
