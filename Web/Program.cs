using Infrastructure.Data;
using Infrastructure.Persistence.Seed;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Web.Data;
using Web.Filters;
using Web.Hubs;

var builder = WebApplication.CreateBuilder(args);

// ---- Connection strings (from User Secrets in development)
var identityConn = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing.");

var correspondingConn = builder.Configuration.GetConnectionString("correspondingConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:correspondingConnection is missing.");

_ = builder.Configuration.GetConnectionString("aradositeConnection")
    ?? throw new InvalidOperationException("ConnectionStrings:aradositeConnection is missing.");

// ---- MVC
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<BusinessRuleExceptionFilter>();
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});

// ---- Databases
builder.Services.AddDbContext<CorrespondenceDbContext>(options =>
    options.UseSqlServer(correspondingConn));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(identityConn));

builder.Services.AddScoped<IOrganizationDirectoryService, SqlOrganizationDirectoryService>();
builder.Services.AddScoped<ICorrespondenceAiService, RuleBasedCorrespondenceAiService>();
builder.Services.AddScoped<ISlaNotificationService, SlaNotificationService>();


builder.Services.Configure<SlaMonitorOptions>(
    builder.Configuration.GetSection("SlaMonitor"));
builder.Services.AddHostedService<SlaMonitoringBackgroundService>();

builder.Services.Configure<SlaNotificationOptions>(
    builder.Configuration.GetSection("SlaNotifications"));
builder.Services.AddScoped<ISlaNotificationService, SlaNotificationService>();
builder.Services.AddSignalR();
// ---- Health checks
// في Program.cs
builder.Services.AddHealthChecks()
    .AddCheck<Web.HealthChecks.CorrespondenceDbHealthCheck>(
        name: "correspondence-db",
        tags: ["ready"]);

// ---- Identity (login + roles)
builder.Services
    .AddIdentity<AppUser, IdentityRole>(options =>
    {
        options.Password.RequiredLength = 10;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.User.RequireUniqueEmail = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// ---- Everything requires login unless marked [AllowAnonymous]
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// ---- Application services
builder.Services.AddScoped<ICorrespondenceService, CorrespondenceService>();



builder.Services.Configure<RetentionOptions>(builder.Configuration.GetSection("Retention"));
builder.Services.AddSingleton<IDocumentManagementConnector>(sp =>
{
    var env = sp.GetRequiredService<IWebHostEnvironment>();
    var root = Path.Combine(env.ContentRootPath, "App_Data", "CorrespondenceFiles");
    return new LocalFileDmsConnector(root);
});
builder.Services.AddHostedService<RetentionWorkerService>();

var app = builder.Build();
app.MapHub<ChatHub>("/hubs/chat");

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();   // must come before UseAuthorization
app.UseAuthorization();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

await IdentitySeeder.SeedAsync(app.Services, app.Configuration);
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<CorrespondenceDbContext>();
    await db.Database.MigrateAsync();
    await DocumentTemplateSeed.EnsureSeededAsync(db);
}
await app.RunAsync();