using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class ArticleServiceTests
{
    private static ApplicationDbContext CreateInMemoryDb(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName ?? Guid.NewGuid().ToString("N"))
            .Options;
        return new ApplicationDbContext(options);
    }

    private static (ArticleService Service, string TempRoot) CreateService(ApplicationDbContext db)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "ntt-articles-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        var env = new TestWebHostEnvironment(tempRoot);
        var slugService = new VietnameseSlugService(db);
        var uploadService = new LocalFileUploadService(env, NullLogger<LocalFileUploadService>.Instance);
        var service = new ArticleService(db, slugService, uploadService, NullLogger<ArticleService>.Instance);
        return (service, tempRoot);
    }

    private static ArticleFormModel CreateValidModel(
        int? categoryId = null,
        string? title = null,
        string? content = null,
        string? region = null,
        IFormFile? imageFile = null) =>
        new()
        {
            Title = title ?? "Kinh nghiệm khám phá Hòn Mun Nha Trang cực chi tiết",
            Summary = "Tóm tắt lịch trình đi Hòn Mun trong 1 ngày.",
            Content = content ?? "Hòn Mun là một trong những hòn đảo đẹp nhất vịnh Nha Trang với làn nước trong xanh và rạn san hô phong phú.",
            Region = region ?? RegionLabels.NhaTrangKey,
            CategoryId = categoryId,
            AuthorName = "Nguyễn Văn An",
            AuthorEmail = "an.nguyen@example.com",
            ImageFile = imageFile
        };

    // 1. Submit hợp lệ -> tạo Articles, Status = pending, AuthorUserId NULL với khách vãng lai
    [Fact]
    public async Task SubmitAsync_GuestUser_CreatesPendingArticleWithNullAuthorUserId()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(), userId: null);

            var article = await db.Articles.SingleAsync(a => a.Id == id);
            Assert.Equal(ArticleStatuses.Pending, article.Status);
            Assert.Null(article.AuthorUserId);
            Assert.False(article.IsFeatured);
            Assert.Null(article.BoostUntil);
            Assert.Empty(db.Places);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 2. Submit khi đã đăng nhập -> AuthorUserId = id user đó
    [Fact]
    public async Task SubmitAsync_AuthenticatedUser_AssignsAuthorUserId()
    {
        await using var db = CreateInMemoryDb();
        var user = new User { Username = "dukhach", Email = "dk@example.com", PasswordHash = "hash", FullName = "Du Khach", Role = "User", CreatedAt = DateTime.UtcNow };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(), userId: user.Id.ToString());
            var article = await db.Articles.SingleAsync(a => a.Id == id);
            Assert.Equal(user.Id, article.AuthorUserId);
            Assert.Equal(ArticleStatuses.Pending, article.Status);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 3. Slug sinh đúng tiếng Việt
    [Fact]
    public async Task SubmitAsync_VietnameseTitle_GeneratesAsciiSlugCorrectly()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(title: "Bắc Nha Trang có gì chơi"), null);
            var article = await db.Articles.SingleAsync(a => a.Id == id);
            Assert.Equal("bac-nha-trang-co-gi-choi", article.Slug);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 4. Submit 2 bài cùng tiêu đề -> slug khác nhau (hậu tố), không lỗi
    [Fact]
    public async Task SubmitAsync_DuplicateTitle_AppendsNumericSuffixToSlug()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id1 = await service.SubmitAsync(CreateValidModel(title: "Bãi Dài Nha Trang đẹp tuyệt vời"), null);
            var id2 = await service.SubmitAsync(CreateValidModel(title: "Bãi Dài Nha Trang đẹp tuyệt vời"), null);

            var a1 = await db.Articles.SingleAsync(a => a.Id == id1);
            var a2 = await db.Articles.SingleAsync(a => a.Id == id2);

            Assert.Equal("bai-dai-nha-trang-dep-tuyet-voi", a1.Slug);
            Assert.Equal("bai-dai-nha-trang-dep-tuyet-voi-2", a2.Slug);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 5a. Title quá ngắn -> lỗi validation
    [Fact]
    public async Task SubmitAsync_TitleTooShort_ThrowsArticleValidationException()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var ex = await Assert.ThrowsAsync<ArticleValidationException>(
                () => service.SubmitAsync(CreateValidModel(title: "Ngắn"), null));
            Assert.Equal(nameof(ArticleFormModel.Title), ex.FieldName);
            Assert.Empty(db.Articles);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 5b. Content quá ngắn -> lỗi validation
    [Fact]
    public async Task SubmitAsync_ContentTooShort_ThrowsArticleValidationException()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var ex = await Assert.ThrowsAsync<ArticleValidationException>(
                () => service.SubmitAsync(CreateValidModel(content: "Nội dung quá ngắn"), null));
            Assert.Equal(nameof(ArticleFormModel.Content), ex.FieldName);
            Assert.Empty(db.Articles);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 6. CategoryId không tồn tại -> lỗi rõ ràng
    [Fact]
    public async Task SubmitAsync_NonExistentCategoryId_ThrowsArticleValidationException()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var ex = await Assert.ThrowsAsync<ArticleValidationException>(
                () => service.SubmitAsync(CreateValidModel(categoryId: 999), null));
            Assert.Equal(nameof(ArticleFormModel.CategoryId), ex.FieldName);
            Assert.Empty(db.Articles);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 7. Region không hợp lệ -> lỗi
    [Fact]
    public async Task SubmitAsync_InvalidRegion_ThrowsArticleValidationException()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var ex = await Assert.ThrowsAsync<ArticleValidationException>(
                () => service.SubmitAsync(CreateValidModel(region: "ha-noi"), null));
            Assert.Equal(nameof(ArticleFormModel.Region), ex.FieldName);
            Assert.Empty(db.Articles);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 8. Upload ảnh sai định dạng -> lỗi, không tạo bản ghi
    [Fact]
    public async Task SubmitAsync_InvalidImageFormat_ThrowsAndDoesNotCreateRecord()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var fakeBytes = "MZ\x90\x00not-an-image"u8.ToArray();
            var badFile = new FormFile(new MemoryStream(fakeBytes), 0, fakeBytes.Length, "ImageFile", "bad.exe")
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/octet-stream"
            };

            var ex = await Assert.ThrowsAsync<ArticleValidationException>(
                () => service.SubmitAsync(CreateValidModel(imageFile: badFile), null));
            Assert.Equal(nameof(ArticleFormModel.ImageFile), ex.FieldName);
            Assert.Empty(db.Articles);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 9. Upload xong nhưng DB lỗi -> file bị dọn, không để rác
    [Fact]
    public async Task SubmitAsync_DbFailureAfterImageUpload_DeletesUploadedFile()
    {
        await using var db = CreateInMemoryDb();
        var tempRoot = Path.Combine(Path.GetTempPath(), "ntt-articles-cleanup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var env = new TestWebHostEnvironment(tempRoot);
            var slugService = new VietnameseSlugService(db);
            var uploadService = new LocalFileUploadService(env, NullLogger<LocalFileUploadService>.Instance);

            var service = new ArticleService(
                db,
                slugService,
                uploadService,
                NullLogger<ArticleService>.Instance,
                saveChangesAsync: _ => throw new InvalidOperationException("DB down"),
                isSlugUniqueViolation: _ => false);

            var validPng = CreateFakePngFormFile("beach.png");
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.SubmitAsync(CreateValidModel(imageFile: validPng), null));

            var uploadsDir = Path.Combine(tempRoot, "uploads", "places");
            var remainingFiles = Directory.Exists(uploadsDir) ? Directory.GetFiles(uploadsDir) : Array.Empty<string>();
            Assert.Empty(remainingFiles);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 10. GetPublishedAsync KHÔNG trả bài pending/rejected
    [Fact]
    public async Task GetPublishedAsync_ExcludesPendingAndRejectedArticles()
    {
        await using var db = CreateInMemoryDb();
        var now = DateTime.UtcNow;
        db.Articles.AddRange(
            new Article { Title = "Bài chờ duyệt", Slug = "bai-cho-duyet", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Pending, CreatedAt = now },
            new Article { Title = "Bài bị từ chối", Slug = "bai-bi-tu-choi", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Rejected, CreatedAt = now },
            new Article { Title = "Bài đã duyệt", Slug = "bai-da-duyet", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, CreatedAt = now }
        );
        await db.SaveChangesAsync();

        var (service, tempRoot) = CreateService(db);
        try
        {
            var result = await service.GetPublishedAsync(new ArticleQuery { Page = 1, PageSize = 9 });
            Assert.Equal(1, result.TotalCount);
            Assert.Equal("bai-da-duyet", result.Items[0].Slug);
            Assert.Null(await service.GetPublishedBySlugAsync("bai-cho-duyet"));
            Assert.Null(await service.GetPublishedBySlugAsync("bai-bi-tu-choi"));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 11. ApproveAsync -> Status = approved, bài xuất hiện trong GetPublishedAsync
    [Fact]
    public async Task ApproveAsync_UpdatesStatusToApproved_AndMakesArticlePublished()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(title: "Bài viết chờ duyệt để công khai"), null);
            Assert.Empty((await service.GetPublishedAsync(new ArticleQuery())).Items);

            var ok = await service.ApproveAsync(id, "admin");
            Assert.True(ok);

            var article = await db.Articles.SingleAsync(a => a.Id == id);
            Assert.Equal(ArticleStatuses.Approved, article.Status);
            Assert.Single((await service.GetPublishedAsync(new ArticleQuery())).Items);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 12. RejectAsync -> Status = rejected, bài KHÔNG xuất hiện
    [Fact]
    public async Task RejectAsync_UpdatesStatusToRejected_AndKeepsArticleHidden()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(title: "Bài viết sẽ bị từ chối"), null);
            var ok = await service.RejectAsync(id, "admin");
            Assert.True(ok);

            var article = await db.Articles.SingleAsync(a => a.Id == id);
            Assert.Equal(ArticleStatuses.Rejected, article.Status);
            Assert.Empty((await service.GetPublishedAsync(new ArticleQuery())).Items);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 13. ApproveAsync / RejectAsync id không tồn tại -> false, không ném exception
    [Fact]
    public async Task ApproveAndRejectAsync_NonExistentId_ReturnsFalseWithoutThrowing()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            Assert.False(await service.ApproveAsync(99999, "admin"));
            Assert.False(await service.RejectAsync(99999, "admin"));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 14. ApproveAsync gọi 2 lần -> idempotent, dữ liệu không đổi
    [Fact]
    public async Task ApproveAsync_CalledTwice_IsIdempotent()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(title: "Bài viết kiểm tra idempotent"), null);
            Assert.True(await service.ApproveAsync(id, "admin"));
            var firstUpdatedAt = (await db.Articles.AsNoTracking().SingleAsync(a => a.Id == id)).UpdatedAt;

            Assert.True(await service.ApproveAsync(id, "admin"));
            var secondUpdatedAt = (await db.Articles.AsNoTracking().SingleAsync(a => a.Id == id)).UpdatedAt;

            Assert.Equal(firstUpdatedAt, secondUpdatedAt);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 15. Sắp xếp danh sách công khai: BoostUntil > now -> IsFeatured -> CreatedAt desc
    [Fact]
    public async Task GetPublishedAsync_OrdersHotThenFeaturedThenNewest()
    {
        await using var db = CreateInMemoryDb();
        var now = DateTime.UtcNow;
        db.Articles.AddRange(
            new Article { Title = "Bài thường cũ", Slug = "bai-thuong-cu", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, CreatedAt = now.AddDays(-2) },
            new Article { Title = "Bài thường mới", Slug = "bai-thuong-moi", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, CreatedAt = now.AddDays(-1) },
            new Article { Title = "Bài nổi bật", Slug = "bai-noi-bat", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, IsFeatured = true, CreatedAt = now.AddDays(-3) },
            new Article { Title = "Bài HOT đang boost", Slug = "bai-hot", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, BoostUntil = now.AddDays(3), CreatedAt = now.AddDays(-5) }
        );
        await db.SaveChangesAsync();

        var (service, tempRoot) = CreateService(db);
        try
        {
            var result = await service.GetPublishedAsync(new ArticleQuery { Page = 1, PageSize = 9 });
            Assert.Equal(
                new[] { "bai-hot", "bai-noi-bat", "bai-thuong-moi", "bai-thuong-cu" },
                result.Items.Select(a => a.Slug).ToArray());
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 16. GetPendingCountAsync đếm đúng số bài pending
    [Fact]
    public async Task GetPendingCountAsync_CountsOnlyPendingArticles()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id1 = await service.SubmitAsync(CreateValidModel(title: "Bài viết số một về Nha Trang"), null);
            var id2 = await service.SubmitAsync(CreateValidModel(title: "Bài viết số hai về Nha Trang"), null);
            await service.SubmitAsync(CreateValidModel(title: "Bài viết số ba về Nha Trang"), null);

            Assert.Equal(3, await service.GetPendingCountAsync());

            await service.ApproveAsync(id1, "admin");
            Assert.Equal(2, await service.GetPendingCountAsync());

            await service.RejectAsync(id2, "admin");
            Assert.Equal(1, await service.GetPendingCountAsync());
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 17. Slug collision DbUpdateException retry up to MaxSlugRetryAttempts
    [Fact]
    public async Task SubmitAsync_SlugCollisionDbUpdateException_RetriesUpToMaxAttempts()
    {
        await using var db = CreateInMemoryDb();
        var tempRoot = Path.Combine(Path.GetTempPath(), "ntt-articles-retry-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            var env = new TestWebHostEnvironment(tempRoot);
            var slugService = new VietnameseSlugService(db);
            var uploadService = new LocalFileUploadService(env, NullLogger<LocalFileUploadService>.Instance);

            var attempts = 0;
            var service = new ArticleService(
                db,
                slugService,
                uploadService,
                NullLogger<ArticleService>.Instance,
                saveChangesAsync: ct =>
                {
                    attempts++;
                    if (attempts <= 2)
                    {
                        throw new DbUpdateException("Simulated unique constraint violation");
                    }

                    return db.SaveChangesAsync(ct);
                },
                isSlugUniqueViolation: _ => true);

            var id = await service.SubmitAsync(CreateValidModel(title: "Chợ Đầm Nha Trang ẩm thực đặc sản"), null);
            var article = await db.Articles.SingleAsync(a => a.Id == id);

            Assert.Equal(3, attempts);
            Assert.Equal("cho-dam-nha-trang-am-thuc-dac-san-3", article.Slug);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    // 18. RejectAsync gọi 2 lần -> idempotent
    [Fact]
    public async Task RejectAsync_CalledTwice_IsIdempotent()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(title: "Bài viết kiểm tra reject idempotent"), null);
            Assert.True(await service.RejectAsync(id, "admin"));
            var firstUpdatedAt = (await db.Articles.AsNoTracking().SingleAsync(a => a.Id == id)).UpdatedAt;

            Assert.True(await service.RejectAsync(id, "admin"));
            var secondUpdatedAt = (await db.Articles.AsNoTracking().SingleAsync(a => a.Id == id)).UpdatedAt;

            Assert.Equal(firstUpdatedAt, secondUpdatedAt);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    private static IFormFile CreateFakePngFormFile(string fileName)
    {
        byte[] pngBytes =
        [
            0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
            0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
            0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
            0x08, 0x02, 0x00, 0x00, 0x00, 0x90, 0x77, 0x53,
            0xDE, 0x00, 0x00, 0x00, 0x0C, 0x49, 0x44, 0x41,
            0x54, 0x08, 0xD7, 0x63, 0xF8, 0xCF, 0xC0, 0x00,
            0x00, 0x03, 0x01, 0x01, 0x00, 0x18, 0xDD, 0x8D,
            0xB0, 0x00, 0x00, 0x00, 0x00, 0x49, 0x45, 0x4E,
            0x44, 0xAE, 0x42, 0x60, 0x82
        ];
        var stream = new MemoryStream(pngBytes);
        return new FormFile(stream, 0, pngBytes.Length, "ImageFile", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
    }

    private sealed class TestWebHostEnvironment : IWebHostEnvironment
    {
        public TestWebHostEnvironment(string webRootPath)
        {
            WebRootPath = webRootPath;
            ContentRootPath = webRootPath;
            WebRootFileProvider = new PhysicalFileProvider(webRootPath);
            ContentRootFileProvider = new PhysicalFileProvider(webRootPath);
        }

        public string ApplicationName { get; set; } = "NhaTrangTravel.Tests";
        public IFileProvider WebRootFileProvider { get; set; }
        public string WebRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Development";
        public string ContentRootPath { get; set; }
        public IFileProvider ContentRootFileProvider { get; set; }
    }
}
