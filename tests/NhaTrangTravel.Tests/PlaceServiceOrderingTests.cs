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

        Assert.Equal(
            new[]
            {
                "boosted-featured",   // active boost + featured
                "boosted-active",     // active boost + not featured
                "featured-null-boost",// not boosted + featured
                "normal-newest",      // not boosted + not featured, newest (-1h)
                "expired-boost",      // expired boost (-1s) treated as non-boosted (-1d)
                "expired-now",        // BoostUntil == nowUtc treated as expired (-2d)
                "normal-oldest"       // oldest (-20d)
            },
            result.Items.Select(p => p.Slug).ToArray());
    }

    [Fact]
    public async Task DonationConfirm_PromotesTouristPostToTopOfPagedAndHome_AndDropsBackAfterBoostExpires()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new Microsoft.Extensions.Caching.Memory.MemoryCache(
            new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var startUtc = new DateTime(2026, 8, 1, 10, 0, 0, DateTimeKind.Utc);

        var featuredAdminPlace = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Vịnh Nha Trang Nổi Bật", "vinh-nha-trang-noi-bat",
            ownerType: NhaTrangTravel.Web.Models.OwnerTypes.Admin,
            isFeatured: true,
            createdAt: startUtc.AddDays(-1));

        var touristReview = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Review Hòn Mun Du Khách", "review-hon-mun-du-khach",
            ownerType: NhaTrangTravel.Web.Models.OwnerTypes.Tourist,
            approvalStatus: NhaTrangTravel.Web.Models.ApprovalStatuses.Approved,
            isPublished: true,
            isFeatured: false,
            createdAt: startUtc.AddDays(-10));

        db.Places.AddRange(featuredAdminPlace, touristReview);
        await db.SaveChangesAsync();

        var activeTime = new FixedTimeProvider(new DateTimeOffset(startUtc));
        var placeServiceActive = new PlaceService(db, activeTime);

        // Trước khi xác nhận ủng hộ: bài nổi bật của Admin đứng trước; bài review du khách chưa có trên khối nổi bật trang chủ.
        var beforePaged = await placeServiceActive.GetPagedAsync(new PlaceQuery { PageSize = 10 });
        Assert.Equal(new[] { "vinh-nha-trang-noi-bat", "review-hon-mun-du-khach" }, beforePaged.Items.Select(p => p.Slug).ToArray());
        var beforeHome = await placeServiceActive.GetFeaturedForHomeAsync(6);
        Assert.Equal(new[] { "vinh-nha-trang-noi-bat" }, beforeHome.Select(p => p.Slug).ToArray());

        // Admin xác nhận gói 30.000đ (+7 ngày).
        var donationService = new DonationService(
            db,
            cache,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DonationService>.Instance,
            activeTime);
        var pending = await donationService.CreatePendingRequestAsync(touristReview.Id, 30_000, "Khách", CancellationToken.None);
        Assert.True(await donationService.ConfirmAsync(pending.Id, "admin", CancellationToken.None));

        // Khi còn hạn boost: bài review nhảy lên vị trí đầu tiên trên cả danh sách và trang chủ.
        var boostedPaged = await placeServiceActive.GetPagedAsync(new PlaceQuery { PageSize = 10 });
        Assert.Equal(new[] { "review-hon-mun-du-khach", "vinh-nha-trang-noi-bat" }, boostedPaged.Items.Select(p => p.Slug).ToArray());
        var boostedHome = await placeServiceActive.GetFeaturedForHomeAsync(6);
        Assert.Equal(new[] { "review-hon-mun-du-khach", "vinh-nha-trang-noi-bat" }, boostedHome.Select(p => p.Slug).ToArray());

        // Sau khi hết hạn 7 ngày (+1 phút): bài review tự quay về vị trí thường và rời khỏi khối nổi bật trang chủ.
        var expiredTime = new FixedTimeProvider(new DateTimeOffset(startUtc.AddDays(7).AddMinutes(1)));
        var placeServiceExpired = new PlaceService(db, expiredTime);

        var expiredPaged = await placeServiceExpired.GetPagedAsync(new PlaceQuery { PageSize = 10 });
        Assert.Equal(new[] { "vinh-nha-trang-noi-bat", "review-hon-mun-du-khach" }, expiredPaged.Items.Select(p => p.Slug).ToArray());
        var expiredHome = await placeServiceExpired.GetFeaturedForHomeAsync(6);
        Assert.Equal(new[] { "vinh-nha-trang-noi-bat" }, expiredHome.Select(p => p.Slug).ToArray());
    }
}
