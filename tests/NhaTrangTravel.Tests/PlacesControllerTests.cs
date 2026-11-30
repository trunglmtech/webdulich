using System.Net;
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
/// Kiểm thử tích hợp cho các route công khai (<c>/</c>, <c>/dia-diem</c>, <c>/dia-diem/{id}</c>)
/// và unit test cho <see cref="PlaceService.IncrementViewCountAsync"/> dùng EF Core InMemory.
/// </summary>
public class PlacesControllerTests
{
    private sealed class PublicPlacesTestFactory : WebApplicationFactory<Program>
    {
        private readonly string _dbName = $"PublicPlaces_{Guid.NewGuid():N}";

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

        public async Task<SeededFixture> SeedPlacesAsync()
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var admin = new User
            {
                Username = "admin-test",
                Email = "admin-test@nhatrang.local",
                PasswordHash = "$2a$12$testplaceholderhashvaluenotusedforlogin00000000000000",
                FullName = "Quản trị viên",
                Role = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Users.Add(admin);

            var seaCat = new Category
            {
                Name = "Biển & Đảo",
                Slug = "bien-va-dao",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow
            };
            var heritageCat = new Category
            {
                Name = "Di tích & Tâm linh",
                Slug = "di-tich-va-tam-linh",
                DisplayOrder = 2,
                CreatedAt = DateTime.UtcNow
            };
            db.Categories.AddRange(seaCat, heritageCat);
            await db.SaveChangesAsync();

            var nowUtc = DateTime.UtcNow;

            var featuredNhaTrang = Place.CreateAdminPlace(
                name: "Vịnh Nha Trang Trung Tâm",
                slug: "vinh-nha-trang-trung-tam",
                summary: "Vịnh biển nổi tiếng bậc nhất thành phố Nha Trang.",
                description: "Mô tả đầy đủ về Vịnh Nha Trang với bãi biển xanh trong.",
                address: "Trần Phú, Nha Trang",
                region: RegionType.NhaTrang,
                categoryId: seaCat.Id,
                createdByUserId: admin.Id,
                isPublished: true,
                isFeatured: true,
                imageUrl: "/uploads/seed/vinh-nha-trang.png",
                openingHours: "24/7",
                ticketPrice: "Miễn phí");
            featuredNhaTrang.ViewCount = 120;

            var boostedNonFeatured = Place.CreateAdminPlace(
                name: "Tháp Bà Ponagar Đẩy Tin",
                slug: "thap-ba-ponagar-day-tin",
                summary: "Di tích Chăm Pa nổi tiếng phía Bắc Nha Trang đang được đẩy HOT.",
                description: "Mô tả chi tiết quần thể Tháp Bà Ponagar cổ kính bên sông Cái.",
                address: "61 Hai Tháng Tư, Vĩnh Phước, Nha Trang",
                region: RegionType.BacNhaTrang,
                categoryId: heritageCat.Id,
                createdByUserId: admin.Id,
                isPublished: true,
                isFeatured: false,
                imageUrl: "/uploads/seed/thap-ba-ponagar.png",
                openingHours: "06:00 - 18:00",
                ticketPrice: "30.000 VNĐ");
            boostedNonFeatured.BoostUntil = nowUtc.AddDays(5);
            boostedNonFeatured.Rating = 5;
            boostedNonFeatured.ViewCount = 50;

            var relatedSeaNam = Place.CreateAdminPlace(
                name: "Đảo Hòn Mun Phía Nam",
                slug: "dao-hon-mun-phia-nam",
                summary: "Khu bảo tồn rạn san hô đẹp bậc nhất vùng biển phía Nam.",
                description: "Hòn Mun nổi tiếng với hoạt động lặn biển ngắm san hô.",
                address: "Vịnh Nha Trang, Nam Nha Trang",
                region: RegionType.NamNhaTrang,
                categoryId: seaCat.Id,
                createdByUserId: admin.Id,
                isPublished: true,
                isFeatured: false,
                openingHours: "07:00 - 17:00",
                ticketPrice: "Miễn phí");

            var pendingTourist = Place.CreateTouristReview(
                name: "Bài Review Chờ Duyệt Bí Mật",
                slug: "bai-review-cho-duyet-bi-mat",
                summary: "Nội dung review khách gửi chưa được duyệt.",
                description: "Không được hiển thị công khai khi đang pending.",
                address: "Nha Trang",
                authorName: "Khách ẩn danh",
                authorEmail: null,
                rating: 4,
                region: RegionType.NhaTrang,
                categoryId: seaCat.Id,
                createdByUserId: admin.Id);

            var rejectedTourist = Place.CreateTouristReview(
                name: "Bài Review Bị Từ Chối",
                slug: "bai-review-bi-tu-choi",
                summary: "Nội dung đã bị từ chối.",
                description: "Không được hiển thị công khai khi bị rejected.",
                address: "Nha Trang",
                authorName: "Khách B",
                authorEmail: null,
                rating: 2,
                region: RegionType.BacNhaTrang,
                categoryId: heritageCat.Id,
                createdByUserId: admin.Id);
            rejectedTourist.ApprovalStatus = ApprovalStatuses.Rejected;
            rejectedTourist.IsPublished = false;

            var unpublishedAdmin = Place.CreateAdminPlace(
                name: "Địa Điểm Chưa Xuất Bản",
                slug: "dia-diem-chua-xuat-ban",
                summary: "Bản nháp chưa xuất bản.",
                description: "Không được hiển thị công khai khi IsPublished = false.",
                address: "Tây Nha Trang",
                region: RegionType.TayNhaTrang,
                categoryId: seaCat.Id,
                createdByUserId: admin.Id,
                isPublished: false,
                isFeatured: true);

            db.Places.AddRange(
                featuredNhaTrang,
                boostedNonFeatured,
                relatedSeaNam,
                pendingTourist,
                rejectedTourist,
                unpublishedAdmin);

            await db.SaveChangesAsync();

            return new SeededFixture(
                SeaCategoryId: seaCat.Id,
                HeritageCategoryId: heritageCat.Id,
                FeaturedId: featuredNhaTrang.Id,
                BoostedBacId: boostedNonFeatured.Id,
                RelatedNamId: relatedSeaNam.Id,
                PendingId: pendingTourist.Id,
                RejectedId: rejectedTourist.Id,
                UnpublishedId: unpublishedAdmin.Id);
        }

