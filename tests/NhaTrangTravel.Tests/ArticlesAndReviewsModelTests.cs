using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NhaTrangTravel.Web.Data;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Tests;

public class ArticlesAndReviewsModelTests
{
    private const string DummySqlServerConnection =
        "Server=(localdb)\\mssqllocaldb;Database=NhaTrangTravelArticlesReviewsCheck;Trusted_Connection=True;";

    [Fact]
    public async Task InMemoryDbContext_EnsureCreated_CanPersistArticleAndReview()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(databaseName: $"ArticlesReviews_{Guid.NewGuid():N}")
            .Options;

        await using var context = new ApplicationDbContext(options);
        Assert.True(await context.Database.EnsureCreatedAsync());

        var user = new User
        {
            Username = "reviewer01",
            Email = "reviewer01@nhatrang.local",
            PasswordHash = "$2a$12$placeholderhashvalueforinmemorytest0000000000000000000",
            FullName = "Người dùng thử nghiệm",
            Role = "User",
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var category = new Category
        {
            Name = "Biển & Đảo",
            Slug = "bien-va-dao",
            DisplayOrder = 1,
            CreatedAt = DateTime.UtcNow
        };

        var place = Place.CreateAdminPlace(
            name: "Vịnh Nha Trang",
            slug: "vinh-nha-trang",
            summary: "Vịnh biển đẹp bậc nhất Việt Nam.",
            description: "Mô tả chi tiết Vịnh Nha Trang.",
            address: "Nha Trang, Khánh Hòa",
            region: RegionType.NhaTrang,
            categoryId: 0,
            createdByUserId: 0);
        place.Category = category;
        place.CreatedByUser = user;

        var article = new Article
        {
            Title = "Kinh nghiệm du lịch Bắc Nha Trang",
            Slug = "kinh-nghiem-du-lich-bac-nha-trang",
            Summary = "Tóm tắt hành trình khám phá Bắc Nha Trang.",
            Content = "Nội dung bài viết chi tiết.",
            Region = RegionLabels.BacNhaTrangKey,
            Category = category,
            AuthorUser = user,
            AuthorName = "Người dùng thử nghiệm",
            AuthorEmail = "reviewer01@nhatrang.local",
            Status = ArticleStatuses.Pending,
            CreatedAt = DateTime.UtcNow
        };

        var review = new Review
        {
            Place = place,
            User = user,
            Rating = 5,
            Comment = "Cảnh biển rất đẹp và sạch sẽ.",
            CreatedAt = DateTime.UtcNow
        };

        context.Articles.Add(article);
        context.Reviews.Add(review);
        await context.SaveChangesAsync();

        var savedArticle = await context.Articles
            .Include(a => a.Category)
            .Include(a => a.AuthorUser)
            .SingleAsync();
        Assert.Equal("kinh-nghiem-du-lich-bac-nha-trang", savedArticle.Slug);
        Assert.Equal(ArticleStatuses.Pending, savedArticle.Status);
        Assert.Equal("Biển & Đảo", savedArticle.Category!.Name);
        Assert.Equal("reviewer01", savedArticle.AuthorUser!.Username);

        var savedReview = await context.Reviews
            .Include(r => r.Place)
            .Include(r => r.User)
            .SingleAsync();
        Assert.Equal(5, savedReview.Rating);
        Assert.Equal("Vịnh Nha Trang", savedReview.Place.Name);
        Assert.Equal("reviewer01", savedReview.User.Username);
    }

