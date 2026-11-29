using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;
using NhaTrangTravel.Web.Services;

namespace NhaTrangTravel.Tests;

public class DbSeederTests
{
    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"SeederCheck_{Guid.NewGuid():N}")
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public async Task SeedAsync_FirstRun_CreatesThreeUsersFiveCategoriesAndFourteenPlaces()
    {
        await using var context = CreateContext();

        await DbSeeder.SeedAsync(context, new FakePasswordHashService(), NullLogger.Instance);

        Assert.Equal(DbSeeder.SampleUserCount, await context.Users.CountAsync());
        Assert.Equal(DbSeeder.SampleCategoryCount, await context.Categories.CountAsync());
        Assert.Equal(DbSeeder.SamplePlaceCount, await context.Places.CountAsync());
    }

    [Fact]
    public async Task SeedAsync_SecondRun_DoesNotCreateDuplicates()
    {
        await using var context = CreateContext();
        var hasher = new FakePasswordHashService();

        await DbSeeder.SeedAsync(context, hasher, NullLogger.Instance);
        await DbSeeder.SeedAsync(context, hasher, NullLogger.Instance);

        Assert.Equal(DbSeeder.SampleUserCount, await context.Users.CountAsync());
        Assert.Equal(DbSeeder.SampleCategoryCount, await context.Categories.CountAsync());
        Assert.Equal(DbSeeder.SamplePlaceCount, await context.Places.CountAsync());
    }

    [Fact]
    public async Task SeedAsync_UsesBcryptForAdminPassword()
    {
        await using var context = CreateContext();
        var hasher = new BcryptPasswordHashService();

        await DbSeeder.SeedAsync(context, hasher, NullLogger.Instance);

        var admin = await context.Users.SingleAsync(u => u.Username == DbSeeder.AdminUsername);
        Assert.StartsWith("$2", admin.PasswordHash);
        Assert.NotEqual(DbSeeder.AdminPassword, admin.PasswordHash);
        Assert.True(hasher.Verify(DbSeeder.AdminPassword, admin.PasswordHash));
    }

    [Fact]
    public async Task SeedAsync_LockedUserIsInactive()
    {
        await using var context = CreateContext();

        await DbSeeder.SeedAsync(context, new FakePasswordHashService(), NullLogger.Instance);

        var locked = await context.Users.SingleAsync(u => u.Username == DbSeeder.LockedUsername);
        Assert.False(locked.IsActive);
    }

    [Fact]
    public async Task SeedAsync_PlaceSlugsAreUnique()
    {
        await using var context = CreateContext();

        await DbSeeder.SeedAsync(context, new FakePasswordHashService(), NullLogger.Instance);

        var slugs = await context.Places.Select(p => p.Slug).ToListAsync();
        Assert.Equal(slugs.Count, slugs.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public async Task SeedAsync_EveryPlaceReferencesExistingCategoryAndAdmin()
    {
        await using var context = CreateContext();

        await DbSeeder.SeedAsync(context, new FakePasswordHashService(), NullLogger.Instance);

        var places = await context.Places.ToListAsync();
        Assert.NotEmpty(places);

        var categoryIds = await context.Categories.Select(c => c.Id).ToListAsync();
        var adminId = await context.Users
            .Where(u => u.Username == DbSeeder.AdminUsername)
            .Select(u => u.Id)
            .SingleAsync();

        Assert.All(places, place =>
        {
            Assert.Contains(place.CategoryId, categoryIds);
            Assert.Equal(adminId, place.CreatedByUserId);
            Assert.True(place.IsPublished);
            Assert.Equal(OwnerTypes.Admin, place.OwnerType);
            Assert.Equal(ApprovalStatuses.Approved, place.ApprovalStatus);
            Assert.Equal(0m, place.DonationTotal);
            Assert.True(RegionLabels.TryParse(place.Region, out _));
        });
    }

    [Fact]
    public async Task SeedAsync_AssignsGeographicRegionsAcrossAllFourAreas()
    {
        await using var context = CreateContext();

        await DbSeeder.SeedAsync(context, new FakePasswordHashService(), NullLogger.Instance);

        var regionsBySlug = await context.Places
            .ToDictionaryAsync(p => p.Slug, p => p.Region, StringComparer.OrdinalIgnoreCase);

        Assert.Equal(RegionLabels.NhaTrangKey, regionsBySlug["cho-dam"]);
        Assert.Equal(RegionLabels.BacNhaTrangKey, regionsBySlug["hon-chong"]);
        Assert.Equal(RegionLabels.BacNhaTrangKey, regionsBySlug["thap-ba-ponagar"]);
        Assert.Equal(RegionLabels.NamNhaTrangKey, regionsBySlug["bai-dai-cam-ranh"]);
        Assert.Equal(RegionLabels.NamNhaTrangKey, regionsBySlug["hon-mun"]);
        Assert.Equal(RegionLabels.TayNhaTrangKey, regionsBySlug["thac-yang-bay"]);

        var distinctRegions = regionsBySlug.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToHashSet();
        Assert.Equal(4, distinctRegions.Count);
    }

    [Fact]
    public async Task SeedAsync_TopsUpMissingRowsWithoutDuplicatingOthers()
    {
        await using var context = CreateContext();
        var hasher = new FakePasswordHashService();
        await DbSeeder.SeedAsync(context, hasher, NullLogger.Instance);

        // Simulate an admin deleting one category (and its places) and one place.
        var removedCategory = await context.Categories.SingleAsync(c => c.Slug == "vui-choi-va-giai-tri");
        context.Places.RemoveRange(context.Places.Where(p => p.CategoryId == removedCategory.Id));
        context.Categories.Remove(removedCategory);
        var removedPlace = await context.Places.SingleAsync(p => p.Slug == "hon-chong");
        context.Places.Remove(removedPlace);
        await context.SaveChangesAsync();

        await DbSeeder.SeedAsync(context, hasher, NullLogger.Instance);

        Assert.Equal(DbSeeder.SampleUserCount, await context.Users.CountAsync());
        Assert.Equal(DbSeeder.SampleCategoryCount, await context.Categories.CountAsync());
        Assert.Equal(DbSeeder.SamplePlaceCount, await context.Places.CountAsync());
        Assert.True(await context.Categories.AnyAsync(c => c.Slug == "vui-choi-va-giai-tri"));
        Assert.True(await context.Places.AnyAsync(p => p.Slug == "hon-chong"));
    }

    /// <summary>
    /// Fast non-BCrypt hasher for persistence/idempotency tests so they do not pay the
    /// BCrypt work factor on every run. BCrypt itself is exercised by <see cref="SeedAsync_UsesBcryptForAdminPassword"/>.
    /// </summary>
    private sealed class FakePasswordHashService : IPasswordHashService
    {
        public string Hash(string password) => $"fake${password}";

        public bool Verify(string password, string hash) => hash == $"fake${password}";
    }
}
