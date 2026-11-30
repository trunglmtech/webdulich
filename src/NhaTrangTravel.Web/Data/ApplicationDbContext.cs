using Microsoft.EntityFrameworkCore;
using NhaTrangTravel.Web.Models;

namespace NhaTrangTravel.Web.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<Category> Categories => Set<Category>();

    public DbSet<Place> Places => Set<Place>();

    public DbSet<Article> Articles => Set<Article>();

    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureUser(modelBuilder);
        ConfigureCategory(modelBuilder);
        ConfigurePlace(modelBuilder);
        ConfigureArticle(modelBuilder);
        ConfigureReview(modelBuilder);
    }

    private static void ConfigureUser(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users", table =>
            {
                table.HasCheckConstraint("CK_Users_Role", "[Role] IN (N'Admin', N'User')");
            });

            entity.HasKey(u => u.Id)
                .HasName("PK_Users");

            entity.Property(u => u.Id)
                .ValueGeneratedOnAdd();

            entity.Property(u => u.Username)
                .IsRequired()
                .HasMaxLength(50)
                .IsUnicode(true);

            entity.Property(u => u.Email)
                .IsRequired()
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(u => u.PasswordHash)
                .IsRequired()
                .HasMaxLength(255)
                .IsUnicode(true);

            entity.Property(u => u.FullName)
                .IsRequired()
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(u => u.Role)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(true)
                .HasDefaultValue("User")
                .ValueGeneratedNever();

            entity.Property(u => u.IsActive)
                .IsRequired()
                .HasDefaultValue(true)
                .ValueGeneratedNever();

            entity.Property(u => u.CreatedAt)
                .IsRequired()
                .HasColumnType("datetime2")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(u => u.UpdatedAt)
                .HasColumnType("datetime2");

            entity.HasIndex(u => u.Username)
                .IsUnique()
                .HasDatabaseName("UQ_Users_Username");

            entity.HasIndex(u => u.Email)
                .IsUnique()
                .HasDatabaseName("UQ_Users_Email");
        });
    }

    private static void ConfigureCategory(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");

            entity.HasKey(c => c.Id)
                .HasName("PK_Categories");

            entity.Property(c => c.Id)
                .ValueGeneratedOnAdd();

            entity.Property(c => c.Name)
                .IsRequired()
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(c => c.Slug)
                .IsRequired()
                .HasMaxLength(120)
                .IsUnicode(true);

            entity.Property(c => c.Description)
                .HasMaxLength(500)
                .IsUnicode(true);

            entity.Property(c => c.DisplayOrder)
                .IsRequired()
                .HasDefaultValue(0)
                .ValueGeneratedNever();

            entity.Property(c => c.CreatedAt)
                .IsRequired()
                .HasColumnType("datetime2")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(c => c.UpdatedAt)
                .HasColumnType("datetime2");

            entity.HasIndex(c => c.Name)
                .IsUnique()
                .HasDatabaseName("UQ_Categories_Name");

            entity.HasIndex(c => c.Slug)
                .IsUnique()
                .HasDatabaseName("UQ_Categories_Slug");
        });
    }

    private static void ConfigurePlace(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Place>(entity =>
        {
            entity.ToTable("Places", table =>
            {
                table.HasCheckConstraint("CK_Places_ViewCount", "[ViewCount] >= 0");
                table.HasCheckConstraint(
                    "CK_Places_Region",
                    "[Region] IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')");
                table.HasCheckConstraint(
                    "CK_Places_OwnerType",
                    "[OwnerType] IN (N'admin', N'tourist')");
                table.HasCheckConstraint(
                    "CK_Places_ApprovalStatus",
                    "[ApprovalStatus] IN (N'pending', N'approved', N'rejected')");
                table.HasCheckConstraint(
                    "CK_Places_Rating",
                    "[Rating] IS NULL OR ([Rating] >= 1 AND [Rating] <= 5)");
                table.HasCheckConstraint(
                    "CK_Places_DonationTotal",
                    "[DonationTotal] >= 0");
                // INV-3 & INV-5: Không bao giờ cho phép xuất bản bài chưa được duyệt (pending/rejected).
                table.HasCheckConstraint(
                    "CK_Places_PublishedRequiresApproved",
                    "[IsPublished] = 0 OR [ApprovalStatus] = N'approved'");
                // INV-1: Địa điểm chính thức của Admin luôn có trạng thái approved.
                table.HasCheckConstraint(
                    "CK_Places_AdminAlwaysApproved",
                    "[OwnerType] = N'tourist' OR [ApprovalStatus] = N'approved'");
            });

            entity.HasKey(p => p.Id)
                .HasName("PK_Places");

            entity.Property(p => p.Id)
                .ValueGeneratedOnAdd();

            entity.Property(p => p.Name)
                .IsRequired()
                .HasMaxLength(150)
                .IsUnicode(true);

            entity.Property(p => p.Slug)
                .IsRequired()
                .HasMaxLength(180)
                .IsUnicode(true);

            entity.Property(p => p.Summary)
                .IsRequired()
                .HasMaxLength(300)
                .IsUnicode(true);

            entity.Property(p => p.Description)
                .IsRequired()
                .HasColumnType("nvarchar(max)");

            entity.Property(p => p.Address)
                .IsRequired()
                .HasMaxLength(255)
                .IsUnicode(true);

            entity.Property(p => p.ImageUrl)
                .HasMaxLength(500)
                .IsUnicode(true);

            entity.Property(p => p.OpeningHours)
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(p => p.TicketPrice)
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(p => p.IsFeatured)
                .IsRequired()
                .HasDefaultValue(false)
                .ValueGeneratedNever();

            entity.Property(p => p.IsPublished)
                .IsRequired()
                .HasDefaultValue(true)
                .ValueGeneratedNever();

            entity.Property(p => p.ViewCount)
                .IsRequired()
                .HasDefaultValue(0)
                .ValueGeneratedNever();

            entity.Property(p => p.Region)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(true)
                .HasDefaultValue(RegionLabels.NhaTrangKey)
                .ValueGeneratedNever();

            entity.Property(p => p.OwnerType)
                .IsRequired()
                .HasMaxLength(10)
                .IsUnicode(true)
                .HasDefaultValue(OwnerTypes.Admin)
                .ValueGeneratedNever();

            entity.Property(p => p.ApprovalStatus)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(true)
                .HasDefaultValue(ApprovalStatuses.Approved)
                .ValueGeneratedNever();

            entity.Property(p => p.AuthorName)
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(p => p.AuthorEmail)
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(p => p.Rating);

            entity.Property(p => p.DonationTotal)
                .IsRequired()
                .HasColumnType("decimal(18,0)")
                .HasDefaultValue(0m)
                .ValueGeneratedNever();

            entity.Property(p => p.BoostUntil)
                .HasColumnType("datetime2");

            entity.Property(p => p.CategoryId)
                .IsRequired();

            entity.Property(p => p.CreatedByUserId)
                .IsRequired();

            entity.Property(p => p.CreatedAt)
                .IsRequired()
                .HasColumnType("datetime2")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(p => p.UpdatedAt)
                .HasColumnType("datetime2");

            entity.HasOne(p => p.Category)
                .WithMany(c => c.Places)
                .HasForeignKey(p => p.CategoryId)
                .HasConstraintName("FK_Places_Categories")
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(p => p.CreatedByUser)
                .WithMany(u => u.Places)
                .HasForeignKey(p => p.CreatedByUserId)
                .HasConstraintName("FK_Places_Users")
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(p => p.Slug)
                .IsUnique()
                .HasDatabaseName("UQ_Places_Slug");

            entity.HasIndex(p => p.CategoryId)
                .HasDatabaseName("IX_Places_CategoryId");

            entity.HasIndex(p => p.CreatedByUserId)
                .HasDatabaseName("IX_Places_CreatedByUserId");

            entity.HasIndex(p => new { p.IsPublished, p.IsFeatured, p.CreatedAt })
                .IsDescending(false, false, true)
                .HasDatabaseName("IX_Places_Published_Featured");

            entity.HasIndex(p => p.Name)
                .HasDatabaseName("IX_Places_Name");

            entity.HasIndex(p => p.Region)
                .HasDatabaseName("IX_Places_Region");

            entity.HasIndex(p => p.ApprovalStatus)
                .HasDatabaseName("IX_Places_ApprovalStatus");

            entity.HasIndex(p => p.BoostUntil)
                .IsDescending(true)
                .HasFilter("[BoostUntil] IS NOT NULL")
                .HasDatabaseName("IX_Places_BoostUntil");

            entity.HasIndex(p => new { p.IsPublished, p.ApprovalStatus })
                .HasDatabaseName("IX_Places_Public");
        });
    }

    private static void ConfigureArticle(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Article>(entity =>
        {
            entity.ToTable("Articles", table =>
            {
                table.HasCheckConstraint(
                    "CK_Articles_Region",
                    "[Region] IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')");
                table.HasCheckConstraint(
                    "CK_Articles_Status",
                    "[Status] IN (N'pending', N'approved', N'rejected')");
                table.HasCheckConstraint(
                    "CK_Articles_DonationTotal",
                    "[DonationTotal] >= 0");
                table.HasCheckConstraint(
                    "CK_Articles_ViewCount",
                    "[ViewCount] >= 0");
            });

            entity.HasKey(a => a.Id)
                .HasName("PK_Articles");

            entity.Property(a => a.Id)
                .ValueGeneratedOnAdd();

            entity.Property(a => a.Title)
                .IsRequired()
                .HasMaxLength(200)
                .IsUnicode(true);

            entity.Property(a => a.Slug)
                .IsRequired()
                .HasMaxLength(220)
                .IsUnicode(true);

            entity.Property(a => a.Summary)
                .HasMaxLength(500)
                .IsUnicode(true);

            entity.Property(a => a.Content)
                .IsRequired()
                .HasColumnType("nvarchar(max)");

            entity.Property(a => a.ImageUrl)
                .HasMaxLength(500)
                .IsUnicode(true);

            entity.Property(a => a.Region)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(true);

            entity.Property(a => a.CategoryId);

            entity.Property(a => a.AuthorUserId);

            entity.Property(a => a.AuthorName)
                .IsRequired()
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(a => a.AuthorEmail)
                .HasMaxLength(100)
                .IsUnicode(true);

            entity.Property(a => a.Status)
                .IsRequired()
                .HasMaxLength(20)
                .IsUnicode(true)
                .HasDefaultValue(ArticleStatuses.Pending)
                .ValueGeneratedNever();

            entity.Property(a => a.IsFeatured)
                .IsRequired()
                .HasDefaultValue(false)
                .ValueGeneratedNever();

            entity.Property(a => a.DonationTotal)
                .IsRequired()
                .HasColumnType("decimal(18,0)")
                .HasDefaultValue(0m)
                .ValueGeneratedNever();

            entity.Property(a => a.BoostUntil)
                .HasColumnType("datetime2");

            entity.Property(a => a.ViewCount)
                .IsRequired()
                .HasDefaultValue(0)
                .ValueGeneratedNever();

            entity.Property(a => a.CreatedAt)
                .IsRequired()
                .HasColumnType("datetime2")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(a => a.UpdatedAt)
                .HasColumnType("datetime2");

            entity.HasOne(a => a.Category)
                .WithMany(c => c.Articles)
                .HasForeignKey(a => a.CategoryId)
                .HasConstraintName("FK_Articles_Categories")
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(a => a.AuthorUser)
                .WithMany(u => u.Articles)
                .HasForeignKey(a => a.AuthorUserId)
                .HasConstraintName("FK_Articles_Users")
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(a => a.Slug)
                .IsUnique()
                .HasDatabaseName("UQ_Articles_Slug");

            entity.HasIndex(a => a.Status)
                .HasDatabaseName("IX_Articles_Status");

            entity.HasIndex(a => a.Region)
                .HasDatabaseName("IX_Articles_Region");

            entity.HasIndex(a => a.BoostUntil)
                .IsDescending(true)
                .HasFilter("[BoostUntil] IS NOT NULL")
                .HasDatabaseName("IX_Articles_BoostUntil");

            entity.HasIndex(a => a.CategoryId)
                .HasDatabaseName("IX_Articles_CategoryId");

            entity.HasIndex(a => a.AuthorUserId)
                .HasDatabaseName("IX_Articles_AuthorUserId");
        });
    }

    private static void ConfigureReview(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Review>(entity =>
        {
            entity.ToTable("Reviews", table =>
            {
                table.HasCheckConstraint(
                    "CK_Reviews_Rating",
                    "[Rating] BETWEEN 1 AND 5");
            });

            entity.HasKey(r => r.Id)
                .HasName("PK_Reviews");

            entity.Property(r => r.Id)
                .ValueGeneratedOnAdd();

            entity.Property(r => r.PlaceId)
                .IsRequired();

            entity.Property(r => r.UserId)
                .IsRequired();

            entity.Property(r => r.Rating)
                .IsRequired();

            entity.Property(r => r.Comment)
                .HasMaxLength(1000)
                .IsUnicode(true);

            entity.Property(r => r.CreatedAt)
                .IsRequired()
                .HasColumnType("datetime2")
                .HasDefaultValueSql("SYSUTCDATETIME()");

            entity.Property(r => r.UpdatedAt)
                .HasColumnType("datetime2");

            entity.HasOne(r => r.Place)
                .WithMany(p => p.Reviews)
                .HasForeignKey(r => r.PlaceId)
                .HasConstraintName("FK_Reviews_Places")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(r => r.User)
                .WithMany(u => u.Reviews)
                .HasForeignKey(r => r.UserId)
                .HasConstraintName("FK_Reviews_Users")
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(r => new { r.PlaceId, r.UserId })
                .IsUnique()
                .HasDatabaseName("UQ_Reviews_Place_User");

            entity.HasIndex(r => r.UserId)
                .HasDatabaseName("IX_Reviews_UserId");
        });
    }
}
