using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class DbContextModelTests
{
    private const string DummySqlServerConnection =
        "Server=(localdb)\\mssqllocaldb;Database=NhaTrangTravelModelCheck;Trusted_Connection=True;";

    [Fact]
    public void InMemoryModel_ContainsExactlyFiveDomainEntities()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"ModelCheck_{Guid.NewGuid():N}")
            .Options;

        using var context = new ApplicationDbContext(options);

        var entityNames = context.Model
            .GetEntityTypes()
            .Select(e => e.ClrType.Name)
            .OrderBy(name => name)
            .ToArray();

        Assert.Equal(
            new[] { nameof(Article), nameof(Category), nameof(Place), nameof(Review), nameof(User) },
            entityNames);
    }

    [Fact]
    public async Task InMemoryDbContext_CanPersistAndReadThreeEntityGraph()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"GraphCheck_{Guid.NewGuid():N}")
            .Options;

        await using var context = new ApplicationDbContext(options);

        var user = new User
        {
            Username = "admin_test",
            Email = "admin@nhatrangtravel.local",
            PasswordHash = "$2a$12$placeholderhashvalueforinmemorytest0000000000000000000",
            FullName = "Quản trị viên",
            Role = "Admin",
            IsActive = false,
            CreatedAt = DateTime.UtcNow
        };

        var category = new Category
        {
            Name = "Biển & Đảo",
            Slug = "bien-va-dao",
            Description = "Các bãi biển và hòn đảo tại Nha Trang",
            DisplayOrder = 1,
            CreatedAt = DateTime.UtcNow
        };

        var place = new Place
        {
            Name = "Tháp Bà Ponagar",
            Slug = "thap-ba-ponagar",
            Summary = "Di tích lịch sử văn hóa Chăm Pa nổi tiếng",
            Description = "Mô tả chi tiết về Tháp Bà Ponagar tại Nha Trang.",
            Address = "61 Hai Tháng Tư, Vĩnh Phước, Nha Trang, Khánh Hòa",
            IsFeatured = true,
            IsPublished = false,
            ViewCount = 10,
            Category = category,
            CreatedByUser = user,
            CreatedAt = DateTime.UtcNow
        };

        context.Places.Add(place);
        await context.SaveChangesAsync();

        var savedPlace = await context.Places
            .Include(p => p.Category)
            .Include(p => p.CreatedByUser)
            .SingleAsync();

        Assert.Equal("Tháp Bà Ponagar", savedPlace.Name);
        Assert.Equal("Biển & Đảo", savedPlace.Category.Name);
        Assert.Equal("admin_test", savedPlace.CreatedByUser.Username);
        Assert.False(savedPlace.CreatedByUser.IsActive);
        Assert.False(savedPlace.IsPublished);
    }

    [Fact]
    public void SqlServerModel_ConfiguresAllTablesConstraintsForeignKeysAndIndexes()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(DummySqlServerConnection)
            .Options;

        using var context = new ApplicationDbContext(options);
        var model = context.GetService<IDesignTimeModel>().Model;

        var userEntity = Assert.IsAssignableFrom<IEntityType>(model.FindEntityType(typeof(User)));
        var categoryEntity = Assert.IsAssignableFrom<IEntityType>(model.FindEntityType(typeof(Category)));
        var placeEntity = Assert.IsAssignableFrom<IEntityType>(model.FindEntityType(typeof(Place)));

        Assert.Equal("Users", userEntity.GetTableName());
        Assert.Equal("Categories", categoryEntity.GetTableName());
        Assert.Equal("Places", placeEntity.GetTableName());

        // Primary keys
        Assert.Equal("PK_Users", userEntity.FindPrimaryKey()!.GetName());
        Assert.Equal("PK_Categories", categoryEntity.FindPrimaryKey()!.GetName());
        Assert.Equal("PK_Places", placeEntity.FindPrimaryKey()!.GetName());

        // Users column metadata
        AssertColumn(userEntity, nameof(User.Username), isNullable: false, maxLength: 50);
        AssertColumn(userEntity, nameof(User.Email), isNullable: false, maxLength: 100);
        AssertColumn(userEntity, nameof(User.PasswordHash), isNullable: false, maxLength: 255);
        AssertColumn(userEntity, nameof(User.FullName), isNullable: false, maxLength: 100);
        AssertColumn(userEntity, nameof(User.Role), isNullable: false, maxLength: 20);
        Assert.Equal("User", userEntity.FindProperty(nameof(User.Role))!.GetDefaultValue());
        Assert.Equal(true, userEntity.FindProperty(nameof(User.IsActive))!.GetDefaultValue());
        Assert.Equal("SYSUTCDATETIME()", userEntity.FindProperty(nameof(User.CreatedAt))!.GetDefaultValueSql());
        Assert.True(userEntity.FindProperty(nameof(User.UpdatedAt))!.IsNullable);

        // Categories column metadata
        AssertColumn(categoryEntity, nameof(Category.Name), isNullable: false, maxLength: 100);
        AssertColumn(categoryEntity, nameof(Category.Slug), isNullable: false, maxLength: 120);
        AssertColumn(categoryEntity, nameof(Category.Description), isNullable: true, maxLength: 500);
        Assert.Equal(0, categoryEntity.FindProperty(nameof(Category.DisplayOrder))!.GetDefaultValue());
        Assert.Equal("SYSUTCDATETIME()", categoryEntity.FindProperty(nameof(Category.CreatedAt))!.GetDefaultValueSql());

        // Places column metadata
        AssertColumn(placeEntity, nameof(Place.Name), isNullable: false, maxLength: 150);
        AssertColumn(placeEntity, nameof(Place.Slug), isNullable: false, maxLength: 180);
        AssertColumn(placeEntity, nameof(Place.Summary), isNullable: false, maxLength: 300);
        Assert.Equal("nvarchar(max)", placeEntity.FindProperty(nameof(Place.Description))!.GetColumnType());
        Assert.False(placeEntity.FindProperty(nameof(Place.Description))!.IsNullable);
        AssertColumn(placeEntity, nameof(Place.Address), isNullable: false, maxLength: 255);
        AssertColumn(placeEntity, nameof(Place.ImageUrl), isNullable: true, maxLength: 500);
        AssertColumn(placeEntity, nameof(Place.OpeningHours), isNullable: true, maxLength: 100);
        AssertColumn(placeEntity, nameof(Place.TicketPrice), isNullable: true, maxLength: 100);
        Assert.Equal(false, placeEntity.FindProperty(nameof(Place.IsFeatured))!.GetDefaultValue());
        Assert.Equal(true, placeEntity.FindProperty(nameof(Place.IsPublished))!.GetDefaultValue());
        Assert.Equal(0, placeEntity.FindProperty(nameof(Place.ViewCount))!.GetDefaultValue());
        AssertColumn(placeEntity, nameof(Place.Region), isNullable: false, maxLength: 20);
        Assert.Equal(RegionLabels.NhaTrangKey, placeEntity.FindProperty(nameof(Place.Region))!.GetDefaultValue());
        AssertColumn(placeEntity, nameof(Place.OwnerType), isNullable: false, maxLength: 10);
        Assert.Equal(OwnerTypes.Admin, placeEntity.FindProperty(nameof(Place.OwnerType))!.GetDefaultValue());
        AssertColumn(placeEntity, nameof(Place.ApprovalStatus), isNullable: false, maxLength: 20);
        Assert.Equal(ApprovalStatuses.Approved, placeEntity.FindProperty(nameof(Place.ApprovalStatus))!.GetDefaultValue());
        AssertColumn(placeEntity, nameof(Place.AuthorName), isNullable: true, maxLength: 100);
        AssertColumn(placeEntity, nameof(Place.AuthorEmail), isNullable: true, maxLength: 100);
        Assert.True(placeEntity.FindProperty(nameof(Place.Rating))!.IsNullable);
        Assert.Equal("decimal(18,0)", placeEntity.FindProperty(nameof(Place.DonationTotal))!.GetColumnType());
        Assert.False(placeEntity.FindProperty(nameof(Place.DonationTotal))!.IsNullable);
        Assert.Equal(0m, placeEntity.FindProperty(nameof(Place.DonationTotal))!.GetDefaultValue());
        Assert.Equal("datetime2", placeEntity.FindProperty(nameof(Place.BoostUntil))!.GetColumnType());
        Assert.True(placeEntity.FindProperty(nameof(Place.BoostUntil))!.IsNullable);
        Assert.False(placeEntity.FindProperty(nameof(Place.CategoryId))!.IsNullable);
        Assert.False(placeEntity.FindProperty(nameof(Place.CreatedByUserId))!.IsNullable);
        Assert.Equal("SYSUTCDATETIME()", placeEntity.FindProperty(nameof(Place.CreatedAt))!.GetDefaultValueSql());

        // Unique indexes
        AssertIndex(userEntity, "UQ_Users_Username", isUnique: true);
        AssertIndex(userEntity, "UQ_Users_Email", isUnique: true);
        AssertIndex(categoryEntity, "UQ_Categories_Name", isUnique: true);
        AssertIndex(categoryEntity, "UQ_Categories_Slug", isUnique: true);
        AssertIndex(placeEntity, "UQ_Places_Slug", isUnique: true);

        // Non-unique indexes on Places
        AssertIndex(placeEntity, "IX_Places_CategoryId", isUnique: false);
        AssertIndex(placeEntity, "IX_Places_CreatedByUserId", isUnique: false);
        AssertIndex(placeEntity, "IX_Places_Name", isUnique: false);
        AssertIndex(placeEntity, "IX_Places_Region", isUnique: false);
        AssertIndex(placeEntity, "IX_Places_ApprovalStatus", isUnique: false);

        var boostUntilIndex = AssertIndex(placeEntity, "IX_Places_BoostUntil", isUnique: false);
        Assert.Equal(new[] { nameof(Place.BoostUntil) }, boostUntilIndex.Properties.Select(p => p.Name).ToArray());
        // EF Core 8 convention: IsDescending == null means all ASC; non-null empty array means all DESC.
        Assert.NotNull(boostUntilIndex.IsDescending);
        Assert.Empty(boostUntilIndex.IsDescending);
        Assert.Equal("[BoostUntil] IS NOT NULL", boostUntilIndex.GetFilter());

        var publicIndex = AssertIndex(placeEntity, "IX_Places_Public", isUnique: false);
        Assert.Equal(
            new[] { nameof(Place.IsPublished), nameof(Place.ApprovalStatus) },
            publicIndex.Properties.Select(p => p.Name).ToArray());

        var publishedFeaturedIndex = AssertIndex(placeEntity, "IX_Places_Published_Featured", isUnique: false);
        Assert.Equal(
            new[] { nameof(Place.IsPublished), nameof(Place.IsFeatured), nameof(Place.CreatedAt) },
            publishedFeaturedIndex.Properties.Select(p => p.Name).ToArray());
        Assert.Equal(new[] { false, false, true }, publishedFeaturedIndex.IsDescending);

        // Foreign keys with NO ACTION
        var categoryFk = Assert.Single(placeEntity.GetForeignKeys(), fk => fk.GetConstraintName() == "FK_Places_Categories");
        Assert.Equal(DeleteBehavior.NoAction, categoryFk.DeleteBehavior);

        var userFk = Assert.Single(placeEntity.GetForeignKeys(), fk => fk.GetConstraintName() == "FK_Places_Users");
        Assert.Equal(DeleteBehavior.NoAction, userFk.DeleteBehavior);

        // Check constraints
        var roleCheck = Assert.Single(userEntity.GetCheckConstraints(), c => c.Name == "CK_Users_Role");
        Assert.Contains("Admin", roleCheck.Sql);
        Assert.Contains("User", roleCheck.Sql);

        var viewCountCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_ViewCount");
        Assert.Contains("ViewCount", viewCountCheck.Sql);

        var regionCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_Region");
        Assert.Contains("nha-trang", regionCheck.Sql);
        Assert.Contains("bac-nha-trang", regionCheck.Sql);
        Assert.Contains("nam-nha-trang", regionCheck.Sql);
        Assert.Contains("tay-nha-trang", regionCheck.Sql);

        var ownerTypeCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_OwnerType");
        Assert.Contains("admin", ownerTypeCheck.Sql);
        Assert.Contains("tourist", ownerTypeCheck.Sql);

        var approvalCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_ApprovalStatus");
        Assert.Contains("pending", approvalCheck.Sql);
        Assert.Contains("approved", approvalCheck.Sql);
        Assert.Contains("rejected", approvalCheck.Sql);

        var ratingCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_Rating");
        Assert.Contains("Rating", ratingCheck.Sql);

        var donationCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_DonationTotal");
        Assert.Contains("DonationTotal", donationCheck.Sql);

        var publishedApprovedCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_PublishedRequiresApproved");
        Assert.Contains("IsPublished", publishedApprovedCheck.Sql);
        Assert.Contains("ApprovalStatus", publishedApprovedCheck.Sql);

        var adminApprovedCheck = Assert.Single(placeEntity.GetCheckConstraints(), c => c.Name == "CK_Places_AdminAlwaysApproved");
        Assert.Contains("OwnerType", adminApprovedCheck.Sql);
        Assert.Contains("ApprovalStatus", adminApprovedCheck.Sql);
    }

    private static void AssertColumn(IEntityType entityType, string propertyName, bool isNullable, int maxLength)
    {
        var property = entityType.FindProperty(propertyName);
        Assert.NotNull(property);
        Assert.Equal(isNullable, property.IsNullable);
        Assert.Equal(maxLength, property.GetMaxLength());
        Assert.True(property.IsUnicode());
    }

    private static IIndex AssertIndex(IEntityType entityType, string databaseName, bool isUnique)
    {
        var index = Assert.Single(entityType.GetIndexes(), i => i.GetDatabaseName() == databaseName);
        Assert.Equal(isUnique, index.IsUnique);
        return index;
    }
}
