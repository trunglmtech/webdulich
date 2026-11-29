using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Infrastructure;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

/// <summary>
/// Kiểm thử tích hợp End-to-End cho luồng khách gửi bài review địa điểm (<c>/dia-diem/gui-bai</c>),
/// bao gồm Anti-Forgery, validation, rate limit 3 bài/10 phút/IP, chống XSS, chống Overposting,
/// và xác nhận bài chờ duyệt không lộ ra trang công khai.
/// </summary>
public class SubmitReviewControllerTests
{
    private const string SubmitPath = "/dia-diem/gui-bai";
    private const string SuccessPath = "/dia-diem/gui-bai/hoan-tat";

    private const string ValidContent =
        "Hòn Mun có nước biển trong vắt, san hô rực rỡ và hướng dẫn viên cực kỳ nhiệt tình. Rất đáng trải nghiệm khi đến Nha Trang.";

    private static readonly Regex AntiforgeryTokenRegex = new(
        @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
        RegexOptions.Compiled);

    private sealed class SubmitReviewTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"SubmitReview_{Guid.NewGuid():N}";
        public string TempWebRoot { get; } = Path.Combine(Path.GetTempPath(), $"ntt-ctrl-upload-{Guid.NewGuid():N}");

        public SubmitReviewTestFactory()
        {
            Directory.CreateDirectory(TempWebRoot);
        }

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

