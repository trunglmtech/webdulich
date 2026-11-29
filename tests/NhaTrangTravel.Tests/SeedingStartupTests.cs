using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Infrastructure;

namespace NhaTrangTravel.Tests;

/// <summary>
/// Verifies the seeding toggle end-to-end through the real host: a disabled flag creates no
/// rows, and an unreachable database never stops the application from starting.
/// </summary>
public class SeedingStartupTests
{
    private sealed class SeedingFactory : WebApplicationFactory<Program>
    {
        private readonly string _seedEnabled;
        private readonly string _connectionString;

        public SeedingFactory(string seedEnabled, string connectionString)
        {
            _seedEnabled = seedEnabled;
            _connectionString = connectionString;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Development);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [SeedData.EnabledKey] = _seedEnabled,
                    ["ConnectionStrings:DefaultConnection"] = _connectionString
                });
            });

            // A single shared in-memory store lets the test see what the host seeded.
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase("SeedingStartupDb"));
            });
        }
    }

    [Fact]
    public async Task SeedingDisabled_DoesNotCreateData()
    {
        using var factory = new SeedingFactory(
            seedEnabled: "false",
            connectionString: "Server=(local);Database=DoesNotExist;Trusted_Connection=True;Connect Timeout=1;");

        using var client = factory.CreateClient(); // triggers host startup
        await client.GetAsync("/");

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.Categories.CountAsync());
        Assert.Equal(0, await db.Places.CountAsync());
    }

    [Fact]
    public async Task SeedingEnabled_WithUnreachableDatabase_StillStartsAndServesRequests()
    {
        // Seeding is on, but the real connection cannot be opened. The host must still start
        // and serve because the seed step logs and swallows the failure.
        using var factory = new SeedingFactory(
            seedEnabled: "true",
            connectionString: "Server=(local);Database=DoesNotExist;Trusted_Connection=True;Connect Timeout=1;");

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }
}
