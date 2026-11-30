using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using StrayPetsAdoption.Web.Data;
using StrayPetsAdoption.Web.Data.Interceptors;
using StrayPetsAdoption.Web.Data.Seeding;
using StrayPetsAdoption.Web.Hosting;
using StrayPetsAdoption.Web.Identity;
using StrayPetsAdoption.Web.Models.Entities;
using StrayPetsAdoption.Web.Services.Accounts;
using StrayPetsAdoption.Web.Services.Applications;
using StrayPetsAdoption.Web.Services.Documents;
using StrayPetsAdoption.Web.Services.Email;
using StrayPetsAdoption.Web.Services.Moderation;
using StrayPetsAdoption.Web.Services.Pets;
using StrayPetsAdoption.Web.Services.Photos;
using StrayPetsAdoption.Web.Services.Verification;

var builder = WebApplication.CreateBuilder(args);

// Staging is the local QA environment ("qa" launch profile): production-style errors and cookies,
// with the developer's user secrets and unpublished static assets. Environment variables still win.
if (builder.Environment.IsStaging())
{
    builder.Configuration.AddUserSecrets<Program>(optional: true).AddEnvironmentVariables();
    builder.WebHost.UseStaticWebAssets();
}

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

builder.AddPersistentDataProtection();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AuditTimestampInterceptor>();
builder.Services.AddDbContext<ApplicationDbContext>((services, options) => options
    .UseSqlServer(connectionString)
    .AddInterceptors(services.GetRequiredService<AuditTimestampInterceptor>()));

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
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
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
builder.Services.AddScoped<IPasswordResetService, PasswordResetService>();

builder.Services.AddSingleton<IPhotoSanitizer, SkiaPhotoSanitizer>();
builder.Services.AddSingleton<IPhotoStorage, LocalPhotoStorage>();
builder.Services.AddScoped<IPetCatalogService, PetCatalogService>();
builder.Services.AddScoped<IPetManagementService, PetManagementService>();
builder.Services.AddScoped<IAdopterApplicationService, AdopterApplicationService>();
builder.Services.AddScoped<IApplicationReviewService, ApplicationReviewService>();

builder.Services.AddSingleton<IVerificationDocumentStorage, LocalVerificationDocumentStorage>();
builder.Services.AddScoped<IVerificationSubmissionService, VerificationSubmissionService>();
builder.Services.AddScoped<IVerificationReviewService, VerificationReviewService>();
builder.Services.AddScoped<IUserModerationService, UserModerationService>();
builder.Services.AddScoped<IListingModerationService, ListingModerationService>();
builder.Services.AddScoped<IModerationHistory, ModerationHistory>();

builder.Services.AddDataSeeding(builder.Configuration);
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

// Behind a tunnel or reverse proxy on this machine, recover the visitor's address and https scheme.
// Only loopback proxies are trusted (the default), so remote clients cannot forge these headers.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

var app = builder.Build();

app.EnsureStorageFolders();
await app.MigrateDatabaseAsync();
await app.SeedDataAsync();

// Configure the HTTP request pipeline. Forwarded headers come first so everything after sees the real scheme.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Uploads appear at runtime, so MapStaticAssets (build-time files only) cannot serve them.
var uploadsPath = Path.Combine(app.Environment.WebRootPath, LocalPhotoStorage.UploadsFolder);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsPath),
    RequestPath = $"/{LocalPhotoStorage.UploadsFolder}",
    OnPrepareResponse = context => context.Context.Response.Headers.XContentTypeOptions = "nosniff",
});

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Verifications}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
