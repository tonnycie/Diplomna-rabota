using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0021_Inventory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SupplierId",
                table: "StockMovements",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "StockMovements",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "ExpectedOn",
                table: "ProductVariants",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Gtin",
                table: "ProductVariants",
                type: "nvarchar(14)",
                maxLength: 14,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mpn",
                table: "ProductVariants",
                type: "nvarchar(70)",
                maxLength: 70,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StockStatus",
                table: "ProductVariants",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "OutOfStock");

            migrationBuilder.AddColumn<bool>(
                name: "TrackStock",
                table: "ProductVariants",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "Suppliers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Suppliers", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_SupplierId",
                table: "StockMovements",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_Gtin",
                table: "ProductVariants",
                column: "Gtin",
                unique: true,
                filter: "[Gtin] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Suppliers_Name",
                table: "Suppliers",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_Suppliers_SupplierId",
                table: "StockMovements",
                column: "SupplierId",
                principalTable: "Suppliers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // Началните редове, на ръка (Р206). Дотук наличността се задаваше и
            // без движение, затова сборът на книгата не дава `Stock`. Разликата е
            // това, с което вариантът е започнал: влиза като един ред, с датата, на
            // която е създаден, за да стои преди всичко останало. Без автор, защото
            // не го е въвел никой. При нулева разлика ред няма.
            migrationBuilder.Sql(
                """
                INSERT INTO [StockMovements]
                    ([Id], [ProductVariantId], [Kind], [Quantity], [StockAfter], [CreatedAt])
                SELECT NEWID(), variant.[Id], N'Initial', razlika.[Broyki], razlika.[Broyki],
                    variant.[CreatedAt]
                FROM [ProductVariants] AS variant
                CROSS APPLY (
                    SELECT variant.[Stock] - ISNULL(SUM(red.[Quantity]), 0) AS [Broyki]
                    FROM [StockMovements] AS red
                    WHERE red.[ProductVariantId] = variant.[Id]
                ) AS razlika
                WHERE razlika.[Broyki] <> 0;
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_DostavkaSamoPriPoluchavane",
                table: "StockMovements",
                sql: "[Kind] = 'Receipt' OR ([UnitCost] IS NULL AND [SupplierId] IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductVariants_Stock",
                table: "ProductVariants",
                sql: "[Stock] >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Проверките падат първи: редът по-долу прави доставката корекция, а
            // цената и доставчикът ѝ още са там.
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_DostavkaSamoPriPoluchavane",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductVariants_Stock",
                table: "ProductVariants");

            // Старият код не познава двата вида. Доставката остава в книгата като
            // корекция, за да излиза сборът; бележката ѝ се пази след причината.
            migrationBuilder.Sql(
                """
                DELETE FROM [StockMovements] WHERE [Kind] = N'Initial';

                UPDATE [StockMovements]
                SET [Kind] = N'Adjustment',
                    [Reason] = CASE
                        WHEN [Reason] IS NULL THEN N'Получена стока'
                        ELSE LEFT(N'Получена стока: ' + [Reason], 500)
                    END
                WHERE [Kind] = N'Receipt';
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_Suppliers_SupplierId",
                table: "StockMovements");

            migrationBuilder.DropTable(
                name: "Suppliers");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_SupplierId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_Gtin",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "SupplierId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ExpectedOn",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "Gtin",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "Mpn",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "StockStatus",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "TrackStock",
                table: "ProductVariants");
        }
    }
}
