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
        string? region = null,
        IFormFile? imageFile = null) =>
        new()
        {
            Title = title ?? "Kinh nghiệm khám phá Hòn Mun Nha Trang cực chi tiết",
            Summary = "Tóm tắt lịch trình đi Hòn Mun trong 1 ngày.",
            Content = "Hòn Mun là một trong những hòn đảo đẹp nhất vịnh Nha Trang với làn nước trong xanh và rạn san hô phong phú.",
            Region = region ?? RegionLabels.NhaTrangKey,
            CategoryId = categoryId,
            AuthorName = "Nguyễn Văn An",
            AuthorEmail = "an.nguyen@example.com",
            ImageFile = imageFile
        };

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
            Assert.Equal("kinh-nghiem-kham-pha-hon-mun-nha-trang-cuc-chi-tiet", article.Slug);
            Assert.Empty(db.Places);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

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

    [Fact]
    public async Task SubmitAsync_InvalidRegionOrCategory_ThrowsArticleValidationException()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var badRegionEx = await Assert.ThrowsAsync<ArticleValidationException>(
                () => service.SubmitAsync(CreateValidModel(region: "ha-noi"), null));
            Assert.Equal(nameof(ArticleFormModel.Region), badRegionEx.FieldName);

            var badCatEx = await Assert.ThrowsAsync<ArticleValidationException>(
                () => service.SubmitAsync(CreateValidModel(categoryId: 999), null));
            Assert.Equal(nameof(ArticleFormModel.CategoryId), badCatEx.FieldName);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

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

    [Fact]
    public async Task GetPublishedAsync_OnlyReturnsApproved_AndOrdersHotThenFeaturedThenNewest()
    {
        await using var db = CreateInMemoryDb();
        var now = DateTime.UtcNow;
        db.Articles.AddRange(
            new Article { Title = "Bài chờ duyệt", Slug = "bai-cho-duyet", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Pending, CreatedAt = now },
            new Article { Title = "Bài bị từ chối", Slug = "bai-bi-tu-choi", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Rejected, CreatedAt = now },
            new Article { Title = "Bài thường cũ", Slug = "bai-thuong-cu", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, CreatedAt = now.AddDays(-2) },
            new Article { Title = "Bài nổi bật", Slug = "bai-noi-bat", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, IsFeatured = true, CreatedAt = now.AddDays(-3) },
            new Article { Title = "Bài HOT đang boost", Slug = "bai-hot", Content = new string('a', 60), Region = RegionLabels.NhaTrangKey, AuthorName = "A", Status = ArticleStatuses.Approved, BoostUntil = now.AddDays(3), CreatedAt = now.AddDays(-5) }
        );
        await db.SaveChangesAsync();

        var (service, tempRoot) = CreateService(db);
        try
        {
            var result = await service.GetPublishedAsync(new ArticleQuery { Page = 1, PageSize = 9 });
            Assert.Equal(3, result.TotalCount);
            Assert.Equal(new[] { "bai-hot", "bai-noi-bat", "bai-thuong-cu" }, result.Items.Select(a => a.Slug).ToArray());

            Assert.Null(await service.GetPublishedBySlugAsync("bai-cho-duyet"));
            Assert.Null(await service.GetPublishedBySlugAsync("bai-bi-tu-choi"));
            Assert.NotNull(await service.GetPublishedBySlugAsync("bai-hot"));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    [Fact]
    public async Task ApproveAndRejectAsync_UpdateStatusIdempotently_AndUpdatePendingCount()
    {
        await using var db = CreateInMemoryDb();
        var (service, tempRoot) = CreateService(db);
        try
        {
            var id1 = await service.SubmitAsync(CreateValidModel(title: "Bài viết số một về Nha Trang"), null);
            var id2 = await service.SubmitAsync(CreateValidModel(title: "Bài viết số hai về Nha Trang"), null);

            Assert.Equal(2, await service.GetPendingCountAsync());

            Assert.True(await service.ApproveAsync(id1, "admin"));
            Assert.True(await service.ApproveAsync(id1, "admin")); // idempotent
            Assert.Equal(ArticleStatuses.Approved, (await db.Articles.SingleAsync(a => a.Id == id1)).Status);
            Assert.Equal(1, await service.GetPendingCountAsync());

            Assert.True(await service.RejectAsync(id2, "admin"));
            Assert.True(await service.RejectAsync(id2, "admin")); // idempotent
            Assert.Equal(ArticleStatuses.Rejected, (await db.Articles.SingleAsync(a => a.Id == id2)).Status);
            Assert.Equal(0, await service.GetPendingCountAsync());

            Assert.False(await service.ApproveAsync(99999, "admin"));
            Assert.False(await service.RejectAsync(99999, "admin"));
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true);
        }
    }

    private static IFormFile CreateFakePngFormFile(string fileName)
    {
        // Minimal valid 1x1 PNG header + bytes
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
