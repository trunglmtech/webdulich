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
/// Kiểm thử tích hợp End-to-End (WebApplicationFactory + EF Core InMemory) cho <c>/Admin/Places</c>:
/// phân quyền 302/403/200, chống CSRF (400), GET Delete không xóa dữ liệu, và Create thành công (302 + lưu CSDL).
/// </summary>
public class AdminPlacesControllerTests
{
    private static readonly BcryptPasswordHashService Hasher = new();
    private static readonly string AdminHash = Hasher.Hash(DbSeeder.AdminPassword);
    private static readonly string UserHash = Hasher.Hash(DbSeeder.UserPassword);

    private static readonly Regex AntiforgeryTokenRegex = new(
        @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""",
        RegexOptions.Compiled);

    private sealed class AdminPlacesTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"AdminPlacesCtrl_{Guid.NewGuid():N}";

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

        public async Task<(int CategoryId, int PlaceId)> SeedDataAsync()
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var adminUser = new User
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
            db.Users.AddRange(adminUser, regularUser);

            var category = new Category
            {
                Name = "Biển đảo",
                Slug = "bien-dao",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow
            };
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            var place = Place.CreateAdminPlace(
                name: "Tháp Bà Ponagar",
                slug: "thap-ba-ponagar",
                summary: "Quần thể kiến trúc Chăm Pa cổ kính tại trung tâm Nha Trang.",
                description: "Tháp Bà Ponagar là di tích lịch sử văn hóa đặc sắc của người Chăm Pa nằm bên bờ sông Cái Nha Trang.",
                address: "Đường 2 Tháng 4, Vĩnh Phước, Nha Trang",
                region: RegionType.NhaTrang,
                categoryId: category.Id,
                createdByUserId: adminUser.Id);
            db.Places.Add(place);
            await db.SaveChangesAsync();

            return (category.Id, place.Id);
        }
    }

    private static async Task<HttpClient> CreateAuthenticatedClientAsync(
        AdminPlacesTestFactory factory,
        string username,
        string password)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        var loginGet = await client.GetAsync("/Account/Login");
        var loginHtml = await loginGet.Content.ReadAsStringAsync();
        var token = ExtractAntiforgeryToken(loginHtml);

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
        Assert.True(match.Success, "Expected __RequestVerificationToken hidden input in HTML form.");
        return match.Groups[1].Value;
    }

    [Fact]
    public async Task Index_Unauthenticated_Redirects302ToLogin()
    {
        await using var factory = new AdminPlacesTestFactory();
        await factory.SeedDataAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/Admin/Places");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString() ?? string.Empty);
    }

    [Fact]
    public async Task GetAndPost_RegularUser_ReturnsForbidden403()
    {
        await using var factory = new AdminPlacesTestFactory();
        var (categoryId, placeId) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.UserUsername, DbSeeder.UserPassword);

        var getRes = await client.GetAsync("/Admin/Places");
        Assert.Equal(HttpStatusCode.Redirect, getRes.StatusCode);
        Assert.Contains("/Account/AccessDenied", getRes.Headers.Location?.ToString() ?? string.Empty);
        var getDenied = await client.GetAsync(getRes.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, getDenied.StatusCode);

        using var createForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = "Địa điểm trái phép",
            ["CategoryId"] = categoryId.ToString(),
            ["Region"] = RegionLabels.NhaTrangKey
        });
        var postCreateRes = await client.PostAsync("/Admin/Places/Create", createForm);
        Assert.Equal(HttpStatusCode.Redirect, postCreateRes.StatusCode);
        Assert.Contains("/Account/AccessDenied", postCreateRes.Headers.Location?.ToString() ?? string.Empty);
        var postCreateDenied = await client.GetAsync(postCreateRes.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, postCreateDenied.StatusCode);

        using var deleteForm = new FormUrlEncodedContent(new Dictionary<string, string>());
        var postDeleteRes = await client.PostAsync($"/Admin/Places/Delete/{placeId}", deleteForm);
        Assert.Equal(HttpStatusCode.Redirect, postDeleteRes.StatusCode);
        Assert.Contains("/Account/AccessDenied", postDeleteRes.Headers.Location?.ToString() ?? string.Empty);
        var postDeleteDenied = await client.GetAsync(postDeleteRes.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, postDeleteDenied.StatusCode);
    }

    [Fact]
    public async Task IndexAndCreate_AdminUser_Returns200()
    {
        await using var factory = new AdminPlacesTestFactory();
        await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var indexRes = await client.GetAsync("/Admin/Places");
        Assert.Equal(HttpStatusCode.OK, indexRes.StatusCode);
        var indexHtml = WebUtility.HtmlDecode(await indexRes.Content.ReadAsStringAsync());
        Assert.Contains("Tháp Bà Ponagar", indexHtml);

        var createRes = await client.GetAsync("/Admin/Places/Create");
        Assert.Equal(HttpStatusCode.OK, createRes.StatusCode);
    }

    [Fact]
    public async Task PostCreate_WithoutAntiforgeryToken_ReturnsBadRequest400()
    {
        await using var factory = new AdminPlacesTestFactory();
        var (categoryId, _) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = "Viện Hải Dương Học",
            ["CategoryId"] = categoryId.ToString(),
            ["Region"] = RegionLabels.NhaTrangKey,
            ["Summary"] = "Bảo tàng sinh vật biển lâu đời tại thành phố Nha Trang.",
            ["Description"] = "Viện Hải Dương Học lưu giữ hàng nghìn mẫu sinh vật biển quý hiếm phục vụ tham quan và nghiên cứu.",
            ["Address"] = "Số 1 Cầu Đá, Vĩnh Nguyên, Nha Trang"
        });

        var response = await client.PostAsync("/Admin/Places/Create", form);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetDelete_DoesNotDeletePlace()
    {
        await using var factory = new AdminPlacesTestFactory();
        var (_, placeId) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var response = await client.GetAsync($"/Admin/Places/Delete/{placeId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.NotNull(await db.Places.FindAsync(placeId));
    }

    [Fact]
    public async Task PostCreate_Valid_Redirects302AndPersistsPlace()
    {
        await using var factory = new AdminPlacesTestFactory();
        var (categoryId, _) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.AdminUsername, DbSeeder.AdminPassword);

        var createGet = await client.GetAsync("/Admin/Places/Create");
        var token = ExtractAntiforgeryToken(await createGet.Content.ReadAsStringAsync());

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Name"] = "Chùa Long Sơn Nha Trang",
            ["CategoryId"] = categoryId.ToString(),
            ["Region"] = RegionLabels.NhaTrangKey,
            ["Summary"] = "Ngôi chùa nổi tiếng với tượng Kim Thân Phật Tổ trên đồi Trại Thủy.",
            ["Description"] = "Chùa Long Sơn là địa điểm tâm linh nổi tiếng tại Nha Trang với kiến trúc truyền thống và tầm nhìn toàn cảnh thành phố.",
            ["Address"] = "22 Đường 23 Tháng 10, Phương Sơn, Nha Trang",
            ["IsPublished"] = "true",
            ["IsFeatured"] = "false"
        });

        var response = await client.PostAsync("/Admin/Places/Create", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var created = await db.Places.FirstOrDefaultAsync(p => p.Name == "Chùa Long Sơn Nha Trang");
        Assert.NotNull(created);
        Assert.Equal(OwnerTypes.Admin, created.OwnerType);
        Assert.Equal(ApprovalStatuses.Approved, created.ApprovalStatus);
    }

    [Fact]
    public async Task PostEdit_RegularUser_ReturnsForbidden403()
    {
        await using var factory = new AdminPlacesTestFactory();
        var (categoryId, placeId) = await factory.SeedDataAsync();
        using var client = await CreateAuthenticatedClientAsync(factory, DbSeeder.UserUsername, DbSeeder.UserPassword);

        using var editForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Name"] = "Tên bị sửa trái phép",
            ["CategoryId"] = categoryId.ToString(),
            ["Region"] = RegionLabels.NhaTrangKey,
            ["Summary"] = "Tóm tắt bị sửa trái phép bởi tài khoản thường.",
            ["Description"] = "Nội dung mô tả chi tiết bị gửi trái phép từ tài khoản không phải quản trị viên.",
            ["Address"] = "Nha Trang, Khánh Hòa",
            ["IsPublished"] = "true"
        });

        var response = await client.PostAsync($"/Admin/Places/Edit/{placeId}", editForm);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location?.ToString() ?? string.Empty);

        var denied = await client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var unchanged = await db.Places.FindAsync(placeId);
        Assert.NotNull(unchanged);
        Assert.Equal("Tháp Bà Ponagar", unchanged.Name);
    }
}
