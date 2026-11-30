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
}
