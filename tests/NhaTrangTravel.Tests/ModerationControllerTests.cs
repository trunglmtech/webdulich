using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Infrastructure;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

/// <summary>
/// Kiểm thử tích hợp End-to-End (WebApplicationFactory + EF Core InMemory) cho phân hệ Admin duyệt/từ chối
/// bài review khách (<c>/Admin/Moderation</c>): phân quyền 302/403, chống CSRF (400), chỉ chấp nhận POST,
/// chống IDOR (chỉ tác động bài <c>OwnerType=tourist</c>), chống XSS, hiệu lực hiển thị công khai và Dashboard.
/// </summary>
public class ModerationControllerTests
{
    private static readonly BcryptPasswordHashService Hasher = new();
    private static readonly string AdminHash = Hasher.Hash(DbSeeder.AdminPassword);
    private static readonly string UserHash = Hasher.Hash(DbSeeder.UserPassword);

    private static readonly Regex AntiforgeryTokenRegex = new(
        @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
        RegexOptions.Compiled);

    private sealed class ModerationTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"ModerationCtrl_{Guid.NewGuid():N}";

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Development);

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

        public async Task<(int AdminId, int SeaCategoryId, int AdminPlaceId, int PendingPostId)> SeedModerationDataAsync(
            bool seedPendingPost = true,
            string? pendingDescription = null)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var admin = new User
            {
                Username = DbSeeder.AdminUsername,
                Email = "admin@nhatrang.local",
                PasswordHash = AdminHash,
                FullName = "Quản trị viên",
                Role = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            var regularUser = new User
            {
                Username = DbSeeder.UserUsername,
                Email = "user01@nhatrang.local",
                PasswordHash = UserHash,
                FullName = "Người dùng thường",
                Role = "User",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            var seaCategory = new Category
            {
                Name = "Biển & Đảo",
                Slug = "bien-va-dao",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow
            };

            db.Users.AddRange(admin, regularUser);
            db.Categories.Add(seaCategory);
            await db.SaveChangesAsync();

            var adminPlace = Place.CreateAdminPlace(
                name: "Tháp Bà Ponagar Chính Thức",
                slug: "thap-ba-ponagar-chinh-thuc",
                summary: "Di tích Chăm Pa nổi tiếng do admin quản lý.",
                description: "Mô tả chi tiết địa điểm chính thức Tháp Bà Ponagar.",
                address: "2 Tháng 4, Nha Trang",
                region: RegionType.BacNhaTrang,
                categoryId: seaCategory.Id,
                createdByUserId: admin.Id,
                isPublished: true);
            db.Places.Add(adminPlace);

            var pendingId = 0;
            if (seedPendingPost)
            {
                var pending = Place.CreateTouristReview(
                    name: "Trải nghiệm lặn san hô Hòn Mun tuyệt vời",
                    slug: "trai-nghiem-lan-san-ho-hon-mun-tuyet-voi",
                    summary: "Nước biển trong vắt và san hô rất đẹp tại Hòn Mun.",
                    description: pendingDescription
                        ?? "Nước biển trong vắt, san hô rực rỡ sắc màu và hướng dẫn viên cực kỳ nhiệt tình với du khách.",
                    address: "Nam Nha Trang, Khánh Hòa",
                    authorName: "Nguyễn Minh Khang",
                    authorEmail: "khang.nguyen@example.com",
                    rating: 5,
                    region: RegionType.NamNhaTrang,
                    categoryId: seaCategory.Id,
                    createdByUserId: admin.Id);
                db.Places.Add(pending);
                await db.SaveChangesAsync();
                pendingId = pending.Id;
            }
            else
            {
                await db.SaveChangesAsync();
            }

            return (admin.Id, seaCategory.Id, adminPlace.Id, pendingId);
        }
    }

    private static HttpClient CreateNoRedirectClient(ModerationTestFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private static async Task<string> FetchAntiforgeryTokenAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiforgeryTokenRegex.Match(html);
        Assert.True(match.Success, $"Could not find __RequestVerificationToken in HTML from {path}.");
        return match.Groups[1].Value;
    }

    private static async Task LoginAsync(HttpClient client, string username, string password)
    {
        var token = await FetchAntiforgeryTokenAsync(client, "/Account/Login");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Username"] = username,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token
        });
        var response = await client.PostAsync("/Account/Login", content);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_GetModerationIndex_Redirects302ToLogin()
    {
        using var factory = new ModerationTestFactory();
        await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await client.GetAsync("/Admin/Moderation");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unauthenticated_GetModerationDetails_Redirects302ToLogin()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await client.GetAsync($"/Admin/Moderation/Details/{pendingId}");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StandardUser_GetModerationIndex_Returns403AccessDenied()
    {
        using var factory = new ModerationTestFactory();
        await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.UserUsername, DbSeeder.UserPassword);

        var response = await client.GetAsync("/Admin/Moderation");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.StartsWith("/Account/AccessDenied", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);

        var deniedResponse = await client.GetAsync(response.Headers.Location!.PathAndQuery);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);
    }

    [Fact]
    public async Task StandardUser_PostApprove_DeniedWith403AndDoesNotApprovePost()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.UserUsername, DbSeeder.UserPassword);

        var token = await FetchAntiforgeryTokenAsync(client, "/dia-diem/gui-bai");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

        var response = await client.PostAsync($"/Admin/Moderation/Approve/{pendingId}", content);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);

        var deniedResponse = await client.GetAsync(response.Headers.Location!.PathAndQuery);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var unchanged = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pendingId);
        Assert.Equal(ApprovalStatuses.Pending, unchanged.ApprovalStatus);
        Assert.False(unchanged.IsPublished);
    }

    [Fact]
    public async Task Admin_GetModerationIndex_Returns200AndDisplaysPendingPost()
    {
        using var factory = new ModerationTestFactory();
        await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var response = await client.GetAsync("/Admin/Moderation");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Trải nghiệm lặn san hô Hòn Mun tuyệt vời", html);
        Assert.Contains("Nguyễn Minh Khang", html);
        Assert.Contains("Nam Nha Trang", html);
        Assert.Contains("Biển & Đảo", html);
        Assert.DoesNotContain("Tháp Bà Ponagar Chính Thức", html);
    }

    [Fact]
    public async Task Admin_GetModerationIndex_WhenNoPendingPosts_ShowsEmptyState()
    {
        using var factory = new ModerationTestFactory();
        await factory.SeedModerationDataAsync(seedPendingPost: false);
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var response = await client.GetAsync("/Admin/Moderation");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Không có bài nào chờ duyệt", html);
    }

    [Fact]
    public async Task Admin_GetModerationDetails_ValidTouristPost_Returns200AndHtmlEncodesXss()
    {
        using var factory = new ModerationTestFactory();
        const string xssPayload = "<script>alert('xss-moderation')</script>";
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync(
            seedPendingPost: true,
            pendingDescription: $"Trải nghiệm biển đẹp {xssPayload} cùng gia đình tại Nha Trang.");
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var response = await client.GetAsync($"/Admin/Moderation/Details/{pendingId}");
        var rawHtml = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(xssPayload, rawHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", rawHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("khang.nguyen@example.com", WebUtility.HtmlDecode(rawHtml));
    }

    [Fact]
    public async Task Admin_GetModerationDetails_AdminPlaceOrMissingId_Returns404()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, adminPlaceId, _) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var adminPlaceResponse = await client.GetAsync($"/Admin/Moderation/Details/{adminPlaceId}");
        Assert.Equal(HttpStatusCode.NotFound, adminPlaceResponse.StatusCode);

        var missingResponse = await client.GetAsync("/Admin/Moderation/Details/999999");
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
    }

    [Fact]
    public async Task Admin_PostApprove_MissingAntiforgeryToken_Returns400AndDoesNotModifyPost()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>());
        var response = await client.PostAsync($"/Admin/Moderation/Approve/{pendingId}", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var unchanged = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pendingId);
        Assert.Equal(ApprovalStatuses.Pending, unchanged.ApprovalStatus);
        Assert.False(unchanged.IsPublished);
    }

    [Fact]
    public async Task Admin_PostReject_MissingAntiforgeryToken_Returns400AndDoesNotModifyPost()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        using var content = new FormUrlEncodedContent(new Dictionary<string, string>());
        var response = await client.PostAsync($"/Admin/Moderation/Reject/{pendingId}", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var unchanged = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pendingId);
        Assert.Equal(ApprovalStatuses.Pending, unchanged.ApprovalStatus);
        Assert.False(unchanged.IsPublished);
    }

    [Fact]
    public async Task Admin_GetApproveAndReject_RejectedWith405AndDoesNotModifyPost()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var getApprove = await client.GetAsync($"/Admin/Moderation/Approve/{pendingId}");
        var getReject = await client.GetAsync($"/Admin/Moderation/Reject/{pendingId}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, getApprove.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, getReject.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var unchanged = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pendingId);
        Assert.Equal(ApprovalStatuses.Pending, unchanged.ApprovalStatus);
        Assert.False(unchanged.IsPublished);
    }

    [Fact]
    public async Task Admin_PostApprove_WithAntiforgery_Redirects302_AndPublishesPostPublicly()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var token = await FetchAntiforgeryTokenAsync(client, "/Admin/Moderation");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

        var approveResponse = await client.PostAsync($"/Admin/Moderation/Approve/{pendingId}", content);

        Assert.Equal(HttpStatusCode.Redirect, approveResponse.StatusCode);
        Assert.Equal("/Admin/Moderation", approveResponse.Headers.Location?.OriginalString);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var approved = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pendingId);
            Assert.Equal(ApprovalStatuses.Approved, approved.ApprovalStatus);
            Assert.True(approved.IsPublished);
        }

        // Chứng minh bài vừa duyệt xuất hiện công khai ở danh sách (/dia-diem) và chi tiết (/dia-diem/{id}).
        var publicList = await client.GetAsync("/dia-diem");
        var publicListHtml = WebUtility.HtmlDecode(await publicList.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, publicList.StatusCode);
        Assert.Contains("Trải nghiệm lặn san hô Hòn Mun tuyệt vời", publicListHtml);

        var publicDetail = await client.GetAsync($"/dia-diem/{pendingId}");
        Assert.Equal(HttpStatusCode.OK, publicDetail.StatusCode);
    }

    [Fact]
    public async Task Admin_PostReject_WithAntiforgery_Redirects302_AndKeepsPostHiddenPublicly()
    {
        using var factory = new ModerationTestFactory();
        var (_, _, _, pendingId) = await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var token = await FetchAntiforgeryTokenAsync(client, "/Admin/Moderation");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

        var rejectResponse = await client.PostAsync($"/Admin/Moderation/Reject/{pendingId}", content);

        Assert.Equal(HttpStatusCode.Redirect, rejectResponse.StatusCode);
        Assert.Equal("/Admin/Moderation", rejectResponse.Headers.Location?.OriginalString);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var rejected = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pendingId);
            Assert.Equal(ApprovalStatuses.Rejected, rejected.ApprovalStatus);
            Assert.False(rejected.IsPublished);
        }

        var publicList = await client.GetAsync("/dia-diem");
        var publicListHtml = WebUtility.HtmlDecode(await publicList.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, publicList.StatusCode);
        Assert.DoesNotContain("Trải nghiệm lặn san hô Hòn Mun tuyệt vời", publicListHtml);

        var publicDetail = await client.GetAsync($"/dia-diem/{pendingId}");
        Assert.Equal(HttpStatusCode.NotFound, publicDetail.StatusCode);
    }

    [Fact]
    public async Task Admin_PostApprove_NonExistentPost_RedirectsWithWarningAndDoesNotCrash()
    {
        using var factory = new ModerationTestFactory();
        await factory.SeedModerationDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var token = await FetchAntiforgeryTokenAsync(client, "/Admin/Moderation");
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

        var response = await client.PostAsync("/Admin/Moderation/Approve/999999", content);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Admin/Moderation", response.Headers.Location?.OriginalString);

        var indexAfter = await client.GetAsync("/Admin/Moderation");
        var html = WebUtility.HtmlDecode(await indexAfter.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, indexAfter.StatusCode);
        Assert.Contains("Không tìm thấy", html);
    }

    [Fact]
    public async Task Admin_GetDashboard_DisplaysPendingModerationCardAndSidebarLink()
    {
        using var factory = new ModerationTestFactory();
        await factory.SeedModerationDataAsync(seedPendingPost: true);
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var response = await client.GetAsync("/Admin/Dashboard");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Bài chờ duyệt", html);
        Assert.Contains("/Admin/Moderation", html);
        Assert.Contains("Duyệt bài", html);
    }
}
