using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Models.Enums;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Verification;

namespace StrayPetsAdoption.Tests.Infrastructure;

/// <summary>Real ASP.NET Core Identity on the test database, with emails captured instead of sent.</summary>
public sealed class AccountTestHost : IDisposable
{
    public const string Password = "Passw0rd!x";

    private readonly ServiceProvider _services;

    public AccountTestHost(TestDatabase database)
    {
        Database = database;
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(database.Clock);
        services.AddScoped(_ => database.CreateContext());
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
            .AddSignInManager<ApplicationSignInManager>()
            .AddClaimsPrincipalFactory<ApplicationUserClaimsPrincipalFactory>();
        _services = services.BuildServiceProvider();

        using var scope = _services.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Enum.GetNames<UserRole>())
        {
            roles.CreateAsync(new IdentityRole(role)).GetAwaiter().GetResult();
        }
    }

    public TestDatabase Database { get; }

    public List<EmailMessage> SentEmails { get; } = [];

    /// <summary>A scope of the Identity services (UserManager, SignInManager), as one web request gets.</summary>
    public IServiceScope Scope() => _services.CreateScope();

    /// <summary>A new service in its own scope, as each web request gets.</summary>
    public AccountService Accounts() => Accounts(new FakeDocumentStorage());

    /// <summary>The account service with the given document storage, to see what registration stores.</summary>
    public AccountService Accounts(IVerificationDocumentStorage documents)
    {
        var provider = _services.CreateScope().ServiceProvider;
        var db = provider.GetRequiredService<ApplicationDbContext>();
        var codes = new VerificationCodeService(db, new SixDigitCodeGenerator(), new PasswordHasher<ApplicationUser>(), Database.Clock);
        var mailer = new VerificationCodeMailer(codes, new CapturingEmailSender(SentEmails), NullLogger<VerificationCodeMailer>.Instance);
        return new AccountService(
            db,
            provider.GetRequiredService<UserManager<ApplicationUser>>(),
            provider.GetRequiredService<SignInManager<ApplicationUser>>(),
            codes,
            mailer,
            documents,
            Database.Clock);
    }

    public async Task<ApplicationUser> CreateUserAsync(string email, bool suspended = false, string fullName = "Member")
    {
        using var scope = _services.CreateScope();
        var user = new ApplicationUser { UserName = email, Email = email, FullName = fullName, Role = UserRole.Adopter };
        if (suspended)
        {
            user.TrySuspend("Test");
        }

        var result = await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user, Password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));
        return user;
    }

    /// <summary>The claims a sign-in would put in the cookie.</summary>
    public async Task<System.Security.Claims.ClaimsPrincipal> PrincipalForAsync(string userId)
    {
        using var scope = _services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var factory = scope.ServiceProvider.GetRequiredService<IUserClaimsPrincipalFactory<ApplicationUser>>();
        return await factory.CreateAsync((await users.FindByIdAsync(userId))!);
    }

    public static RegistrationRequest Registration(
        string email,
        bool acceptedTerms = true,
        string phoneNumber = "09171234567",
        DateOnly? dateOfBirth = null) => new(
        "New", "Adopter", Suffix: null, email, phoneNumber, Password, UserRole.Adopter, new FakeFile(), ShelterName: null, ShelterCertificate: null, acceptedTerms, dateOfBirth ?? new DateOnly(2000, 1, 1), new FakeFile());

    public void Dispose() => _services.Dispose();

    private sealed class CapturingEmailSender(List<EmailMessage> sent) : IEmailSender
    {
        public Task SendAsync(EmailMessage message)
        {
            sent.Add(message);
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
}

/// <summary>An uploaded file with the given name and bytes.</summary>
public sealed class FakeFile(byte[]? content = null, string fileName = "id.png") : IFormFile
{
    private readonly byte[] _content = content ?? [0];

    public string ContentType => "image/png";

    public string ContentDisposition => string.Empty;

    public IHeaderDictionary Headers => new HeaderDictionary();

    public long Length => _content.Length;

    public string Name => "File";

    public string FileName => fileName;

    public void CopyTo(Stream target) => target.Write(_content);

    public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default) =>
        target.WriteAsync(_content, cancellationToken).AsTask();

    public Stream OpenReadStream() => new MemoryStream(_content);
}
