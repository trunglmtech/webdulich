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
/// Kiểm thử tích hợp End-to-End (WebApplicationFactory + EF Core InMemory) cho <c>/Admin/Categories</c>:
/// phân quyền 302/403/200, chống CSRF (400), GET Delete chỉ hiển thị trang xác nhận (không xóa),
/// POST Delete chặn xóa danh mục còn địa điểm (302 + giữ nguyên dữ liệu) và cho xóa danh mục rỗng.
/// </summary>
public class CategoriesControllerTests
{
    private static readonly BcryptPasswordHashService Hasher = new();
    private static readonly string AdminHash = Hasher.Hash(DbSeeder.AdminPassword);
    private static readonly string UserHash = Hasher.Hash(DbSeeder.UserPassword);

    private static readonly Regex AntiforgeryTokenRegex = new(
        @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
        RegexOptions.Compiled);

    private sealed class CategoriesTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"CategoriesCtrl_{Guid.NewGuid():N}";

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

        public async Task<(int UsedCategoryId, int EmptyCategoryId)> SeedDataAsync()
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
                    FullName = "Người dùng thường",
                    Role = "User",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });

            var usedCat = new Category
            {
                Name = "Biển đảo",
                Slug = "bien-dao",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow
            };
            var emptyCat = new Category
            {
                Name = "Danh mục trống",
                Slug = "danh-muc-trong",
                DisplayOrder = 2,
                CreatedAt = DateTime.UtcNow
            };
            db.Categories.AddRange(usedCat, emptyCat);
            await db.SaveChangesAsync();

            db.Places.Add(new Place
            {
                Name = "Hòn Mun",
                Slug = "hon-mun",
                CategoryId = usedCat.Id,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();

            return (usedCat.Id, emptyCat.Id);
        }
    }

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(
        CategoriesTestFactory factory,
        string username,
        string password)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var loginGet = await client.GetAsync("/Account/Login");
        var html = await loginGet.Content.ReadAsStringAsync();
        var token = ExtractAntiforgeryToken(html);

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Username"] = username,
            ["Password"] = password
        });

        var loginPost = await client.PostAsync("/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, loginPost.StatusCode);

        return client;
    }

    private static string ExtractAntiforgeryToken(string html)
    {
        var match = AntiforgeryTokenRegex.Match(html);
        Assert.True(match.Success, "Không tìm thấy __RequestVerificationToken trong HTML.");
        return match.Groups[1].Value;
    }

    [Fact]
    public async Task Index_AnonymousUser_RedirectsToLogin302()
    {
        await using var factory = new CategoriesTestFactory();
        await factory.SeedDataAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/Admin/Categories");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString() ?? string.Empty);
    }

    [Fact]
    public async Task Index_RegularUser_ReturnsForbidden403()
    {
        await using var factory = new CategoriesTestFactory();
        await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.UserUsername, DbSeeder.UserPassword);

        var response = await client.GetAsync("/Admin/Categories");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location?.ToString() ?? string.Empty);

        var deniedResponse = await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, deniedResponse.StatusCode);
    }

    [Fact]
    public async Task IndexAndCreate_AdminUser_Returns200()
    {
        await using var factory = new CategoriesTestFactory();
        await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var indexRes = await client.GetAsync("/Admin/Categories");
        Assert.Equal(HttpStatusCode.OK, indexRes.StatusCode);
        var indexHtml = WebUtility.HtmlDecode(await indexRes.Content.ReadAsStringAsync());
        Assert.Contains("Biển đảo", indexHtml);

        var createRes = await client.GetAsync("/Admin/Categories/Create");
        Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
    }

    [Fact]
    public async Task PostCreate_WithoutAntiforgeryToken_ReturnsBadRequest400()
    {
        await using var factory = new CategoriesTestFactory();
        await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = "Danh mục mới",
            ["DisplayOrder"] = "5"
        });

        var response = await client.PostAsync("/Admin/Categories/Create", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetDelete_Returns200ConfirmationAndDoesNotDeleteData()
    {
        await using var factory = new CategoriesTestFactory();
        var (_, emptyCategoryId) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var response = await client.GetAsync($"/Admin/Categories/Delete/{emptyCategoryId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Danh mục trống", html);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.NotNull(await db.Categories.FindAsync(emptyCategoryId));
    }

    [Fact]
    public async Task PostDelete_CategoryWithPlaces_Redirects302AndPreservesData()
    {
        await using var factory = new CategoriesTestFactory();
        var (usedCategoryId, _) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var confirmRes = await client.GetAsync($"/Admin/Categories/Delete/{usedCategoryId}");
        var token = ExtractAntiforgeryToken(await confirmRes.Content.ReadAsStringAsync());

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

        var postRes = await client.PostAsync($"/Admin/Categories/Delete/{usedCategoryId}", form);

        Assert.Equal(HttpStatusCode.Redirect, postRes.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.NotNull(await db.Categories.FindAsync(usedCategoryId));
    }

    [Fact]
    public async Task PostDelete_EmptyCategory_Redirects302AndRemovesCategory()
    {
        await using var factory = new CategoriesTestFactory();
        var (_, emptyCategoryId) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var confirmRes = await client.GetAsync($"/Admin/Categories/Delete/{emptyCategoryId}");
        var token = ExtractAntiforgeryToken(await confirmRes.Content.ReadAsStringAsync());

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token
        });

        var postRes = await client.PostAsync($"/Admin/Categories/Delete/{emptyCategoryId}", form);

        Assert.Equal(HttpStatusCode.Redirect, postRes.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Null(await db.Categories.FindAsync(emptyCategoryId));
    }

    [Fact]
    public async Task PostCreateAndDelete_RegularUser_ReturnsForbidden403()
    {
        await using var factory = new CategoriesTestFactory();
        var (_, emptyCategoryId) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.UserUsername, DbSeeder.UserPassword);

        // Role=User bị chặn ở bước [Authorize(Roles = "Admin")] trước cả antiforgery/action.
        using var createForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = "Danh mục trái phép",
            ["DisplayOrder"] = "99"
        });
        var createRes = await client.PostAsync("/Admin/Categories/Create", createForm);
        Assert.Equal(HttpStatusCode.Redirect, createRes.StatusCode);
        Assert.Contains("/Account/AccessDenied", createRes.Headers.Location?.ToString() ?? string.Empty);
        var createDenied = await client.GetAsync(createRes.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, createDenied.StatusCode);

        using var deleteForm = new FormUrlEncodedContent(new Dictionary<string, string>());
        var deleteRes = await client.PostAsync($"/Admin/Categories/Delete/{emptyCategoryId}", deleteForm);
        Assert.Equal(HttpStatusCode.Redirect, deleteRes.StatusCode);
        Assert.Contains("/Account/AccessDenied", deleteRes.Headers.Location?.ToString() ?? string.Empty);
        var deleteDenied = await client.GetAsync(deleteRes.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, deleteDenied.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.NotNull(await db.Categories.FindAsync(emptyCategoryId));
        Assert.False(await db.Categories.AnyAsync(c => c.Name == "Danh mục trái phép"));
    }
}
