using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Infrastructure;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

/// <summary>
/// End-to-end HTTP integration tests for Cookie Authentication, Admin RBAC, Anti-Forgery,
/// RateLimiter, lockout, OnValidatePrincipal, open-redirect protection, and overposting defense.
/// Uses EF Core InMemory — no SQL Server instance required.
/// </summary>
public class AuthIntegrationTests
{
    private static readonly BcryptPasswordHashService Hasher = new();
    private static readonly string AdminHash = Hasher.Hash(DbSeeder.AdminPassword);
    private static readonly string UserHash = Hasher.Hash(DbSeeder.UserPassword);
    private static readonly string LockedHash = Hasher.Hash(DbSeeder.LockedPassword);

    private static readonly Regex AntiforgeryTokenRegex = new(
        @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
        RegexOptions.Compiled);

    private sealed class AuthTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"AuthIntegration_{Guid.NewGuid():N}";
        private readonly string _environment;

        public AuthTestFactory(string environment = "Development")
        {
            _environment = environment;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(_environment);

            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [SeedData.EnabledKey] = "false",
                    ["ConnectionStrings:DefaultConnection"] =
                        "Server=(local);Database=DoesNotExist;Trusted_Connection=True;Connect Timeout=1;"
                });
            });

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_dbName));
            });
        }

        public async Task SeedAccountsAsync()
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            db.Users.AddRange(
                new User
                {
                    Username = DbSeeder.AdminUsername,
                    Email = "admin@nhatrang.local",
                    PasswordHash = AdminHash,
                    FullName = "Quản trị viên",
                    Role = "Admin",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },
                new User
                {
                    Username = DbSeeder.UserUsername,
                    Email = "user01@nhatrang.local",
                    PasswordHash = UserHash,
                    FullName = "Người dùng mẫu",
                    Role = "User",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                },
                new User
                {
                    Username = DbSeeder.LockedUsername,
                    Email = "lockeduser@nhatrang.local",
                    PasswordHash = LockedHash,
                    FullName = "Tài khoản bị khóa",
                    Role = "User",
                    IsActive = false,
                    CreatedAt = DateTime.UtcNow
                });

            await db.SaveChangesAsync();
        }
    }

    private static HttpClient CreateNoRedirectClient(AuthTestFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private static async Task<string> FetchAntiforgeryTokenAsync(HttpClient client, string path = "/Account/Login")
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiforgeryTokenRegex.Match(html);
        Assert.True(match.Success, $"Could not find __RequestVerificationToken in HTML from {path}.");
        return match.Groups[1].Value;
    }

    private static async Task<HttpResponseMessage> PostLoginAsync(
        HttpClient client,
        string username,
        string password,
        string? returnUrl = null,
        bool includeToken = true)
    {
        var formFields = new Dictionary<string, string>
        {
            ["Username"] = username,
            ["Password"] = password
        };

        if (returnUrl is not null)
        {
            formFields["ReturnUrl"] = returnUrl;
        }

        if (includeToken)
        {
            formFields["__RequestVerificationToken"] = await FetchAntiforgeryTokenAsync(client, "/Account/Login");
        }

        using var content = new FormUrlEncodedContent(formFields);
        return await client.PostAsync("/Account/Login", content);
    }

    [Fact]
    public async Task Unauthenticated_GetAdminDashboard_Redirects302ToLogin()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateNoRedirectClient(factory);

        var response = await client.GetAsync("/Admin/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unauthenticated_GetAdminRoot_Redirects302ToLogin()
    {
        using var factory = new AuthTestFactory();
        using var client = CreateNoRedirectClient(factory);

        var response = await client.GetAsync("/Admin");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StandardUser_GetAdminDashboard_RedirectsToAccessDeniedAndReturns403()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var loginResponse = await PostLoginAsync(client, DbSeeder.UserUsername, DbSeeder.UserPassword);
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.Equal("/", loginResponse.Headers.Location?.OriginalString);

        // Cookie auth middleware redirects forbidden requests (302) to /Account/AccessDenied.
        var adminResponse = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, adminResponse.StatusCode);
        Assert.NotNull(adminResponse.Headers.Location);
        Assert.StartsWith("/Account/AccessDenied", adminResponse.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);

        // Following the redirect to /Account/AccessDenied yields HTTP 403 Forbidden.
        var deniedResponse = await client.GetAsync(adminResponse.Headers.Location!.PathAndQuery);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);
    }

    [Fact]
    public async Task AdminUser_LoginAndGetAdminDashboard_Returns200AndSetsSecureCookieFlags()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var loginResponse = await PostLoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.Equal("/Admin/Dashboard", loginResponse.Headers.Location?.OriginalString);

        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var authCookie = Assert.Single(setCookies!, c => c.StartsWith("NhaTrangTravel.Auth=", StringComparison.Ordinal));
        Assert.Contains("httponly", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", authCookie, StringComparison.OrdinalIgnoreCase);

        var dashboardResponse = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboardResponse.StatusCode);
    }

    [Fact]
    public async Task PostLogin_MissingAntiforgeryToken_Returns400BadRequest()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await PostLoginAsync(
            client,
            DbSeeder.AdminUsername,
            DbSeeder.AdminPassword,
            includeToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetLogout_Returns405MethodNotAllowed()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var anonymousResponse = await client.GetAsync("/Account/Logout");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, anonymousResponse.StatusCode);

        await PostLoginAsync(client, DbSeeder.UserUsername, DbSeeder.UserPassword);
        var authenticatedResponse = await client.GetAsync("/Account/Logout");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, authenticatedResponse.StatusCode);
    }

    [Fact]
    public async Task PostLogout_WithValidToken_SignsOutAndClearsSession()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var loginResponse = await PostLoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);

        // Fetch a fresh anti-forgery token bound to the authenticated user identity.
        var token = await FetchAntiforgeryTokenAsync(client, "/Account/Login");
        using var logoutForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

        var logoutResponse = await client.PostAsync("/Account/Logout", logoutForm);
        Assert.Equal(HttpStatusCode.Redirect, logoutResponse.StatusCode);
        Assert.Equal("/", logoutResponse.Headers.Location?.OriginalString);

        var adminAfterLogout = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, adminAfterLogout.StatusCode);
        Assert.StartsWith("/Account/Login", adminAfterLogout.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("https://evil.com")]
    [InlineData("//evil.com/phish")]
    public async Task PostLogin_ExternalReturnUrl_IsIgnoredAgainstOpenRedirect(string maliciousReturnUrl)
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await PostLoginAsync(
            client,
            DbSeeder.AdminUsername,
            DbSeeder.AdminPassword,
            returnUrl: maliciousReturnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/Dashboard", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task PostLogin_SqlInjectionPayload_DoesNotAuthenticate()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await PostLoginAsync(client, "' OR '1'='1' --", "anything123");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) &&
                     cookies!.Any(c => c.StartsWith("NhaTrangTravel.Auth=", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task PostRegister_OverpostingRoleAdmin_AlwaysCreatesStandardUserWithBcryptHash()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var token = await FetchAntiforgeryTokenAsync(client, "/Account/Register");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Username"] = "new_tourist_01",
            ["Email"] = "newtourist@nhatrang.local",
            ["FullName"] = "Du khách Nha Trang",
            ["Password"] = "Tourist@123",
            ["ConfirmPassword"] = "Tourist@123",
            // Attempted overposting fields
            ["Role"] = "Admin",
            ["IsActive"] = "false",
            ["Id"] = "999"
        });

        var response = await client.PostAsync("/Account/Register", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.OriginalString);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleOrDefaultAsync(u => u.Username == "new_tourist_01");

        Assert.NotNull(user);
        Assert.Equal("User", user!.Role);
        Assert.True(user.IsActive);
        Assert.NotEqual(999, user.Id);
        Assert.True(Hasher.Verify("Tourist@123", user.PasswordHash));
    }

    [Fact]
    public async Task OnValidatePrincipal_WhenUserDeactivatedInDb_ForcesSignOutOnNextRequest()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var loginResponse = await PostLoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);

        var firstDashboard = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.OK, firstDashboard.StatusCode);

        // Simulate an admin disabling the account and the 60s IsActive cache expiring.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var admin = await db.Users.SingleAsync(u => u.Username == DbSeeder.AdminUsername);
            admin.IsActive = false;
            await db.SaveChangesAsync();

            var cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
            cache.Remove(AuthCookieEvents.BuildActiveCacheKey(admin.Id));
        }

        var secondDashboard = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, secondDashboard.StatusCode);
        Assert.StartsWith("/Account/Login", secondDashboard.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OnValidatePrincipal_WhenInactiveUserReactivated_DoesNotCacheFalseAndAllowsImmediateAccess()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var loginResponse = await PostLoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, loginResponse.StatusCode);
        Assert.True(loginResponse.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var authCookieHeader = Assert.Single(setCookies!, c => c.StartsWith("NhaTrangTravel.Auth=", StringComparison.Ordinal))
            .Split(';', 2)[0];

        int adminId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var admin = await db.Users.SingleAsync(u => u.Username == DbSeeder.AdminUsername);
            adminId = admin.Id;
            admin.IsActive = false;
            await db.SaveChangesAsync();

            var cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
            cache.Remove(AuthCookieEvents.BuildActiveCacheKey(adminId));
        }

        // Inactive request is rejected and must NOT cache false.
        var rejectedResponse = await client.GetAsync("/Admin/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, rejectedResponse.StatusCode);
        Assert.StartsWith("/Account/Login", rejectedResponse.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);

        using (var scope = factory.Services.CreateScope())
        {
            var cache = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
            Assert.False(cache.TryGetValue(AuthCookieEvents.BuildActiveCacheKey(adminId), out _));

            // Reactivate user in DB without touching cache.
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var admin = await db.Users.SingleAsync(u => u.Id == adminId);
            admin.IsActive = true;
            await db.SaveChangesAsync();
        }

        // Next request with the valid cookie succeeds immediately (no 60s stale false cache).
        using var reactivatedRequest = new HttpRequestMessage(HttpMethod.Get, "/Admin/Dashboard");
        reactivatedRequest.Headers.Add("Cookie", authCookieHeader);
        using var rawClient = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        var reactivatedResponse = await rawClient.SendAsync(reactivatedRequest);
        Assert.Equal(HttpStatusCode.OK, reactivatedResponse.StatusCode);
    }

    [Fact]
    public async Task PostLogin_FiveFailedAttempts_LocksOutSixthCorrectAttempt()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        for (var i = 0; i < 5; i++)
        {
            var failed = await PostLoginAsync(client, DbSeeder.UserUsername, "WrongPass@1");
            Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        }

        var sixthWithCorrectPassword = await PostLoginAsync(client, DbSeeder.UserUsername, DbSeeder.UserPassword);
        Assert.Equal(HttpStatusCode.OK, sixthWithCorrectPassword.StatusCode);
        Assert.False(sixthWithCorrectPassword.Headers.TryGetValues("Set-Cookie", out var cookies) &&
                     cookies!.Any(c => c.StartsWith("NhaTrangTravel.Auth=", StringComparison.Ordinal)));
        var decodedHtml = WebUtility.HtmlDecode(await sixthWithCorrectPassword.Content.ReadAsStringAsync());
        Assert.Contains("tạm thời bị khóa", decodedHtml, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PostLogin_ExceedingTenRequestsPerMinute_Returns429TooManyRequests()
    {
        using var factory = new AuthTestFactory();
        await factory.SeedAccountsAsync();
        using var client = CreateNoRedirectClient(factory);

        var token = await FetchAntiforgeryTokenAsync(client, "/Account/Login");

        // Send 10 requests with invalid form payload (short password) so they pass rate limiter
        // without hitting BCrypt, then verify the 11th request is rejected with 429.
        for (var i = 0; i < 10; i++)
        {
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Username"] = "ab",
                ["Password"] = "123"
            });
            var ok = await client.PostAsync("/Account/Login", form);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, ok.StatusCode);
        }

        using var eleventhForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Username"] = "ab",
            ["Password"] = "123"
        });
        var throttled = await client.PostAsync("/Account/Login", eleventhForm);
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }

    [Fact]
    public void CookieOptions_SecurePolicy_AdaptsToEnvironment()
    {
        using var devFactory = new AuthTestFactory(Environments.Development);
        var devOptions = devFactory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        Assert.Equal(CookieSecurePolicy.SameAsRequest, devOptions.Cookie.SecurePolicy);

        using var prodFactory = new AuthTestFactory(Environments.Production);
        var prodOptions = prodFactory.Services
            .GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        Assert.Equal(CookieSecurePolicy.Always, prodOptions.Cookie.SecurePolicy);
    }
}
