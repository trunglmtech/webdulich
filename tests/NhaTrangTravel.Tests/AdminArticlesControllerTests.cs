using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class AdminArticlesControllerTests
{
    private static string ExtractAntiforgeryToken(string html)
    {
        var match = Regex.Match(
            html,
            @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
            RegexOptions.IgnoreCase);
        Assert.True(match.Success, "Expected antiforgery token input in HTML.");
        return match.Groups[1].Value;
    }

    [Fact]
    public async Task Get_AdminArticles_Unauthenticated_Redirects302ToLogin()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: null);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/Admin/Articles");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? string.Empty);
    }

    [Fact]
    public async Task Get_AdminArticles_UserRole_Returns403Forbidden()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "User");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/Admin/Articles");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Post_Approve_MissingAntiforgery_Returns400()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedPendingArticleAsync(factory, "Bài viết kiểm tra CSRF");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync($"/Admin/Articles/Approve/{articleId}", new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Post_Approve_PublishesArticleImmediatelyToPublicListAndDetails()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedPendingArticleAsync(factory, "Bài viết chờ duyệt để công khai", "bai-viet-cho-duyet-de-cong-khai");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Before approve: 404 on public details
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/bai-viet/bai-viet-cho-duyet-de-cong-khai")).StatusCode);

        // Admin index shows pending article
        var indexResp = await client.GetAsync("/Admin/Articles");
        Assert.Equal(HttpStatusCode.OK, indexResp.StatusCode);
        var indexHtml = await indexResp.Content.ReadAsStringAsync();
        Assert.Contains("Bài viết chờ duyệt để công khai", WebUtility.HtmlDecode(indexHtml));
        var token = ExtractAntiforgeryToken(indexHtml);

        var approveResp = await client.PostAsync(
            $"/Admin/Articles/Approve/{articleId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, approveResp.StatusCode);

        // After approve: immediately visible on /bai-viet/{slug} and /bai-viet
        var publicDetail = await client.GetAsync("/bai-viet/bai-viet-cho-duyet-de-cong-khai");
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);

        var publicListHtml = WebUtility.HtmlDecode(await (await client.GetAsync("/bai-viet")).Content.ReadAsStringAsync());
        Assert.Contains("Bài viết chờ duyệt để công khai", publicListHtml);
    }

    [Fact]
    public async Task Post_Reject_MarksArticleRejectedAndKeepsHiddenFromPublic()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedPendingArticleAsync(factory, "Bài viết sẽ bị từ chối", "bai-viet-se-bi-tu-choi");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var detailResp = await client.GetAsync($"/Admin/Articles/Details/{articleId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var token = ExtractAntiforgeryToken(await detailResp.Content.ReadAsStringAsync());

        var rejectResp = await client.PostAsync(
            $"/Admin/Articles/Reject/{articleId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, rejectResp.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var article = await db.Articles.SingleAsync(a => a.Id == articleId);
        Assert.Equal(ArticleStatuses.Rejected, article.Status);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/bai-viet/bai-viet-se-bi-tu-choi")).StatusCode);
    }

    private static async Task<int> SeedPendingArticleAsync(
        AdminArticlesTestFactory factory,
        string title,
        string? slug = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var article = new Article
        {
            Title = title,
            Slug = slug ?? "slug-" + Guid.NewGuid().ToString("N")[..8],
            Content = "Nội dung bài viết kiểm duyệt có đầy đủ hơn năm mươi ký tự hợp lệ cho kiểm thử tích hợp.",
            Region = RegionLabels.NhaTrangKey,
            AuthorName = "Khách Du Lịch",
            Status = ArticleStatuses.Pending,
            CreatedAt = DateTime.UtcNow
        };
        db.Articles.Add(article);
        await db.SaveChangesAsync();
        return article.Id;
    }

    private sealed class AdminArticlesTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = "AdminArticlesTest-" + Guid.NewGuid().ToString("N");
        private readonly string? _role;

        public AdminArticlesTestFactory(string? authenticatedRole)
        {
            _role = authenticatedRole;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(opt => opt.UseInMemoryDatabase(_dbName));

                if (_role is not null)
                {
                    services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                        options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                        options.DefaultForbidScheme = TestAuthHandler.SchemeName;
                    }).AddScheme<TestAuthOptions, TestAuthHandler>(TestAuthHandler.SchemeName, opt => opt.Role = _role);
                }
            });
        }
    }

    private sealed class TestAuthOptions : AuthenticationSchemeOptions
    {
        public string Role { get; set; } = "User";
    }

    private sealed class TestAuthHandler : AuthenticationHandler<TestAuthOptions>
    {
        public const string SchemeName = "TestAuth";

        public TestAuthHandler(
            IOptionsMonitor<TestAuthOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder)
            : base(options, logger, encoder)
        {
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Name, Options.Role.ToLowerInvariant()),
                new Claim(ClaimTypes.Role, Options.Role)
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
    }
}
