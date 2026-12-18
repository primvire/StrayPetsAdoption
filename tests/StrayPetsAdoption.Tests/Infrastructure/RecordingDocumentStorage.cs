using Microsoft.AspNetCore.Http;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;

namespace StrayPetsAdoption.Tests.Infrastructure;

/// <summary>
/// Stands in for the encrypted document storage: records every save, open and delete, and can refuse one kind of
/// document, so a test can see exactly which files a service stored or cleaned up.
/// </summary>
public sealed class RecordingDocumentStorage : IVerificationDocumentStorage
{
    private readonly Dictionary<string, VerificationDocumentType> _stored = [];

    public List<(VerificationDocumentType Type, string FileName)> Saved { get; } = [];

    public List<string> Deleted { get; } = [];

    public List<string> Opened { get; } = [];

    /// <summary>When set, saving this kind of document fails with <see cref="RefusalMessage"/>.</summary>
    public VerificationDocumentType? Refuse { get; set; }

    public string RefusalMessage { get; set; } = "Refused by the test.";

    /// <summary>Files that are stored now: saved and not deleted.</summary>
    public IReadOnlyCollection<string> Stored => _stored.Keys;

    public Task<DocumentSaveResult> SaveAsync(IFormFile file, VerificationDocumentType type)
    {
        if (type == Refuse)
        {
            return Task.FromResult(DocumentSaveResult.Invalid(RefusalMessage));
        }

        var name = $"{type}-{Guid.NewGuid():N}.png";
        Saved.Add((type, name));
        _stored[name] = type;
        return Task.FromResult(DocumentSaveResult.Saved(name));
    }

    public StoredDocument? Open(string fileName)
    {
        Opened.Add(fileName);
        return _stored.ContainsKey(fileName)
            ? new StoredDocument(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(fileName)), "image/png")
            : null;
    }

    public void Delete(string? fileName)
    {
        if (fileName is not null)
        {
            Deleted.Add(fileName);
            _stored.Remove(fileName);
        }
    }

    /// <summary>Marks a file as already stored, for accounts set up directly in the database.</summary>
    public void Preload(string fileName, VerificationDocumentType type) => _stored[fileName] = type;
}