    [Fact]
    public void SqlServerModel_ConfiguresArticlesTableConstraintsForeignKeysAndIndexes()
    {
        var model = BuildSqlServerDesignTimeModel();
        var articleEntity = Assert.IsAssignableFrom<IEntityType>(model.FindEntityType(typeof(Article)));

        Assert.Equal("Articles", articleEntity.GetTableName());
        Assert.Equal("PK_Articles", articleEntity.FindPrimaryKey()!.GetName());

        // Columns & defaults
        AssertColumn(articleEntity, nameof(Article.Title), isNullable: false, maxLength: 200);
        AssertColumn(articleEntity, nameof(Article.Slug), isNullable: false, maxLength: 220);
        AssertColumn(articleEntity, nameof(Article.Summary), isNullable: true, maxLength: 500);
        Assert.Equal("nvarchar(max)", articleEntity.FindProperty(nameof(Article.Content))!.GetColumnType());
        Assert.False(articleEntity.FindProperty(nameof(Article.Content))!.IsNullable);
        AssertColumn(articleEntity, nameof(Article.ImageUrl), isNullable: true, maxLength: 500);
        AssertColumn(articleEntity, nameof(Article.Region), isNullable: false, maxLength: 20);
        Assert.True(articleEntity.FindProperty(nameof(Article.CategoryId))!.IsNullable);
        Assert.True(articleEntity.FindProperty(nameof(Article.AuthorUserId))!.IsNullable);
        AssertColumn(articleEntity, nameof(Article.AuthorName), isNullable: false, maxLength: 100);
        AssertColumn(articleEntity, nameof(Article.AuthorEmail), isNullable: true, maxLength: 100);
        AssertColumn(articleEntity, nameof(Article.Status), isNullable: false, maxLength: 20);
        Assert.Equal(ArticleStatuses.Pending, articleEntity.FindProperty(nameof(Article.Status))!.GetDefaultValue());
        Assert.Equal(false, articleEntity.FindProperty(nameof(Article.IsFeatured))!.GetDefaultValue());
        Assert.Equal("decimal(18,0)", articleEntity.FindProperty(nameof(Article.DonationTotal))!.GetColumnType());
        Assert.Equal(0m, articleEntity.FindProperty(nameof(Article.DonationTotal))!.GetDefaultValue());
        Assert.Equal("datetime2", articleEntity.FindProperty(nameof(Article.BoostUntil))!.GetColumnType());
        Assert.True(articleEntity.FindProperty(nameof(Article.BoostUntil))!.IsNullable);
        Assert.Equal(0, articleEntity.FindProperty(nameof(Article.ViewCount))!.GetDefaultValue());
        Assert.Equal("SYSUTCDATETIME()", articleEntity.FindProperty(nameof(Article.CreatedAt))!.GetDefaultValueSql());
        Assert.True(articleEntity.FindProperty(nameof(Article.UpdatedAt))!.IsNullable);

        // Check constraints
        var checkNames = articleEntity.GetCheckConstraints().Select(c => c.Name).OrderBy(n => n).ToArray();
        Assert.Equal(
            new[]
            {
                "CK_Articles_DonationTotal",
                "CK_Articles_Region",
                "CK_Articles_Status",
                "CK_Articles_ViewCount"
            },
            checkNames);

        // Foreign keys (NO ACTION)
        var categoryFk = Assert.Single(articleEntity.GetForeignKeys(), fk => fk.GetConstraintName() == "FK_Articles_Categories");
        Assert.Equal(DeleteBehavior.NoAction, categoryFk.DeleteBehavior);

        var userFk = Assert.Single(articleEntity.GetForeignKeys(), fk => fk.GetConstraintName() == "FK_Articles_Users");
        Assert.Equal(DeleteBehavior.NoAction, userFk.DeleteBehavior);

        // Indexes
        AssertIndex(articleEntity, "UQ_Articles_Slug", isUnique: true);
        AssertIndex(articleEntity, "IX_Articles_Status", isUnique: false);
        AssertIndex(articleEntity, "IX_Articles_Region", isUnique: false);
        AssertIndex(articleEntity, "IX_Articles_CategoryId", isUnique: false);
        AssertIndex(articleEntity, "IX_Articles_AuthorUserId", isUnique: false);

        var boostIndex = AssertIndex(articleEntity, "IX_Articles_BoostUntil", isUnique: false);
        Assert.Equal(new[] { nameof(Article.BoostUntil) }, boostIndex.Properties.Select(p => p.Name).ToArray());
        Assert.Equal("[BoostUntil] IS NOT NULL", boostIndex.GetFilter());
        // EF Core 8 convention: IsDescending non-null empty array means all columns DESC.
        Assert.NotNull(boostIndex.IsDescending);
        Assert.Empty(boostIndex.IsDescending);
    }