        public async Task<int> SeedManyPublishedAsync(int count, RegionType region)
        {
            using var scope = Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var admin = new User
            {
                Username = "admin-paging",
                Email = "admin-paging@nhatrang.local",
                PasswordHash = "$2a$12$testplaceholderhashvaluenotusedforlogin00000000000000",
                FullName = "Quản trị viên",
                Role = "Admin",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            var category = new Category
            {
                Name = "Danh lam",
                Slug = "danh-lam",
                DisplayOrder = 1,
                CreatedAt = DateTime.UtcNow
            };
            db.Users.Add(admin);
            db.Categories.Add(category);
            await db.SaveChangesAsync();

            for (var i = 1; i <= count; i++)
            {
                var place = Place.CreateAdminPlace(
                    name: $"Điểm Tham Quan Số {i:D2}",
                    slug: $"diem-tham-quan-so-{i:D2}",
                    summary: $"Tóm tắt điểm tham quan số {i:D2} tại Nha Trang.",
                    description: $"Mô tả chi tiết cho điểm tham quan số {i:D2}.",
                    address: $"Số {i} Trần Phú, Nha Trang",
                    region: region,
                    categoryId: category.Id,
                    createdByUserId: admin.Id,
                    isPublished: true);
                place.CreatedAt = DateTime.UtcNow.AddMinutes(i);
                db.Places.Add(place);
            }

            await db.SaveChangesAsync();
            return category.Id;
        }
    }

    private sealed record SeededFixture(
        int SeaCategoryId,
        int HeritageCategoryId,
        int FeaturedId,
        int BoostedBacId,
        int RelatedNamId,
        int PendingId,
        int RejectedId,
        int UnpublishedId);

    private static async Task<string> ReadDecodedHtmlAsync(HttpResponseMessage response) =>
        WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

