using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Tests;

/// <summary>
/// Unit test cho <see cref="TouristPostService"/>, <see cref="VietnameseSlugService"/>,
/// <see cref="LocalFileUploadService"/> và validation của <see cref="SubmitReviewViewModel"/>.
/// </summary>
public class TouristPostServiceTests
{
    private static readonly string ValidContent =
        "Biển rất trong xanh, cát trắng mịn, không khí mát mẻ và người dân địa phương cực kỳ thân thiện với du khách.";

    private static SubmitReviewViewModel CreateValidModel(int categoryId, string? title = null, string? region = null) =>
        new()
        {
            Title = title ?? "Trải nghiệm lặn ngắm san hô tại Hòn Mun",
            Content = ValidContent,
            Rating = 5,
            Region = region ?? RegionLabels.NamNhaTrangKey,
            CategoryId = categoryId,
            AuthorName = "Nguyễn Văn An",
            AuthorEmail = "an.nguyen@example.com"
        };

    private static (TouristPostService Service, string TempRoot) CreateService(ApplicationDbContext db)
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ntt-upload-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        var slugService = new VietnameseSlugService(db);
        var uploadService = new LocalFileUploadService(tempRoot, NullLogger<LocalFileUploadService>.Instance);
        var service = new TouristPostService(db, slugService, uploadService, NullLogger<TouristPostService>.Instance);
        return (service, tempRoot);
    }

    private static IFormFile CreateFormFile(byte[] bytes, string fileName, string contentType)
    {
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, bytes.Length, "ImageFile", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType
        };
    }

    private static byte[] CreateValidJpegBytes() =>
        new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };

    private static byte[] CreateValidPngBytes() =>
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D };

    private static byte[] CreateValidWebpBytes() =>
        new byte[] { 0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50, 0x56, 0x50, 0x38, 0x20 };

    private static void CleanupDir(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    [Fact]
    public async Task SubmitAsync_ValidReview_CreatesPendingUnpublishedTouristPlaceWithInvariants()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (admin, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            var model = CreateValidModel(beach.Id);
            var id = await service.SubmitAsync(model, userId: null);

            var saved = await db.Places.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id);
            Assert.NotNull(saved);
            Assert.Equal(OwnerTypes.Tourist, saved!.OwnerType);
            Assert.Equal(ApprovalStatuses.Pending, saved.ApprovalStatus);
            Assert.False(saved.IsPublished);
            Assert.False(saved.IsFeatured);
            Assert.Equal(0, saved.ViewCount);
            Assert.Equal(0m, saved.DonationTotal);
            Assert.Null(saved.BoostUntil);
            Assert.Equal(5, saved.Rating);
            Assert.Equal("Nguyễn Văn An", saved.AuthorName);
            Assert.Equal("an.nguyen@example.com", saved.AuthorEmail);
            Assert.Equal(RegionLabels.NamNhaTrangKey, saved.Region);
            Assert.Equal(beach.Id, saved.CategoryId);
            Assert.Equal(admin.Id, saved.CreatedByUserId);
            Assert.False(string.IsNullOrWhiteSpace(saved.Slug));
            Assert.False(string.IsNullOrWhiteSpace(saved.Summary));
            Assert.False(string.IsNullOrWhiteSpace(saved.Address));
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_AuthenticatedUser_AssignsLoggedInUserId()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var regularUser = new User
        {
            Username = "user01",
            Email = "user01@nhatrang.local",
            PasswordHash = "fake$hash",
            FullName = "Du khách đăng nhập",
            Role = "User",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(regularUser);
        await db.SaveChangesAsync();

        var (service, tempRoot) = CreateService(db);
        try
        {
            var id = await service.SubmitAsync(CreateValidModel(beach.Id), userId: regularUser.Id.ToString());
            var saved = await db.Places.AsNoTracking().SingleAsync(p => p.Id == id);
            Assert.Equal(regularUser.Id, saved.CreatedByUserId);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_PendingReview_IsNotVisibleInPublicPlaceServiceQueries()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            var id = await service.SubmitAsync(CreateValidModel(beach.Id), userId: null);
            var placeService = new PlaceService(db);

            var paged = await placeService.GetPagedAsync(new PlaceQuery { Page = 1, PageSize = 20 });
            var detail = await placeService.GetPublishedByIdAsync(id);

            Assert.DoesNotContain(paged.Items, p => p.Id == id);
            Assert.Null(detail);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_DuplicateTitles_GeneratesUniqueSlugsWithIncrementingSuffix()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            const string title = "Đảo Điệp Sơn đường đi bộ giữa biển đẹp mê hồn";
            var firstId = await service.SubmitAsync(CreateValidModel(beach.Id, title), userId: null);
            var secondId = await service.SubmitAsync(CreateValidModel(beach.Id, title), userId: null);
            var thirdId = await service.SubmitAsync(CreateValidModel(beach.Id, title), userId: null);

            var first = await db.Places.AsNoTracking().SingleAsync(p => p.Id == firstId);
            var second = await db.Places.AsNoTracking().SingleAsync(p => p.Id == secondId);
            var third = await db.Places.AsNoTracking().SingleAsync(p => p.Id == thirdId);

            Assert.Equal("dao-diep-son-duong-di-bo-giua-bien-dep-me-hon", first.Slug);
            Assert.Equal("dao-diep-son-duong-di-bo-giua-bien-dep-me-hon-2", second.Slug);
            Assert.Equal("dao-diep-son-duong-di-bo-giua-bien-dep-me-hon-3", third.Slug);
            Assert.NotEqual(first.Slug, second.Slug);
            Assert.NotEqual(second.Slug, third.Slug);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_NonExistentCategoryId_ThrowsValidationException()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            var model = CreateValidModel(categoryId: 99999);
            var ex = await Assert.ThrowsAsync<TouristPostValidationException>(
                () => service.SubmitAsync(model, userId: null));

            Assert.Equal(nameof(SubmitReviewViewModel.CategoryId), ex.FieldName);
            Assert.Empty(db.Places);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_InvalidRegion_ThrowsValidationException()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            var model = CreateValidModel(beach.Id, region: "dong-nha-trang");
            var ex = await Assert.ThrowsAsync<TouristPostValidationException>(
                () => service.SubmitAsync(model, userId: null));

            Assert.Equal(nameof(SubmitReviewViewModel.Region), ex.FieldName);
            Assert.Empty(db.Places);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(6)]
    public async Task SubmitAsync_OutOfRangeRating_FailsValidationAndThrows(int invalidRating)
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            var model = CreateValidModel(beach.Id);
            model.Rating = invalidRating;

            var validationResults = new List<ValidationResult>();
            var isValid = Validator.TryValidateObject(model, new ValidationContext(model), validationResults, validateAllProperties: true);
            Assert.False(isValid);
            Assert.Contains(validationResults, r => r.MemberNames.Contains(nameof(SubmitReviewViewModel.Rating)));

            var ex = await Assert.ThrowsAsync<TouristPostValidationException>(
                () => service.SubmitAsync(model, userId: null));
            Assert.Equal(nameof(SubmitReviewViewModel.Rating), ex.FieldName);
            Assert.Empty(db.Places);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_ContentWithScriptTag_StoresRawTextSafelyForRazorEncoding()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            var model = CreateValidModel(beach.Id);
            model.Content = "Biển Hòn Mun rất đẹp <script>alert('xss-review')</script> nhưng nên đi sớm để tránh nắng gắt buổi trưa.";

            var id = await service.SubmitAsync(model, userId: null);
            var saved = await db.Places.AsNoTracking().SingleAsync(p => p.Id == id);

            Assert.Contains("<script>alert('xss-review')</script>", saved.Description);
            Assert.Equal(ApprovalStatuses.Pending, saved.ApprovalStatus);
            Assert.False(saved.IsPublished);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_ValidImageFiles_SavesWithGuidNameInUploadsPlaces()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var (service, tempRoot) = CreateService(db);

        try
        {
            var jpegModel = CreateValidModel(beach.Id, "Review kèm ảnh JPEG tại Hòn Mun");
            jpegModel.ImageFile = CreateFormFile(CreateValidJpegBytes(), "../../evil-original.jpg", "image/jpeg");

            var pngModel = CreateValidModel(beach.Id, "Review kèm ảnh PNG tại Hòn Chồng");
            pngModel.ImageFile = CreateFormFile(CreateValidPngBytes(), "photo.png", "image/png");

            var webpModel = CreateValidModel(beach.Id, "Review kèm ảnh WebP tại Bãi Dài");
            webpModel.ImageFile = CreateFormFile(CreateValidWebpBytes(), "beach.webp", "image/webp");

            var jpegId = await service.SubmitAsync(jpegModel, null);
            var pngId = await service.SubmitAsync(pngModel, null);
            var webpId = await service.SubmitAsync(webpModel, null);

            var jpegPlace = await db.Places.AsNoTracking().SingleAsync(p => p.Id == jpegId);
            var pngPlace = await db.Places.AsNoTracking().SingleAsync(p => p.Id == pngId);
            var webpPlace = await db.Places.AsNoTracking().SingleAsync(p => p.Id == webpId);

            Assert.StartsWith("/uploads/places/", jpegPlace.ImageUrl);
            Assert.EndsWith(".jpg", jpegPlace.ImageUrl);
            Assert.DoesNotContain("evil-original", jpegPlace.ImageUrl);
            var savedJpegPath = Path.Combine(tempRoot, jpegPlace.ImageUrl!.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(savedJpegPath));
            Assert.Equal(CreateValidJpegBytes(), await File.ReadAllBytesAsync(savedJpegPath));

            Assert.StartsWith("/uploads/places/", pngPlace.ImageUrl);
            Assert.EndsWith(".png", pngPlace.ImageUrl);
            Assert.StartsWith("/uploads/places/", webpPlace.ImageUrl);
            Assert.EndsWith(".webp", webpPlace.ImageUrl);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task LocalFileUploadService_RejectsInvalidExtensionMimeMagicBytesAndOversize()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ntt-upload-neg-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        var uploadService = new LocalFileUploadService(tempRoot, NullLogger<LocalFileUploadService>.Instance);

        try
        {
            // 1. Disallowed extension (.exe / .svg)
            var badExt = await uploadService.SavePlaceImageAsync(
                CreateFormFile(CreateValidJpegBytes(), "malware.exe", "image/jpeg"));
            Assert.False(badExt.Succeeded);

            // 2. Mismatched MIME type
            var badMime = await uploadService.SavePlaceImageAsync(
                CreateFormFile(CreateValidJpegBytes(), "photo.jpg", "image/png"));
            Assert.False(badMime.Succeeded);

            // 3. Spoofed magic bytes (text renamed to .jpg, or JPEG renamed to .png)
            var fakeTextAsJpg = await uploadService.SavePlaceImageAsync(
                CreateFormFile("not an image"u8.ToArray(), "fake.jpg", "image/jpeg"));
            Assert.False(fakeTextAsJpg.Succeeded);

            var jpegRenamedToPng = await uploadService.SavePlaceImageAsync(
                CreateFormFile(CreateValidJpegBytes(), "spoofed.png", "image/png"));
            Assert.False(jpegRenamedToPng.Succeeded);

            // 4. Oversize (> 5MB)
            var oversizeBytes = new byte[LocalFileUploadService.MaxFileSizeBytes + 1];
            Array.Copy(CreateValidJpegBytes(), oversizeBytes, 3);
            var oversize = await uploadService.SavePlaceImageAsync(
                CreateFormFile(oversizeBytes, "huge.jpg", "image/jpeg"));
            Assert.False(oversize.Succeeded);

            // Ensure no files were written on disk for any rejected upload.
            var uploadsDir = Path.Combine(tempRoot, "uploads", "places");
            Assert.False(Directory.Exists(uploadsDir) && Directory.GetFiles(uploadsDir).Length > 0);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Theory]
    [InlineData("Tháp Bà Ponagar — Biểu tượng Chăm Pa!", "thap-ba-ponagar-bieu-tuong-cham-pa")]
    [InlineData("Đảo Điệp Sơn & Bãi Dài Cam Ranh", "dao-diep-son-bai-dai-cam-ranh")]
    [InlineData("   Trải nghiệm ẨM THỰC chợ Đầm   ", "trai-nghiem-am-thuc-cho-dam")]
    public async Task VietnameseSlugService_Slugify_StripsVietnameseDiacriticsAndNormalizesD(
        string input,
        string expected)
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var slugService = new VietnameseSlugService(db);

        Assert.Equal(expected, slugService.Slugify(input));
    }

    [Fact]
    public async Task SubmitAsync_ConcurrentSlugCollision_RetriesWithNextSuffixAndSucceeds()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ntt-retry-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var attempts = 0;
            var slugService = new VietnameseSlugService(db);
            var uploadService = new LocalFileUploadService(tempRoot, NullLogger<LocalFileUploadService>.Instance);
            var service = new TouristPostService(
                db,
                slugService,
                uploadService,
                NullLogger<TouristPostService>.Instance,
                saveChangesAsync: ct =>
                {
                    attempts++;
                    if (attempts == 1)
                    {
                        throw new DbUpdateException("Simulated UQ_Places_Slug collision");
                    }

                    return db.SaveChangesAsync(ct);
                },
                isSlugUniqueViolation: _ => true);

            var id = await service.SubmitAsync(CreateValidModel(beach.Id, "Bãi biển Trần Phú sáng sớm"), userId: null);
            var saved = await db.Places.AsNoTracking().SingleAsync(p => p.Id == id);

            Assert.Equal(2, attempts);
            Assert.Equal("bai-bien-tran-phu-sang-som-2", saved.Slug);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_SlugCollisionExceedingMaxRetries_ThrowsAndCleansUpUploadedImage()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ntt-retry-fail-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var attempts = 0;
            var slugService = new VietnameseSlugService(db);
            var uploadService = new LocalFileUploadService(tempRoot, NullLogger<LocalFileUploadService>.Instance);
            var service = new TouristPostService(
                db,
                slugService,
                uploadService,
                NullLogger<TouristPostService>.Instance,
                saveChangesAsync: _ =>
                {
                    attempts++;
                    throw new DbUpdateException("Simulated persistent UQ_Places_Slug collision");
                },
                isSlugUniqueViolation: _ => true);

            var model = CreateValidModel(beach.Id, "Review trùng slug liên tiếp");
            model.ImageFile = CreateFormFile(CreateValidJpegBytes(), "photo.jpg", "image/jpeg");

            await Assert.ThrowsAsync<DbUpdateException>(() => service.SubmitAsync(model, userId: null));

            // 1 lần thử ban đầu + 3 lần retry = 4 lần gọi SaveChangesAsync.
            Assert.Equal(TouristPostService.MaxSlugRetryAttempts + 1, attempts);

            // Tệp ảnh vừa lưu phải được dọn sạch, không để lại rác.
            var uploadsDir = Path.Combine(tempRoot, "uploads", "places");
            Assert.False(Directory.Exists(uploadsDir) && Directory.GetFiles(uploadsDir).Length > 0);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public async Task SubmitAsync_WhenDatabaseSaveFails_DeletesUploadedImageFile()
    {
        await using var db = PlaceTestDbHelper.CreateContext();
        var (_, beach, _) = await PlaceTestDbHelper.SeedBaseEntitiesAsync(db);
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ntt-db-fail-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);

        try
        {
            var slugService = new VietnameseSlugService(db);
            var uploadService = new LocalFileUploadService(tempRoot, NullLogger<LocalFileUploadService>.Instance);
            var service = new TouristPostService(
                db,
                slugService,
                uploadService,
                NullLogger<TouristPostService>.Instance,
                saveChangesAsync: _ => throw new InvalidOperationException("Simulated database failure"),
                isSlugUniqueViolation: _ => false);

            var model = CreateValidModel(beach.Id, "Review gặp lỗi lưu DB");
            model.ImageFile = CreateFormFile(CreateValidJpegBytes(), "photo.jpg", "image/jpeg");

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SubmitAsync(model, userId: null));

            var uploadsDir = Path.Combine(tempRoot, "uploads", "places");
            Assert.False(Directory.Exists(uploadsDir) && Directory.GetFiles(uploadsDir).Length > 0);
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }

    [Fact]
    public void LocalFileUploadService_TryDeleteUploadedFile_HandlesPlacesSeedAndTraversalSafely()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"ntt-del-test-{Guid.NewGuid():N}");
        var placesDir = Path.Combine(tempRoot, "uploads", "places");
        var seedDir = Path.Combine(tempRoot, "uploads", "seed");
        Directory.CreateDirectory(placesDir);
        Directory.CreateDirectory(seedDir);

        var uploadedFile = Path.Combine(placesDir, "abc123.jpg");
        var seedFile = Path.Combine(seedDir, "vinh-nha-trang.png");
        var outsideFile = Path.Combine(tempRoot, "outside.txt");
        File.WriteAllText(uploadedFile, "uploaded");
        File.WriteAllText(seedFile, "seed");
        File.WriteAllText(outsideFile, "outside");

        try
        {
            var uploadService = new LocalFileUploadService(tempRoot, NullLogger<LocalFileUploadService>.Instance);

            // 1. Tệp trong uploads/places/ -> xóa thành công.
            Assert.True(uploadService.TryDeleteUploadedFile("/uploads/places/abc123.jpg"));
            Assert.False(File.Exists(uploadedFile));

            // 2. Tệp trong uploads/seed/ -> bỏ qua, KHÔNG xóa.
            Assert.False(uploadService.TryDeleteUploadedFile("/uploads/seed/vinh-nha-trang.png"));
            Assert.True(File.Exists(seedFile));

            // 3. Đường dẫn traversal ../ -> từ chối, KHÔNG xóa.
            Assert.False(uploadService.TryDeleteUploadedFile("/uploads/places/../../outside.txt"));
            Assert.False(uploadService.TryDeleteUploadedFile("/uploads/places/../seed/vinh-nha-trang.png"));
            Assert.True(File.Exists(outsideFile));
            Assert.True(File.Exists(seedFile));
        }
        finally
        {
            CleanupDir(tempRoot);
        }
    }
}
