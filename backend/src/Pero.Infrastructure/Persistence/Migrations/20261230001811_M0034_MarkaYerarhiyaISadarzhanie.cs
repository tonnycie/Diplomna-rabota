using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0034_MarkaYerarhiyaISadarzhanie : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BannerMediaAssetId",
                table: "Brands",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BottomDescription",
                table: "Brands",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FaqTitle",
                table: "Brands",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ParentId",
                table: "Brands",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BrandFaqs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BrandId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Question = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Answer = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BrandFaqs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BrandFaqs_Brands_BrandId",
                        column: x => x.BrandId,
                        principalTable: "Brands",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Brands_BannerMediaAssetId",
                table: "Brands",
                column: "BannerMediaAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_Brands_ParentId",
                table: "Brands",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_BrandFaqs_BrandId_SortOrder",
                table: "BrandFaqs",
                columns: new[] { "BrandId", "SortOrder" });

            migrationBuilder.AddForeignKey(
                name: "FK_Brands_Brands_ParentId",
                table: "Brands",
                column: "ParentId",
                principalTable: "Brands",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Brands_Brands_ParentId",
                table: "Brands");

            migrationBuilder.DropTable(
                name: "BrandFaqs");

            migrationBuilder.DropIndex(
                name: "IX_Brands_BannerMediaAssetId",
                table: "Brands");

            migrationBuilder.DropIndex(
                name: "IX_Brands_ParentId",
                table: "Brands");

            migrationBuilder.DropColumn(
                name: "BannerMediaAssetId",
                table: "Brands");

            migrationBuilder.DropColumn(
                name: "BottomDescription",
                table: "Brands");

            migrationBuilder.DropColumn(
                name: "FaqTitle",
                table: "Brands");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "Brands");
        }
    }
}