    [Fact]
    public async Task Get_DiaDiem_ReturnsOkWithPublishedPlaces_AndHidesUnapprovedOrUnpublished()
    {
        using var factory = new PublicPlacesTestFactory();
        await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/dia-diem");
        var html = await ReadDecodedHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Vịnh Nha Trang Trung Tâm", html);
        Assert.Contains("Tháp Bà Ponagar Đẩy Tin", html);
        Assert.Contains("Đảo Hòn Mun Phía Nam", html);

        Assert.DoesNotContain("Bài Review Chờ Duyệt Bí Mật", html);
        Assert.DoesNotContain("Bài Review Bị Từ Chối", html);
        Assert.DoesNotContain("Địa Điểm Chưa Xuất Bản", html);
    }

    [Fact]
    public async Task Get_DiaDiem_FilterByValidRegion_ReturnsOnlyPlacesInThatRegion()
    {
        using var factory = new PublicPlacesTestFactory();
        await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/dia-diem?region=bac-nha-trang");
        var html = await ReadDecodedHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Tháp Bà Ponagar Đẩy Tin", html);
        Assert.Contains("Khu vực: <strong class=\"text-foreground-token\">Bắc Nha Trang</strong>", html);
        Assert.DoesNotContain("Vịnh Nha Trang Trung Tâm", html);
        Assert.DoesNotContain("Đảo Hòn Mun Phía Nam", html);
        Assert.DoesNotContain("Bài Review Bị Từ Chối", html);
    }

    [Fact]
    public async Task Get_DiaDiem_WithInvalidRegion_FallsBackToAllRegionsWithoutError()
    {
        using var factory = new PublicPlacesTestFactory();
        await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/dia-diem?region=khong-hop-le");
        var html = await ReadDecodedHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Khu vực: <strong class=\"text-foreground-token\">Tất cả khu vực</strong>", html);
        Assert.Contains("Vịnh Nha Trang Trung Tâm", html);
        Assert.Contains("Tháp Bà Ponagar Đẩy Tin", html);
        Assert.Contains("Đảo Hòn Mun Phía Nam", html);
    }

    [Fact]
    public async Task Get_DiaDiem_EmptySearchResult_ShowsFriendlyEmptyStateWithResetAction()
    {
        using var factory = new PublicPlacesTestFactory();
        await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/dia-diem?keyword=khong-ton-tai-xyz-999");
        var html = await ReadDecodedHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Không tìm thấy địa điểm phù hợp", html);
        Assert.Contains("Xóa bộ lọc", html);
    }

    [Fact]
    public async Task Get_DiaDiem_Pagination_PreservesQueryParametersAndRelAttributes()
    {
        using var factory = new PublicPlacesTestFactory();
        var categoryId = await factory.SeedManyPublishedAsync(12, RegionType.NhaTrang);
        using var client = factory.CreateClient();

        var page1 = await client.GetAsync($"/dia-diem?keyword=Tham&categoryId={categoryId}&region=nha-trang&page=1");
        var html1 = await ReadDecodedHtmlAsync(page1);

        Assert.Equal(HttpStatusCode.OK, page1.StatusCode);
        Assert.Contains("rel=\"next\"", html1);
        Assert.Contains("region=nha-trang", html1);
        Assert.Contains("keyword=Tham", html1);
        Assert.Contains($"categoryId={categoryId}", html1);

        var page2 = await client.GetAsync($"/dia-diem?keyword=Tham&categoryId={categoryId}&region=nha-trang&page=2");
        var html2 = await ReadDecodedHtmlAsync(page2);

        Assert.Equal(HttpStatusCode.OK, page2.StatusCode);
        Assert.Contains("rel=\"prev\"", html2);
        Assert.Contains("Điểm Tham Quan Số 01", html2);
    }

    [Fact]
    public async Task Get_DiaDiemDetails_NonExistentOrHiddenPlace_ReturnsNotFound()
    {
        using var factory = new PublicPlacesTestFactory();
        var seeded = await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var missingResponse = await client.GetAsync("/dia-diem/999999");
        var pendingResponse = await client.GetAsync($"/dia-diem/{seeded.PendingId}");
        var rejectedResponse = await client.GetAsync($"/dia-diem/{seeded.RejectedId}");
        var unpublishedResponse = await client.GetAsync($"/dia-diem/{seeded.UnpublishedId}");

        Assert.Equal(HttpStatusCode.NotFound, missingResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, pendingResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, rejectedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unpublishedResponse.StatusCode);
    }

