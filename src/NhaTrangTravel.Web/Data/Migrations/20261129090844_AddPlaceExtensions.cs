using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NhaTrangTravel.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPlaceExtensions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Đặt tên tường minh cho 4 DEFAULT constraint khớp docs/02-thiet-ke-csdl.md.
            migrationBuilder.Sql(
                "ALTER TABLE [Places] ADD [ApprovalStatus] nvarchar(20) NOT NULL CONSTRAINT [DF_Places_ApprovalStatus] DEFAULT N'approved';");

            migrationBuilder.AddColumn<string>(
                name: "AuthorEmail",
                table: "Places",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AuthorName",
                table: "Places",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "BoostUntil",
                table: "Places",
                type: "datetime2",
                nullable: true);

            migrationBuilder.Sql(
                "ALTER TABLE [Places] ADD [DonationTotal] decimal(18,0) NOT NULL CONSTRAINT [DF_Places_DonationTotal] DEFAULT 0;");

            migrationBuilder.Sql(
                "ALTER TABLE [Places] ADD [OwnerType] nvarchar(10) NOT NULL CONSTRAINT [DF_Places_OwnerType] DEFAULT N'admin';");

            migrationBuilder.AddColumn<int>(
                name: "Rating",
                table: "Places",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(
                "ALTER TABLE [Places] ADD [Region] nvarchar(20) NOT NULL CONSTRAINT [DF_Places_Region] DEFAULT N'nha-trang';");

            migrationBuilder.CreateIndex(
                name: "IX_Places_ApprovalStatus",
                table: "Places",
                column: "ApprovalStatus");

            migrationBuilder.CreateIndex(
                name: "IX_Places_BoostUntil",
                table: "Places",
                column: "BoostUntil",
                descending: new bool[0],
                filter: "[BoostUntil] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Places_Public",
                table: "Places",
                columns: new[] { "IsPublished", "ApprovalStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_Places_Region",
                table: "Places",
                column: "Region");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Places_AdminAlwaysApproved",
                table: "Places",
                sql: "[OwnerType] = N'tourist' OR [ApprovalStatus] = N'approved'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Places_ApprovalStatus",
                table: "Places",
                sql: "[ApprovalStatus] IN (N'pending', N'approved', N'rejected')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Places_DonationTotal",
                table: "Places",
                sql: "[DonationTotal] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Places_OwnerType",
                table: "Places",
                sql: "[OwnerType] IN (N'admin', N'tourist')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Places_PublishedRequiresApproved",
                table: "Places",
                sql: "[IsPublished] = 0 OR [ApprovalStatus] = N'approved'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Places_Rating",
                table: "Places",
                sql: "[Rating] IS NULL OR ([Rating] >= 1 AND [Rating] <= 5)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Places_Region",
                table: "Places",
                sql: "[Region] IN (N'nha-trang', N'bac-nha-trang', N'nam-nha-trang', N'tay-nha-trang')");

            // Backfill khu vực theo địa lý thực tế cho 14 bản ghi địa điểm mẫu hiện có (phân bố 6 / 5 / 2 / 1).
            // Hòn Tre (VinWonders) nằm ở phía Nam vịnh Nha Trang nên gán nam-nha-trang đồng bộ với docs/02.
            migrationBuilder.Sql("""
                UPDATE dbo.Places SET Region = N'nha-trang'
                WHERE Slug IN (N'vinh-nha-trang', N'nha-tho-nui-nha-trang', N'chua-long-son', N'cho-dam', N'cho-xom-moi', N'cong-vien-nuoc-hon-tam');

                UPDATE dbo.Places SET Region = N'bac-nha-trang'
                WHERE Slug IN (N'thap-ba-ponagar', N'hon-chong');

                UPDATE dbo.Places SET Region = N'nam-nha-trang'
                WHERE Slug IN (N'hon-mun', N'bai-dai-cam-ranh', N'dao-binh-ba', N'lang-chai-nha-trang', N'vinwonders-nha-trang');

                UPDATE dbo.Places SET Region = N'tay-nha-trang'
                WHERE Slug IN (N'thac-yang-bay');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Không cần revert dữ liệu backfill cột Region vì cột Region sẽ bị xóa ngay bên dưới.
            migrationBuilder.DropIndex(
                name: "IX_Places_ApprovalStatus",
                table: "Places");

            migrationBuilder.DropIndex(
                name: "IX_Places_BoostUntil",
                table: "Places");

            migrationBuilder.DropIndex(
                name: "IX_Places_Public",
                table: "Places");

            migrationBuilder.DropIndex(
                name: "IX_Places_Region",
                table: "Places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Places_AdminAlwaysApproved",
                table: "Places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Places_ApprovalStatus",
                table: "Places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Places_DonationTotal",
                table: "Places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Places_OwnerType",
                table: "Places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Places_PublishedRequiresApproved",
                table: "Places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Places_Rating",
                table: "Places");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Places_Region",
                table: "Places");

            migrationBuilder.Sql("ALTER TABLE [Places] DROP CONSTRAINT IF EXISTS [DF_Places_ApprovalStatus];");
            migrationBuilder.Sql("ALTER TABLE [Places] DROP CONSTRAINT IF EXISTS [DF_Places_DonationTotal];");
            migrationBuilder.Sql("ALTER TABLE [Places] DROP CONSTRAINT IF EXISTS [DF_Places_OwnerType];");
            migrationBuilder.Sql("ALTER TABLE [Places] DROP CONSTRAINT IF EXISTS [DF_Places_Region];");

            migrationBuilder.DropColumn(
                name: "ApprovalStatus",
                table: "Places");

            migrationBuilder.DropColumn(
                name: "AuthorEmail",
                table: "Places");

            migrationBuilder.DropColumn(
                name: "AuthorName",
                table: "Places");

            migrationBuilder.DropColumn(
                name: "BoostUntil",
                table: "Places");

            migrationBuilder.DropColumn(
                name: "DonationTotal",
                table: "Places");

            migrationBuilder.DropColumn(
                name: "OwnerType",
                table: "Places");

            migrationBuilder.DropColumn(
                name: "Rating",
                table: "Places");

            migrationBuilder.DropColumn(
                name: "Region",
                table: "Places");
        }
    }
}
