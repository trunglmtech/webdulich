using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhaTrangTravel.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddArticlesAndReviews : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Articles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(220)", maxLength: 220, nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ImageUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Region = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CategoryId = table.Column<int>(type: "int", nullable: true),
                    AuthorUserId = table.Column<int>(type: "int", nullable: true),
                    AuthorName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AuthorEmail = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    IsFeatured = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DonationTotal = table.Column<decimal>(type: "decimal(18,0)", nullable: false, defaultValue: 0m),
                    BoostUntil = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ViewCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Articles", x => x.Id);
                    table.CheckConstraint("CK_Articles_DonationTotal", "[DonationTotal] >= 0");
                    table.CheckConstraint("CK_Articles_Region", "[Region] IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')");
                    table.CheckConstraint("CK_Articles_Status", "[Status] IN (N'pending', N'approved', N'rejected')");
                    table.CheckConstraint("CK_Articles_ViewCount", "[ViewCount] >= 0");
                    table.ForeignKey(
                        name: "FK_Articles_Categories",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Articles_Users",
                        column: x => x.AuthorUserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Reviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PlaceId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    Rating = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.CheckConstraint("CK_Reviews_Rating", "[Rating] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_Reviews_Places",
                        column: x => x.PlaceId,
                        principalTable: "Places",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Reviews_Users",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Articles_AuthorUserId",
                table: "Articles",
                column: "AuthorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_BoostUntil",
                table: "Articles",
                column: "BoostUntil",
                descending: new bool[0],
                filter: "[BoostUntil] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_CategoryId",
                table: "Articles",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_Region",
                table: "Articles",
                column: "Region");

            migrationBuilder.CreateIndex(
                name: "IX_Articles_Status",
                table: "Articles",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "UQ_Articles_Slug",
                table: "Articles",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId",
                table: "Reviews",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "UQ_Reviews_Place_User",
                table: "Reviews",
                columns: new[] { "PlaceId", "UserId" },
                unique: true);

            // Đặt tên tường minh cho các DEFAULT constraint theo quy ước DF_<Table>_<Column> trong docs/02-thiet-ke-csdl.md.
            migrationBuilder.Sql("""
                DECLARE @dfName sysname;

                SELECT @dfName = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Articles') AND c.name = N'Status';
                IF @dfName IS NOT NULL AND @dfName <> N'DF_Articles_Status'
                BEGIN
                    DECLARE @src1 nvarchar(300) = N'dbo.' + QUOTENAME(@dfName);
                    EXEC sp_rename @src1, N'DF_Articles_Status', N'OBJECT';
                END

                SET @dfName = NULL;
                SELECT @dfName = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Articles') AND c.name = N'IsFeatured';
                IF @dfName IS NOT NULL AND @dfName <> N'DF_Articles_IsFeatured'
                BEGIN
                    DECLARE @src2 nvarchar(300) = N'dbo.' + QUOTENAME(@dfName);
                    EXEC sp_rename @src2, N'DF_Articles_IsFeatured', N'OBJECT';
                END

                SET @dfName = NULL;
                SELECT @dfName = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Articles') AND c.name = N'DonationTotal';
                IF @dfName IS NOT NULL AND @dfName <> N'DF_Articles_DonationTotal'
                BEGIN
                    DECLARE @src3 nvarchar(300) = N'dbo.' + QUOTENAME(@dfName);
                    EXEC sp_rename @src3, N'DF_Articles_DonationTotal', N'OBJECT';
                END

                SET @dfName = NULL;
                SELECT @dfName = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Articles') AND c.name = N'ViewCount';
                IF @dfName IS NOT NULL AND @dfName <> N'DF_Articles_ViewCount'
                BEGIN
                    DECLARE @src4 nvarchar(300) = N'dbo.' + QUOTENAME(@dfName);
                    EXEC sp_rename @src4, N'DF_Articles_ViewCount', N'OBJECT';
                END

                SET @dfName = NULL;
                SELECT @dfName = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Articles') AND c.name = N'CreatedAt';
                IF @dfName IS NOT NULL AND @dfName <> N'DF_Articles_CreatedAt'
                BEGIN
                    DECLARE @src5 nvarchar(300) = N'dbo.' + QUOTENAME(@dfName);
                    EXEC sp_rename @src5, N'DF_Articles_CreatedAt', N'OBJECT';
                END

                SET @dfName = NULL;
                SELECT @dfName = dc.name
                FROM sys.default_constraints dc
                INNER JOIN sys.columns c ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Reviews') AND c.name = N'CreatedAt';
                IF @dfName IS NOT NULL AND @dfName <> N'DF_Reviews_CreatedAt'
                BEGIN
                    DECLARE @src6 nvarchar(300) = N'dbo.' + QUOTENAME(@dfName);
                    EXEC sp_rename @src6, N'DF_Reviews_CreatedAt', N'OBJECT';
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Articles");

            migrationBuilder.DropTable(
                name: "Reviews");
        }
    }
}
