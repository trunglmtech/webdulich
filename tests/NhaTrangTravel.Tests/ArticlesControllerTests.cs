using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class ArticlesControllerTests
{
    private static string ExtractAntiforgeryToken(string html)
    {
        var match = Regex.Match(
            html,
            @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
            RegexOptions.IgnoreCase);
        Assert.True(match.Success, "Expected antiforgery token input in HTML form.");
        return match.Groups[1].Value;
    }

    private static async Task SeedArticleAsync(
        ArticlesTestFactory factory,
        string title,
        string slug,
        string status = ArticleStatuses.Approved,
        string region = RegionLabels.NhaTrangKey,
        int? categoryId = null,
        string? content = null,
        DateTime? boostUntil = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Articles.Add(new Article
        {
            Title = title,
            Slug = slug,
            Summary = "Tóm tắt bài viết " + title,
            Content = content ?? "Nội dung bài viết du lịch Nha Trang đủ dài trên năm mươi ký tự hợp lệ cho kiểm thử.",
            Region = region,
            CategoryId = categoryId,
            AuthorName = "Tác Giả Test",
            Status = status,
            BoostUntil = boostUntil,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    // 1. GET /bai-viet -> 200
    [Fact]
    public async Task Get_Index_Returns200()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/bai-viet");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // 2. GET /bai-viet KHÔNG chứa tiêu đề bài pending
    [Fact]
    public async Task Get_Index_DoesNotContainPendingOrRejectedArticles()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(factory, "Bài đã duyệt hiển thị công khai", "bai-da-duyet", ArticleStatuses.Approved);
        await SeedArticleAsync(factory, "Bài đang chờ duyệt bí mật", "bai-cho-duyet", ArticleStatuses.Pending);
        await SeedArticleAsync(factory, "Bài bị từ chối ẩn hoàn toàn", "bai-tu-choi", ArticleStatuses.Rejected);

        var client = factory.CreateClient();
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/bai-viet")).Content.ReadAsStringAsync());

        Assert.Contains("Bài đã duyệt hiển thị công khai", html);
        Assert.DoesNotContain("Bài đang chờ duyệt bí mật", html);
        Assert.DoesNotContain("Bài bị từ chối ẩn hoàn toàn", html);
    }

    // 3. GET /bai-viet/{slug} bài approved -> 200
    [Fact]
    public async Task Get_Details_ApprovedArticle_Returns200()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(factory, "Chi tiết bài đã duyệt", "chi-tiet-bai-da-duyet", ArticleStatuses.Approved);

        var client = factory.CreateClient();
        var response = await client.GetAsync("/bai-viet/chi-tiet-bai-da-duyet");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Chi tiết bài đã duyệt", html);
    }

    // 4. GET /bai-viet/{slug} bài pending -> 404
    [Fact]
    public async Task Get_Details_PendingArticle_Returns404()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(factory, "Bài chưa duyệt không được xem", "bai-chua-duyet", ArticleStatuses.Pending);

        var client = factory.CreateClient();
        var response = await client.GetAsync("/bai-viet/bai-chua-duyet");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // 5. GET /bai-viet/{slug} slug không tồn tại -> 404
    [Fact]
    public async Task Get_Details_NonExistentSlug_Returns404()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/bai-viet/slug-khong-ton-tai-12345");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // 6. GET /bai-viet?region=bac-nha-trang chỉ trả bài khu vực đó
    [Fact]
    public async Task Get_Index_FilterByRegion_ReturnsOnlyMatchingRegionArticles()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(factory, "Bài ở Bắc Nha Trang", "bai-bac-nt", ArticleStatuses.Approved, RegionLabels.BacNhaTrangKey);
        await SeedArticleAsync(factory, "Bài ở Nam Nha Trang", "bai-nam-nt", ArticleStatuses.Approved, RegionLabels.NamNhaTrangKey);

        var client = factory.CreateClient();
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/bai-viet?region=bac-nha-trang")).Content.ReadAsStringAsync());

        Assert.Contains("Bài ở Bắc Nha Trang", html);
        Assert.DoesNotContain("Bài ở Nam Nha Trang", html);
    }

    // 7. GET /bai-viet?region=khong-hop-le -> 200, không 500 (fallback tất cả)
    [Fact]
    public async Task Get_Index_InvalidRegion_Returns200FallbackAll()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(factory, "Bài ở Bắc Nha Trang", "bai-bac-nt", ArticleStatuses.Approved, RegionLabels.BacNhaTrangKey);
        await SeedArticleAsync(factory, "Bài ở Nam Nha Trang", "bai-nam-nt", ArticleStatuses.Approved, RegionLabels.NamNhaTrangKey);

        var client = factory.CreateClient();
        var response = await client.GetAsync("/bai-viet?region=khong-hop-le");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Bài ở Bắc Nha Trang", html);
        Assert.Contains("Bài ở Nam Nha Trang", html);
    }

    // 8. GET /bai-viet/dang-bai -> 200
    [Fact]
    public async Task Get_Create_Returns200WithFormAndAntiforgeryToken()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/bai-viet/dang-bai");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.NotEmpty(ExtractAntiforgeryToken(html));
    }

    // 9. POST /bai-viet/dang-bai hợp lệ -> 302, DB có bản ghi pending, không lọt ra công khai
    [Fact]
    public async Task Post_Create_ValidSubmission_Redirects302_CreatesPendingArticle_AndHidesFromPublic()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token = ExtractAntiforgeryToken(await (await client.GetAsync("/bai-viet/dang-bai")).Content.ReadAsStringAsync());
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Title"] = "Trải nghiệm lặn biển Hòn Mun siêu đẹp",
            ["Summary"] = "Lặn ngắm san hô cực thích ở Nha Trang.",
            ["Content"] = "Nước biển ở Hòn Mun rất trong, san hô đa dạng và hướng dẫn viên thân thiện, rất đáng trải nghiệm khi đến Nha Trang.",
            ["Region"] = RegionLabels.NhaTrangKey,
            ["AuthorName"] = "Trần Minh Tuấn",
            ["AuthorEmail"] = "tuan@example.com"
        };

        var postResponse = await client.PostAsync("/bai-viet/dang-bai", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);
        Assert.Equal("/bai-viet/dang-bai/hoan-tat", postResponse.Headers.Location?.OriginalString);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var article = await db.Articles.SingleAsync();
        Assert.Equal(ArticleStatuses.Pending, article.Status);
        Assert.Null(article.AuthorUserId);
        Assert.Empty(db.Places);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/bai-viet/{article.Slug}")).StatusCode);
    }

    // 10. POST thiếu trường bắt buộc -> 200 kèm lỗi, KHÔNG tạo bản ghi
    [Fact]
    public async Task Post_Create_MissingRequiredFields_Returns200WithErrorsAndDoesNotInsert()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token = ExtractAntiforgeryToken(await (await client.GetAsync("/bai-viet/dang-bai")).Content.ReadAsStringAsync());
        var form = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Title"] = "",
            ["Content"] = "",
            ["Region"] = RegionLabels.NhaTrangKey,
            ["AuthorName"] = ""
        };

        var response = await client.PostAsync("/bai-viet/dang-bai", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(db.Articles);
    }

    // 11. POST thiếu anti-forgery token -> 400
    [Fact]
    public async Task Post_Create_MissingAntiforgeryToken_Returns400AndDoesNotInsert()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var form = new Dictionary<string, string>
        {
            ["Title"] = "Bài viết không có antiforgery token",
            ["Content"] = new string('x', 80),
            ["Region"] = RegionLabels.NhaTrangKey,
            ["AuthorName"] = "Khách Vãng Lai"
        };

        var response = await client.PostAsync("/bai-viet/dang-bai", new FormUrlEncodedContent(form));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(db.Articles);
    }

    // 12. XSS: submit nội dung chứa <script> -> khi render lại phải encode (không thực thi)
    [Fact]
    public async Task Post_Create_ScriptTagInContent_IsHtmlEncodedWhenApprovedAndRendered()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(
            factory,
            "Bài viết kiểm tra XSS an toàn",
            "bai-viet-kiem-tra-xss",
            ArticleStatuses.Approved,
            content: "Nội dung có <script>alert('xss')</script> phải được mã hóa an toàn khi hiển thị.");

        var client = factory.CreateClient();
        var detailResp = await client.GetAsync("/bai-viet/bai-viet-kiem-tra-xss");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);

        var rawHtml = await detailResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>alert('xss')</script>", rawHtml);
        Assert.Contains("&lt;script&gt;alert(&#x27;xss&#x27;)&lt;/script&gt;", rawHtml);
    }

    // 13. Upload ảnh sai định dạng -> không tạo bản ghi và không để file rác
    [Fact]
    public async Task Post_Create_InvalidImageFormat_DoesNotInsertOrLeaveGarbageFile()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token = ExtractAntiforgeryToken(await (await client.GetAsync("/bai-viet/dang-bai")).Content.ReadAsStringAsync());

        using var multipart = new MultipartFormDataContent();
        multipart.Add(new StringContent(token), "__RequestVerificationToken");
        multipart.Add(new StringContent("Bài viết đính kèm tệp giả mạo ảnh"), "Title");
        multipart.Add(new StringContent("Nội dung bài viết đủ 50 ký tự để vượt qua kiểm tra độ dài cơ bản của biểu mẫu công khai."), "Content");
        multipart.Add(new StringContent(RegionLabels.NhaTrangKey), "Region");
        multipart.Add(new StringContent("Nguyễn Văn B"), "AuthorName");

        var fakeExe = new ByteArrayContent("MZ\x90\x00not-an-image"u8.ToArray());
        fakeExe.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");
        multipart.Add(fakeExe, "ImageFile", "malware.exe");

        var response = await client.PostAsync("/bai-viet/dang-bai", multipart);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(db.Articles);

        var uploadsDir = Path.Combine(factory.TempWebRoot, "uploads", "places");
        var files = Directory.Exists(uploadsDir) ? Directory.GetFiles(uploadsDir) : Array.Empty<string>();
        Assert.Empty(files);
    }

    // 14. Rate limit: POST lần thứ 4 trong 10 phút -> 429
    [Fact]
    public async Task Post_Create_ExceedingThreeRequestsInTenMinutes_Returns429TooManyRequests()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token = ExtractAntiforgeryToken(await (await client.GetAsync("/bai-viet/dang-bai")).Content.ReadAsStringAsync());

        for (var i = 1; i <= 3; i++)
        {
            var form = new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Title"] = $"Bài viết kiểm thử rate limit số {i} tại Nha Trang",
                ["Content"] = $"Nội dung bài viết kiểm thử rate limit số {i} với đầy đủ hơn năm mươi ký tự để hợp lệ.",
                ["Region"] = RegionLabels.NhaTrangKey,
                ["AuthorName"] = "Người Gửi Test"
            };
            var okResp = await client.PostAsync("/bai-viet/dang-bai", new FormUrlEncodedContent(form));
            Assert.Equal(HttpStatusCode.Redirect, okResp.StatusCode);
        }

        var fourthForm = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Title"] = "Bài viết thứ 4 vượt quá giới hạn rate limit",
            ["Content"] = "Nội dung bài viết thứ 4 vượt quá giới hạn 3 bài trong 10 phút theo IP của hệ thống.",
            ["Region"] = RegionLabels.NhaTrangKey,
            ["AuthorName"] = "Người Gửi Test"
        };
        var fourthResp = await client.PostAsync("/bai-viet/dang-bai", new FormUrlEncodedContent(fourthForm));
        Assert.Equal(HttpStatusCode.TooManyRequests, fourthResp.StatusCode);
    }

    // 15. Trang chủ hiển thị bài viết cộng đồng đã duyệt kèm badge HOT và ẩn bài pending
    [Fact]
    public async Task Get_Home_ShowsApprovedCommunityArticlesWithHotBadge_AndHidesPending()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(factory, "Bài viết HOT Nha Trang", "bai-viet-hot", ArticleStatuses.Approved, boostUntil: DateTime.UtcNow.AddDays(5));
        await SeedArticleAsync(factory, "Bài viết pending ẩn trên trang chủ", "bai-viet-pending-home", ArticleStatuses.Pending);

        var client = factory.CreateClient();
        var homeResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, homeResp.StatusCode);

        var homeHtml = WebUtility.HtmlDecode(await homeResp.Content.ReadAsStringAsync());
        Assert.Contains("Bài viết HOT Nha Trang", homeHtml);
        Assert.Contains("HOT", homeHtml);
        Assert.DoesNotContain("Bài viết pending ẩn trên trang chủ", homeHtml);
    }

    // 16. GET /bai-viet/dang-bai/hoan-tat -> 200 nói rõ "đang chờ duyệt"
    [Fact]
    public async Task Get_CreateSuccess_Returns200WithPendingNotice()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/bai-viet/dang-bai/hoan-tat");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("đang chờ duyệt", html, StringComparison.OrdinalIgnoreCase);
    }

    // 17. GET /bai-viet?keyword=... lọc đúng theo từ khóa
    [Fact]
    public async Task Get_Index_FilterByKeyword_ReturnsMatchingArticles()
    {
        using var factory = new ArticlesTestFactory();
        await SeedArticleAsync(factory, "Ẩm thực bún cá Nha Trang ngon tuyệt", "bun-ca-nha-trang", ArticleStatuses.Approved);
        await SeedArticleAsync(factory, "Lặn ngắm san hô Hòn Mun", "lan-san-ho-hon-mun", ArticleStatuses.Approved);

        var client = factory.CreateClient();
        var html = WebUtility.HtmlDecode(await (await client.GetAsync("/bai-viet?keyword=b%C3%BAn%20c%C3%A1")).Content.ReadAsStringAsync());

        Assert.Contains("Ẩm thực bún cá Nha Trang ngon tuyệt", html);
        Assert.DoesNotContain("Lặn ngắm san hô Hòn Mun", html);
    }

    // 18. GET /bai-viet?categoryId=... lọc đúng theo danh mục
    [Fact]
    public async Task Get_Index_FilterByCategoryId_ReturnsMatchingArticles()
    {
        using var factory = new ArticlesTestFactory();
        int cat1Id, cat2Id;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var c1 = new Category { Name = "Biển đảo", Slug = "bien-dao" };
            var c2 = new Category { Name = "Ẩm thực", Slug = "am-thuc" };
            db.Categories.AddRange(c1, c2);
            await db.SaveChangesAsync();
            cat1Id = c1.Id;
            cat2Id = c2.Id;
        }

        await SeedArticleAsync(factory, "Bài thuộc danh mục Biển đảo", "bai-bien-dao", ArticleStatuses.Approved, categoryId: cat1Id);
        await SeedArticleAsync(factory, "Bài thuộc danh mục Ẩm thực", "bai-am-thuc", ArticleStatuses.Approved, categoryId: cat2Id);

        var client = factory.CreateClient();
        var html = WebUtility.HtmlDecode(await (await client.GetAsync($"/bai-viet?categoryId={cat1Id}")).Content.ReadAsStringAsync());

        Assert.Contains("Bài thuộc danh mục Biển đảo", html);
        Assert.DoesNotContain("Bài thuộc danh mục Ẩm thực", html);
    }

    internal sealed class ArticlesTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = "ArticlesCtrlTest-" + Guid.NewGuid().ToString("N");
        public string TempWebRoot { get; } = Path.Combine(Path.GetTempPath(), "ntt-articles-web-" + Guid.NewGuid().ToString("N"));

        public ArticlesTestFactory()
        {
            Directory.CreateDirectory(TempWebRoot);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseWebRoot(TempWebRoot);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
                services.RemoveAll<ApplicationDbContext>();
                services.AddDbContext<ApplicationDbContext>(opt => opt.UseInMemoryDatabase(_dbName));
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && Directory.Exists(TempWebRoot))
            {
                try { Directory.Delete(TempWebRoot, true); } catch { /* ignore */ }
            }
        }
    }
}
