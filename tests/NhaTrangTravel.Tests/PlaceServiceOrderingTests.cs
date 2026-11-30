using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Infrastructure;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class PlaceServiceOrderingTests
{
    [Fact]
    public async Task GetPagedAsync_OrdersActiveBoostFirst_ThenFeatured_ThenNewest_IgnoringNullAndExpiredBoost()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var nowUtc = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

        var boostedOldNotFeatured = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Boosted Active", "boosted-active",
            isFeatured: false,
            boostUntil: nowUtc.AddDays(5),
            createdAt: nowUtc.AddDays(-30));

        var boostedAndFeatured = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Boosted And Featured", "boosted-featured",
            isFeatured: true,
            boostUntil: nowUtc.AddDays(1),
            createdAt: nowUtc.AddDays(-10));

        var expiredBoostNotFeatured = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Expired Boost", "expired-boost",
            isFeatured: false,
            boostUntil: nowUtc.AddSeconds(-1),
            createdAt: nowUtc.AddDays(-1));

        var expiredExactlyNow = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Expired Exactly Now", "expired-now",
            isFeatured: false,
            boostUntil: nowUtc,
            createdAt: nowUtc.AddDays(-2));

        var featuredNullBoost = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Featured Null Boost", "featured-null-boost",
            isFeatured: true,
            boostUntil: null,
            createdAt: nowUtc.AddDays(-5));

        var normalNewest = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Normal Newest", "normal-newest",
            isFeatured: false,
            boostUntil: null,
            createdAt: nowUtc.AddHours(-1));

        var normalOldest = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Normal Oldest", "normal-oldest",
            isFeatured: false,
            boostUntil: null,
            createdAt: nowUtc.AddDays(-20));

        db.Places.AddRange(
            normalOldest,
            expiredBoostNotFeatured,
            featuredNullBoost,
            boostedOldNotFeatured,
            normalNewest,
            expiredExactlyNow,
            boostedAndFeatured);
        await db.SaveChangesAsync();

        var service = new PlaceService(db, new FixedTimeProvider(nowUtc));

        var result = await service.GetPagedAsync(new PlaceQuery { PageSize = 20 }, CancellationToken.None);

        // Địa điểm không còn sắp xếp theo BoostUntil (cột legacy); chỉ ưu tiên IsFeatured -> CreatedAt desc -> Id desc.
        Assert.Equal(
            new[]
            {
                "featured-null-boost",// featured, newer (-3d)
                "boosted-featured",   // featured, older (-5d)
                "normal-newest",      // not featured, newest (-1h)
                "expired-boost",      // not featured (-1d)
                "expired-now",        // not featured (-2d)
                "normal-oldest",      // not featured (-20d)
                "boosted-active"      // not featured (-30d, legacy boost ignored)
            },
            result.Items.Select(p => p.Slug).ToArray());
    }

    [Fact]
    public async Task DonationConfirm_PromotesArticleToTopOfPublished_AndDropsBackAfterBoostExpires()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new Microsoft.Extensions.Caching.Memory.MemoryCache(
            new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var startUtc = new DateTime(2026, 8, 1, 10, 0, 0, DateTimeKind.Utc);

        var featuredArticle = new Article
        {
            Title = "Cẩm nang Nha Trang Nổi Bật",
            Slug = "cam-nang-nha-trang-noi-bat",
            Summary = "Bài viết nổi bật.",
            Content = "Nội dung chi tiết cẩm nang du lịch Nha Trang nổi bật cho du khách.",
            Region = RegionLabels.NhaTrangKey,
            CategoryId = beach.Id,
            AuthorName = "Admin",
            Status = ArticleStatuses.Approved,
            IsFeatured = true,
            CreatedAt = startUtc.AddDays(-1)
        };

        var communityArticle = new Article
        {
            Title = "Review Hòn Mun Du Khách",
            Slug = "review-hon-mun-du-khach",
            Summary = "Trải nghiệm Hòn Mun.",
            Content = "Nội dung chi tiết trải nghiệm lặn ngắm san hô Hòn Mun của du khách.",
            Region = RegionLabels.NamNhaTrangKey,
            CategoryId = beach.Id,
            AuthorName = "Khách du lịch",
            Status = ArticleStatuses.Approved,
            IsFeatured = false,
            CreatedAt = startUtc.AddDays(-10)
        };

        db.Articles.AddRange(featuredArticle, communityArticle);
        await db.SaveChangesAsync();

        var activeTime = new FixedTimeProvider(new DateTimeOffset(startUtc));
        var articleService = new ArticleService(
            db,
            new NoOpSlugService(),
            new NoOpFileUploadService(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ArticleService>.Instance);

        // Trước khi xác nhận ủng hộ: bài nổi bật đứng trước bài thường.
        var before = await articleService.GetPublishedAsync(new ArticleQuery { Page = 1, PageSize = 10 });
        Assert.Equal(new[] { "cam-nang-nha-trang-noi-bat", "review-hon-mun-du-khach" }, before.Items.Select(a => a.Slug).ToArray());

        // Admin xác nhận gói 30.000đ (+7 ngày) với thời điểm hiện tại.
        var donationService = new DonationService(
            db,
            cache,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DonationService>.Instance,
            TimeProvider.System);
        var pending = await donationService.CreatePendingRequestAsync(communityArticle.Id, 30_000, "Khách", CancellationToken.None);
        Assert.True(await donationService.ConfirmAsync(pending.Id, "admin", CancellationToken.None));

        // Khi còn hạn boost: bài viết cộng đồng nhảy lên vị trí đầu tiên.
        var boosted = await articleService.GetPublishedAsync(new ArticleQuery { Page = 1, PageSize = 10 });
        Assert.Equal(new[] { "review-hon-mun-du-khach", "cam-nang-nha-trang-noi-bat" }, boosted.Items.Select(a => a.Slug).ToArray());

        // Giả lập boost đã hết hạn: bài viết tự quay về vị trí sau bài nổi bật.
        var tracked = await db.Articles.SingleAsync(a => a.Id == communityArticle.Id);
        tracked.BoostUntil = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        var expired = await articleService.GetPublishedAsync(new ArticleQuery { Page = 1, PageSize = 10 });
        Assert.Equal(new[] { "cam-nang-nha-trang-noi-bat", "review-hon-mun-du-khach" }, expired.Items.Select(a => a.Slug).ToArray());
    }

    private sealed class NoOpSlugService : ISlugService
    {
        public string Slugify(string input) => input;
        public Task<string> GenerateUniquePlaceSlugAsync(string title, CancellationToken ct = default) => Task.FromResult(title);
        public Task<string> GenerateUniqueArticleSlugAsync(string title, CancellationToken ct = default) => Task.FromResult(title);
    }

    private sealed class NoOpFileUploadService : IFileUploadService
    {
        public Task<FileUploadResult> SavePlaceImageAsync(Microsoft.AspNetCore.Http.IFormFile file, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public bool TryDeleteUploadedFile(string? relativeUrl) => true;
    }
}