    [Fact]
    public async Task Get_DiaDiemDetails_PublishedPlace_ReturnsOk_IncrementsViewCount_AndShowsRelatedAndPlaceholders()
    {
        using var factory = new PublicPlacesTestFactory();
        var seeded = await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/dia-diem/{seeded.FeaturedId}");
        var html = await ReadDecodedHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Vịnh Nha Trang Trung Tâm", html);
        Assert.Contains("Đảo Hòn Mun Phía Nam", html); // địa điểm cùng loại Biển & Đảo
        Assert.Contains("Đánh giá từ du khách", html);
        // Bài chính thức của Admin không hiển thị nút Ủng hộ bài viết (chỉ bài review của du khách mới hỗ trợ donate).
        Assert.DoesNotContain("Sắp ra mắt · PR #14", html);
        Assert.DoesNotContain("Bài Review Chờ Duyệt Bí Mật", html);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var refreshed = await db.Places.AsNoTracking().SingleAsync(p => p.Id == seeded.FeaturedId);
        Assert.Equal(121, refreshed.ViewCount);
    }

    [Fact]
    public async Task Get_Home_ReturnsOk_WithBothBoostedAndFeaturedPlaces_AndHidesUnapproved()
    {
        using var factory = new PublicPlacesTestFactory();
        await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/");
        var html = await ReadDecodedHtmlAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Cả bài đang boost (IsFeatured = false) lẫn bài IsFeatured = true đều xuất hiện trên Trang chủ
        Assert.Contains("Tháp Bà Ponagar Đẩy Tin", html);
        Assert.Contains("Vịnh Nha Trang Trung Tâm", html);
        Assert.Contains("HOT", html);

        // 4 khối khu vực dẫn tới /dia-diem?region=...
        Assert.Contains("region=nha-trang", html);
        Assert.Contains("region=bac-nha-trang", html);
        Assert.Contains("region=nam-nha-trang", html);
        Assert.Contains("region=tay-nha-trang", html);

        // Không lộ bài pending/rejected/unpublished
        Assert.DoesNotContain("Bài Review Chờ Duyệt Bí Mật", html);
        Assert.DoesNotContain("Bài Review Bị Từ Chối", html);
        Assert.DoesNotContain("Địa Điểm Chưa Xuất Bản", html);
    }

    [Fact]
    public async Task PlaceService_IncrementViewCountAsync_OnlyIncrementsPublishedApprovedPlace()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, category, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var published = Place.CreateAdminPlace(
            name: "Điểm Công Khai",
            slug: "diem-cong-khai",
            summary: "S",
            description: "D",
            address: "A",
            region: RegionType.NhaTrang,
            categoryId: category.Id,
            createdByUserId: admin.Id,
            isPublished: true);
        published.ViewCount = 10;

        var pending = Place.CreateTouristReview(
            name: "Điểm Chờ Duyệt",
            slug: "diem-cho-duyet",
            summary: "S",
            description: "D",
            address: "A",
            authorName: "Du khách",
            authorEmail: null,
            rating: 5,
            region: RegionType.NhaTrang,
            categoryId: category.Id,
            createdByUserId: admin.Id);
        pending.ViewCount = 3;

        db.Places.AddRange(published, pending);
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var ok = await service.IncrementViewCountAsync(published.Id);
        var ignoredPending = await service.IncrementViewCountAsync(pending.Id);
        var ignoredMissing = await service.IncrementViewCountAsync(987654);

        Assert.True(ok);
        Assert.False(ignoredPending);
        Assert.False(ignoredMissing);

