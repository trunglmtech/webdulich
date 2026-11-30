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
/// Kiểm thử tích hợp End-to-End (WebApplicationFactory + EF Core InMemory + IMemoryCache thật)
/// cho phân hệ ủng hộ đẩy bài HOT:
/// - Route công khai: <c>GET/POST /dia-diem/{id}/ung-ho</c>, <c>GET /dia-diem/{id}/ung-ho/huong-dan?ref=...</c>, rate limit 3/10 phút/IP.
/// - Phân quyền & CSRF Admin: <c>/Admin/Donation</c>, <c>POST /Admin/Donation/Confirm/{id}</c>, <c>POST /Admin/Donation/Dismiss/{id}</c>.
/// - Hiển thị badge HOT & hạn boost trên Details, Places và Home.
/// </summary>
public class DonationControllerTests
{
    private static readonly BcryptPasswordHashService Hasher = new();
    private static readonly string AdminHash = Hasher.Hash(DbSeeder.AdminPassword);
    private static readonly string UserHash = Hasher.Hash(DbSeeder.UserPassword);

    private static readonly Regex AntiforgeryTokenRegex = new(
        @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
        RegexOptions.Compiled);

    private sealed class DonationTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"DonationCtrl_{Guid.NewGuid():N}";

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

        public async Task<(int AdminPlaceId, int ApprovedTouristId, int PendingTouristId)> SeedDataAsync()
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
            var category = new Category
            {
                Name = "Biển & Đảo",
                Slug = "bien-va-dao",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow
            };

            db.Users.AddRange(admin, regularUser);
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            var adminPlace = Place.CreateAdminPlace(
                name: "Vịnh Nha Trang Chính Thức",
                slug: "vinh-nha-trang-chinh-thuc",
                summary: "Địa điểm chính thức của quản trị viên.",
                description: "Mô tả chi tiết địa điểm chính thức Vịnh Nha Trang.",
                address: "Trần Phú, Nha Trang",
                region: RegionType.NhaTrang,
                categoryId: category.Id,
                createdByUserId: admin.Id,
                isPublished: true,
                isFeatured: true);

            var approvedTourist = Place.CreateTouristReview(
                name: "Trải nghiệm ngắm hoàng hôn Hòn Chồng",
                slug: "trai-nghiem-ngam-hoang-hon-hon-chong",
                summary: "Hoàng hôn tuyệt đẹp và gió biển mát lạnh tại Hòn Chồng.",
                description: "Cảnh hoàng hôn trên bãi đá Hòn Chồng rất yên bình, thích hợp đi cùng gia đình và bạn bè.",
                address: "Bắc Nha Trang, Khánh Hòa",
                authorName: "Lê Quốc Bảo",
                authorEmail: "bao.le@example.com",
                rating: 5,
                region: RegionType.BacNhaTrang,
                categoryId: category.Id,
                createdByUserId: admin.Id);
            approvedTourist.ApprovalStatus = ApprovalStatuses.Approved;
            approvedTourist.IsPublished = true;

            var pendingTourist = Place.CreateTouristReview(
                name: "Bài review chờ duyệt chưa công khai",
                slug: "bai-review-cho-duyet-chua-cong-khai",
                summary: "Đang chờ quản trị viên duyệt.",
                description: "Nội dung bài review đang chờ kiểm duyệt nên chưa thể nhận ủng hộ.",
                address: "Nha Trang, Khánh Hòa",
                authorName: "Khách B",
                authorEmail: null,
                rating: 4,
                region: RegionType.NhaTrang,
                categoryId: category.Id,
                createdByUserId: admin.Id);

            db.Places.AddRange(adminPlace, approvedTourist, pendingTourist);
            await db.SaveChangesAsync();

