using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.FileProviders;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Data.Interceptors;
using StrayPetsAdoption.Web.Data.Seeding;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Addresses;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Chat;
using StrayPetsAdoption.Web.Services.Dashboards;
using StrayPetsAdoption.Web.Services.SavedPets;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.HappyTails;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Notifications;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Profiles;
using StrayPetsAdoption.Web.Services.RescueAlerts;
using StrayPetsAdoption.Web.Services.Storage;
using StrayPetsAdoption.Web.Services.Verification;

var builder = WebApplication.CreateBuilder(args);

// Staging is the local QA environment ("qa" launch profile): production-style errors and cookies,
// with the developer's user secrets and unpublished static assets. Environment variables and the command line still win.
if (builder.Environment.IsStaging())
{
    builder.Configuration
        .AddUserSecrets<Program>(optional: true)
        .AddEnvironmentVariables()
        .AddCommandLine(args);
    builder.WebHost.UseStaticWebAssets();
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

builder.AddFileStorage();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AuditTimestampInterceptor>();
builder.Services.AddDbContext<ApplicationDbContext>((services, options) => options
    .UseSqlServer(connectionString)
    .AddInterceptors(services.GetRequiredService<AuditTimestampInterceptor>())
    // Pets have a query filter; the queries that load applications with their pet opt out where it matters.
    .ConfigureWarnings(warnings => warnings.Ignore(
        CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.SignIn.RequireConfirmedEmail = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager<ApplicationSignInManager>()
    .AddClaimsPrincipalFactory<ApplicationUserClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

// Identity tokens are only used between verifying a reset code and choosing the new password.
builder.Services.Configure<DataProtectionTokenProviderOptions>(options =>
    options.TokenLifespan = VerificationCodePolicy.Lifetime);

// Re-check the account on every request: suspensions, role changes and badges take effect immediately.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/login";
    options.AccessDeniedPath = "/access-denied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    // The Development http profile has no TLS; everywhere else the cookie must be Secure.
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
});

builder.Services.AddEmail(builder.Configuration);
builder.Services.AddSingleton<IVerificationCodeGenerator, SixDigitCodeGenerator>();
builder.Services.AddScoped<IVerificationCodeService, VerificationCodeService>();
builder.Services.AddScoped<IVerificationCodeMailer, VerificationCodeMailer>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<IAccountSettingsService, AccountSettingsService>();
builder.Services.AddScoped<IUserProfileService, UserProfileService>();
builder.Services.AddScoped<IUserReviewService, UserReviewService>();
builder.Services.AddScoped<IChatService, ChatService>();
builder.Services.AddSingleton<IChatVideoStorage, LocalChatVideoStorage>();
builder.Services.AddSingleton<ICallSignalingBroker, CallSignalingBroker>();
builder.Services.AddScoped<IAdoptionUpdateService, AdoptionUpdateService>();
builder.Services.AddScoped<IHappyTailService, HappyTailService>();
builder.Services.AddScoped<IRescueAlertService, RescueAlertService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<ISavedPetService, SavedPetService>();
builder.Services.AddScoped<ISavedSearchAlertService, SavedSearchAlertService>();
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();

builder.Services.AddScoped<IPetCatalogService, PetCatalogService>();
builder.Services.AddScoped<IPetQuestionService, PetQuestionService>();
builder.Services.AddScoped<IPetManagementService, PetManagementService>();
builder.Services.AddScoped<IAdopterApplicationService, AdopterApplicationService>();
builder.Services.Configure<SiteOptions>(builder.Configuration.GetSection(SiteOptions.SectionName));
builder.Services.AddScoped<IAdoptionNotifier, AdoptionNotifier>();

// About 600 KB of PSGC data, read once and shared.
builder.Services.AddSingleton<IPhilippineAddressDirectory>(PhilippineAddressDirectory.Load(
    Path.Combine(AppContext.BaseDirectory, "Data", "Psgc", "psgc.json")));

// ZIP code hints from a local copy of the PHLPost ZIP Code Locator; nothing is fetched at run time.
builder.Services.AddSingleton<IPostalCodeHintService>(services => PhlPostPostalCodeCatalog.Load(
    Path.Combine(AppContext.BaseDirectory, "Data", "Psgc", "phlpost-zip.json"),
    services.GetRequiredService<IPhilippineAddressDirectory>()));
builder.Services.AddScoped<IApplicationReviewService, ApplicationReviewService>();

builder.Services.AddScoped<IVerificationSubmissionService, VerificationSubmissionService>();
builder.Services.AddScoped<IVerificationDocumentRetentionService, VerificationDocumentRetentionService>();
builder.Services.AddHostedService<VerificationDocumentCleanupWorker>();
builder.Services.AddScoped<IVerificationReviewService, VerificationReviewService>();
builder.Services.AddScoped<IUserModerationService, UserModerationService>();
builder.Services.AddScoped<IAccountReportService, AccountReportService>();
builder.Services.AddScoped<IListingModerationService, ListingModerationService>();
builder.Services.AddScoped<IModerationHistory, ModerationHistory>();

builder.Services.AddDataSeeding(builder.Configuration);
builder.Services.AddRouting(options => options.LowercaseUrls = true);
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

builder.Services.AddReverseProxySupport(builder.Configuration);
builder.Services.AddAuthRateLimiting(builder.Configuration);

var app = builder.Build();

app.PrepareStorage();
await app.MigrateDatabaseAsync();
await app.SeedDataAsync();

// Demo accounts and listings for local development; skipped once the database has real accounts.
if (app.Environment.IsDevelopment())
{
    await using var seedScope = app.Services.CreateAsyncScope();
    await DbInitializer.SeedAsync(seedScope.ServiceProvider);
}

// Configure the HTTP request pipeline. Forwarded headers come first so everything after sees the real scheme.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
}

// Friendly pages for 403, 404, 429 and other error codes that have no body of their own.
app.UseStatusCodePagesWithReExecute("/error/{0}");

app.UseHttpsRedirection();

// Uploads live outside the app folder; only the public uploads folder is served, never the storage root.
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(app.Services.GetRequiredService<StoragePaths>().Uploads),
    RequestPath = LocalPhotoStorage.RequestPath,
    OnPrepareResponse = context => context.Context.Response.Headers.XContentTypeOptions = "nosniff",
});

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();
app.UseWebSockets();

app.Map("/ws/call/{id:int}", async (int id, HttpContext context, IChatService chatService, ICallSignalingBroker broker) =>
{
    if (!context.WebSockets.IsWebSocketRequest)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return;
    }

    var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    if (string.IsNullOrEmpty(userId))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }

    var thread = await chatService.OpenAsync(id, userId, viewerIsAdmin: false);
    if (thread is not { CanSend: true })
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return;
    }

    var senderName = thread.ViewerId == thread.Adopter.Id ? thread.Adopter.DisplayName : thread.Rescuer.DisplayName;
    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    await broker.HandleWebSocketAsync(id, userId, senderName, thread.Counterpart.Id, socket, context.RequestAborted);
});

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
