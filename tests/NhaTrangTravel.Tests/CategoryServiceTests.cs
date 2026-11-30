using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

/// <summary>
/// Kiểm thử đơn vị (EF Core InMemory) cho <see cref="CategoryService"/>:
/// CRUD danh mục, sinh slug duy nhất, chặn trùng tên không phân biệt hoa thường/dấu,
/// chặn xóa khi còn địa điểm và đếm chính xác số lượng địa điểm từng danh mục.
/// </summary>
public class CategoryServiceTests
{
    private static (ApplicationDbContext Db, CategoryService Service) CreateService()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"CategorySvc_{Guid.NewGuid():N}")
            .Options;

        var db = new ApplicationDbContext(options);
        var slugService = new VietnameseSlugService(db);
        var httpContextAccessor = new HttpContextAccessor();
        var service = new CategoryService(
            db,
            slugService,
            httpContextAccessor,
            NullLogger<CategoryService>.Instance);

        return (db, service);
    }

    [Fact]
    public async Task CreateAsync_ValidModel_GeneratesSlugAndPersists()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var id = await service.CreateAsync(new CategoryFormModel
        {
            Name = "Biển đảo Nha Trang",
            Description = "Các bãi biển và hòn đảo đẹp",
            DisplayOrder = 1
        });

        var saved = await db.Categories.FindAsync(id);
        Assert.NotNull(saved);
        Assert.Equal("Biển đảo Nha Trang", saved!.Name);
        Assert.Equal("bien-dao-nha-trang", saved.Slug);
        Assert.Equal("Các bãi biển và hòn đảo đẹp", saved.Description);
        Assert.Equal(1, saved.DisplayOrder);
    }

    [Fact]
    public async Task CreateAsync_DuplicateName_ThrowsAndDoesNotCreate()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        await service.CreateAsync(new CategoryFormModel { Name = "Ẩm thực", DisplayOrder = 1 });

        var ex = await Assert.ThrowsAsync<DuplicateCategoryException>(() =>
            service.CreateAsync(new CategoryFormModel { Name = "Ẩm thực", DisplayOrder = 2 }));

        Assert.Equal(nameof(CategoryFormModel.Name), ex.FieldName);
        Assert.Equal(1, await db.Categories.CountAsync());
    }

    [Theory]
    [InlineData("Biển đảo", "BIỂN ĐẢO")]
    [InlineData("Biển đảo", "bien dao")]
    [InlineData("Di tích lịch sử", "DI TICH LICH SU")]
    public async Task CreateAsync_DuplicateNameDifferentCaseOrAccents_ThrowsAndBlocks(
        string firstName,
        string secondName)
    {
        var (db, service) = CreateService();
        await using var _ = db;

        await service.CreateAsync(new CategoryFormModel { Name = firstName, DisplayOrder = 1 });

        await Assert.ThrowsAsync<DuplicateCategoryException>(() =>
            service.CreateAsync(new CategoryFormModel { Name = secondName, DisplayOrder = 2 }));

        Assert.Equal(1, await db.Categories.CountAsync());
    }

    [Fact]
    public async Task CreateAsync_DifferentNameSameSlug_AppendsNumericSuffix()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var id1 = await service.CreateAsync(new CategoryFormModel { Name = "Biển Đảo", DisplayOrder = 1 });
        var id2 = await service.CreateAsync(new CategoryFormModel { Name = "Biển - Đảo", DisplayOrder = 2 });

        var cat1 = await db.Categories.FindAsync(id1);
        var cat2 = await db.Categories.FindAsync(id2);

        Assert.Equal("bien-dao", cat1!.Slug);
        Assert.Equal("bien-dao-2", cat2!.Slug);
    }

    [Fact]
    public async Task UpdateAsync_RenameCategory_RegeneratesUniqueSlug()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var id = await service.CreateAsync(new CategoryFormModel { Name = "Biển đảo", DisplayOrder = 1 });

        var updated = await service.UpdateAsync(id, new CategoryFormModel
        {
            Name = "Vịnh và Đảo",
            Description = "Mô tả mới",
            DisplayOrder = 3
        });

        Assert.True(updated);
        var saved = await db.Categories.FindAsync(id);
        Assert.Equal("Vịnh và Đảo", saved!.Name);
        Assert.Equal("vinh-va-dao", saved.Slug);
        Assert.Equal("Mô tả mới", saved.Description);
        Assert.Equal(3, saved.DisplayOrder);
        Assert.NotNull(saved.UpdatedAt);
    }

    [Fact]
    public async Task UpdateAsync_NonExistentId_ReturnsFalse()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var updated = await service.UpdateAsync(9999, new CategoryFormModel
        {
            Name = "Không tồn tại",
            DisplayOrder = 1
        });

        Assert.False(updated);
    }

    [Fact]
    public async Task DeleteAsync_CategoryWithPlaces_ReturnsHasPlacesAndDoesNotDelete()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var catId = await service.CreateAsync(new CategoryFormModel { Name = "Biển đảo", DisplayOrder = 1 });
        db.Places.AddRange(
            new Place { Name = "Hòn Mun", Slug = "hon-mun", CategoryId = catId, CreatedAt = DateTime.UtcNow },
            new Place { Name = "Hòn Tằm", Slug = "hon-tam", CategoryId = catId, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var result = await service.DeleteAsync(catId);

        Assert.False(result.Succeeded);
        Assert.Equal(CategoryDeleteStatus.HasPlaces, result.Status);
        Assert.Equal(2, result.PlaceCount);
        Assert.Contains("2", result.Reason);
        Assert.NotNull(await db.Categories.FindAsync(catId));
    }

    [Fact]
    public async Task DeleteAsync_EmptyCategory_DeletesAndReturnsOk()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var catId = await service.CreateAsync(new CategoryFormModel { Name = "Danh mục rỗng", DisplayOrder = 1 });

        var result = await service.DeleteAsync(catId);

        Assert.True(result.Succeeded);
        Assert.Equal(CategoryDeleteStatus.Ok, result.Status);
        Assert.Null(await db.Categories.FindAsync(catId));
    }

    [Fact]
    public async Task DeleteAsync_NonExistentId_ReturnsNotFound()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var result = await service.DeleteAsync(4242);

        Assert.False(result.Succeeded);
        Assert.Equal(CategoryDeleteStatus.NotFound, result.Status);
    }

    [Fact]
    public async Task GetAllWithPlaceCountAsync_ReturnsAccurateCountsOrderedByDisplayOrder()
    {
        var (db, service) = CreateService();
        await using var _ = db;

        var catB = await service.CreateAsync(new CategoryFormModel { Name = "Ẩm thực", DisplayOrder = 2 });
        var catA = await service.CreateAsync(new CategoryFormModel { Name = "Biển đảo", DisplayOrder = 1 });

        db.Places.AddRange(
            new Place { Name = "Bãi Dài", Slug = "bai-dai", CategoryId = catA, CreatedAt = DateTime.UtcNow },
            new Place { Name = "Hòn Chồng", Slug = "hon-chong", CategoryId = catA, CreatedAt = DateTime.UtcNow },
            new Place { Name = "Nem nướng Ninh Hòa", Slug = "nem-nuong", CategoryId = catB, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        var items = await service.GetAllWithPlaceCountAsync();

        Assert.Equal(2, items.Count);
        Assert.Equal("Biển đảo", items[0].Name);
        Assert.Equal(2, items[0].PlaceCount);
        Assert.Equal("Ẩm thực", items[1].Name);
        Assert.Equal(1, items[1].PlaceCount);
    }
}
