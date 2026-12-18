using Microsoft.AspNetCore.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;

namespace StrayPetsAdoption.Web.Services.Verification;

public class VerificationSubmissionService(
    UserManager<ApplicationUser> userManager,
    IVerificationDocumentStorage documents) : IVerificationSubmissionService
{
    private const string NotAllowedMessage = "This document cannot be submitted right now.";

    public Task<ApplicationUser?> FindAsync(string userId) => userManager.FindByIdAsync(userId);

    public async Task<SubmissionResult> SubmitValidIdAsync(string userId, IFormFile file)
    {
        var user = await FindAsync(userId);
        return user is { CanSubmitValidId: true }
            ? await SubmitAsync(user, file, VerificationDocumentType.ValidId, user.ValidIdFileName, fileName => user.TrySubmitValidId(fileName))
            : new SubmissionResult(NotAllowedMessage);
    }

    public async Task<SubmissionResult> SubmitShelterAsync(string userId, string shelterName, IFormFile file)
    {
        var user = await FindAsync(userId);
        return user is { CanSubmitShelterCertificate: true }
            ? await SubmitAsync(
                user,
                file,
                VerificationDocumentType.ShelterCertificate,
                user.ShelterCertificateFileName,
                fileName => user.TrySubmitShelterCertificate(shelterName, fileName))
            : new SubmissionResult(NotAllowedMessage);
    }

    private async Task<SubmissionResult> SubmitAsync(
        ApplicationUser user,
        IFormFile file,
        VerificationDocumentType type,
        string? previousFileName,
        Func<string, bool> apply)
    {
        var saved = await documents.SaveAsync(file, type);
        if (saved.FileName is null)
        {
            return new SubmissionResult(saved.Error);
        }

        // The concurrency stamp makes the update fail if the account changed in the meantime.
        var accepted = false;
        try
        {
            accepted = apply(saved.FileName) && (await userManager.UpdateAsync(user)).Succeeded;
        }
        finally
        {
            documents.Delete(accepted ? previousFileName : saved.FileName);
        }

        return accepted ? new SubmissionResult() : new SubmissionResult(NotAllowedMessage);
    }
}