        var reloadedPublished = await db.Places.AsNoTracking().SingleAsync(p => p.Id == published.Id);
        var reloadedPending = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pending.Id);

        Assert.Equal(11, reloadedPublished.ViewCount);
        Assert.Equal(3, reloadedPending.ViewCount);
    }

    [Fact]
    public void PlaceViewModelFactory_MapsHotFlag_InvalidRegionFallback_AndCanDonateFalse()
    {
        var nowUtc = new DateTime(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var category = new Category { Id = 1, Name = "Biển & Đảo", Slug = "bien-va-dao" };

        var hotPlace = PlaceTestDbHelper.CreatePlace(
            categoryId: 1,
            userId: 1,
            name: "Điểm HOT",
            slug: "diem-hot",
            region: RegionLabels.NamNhaTrangKey,
            boostUntil: nowUtc.AddHours(2));
        hotPlace.Category = category;

        var expiredPlace = PlaceTestDbHelper.CreatePlace(
            categoryId: 1,
            userId: 1,
            name: "Điểm Hết Hạn",
            slug: "diem-het-han",
            region: RegionLabels.TayNhaTrangKey,
            boostUntil: nowUtc.AddMinutes(-1));
        expiredPlace.Category = category;

        var hotCard = NhaTrangTravel.Web.ViewModels.Places.PlaceViewModelFactory.ToCard(hotPlace, nowUtc);
        var expiredCard = NhaTrangTravel.Web.ViewModels.Places.PlaceViewModelFactory.ToCard(expiredPlace, nowUtc);
        var detail = NhaTrangTravel.Web.ViewModels.Places.PlaceViewModelFactory.ToDetailViewModel(
            hotPlace,
            new[] { expiredPlace },
            nowUtc);
        var list = NhaTrangTravel.Web.ViewModels.Places.PlaceViewModelFactory.ToListViewModel(
            new PagedResult<Place>(new[] { hotPlace }, 1, 1, PlaceQuery.DefaultPageSize),
            keyword: "  biển ",
            categoryId: 1,
            rawRegion: "khong-hop-le",
            categories: new[] { new NhaTrangTravel.Web.ViewModels.Places.CategoryOption(category.Id, category.Name, category.Slug) },
            nowUtc: nowUtc);

        Assert.True(hotCard.IsHot);
        Assert.Equal("Nam Nha Trang", hotCard.RegionLabel);
        Assert.False(expiredCard.IsHot);
        Assert.Equal("Tây Nha Trang", expiredCard.RegionLabel);
        Assert.False(detail.CanDonate);
        Assert.Single(detail.Related);
        Assert.Null(list.Region);
        Assert.Equal("Tất cả khu vực", list.ActiveRegionLabel);
        Assert.Equal("biển", list.Keyword);
    }

    [Fact]
    public async Task PlaceService_GetRegionCountsAsync_ReturnsAllFourRegions_AndExcludesPendingRejectedUnpublished()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var publishedNhaTrang = Place.CreateAdminPlace(
            name: "Biển Trần Phú",
            slug: "bien-tran-phu",
            summary: "S",
            description: "D",
            address: "A",
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id,
            isPublished: true);

        var publishedBac1 = Place.CreateAdminPlace(
            name: "Tháp Bà",
            slug: "thap-ba",
            summary: "S",
            description: "D",
            address: "A",
            region: RegionType.BacNhaTrang,
            categoryId: culture.Id,
            createdByUserId: admin.Id,
            isPublished: true);

        var publishedBac2 = Place.CreateAdminPlace(
            name: "Hòn Chồng",
            slug: "hon-chong",
            summary: "S",
            description: "D",
            address: "A",
            region: RegionType.BacNhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id,
            isPublished: true);

        var pendingNam = Place.CreateTouristReview(
            name: "Review Chờ Duyệt Nam",
            slug: "review-cho-duyet-nam",
            summary: "S",
            description: "D",
            address: "A",
            authorName: "Du khách",
            authorEmail: null,
            rating: 5,
            region: RegionType.NamNhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);

        var rejectedTay = Place.CreateTouristReview(
            name: "Review Bị Từ Chối Tây",
            slug: "review-bi-tu-choi-tay",
            summary: "S",
            description: "D",
            address: "A",
            authorName: "Du khách",
            authorEmail: null,
            rating: 2,
            region: RegionType.TayNhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        rejectedTay.ApprovalStatus = ApprovalStatuses.Rejected;
        rejectedTay.IsPublished = false;

        var unpublishedNhaTrang = Place.CreateAdminPlace(
            name: "Bản Nháp Trung Tâm",
            slug: "ban-nhap-trung-tam",
            summary: "S",
            description: "D",
            address: "A",
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id,
            isPublished: false);

        db.Places.AddRange(
            publishedNhaTrang,
            publishedBac1,
            publishedBac2,
            pendingNam,
            rejectedTay,
            unpublishedNhaTrang);
        await db.SaveChangesAsync();

        var service = new PlaceService(db);
        var counts = await service.GetRegionCountsAsync();

        Assert.Equal(4, counts.Count);
        Assert.Equal(1, counts[RegionType.NhaTrang]);
        Assert.Equal(2, counts[RegionType.BacNhaTrang]);
        Assert.Equal(0, counts[RegionType.NamNhaTrang]);
        Assert.Equal(0, counts[RegionType.TayNhaTrang]);

        var expectedTotal = await db.Places.CountAsync(p => p.IsPublished && p.ApprovalStatus == ApprovalStatuses.Approved);
        Assert.Equal(expectedTotal, counts.Values.Sum());
    }

    [Fact]
    public async Task PlaceService_GetCategoryOptionsAsync_OnlyReturnsCategoriesWithPublishedApprovedPlaces()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var emptyCategory = new Category
        {
            Name = "Danh Mục Trống",
            Slug = "danh-muc-trong",
            DisplayOrder = 3,
            CreatedAt = DateTime.UtcNow
        };
        db.Categories.Add(emptyCategory);
        await db.SaveChangesAsync();

        // beach có bài published + approved; culture chỉ có bài pending; emptyCategory không có bài nào.
        db.Places.AddRange(
            Place.CreateAdminPlace(
                name: "Vịnh Nha Trang",
                slug: "vinh-nha-trang",
                summary: "S",
                description: "D",
                address: "A",
                region: RegionType.NhaTrang,
                categoryId: beach.Id,
                createdByUserId: admin.Id,
                isPublished: true),
            Place.CreateTouristReview(
                name: "Review Chờ Duyệt Di Tích",
                slug: "review-cho-duyet-di-tich",
                summary: "S",
                description: "D",
                address: "A",
                authorName: "Du khách",
                authorEmail: null,
                rating: 4,
                region: RegionType.BacNhaTrang,
                categoryId: culture.Id,
                createdByUserId: admin.Id));
        await db.SaveChangesAsync();

        var service = new PlaceService(db);
        var options = await service.GetCategoryOptionsAsync();

        var only = Assert.Single(options);
        Assert.Equal(beach.Id, only.Id);
        Assert.Equal(beach.Name, only.Name);
    }

    [Fact]
    public async Task Get_DiaDiemDetails_DonateButton_UsesLowercaseAriaDisabled_NeverPascalCase()
    {
        using var factory = new PublicPlacesTestFactory();
        var seeded = await factory.SeedPlacesAsync();
        using var client = factory.CreateClient();

        var adminResponse = await client.GetAsync($"/dia-diem/{seeded.FeaturedId}");
        var adminRawHtml = await adminResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        Assert.DoesNotContain($"/dia-diem/{seeded.FeaturedId}/ung-ho", adminRawHtml);
        Assert.DoesNotContain("aria-disabled=\"True\"", adminRawHtml);
        Assert.DoesNotContain("aria-disabled=\"False\"", adminRawHtml);

        // Chuyển bài review khách sang trạng thái đã duyệt + xuất bản để kiểm tra nút Ủng hộ đang hoạt động.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var touristPost = await db.Places.SingleAsync(p => p.Id == seeded.PendingId);
            touristPost.ApprovalStatus = ApprovalStatuses.Approved;
            touristPost.IsPublished = true;
            await db.SaveChangesAsync();
        }

        var touristResponse = await client.GetAsync($"/dia-diem/{seeded.PendingId}");
        var touristRawHtml = await touristResponse.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, touristResponse.StatusCode);
        Assert.Contains($"/dia-diem/{seeded.PendingId}/ung-ho", touristRawHtml);
        Assert.Contains("Ủng hộ bài viết", WebUtility.HtmlDecode(touristRawHtml));
        Assert.DoesNotContain("aria-disabled=\"True\"", touristRawHtml);
        Assert.DoesNotContain("aria-disabled=\"False\"", touristRawHtml);
    }

    [Fact]
    public void PublicControllers_DoNotInjectApplicationDbContext()
    {
        var homeCtors = typeof(NhaTrangTravel.Web.Controllers.HomeController).GetConstructors();
        var placesCtors = typeof(NhaTrangTravel.Web.Controllers.PlacesController).GetConstructors();

        Assert.All(homeCtors, ctor =>
            Assert.DoesNotContain(ctor.GetParameters(), p => p.ParameterType == typeof(ApplicationDbContext)));
        Assert.All(placesCtors, ctor =>
            Assert.DoesNotContain(ctor.GetParameters(), p => p.ParameterType == typeof(ApplicationDbContext)));
    }
}
