using Catalog.Infrastructure;
using Identity.Infrastructure;
using Inventory.Infrastructure;
using Inventory.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Organization.Infrastructure;
using Photino.NET;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// Detect whether we run inside a container. The official .NET images set
// DOTNET_RUNNING_IN_CONTAINER=true; we also accept the "CONTAINER" marker
// (set by some orchestrators) as a fallback. In a container we serve plain
// HTTP and let an outer proxy terminate TLS.
var isContainer =
    string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase) ||
    string.Equals(Environment.GetEnvironmentVariable("CONTAINER"), "true", StringComparison.OrdinalIgnoreCase);

// Hosting knobs, overridable via configuration/env (Hosting__UseHttpsRedirection, ...).
var useHttpsRedirection = builder.Configuration.GetValue(
    "Hosting:UseHttpsRedirection", !isContainer);
var useSecureCookies = builder.Configuration.GetValue(
    "Hosting:UseSecureCookies", !isContainer);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddLocalization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddHealthChecks();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

#region Modules
var configuration = builder.Configuration;
builder.Services.AddIdentityModule(configuration);
builder.Services.AddInventoryModule(configuration);
builder.Services.AddCatalogModule(configuration);
builder.Services.AddOrganizationModule(configuration);
#endregion

// Host-owned authentication: the classic MVC cookie flow is the host's scheme.
// ((AddIdentityModule keeps its own JwtBearer registered for API surfaces — defaults
// here win because this call comes after it in registration order.)
builder.Services
    .AddAuthentication(options =>
    {
        // CookieAuthenticationDefaults.AuthenticationScheme == "Cookies"
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    })
    .AddCookie(options =>
    {
        // Account area routes (area = Account, controller = Account).
        options.LoginPath = "/Account/Account/Login";
        options.AccessDeniedPath = "/Account/Account/AccessDenied";

        options.Cookie.Name = "Stocka.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = useSecureCookies
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;

        options.Cookie.SameSite = SameSiteMode.Lax;

        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// Auto-migrate databases on startup. Enabled in Development and inside containers
// (override with "Database:AutoMigrate"). SQL Server may still be starting, so retry.
var autoMigrate = builder.Configuration.GetValue(
    "Database:AutoMigrate", app.Environment.IsDevelopment() || isContainer);

if (autoMigrate)
{
    using var scope = app.Services.CreateScope();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    async Task MigrateWithRetryAsync(Func<Task> migrate, string name)
    {
        const int maxAttempts = 10;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                await migrate();
                logger.LogInformation("{Context} database migrated.", name);
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts)
            {
                logger.LogWarning(ex, "Migration of {Context} failed (attempt {Attempt}/{Max}); retrying in 5s.",
                    name, attempt, maxAttempts);
                await Task.Delay(TimeSpan.FromSeconds(5));
            }
        }
    }

    try
    {
        var catalogCtx = scope.ServiceProvider.GetService<Catalog.Infrastructure.Contexts.CatalogDbContext>();
        if (catalogCtx != null) await MigrateWithRetryAsync(() => catalogCtx.Database.MigrateAsync(), "Catalog");

        var inventoryCtx = scope.ServiceProvider.GetService<InventoryDbContext>();
        if (inventoryCtx != null) await MigrateWithRetryAsync(() => inventoryCtx.Database.MigrateAsync(), "Inventory");

        var organizationCtx = scope.ServiceProvider.GetService<Organization.Infrastructure.Contexts.OrganizationDbContext>();
        if (organizationCtx != null) await MigrateWithRetryAsync(() => organizationCtx.Database.MigrateAsync(), "Organization");

        var identityCtx = scope.ServiceProvider.GetService<Identity.Infrastructure.Persistence.AppIdentityDbContext>();
        if (identityCtx != null) await MigrateWithRetryAsync(() => identityCtx.Database.MigrateAsync(), "Identity");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "An error occurred while migrating the database.");
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");

    // HSTS is only meaningful when this host actually serves HTTPS. In the
    // container deployment TLS is terminated upstream, so we skip it there.
    if (useHttpsRedirection)
    {
        app.UseHsts();
    }
}

if (useHttpsRedirection)
{
    app.UseHttpsRedirection();
}

var supportedCultures = new[] { new CultureInfo("ar"), new CultureInfo("en") };
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture("ar"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
});
app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

app.MapStaticAssets();
app.MapHealthChecks("/health");

//app.MapFallbackToFile("index.html");

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

#region Photino.NET single-instance lock and window
// The desktop window is a local-development convenience only. It must never
// run inside a container (no display) or when explicitly disabled.
var enableDesktopWindow = builder.Configuration.GetValue(
    "Hosting:EnableDesktopWindow", app.Environment.IsDevelopment() && !isContainer);

if (app.Environment.IsDevelopment() && enableDesktopWindow)
{
    // All endpoints must be mapped BEFORE the server starts: mapping after StartAsync
    // throws, and the window would load an app with no controllers registered.

    // Start Kestrel and wait until it is actually listening.
    app.StartAsync().GetAwaiter().GetResult();
    var url = app.Services.GetRequiredService<IServer>()
        .Features.Get<IServerAddressesFeature>()!.Addresses.First();

    var thread = new Thread(() =>
    {
        try
        {
            var window = new PhotinoWindow()
                .SetTitle("Stocka")
                .SetSize(1280, 800)
                .Center()
                .SetDevToolsEnabled(true)
                .SetContextMenuEnabled(true)
                .Load(url);

            window.WaitForClose();
        }
        finally
        {
            app.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
        }
    });

    if (OperatingSystem.IsWindows())
        thread.SetApartmentState(ApartmentState.STA);

    thread.Start();
    thread.Join();
}
else
{
    app.Run();
}
#endregion

