using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Web.Infrastructure;

/// <summary>
/// Helpers for the optional sample-data seeding step.
/// </summary>
public static class SeedData
{
    /// <summary>
    /// Configuration key that opts in the sample Nha Trang data. It defaults to <c>false</c>
    /// when absent, so tests and production never seed by accident.
    /// </summary>
    public const string EnabledKey = "SeedData:Enabled";

    /// <summary>
    /// Returns true only when <c>SeedData:Enabled</c> is explicitly set to true.
    /// The environment name is deliberately ignored: tests also run as Development.
    /// </summary>
    public static bool IsEnabled(IConfiguration configuration)
        => configuration.GetValue<bool>(EnabledKey);

    /// <summary>
    /// Seeds sample data when <c>SeedData:Enabled</c> is true, and does nothing otherwise.
    /// Never throws: a missing database or unapplied migration is logged and the
    /// application still starts.
    /// </summary>
    public static async Task SeedIfEnabledAsync(IConfiguration configuration, IServiceProvider services)
    {
        if (!IsEnabled(configuration))
        {
            return;
        }

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DbSeeder));

        try
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHashService>();
            await DbSeeder.SeedAsync(db, hasher, logger);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Seeding sample data failed. The application will continue to start.");
        }
    }

    /// <summary>
    /// Runs <see cref="SeedIfEnabledAsync"/> during startup and blocks until it finishes,
    /// so the data is available before the host starts serving requests. A seeding failure
    /// is logged and never stops the application.
    /// </summary>
    public static void UseSampleDataSeeding(this IHost app)
    {
        var configuration = app.Services.GetRequiredService<IConfiguration>();
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SeedData));

        var seedTask = SeedIfEnabledAsync(configuration, app.Services);
        try
        {
            seedTask.GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Seeding sample data failed. The application will continue to start.");
        }
    }
}
