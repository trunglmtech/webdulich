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
}
