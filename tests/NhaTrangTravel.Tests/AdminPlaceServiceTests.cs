using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;
using NhaTrangTravel.Web.ViewModels.Places;

namespace NhaTrangTravel.Tests;

/// <summary>
/// Kiểm thử đơn vị cho <see cref="AdminPlaceService"/> với EF Core InMemory và <see cref="LocalFileUploadService"/>
/// dùng thư mục webroot tạm (tự dọn sau mỗi test, không để lại ảnh upload trong repo).
/// </summary>
public class AdminPlaceServiceTests : IDisposable
{
    private readonly string _tempWebRoot;

    public AdminPlaceServiceTests()
    {
        _tempWebRoot = Path.Combine(Path.GetTempPath(), $"ntt-admin-places-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempWebRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempWebRoot))
        {
            Directory.Delete(_tempWebRoot, recursive: true);
        }
    }

    private ApplicationDbContext CreateDb(string? dbName = null)
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName ?? $"AdminPlaceSvc_{Guid.NewGuid():N}")
            .Options;
        return new ApplicationDbContext(options);
    }

    private (AdminPlaceService AdminSvc, PlaceService PublicSvc, LocalFileUploadService UploadSvc) CreateServices(ApplicationDbContext db)
    {
        var slugService = new VietnameseSlugService(db);
        var uploadService = new LocalFileUploadService(_tempWebRoot, NullLogger<LocalFileUploadService>.Instance);
        var adminService = new AdminPlaceService(
            db,
            slugService,
            uploadService,
            NullLogger<AdminPlaceService>.Instance);
        var publicService = new PlaceService(db);
        return (adminService, publicService, uploadService);
    }

    private static async Task<int> SeedAdminAndCategoryAsync(ApplicationDbContext db)
    {
        db.Users.Add(new User
        {
            Username = "admin",
            Email = "admin@nhatrang.local",
            PasswordHash = "hash",
            FullName = "Quản trị viên",
            Role = "Admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        });

        var cat = new Category
        {
            Name = "Biển đảo",
            Slug = "bien-dao",
            DisplayOrder = 1,
            CreatedAt = DateTime.UtcNow
        };
        db.Categories.Add(cat);
        await db.SaveChangesAsync();
        return cat.Id;
    }

    private static AdminPlaceFormModel BuildValidForm(int categoryId, bool isPublished = true, IFormFile? imageFile = null)
    {
        return new AdminPlaceFormModel
        {
            Name = "Bãi biển Dốc Lết",
            CategoryId = categoryId,
            Region = RegionLabels.NhaTrangKey,
            Summary = "Bãi biển cát trắng mịn và nước trong xanh tại Khánh Hòa.",
            Description = "Bãi biển Dốc Lết nổi tiếng với bờ cát trắng thoải dài, sóng êm dịu và rất thích hợp cho gia đình nghỉ dưỡng cuối tuần.",
            Address = "Phường Ninh Hải, Thị xã Ninh Hòa, Khánh Hòa",
            OpeningHours = "06:00 - 18:00",
            TicketPrice = "Miễn phí",
            IsFeatured = true,
            IsPublished = isPublished,
            ImageFile = imageFile
        };
    }

    private static IFormFile CreateValidPngFile(string fileName = "beach.png")
    {
        byte[] pngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];
        var stream = new MemoryStream(pngBytes);
        return new FormFile(stream, 0, pngBytes.Length, "ImageFile", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
    }

    [Fact]
    public async Task CreateAsync_ValidPublished_SetsAdminInvariantsAndAppearsInAdminAndPublic()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, publicSvc, _) = CreateServices(db);

        var id = await adminSvc.CreateAsync(BuildValidForm(categoryId, isPublished: true), "admin");

        var saved = await adminSvc.GetByIdAsync(id);
        Assert.NotNull(saved);
        Assert.Equal(OwnerTypes.Admin, saved.OwnerType);
        Assert.Equal(ApprovalStatuses.Approved, saved.ApprovalStatus);
        Assert.True(saved.IsPublished);
        Assert.Equal("bai-bien-doc-let", saved.Slug);

        var adminList = await adminSvc.GetPagedAsync(new AdminPlaceQuery());
        Assert.Contains(adminList.Items, p => p.Id == id);

        var publicList = await publicSvc.GetPagedAsync(new PlaceQuery());
        Assert.Contains(publicList.Items, p => p.Id == id);
    }

    [Fact]
    public async Task CreateAsync_Unpublished_VisibleInAdminButHiddenFromPublic()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, publicSvc, _) = CreateServices(db);

        var id = await adminSvc.CreateAsync(BuildValidForm(categoryId, isPublished: false), "admin");

        var adminList = await adminSvc.GetPagedAsync(new AdminPlaceQuery());
        Assert.Contains(adminList.Items, p => p.Id == id);

        var publicList = await publicSvc.GetPagedAsync(new PlaceQuery());
        Assert.DoesNotContain(publicList.Items, p => p.Id == id);
    }

    [Fact]
    public async Task CreateAsync_DuplicateSlug_AppendsSuffixWithoutError()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var firstId = await adminSvc.CreateAsync(BuildValidForm(categoryId), "admin");
        var secondId = await adminSvc.CreateAsync(BuildValidForm(categoryId), "admin");

        var first = await adminSvc.GetByIdAsync(firstId);
        var second = await adminSvc.GetByIdAsync(secondId);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal("bai-bien-doc-let", first.Slug);
        Assert.Equal("bai-bien-doc-let-2", second.Slug);
    }

    [Fact]
    public async Task CreateAsync_NonExistentCategory_ThrowsValidationException()
    {
        await using var db = CreateDb();
        await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var ex = await Assert.ThrowsAsync<AdminPlaceValidationException>(
            () => adminSvc.CreateAsync(BuildValidForm(categoryId: 99999), "admin"));

        Assert.Equal(nameof(AdminPlaceFormModel.CategoryId), ex.FieldName);
    }

    [Fact]
    public async Task UpdateAsync_ChangesInfoAndPreservesImageWhenNoNewFile()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var id = await adminSvc.CreateAsync(BuildValidForm(categoryId, imageFile: CreateValidPngFile()), "admin");
        var original = await adminSvc.GetByIdAsync(id);
        Assert.NotNull(original);
        var originalImage = original.ImageUrl;
        var originalSlug = original.Slug;

        var updateForm = BuildValidForm(categoryId, isPublished: false, imageFile: null);
        updateForm.Name = "Bãi biển Dốc Lết (Cập nhật)";

        var updated = await adminSvc.UpdateAsync(id, updateForm, "admin");

        Assert.True(updated);
        var after = await adminSvc.GetByIdAsync(id);
        Assert.NotNull(after);
        Assert.Equal("Bãi biển Dốc Lết (Cập nhật)", after.Name);
        Assert.False(after.IsPublished);
        Assert.NotNull(after.UpdatedAt);
        Assert.Equal(originalImage, after.ImageUrl);
        Assert.Equal(originalSlug, after.Slug);
    }

    [Fact]
    public async Task UpdateAsync_NonExistentId_ReturnsFalse()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var updated = await adminSvc.UpdateAsync(123456, BuildValidForm(categoryId), "admin");

        Assert.False(updated);
    }

    [Fact]
    public async Task DeleteAsync_RemovesRecordAndUploadedImage_ButPreservesSeedImage()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        // 1. Place with uploaded image -> file must be deleted
        var uploadedId = await adminSvc.CreateAsync(BuildValidForm(categoryId, imageFile: CreateValidPngFile()), "admin");
        var uploadedPlace = await adminSvc.GetByIdAsync(uploadedId);
        Assert.NotNull(uploadedPlace?.ImageUrl);
        var uploadedFilePath = Path.Combine(_tempWebRoot, uploadedPlace.ImageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(uploadedFilePath));

        var deletedUploaded = await adminSvc.DeleteAsync(uploadedId, "admin");
        Assert.True(deletedUploaded);
        Assert.Null(await adminSvc.GetByIdAsync(uploadedId));
        Assert.False(File.Exists(uploadedFilePath));

        // 2. Place with seed image -> file in uploads/seed/ must NOT be deleted
        var seedDir = Path.Combine(_tempWebRoot, "uploads", "seed");
        Directory.CreateDirectory(seedDir);
        var seedFilePath = Path.Combine(seedDir, "hon-mun.jpg");
        await File.WriteAllBytesAsync(seedFilePath, [0xFF, 0xD8, 0xFF, 0xE0]);

        var seedPlace = Place.CreateAdminPlace(
            name: "Đảo Hòn Mun",
            slug: "dao-hon-mun",
            summary: "Khu bảo tồn biển nổi tiếng tại vịnh Nha Trang.",
            description: "Khu bảo tồn biển Hòn Mun có hệ sinh thái san hô phong phú bậc nhất Việt Nam.",
            address: "Vịnh Nha Trang, Khánh Hòa",
            region: RegionType.NhaTrang,
            categoryId: categoryId,
            createdByUserId: 1,
            imageUrl: "/uploads/seed/hon-mun.jpg");
        db.Places.Add(seedPlace);
        await db.SaveChangesAsync();

        var deletedSeed = await adminSvc.DeleteAsync(seedPlace.Id, "admin");
        Assert.True(deletedSeed);
        Assert.Null(await adminSvc.GetByIdAsync(seedPlace.Id));
        Assert.True(File.Exists(seedFilePath));
    }

    [Fact]
    public async Task CreateAsync_InvalidFileFormatOrOver5MB_ThrowsAndLeavesNoRecordOrOrphanFile()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        // 1. Invalid extension (.exe)
        var badBytes = "MZ_NOT_AN_IMAGE"u8.ToArray();
        var badFile = new FormFile(new MemoryStream(badBytes), 0, badBytes.Length, "ImageFile", "malware.exe")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/octet-stream"
        };

        await Assert.ThrowsAsync<AdminPlaceValidationException>(
            () => adminSvc.CreateAsync(BuildValidForm(categoryId, imageFile: badFile), "admin"));

        // 2. Over 5MB
        var oversized = new byte[LocalFileUploadService.MaxFileSizeBytes + 1];
        oversized[0] = 0x89;
        oversized[1] = 0x50;
        oversized[2] = 0x4E;
        oversized[3] = 0x47;
        var bigFile = new FormFile(new MemoryStream(oversized), 0, oversized.Length, "ImageFile", "huge.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        await Assert.ThrowsAsync<AdminPlaceValidationException>(
            () => adminSvc.CreateAsync(BuildValidForm(categoryId, imageFile: bigFile), "admin"));

        // Verify no DB records created and no files left in uploads/places/
        Assert.Equal(0, await db.Places.CountAsync());
        var uploadsDir = Path.Combine(_tempWebRoot, "uploads", "places");
        if (Directory.Exists(uploadsDir))
        {
            Assert.Empty(Directory.GetFiles(uploadsDir));
        }
    }

    [Fact]
    public async Task UpdateAsync_TouristPendingPost_WithIsPublishedTrue_ForcesUnpublished_AndDoesNotThrow()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var touristPlace = Place.CreateTouristReview(
            name: "Đánh giá bãi biển Hòn Chồng",
            slug: "danh-gia-bai-bien-hon-chong",
            summary: "Trải nghiệm ngắm hoàng hôn tuyệt đẹp tại Hòn Chồng.",
            description: "Bãi đá Hòn Chồng có khung cảnh yên bình, thích hợp đi dạo buổi chiều cùng gia đình và bạn bè.",
            address: "Vĩnh Phước, Nha Trang, Khánh Hòa",
            authorName: "Nguyễn Văn A",
            authorEmail: "a@example.com",
            rating: 5,
            region: RegionType.NhaTrang,
            categoryId: categoryId,
            createdByUserId: 1);
        db.Places.Add(touristPlace);
        await db.SaveChangesAsync();

        var form = BuildValidForm(categoryId, isPublished: true);
        form.Name = "Đánh giá bãi biển Hòn Chồng (Đã biên tập)";

        var updated = await adminSvc.UpdateAsync(touristPlace.Id, form, "admin");

        Assert.True(updated);
        var after = await adminSvc.GetByIdAsync(touristPlace.Id);
        Assert.NotNull(after);
        Assert.False(after.IsPublished);
        Assert.Equal(ApprovalStatuses.Pending, after.ApprovalStatus);
    }

    [Fact]
    public async Task UpdateAsync_TouristRejectedPost_WithIsPublishedTrue_ForcesUnpublished_AndDoesNotThrow()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var touristPlace = Place.CreateTouristReview(
            name: "Đánh giá quán hải sản ven biển",
            slug: "danh-gia-quan-hai-san-ven-bien",
            summary: "Tóm tắt ngắn gọn về quán hải sản gần trung tâm.",
            description: "Nội dung đánh giá quán hải sản với không gian thoáng mát và giá cả hợp lý tại Nha Trang.",
            address: "Trần Phú, Nha Trang, Khánh Hòa",
            authorName: "Trần Thị B",
            authorEmail: "b@example.com",
            rating: 4,
            region: RegionType.NhaTrang,
            categoryId: categoryId,
            createdByUserId: 1);
        touristPlace.ApprovalStatus = ApprovalStatuses.Rejected;
        touristPlace.IsPublished = false;
        db.Places.Add(touristPlace);
        await db.SaveChangesAsync();

        var form = BuildValidForm(categoryId, isPublished: true);
        var updated = await adminSvc.UpdateAsync(touristPlace.Id, form, "admin");

        Assert.True(updated);
        var after = await adminSvc.GetByIdAsync(touristPlace.Id);
        Assert.NotNull(after);
        Assert.False(after.IsPublished);
        Assert.Equal(ApprovalStatuses.Rejected, after.ApprovalStatus);
    }

    [Fact]
    public async Task UpdateAsync_TouristApprovedPost_WithIsPublishedTrue_Publishes()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var touristPlace = Place.CreateTouristReview(
            name: "Đánh giá vịnh Ninh Vân yên tĩnh",
            slug: "danh-gia-vinh-ninh-van-yen-tinh",
            summary: "Vịnh Ninh Vân có làn nước trong vắt và không gian nghỉ dưỡng riêng tư.",
            description: "Trải nghiệm nghỉ dưỡng tại vịnh Ninh Vân rất đáng nhớ với cảnh quan thiên nhiên hoang sơ và dịch vụ chu đáo.",
            address: "Ninh Vân, Ninh Hòa, Khánh Hòa",
            authorName: "Lê Văn C",
            authorEmail: "c@example.com",
            rating: 5,
            region: RegionType.NhaTrang,
            categoryId: categoryId,
            createdByUserId: 1);
        touristPlace.ApprovalStatus = ApprovalStatuses.Approved;
        touristPlace.IsPublished = false;
        db.Places.Add(touristPlace);
        await db.SaveChangesAsync();

        var form = BuildValidForm(categoryId, isPublished: true);
        var updated = await adminSvc.UpdateAsync(touristPlace.Id, form, "admin");

        Assert.True(updated);
        var after = await adminSvc.GetByIdAsync(touristPlace.Id);
        Assert.NotNull(after);
        Assert.True(after.IsPublished);
        Assert.Equal(ApprovalStatuses.Approved, after.ApprovalStatus);
    }

    [Fact]
    public async Task UpdateAsync_AdminPlace_WithIsPublishedFalse_Unpublishes()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var id = await adminSvc.CreateAsync(BuildValidForm(categoryId, isPublished: true), "admin");

        var updated = await adminSvc.UpdateAsync(id, BuildValidForm(categoryId, isPublished: false), "admin");

        Assert.True(updated);
        var after = await adminSvc.GetByIdAsync(id);
        Assert.NotNull(after);
        Assert.False(after.IsPublished);
        Assert.Equal(OwnerTypes.Admin, after.OwnerType);
    }

    [Fact]
    public async Task CreateAsync_WhenSaveChangesThrowsDbUpdateException_CleansUpUploadedFile()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var slugService = new VietnameseSlugService(db);
        var uploadService = new LocalFileUploadService(_tempWebRoot, NullLogger<LocalFileUploadService>.Instance);

        var failingService = new AdminPlaceService(
            db,
            slugService,
            uploadService,
            NullLogger<AdminPlaceService>.Instance,
            saveChangesAsync: _ => throw new DbUpdateException("Simulated DB failure"),
            isSlugUniqueViolation: _ => false);

        var uploadsDir = Path.Combine(_tempWebRoot, "uploads", "places");
        var beforeCount = Directory.Exists(uploadsDir) ? Directory.GetFiles(uploadsDir).Length : 0;

        await Assert.ThrowsAsync<DbUpdateException>(
            () => failingService.CreateAsync(BuildValidForm(categoryId, imageFile: CreateValidPngFile()), "admin"));

        var afterCount = Directory.Exists(uploadsDir) ? Directory.GetFiles(uploadsDir).Length : 0;
        Assert.Equal(beforeCount, afterCount);
    }

    [Fact]
    public async Task UpdateAsync_WithNewImage_ReplacesImageUrlAndDeletesOldUploadedFile()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var id = await adminSvc.CreateAsync(BuildValidForm(categoryId, imageFile: CreateValidPngFile("old.png")), "admin");
        var before = await adminSvc.GetByIdAsync(id);
        Assert.NotNull(before?.ImageUrl);
        var oldPhysicalPath = Path.Combine(_tempWebRoot, before.ImageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(oldPhysicalPath));

        var updated = await adminSvc.UpdateAsync(id, BuildValidForm(categoryId, imageFile: CreateValidPngFile("new.png")), "admin");

        Assert.True(updated);
        var after = await adminSvc.GetByIdAsync(id);
        Assert.NotNull(after?.ImageUrl);
        Assert.NotEqual(before.ImageUrl, after.ImageUrl);
        Assert.False(File.Exists(oldPhysicalPath));

        var newPhysicalPath = Path.Combine(_tempWebRoot, after.ImageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(newPhysicalPath));
    }

    [Fact]
    public async Task UpdateAsync_WithNewImage_WhenOldImageIsSeed_PreservesSeedFile()
    {
        await using var db = CreateDb();
        var categoryId = await SeedAdminAndCategoryAsync(db);
        var (adminSvc, _, _) = CreateServices(db);

        var seedDir = Path.Combine(_tempWebRoot, "uploads", "seed");
        Directory.CreateDirectory(seedDir);
        var seedFilePath = Path.Combine(seedDir, "ponagar.jpg");
        await File.WriteAllBytesAsync(seedFilePath, [0xFF, 0xD8, 0xFF, 0xE0]);

        var seedPlace = Place.CreateAdminPlace(
            name: "Tháp Bà Ponagar",
            slug: "thap-ba-ponagar-seed",
            summary: "Di tích kiến trúc Chăm Pa cổ kính nổi tiếng tại Nha Trang.",
            description: "Tháp Bà Ponagar là quần thể kiến trúc Chăm Pa lớn nhất còn nguyên vẹn tại Khánh Hòa.",
            address: "2 Tháng 4, Vĩnh Phước, Nha Trang",
            region: RegionType.NhaTrang,
            categoryId: categoryId,
            createdByUserId: 1,
            imageUrl: "/uploads/seed/ponagar.jpg");
        db.Places.Add(seedPlace);
        await db.SaveChangesAsync();

        var updated = await adminSvc.UpdateAsync(seedPlace.Id, BuildValidForm(categoryId, imageFile: CreateValidPngFile("replace.png")), "admin");

        Assert.True(updated);
        var after = await adminSvc.GetByIdAsync(seedPlace.Id);
        Assert.NotNull(after?.ImageUrl);
        Assert.StartsWith("/uploads/places/", after.ImageUrl, StringComparison.Ordinal);
        Assert.True(File.Exists(seedFilePath));
    }
}