                services.RemoveAll<IFileUploadService>();
                services.AddScoped<IFileUploadService>(_ =>
                    new LocalFileUploadService(TempWebRoot, NullLogger<LocalFileUploadService>.Instance));
            });
        }

        public async Task<(int AdminId, int SeaCategoryId, int PublishedPlaceId)> SeedBaseDataAsync()
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var admin = new User
            {
                Username = DbSeeder.AdminUsername,
                Email = "admin@nhatrang.local",
                PasswordHash = "$2a$12$testplaceholderhashvaluenotusedforlogin00000000000000",
                FullName = "Quản trị viên",
                Role = "Admin",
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
            db.Users.Add(admin);
            db.Categories.Add(seaCategory);
            await db.SaveChangesAsync();

            var publishedPlace = Place.CreateAdminPlace(
                name: "Vịnh Nha Trang",
                slug: "vinh-nha-trang",
                summary: "Vịnh biển đẹp nổi tiếng tại trung tâm Nha Trang.",
                description: "Mô tả chi tiết vịnh Nha Trang với nhiều hòn đảo và bãi biển đẹp.",
                address: "Trần Phú, Nha Trang",
                region: RegionType.NhaTrang,
                categoryId: seaCategory.Id,
                createdByUserId: admin.Id,
                isPublished: true,
                isFeatured: true);
            db.Places.Add(publishedPlace);
            await db.SaveChangesAsync();

            return (admin.Id, seaCategory.Id, publishedPlace.Id);
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(TempWebRoot))
            {
                try
                {
                    Directory.Delete(TempWebRoot, recursive: true);
                }
                catch
                {
                    // Best-effort cleanup of temp upload directory in tests.
                }
            }
        }
    }

    private static HttpClient CreateNoRedirectClient(SubmitReviewTestFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

    private static async Task<string> FetchAntiforgeryTokenAsync(HttpClient client)
    {
        var response = await client.GetAsync(SubmitPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiforgeryTokenRegex.Match(html);
        Assert.True(match.Success, "Could not find __RequestVerificationToken in /dia-diem/gui-bai HTML.");
        return match.Groups[1].Value;
    }

    private static Dictionary<string, string> CreateValidFormFields(int categoryId, string? token = null, string? title = null)
    {
        var fields = new Dictionary<string, string>
        {
            ["Title"] = title ?? "Trải nghiệm tuyệt vời tại Hòn Mun Nha Trang",
            ["Content"] = ValidContent,
            ["Rating"] = "5",
            ["Region"] = RegionLabels.NamNhaTrangKey,
            ["CategoryId"] = categoryId.ToString(),
            ["AuthorName"] = "Trần Minh Khoa",
            ["AuthorEmail"] = "khoa.tran@example.com"
        };

        if (token is not null)
        {
            fields["__RequestVerificationToken"] = token;
        }

        return fields;
    }

    [Fact]
    public async Task Get_SubmitReview_Returns200WithFormCategoriesRegionsAndApprovalNotice()
    {
        using var factory = new SubmitReviewTestFactory();
        await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await client.GetAsync(SubmitPath);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Biển & Đảo", html);
        Assert.Contains("Bắc Nha Trang", html);
        Assert.Contains("Bài sẽ được duyệt trước khi hiển thị", html);
        Assert.Contains("__RequestVerificationToken", html);
    }

    [Fact]
    public async Task Post_SubmitReview_ValidPayload_RedirectsToSuccessAndCreatesPendingPlace()
    {
        using var factory = new SubmitReviewTestFactory();
        var (adminId, seaCategoryId, _) = await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var token = await FetchAntiforgeryTokenAsync(client);
        var fields = CreateValidFormFields(seaCategoryId, token);
        // Thử overposting các cột bảo mật để xác nhận bị bỏ qua hoàn toàn.
        fields["IsPublished"] = "true";
        fields["ApprovalStatus"] = ApprovalStatuses.Approved;
        fields["OwnerType"] = OwnerTypes.Admin;
        fields["IsFeatured"] = "true";
        fields["DonationTotal"] = "999999";

        using var content = new FormUrlEncodedContent(fields);
        var response = await client.PostAsync(SubmitPath, content);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(SuccessPath, response.Headers.Location?.OriginalString);

        var successResponse = await client.GetAsync(SuccessPath);
        var successHtml = WebUtility.HtmlDecode(await successResponse.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, successResponse.StatusCode);
        Assert.Contains("chờ", successHtml, StringComparison.OrdinalIgnoreCase);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var created = await db.Places.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Name == "Trải nghiệm tuyệt vời tại Hòn Mun Nha Trang");

        Assert.NotNull(created);
        Assert.Equal(OwnerTypes.Tourist, created!.OwnerType);
        Assert.Equal(ApprovalStatuses.Pending, created.ApprovalStatus);
        Assert.False(created.IsPublished);
        Assert.False(created.IsFeatured);
        Assert.Equal(0m, created.DonationTotal);
        Assert.Null(created.BoostUntil);
        Assert.Equal(5, created.Rating);
        Assert.Equal("Trần Minh Khoa", created.AuthorName);
        Assert.Equal(adminId, created.CreatedByUserId);
    }

    [Fact]
    public async Task Post_SubmitReview_MissingRequiredFields_Returns200WithErrorsAndDoesNotInsert()
    {
        using var factory = new SubmitReviewTestFactory();
        await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var token = await FetchAntiforgeryTokenAsync(client);
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Title"] = "Ngắn",
            ["Content"] = "Quá ngắn",
            ["Rating"] = "6",
            ["Region"] = "khong-hop-le",
            ["CategoryId"] = "",
            ["AuthorName"] = "An",
            ["AuthorEmail"] = "email-khong-hop-le"
        });

        var response = await client.PostAsync(SubmitPath, content);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Tiêu đề phải từ 10 đến 150 ký tự", html);
        Assert.Contains("Nội dung đánh giá phải từ 50 đến 2000 ký tự", html);
        Assert.Contains("Điểm đánh giá phải từ 1 đến 5 sao", html);
        Assert.Contains("Biển & Đảo", html); // Dropdown danh mục vẫn được nạp lại

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.Places.CountAsync()); // Chỉ còn 1 bản ghi seed ban đầu
    }

    [Fact]
    public async Task Post_SubmitReview_MissingAntiforgeryToken_Returns400AndDoesNotInsert()
    {
        using var factory = new SubmitReviewTestFactory();
        var (_, seaCategoryId, _) = await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        using var content = new FormUrlEncodedContent(CreateValidFormFields(seaCategoryId, token: null));
        var response = await client.PostAsync(SubmitPath, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.Places.CountAsync());
    }

    [Fact]
    public async Task PendingSubmittedReview_DoesNotAppearOnPublicPlacesIndexOrDetails()
    {
        using var factory = new SubmitReviewTestFactory();
        var (_, seaCategoryId, _) = await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        const string secretTitle = "Review Hòn Tre Bí Mật Chờ Kiểm Duyệt";
        var token = await FetchAntiforgeryTokenAsync(client);
        using var content = new FormUrlEncodedContent(CreateValidFormFields(seaCategoryId, token, secretTitle));
        var postResponse = await client.PostAsync(SubmitPath, content);
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);

        int pendingId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var created = await db.Places.AsNoTracking().SingleAsync(p => p.Name == secretTitle);
            pendingId = created.Id;
        }

        var indexResponse = await client.GetAsync("/dia-diem");
        var indexHtml = WebUtility.HtmlDecode(await indexResponse.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, indexResponse.StatusCode);
        Assert.DoesNotContain(secretTitle, indexHtml);
        Assert.Contains("Gửi bài giới thiệu", indexHtml);

        var detailResponse = await client.GetAsync($"/dia-diem/{pendingId}");
        Assert.Equal(HttpStatusCode.NotFound, detailResponse.StatusCode);
    }

    [Fact]
    public async Task Post_SubmitReview_ScriptTagInContent_IsHtmlEncodedWhenRenderedOnDetails()
    {
        using var factory = new SubmitReviewTestFactory();
        var (_, seaCategoryId, _) = await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var token = await FetchAntiforgeryTokenAsync(client);
        var fields = CreateValidFormFields(seaCategoryId, token, "Review kiểm thử XSS tại Bãi Dài Nha Trang");
        fields["Content"] =
            "Cảnh biển ở đây tuyệt đẹp <script>alert('xss-review')</script> với bãi cát dài sạch sẽ và nước biển trong vắt.";
        fields["AuthorName"] = "Khách <script>alert(2)</script>";

        using var content = new FormUrlEncodedContent(fields);
        var postResponse = await client.PostAsync(SubmitPath, content);
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);

        // Giả lập bài đã được Admin duyệt ở PR #13 để kiểm tra output HTML trên trang Details.
        int placeId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var place = await db.Places.SingleAsync(p => p.Name == "Review kiểm thử XSS tại Bãi Dài Nha Trang");
            place.ApprovalStatus = ApprovalStatuses.Approved;
            place.IsPublished = true;
            await db.SaveChangesAsync();
            placeId = place.Id;
        }

        var detailsResponse = await client.GetAsync($"/dia-diem/{placeId}");
        var rawHtml = await detailsResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, detailsResponse.StatusCode);
        Assert.DoesNotContain("<script>alert('xss-review')</script>", rawHtml, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<script>alert(2)</script>", rawHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;alert(&#x27;xss-review&#x27;)&lt;/script&gt;", rawHtml);
        var decodedDetails = WebUtility.HtmlDecode(rawHtml);
        Assert.Contains("Bài review từ du khách", decodedDetails);
        Assert.Contains("Tác giả:", decodedDetails);
        Assert.Contains("Viết đánh giá địa điểm này", decodedDetails);
        Assert.Contains("5 / 5", decodedDetails);
    }

    [Fact]
    public async Task Post_SubmitReview_ExceedingThreeRequestsInTenMinutes_Returns429TooManyRequests()
    {
        using var factory = new SubmitReviewTestFactory();
        var (_, seaCategoryId, _) = await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var token = await FetchAntiforgeryTokenAsync(client);

        for (var i = 1; i <= 3; i++)
        {
            using var content = new FormUrlEncodedContent(
                CreateValidFormFields(seaCategoryId, token, $"Bài đánh giá hợp lệ số {i} tại Nha Trang"));
            var response = await client.PostAsync(SubmitPath, content);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        using var fourthContent = new FormUrlEncodedContent(
            CreateValidFormFields(seaCategoryId, token, "Bài đánh giá thứ 4 vượt giới hạn tần suất"));
        var throttled = await client.PostAsync(SubmitPath, fourthContent);

        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
        Assert.True(throttled.Headers.Contains("Retry-After"));
        var body = await throttled.Content.ReadAsStringAsync();
        Assert.Contains("3 bài trong 10 phút", body);
    }

    [Fact]
    public async Task Post_SubmitReview_WithMultipartValidAndInvalidImages_HandlesUploadSecurely()
    {
        using var factory = new SubmitReviewTestFactory();
        var (_, seaCategoryId, _) = await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var token = await FetchAntiforgeryTokenAsync(client);

        // 1. Upload giả mạo (file text đổi đuôi .jpg) -> bị từ chối ở lớp magic bytes, trả 200 kèm lỗi
        using (var invalidForm = new MultipartFormDataContent())
        {
            foreach (var kvp in CreateValidFormFields(seaCategoryId, token, "Bài gửi kèm ảnh giả mạo cần bị chặn"))
            {
                invalidForm.Add(new StringContent(kvp.Value), kvp.Key);
            }

            var fakeFile = new ByteArrayContent("plain text spoofed as jpg"u8.ToArray());
            fakeFile.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            invalidForm.Add(fakeFile, "ImageFile", "fake.jpg");

            var invalidResponse = await client.PostAsync(SubmitPath, invalidForm);
            Assert.Equal(HttpStatusCode.OK, invalidResponse.StatusCode);
            var invalidHtml = WebUtility.HtmlDecode(await invalidResponse.Content.ReadAsStringAsync());
            Assert.Contains("không phải ảnh hợp lệ", invalidHtml, StringComparison.OrdinalIgnoreCase);
        }

        // 2. Upload JPEG hợp lệ -> redirect thành công và lưu đường dẫn /uploads/places/*.jpg
        using (var validForm = new MultipartFormDataContent())
        {
            foreach (var kvp in CreateValidFormFields(seaCategoryId, token, "Bài gửi kèm ảnh JPEG thật tại Hòn Tằm"))
            {
                validForm.Add(new StringContent(kvp.Value), kvp.Key);
            }

            var jpegBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };
            var validFile = new ByteArrayContent(jpegBytes);
            validFile.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            validForm.Add(validFile, "ImageFile", "hon-tam.jpg");

            var validResponse = await client.PostAsync(SubmitPath, validForm);
            Assert.Equal(HttpStatusCode.Redirect, validResponse.StatusCode);
            Assert.Equal(SuccessPath, validResponse.Headers.Location?.OriginalString);
        }

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var saved = await db.Places.AsNoTracking().SingleAsync(p => p.Name == "Bài gửi kèm ảnh JPEG thật tại Hòn Tằm");
        Assert.StartsWith("/uploads/places/", saved.ImageUrl);
        Assert.EndsWith(".jpg", saved.ImageUrl);
    }

    [Fact]
    public async Task Get_SubmitReview_IncludesEmptyCategoriesInDropdown()
    {
        using var factory = new SubmitReviewTestFactory();
        await factory.SeedBaseDataAsync();

        // Thêm danh mục trống (chưa có địa điểm công khai nào) để kiểm tra S1.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Categories.Add(new Category
            {
                Name = "Ẩm thực & Chợ",
                Slug = "am-thuc-va-cho",
                DisplayOrder = 2,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        using var client = CreateNoRedirectClient(factory);
        var response = await client.GetAsync(SubmitPath);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Biển & Đảo", html);
        Assert.Contains("Ẩm thực & Chợ", html);
    }

    [Fact]
    public async Task Get_Home_ShowsRealSubmitReviewCtaWithoutPr12Placeholder()
    {
        using var factory = new SubmitReviewTestFactory();
        await factory.SeedBaseDataAsync();
        using var client = CreateNoRedirectClient(factory);

        var response = await client.GetAsync("/");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Chia sẻ trải nghiệm của bạn tại Nha Trang", html);
        Assert.Contains("Gửi bài giới thiệu", html);
        Assert.Contains("href=\"/dia-diem/gui-bai\"", html);
        Assert.DoesNotContain("Sắp ra mắt · PR #12", html);
        Assert.DoesNotContain("Gửi bài review (Sắp ra mắt)", html);
    }
}
