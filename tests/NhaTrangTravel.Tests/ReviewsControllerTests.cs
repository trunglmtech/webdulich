using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class ReviewsControllerTests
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

    private static async Task<(int PlaceId, int UnpublishedPlaceId, int User1Id, int User2Id)> SeedAsync(
        ReviewsTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var user1 = new User
        {
            Username = "reviewer1",
            Email = "reviewer1@example.com",
            PasswordHash = "hash",
            FullName = "Trần Minh Quân",
            Role = "User",
            IsActive = true
        };
        var user2 = new User
        {
            Username = "reviewer2",
            Email = "reviewer2@example.com",
            PasswordHash = "hash",
            FullName = "Lê Thảo Vy",
            Role = "User",
            IsActive = true
        };
        var category = new Category
        {
            Name = "Di tích",
            Slug = "di-tich",
            DisplayOrder = 1
        };

        db.Users.AddRange(user1, user2);
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var publishedPlace = new Place
        {
            Name = "Tháp Bà Ponagar",
            Slug = "thap-ba-ponagar",
            Summary = "Quần thể di tích Chăm Pa cổ kính.",
            Description = "Mô tả chi tiết Tháp Bà Ponagar.",
            Address = "Đường 2/4, Nha Trang",
            Region = RegionLabels.BacNhaTrangKey,
            OwnerType = OwnerTypes.Admin,
            ApprovalStatus = ApprovalStatuses.Approved,
            IsPublished = true,
            CategoryId = category.Id,
            CreatedByUserId = user1.Id
        };

        var unpublishedPlace = new Place
        {
            Name = "Địa điểm chưa công khai",
            Slug = "dia-diem-chua-cong-khai",
            Summary = "Tóm tắt",
            Description = "Mô tả",
            Address = "Nha Trang",
            Region = RegionLabels.NhaTrangKey,
            OwnerType = OwnerTypes.Admin,
            ApprovalStatus = ApprovalStatuses.Approved,
            IsPublished = false,
            CategoryId = category.Id,
            CreatedByUserId = user1.Id
        };

        db.Places.AddRange(publishedPlace, unpublishedPlace);
        await db.SaveChangesAsync();

        return (publishedPlace.Id, unpublishedPlace.Id, user1.Id, user2.Id);
    }

    [Fact]
    public async Task Post_Submit_Unauthenticated_Redirects302ToLogin()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: null);
        var (placeId, _, _, _) = await SeedAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Rating"] = "5",
                ["Comment"] = "Rất đẹp"
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString ?? string.Empty);
    }

    [Fact]
    public async Task Post_Submit_AuthenticatedValid_PersistsAndRendersImmediately()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, _, _, _) = await SeedAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var detailsHtml = await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync();
        var token = ExtractAntiforgeryToken(detailsHtml);

        var postResponse = await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Rating"] = "5",
                ["Comment"] = "Kiến trúc cổ kính rất ấn tượng!"
            }));

        Assert.Equal(HttpStatusCode.Redirect, postResponse.StatusCode);

        var updatedDetailsHtml = WebUtility.HtmlDecode(
            await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());
        Assert.Contains("Kiến trúc cổ kính rất ấn tượng!", updatedDetailsHtml);
        Assert.Contains("5.0/5", updatedDetailsHtml);
        Assert.Contains("1 đánh giá", updatedDetailsHtml);

        var listHtml = WebUtility.HtmlDecode(
            await (await client.GetAsync("/dia-diem")).Content.ReadAsStringAsync());
        Assert.Contains("5.0 (1)", listHtml);
    }

    [Fact]
    public async Task Post_Submit_TwiceSameUser_UpdatesExistingAndCountRemainsOne()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, _, _, _) = await SeedAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token1 = ExtractAntiforgeryToken(await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());
        await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token1,
                ["Rating"] = "3",
                ["Comment"] = "Nhận xét đầu tiên"
            }));

        var token2 = ExtractAntiforgeryToken(await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());
        await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token2,
                ["Rating"] = "5",
                ["Comment"] = "Nhận xét đã cập nhật"
            }));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reviews = await db.Reviews.Where(r => r.PlaceId == placeId).ToListAsync();
        Assert.Single(reviews);
        Assert.Equal(5, reviews[0].Rating);
        Assert.Equal("Nhận xét đã cập nhật", reviews[0].Comment);
    }

    [Fact]
    public async Task Post_Submit_UnpublishedOrMissingPlace_Returns404()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, unpublishedPlaceId, _, _) = await SeedAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token = ExtractAntiforgeryToken(await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());

        var missingResponse = await client.PostAsync(
            "/dia-diem/99999/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Rating"] = "5",
                ["Comment"] = "Test"
            }));
        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);

        var unpublishedResponse = await client.PostAsync(
            $"/dia-diem/{unpublishedPlaceId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Rating"] = "5",
                ["Comment"] = "Test"
            }));
        Assert.Equal(HttpStatusCode.NotFound, unpublishedResponse.StatusCode);
    }

    [Fact]
    public async Task Post_Submit_XssPayload_IsHtmlEncodedInDetailsView()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, _, _, _) = await SeedAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token = ExtractAntiforgeryToken(await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());
        await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Rating"] = "4",
                ["Comment"] = "<script>alert('xss')</script>"
            }));

        var rawHtml = await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>alert('xss')</script>", rawHtml, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;alert(&#x27;xss&#x27;)&lt;/script&gt;", rawHtml);
    }

    [Fact]
    public async Task Post_Delete_OtherUsersReview_IsBlockedAndPreservesRecord()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 2);
        var (placeId, _, user1Id, _) = await SeedAsync(factory);

        int user1ReviewId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var review = new Review
            {
                PlaceId = placeId,
                UserId = user1Id,
                Rating = 5,
                Comment = "Đánh giá của người dùng 1",
                CreatedAt = DateTime.UtcNow
            };
            db.Reviews.Add(review);
            await db.SaveChangesAsync();
            user1ReviewId = review.Id;
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = ExtractAntiforgeryToken(await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());

        var deleteResponse = await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia/{user1ReviewId}/xoa",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, deleteResponse.StatusCode);

        using (var verifyScope = factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.True(await db.Reviews.AnyAsync(r => r.Id == user1ReviewId));
        }
    }

    [Fact]
    public async Task Post_Submit_EleventhRequestWithinTenMinutes_Returns429TooManyRequests()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, _, _, _) = await SeedAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var token = ExtractAntiforgeryToken(await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());

        for (var i = 1; i <= 10; i++)
        {
            var resp = await client.PostAsync(
                $"/dia-diem/{placeId}/danh-gia",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["__RequestVerificationToken"] = token,
                    ["Rating"] = "5",
                    ["Comment"] = $"Đánh giá lần {i}"
                }));
            Assert.Equal(HttpStatusCode.Redirect, resp.StatusCode);
        }

        var eleventh = await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token,
                ["Rating"] = "5",
                ["Comment"] = "Đánh giá lần 11 vượt giới hạn"
            }));

        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);
    }

    [Fact]
    public async Task Post_Delete_OwnReviewViaDifferentPlaceRoute_IsBlockedAndPreservesRecord()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, otherPlaceId, user1Id, _) = await SeedAsync(factory);

        int reviewId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var review = new Review
            {
                PlaceId = placeId,
                UserId = user1Id,
                Rating = 5,
                Comment = "Đánh giá thuộc địa điểm gốc",
                CreatedAt = DateTime.UtcNow
            };
            db.Reviews.Add(review);
            await db.SaveChangesAsync();
            reviewId = review.Id;
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var token = ExtractAntiforgeryToken(await (await client.GetAsync($"/dia-diem/{placeId}")).Content.ReadAsStringAsync());

        var response = await client.PostAsync(
            $"/dia-diem/{otherPlaceId}/danh-gia/{reviewId}/xoa",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = token
            }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using (var verifyScope = factory.Services.CreateScope())
        {
            var db = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.True(await db.Reviews.AnyAsync(r => r.Id == reviewId));
        }
    }

    [Fact]
    public async Task Post_Submit_WithoutAntiforgeryToken_Returns400AndDoesNotPersist()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, _, _, _) = await SeedAsync(factory);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Rating"] = "5",
                ["Comment"] = "Thiếu token chống CSRF"
            }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Empty(db.Reviews);
    }

    [Fact]
    public async Task Post_Delete_WithoutAntiforgeryToken_Returns400AndPreservesRecord()
    {
        using var factory = new ReviewsTestFactory(authenticatedUserId: 1);
        var (placeId, _, user1Id, _) = await SeedAsync(factory);

        int reviewId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var review = new Review
            {
                PlaceId = placeId,
                UserId = user1Id,
                Rating = 4,
                Comment = "Không được xóa khi thiếu antiforgery token",
                CreatedAt = DateTime.UtcNow
            };
            db.Reviews.Add(review);
            await db.SaveChangesAsync();
            reviewId = review.Id;
        }

        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var response = await client.PostAsync(
            $"/dia-diem/{placeId}/danh-gia/{reviewId}/xoa",
            new FormUrlEncodedContent(new Dictionary<string, string>()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        using var verifyScope = factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await verifyDb.Reviews.AnyAsync(r => r.Id == reviewId));
    }

    private sealed class ReviewsTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = Guid.NewGuid().ToString("N");
        private readonly int? _authenticatedUserId;

        public ReviewsTestFactory(int? authenticatedUserId)
        {
            _authenticatedUserId = authenticatedUserId;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll(typeof(DbContextOptions<ApplicationDbContext>));
                services.RemoveAll(typeof(ApplicationDbContext));
                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_dbName));

                if (_authenticatedUserId.HasValue)
                {
                    services.AddSingleton(new TestUserContext(_authenticatedUserId.Value));
                    services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = TestReviewAuthHandler.SchemeName;
                        options.DefaultChallengeScheme = TestReviewAuthHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, TestReviewAuthHandler>(
                        TestReviewAuthHandler.SchemeName,
                        _ => { });
                }
            });
        }
    }

    private sealed record TestUserContext(int UserId);

    private sealed class TestReviewAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public const string SchemeName = "TestReviewAuth";
        private readonly TestUserContext _userContext;

        public TestReviewAuthHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            ILoggerFactory logger,
            UrlEncoder encoder,
            TestUserContext userContext)
            : base(options, logger, encoder)
        {
            _userContext = userContext;
        }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, _userContext.UserId.ToString()),
                new Claim(ClaimTypes.Name, $"reviewer{_userContext.UserId}"),
                new Claim(ClaimTypes.Role, "User")
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }
    }
}
