using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0010_Highlights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsHighlight",
                table: "ProductAttributeValues",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_ProductAttributeValues_ProductId_IsHighlight",
                table: "ProductAttributeValues",
                columns: new[] { "ProductId", "IsHighlight" },
                filter: "[IsHighlight] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProductAttributeValues_ProductId_IsHighlight",
                table: "ProductAttributeValues");

            migrationBuilder.DropColumn(
                name: "IsHighlight",
                table: "ProductAttributeValues");
        }
    }
}
