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

    [Fact]
    public async Task Post_Create_ValidSubmission_CreatesPendingArticle_AndHidesFromPublic()
    {
        using var factory = new ArticlesTestFactory();
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var getResponse = await client.GetAsync("/bai-viet/dang-bai");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var token = ExtractAntiforgeryToken(await getResponse.Content.ReadAsStringAsync());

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

        var successResponse = await client.GetAsync("/bai-viet/dang-bai/hoan-tat");
        Assert.Equal(HttpStatusCode.OK, successResponse.StatusCode);
        var successHtml = WebUtility.HtmlDecode(await successResponse.Content.ReadAsStringAsync());
        Assert.Contains("đang chờ duyệt", successHtml, StringComparison.OrdinalIgnoreCase);

        // Verify stored in Articles with Status=pending, NOT in Places
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var article = await db.Articles.SingleAsync();
        Assert.Equal(ArticleStatuses.Pending, article.Status);
        Assert.Null(article.AuthorUserId);
        Assert.Empty(db.Places);

        // Pending article must NOT appear on /bai-viet, /bai-viet/{slug}, or Home
        var listHtml = await (await client.GetAsync("/bai-viet")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(article.Title, listHtml);

        var detailResponse = await client.GetAsync($"/bai-viet/{article.Slug}");
        Assert.Equal(HttpStatusCode.NotFound, detailResponse.StatusCode);

        var homeHtml = await (await client.GetAsync("/")).Content.ReadAsStringAsync();
        Assert.DoesNotContain(article.Title, homeHtml);
    }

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

    [Fact]
    public async Task ApprovedArticle_RendersHtmlEncodedContent_AndAppearsOnHomeWithHotBadge()
    {
        using var factory = new ArticlesTestFactory();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Articles.Add(new Article
            {
                Title = "Bài viết HOT Nha Trang",
                Slug = "bai-viet-hot-nha-trang",
                Summary = "Tóm tắt an toàn",
                Content = "Nội dung có <script>alert('xss')</script> phải được mã hóa an toàn.",
                Region = RegionLabels.NhaTrangKey,
                AuthorName = "Tác Giả HOT",
                Status = ArticleStatuses.Approved,
                BoostUntil = DateTime.UtcNow.AddDays(5),
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();

        var detailResp = await client.GetAsync("/bai-viet/bai-viet-hot-nha-trang");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);
        var detailHtml = await detailResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>alert('xss')</script>", detailHtml);
        Assert.Contains("&lt;script&gt;alert(&#x27;xss&#x27;)&lt;/script&gt;", detailHtml);

        var homeResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, homeResp.StatusCode);
        var homeHtml = WebUtility.HtmlDecode(await homeResp.Content.ReadAsStringAsync());
        Assert.Contains("Bài viết HOT Nha Trang", homeHtml);
        Assert.Contains("HOT", homeHtml);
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
