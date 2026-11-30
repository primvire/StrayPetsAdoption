using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Web.Services.Accounts;

public class AccountService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IVerificationCodeService verificationCodes,
    IEmailSender emailSender,
    IVerificationDocumentStorage documents,
    ILogger<AccountService> logger) : IAccountService
{
    private const string DuplicateEmailMessage = "An account with this email already exists.";

    public async Task<RegistrationResult> RegisterAsync(RegistrationRequest request)
    {
        var email = request.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            Role = request.Role,
        };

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
                documents.Delete(user.ShelterCertificateFileName);
            }
        }

        return new RegistrationResult([], await SendVerificationCodeAsync(user));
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
            await SendVerificationCodeAsync(user);
        }
    }

    public async Task<LoginResult> LoginAsync(string email, string password, bool rememberMe)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            return LoginResult.InvalidCredentials;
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
            return user.IsSuspended ? LoginResult.Suspended : LoginResult.EmailNotConfirmed;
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

        user.TrySubmitValidId(validId.FileName);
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
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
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

    /// <returns>False when the code could not be issued or delivered; the user can request another.</returns>
    private async Task<bool> SendVerificationCodeAsync(ApplicationUser user)
    {
        var code = await verificationCodes.IssueAsync(user, VerificationPurpose.EmailVerification);
        if (code is null)
        {
            return false;
        }

        var body = $"Your verification code is {code}. It expires in {VerificationCodePolicy.Lifetime.TotalMinutes:0} minutes. "
            + "If you did not create an account, ignore this email.";

        try
        {
            await emailSender.SendAsync(new EmailMessage(user.Email!, "Verify your email address", body));
            return true;
        }
        catch (EmailDeliveryException ex)
        {
            logger.LogError(ex, "Verification email could not be delivered to user {UserId}.", user.Id);
            return false;
        }
    }
}