    [Fact]
    public void SqlServerModel_ConfiguresReviewsTableConstraintsForeignKeysAndIndexes()
    {
        var model = BuildSqlServerDesignTimeModel();
        var reviewEntity = Assert.IsAssignableFrom<IEntityType>(model.FindEntityType(typeof(Review)));

        Assert.Equal("Reviews", reviewEntity.GetTableName());
        Assert.Equal("PK_Reviews", reviewEntity.FindPrimaryKey()!.GetName());

        // Columns & defaults
        Assert.False(reviewEntity.FindProperty(nameof(Review.PlaceId))!.IsNullable);
        Assert.False(reviewEntity.FindProperty(nameof(Review.UserId))!.IsNullable);
        Assert.False(reviewEntity.FindProperty(nameof(Review.Rating))!.IsNullable);
        AssertColumn(reviewEntity, nameof(Review.Comment), isNullable: true, maxLength: 1000);
        Assert.Equal("SYSUTCDATETIME()", reviewEntity.FindProperty(nameof(Review.CreatedAt))!.GetDefaultValueSql());
        Assert.True(reviewEntity.FindProperty(nameof(Review.UpdatedAt))!.IsNullable);

        // Check constraint
        var ratingCheck = Assert.Single(reviewEntity.GetCheckConstraints());
        Assert.Equal("CK_Reviews_Rating", ratingCheck.Name);
        Assert.Equal("[Rating] BETWEEN 1 AND 5", ratingCheck.Sql);

        // Foreign keys: PlaceId = CASCADE, UserId = NO ACTION
        var placeFk = Assert.Single(reviewEntity.GetForeignKeys(), fk => fk.GetConstraintName() == "FK_Reviews_Places");
        Assert.Equal(DeleteBehavior.Cascade, placeFk.DeleteBehavior);

        var userFk = Assert.Single(reviewEntity.GetForeignKeys(), fk => fk.GetConstraintName() == "FK_Reviews_Users");
        Assert.Equal(DeleteBehavior.NoAction, userFk.DeleteBehavior);

        // Indexes: UQ_Reviews_Place_User + IX_Reviews_UserId, NO IX_Reviews_PlaceId
        var uniqueIndex = AssertIndex(reviewEntity, "UQ_Reviews_Place_User", isUnique: true);
        Assert.Equal(
            new[] { nameof(Review.PlaceId), nameof(Review.UserId) },
            uniqueIndex.Properties.Select(p => p.Name).ToArray());

        AssertIndex(reviewEntity, "IX_Reviews_UserId", isUnique: false);
        Assert.DoesNotContain(reviewEntity.GetIndexes(), i => i.GetDatabaseName() == "IX_Reviews_PlaceId");
    }

    private static IModel BuildSqlServerDesignTimeModel()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(DummySqlServerConnection)
            .Options;

        using var context = new ApplicationDbContext(options);
        return context.GetService<IDesignTimeModel>().Model;
    }

    private static void AssertColumn(IEntityType entityType, string propertyName, bool isNullable, int maxLength)
    {
        var property = entityType.FindProperty(propertyName);
        Assert.NotNull(property);
        Assert.Equal(isNullable, property.IsNullable);
        Assert.Equal(maxLength, property.GetMaxLength());
        Assert.True(property.IsUnicode());
    }

    private static IIndex AssertIndex(IEntityType entityType, string indexName, bool isUnique)
    {
        var index = Assert.Single(entityType.GetIndexes(), i => i.GetDatabaseName() == indexName);
        Assert.Equal(isUnique, index.IsUnique);
        return index;
    }
}
