using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class DonationServiceTests
{
    private sealed class MutableTimeProvider(DateTimeOffset initialUtc) : TimeProvider
    {
        private DateTimeOffset _utcNow = initialUtc;

        public override DateTimeOffset GetUtcNow() => _utcNow;

        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    private static async Task<(Article Approved, Article Pending, Article Rejected)>
        SeedArticlesAsync(ApplicationDbContext db)
    {
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var approved = new Article
        {
            Title = "Kinh nghiệm lặn ngắm san hô Hòn Mun",
            Slug = "kinh-nghiem-lan-ngam-san-ho-hon-mun",
            Summary = "Trải nghiệm lặn biển tuyệt vời tại Hòn Mun Nha Trang.",
            Content = "Nội dung chi tiết trải nghiệm lặn ngắm san hô tại Hòn Mun Nha Trang cho du khách.",
            Region = RegionLabels.NamNhaTrangKey,
            CategoryId = beach.Id,
            AuthorName = "Nguyễn Minh Anh",
            Status = ArticleStatuses.Approved,
            CreatedAt = DateTime.UtcNow
        };

        var pending = new Article
        {
            Title = "Bài viết đang chờ duyệt",
            Slug = "bai-viet-dang-cho-duyet",
            Summary = "Bài viết chưa được duyệt.",
            Content = "Nội dung bài viết đang chờ quản trị viên kiểm duyệt trước khi hiển thị.",
            Region = RegionLabels.NhaTrangKey,
            CategoryId = beach.Id,
            AuthorName = "Trần Văn B",
            Status = ArticleStatuses.Pending,
            CreatedAt = DateTime.UtcNow
        };

        var rejected = new Article
        {
            Title = "Bài viết đã bị từ chối",
            Slug = "bai-viet-da-bi-tu-choi",
            Summary = "Bài viết bị từ chối.",
            Content = "Nội dung bài viết không đạt tiêu chuẩn kiểm duyệt cộng đồng Nha Trang.",
            Region = RegionLabels.BacNhaTrangKey,
            CategoryId = beach.Id,
            AuthorName = "Lê Thị C",
            Status = ArticleStatuses.Rejected,
            CreatedAt = DateTime.UtcNow
        };

        db.Articles.AddRange(approved, pending, rejected);
        await db.SaveChangesAsync();

        return (approved, pending, rejected);
    }

    [Fact]
    public async Task CreatePendingRequestAsync_ValidApprovedArticle_AddsToCacheWithoutChangingDatabase()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var nowUtc = new DateTimeOffset(2026, 7, 1, 10, 0, 0, TimeSpan.Zero);
        var (approved, _, _) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance, new FixedTimeProvider(nowUtc));

        var created = await service.CreatePendingRequestAsync(approved.Id, 50_000, "  Trần Minh  ", CancellationToken.None);

        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(approved.Id, created.ArticleId);
        Assert.Equal(approved.Title, created.ArticleTitle);
        Assert.Equal(approved.Slug, created.ArticleSlug);
        Assert.Equal(50_000, created.AmountVnd);
        Assert.Equal(15, created.Days);
        Assert.Equal("Trần Minh", created.DonorName);
        Assert.Equal(nowUtc.UtcDateTime, created.CreatedAtUtc);
        Assert.False(string.IsNullOrWhiteSpace(created.ReferenceCode));

        var pending = await service.GetPendingAsync(CancellationToken.None);
        var item = Assert.Single(pending);
        Assert.Equal(created.Id, item.Id);
        Assert.Equal(created.ReferenceCode, item.ReferenceCode);

        // Chưa xác nhận -> CSDL không thay đổi.
        var articleInDb = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == approved.Id);
        Assert.Equal(0m, articleInDb.DonationTotal);
        Assert.Null(articleInDb.BoostUntil);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-30_000)]
    [InlineData(10_000)]
    [InlineData(75_000)]
    [InlineData(300_000)]
    public async Task CreatePendingRequestAsync_InvalidAmount_ThrowsArgumentExceptionAndDoesNotQueue(int invalidAmount)
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (approved, _, _) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreatePendingRequestAsync(approved.Id, invalidAmount, "Khách", CancellationToken.None));

        Assert.Empty(await service.GetPendingAsync(CancellationToken.None));
    }

    [Fact]
    public async Task CreatePendingRequestAsync_NonApprovedOrMissingArticles_ThrowsInvalidOperationException()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (_, pending, rejected) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreatePendingRequestAsync(pending.Id, 30_000, "Khách", CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreatePendingRequestAsync(rejected.Id, 30_000, "Khách", CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreatePendingRequestAsync(999_999, 30_000, "Khách", CancellationToken.None));

        Assert.Empty(await service.GetPendingAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ConfirmAsync_ValidRequest_UpdatesDonationTotalAndBoostUntil_AndRemovesFromCache()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var nowUtc = new DateTimeOffset(2026, 7, 1, 8, 30, 0, TimeSpan.Zero);
        var (approved, _, _) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance, new FixedTimeProvider(nowUtc));
        var req = await service.CreatePendingRequestAsync(approved.Id, 50_000, "Minh", CancellationToken.None);

        var confirmed = await service.ConfirmAsync(req.Id, "admin", CancellationToken.None);

        Assert.True(confirmed);
        Assert.Empty(await service.GetPendingAsync(CancellationToken.None));

        var updated = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == approved.Id);
        Assert.Equal(50_000m, updated.DonationTotal);
        Assert.Equal(nowUtc.UtcDateTime.AddDays(15), updated.BoostUntil);
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public async Task ConfirmAsync_CumulativeDonations_SumsTotalAndExtendsFromExistingBoostUntil()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.Zero));
        var (approved, _, _) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance, clock);

        // Lần 1: 50.000đ -> +15 ngày (đến 2026-07-16 09:00 UTC)
        var req1 = await service.CreatePendingRequestAsync(approved.Id, 50_000, "Khách 1", CancellationToken.None);
        Assert.True(await service.ConfirmAsync(req1.Id, "admin", CancellationToken.None));

        // 2 ngày sau (khi boost cũ vẫn còn 13 ngày), khách ủng hộ thêm 30.000đ (+7 ngày).
        clock.Advance(TimeSpan.FromDays(2));
        var req2 = await service.CreatePendingRequestAsync(approved.Id, 30_000, "Khách 2", CancellationToken.None);
        Assert.True(await service.ConfirmAsync(req2.Id, "admin", CancellationToken.None));

        var updated = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == approved.Id);
        Assert.Equal(80_000m, updated.DonationTotal);
        // Phải cộng nối tiếp vào hạn cũ (2026-07-16 + 7 = 2026-07-23), KHÔNG reset về (2026-07-03 + 7 = 2026-07-10).
        Assert.Equal(new DateTime(2026, 7, 23, 9, 0, 0, DateTimeKind.Utc), updated.BoostUntil);
    }

    [Fact]
    public async Task ConfirmAsync_WhenExistingBoostIsExpired_StartsNewBoostFromNowInsteadOfPast()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var nowUtc = new DateTimeOffset(2026, 7, 20, 12, 0, 0, TimeSpan.Zero);
        var (approved, _, _) = await SeedArticlesAsync(db);

        // Giả lập bài từng được boost nhưng đã hết hạn 5 ngày trước.
        approved.DonationTotal = 30_000m;
        approved.BoostUntil = nowUtc.UtcDateTime.AddDays(-5);
        await db.SaveChangesAsync();

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance, new FixedTimeProvider(nowUtc));
        var req = await service.CreatePendingRequestAsync(approved.Id, 100_000, "Khách mới", CancellationToken.None);

        Assert.True(await service.ConfirmAsync(req.Id, "admin", CancellationToken.None));

        var updated = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == approved.Id);
        Assert.Equal(130_000m, updated.DonationTotal);
        // Hạn mới phải = now + 30 ngày (2026-08-19), KHÔNG cộng vào quá khứ (2026-07-15 + 30 = 2026-08-14).
        Assert.Equal(nowUtc.UtcDateTime.AddDays(30), updated.BoostUntil);
    }

    [Fact]
    public async Task ConfirmAsync_SecondCallWithSameRequestId_ReturnsFalseAndDoesNotDoubleApply()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var nowUtc = new DateTimeOffset(2026, 7, 5, 10, 0, 0, TimeSpan.Zero);
        var (approved, _, _) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance, new FixedTimeProvider(nowUtc));
        var req = await service.CreatePendingRequestAsync(approved.Id, 200_000, "Khách", CancellationToken.None);

        var firstResult = await service.ConfirmAsync(req.Id, "admin-1", CancellationToken.None);
        var secondResult = await service.ConfirmAsync(req.Id, "admin-2", CancellationToken.None);

        Assert.True(firstResult);
        Assert.False(secondResult);

        var updated = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == approved.Id);
        Assert.Equal(200_000m, updated.DonationTotal);
        Assert.Equal(nowUtc.UtcDateTime.AddDays(60), updated.BoostUntil);
    }

    [Fact]
    public async Task ConfirmAsync_ConcurrentConfirmCallsForSameRequestId_OnlyOneWinnerSucceeds()
    {
        var dbName = $"DonationConcurrent_{Guid.NewGuid():N}";
        DbContextOptions<ApplicationDbContext> CreateOptions() =>
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(dbName)
                .Options;

        int articleId;
        await using (var seedDb = new ApplicationDbContext(CreateOptions()))
        {
            var (approved, _, _) = await SeedArticlesAsync(seedDb);
            articleId = approved.Id;
        }

        using var sharedCache = new MemoryCache(new MemoryCacheOptions());
        var nowUtc = new DateTimeOffset(2026, 7, 10, 6, 0, 0, TimeSpan.Zero);
        var timeProvider = new FixedTimeProvider(nowUtc);

        Guid requestId;
        await using (var createDb = new ApplicationDbContext(CreateOptions()))
        {
            var createService = new DonationService(createDb, sharedCache, NullLogger<DonationService>.Instance, timeProvider);
            var req = await createService.CreatePendingRequestAsync(articleId, 50_000, "Đồng thời", CancellationToken.None);
            requestId = req.Id;
        }

        // Mô phỏng 8 admin cùng bấm Xác nhận đồng thời cho cùng 1 requestId.
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = Enumerable.Range(1, 8).Select(async idx =>
        {
            await using var workerDb = new ApplicationDbContext(CreateOptions());
            var workerService = new DonationService(workerDb, sharedCache, NullLogger<DonationService>.Instance, timeProvider);
            await startGate.Task;
            return await workerService.ConfirmAsync(requestId, $"admin-{idx}", CancellationToken.None);
        }).ToArray();

        startGate.SetResult();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(r => r));
        Assert.Equal(7, results.Count(r => !r));

        await using var verifyDb = new ApplicationDbContext(CreateOptions());
        var article = await verifyDb.Articles.AsNoTracking().SingleAsync(a => a.Id == articleId);
        Assert.Equal(50_000m, article.DonationTotal);
        Assert.Equal(nowUtc.UtcDateTime.AddDays(15), article.BoostUntil);
    }

    [Fact]
    public async Task DismissAsync_RemovesRequestFromCacheAndLeavesDonationTotalUnchanged()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var (approved, _, _) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance);
        var req = await service.CreatePendingRequestAsync(approved.Id, 100_000, "Khách hủy", CancellationToken.None);

        var dismissed = await service.DismissAsync(req.Id, "admin", CancellationToken.None);
        var dismissedAgain = await service.DismissAsync(req.Id, "admin", CancellationToken.None);

        Assert.True(dismissed);
        Assert.False(dismissedAgain);
        Assert.Empty(await service.GetPendingAsync(CancellationToken.None));

        var unchanged = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == approved.Id);
        Assert.Equal(0m, unchanged.DonationTotal);
        Assert.Null(unchanged.BoostUntil);
    }

    [Fact]
    public async Task GetPendingAsync_PrunesRequestsExpiredAfter24Hours()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero));
        var (approved, _, _) = await SeedArticlesAsync(db);

        var service = new DonationService(db, cache, NullLogger<DonationService>.Instance, clock);
        var req = await service.CreatePendingRequestAsync(approved.Id, 30_000, "Hết hạn", CancellationToken.None);

        // Sau 23 giờ 59 phút: vẫn còn trong hàng đợi.
        clock.Advance(TimeSpan.FromHours(23) + TimeSpan.FromMinutes(59));
        Assert.Single(await service.GetPendingAsync(CancellationToken.None));

        // Quá 24 giờ: tự động loại khỏi hàng đợi và Confirm trả false.
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Empty(await service.GetPendingAsync(CancellationToken.None));
        Assert.False(await service.ConfirmAsync(req.Id, "admin", CancellationToken.None));
    }
}
