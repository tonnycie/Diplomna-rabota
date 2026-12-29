using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0025_VariantGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Данни не се пренасят (Р221): групи вариации не са съществували
            // досега, двете таблици тръгват празни. 51-те изключени варианта
            // от Р211 не се пипат — те са друг модел (вътрешният селектор).
            // Каскадите минават, защото членството има по ЕДИН път към всяка
            // от двете таблици; уникалният индекс по ProductId пази „един
            // продукт — една група“ и при едновременни заявки (Р222).
            migrationBuilder.CreateTable(
                name: "VariantGroups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VariantGroups", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "VariantGroupMembers",
                columns: table => new
                {
                    VariantGroupId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VariantGroupMembers", x => new { x.VariantGroupId, x.ProductId });
                    table.ForeignKey(
                        name: "FK_VariantGroupMembers_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VariantGroupMembers_VariantGroups_VariantGroupId",
                        column: x => x.VariantGroupId,
                        principalTable: "VariantGroups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_VariantGroupMembers_ProductId",
                table: "VariantGroupMembers",
                column: "ProductId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VariantGroupMembers");

            migrationBuilder.DropTable(
                name: "VariantGroups");
        }
    }
}
