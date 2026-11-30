using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

/// <summary>
/// Unit test (EF Core InMemory) cho các nghiệp vụ kiểm duyệt bài review của khách trong
/// <see cref="TouristPostService"/>: GetPendingAsync, GetPendingCountAsync, GetForModerationAsync,
/// ApproveAsync, RejectAsync, idempotency, phân tách OwnerType=tourist và audit logging.
/// </summary>
public class ModerationServiceTests
{
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception)));
        }
    }

    private static (TouristPostService Service, string TempRoot, CapturingLogger<TouristPostService> Logger) CreateService(
        ApplicationDbContext db,
        string? adminUsername = "admin",
        Func<CancellationToken, Task<int>>? saveChangesAsync = null)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ntt-mod-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        var slugService = new VietnameseSlugService(db);
        var uploadService = new LocalFileUploadService(tempRoot, NullLogger<LocalFileUploadService>.Instance);
        var logger = new CapturingLogger<TouristPostService>();

        IHttpContextAccessor? accessor = null;
        if (!string.IsNullOrWhiteSpace(adminUsername))
        {
            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, adminUsername), new Claim(ClaimTypes.Role, "Admin")],
                authenticationType: "TestAuth");
            accessor = new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            };
        }

        var service = new TouristPostService(
            db,
            slugService,
            uploadService,
            logger,
            saveChangesAsync: saveChangesAsync,
            isSlugUniqueViolation: null,
            httpContextAccessor: accessor);

        return (service, tempRoot, logger);
    }

    private static void CleanupDir(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public async Task ApproveAsync_PendingTouristPost_SetsApprovedAndPublishedInSingleSave_AndAppearsInPlaceService()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var pending = Place.CreateTouristReview(
            name: "Trải nghiệm ngắm bình minh Bãi Dài",
            slug: "trai-nghiem-ngam-binh-minh-bai-dai",
            summary: "Bình minh trên Bãi Dài cực kỳ yên bình và đẹp.",
            description: "Bình minh trên Bãi Dài cực kỳ yên bình và đẹp, nước biển trong vắt, cát trắng mịn.",
            address: "Nam Nha Trang, Khánh Hòa",
            authorName: "Nguyễn Văn An",
            authorEmail: "an@example.com",
            rating: 5,
            region: RegionType.NamNhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        db.Places.Add(pending);
        await db.SaveChangesAsync();

        var saveCount = 0;
        var (service, tempRoot, _) = CreateService(
            db,
            saveChangesAsync: ct =>
            {
                saveCount++;
                return db.SaveChangesAsync(ct);
            });

        try
        {
            var placeService = new PlaceService(db);

            // Trước khi duyệt: không xuất hiện ở trang công khai.
            Assert.DoesNotContain((await placeService.GetPagedAsync(new PlaceQuery { Page = 1, PageSize = 20 })).Items, p => p.Id == pending.Id);
            Assert.Null(await placeService.GetPublishedByIdAsync(pending.Id));

            var approved = await service.ApproveAsync(pending.Id);

            Assert.True(approved);
            Assert.Equal(1, saveCount);

            var updated = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pending.Id);
            Assert.Equal(ApprovalStatuses.Approved, updated.ApprovalStatus);
            Assert.True(updated.IsPublished);
            Assert.NotNull(updated.UpdatedAt);

            // Sau khi duyệt: xuất hiện trong PlaceService.GetPagedAsync và GetPublishedByIdAsync.
            var pagedAfter = await placeService.GetPagedAsync(new PlaceQuery { Page = 1, PageSize = 20 });
            Assert.Contains(pagedAfter.Items, p => p.Id == pending.Id);
            Assert.NotNull(await placeService.GetPublishedByIdAsync(pending.Id));
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task RejectAsync_PendingTouristPost_SetsRejectedAndUnpublished_AndDoesNotAppearInPlaceService()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var pending = Place.CreateTouristReview(
            name: "Bài review spam quảng cáo",
            slug: "bai-review-spam-quang-cao",
            summary: "Nội dung không phù hợp với du lịch Nha Trang.",
            description: "Nội dung không phù hợp với tiêu chuẩn cộng đồng du lịch Nha Trang cần được từ chối.",
            address: "Nha Trang, Khánh Hòa",
            authorName: "Khách ẩn danh",
            authorEmail: null,
            rating: 1,
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        db.Places.Add(pending);
        await db.SaveChangesAsync();

        var (service, tempRoot, _) = CreateService(db);

        try
        {
            var rejected = await service.RejectAsync(pending.Id);

            Assert.True(rejected);

            var updated = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pending.Id);
            Assert.Equal(ApprovalStatuses.Rejected, updated.ApprovalStatus);
            Assert.False(updated.IsPublished);
            Assert.NotNull(updated.UpdatedAt);

            var placeService = new PlaceService(db);
            var paged = await placeService.GetPagedAsync(new PlaceQuery { Page = 1, PageSize = 20 });
            Assert.DoesNotContain(paged.Items, p => p.Id == pending.Id);
            Assert.Null(await placeService.GetPublishedByIdAsync(pending.Id));
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task ApproveAndReject_AdminOwnedPlace_ReturnsFalseAndDoesNotModifyData()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var adminPlace = Place.CreateAdminPlace(
            name: "Tháp Bà Ponagar",
            slug: "thap-ba-ponagar",
            summary: "Di tích Chăm Pa nổi tiếng.",
            description: "Di tích kiến trúc Chăm Pa cổ kính tại Bắc Nha Trang.",
            address: "2 Tháng 4, Vĩnh Phước, Nha Trang",
            region: RegionType.BacNhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id,
            isPublished: false);
        db.Places.Add(adminPlace);
        await db.SaveChangesAsync();

        var (service, tempRoot, _) = CreateService(db);

        try
        {
            Assert.False(await service.ApproveAsync(adminPlace.Id));
            Assert.False(await service.RejectAsync(adminPlace.Id));

            var unchanged = await db.Places.AsNoTracking().SingleAsync(p => p.Id == adminPlace.Id);
            Assert.Equal(OwnerTypes.Admin, unchanged.OwnerType);
            Assert.Equal(ApprovalStatuses.Approved, unchanged.ApprovalStatus);
            Assert.False(unchanged.IsPublished);
            Assert.Null(unchanged.UpdatedAt);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task ApproveAndReject_NonExistentId_ReturnsFalse()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot, _) = CreateService(db);

        try
        {
            Assert.False(await service.ApproveAsync(999999));
            Assert.False(await service.RejectAsync(999999));
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task ApproveAsync_CalledTwice_IsIdempotentAndSecondCallDoesNotModifyData()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var pending = Place.CreateTouristReview(
            name: "Khám phá Hòn Tằm cùng gia đình",
            slug: "kham-pha-hon-tam-cung-gia-dinh",
            summary: "Hòn Tằm có bãi biển êm và khu tắm bùn rất thư giãn.",
            description: "Hòn Tằm có bãi biển êm, khu tắm bùn khoáng nóng rất thư giãn và nhân viên nhiệt tình.",
            address: "Nha Trang, Khánh Hòa",
            authorName: "Lê Thu Hà",
            authorEmail: "ha.le@example.com",
            rating: 5,
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        db.Places.Add(pending);
        await db.SaveChangesAsync();

        var saveCount = 0;
        var (service, tempRoot, logger) = CreateService(
            db,
            saveChangesAsync: ct =>
            {
                saveCount++;
                return db.SaveChangesAsync(ct);
            });

        try
        {
            Assert.True(await service.ApproveAsync(pending.Id));
            var afterFirst = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pending.Id);
            var firstUpdatedAt = afterFirst.UpdatedAt;

            Assert.True(await service.ApproveAsync(pending.Id));
            var afterSecond = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pending.Id);

            Assert.Equal(1, saveCount);
            Assert.Equal(firstUpdatedAt, afterSecond.UpdatedAt);
            Assert.Equal(ApprovalStatuses.Approved, afterSecond.ApprovalStatus);
            Assert.True(afterSecond.IsPublished);
            Assert.Equal(2, logger.Entries.Count(e => e.Level == LogLevel.Information));
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task RejectAsync_CalledTwice_IsIdempotentAndSecondCallDoesNotModifyData()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var pending = Place.CreateTouristReview(
            name: "Bài đánh giá cần từ chối thử nghiệm",
            slug: "bai-danh-gia-can-tu-choi-thu-nghiem",
            summary: "Tóm tắt bài đánh giá thử nghiệm từ chối.",
            description: "Nội dung bài đánh giá thử nghiệm để kiểm tra tính idempotent khi gọi RejectAsync hai lần.",
            address: "Nha Trang, Khánh Hòa",
            authorName: "Trần Quốc Bảo",
            authorEmail: null,
            rating: 2,
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        db.Places.Add(pending);
        await db.SaveChangesAsync();

        var saveCount = 0;
        var (service, tempRoot, logger) = CreateService(
            db,
            saveChangesAsync: ct =>
            {
                saveCount++;
                return db.SaveChangesAsync(ct);
            });

        try
        {
            Assert.True(await service.RejectAsync(pending.Id));
            var firstUpdatedAt = (await db.Places.AsNoTracking().SingleAsync(p => p.Id == pending.Id)).UpdatedAt;

            Assert.True(await service.RejectAsync(pending.Id));
            var afterSecond = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pending.Id);

            Assert.Equal(1, saveCount);
            Assert.Equal(firstUpdatedAt, afterSecond.UpdatedAt);
            Assert.Equal(ApprovalStatuses.Rejected, afterSecond.ApprovalStatus);
            Assert.False(afterSecond.IsPublished);
            Assert.Equal(2, logger.Entries.Count(e => e.Level == LogLevel.Information));
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task GetPendingAsync_AndGetPendingCountAsync_ReturnOnlyPendingTouristPostsWithPagination()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, culture) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        // 1 bài admin (không được xuất hiện trong hàng đợi duyệt).
        db.Places.Add(Place.CreateAdminPlace(
            name: "Chùa Long Sơn",
            slug: "chua-long-son",
            summary: "Ngôi chùa nổi tiếng tại Nha Trang.",
            description: "Mô tả Chùa Long Sơn với tượng Kim Thân Phật Tổ.",
            address: "22 Đường 23/10, Nha Trang",
            region: RegionType.NhaTrang,
            categoryId: culture.Id,
            createdByUserId: admin.Id));

        // 1 bài tourist đã duyệt, 1 bài tourist đã từ chối.
        var approvedTourist = Place.CreateTouristReview(
            name: "Review đã duyệt trước đó",
            slug: "review-da-duyet-truoc-do",
            summary: "Tóm tắt bài đã duyệt.",
            description: "Nội dung bài review của khách đã được duyệt và hiển thị công khai trước đó.",
            address: "Nha Trang",
            authorName: "Minh Anh",
            authorEmail: null,
            rating: 5,
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        approvedTourist.ApprovalStatus = ApprovalStatuses.Approved;
        approvedTourist.IsPublished = true;

        var rejectedTourist = Place.CreateTouristReview(
            name: "Review đã từ chối trước đó",
            slug: "review-da-tu-choi-truoc-do",
            summary: "Tóm tắt bài đã từ chối.",
            description: "Nội dung bài review của khách đã bị từ chối và ẩn khỏi trang công khai.",
            address: "Nha Trang",
            authorName: "Quốc Huy",
            authorEmail: null,
            rating: 2,
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        rejectedTourist.ApprovalStatus = ApprovalStatuses.Rejected;
        rejectedTourist.IsPublished = false;

        db.Places.AddRange(approvedTourist, rejectedTourist);

        // 12 bài tourist đang pending.
        var baseTime = new DateTime(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
        for (var i = 1; i <= 12; i++)
        {
            var post = Place.CreateTouristReview(
                name: $"Bài chờ duyệt số {i:D2}",
                slug: $"bai-cho-duyet-so-{i:D2}",
                summary: $"Tóm tắt bài chờ duyệt {i}.",
                description: $"Nội dung chi tiết bài review chờ duyệt số {i} tại thành phố biển Nha Trang.",
                address: "Nha Trang, Khánh Hòa",
                authorName: $"Du khách {i}",
                authorEmail: $"guest{i}@example.com",
                rating: 4,
                region: RegionType.BacNhaTrang,
                categoryId: beach.Id,
                createdByUserId: admin.Id);
            post.CreatedAt = baseTime.AddMinutes(i);
            db.Places.Add(post);
        }

        await db.SaveChangesAsync();

        var (service, tempRoot, _) = CreateService(db);

        try
        {
            Assert.Equal(12, await service.GetPendingCountAsync());

            var page1 = await service.GetPendingAsync(page: 1, pageSize: 10);
            Assert.Equal(12, page1.TotalCount);
            Assert.Equal(2, page1.TotalPages);
            Assert.Equal(10, page1.Items.Count);
            Assert.True(page1.HasNext);
            Assert.False(page1.HasPrevious);
            Assert.All(page1.Items, item =>
            {
                Assert.Equal(OwnerTypes.Tourist, item.OwnerType);
                Assert.Equal(ApprovalStatuses.Pending, item.ApprovalStatus);
                Assert.NotNull(item.Category);
            });
            Assert.Equal("Bài chờ duyệt số 12", page1.Items[0].Name);

            var page2 = await service.GetPendingAsync(page: 2, pageSize: 10);
            Assert.Equal(2, page2.Items.Count);
            Assert.True(page2.HasPrevious);
            Assert.False(page2.HasNext);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task GetForModerationAsync_ReturnsTouristPostsOfAnyStatus_AndNullForAdminOrMissing()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        var adminPlace = Place.CreateAdminPlace(
            name: "Địa điểm chính thức Admin",
            slug: "dia-diem-chinh-thuc-admin",
            summary: "Tóm tắt địa điểm admin.",
            description: "Mô tả địa điểm chính thức do admin tạo.",
            address: "Nha Trang",
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);

        var touristPending = Place.CreateTouristReview(
            name: "Review khách pending",
            slug: "review-khach-pending",
            summary: "Tóm tắt",
            description: "Nội dung bài review pending đủ dài để hiển thị trong màn hình kiểm duyệt.",
            address: "Nha Trang",
            authorName: "Lan Anh",
            authorEmail: "lan@example.com",
            rating: 5,
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);

        var touristRejected = Place.CreateTouristReview(
            name: "Review khách rejected",
            slug: "review-khach-rejected",
            summary: "Tóm tắt",
            description: "Nội dung bài review đã bị từ chối nhưng admin vẫn xem lại được chi tiết.",
            address: "Nha Trang",
            authorName: "Hoàng Nam",
            authorEmail: null,
            rating: 3,
            region: RegionType.TayNhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        touristRejected.ApprovalStatus = ApprovalStatuses.Rejected;
        touristRejected.IsPublished = false;

        db.Places.AddRange(adminPlace, touristPending, touristRejected);
        await db.SaveChangesAsync();

        var (service, tempRoot, _) = CreateService(db);

        try
        {
            Assert.Null(await service.GetForModerationAsync(adminPlace.Id));
            Assert.Null(await service.GetForModerationAsync(888888));

            var pendingLoaded = await service.GetForModerationAsync(touristPending.Id);
            Assert.NotNull(pendingLoaded);
            Assert.NotNull(pendingLoaded!.Category);
            Assert.Equal(ApprovalStatuses.Pending, pendingLoaded.ApprovalStatus);

            var rejectedLoaded = await service.GetForModerationAsync(touristRejected.Id);
            Assert.NotNull(rejectedLoaded);
            Assert.Equal(ApprovalStatuses.Rejected, rejectedLoaded!.ApprovalStatus);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task ApproveAndReject_LogsPostIdAdminClaimAndStatusTransition_WithoutLoggingPostContent()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);

        const string sensitiveBodyMarker = "NOI_DUNG_BI_MAT_KHONG_DUOC_GHI_LOG_12345";
        var post = Place.CreateTouristReview(
            name: "Bài review kiểm tra log kiểm duyệt",
            slug: "bai-review-kiem-tra-log-kiem-duyet",
            summary: sensitiveBodyMarker,
            description: $"{sensitiveBodyMarker} chi tiết trải nghiệm tại vịnh Nha Trang xinh đẹp.",
            address: "Nha Trang",
            authorName: "Phạm Minh Tú",
            authorEmail: "tu@example.com",
            rating: 4,
            region: RegionType.NhaTrang,
            categoryId: beach.Id,
            createdByUserId: admin.Id);
        db.Places.Add(post);
        await db.SaveChangesAsync();

        var (service, tempRoot, logger) = CreateService(db, adminUsername: "admin-moderator");

        try
        {
            await service.ApproveAsync(post.Id);
            await service.RejectAsync(post.Id);

            Assert.Equal(2, logger.Entries.Count);

            var approveLog = logger.Entries[0];
            Assert.Equal(LogLevel.Information, approveLog.Level);
            Assert.Contains(post.Id.ToString(), approveLog.Message);
            Assert.Contains("admin-moderator", approveLog.Message);
            Assert.Contains(ApprovalStatuses.Pending, approveLog.Message);
            Assert.Contains(ApprovalStatuses.Approved, approveLog.Message);
            Assert.DoesNotContain(sensitiveBodyMarker, approveLog.Message);

            var rejectLog = logger.Entries[1];
            Assert.Equal(LogLevel.Information, rejectLog.Level);
            Assert.Contains(post.Id.ToString(), rejectLog.Message);
            Assert.Contains("admin-moderator", rejectLog.Message);
            Assert.Contains(ApprovalStatuses.Approved, rejectLog.Message);
            Assert.Contains(ApprovalStatuses.Rejected, rejectLog.Message);
            Assert.DoesNotContain(sensitiveBodyMarker, rejectLog.Message);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }
}