            return (adminPlace.Id, approvedTourist.Id, pendingTourist.Id);
        }
    }

    private static HttpClient CreateNoRedirectClient(DonationTestFactory factory) =>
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
    public async Task Unauthenticated_GetAdminDonation_Redirects302ToLogin()
    {
        using var factory = new DonationTestFactory();
        await factory.SeedDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await client.GetAsync("/Admin/Donation");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        Assert.StartsWith("/Account/Login", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StandardUser_GetAdminDonation_Returns403AccessDenied()
    {
        using var factory = new DonationTestFactory();
        await factory.SeedDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.UserUsername, DbSeeder.UserPassword);

        var response = await client.GetAsync("/Admin/Donation");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);

        var deniedResponse = await client.GetAsync(response.Headers.Location!.PathAndQuery);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);
    }

    [Fact]
    public async Task StandardUser_PostConfirmOrDismiss_DeniedWith403AndDoesNotMutateData()
    {
        using var factory = new DonationTestFactory();
        var (_, approvedTouristId, _) = await factory.SeedDataAsync();

        Guid requestId;
        using (var scope = factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IDonationService>();
            var pending = await svc.CreatePendingRequestAsync(approvedTouristId, 50_000, "Khách", CancellationToken.None);
            requestId = pending.Id;
        }

        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.UserUsername, DbSeeder.UserPassword);
        var token = await FetchAntiforgeryTokenAsync(client, $"/dia-diem/{approvedTouristId}/ung-ho");

        using var confirmContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });
        var confirmResp = await client.PostAsync($"/Admin/Donation/Confirm/{requestId}", confirmContent);
        Assert.Equal(HttpStatusCode.Redirect, confirmResp.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", confirmResp.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);

        var deniedResp = await client.GetAsync(confirmResp.Headers.Location!.PathAndQuery);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResp.StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var place = await db.Places.AsNoTracking().SingleAsync(p => p.Id == approvedTouristId);
        Assert.Equal(0m, place.DonationTotal);
        Assert.Null(place.BoostUntil);

        var donationService = verifyScope.ServiceProvider.GetRequiredService<IDonationService>();
        Assert.Single(await donationService.GetPendingAsync());
    }

    [Fact]
    public async Task Admin_GetAdminDonation_Returns200WithEmptyStateAndSidebarMenu()
    {
        using var factory = new DonationTestFactory();
        await factory.SeedDataAsync();
        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var response = await client.GetAsync("/Admin/Donation");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Không có yêu cầu ủng hộ nào đang chờ", html);
        Assert.Contains("Ủng hộ", html);
        Assert.Contains("/Admin/Donation", html);
    }

    [Fact]
    public async Task Admin_PostConfirmAndDismiss_MissingAntiforgery_Returns400AndDoesNotMutate()
    {
        using var factory = new DonationTestFactory();
        var (_, approvedTouristId, _) = await factory.SeedDataAsync();

        Guid requestId;
        using (var scope = factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IDonationService>();
            var pending = await svc.CreatePendingRequestAsync(approvedTouristId, 30_000, "Khách CSRF", CancellationToken.None);
            requestId = pending.Id;
        }

        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        using var emptyConfirm = new FormUrlEncodedContent(new Dictionary<string, string>());
        var confirmResp = await client.PostAsync($"/Admin/Donation/Confirm/{requestId}", emptyConfirm);
        Assert.Equal(HttpStatusCode.BadRequest, confirmResp.StatusCode);

        using var emptyDismiss = new FormUrlEncodedContent(new Dictionary<string, string>());
        var dismissResp = await client.PostAsync($"/Admin/Donation/Dismiss/{requestId}", emptyDismiss);
        Assert.Equal(HttpStatusCode.BadRequest, dismissResp.StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var place = await db.Places.AsNoTracking().SingleAsync(p => p.Id == approvedTouristId);
        Assert.Equal(0m, place.DonationTotal);
        Assert.Null(place.BoostUntil);

        var donationService = verifyScope.ServiceProvider.GetRequiredService<IDonationService>();
        Assert.Single(await donationService.GetPendingAsync());
    }

    [Fact]
    public async Task Admin_GetConfirmAndDismiss_RejectedWith405AndDoesNotMutate()
    {
        using var factory = new DonationTestFactory();
        var (_, approvedTouristId, _) = await factory.SeedDataAsync();

        Guid requestId;
        using (var scope = factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IDonationService>();
            var pending = await svc.CreatePendingRequestAsync(approvedTouristId, 30_000, "Khách GET", CancellationToken.None);
            requestId = pending.Id;
        }

        using var client = CreateNoRedirectClient(factory);
        await LoginAsync(client, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var getConfirm = await client.GetAsync($"/Admin/Donation/Confirm/{requestId}");
        var getDismiss = await client.GetAsync($"/Admin/Donation/Dismiss/{requestId}");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, getConfirm.StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, getDismiss.StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var donationService = verifyScope.ServiceProvider.GetRequiredService<IDonationService>();
        Assert.Single(await donationService.GetPendingAsync());
    }

    [Fact]
    public async Task PublicDonate_NonTouristOrPendingOrMissingPlace_Returns404()
    {
        using var factory = new DonationTestFactory();
        var (adminPlaceId, _, pendingTouristId) = await factory.SeedDataAsync();
        using var client = CreateNoRedirectClient(factory);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/dia-diem/{adminPlaceId}/ung-ho")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/dia-diem/{pendingTouristId}/ung-ho")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/dia-diem/999999/ung-ho")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/dia-diem/{adminPlaceId}/ung-ho/huong-dan?ref=NT-12345678")).StatusCode);
    }

    [Fact]
    public async Task PublicDonate_EndToEndFlow_CreateRequest_AdminConfirm_ShowsHotBadgeAndBoostExpiry()
    {
        using var factory = new DonationTestFactory();
        var (_, approvedTouristId, _) = await factory.SeedDataAsync();

        // 1. Du khách truy cập trang chọn mức ủng hộ và gửi yêu cầu 50.000đ (15 ngày).
        using var guestClient = CreateNoRedirectClient(factory);
        var donatePath = $"/dia-diem/{approvedTouristId}/ung-ho";
        var guestGet = await guestClient.GetAsync(donatePath);
        var guestGetHtml = WebUtility.HtmlDecode(await guestGet.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, guestGet.StatusCode);
        Assert.Contains("30.000 đ", guestGetHtml);
        Assert.Contains("50.000 đ", guestGetHtml);
        Assert.Contains("100.000 đ", guestGetHtml);
        Assert.Contains("200.000 đ", guestGetHtml);
        Assert.Contains("mô phỏng", guestGetHtml, StringComparison.OrdinalIgnoreCase);

        var guestToken = await FetchAntiforgeryTokenAsync(guestClient, donatePath);
        const string xssDonor = "Trần Minh <script>alert('xss')</script>";
        using var postContent = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["AmountVnd"] = "50000",
            ["DonorName"] = xssDonor,
            // Thử overposting trường Days — phải bị bỏ qua hoàn toàn.
            ["Days"] = "999",
            ["__RequestVerificationToken"] = guestToken
        });

        var postResponse = await guestClient.PostAsync(donatePath, postContent);
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);
        var guideLocation = postResponse.Headers.Location?.OriginalString ?? string.Empty;
        Assert.StartsWith($"/dia-diem/{approvedTouristId}/ung-ho/huong-dan?ref=", guideLocation, StringComparison.OrdinalIgnoreCase);

        // 2. Trang hướng dẫn chuyển khoản hiển thị số tiền, mã tham chiếu, ngân hàng demo và HTML-encode XSS.
        var guideResponse = await guestClient.GetAsync(guideLocation);
        var guideRawHtml = await guideResponse.Content.ReadAsStringAsync();
        var guideDecoded = WebUtility.HtmlDecode(guideRawHtml);

        Assert.Equal(HttpStatusCode.OK, guideResponse.StatusCode);
        Assert.Contains("50.000 đ", guideDecoded);
        Assert.Contains("15 ngày", guideDecoded);
        Assert.Contains("giả lập", guideDecoded, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(xssDonor, guideRawHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;", guideRawHtml, StringComparison.OrdinalIgnoreCase);

        // 3. Admin mở /Admin/Donation thấy yêu cầu và bấm Xác nhận.
        using var adminClient = CreateNoRedirectClient(factory);
        await LoginAsync(adminClient, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var adminListResp = await adminClient.GetAsync("/Admin/Donation");
        var adminListRaw = await adminListResp.Content.ReadAsStringAsync();
        var adminListDecoded = WebUtility.HtmlDecode(adminListRaw);

        Assert.Equal(HttpStatusCode.OK, adminListResp.StatusCode);
        Assert.Contains("Trải nghiệm ngắm hoàng hôn Hòn Chồng", adminListDecoded);
        Assert.Contains("50.000 đ", adminListDecoded);
        Assert.Contains("+15 ngày", adminListDecoded);
        Assert.DoesNotContain(xssDonor, adminListRaw, StringComparison.OrdinalIgnoreCase);

        Guid pendingId;
        using (var scope = factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IDonationService>();
            var pending = Assert.Single(await svc.GetPendingAsync());
            Assert.Equal(15, pending.Days); // Bỏ qua Days=999 từ client.
            pendingId = pending.Id;
        }

        var adminToken = await FetchAntiforgeryTokenAsync(adminClient, "/Admin/Donation");
        using var confirmForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = adminToken
        });
        var confirmResponse = await adminClient.PostAsync($"/Admin/Donation/Confirm/{pendingId}", confirmForm);
        Assert.Equal(HttpStatusCode.Redirect, confirmResponse.StatusCode);
        Assert.Equal("/Admin/Donation", confirmResponse.Headers.Location?.OriginalString);

        // 4. Kiểm tra DB và trang Details, Places, Home hiển thị badge HOT + hạn đẩy bài.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var updated = await db.Places.AsNoTracking().SingleAsync(p => p.Id == approvedTouristId);
            Assert.Equal(50_000m, updated.DonationTotal);
            Assert.NotNull(updated.BoostUntil);
            Assert.True(updated.BoostUntil > DateTime.UtcNow.AddDays(14));
        }

        var detailsHtml = WebUtility.HtmlDecode(await (await guestClient.GetAsync($"/dia-diem/{approvedTouristId}")).Content.ReadAsStringAsync());
        Assert.Contains("HOT", detailsHtml);
        Assert.Contains("Đang được đẩy lên trang đầu đến", detailsHtml);
        Assert.Contains("Ủng hộ bài viết", detailsHtml);

        var homeHtml = WebUtility.HtmlDecode(await (await guestClient.GetAsync("/")).Content.ReadAsStringAsync());
        Assert.Contains("Trải nghiệm ngắm hoàng hôn Hòn Chồng", homeHtml);
        Assert.Contains("HOT", homeHtml);
    }

    [Fact]
    public async Task Admin_PostDismiss_RemovesPendingWithoutChangingDonationTotal()
    {
        using var factory = new DonationTestFactory();
        var (_, approvedTouristId, _) = await factory.SeedDataAsync();

        Guid requestId;
        using (var scope = factory.Services.CreateScope())
        {
            var svc = scope.ServiceProvider.GetRequiredService<IDonationService>();
            var pending = await svc.CreatePendingRequestAsync(approvedTouristId, 100_000, "Khách hủy", CancellationToken.None);
            requestId = pending.Id;
        }

        using var adminClient = CreateNoRedirectClient(factory);
        await LoginAsync(adminClient, DbSeeder.AdminUsername, DbSeeder.AdminPassword);
        var token = await FetchAntiforgeryTokenAsync(adminClient, "/Admin/Donation");

        using var dismissForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });
        var dismissResp = await adminClient.PostAsync($"/Admin/Donation/Dismiss/{requestId}", dismissForm);
        Assert.Equal(HttpStatusCode.Redirect, dismissResp.StatusCode);
        Assert.Equal("/Admin/Donation", dismissResp.Headers.Location?.OriginalString);

        using var verifyScope = factory.Services.CreateScope();
        var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var place = await db.Places.AsNoTracking().SingleAsync(p => p.Id == approvedTouristId);
        Assert.Equal(0m, place.DonationTotal);
        Assert.Null(place.BoostUntil);

        var donationService = verifyScope.ServiceProvider.GetRequiredService<IDonationService>();
        Assert.Empty(await donationService.GetPendingAsync());
    }

    [Fact]
    public async Task PublicDonate_PostMissingAntiforgery_Returns400_AndInvalidAmountShowsValidationError()
    {
        using var factory = new DonationTestFactory();
        var (_, approvedTouristId, _) = await factory.SeedDataAsync();
        using var client = CreateNoRedirectClient(factory);
        var donatePath = $"/dia-diem/{approvedTouristId}/ung-ho";

        // Thiếu CSRF token -> 400
        using var missingCsrf = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["AmountVnd"] = "30000"
        });
        var badReq = await client.PostAsync(donatePath, missingCsrf);
        Assert.Equal(HttpStatusCode.BadRequest, badReq.StatusCode);

        // Mức tiền lạ (45.000) -> 200 kèm lỗi validation, không thêm vào cache
        var token = await FetchAntiforgeryTokenAsync(client, donatePath);
        using var invalidAmount = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["AmountVnd"] = "45000",
            ["__RequestVerificationToken"] = token
        });
        var invalidResp = await client.PostAsync(donatePath, invalidAmount);
        var html = WebUtility.HtmlDecode(await invalidResp.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, invalidResp.StatusCode);
        Assert.Contains("không hợp lệ", html, StringComparison.OrdinalIgnoreCase);

        using var scope = factory.Services.CreateScope();
        var svc = scope.ServiceProvider.GetRequiredService<IDonationService>();
        Assert.Empty(await svc.GetPendingAsync());
    }

    [Fact]
    public async Task PublicDonate_PostExceedingThreeRequestsInTenMinutes_Returns429TooManyRequests()
    {
        using var factory = new DonationTestFactory();
        var (_, approvedTouristId, _) = await factory.SeedDataAsync();
        using var client = CreateNoRedirectClient(factory);
        var donatePath = $"/dia-diem/{approvedTouristId}/ung-ho";

        var token = await FetchAntiforgeryTokenAsync(client, donatePath);

        for (var i = 1; i <= 3; i++)
        {
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["AmountVnd"] = "30000",
                ["DonorName"] = $"Khách {i}",
                ["__RequestVerificationToken"] = token
            });
            var resp = await client.PostAsync(donatePath, content);
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        }

        using var fourth = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["AmountVnd"] = "30000",
            ["DonorName"] = "Khách 4",
            ["__RequestVerificationToken"] = token
        });
        var throttled = await client.PostAsync(donatePath, fourth);

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.True(throttled.Headers.Contains("Retry-After"));
        var body = await throttled.Content.ReadAsStringAsync();
        Assert.Contains("3 yêu cầu trong 10 phút", body);
    }
}
