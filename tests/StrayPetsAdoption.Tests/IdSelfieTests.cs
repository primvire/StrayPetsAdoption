using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Areas.Admin.Controllers;
using StrayPetsAdoption.Web.Controllers;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Models.Common;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Storage;
using StrayPetsAdoption.Web.Services.Verification;
using StrayPetsAdoption.Web.ViewModels.Account;
using StrayPetsAdoption.Web.ViewModels.Profile;

namespace StrayPetsAdoption.Tests;

/// <summary>
/// The photo of the member holding their ID: required at registration and ID resubmission, checked on the form
/// and again by storage, stored encrypted like the ID, readable only by its owner and administrators, reviewed and
/// purged together with the ID.
/// </summary>
public class IdSelfieTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "spap-selfie-" + Guid.NewGuid().ToString("N"));

    // ---- Form validation ----

    [Fact]
    public void A_complete_form_with_an_image_selfie_is_valid() =>
        Assert.Empty(Validate(Form()));

    [Fact]
    public void A_missing_selfie_is_refused_with_a_clear_message()
    {
        var errors = Validate(FormWith(null));
        var error = Assert.Single(errors);
        Assert.Equal((AccountService.IdSelfieRequiredMessage, nameof(RegisterViewModel.IdSelfie)), (error.ErrorMessage, error.MemberNames.Single()));
    }

    [Theory]
    [InlineData("me.gif", "image/gif")]
    [InlineData("me.pdf", "application/pdf")]
    [InlineData("me.png", "text/plain")]
    [InlineData("me.exe", "image/png")]
    [InlineData("me", "image/jpeg")]
    public void A_selfie_that_is_not_jpeg_png_or_webp_is_refused(string fileName, string contentType)
    {
        var error = Assert.Single(Validate(FormWith(new UploadFile(fileName, contentType, 2048))));
        Assert.Equal(VerificationDocumentRules.IdSelfie.WrongTypeMessage, error.ErrorMessage);
        Assert.Equal("The photo of you holding your ID must be a valid JPEG, PNG or WebP image.", error.ErrorMessage);
    }

    [Theory]
    [InlineData("me.jpg", "image/jpeg")]
    [InlineData("ME.JPEG", "image/jpeg")]
    [InlineData("me.png", "image/png")]
    [InlineData("me.webp", "image/webp")]
    public void Jpeg_png_and_webp_selfies_pass_the_form_check(string fileName, string contentType) =>
        Assert.Empty(Validate(FormWith(new UploadFile(fileName, contentType, 2048))));

    [Theory]
    [InlineData(0)]
    [InlineData(VerificationDocumentRules.MaxBytes + 1)]
    public void An_empty_or_oversized_selfie_is_refused(long length)
    {
        var error = Assert.Single(Validate(FormWith(new UploadFile("me.jpg", "image/jpeg", length))));
        Assert.Equal("The photo of you holding your ID must not be empty or larger than 10 MB.", error.ErrorMessage);
    }

    [Fact]
    public void A_selfie_of_exactly_10_MB_is_accepted() =>
        Assert.Empty(Validate(FormWith(new UploadFile("me.jpg", "image/jpeg", VerificationDocumentRules.MaxBytes))));

    [Fact]
    public void The_upload_limits_leave_room_for_every_file_of_a_form()
    {
        Assert.True(AccountController.MaxRegistrationBytes > 3 * VerificationDocumentRules.MaxBytes);
        Assert.True(ProfileController.MaxIdRequestBytes > 2 * VerificationDocumentRules.MaxBytes);
    }

    // ---- Registration ----

    [Fact]
    public async Task Registration_stores_the_id_and_selfie_through_the_document_storage()
    {
        using var host = new AccountTestHost(_database);
        var storage = new RecordingDocumentStorage();

        var result = await host.Accounts(storage).RegisterAsync(AccountTestHost.Registration("selfie@test.example"));

        Assert.True(result.Succeeded, string.Join(", ", result.Errors));
        Assert.Equal([VerificationDocumentType.ValidId, VerificationDocumentType.IdSelfie], storage.Saved.Select(s => s.Type));
        var user = await FindAsync("selfie@test.example");
        Assert.Equal(storage.Saved[0].FileName, user!.ValidIdFileName);
        Assert.Equal(storage.Saved[1].FileName, user.IdSelfieFileName);
        Assert.True(user.HasPendingValidId);
        Assert.Empty(storage.Deleted);
    }

    [Fact]
    public async Task Registration_without_a_selfie_is_refused_before_anything_is_stored()
    {
        using var host = new AccountTestHost(_database);
        var storage = new RecordingDocumentStorage();

        var result = await host.Accounts(storage).RegisterAsync(AccountTestHost.Registration("noselfie@test.example") with { IdSelfie = null });

        Assert.Equal([AccountService.IdSelfieRequiredMessage], result.Errors);
        Assert.Empty(storage.Saved);
        Assert.Null(await FindAsync("noselfie@test.example"));
    }

    [Fact]
    public async Task A_selfie_refused_by_storage_fails_registration_and_removes_the_saved_id()
    {
        using var host = new AccountTestHost(_database);
        var storage = new RecordingDocumentStorage
        {
            Refuse = VerificationDocumentType.IdSelfie,
            RefusalMessage = VerificationDocumentRules.IdSelfie.WrongTypeMessage,
        };

        var result = await host.Accounts(storage).RegisterAsync(AccountTestHost.Registration("badselfie@test.example"));

        Assert.Equal([VerificationDocumentRules.IdSelfie.WrongTypeMessage], result.Errors);
        var id = Assert.Single(storage.Saved);
        Assert.Equal(VerificationDocumentType.ValidId, id.Type);
        Assert.Contains(id.FileName, storage.Deleted);
        Assert.Empty(storage.Stored);
        Assert.Null(await FindAsync("badselfie@test.example"));
    }

    [Fact]
    public async Task The_18_plus_rule_still_runs_first_and_stores_nothing()
    {
        using var host = new AccountTestHost(_database);
        var storage = new RecordingDocumentStorage();
        var underage = DateOnly.FromDateTime(_database.Clock.GetUtcNow().UtcDateTime).AddYears(-17);

        var result = await host.Accounts(storage).RegisterAsync(AccountTestHost.Registration("young@test.example", dateOfBirth: underage));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Contains("18", StringComparison.Ordinal));
        Assert.Empty(storage.Saved);
    }

    [Fact]
    public async Task A_failed_registration_reshows_the_form_with_every_entered_field()
    {
        using var host = new AccountTestHost(_database);
        var storage = new RecordingDocumentStorage { Refuse = VerificationDocumentType.IdSelfie, RefusalMessage = "Not an image." };
        var controller = new AccountController(host.Accounts(storage)) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };
        var form = Form(email: "keep@test.example");

        var view = Assert.IsType<ViewResult>(await controller.Register(form));

        var shown = Assert.IsType<RegisterViewModel>(view.Model);
        Assert.Same(form, shown);
        Assert.Equal(("Juan", "Dela Cruz", "keep@test.example", "09171234567", new DateOnly(2000, 1, 1), UserRole.Adopter, true),
            (shown.GivenName, shown.Surname, shown.Email, shown.PhoneNumber, shown.DateOfBirth, shown.Role, shown.AcceptTerms));
        Assert.Contains(controller.ModelState[string.Empty]!.Errors, e => e.ErrorMessage == "Not an image.");
    }

    [Fact]
    public async Task An_invalid_form_is_reshown_without_calling_storage()
    {
        using var host = new AccountTestHost(_database);
        var storage = new RecordingDocumentStorage();
        var controller = new AccountController(host.Accounts(storage)) { ControllerContext = new() { HttpContext = new DefaultHttpContext() } };
        var form = FormWith(null);
        controller.ModelState.AddModelError(nameof(RegisterViewModel.IdSelfie), AccountService.IdSelfieRequiredMessage);

        var view = Assert.IsType<ViewResult>(await controller.Register(form));

        Assert.Same(form, view.Model);
        Assert.Empty(storage.Saved);
    }

    // ---- Real encrypted storage ----

    [Fact]
    public async Task The_selfie_is_sanitized_and_stored_encrypted_outside_the_public_folders()
    {
        var (storage, paths) = RealStorage();

        var saved = await storage.SaveAsync(new FakeFile(TinyPng(), "me.png"), VerificationDocumentType.IdSelfie);

        Assert.Null(saved.Error);
        var onDisk = LocalVerificationDocumentStorage.PathOf(paths, saved.FileName!);
        Assert.StartsWith(paths.VerificationDocs, onDisk);
        Assert.DoesNotContain(paths.Uploads, onDisk);
        Assert.EndsWith(".enc", onDisk);
        Assert.Equal("SPA1"u8.ToArray(), File.ReadAllBytes(onDisk)[..4]);
        Assert.DoesNotContain(Directory.EnumerateFiles(paths.Uploads, "*", SearchOption.AllDirectories), f => f.Contains(saved.FileName!));

        var opened = storage.Open(saved.FileName!);
        Assert.Equal("image/png", opened!.ContentType);
        Assert.True(opened.Content.Length > 0);
    }

    [Fact]
    public async Task Storage_refuses_a_pdf_or_non_image_selfie_and_an_empty_one()
    {
        var (storage, _) = RealStorage();

        var pdf = await storage.SaveAsync(new FakeFile("%PDF-1.7 fake"u8.ToArray(), "me.pdf"), VerificationDocumentType.IdSelfie);
        var junk = await storage.SaveAsync(new FakeFile("not an image"u8.ToArray(), "me.jpg"), VerificationDocumentType.IdSelfie);
        var empty = await storage.SaveAsync(new FakeFile([], "me.jpg"), VerificationDocumentType.IdSelfie);

        Assert.Equal(VerificationDocumentRules.IdSelfie.WrongTypeMessage, pdf.Error);
        Assert.Equal(VerificationDocumentRules.IdSelfie.WrongTypeMessage, junk.Error);
        Assert.Equal(VerificationDocumentRules.IdSelfie.TooLargeMessage, empty.Error);
    }

    [Fact]
    public async Task The_id_and_certificate_messages_are_unchanged()
    {
        var (storage, _) = RealStorage();

        Assert.Equal("The ID must be a valid JPEG, PNG or WebP image.",
            (await storage.SaveAsync(new FakeFile("x"u8.ToArray(), "id.jpg"), VerificationDocumentType.ValidId)).Error);
        Assert.Equal("The certificate must be a PDF or a valid JPEG, PNG or WebP image.",
            (await storage.SaveAsync(new FakeFile("x"u8.ToArray(), "c.jpg"), VerificationDocumentType.ShelterCertificate)).Error);
    }

    // ---- Resubmission from the profile ----

    [Fact]
    public async Task Resubmitting_after_a_rejection_replaces_both_files()
    {
        using var host = new AccountTestHost(_database);
        var member = await RejectedMemberAsync("old-id.png", "old-selfie.png");
        var storage = new RecordingDocumentStorage();

        var result = await Submissions(host, storage).SubmitValidIdAsync(member.Id, new FakeFile(), new FakeFile());

        Assert.True(result.Succeeded, result.Error);
        var user = await FindAsync(member.Email!);
        Assert.Equal([VerificationDocumentType.ValidId, VerificationDocumentType.IdSelfie], storage.Saved.Select(s => s.Type).Order());
        Assert.Equal((storage.Saved.Single(s => s.Type == VerificationDocumentType.ValidId).FileName, storage.Saved.Single(s => s.Type == VerificationDocumentType.IdSelfie).FileName),
            (user!.ValidIdFileName, user.IdSelfieFileName));
        Assert.True(user.HasPendingValidId);
        Assert.Equal(["old-id.png", "old-selfie.png"], storage.Deleted.Order());
    }

    [Fact]
    public async Task A_refused_selfie_on_resubmission_changes_nothing()
    {
        using var host = new AccountTestHost(_database);
        var member = await RejectedMemberAsync("old-id.png", "old-selfie.png");
        var storage = new RecordingDocumentStorage { Refuse = VerificationDocumentType.IdSelfie };

        var result = await Submissions(host, storage).SubmitValidIdAsync(member.Id, new FakeFile(), new FakeFile());

        Assert.Equal("Refused by the test.", result.Error);
        Assert.Empty(storage.Saved);
        Assert.Empty(storage.Deleted);
        var user = await FindAsync(member.Email!);
        Assert.Equal(("old-id.png", "old-selfie.png", IdVerificationStatus.Rejected), (user!.ValidIdFileName, user.IdSelfieFileName, user.IdVerificationStatus));
    }

    [Fact]
    public async Task A_pending_member_cannot_resubmit_and_nothing_is_stored()
    {
        using var host = new AccountTestHost(_database);
        var member = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        await using (var db = _database.CreateContext())
        {
            (await db.Users.SingleAsync(u => u.Id == member.Id)).TrySubmitValidId("id.png", "selfie.png");
            await db.SaveChangesAsync();
        }

        var storage = new RecordingDocumentStorage();
        var result = await Submissions(host, storage).SubmitValidIdAsync(member.Id, new FakeFile(), new FakeFile());

        Assert.False(result.Succeeded);
        Assert.Empty(storage.Saved);
    }

    [Fact]
    public void The_profile_id_form_requires_the_selfie_too()
    {
        var form = new ValidIdFormViewModel { ValidId = new FakeFile() };
        var results = new List<ValidationResult>();

        Assert.False(Validator.TryValidateObject(form, new ValidationContext(form), results, validateAllProperties: true));
        Assert.Equal(AccountService.IdSelfieRequiredMessage, Assert.Single(results).ErrorMessage);
    }

    // ---- Who can open it ----

    [Fact]
    public async Task The_owner_can_open_their_own_selfie()
    {
        using var host = new AccountTestHost(_database);
        var member = await PendingMemberAsync("mine-id.png", "mine-selfie.png");
        var storage = new RecordingDocumentStorage();
        storage.Preload("mine-selfie.png", VerificationDocumentType.IdSelfie);

        var file = Assert.IsType<FileStreamResult>(await Profile(host, storage, member.Id).VerificationDocument(VerificationDocumentType.IdSelfie));

        Assert.Equal("image/png", file.ContentType);
        Assert.Equal(["mine-selfie.png"], storage.Opened);
    }

    [Fact]
    public async Task Another_member_gets_only_their_own_documents_never_someone_elses()
    {
        using var host = new AccountTestHost(_database);
        await PendingMemberAsync("victim-id.png", "victim-selfie.png");
        var stranger = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        var storage = new RecordingDocumentStorage();
        storage.Preload("victim-selfie.png", VerificationDocumentType.IdSelfie);

        var controller = Profile(host, storage, stranger.Id);
        var result = await controller.VerificationDocument(VerificationDocumentType.IdSelfie);

        Assert.IsType<NotFoundResult>(result);
        Assert.DoesNotContain("victim-selfie.png", storage.Opened);
    }

    [Fact]
    public async Task An_unknown_document_type_is_not_found()
    {
        using var host = new AccountTestHost(_database);
        var member = await PendingMemberAsync("id.png", "selfie.png");

        Assert.IsType<NotFoundResult>(await Profile(host, new RecordingDocumentStorage(), member.Id).VerificationDocument((VerificationDocumentType)99));
    }

    [Fact]
    public void Only_signed_in_members_reach_the_own_document_route_and_only_admins_the_review_route()
    {
        var own = typeof(ProfileController).GetMethod(nameof(ProfileController.VerificationDocument))!;
        Assert.Null(own.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal(AppRoles.Members, typeof(ProfileController).GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        Assert.Empty(own.GetParameters().Where(p => p.Name!.Contains("user", StringComparison.OrdinalIgnoreCase)));

        var review = typeof(VerificationsController).GetMethod(nameof(VerificationsController.Document))!;
        Assert.Null(review.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Equal(AppRoles.Admin, typeof(VerificationsController).GetCustomAttribute<AuthorizeAttribute>(inherit: true)!.Roles);
    }

    [Fact]
    public async Task Administrators_open_the_selfie_but_cannot_decide_on_it_alone()
    {
        using var host = new AccountTestHost(_database);
        var member = await PendingMemberAsync("rev-id.png", "rev-selfie.png");
        var storage = new RecordingDocumentStorage();
        storage.Preload("rev-selfie.png", VerificationDocumentType.IdSelfie);

        using var scope = host.Scope();
        var reviews = new VerificationReviewService(
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(),
            storage,
            _database.Notifier,
            _database.Clock);

        Assert.NotNull(await reviews.OpenDocumentAsync(member.Id, VerificationDocumentType.IdSelfie));
        Assert.Equal(["rev-selfie.png"], storage.Opened);
        Assert.Equal(ModerationResult.NotAllowed,
            await reviews.ReviewAsync(member.Id, VerificationDocumentType.IdSelfie, "rev-selfie.png", _database.Admin.Id, rejectionReason: null));

        var user = await FindAsync(member.Email!);
        Assert.Equal(IdVerificationStatus.Pending, user!.IdVerificationStatus);
        await using var db = _database.CreateContext();
        Assert.False(await db.ModerationLogs.AnyAsync(l => l.TargetUserId == member.Id));
    }

    // ---- Lifecycle ----

    [Fact]
    public async Task The_selfie_is_purged_with_the_id_30_days_after_review()
    {
        var member = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        await using (var db = _database.CreateContext())
        {
            var user = await db.Users.SingleAsync(u => u.Id == member.Id);
            user.TrySubmitValidId("purge-id.png", "purge-selfie.png");
            user.TryReviewValidId(_database.Admin.Id, rejectionReason: null, _database.Clock.GetUtcNow());
            await db.SaveChangesAsync();
        }

        _database.Clock.Advance(VerificationDocumentRetentionService.RetentionWindow + TimeSpan.FromDays(1));
        var storage = new RecordingDocumentStorage();
        await using (var db = _database.CreateContext())
        {
            Assert.Equal(2, await new VerificationDocumentRetentionService(db, storage, _database.Clock).PurgeExpiredAsync());
        }

        Assert.Equal(["purge-id.png", "purge-selfie.png"], storage.Deleted.Order());
        var purged = await FindAsync(member.Email!);
        Assert.Equal((null, null, IdVerificationStatus.Approved), (purged!.ValidIdFileName, purged.IdSelfieFileName, purged.IdVerificationStatus));
    }

    [Fact]
    public void Each_document_kind_maps_to_its_own_file()
    {
        var user = new ApplicationUser { UserName = "m", Email = "m@test.example", FullName = "M", Role = UserRole.Adopter };
        user.TrySubmitValidId("id.png", "selfie.png");

        Assert.Equal(("id.png", "selfie.png", (string?)null),
            (user.FileNameOf(VerificationDocumentType.ValidId), user.FileNameOf(VerificationDocumentType.IdSelfie), user.FileNameOf(VerificationDocumentType.ShelterCertificate)));
        Assert.Equal("selfie.png", user.ClearIdSelfieFile());
        Assert.Null(user.IdSelfieFileName);
    }

    // ---- Helpers ----

    /// <summary>A complete, valid registration form.</summary>
    private static RegisterViewModel Form(string email = "form@test.example") => FormWith(new FakeFile(), email);

    /// <summary>The same form with the given selfie (null for none).</summary>
    private static RegisterViewModel FormWith(IFormFile? selfie, string email = "form@test.example") => new()
    {
        GivenName = "Juan",
        Surname = "Dela Cruz",
        Email = email,
        PhoneNumber = "09171234567",
        DateOfBirth = new DateOnly(2000, 1, 1),
        Password = AccountTestHost.Password,
        ConfirmPassword = AccountTestHost.Password,
        Role = UserRole.Adopter,
        ValidId = new FakeFile(),
        IdSelfie = selfie,
        AcceptTerms = true,
    };

    private static List<ValidationResult> Validate(RegisterViewModel model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private async Task<ApplicationUser?> FindAsync(string email)
    {
        await using var db = _database.CreateContext();
        return await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email);
    }

    private async Task<ApplicationUser> PendingMemberAsync(string idFile, string selfieFile)
    {
        var member = await _database.AddUserAsync(UserRole.Adopter, verified: false);
        await using var db = _database.CreateContext();
        Assert.True((await db.Users.SingleAsync(u => u.Id == member.Id)).TrySubmitValidId(idFile, selfieFile));
        await db.SaveChangesAsync();
        return member;
    }

    private async Task<ApplicationUser> RejectedMemberAsync(string idFile, string selfieFile)
    {
        var member = await PendingMemberAsync(idFile, selfieFile);
        await using var db = _database.CreateContext();
        Assert.True((await db.Users.SingleAsync(u => u.Id == member.Id)).TryReviewValidId(_database.Admin.Id, "Blurry", _database.Clock.GetUtcNow()));
        await db.SaveChangesAsync();
        return member;
    }

    private static VerificationSubmissionService Submissions(AccountTestHost host, IVerificationDocumentStorage storage) =>
        new(host.Scope().ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>(), storage);

    private static ProfileController Profile(AccountTestHost host, IVerificationDocumentStorage storage, string signedInUserId) =>
        new(Submissions(host, storage), profiles: null!)
        {
            ControllerContext = new()
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, signedInUserId)], "Test")),
                },
            },
        };

    private (LocalVerificationDocumentStorage Storage, StoragePaths Paths) RealStorage()
    {
        var app = Path.Combine(_root, "app");
        Directory.CreateDirectory(app);
        var options = Options.Create(new StorageOptions
        {
            Root = Path.Combine(_root, "storage"),
            EncryptionKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        });
        var paths = new StoragePaths(options, new PhotoStorageTests.TestEnvironment(app));
        paths.EnsureCreated();
        return (new LocalVerificationDocumentStorage(paths, new AesGcmDocumentEncryptor(options), new SkiaPhotoSanitizer(),
            NullLogger<LocalVerificationDocumentStorage>.Instance), paths);
    }

    /// <summary>A real 8x8 PNG, so the sanitizer has a genuine image to rebuild.</summary>
    private static byte[] TinyPng()
    {
        using var bitmap = new SkiaSharp.SKBitmap(8, 8);
        bitmap.Erase(new SkiaSharp.SKColor(200, 120, 40));
        using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
        return image.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100).ToArray();
    }

    public void Dispose()
    {
        _database.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>An upload with any name, type and size, without allocating the bytes.</summary>
    private sealed class UploadFile(string fileName, string contentType, long length) : IFormFile
    {
        public string ContentType => contentType;

        public string ContentDisposition => string.Empty;

        public IHeaderDictionary Headers => new HeaderDictionary();

        public long Length => length;

        public string Name => "IdSelfie";

        public string FileName => fileName;

        public void CopyTo(Stream target) => throw new NotSupportedException();

        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Stream OpenReadStream() => throw new NotSupportedException();
    }
}
