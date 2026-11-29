using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class PlaceServiceVisibilityTests
{
    [Fact]
    public async Task GetPagedAsync_OnlyReturnsPublishedAndApprovedPlaces()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        db.Places.AddRange(
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Admin Public", "admin-public",
                ownerType: OwnerTypes.Admin, approvalStatus: ApprovalStatuses.Approved, isPublished: true),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Tourist Approved Public", "tourist-approved",
                ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Approved, isPublished: true),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Admin Draft", "admin-draft",
                ownerType: OwnerTypes.Admin, approvalStatus: ApprovalStatuses.Approved, isPublished: false),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Tourist Pending", "tourist-pending",
                ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Pending, isPublished: false),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Tourist Pending Corrupt Published", "tourist-pending-published",
                ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Pending, isPublished: true),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Tourist Rejected", "tourist-rejected",
                ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Rejected, isPublished: false),
            PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Tourist Rejected Corrupt Published", "tourist-rejected-published",
                ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Rejected, isPublished: true));
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var result = await service.GetPagedAsync(new PlaceQuery(), CancellationToken.None);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(
            new[] { "admin-public", "tourist-approved" },
            result.Items.Select(p => p.Slug).OrderBy(s => s).ToArray());
    }

    [Fact]
    public async Task GetPublishedByIdAsync_ReturnsNullForPendingRejectedOrUnpublished_AndDoesNotIncrementViewCount()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var published = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Public", "public",
            approvalStatus: ApprovalStatuses.Approved, isPublished: true, viewCount: 42);
        var pending = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Pending", "pending",
            ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Pending, isPublished: false);
        var rejected = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Rejected", "rejected",
            ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Rejected, isPublished: false);
        var unpublished = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Unpublished", "unpublished",
            approvalStatus: ApprovalStatuses.Approved, isPublished: false);

        db.Places.AddRange(published, pending, rejected, unpublished);
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var found = await service.GetPublishedByIdAsync(published.Id, CancellationToken.None);
        Assert.NotNull(found);
        Assert.Equal("public", found.Slug);
        Assert.NotNull(found.Category);
        Assert.Equal(42, found.ViewCount);

        var persistedViewCount = db.Places.Single(p => p.Id == published.Id).ViewCount;
        Assert.Equal(42, persistedViewCount);

        Assert.Null(await service.GetPublishedByIdAsync(pending.Id, CancellationToken.None));
        Assert.Null(await service.GetPublishedByIdAsync(rejected.Id, CancellationToken.None));
        Assert.Null(await service.GetPublishedByIdAsync(unpublished.Id, CancellationToken.None));
        Assert.Null(await service.GetPublishedByIdAsync(999999, CancellationToken.None));
    }

    [Fact]
    public async Task GetRelatedAsync_ReturnsOnlyPublishedApprovedInSameCategoryExcludingSelf()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var current = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Vịnh Nha Trang", "vinh-nha-trang");
        var related1 = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Hòn Mun", "hon-mun");
        var related2 = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Bãi Dài", "bai-dai");
        var pendingSameCat = PlaceTestDbHelper.CreatePlace(beach.Id, admin.Id, "Review chờ duyệt", "review-pending",
            ownerType: OwnerTypes.Tourist, approvalStatus: ApprovalStatuses.Pending, isPublished: false);
        var otherCat = PlaceTestDbHelper.CreatePlace(culture.Id, admin.Id, "Chùa Long Sơn", "chua-long-son");

        db.Places.AddRange(current, related1, related2, pendingSameCat, otherCat);
        await db.SaveChangesAsync();

        var service = new PlaceService(db);

        var related = await service.GetRelatedAsync(current.Id, 5, CancellationToken.None);

        Assert.Equal(2, related.Count);
        Assert.DoesNotContain(related, p => p.Id == current.Id);
        Assert.All(related, p => Assert.Equal(beach.Id, p.CategoryId));
        Assert.Equal(
            new[] { "bai-dai", "hon-mun" },
            related.Select(p => p.Slug).OrderBy(s => s).ToArray());

        Assert.Empty(await service.GetRelatedAsync(pendingSameCat.Id, 5, CancellationToken.None));
        Assert.Empty(await service.GetRelatedAsync(current.Id, 0, CancellationToken.None));
    }
}
