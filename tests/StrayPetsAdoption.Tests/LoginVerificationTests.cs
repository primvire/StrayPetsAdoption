using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StrayPetsAdoption.Tests.Infrastructure;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Tests;

/// <summary>Registration sends a code at once; login tells unknown emails apart and re-sends codes to unverified accounts.</summary>
public class LoginVerificationTests : IDisposable
{
    private const string Password = "Passw0rd!x";

    private readonly TestDatabase _database = new();
    private readonly ServiceProvider _services;
    private readonly CapturingEmailSender _emails = new();

    public LoginVerificationTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_database.Clock);
        services.AddScoped(_ => _database.CreateContext());
        services.AddAuthentication();
        services.AddHttpContextAccessor();
        services
            .AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.SignIn.RequireConfirmedEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddSignInManager<ApplicationSignInManager>();
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Enum.GetNames<UserRole>())
        {
            roles.CreateAsync(new IdentityRole(role)).GetAwaiter().GetResult();
        }
    }

    [Fact]
    public async Task Registration_sends_a_verification_code_at_once()
    {
        var result = await Accounts().RegisterAsync(new RegistrationRequest(
            "New Adopter", "new@test.example", Password, UserRole.Adopter, new FakeFile(), ShelterName: null, ShelterCertificate: null));

        Assert.True(result.Succeeded);
        Assert.True(result.EmailSent);
        var email = Assert.Single(_emails.Sent);
        Assert.Equal("new@test.example", email.To);
        Assert.Equal("Verify your email address", email.Subject);
    }

    [Fact]
    public async Task Unknown_email_is_reported_and_nothing_is_sent()
    {
        Assert.Equal(LoginResult.AccountNotFound, await Accounts().LoginAsync("nobody@test.example", Password, rememberMe: false));
        Assert.Empty(_emails.Sent);
    }

    [Fact]
    public async Task Unverified_login_sends_a_new_code_that_replaces_the_old_one()
    {
        var user = await CreateAsync("late@test.example");
        await Accounts().ResendVerificationCodeAsync(user.Email!);
        var oldCode = CodeIn(_emails.Sent[^1]);

        _database.Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(LoginResult.VerificationCodeSent, await Accounts().LoginAsync(user.Email!, Password, rememberMe: false));

        var newCode = CodeIn(_emails.Sent[^1]);
        Assert.Equal(2, _emails.Sent.Count);
        if (oldCode != newCode)
        {
            Assert.False(await Accounts().VerifyEmailAsync(user.Email!, oldCode));
        }

        Assert.True(await Accounts().VerifyEmailAsync(user.Email!, newCode));
    }

    [Fact]
    public async Task Unverified_login_within_the_cooldown_sends_nothing_and_keeps_the_last_code()
    {
        var user = await CreateAsync("quick@test.example");
        await Accounts().ResendVerificationCodeAsync(user.Email!);
        var code = CodeIn(Assert.Single(_emails.Sent));

        Assert.Equal(LoginResult.EmailNotConfirmed, await Accounts().LoginAsync(user.Email!, Password, rememberMe: false));

        Assert.Single(_emails.Sent);
        Assert.True(await Accounts().VerifyEmailAsync(user.Email!, code));
    }

    [Fact]
    public async Task Unverified_login_with_a_wrong_password_sends_nothing()
    {
        var user = await CreateAsync("guess@test.example");

        Assert.Equal(LoginResult.InvalidCredentials, await Accounts().LoginAsync(user.Email!, "Wrong-123!", rememberMe: false));
        Assert.Empty(_emails.Sent);
    }

    [Fact]
    public async Task Suspended_unverified_account_gets_no_code()
    {
        var user = await CreateAsync("blocked@test.example", suspended: true);

        Assert.Equal(LoginResult.Suspended, await Accounts().LoginAsync(user.Email!, Password, rememberMe: false));
        Assert.Empty(_emails.Sent);
    }

    private AccountService Accounts()
    {
        // A scope per call, as each web request gets one.
        var scope = _services.CreateScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var codes = new VerificationCodeService(db, new SixDigitCodeGenerator(), new PasswordHasher<ApplicationUser>(), _database.Clock);
        var mailer = new VerificationCodeMailer(codes, _emails, NullLogger<VerificationCodeMailer>.Instance);
        return new AccountService(
            db,
            provider.GetRequiredService<UserManager<ApplicationUser>>(),
            provider.GetRequiredService<SignInManager<ApplicationUser>>(),
            codes,
            mailer,
            new FakeDocumentStorage());
    }

    private async Task<ApplicationUser> CreateAsync(string email, bool suspended = false)
    {
        using var scope = _services.CreateScope();
        var user = new ApplicationUser { UserName = email, Email = email, FullName = "Member", Role = UserRole.Adopter };
        if (suspended)
        {
            user.TrySuspend("Test");
        }

        var result = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        return user;
    }

    private static string CodeIn(EmailMessage message) =>
        System.Text.RegularExpressions.Regex.Match(message.Body, "[0-9]{6}").Value;

    public void Dispose()
    {
        _services.Dispose();
        _database.Dispose();
    }

    private sealed class CapturingEmailSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];

        public Task SendAsync(EmailMessage message)
        {
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeDocumentStorage : IVerificationDocumentStorage
    {
        public Task<DocumentSaveResult> SaveAsync(IFormFile file, VerificationDocumentType type) =>
            Task.FromResult(DocumentSaveResult.Saved($"{Guid.NewGuid():N}.png.enc"));

        public StoredDocument? Open(string fileName) => null;

        public void Delete(string? fileName)
        {
        }
    }

    private sealed class FakeFile : IFormFile
    {
        public string ContentType => "image/png";

        public string ContentDisposition => string.Empty;

        public IHeaderDictionary Headers => new HeaderDictionary();

        public long Length => 1;

        public string Name => "ValidId";

        public string FileName => "id.png";

        public void CopyTo(Stream target) => target.WriteByte(0);

        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default) =>
            target.WriteAsync(new byte[] { 0 }, cancellationToken).AsTask();

        public Stream OpenReadStream() => new MemoryStream([0]);
    }
}
