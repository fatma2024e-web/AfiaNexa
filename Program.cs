using System.Text.Encodings.Web;
using System.Text.Unicode;
using MediLink.Data;
using MediLink.Models;
using MediLink.Security;
using MediLink.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

var dbProvider = builder.Configuration["Database:Provider"] ?? "Sqlite";

builder.Services.AddDbContext<MediLinkDbContext>(options =>
{
    if (string.Equals(dbProvider, "PostgreSQL", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(dbProvider, "Postgres", StringComparison.OrdinalIgnoreCase))
    {
        var pgConn = builder.Configuration.GetConnectionString("PostgreSqlConnection");
        if (string.IsNullOrWhiteSpace(pgConn))
        {
            throw new InvalidOperationException(
                "Database:Provider is set to PostgreSQL, but ConnectionStrings:PostgreSqlConnection is empty. " +
                "Set it via environment variables or dotnet user-secrets.");
        }

        options.UseNpgsql(pgConn);
    }
    else
    {
        var sqliteConn = builder.Configuration.GetConnectionString("SqliteConnection") ?? "Data Source=medilink_dev.db";
        options.UseSqlite(sqliteConn);
    }
});

builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequiredLength = 10;

    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);

    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<MediLinkDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.AddPolicy(AppPolicies.CanManageUsers, policy =>
        policy.RequireRole(AppRoles.HospitalAdministrator));

    options.AddPolicy(AppPolicies.CanManagePatientAccounts, policy =>
        policy.RequireRole(AppRoles.HospitalAdministrator, AppRoles.Nurse, AppRoles.Doctor));

    options.AddPolicy(AppPolicies.CanViewAuditLog, policy =>
        policy.RequireRole(AppRoles.ITSecurityAdministrator, AppRoles.HospitalAdministrator));

    options.AddPolicy(AppPolicies.CanAccessPatients, policy =>
        policy.RequireRole(AppRoles.Nurse, AppRoles.Doctor));

    options.AddPolicy(AppPolicies.CanEditMedicalRecords, policy =>
        policy.RequireRole(AppRoles.Nurse, AppRoles.Doctor));

    options.AddPolicy(AppPolicies.CanCreateClinicalEntries, policy =>
        policy.RequireRole(AppRoles.Doctor));

    options.AddPolicy(AppPolicies.CanAccessReferrals, policy =>
        policy.RequireRole(AppRoles.Doctor, AppRoles.Nurse, AppRoles.ReceivingHospitalStaff, AppRoles.HospitalAdministrator));

    options.AddPolicy(AppPolicies.CanManageIncomingReferrals, policy =>
        policy.RequireRole(AppRoles.ReceivingHospitalStaff));

    options.AddPolicy(AppPolicies.CanViewEmergencySummary, policy =>
        policy.RequireRole(AppRoles.Nurse, AppRoles.Doctor, AppRoles.ReceivingHospitalStaff));

    options.AddPolicy(AppPolicies.CanAccessEmergencyIntake, policy =>
        policy.RequireRole(AppRoles.Nurse, AppRoles.Doctor));

    options.AddPolicy(AppPolicies.CanViewReports, policy =>
        policy.RequireRole(
            AppRoles.HospitalAdministrator,
            AppRoles.Doctor,
            AppRoles.Nurse,
            AppRoles.ReceivingHospitalStaff,
            AppRoles.ITSecurityAdministrator));

    options.AddPolicy(AppPolicies.CanAccessPatientPortal, policy =>
        policy.RequireRole(AppRoles.Patient));
});

var dataProtectionBuilder = builder.Services.AddDataProtection().SetApplicationName("MediLink");
var configuredKeyPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(configuredKeyPath))
{
    var keyPath = Path.IsPathRooted(configuredKeyPath)
        ? configuredKeyPath
        : Path.Combine(builder.Environment.ContentRootPath, configuredKeyPath);
    Directory.CreateDirectory(keyPath);
    dataProtectionBuilder.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
    if (OperatingSystem.IsWindows() && builder.Configuration.GetValue("DataProtection:ProtectKeysWithDpapi", true))
    {
        dataProtectionBuilder.ProtectKeysWithDpapi();
    }
}
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AppText>();
builder.Services.AddScoped<UserContextService>();
builder.Services.AddScoped<AuditService>();
builder.Services.AddSingleton<QrCodeService>();
builder.Services.AddSingleton<EmergencyIntakeProofService>();
builder.Services.AddScoped<ReferralWorkflowService>();
builder.Services.AddSingleton<AssistiveAiService>();
builder.Services.AddScoped<OperationalAiService>();
builder.Services.Configure<HelpAssistantOptions>(builder.Configuration.GetSection("HelpAssistant"));
builder.Services.AddHttpClient<HelpAssistantClient>();

builder.Services.AddRazorPages(options =>
{
    options.Conventions.AllowAnonymousToPage("/Account/Login");
    options.Conventions.AllowAnonymousToPage("/Account/AccessDenied");
    options.Conventions.AllowAnonymousToPage("/SetLanguage");
    options.Conventions.AllowAnonymousToPage("/Error");
});

builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
{
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All);
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

var app = builder.Build();

var resetSeed = args.Contains("--reset-seed", StringComparer.OrdinalIgnoreCase);
var seedOnly = args.Contains("--seed", StringComparer.OrdinalIgnoreCase) || resetSeed;

await DbSeeder.SeedAsync(app.Services, resetExisting: resetSeed);

if (seedOnly)
{
    Console.WriteLine(resetSeed
        ? "MediLink database reset and seeded with synthetic data."
        : "MediLink database migrated and seeded with synthetic data.");
    return;
}

app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
