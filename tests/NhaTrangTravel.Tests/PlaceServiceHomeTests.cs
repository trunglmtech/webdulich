using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class PlaceServiceHomeTests
{
    [Fact]
    public async Task GetFeaturedForHomeAsync_ReturnsBoostedAndFeaturedInPriorityOrder_ExcludesNormalExpiredAndUnpublished()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var nowUtc = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

        var boostedTouristReview = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Review HOT của khách", "boosted-tourist",
            ownerType: OwnerTypes.Tourist,
            approvalStatus: ApprovalStatuses.Approved,
            isPublished: true,
            isFeatured: false,
            boostUntil: nowUtc.AddDays(7),
            createdAt: nowUtc.AddDays(-2));

        var featuredPlace = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Vịnh Nha Trang", "featured-place",
            isFeatured: true,
            boostUntil: null,
            createdAt: nowUtc.AddDays(-1));

        var expiredBoostNotFeatured = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Hết hạn boost", "expired-boost",
            isFeatured: false,
            boostUntil: nowUtc.AddMinutes(-5),
            createdAt: nowUtc);

        var normalPlace = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Địa điểm thường", "normal-place",
            isFeatured: false,
            boostUntil: null,
            createdAt: nowUtc);

        var pendingBoosted = PlaceTestDbHelper.CreatePlace(
            beach.Id, admin.Id, "Chờ duyệt nhưng có boost", "pending-boosted",
            ownerType: OwnerTypes.Tourist,
            approvalStatus: ApprovalStatuses.Pending,
            isPublished: false,
            isFeatured: true,
            boostUntil: nowUtc.AddDays(30),
            createdAt: nowUtc);

        db.Places.AddRange(
            normalPlace,
            featuredPlace,
            expiredBoostNotFeatured,
            boostedTouristReview,
            pendingBoosted);
        await db.SaveChangesAsync();

        var service = new PlaceService(db, new FixedTimeProvider(nowUtc));

        var homeItems = await service.GetFeaturedForHomeAsync(6, CancellationToken.None);

        // Địa điểm không còn cơ chế boost (đã chuyển sang Articles): chỉ trả địa điểm IsFeatured = true.
        Assert.Equal(
            new[] { "featured-place" },
            homeItems.Select(p => p.Slug).ToArray());

        var limited = await service.GetFeaturedForHomeAsync(1, CancellationToken.None);
        Assert.Single(limited);
        Assert.Equal("featured-place", limited[0].Slug);

        Assert.Empty(await service.GetFeaturedForHomeAsync(0, CancellationToken.None));
    }
}
