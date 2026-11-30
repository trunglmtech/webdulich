using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class ReviewServiceTests
{
    private static ApplicationDbContext CreateDbContext(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<(User User1, User User2, Place PublishedPlace, Place UnpublishedPlace)> SeedBaseAsync(
        ApplicationDbContext db)
    {
        var user1 = new User
        {
            Username = "tourist1",
            Email = "tourist1@example.com",
            PasswordHash = "hash",
            FullName = "Nguyễn Văn An",
            Role = "User",
            IsActive = true
        };
        var user2 = new User
        {
            Username = "tourist2",
            Email = "tourist2@example.com",
            PasswordHash = "hash",
            FullName = "",
            Role = "User",
            IsActive = true
        };
        var category = new Category
        {
            Name = "Biển đảo",
            Slug = "bien-dao",
            DisplayOrder = 1
        };

        db.Users.AddRange(user1, user2);
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        var publishedPlace = new Place
        {
            Name = "Bãi biển Trần Phú",
            Slug = "bai-bien-tran-phu",
            Summary = "Bãi biển trung tâm Nha Trang.",
            Description = "Mô tả chi tiết bãi biển Trần Phú.",
            Address = "Đường Trần Phú, Nha Trang",
            Region = RegionLabels.NhaTrangKey,
            OwnerType = OwnerTypes.Admin,
            ApprovalStatus = ApprovalStatuses.Approved,
            IsPublished = true,
            CategoryId = category.Id,
            CreatedByUserId = user1.Id
        };

        var unpublishedPlace = new Place
        {
            Name = "Địa điểm nháp",
            Slug = "dia-diem-nhap",
            Summary = "Chưa công khai.",
            Description = "Nội dung nháp.",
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

        return (user1, user2, publishedPlace, unpublishedPlace);
    }

    [Fact]
    public async Task CreateOrUpdateAsync_ValidInput_CreatesAndAppearsImmediately()
    {
        await using var db = CreateDbContext();
        var (user1, _, place, _) = await SeedBaseAsync(db);
        var service = new ReviewService(db, NullLogger<ReviewService>.Instance);

        var result = await service.CreateOrUpdateAsync(place.Id, user1.Id, 5, "  Cảnh biển tuyệt đẹp!  ");

        Assert.Equal(ReviewSubmitStatus.Created, result.Status);
        Assert.NotNull(result.Review);
        Assert.Equal(5, result.Review!.Rating);
        Assert.Equal("Cảnh biển tuyệt đẹp!", result.Review.Comment);

        var items = await service.GetForPlaceAsync(place.Id);
        Assert.Single(items);
        Assert.Equal("Nguyễn Văn An", items[0].ReviewerDisplayName);
        Assert.DoesNotContain("tourist1@example.com", items[0].ReviewerDisplayName);
    }

    [Fact]
    public async Task CreateOrUpdateAsync_SecondSubmissionSameUser_UpdatesExistingAndKeepsCountOne()
    {
        await using var db = CreateDbContext();
        var (user1, _, place, _) = await SeedBaseAsync(db);
        var service = new ReviewService(db, NullLogger<ReviewService>.Instance);

        var first = await service.CreateOrUpdateAsync(place.Id, user1.Id, 4, "Lần 1");
        var second = await service.CreateOrUpdateAsync(place.Id, user1.Id, 5, "Lần 2 cập nhật");

        Assert.Equal(ReviewSubmitStatus.Created, first.Status);
        Assert.Equal(ReviewSubmitStatus.Updated, second.Status);
        Assert.Equal(first.Review!.Id, second.Review!.Id);
        Assert.Equal(5, second.Review.Rating);
        Assert.Equal("Lần 2 cập nhật", second.Review.Comment);
        Assert.NotNull(second.Review.UpdatedAt);

        var summary = await service.GetSummaryAsync(place.Id);
        Assert.Equal(1, summary.Count);
        Assert.Equal(5.0, summary.Average);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public async Task CreateOrUpdateAsync_InvalidRating_ReturnsInvalidRatingAndDoesNotPersist(int invalidRating)
    {
        await using var db = CreateDbContext();
        var (user1, _, place, _) = await SeedBaseAsync(db);
        var service = new ReviewService(db, NullLogger<ReviewService>.Instance);

        var result = await service.CreateOrUpdateAsync(place.Id, user1.Id, invalidRating, "Test");

        Assert.Equal(ReviewSubmitStatus.InvalidRating, result.Status);
        Assert.Empty(db.Reviews);
    }

    [Fact]
    public async Task CreateOrUpdateAsync_CommentOver1000Chars_ReturnsCommentTooLong()
    {
        await using var db = CreateDbContext();
        var (user1, _, place, _) = await SeedBaseAsync(db);
        var service = new ReviewService(db, NullLogger<ReviewService>.Instance);
        var tooLongComment = new string('a', 1001);

        var result = await service.CreateOrUpdateAsync(place.Id, user1.Id, 4, tooLongComment);

        Assert.Equal(ReviewSubmitStatus.CommentTooLong, result.Status);
        Assert.Empty(db.Reviews);
    }

    [Fact]
    public async Task CreateOrUpdateAsync_NonExistentOrUnpublishedPlace_ReturnsPlaceNotFound()
    {
        await using var db = CreateDbContext();
        var (user1, _, _, unpublishedPlace) = await SeedBaseAsync(db);
        var service = new ReviewService(db, NullLogger<ReviewService>.Instance);

        var notFound = await service.CreateOrUpdateAsync(99999, user1.Id, 5, "Test");
        var unpublished = await service.CreateOrUpdateAsync(unpublishedPlace.Id, user1.Id, 5, "Test");

        Assert.Equal(ReviewSubmitStatus.PlaceNotFound, notFound.Status);
        Assert.Equal(ReviewSubmitStatus.PlaceNotFound, unpublished.Status);
        Assert.Empty(db.Reviews);
    }

    [Fact]
    public async Task DeleteOwnAsync_OwnReviewSucceeds_OtherUserReviewReturnsFalse()
    {
        await using var db = CreateDbContext();
        var (user1, user2, place, _) = await SeedBaseAsync(db);
        var service = new ReviewService(db, NullLogger<ReviewService>.Instance);

        var created = await service.CreateOrUpdateAsync(place.Id, user1.Id, 5, "Đánh giá của user1");
        var reviewId = created.Review!.Id;

        var otherUserDelete = await service.DeleteOwnAsync(place.Id, reviewId, user2.Id);
        Assert.False(otherUserDelete);
        Assert.Equal(1, await db.Reviews.CountAsync());

        var wrongPlaceDelete = await service.DeleteOwnAsync(place.Id + 999, reviewId, user1.Id);
        Assert.False(wrongPlaceDelete);
        Assert.Equal(1, await db.Reviews.CountAsync());

        var ownDelete = await service.DeleteOwnAsync(place.Id, reviewId, user1.Id);
        Assert.True(ownDelete);
        Assert.Equal(0, await db.Reviews.CountAsync());
    }

    [Fact]
    public async Task GetSummaryAsync_And_GetSummariesForPlacesAsync_ComputeAccurateAverages()
    {
        await using var db = CreateDbContext();
        var (user1, user2, place, _) = await SeedBaseAsync(db);
        var service = new ReviewService(db, NullLogger<ReviewService>.Instance);

        await service.CreateOrUpdateAsync(place.Id, user1.Id, 5, "Rất tốt");
        await service.CreateOrUpdateAsync(place.Id, user2.Id, 3, "Bình thường");

        var summary = await service.GetSummaryAsync(place.Id);
        Assert.Equal(2, summary.Count);
        Assert.Equal(4.0, summary.Average);

        var batch = await service.GetSummariesForPlacesAsync(new[] { place.Id, 99999 });
        Assert.True(batch.ContainsKey(place.Id));
        Assert.Equal(4.0, batch[place.Id].Average);
        Assert.Equal(2, batch[place.Id].Count);
        Assert.False(batch.ContainsKey(99999));

        var items = await service.GetForPlaceAsync(place.Id);
        Assert.Equal(2, items.Count);
        // user2 has empty FullName -> falls back to Username
        Assert.Contains(items, i => i.UserId == user2.Id && i.ReviewerDisplayName == "tourist2");
    }

    [Fact]
    public async Task CreateOrUpdateAsync_ConcurrentInsertUniqueViolation_RetriesWithUpdateWithoutDuplicate()
    {
        var dbName = Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;

        int placeId;
        int userId;
        await using (var seedDb = new ApplicationDbContext(options))
        {
            var (user1, _, place, _) = await SeedBaseAsync(seedDb);
            placeId = place.Id;
            userId = user1.Id;
        }

        await using var raceDb = new ConcurrentInsertSimulatingDbContext(options, placeId, userId);
        var service = new ReviewService(raceDb, NullLogger<ReviewService>.Instance);

        var result = await service.CreateOrUpdateAsync(placeId, userId, 5, "Bản ghi thắng race");

        Assert.Equal(ReviewSubmitStatus.Updated, result.Status);
        Assert.Equal(5, result.Review!.Rating);
        Assert.Equal("Bản ghi thắng race", result.Review.Comment);

        await using var verifyDb = new ApplicationDbContext(options);
        var allReviews = await verifyDb.Reviews.Where(r => r.PlaceId == placeId && r.UserId == userId).ToListAsync();
        Assert.Single(allReviews);
        Assert.Equal(5, allReviews[0].Rating);
        Assert.Equal("Bản ghi thắng race", allReviews[0].Comment);
    }

    /// <summary>
    /// Mô phỏng race condition: khi SaveChangesAsync lần đầu chạy nhánh INSERT, một request khác vừa chèn
    /// xong bản ghi (PlaceId, UserId) vào DB và SQL Server ném DbUpdateException vi phạm UQ_Reviews_Place_User.
    /// </summary>
    private sealed class ConcurrentInsertSimulatingDbContext : ApplicationDbContext
    {
        private readonly DbContextOptions<ApplicationDbContext> _options;
        private readonly int _placeId;
        private readonly int _userId;
        private bool _simulated;

        public ConcurrentInsertSimulatingDbContext(
            DbContextOptions<ApplicationDbContext> options,
            int placeId,
            int userId)
            : base(options)
        {
            _options = options;
            _placeId = placeId;
            _userId = userId;
        }

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (!_simulated && ChangeTracker.Entries<Review>().Any(e => e.State == EntityState.Added))
            {
                _simulated = true;

                await using (var competingDb = new ApplicationDbContext(_options))
                {
                    competingDb.Reviews.Add(new Review
                    {
                        PlaceId = _placeId,
                        UserId = _userId,
                        Rating = 3,
                        Comment = "Request đồng thời chèn trước",
                        CreatedAt = DateTime.UtcNow
                    });
                    await competingDb.SaveChangesAsync(cancellationToken);
                }

                throw new DbUpdateException(
                    "Cannot insert duplicate key row in object 'dbo.Reviews' with unique index 'UQ_Reviews_Place_User'.",
                    new InvalidOperationException("Violation of UNIQUE KEY constraint 'UQ_Reviews_Place_User'."));
            }

            return await base.SaveChangesAsync(cancellationToken);
        }
    }
}
