using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

internal sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => utcNow;
}

/// <summary>
/// Helper tạo <see cref="ApplicationDbContext"/> dùng EF Core InMemory cho unit test nhanh.
/// LƯU Ý GIỚI HẠN: EF Core InMemory KHÔNG áp dụng CHECK constraint, DEFAULT constraint hay
/// collation/filtered index của SQL Server; test xanh ở đây không chứng minh DB chấp nhận dữ liệu.
/// Việc xác minh CHECK constraint và schema phải thực hiện trực tiếp trên SQL Server thật.
/// </summary>
internal static class PlaceTestDbHelper
{
    public static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase($"PlaceServiceTest_{Guid.NewGuid():N}")
            .Options;
        return new ApplicationDbContext(options);
    }

    public static async Task<(User Admin, Category Beach, Category Culture)> SeedBaseEntitiesAsync(
        ApplicationDbContext db)
    {
        var admin = new User
        {
            Username = "admin",
            Email = "admin@nhatrang.local",
            PasswordHash = "fake$hash",
            FullName = "Quản trị viên",
            Role = "Admin",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var beach = new Category
        {
            Name = "Biển & Đảo",
            Slug = "bien-va-dao",
            DisplayOrder = 1,
            CreatedAt = DateTime.UtcNow
        };

        var culture = new Category
        {
            Name = "Di tích & Tâm linh",
            Slug = "di-tich-va-tam-linh",
            DisplayOrder = 2,
            CreatedAt = DateTime.UtcNow
        };

        db.Users.Add(admin);
        db.Categories.AddRange(beach, culture);
        await db.SaveChangesAsync();

        return (admin, beach, culture);
    }

    public static Place CreatePlace(
        int categoryId,
        int userId,
        string name,
        string slug,
        string region = RegionLabels.NhaTrangKey,
        string ownerType = OwnerTypes.Admin,
        string approvalStatus = ApprovalStatuses.Approved,
        bool isPublished = true,
        bool isFeatured = false,
        DateTime? boostUntil = null,
        DateTime? createdAt = null,
        string? summary = null,
        string? description = null,
        int viewCount = 0)
    {
        return new Place
        {
            Name = name,
            Slug = slug,
            Summary = summary ?? $"Tóm tắt {name}",
            Description = description ?? $"Mô tả chi tiết {name}",
            Address = "Nha Trang, Khánh Hòa",
            CategoryId = categoryId,
            CreatedByUserId = userId,
            Region = region,
            OwnerType = ownerType,
            ApprovalStatus = approvalStatus,
            IsPublished = isPublished,
            IsFeatured = isFeatured,
            BoostUntil = boostUntil,
            CreatedAt = createdAt ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            ViewCount = viewCount
        };
    }
}
