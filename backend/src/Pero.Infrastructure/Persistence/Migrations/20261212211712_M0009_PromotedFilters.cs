using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0009_PromotedFilters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsPromoted",
                table: "CategoryAttributes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_ProductId_IsActive_Price",
                table: "ProductVariants",
                columns: new[] { "ProductId", "IsActive", "Price" });

            migrationBuilder.CreateIndex(
                name: "IX_Products_Status_PublishedAt",
                table: "Products",
                columns: new[] { "Status", "PublishedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_ProductId_IsActive_Price",
                table: "ProductVariants");

            migrationBuilder.DropIndex(
                name: "IX_Products_Status_PublishedAt",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "IsPromoted",
                table: "CategoryAttributes");
        }
    }
}
