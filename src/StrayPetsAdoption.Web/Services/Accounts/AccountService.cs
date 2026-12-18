using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Web.Services.Accounts;

public class AccountService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IVerificationCodeService verificationCodes,
    IVerificationCodeMailer mailer,
    IVerificationDocumentStorage documents,
    TimeProvider timeProvider) : IAccountService
{
    private const string DuplicateEmailMessage = "An account with this email already exists.";

    public const string TermsRequiredMessage = "You must agree to the Terms of Service and Privacy Policy.";

    public const string IdSelfieRequiredMessage = "Upload a photo of yourself holding your ID.";

    public async Task<RegistrationResult> RegisterAsync(RegistrationRequest request)
    {
        // Checked before anything is stored or sent, whatever the form did.
        if (!request.AcceptedTerms)
        {
            return RegistrationResult.Failed(TermsRequiredMessage);
        }

        var phoneNumber = PhilippineMobileNumber.Normalize(request.PhoneNumber);
        if (!PhilippineMobileNumber.IsValid(phoneNumber))
        {
            return RegistrationResult.Failed(PhilippineMobileNumber.InvalidMessage);
        }

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        if (request.DateOfBirth is not { } dob)
        {
            return RegistrationResult.Failed(AgeRequirement.RequiredMessage);
        }

        if (!AgeRequirement.IsEligible(dob, today, out var ageError))
        {
            return RegistrationResult.Failed(ageError!);
        }

        if (request.IdSelfie is null)
        {
            return RegistrationResult.Failed(IdSelfieRequiredMessage);
        }

        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            PhoneNumber = phoneNumber,
            FullName = string.Empty, // set from the parts just below
            Role = request.Role,
        };
        user.SetName(request.GivenName, request.Surname, request.Suffix);
        user.SetDateOfBirth(dob);
        user.AcceptTerms(LegalTerms.CurrentVersion, timeProvider.GetUtcNow());

        // Checked before any upload is processed.
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return RegistrationResult.Failed(DuplicateEmailMessage);
        }

        var created = false;
        try
        {
            if (await AttachDocumentsAsync(user, request) is { } documentError)
            {
                return RegistrationResult.Failed(documentError);
            }

            var errors = await CreateWithRoleAsync(user, request.Password);
            if (errors.Count > 0)
            {
                return RegistrationResult.Failed(errors);
            }

            created = true;
        }
        finally
        {
            if (!created)
            {
                documents.Delete(user.ValidIdFileName);
                documents.Delete(user.IdSelfieFileName);
                documents.Delete(user.ShelterCertificateFileName);
            }
        }

        return new RegistrationResult([], await mailer.SendAsync(user, VerificationPurpose.EmailVerification));
    }

    public async Task<bool> VerifyEmailAsync(string email, string code)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null || user.EmailConfirmed
            || !await verificationCodes.VerifyAsync(user, VerificationPurpose.EmailVerification, code))
        {
            return false;
        }

        user.EmailConfirmed = true;
        return (await userManager.UpdateAsync(user)).Succeeded;
    }

    public async Task ResendVerificationCodeAsync(string email)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is { EmailConfirmed: false })
        {
            await mailer.SendAsync(user, VerificationPurpose.EmailVerification);
        }
    }

    public async Task<LoginResult> LoginAsync(string email, string password, bool rememberMe)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            return LoginResult.AccountNotFound;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return LoginResult.LockedOut;
        }

        // The password is checked before account state, so only the owner learns about suspension or verification.
        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.AccessFailedAsync(user);
            return LoginResult.InvalidCredentials;
        }

        await userManager.ResetAccessFailedCountAsync(user);

        if (!await signInManager.CanSignInAsync(user))
        {
            if (user.IsSuspended)
            {
                return LoginResult.Suspended;
            }

            // Unverified: issuing a code marks earlier unused ones as used, within the resend limits.
            return await mailer.SendAsync(user, VerificationPurpose.EmailVerification)
                ? LoginResult.VerificationCodeSent
                : LoginResult.EmailNotConfirmed;
        }

        await signInManager.SignInAsync(user, rememberMe);
        return LoginResult.Success;
    }

    public Task LogoutAsync() => signInManager.SignOutAsync();

    /// <returns>An error message, or null when every required document was stored.</returns>
    private async Task<string?> AttachDocumentsAsync(ApplicationUser user, RegistrationRequest request)
    {
        var validId = await documents.SaveAsync(request.ValidId, VerificationDocumentType.ValidId);
        if (validId.FileName is null)
        {
            return validId.Error;
        }

        // Saved before anything is recorded, so a refused selfie leaves only the ID file for the caller to delete.
        var selfie = await documents.SaveAsync(request.IdSelfie!, VerificationDocumentType.IdSelfie);
        user.TrySubmitValidId(validId.FileName, selfie.FileName);
        if (selfie.FileName is null)
        {
            return selfie.Error;
        }

        if (request.Role != UserRole.Shelter)
        {
            return null;
        }

        if (request.ShelterCertificate is null || string.IsNullOrWhiteSpace(request.ShelterName))
        {
            return "Shelters must provide a name and a certificate.";
        }

        var certificate = await documents.SaveAsync(
            request.ShelterCertificate, VerificationDocumentType.ShelterCertificate);
        if (certificate.FileName is null)
        {
            return certificate.Error;
        }

        user.TrySubmitShelterCertificate(request.ShelterName.Trim(), certificate.FileName);
        return null;
    }

    private async Task<IReadOnlyList<string>> CreateWithRoleAsync(ApplicationUser user, string password)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        try
        {
            var result = await userManager.CreateAsync(user, password);
            if (result.Succeeded)
            {
                result = await userManager.AddToRoleAsync(user, user.Role.ToString()!);
            }

            if (!result.Succeeded)
            {
                return DescribeErrors(result);
            }

            await transaction.CommitAsync();
            return [];
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            // Two simultaneous registrations of one email: the unique index decides.
            return [DuplicateEmailMessage];
        }
    }

    private static List<string> DescribeErrors(IdentityResult result) => result.Errors
        .Select(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)
            ? DuplicateEmailMessage
            : e.Description)
        .Distinct()
        .ToList();
}
