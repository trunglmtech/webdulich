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

    // 1. Chưa đăng nhập GET /Admin/Articles -> 302 tới Login
    [Fact]
    public async Task Get_AdminArticles_Unauthenticated_Redirects302ToLogin()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: null);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/Admin/Articles");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? string.Empty);
    }

    // 2. Role = User GET /Admin/Articles -> 403
    [Fact]
    public async Task Get_AdminArticles_UserRole_Returns403Forbidden()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "User");
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/Admin/Articles");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // 3. Role = User POST /Admin/Articles/Approve/{id} -> 403 và dữ liệu không đổi
    [Fact]
    public async Task Post_Approve_UserRole_Returns403AndDoesNotChangeStatus()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "User");
        var articleId = await SeedArticleAsync(factory, "Bài viết không được user duyệt");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = ExtractAntiforgeryToken(await (await client.GetAsync("/bai-viet/dang-bai")).Content.ReadAsStringAsync());
        var response = await client.PostAsync(
            $"/Admin/Articles/Approve/{articleId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(ArticleStatuses.Pending, (await db.Articles.SingleAsync(a => a.Id == articleId)).Status);
    }

    // 4. Role = User POST /Admin/Articles/Reject/{id} -> 403 và dữ liệu không đổi
    [Fact]
    public async Task Post_Reject_UserRole_Returns403AndDoesNotChangeStatus()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "User");
        var articleId = await SeedArticleAsync(factory, "Bài viết không được user từ chối");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = ExtractAntiforgeryToken(await (await client.GetAsync("/bai-viet/dang-bai")).Content.ReadAsStringAsync());
        var response = await client.PostAsync(
            $"/Admin/Articles/Reject/{articleId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(ArticleStatuses.Pending, (await db.Articles.SingleAsync(a => a.Id == articleId)).Status);
    }

    // 5. Role = Admin GET /Admin/Articles -> 200, thấy bài pending
    [Fact]
    public async Task Get_AdminArticles_AdminRole_Returns200WithPendingArticles()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        await SeedArticleAsync(factory, "Bài viết đang chờ duyệt hiển thị cho Admin");

        var client = factory.CreateClient();
        var response = await client.GetAsync("/Admin/Articles");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Bài viết đang chờ duyệt hiển thị cho Admin", html);
    }

    // 6. GET /Admin/Articles/Details/{id} bài pending -> 200
    [Fact]
    public async Task Get_Details_PendingArticle_Returns200WithFullContent()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedArticleAsync(factory, "Chi tiết bài pending cần kiểm duyệt");

        var client = factory.CreateClient();
        var response = await client.GetAsync($"/Admin/Articles/Details/{articleId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Chi tiết bài pending cần kiểm duyệt", html);
    }

    // 7. GET /Admin/Articles/Details/{id} id không tồn tại -> 404
    [Fact]
    public async Task Get_Details_NonExistentId_Returns404()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var client = factory.CreateClient();

        var response = await client.GetAsync("/Admin/Articles/Details/99999");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // 8. POST Approve thiếu anti-forgery -> 400
    [Fact]
    public async Task Post_Approve_MissingAntiforgery_Returns400()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedArticleAsync(factory, "Bài viết kiểm tra CSRF Approve");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync(
            $"/Admin/Articles/Approve/{articleId}",
            new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // 9. POST Approve hợp lệ -> 302, Status = approved, bài hiện ở /bai-viet và /bai-viet/{slug}
    [Fact]
    public async Task Post_Approve_ValidRequest_Redirects302_AndPublishesImmediately()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedArticleAsync(factory, "Bài viết chờ duyệt để công khai", "bai-viet-cho-duyet-de-cong-khai");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/bai-viet/bai-viet-cho-duyet-de-cong-khai")).StatusCode);

        var indexHtml = await (await client.GetAsync("/Admin/Articles")).Content.ReadAsStringAsync();
        var token = ExtractAntiforgeryToken(indexHtml);

        var approveResp = await client.PostAsync(
            $"/Admin/Articles/Approve/{articleId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, approveResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(ArticleStatuses.Approved, (await db.Articles.SingleAsync(a => a.Id == articleId)).Status);
        }

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/bai-viet/bai-viet-cho-duyet-de-cong-khai")).StatusCode);
        var publicListHtml = WebUtility.HtmlDecode(await (await client.GetAsync("/bai-viet")).Content.ReadAsStringAsync());
        Assert.Contains("Bài viết chờ duyệt để công khai", publicListHtml);
    }

    // 10. POST Reject hợp lệ -> 302, Status = rejected, bài không hiện ở /bai-viet
    [Fact]
    public async Task Post_Reject_ValidRequest_Redirects302_AndKeepsHiddenFromPublic()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedArticleAsync(factory, "Bài viết sẽ bị từ chối", "bai-viet-se-bi-tu-choi");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var detailHtml = await (await client.GetAsync($"/Admin/Articles/Details/{articleId}")).Content.ReadAsStringAsync();
        var token = ExtractAntiforgeryToken(detailHtml);

        var rejectResp = await client.PostAsync(
            $"/Admin/Articles/Reject/{articleId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.Redirect, rejectResp.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.Equal(ArticleStatuses.Rejected, (await db.Articles.SingleAsync(a => a.Id == articleId)).Status);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/bai-viet/bai-viet-se-bi-tu-choi")).StatusCode);
        var publicListHtml = WebUtility.HtmlDecode(await (await client.GetAsync("/bai-viet")).Content.ReadAsStringAsync());
        Assert.DoesNotContain("Bài viết sẽ bị từ chối", publicListHtml);
    }

    // 11. GET /Admin/Articles/Approve/{id} (GET thay vì POST) -> 405
    [Fact]
    public async Task Get_Approve_InsteadOfPost_Returns405MethodNotAllowed()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedArticleAsync(factory, "Bài viết không thể duyệt bằng GET");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync($"/Admin/Articles/Approve/{articleId}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    // 12. Dashboard & menu badge hiển thị đúng số bài pending từ bảng Articles
    [Fact]
    public async Task Get_AdminDashboard_ShowsCorrectPendingArticleCountBadge()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        await SeedArticleAsync(factory, "Bài pending 1");
        await SeedArticleAsync(factory, "Bài pending 2");
        await SeedArticleAsync(factory, "Bài approved 1", status: ArticleStatuses.Approved);

        var client = factory.CreateClient();
        var response = await client.GetAsync("/Admin");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Mở trang duyệt bài (2)", html);
    }

    // 13. Chưa đăng nhập POST /Admin/Articles/Approve/{id} -> 302 tới Login
    [Fact]
    public async Task Post_Approve_Unauthenticated_Redirects302ToLogin()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: null);
        var articleId = await SeedArticleAsync(factory, "Bài viết không thể duyệt khi chưa đăng nhập");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync(
            $"/Admin/Articles/Approve/{articleId}",
            new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? string.Empty);
    }

    // 14. Chưa đăng nhập POST /Admin/Articles/Reject/{id} -> 302 tới Login
    [Fact]
    public async Task Post_Reject_Unauthenticated_Redirects302ToLogin()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: null);
        var articleId = await SeedArticleAsync(factory, "Bài viết không thể từ chối khi chưa đăng nhập");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync(
            $"/Admin/Articles/Reject/{articleId}",
            new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? string.Empty);
    }

    // 15. POST Reject thiếu anti-forgery -> 400
    [Fact]
    public async Task Post_Reject_MissingAntiforgery_Returns400()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedArticleAsync(factory, "Bài viết kiểm tra CSRF Reject");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync(
            $"/Admin/Articles/Reject/{articleId}",
            new FormUrlEncodedContent(Array.Empty<KeyValuePair<string, string>>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // 16. GET /Admin/Articles/Reject/{id} (GET thay vì POST) -> 405
    [Fact]
    public async Task Get_Reject_InsteadOfPost_Returns405MethodNotAllowed()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        var articleId = await SeedArticleAsync(factory, "Bài viết không thể từ chối bằng GET");

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.GetAsync($"/Admin/Articles/Reject/{articleId}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    // 17. GET /Admin/Articles?status=approved lọc đúng bài đã duyệt
    [Fact]
    public async Task Get_AdminArticles_FilterByApprovedStatus_ReturnsOnlyApproved()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        await SeedArticleAsync(factory, "Bài chờ duyệt trong admin", status: ArticleStatuses.Pending);
        await SeedArticleAsync(factory, "Bài đã duyệt trong admin", status: ArticleStatuses.Approved);

        var client = factory.CreateClient();
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/Admin/Articles?status=approved")).Content.ReadAsStringAsync());

        Assert.Contains("Bài đã duyệt trong admin", html);
        Assert.DoesNotContain("Bài chờ duyệt trong admin", html);
    }

    // 18. GET /Admin/Articles?status=all hiển thị tất cả trạng thái
    [Fact]
    public async Task Get_AdminArticles_FilterByAllStatus_ReturnsAllStatuses()
    {
        using var factory = new AdminArticlesTestFactory(authenticatedRole: "Admin");
        await SeedArticleAsync(factory, "Bài pending tổng hợp", status: ArticleStatuses.Pending);
        await SeedArticleAsync(factory, "Bài approved tổng hợp", status: ArticleStatuses.Approved);
        await SeedArticleAsync(factory, "Bài rejected tổng hợp", status: ArticleStatuses.Rejected);

        var client = factory.CreateClient();
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/Admin/Articles?status=all")).Content.ReadAsStringAsync());

        Assert.Contains("Bài pending tổng hợp", html);
        Assert.Contains("Bài approved tổng hợp", html);
        Assert.Contains("Bài rejected tổng hợp", html);
    }

    private static async Task<int> SeedArticleAsync(
        AdminArticlesTestFactory factory,
        string title,
        string? slug = null,
        string status = ArticleStatuses.Pending)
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
            Status = status,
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
