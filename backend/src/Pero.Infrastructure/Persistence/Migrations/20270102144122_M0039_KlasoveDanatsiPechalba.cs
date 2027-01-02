using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0039_KlasoveDanatsiPechalba : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CourierCost",
                table: "ShippingMethods",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CostPrice",
                table: "ProductVariants",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ShippingClassId",
                table: "ProductVariants",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "OfficeLabel",
                table: "Orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(300)",
                oldMaxLength: 300,
                oldNullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CourierCost",
                table: "Orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OfficeCode",
                table: "Orders",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShippingClassName",
                table: "Orders",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ShippingSurcharge",
                table: "Orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnitCost",
                table: "OrderItems",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ShippingClasses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Surcharge = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShippingClasses", x => x.Id);
                    table.CheckConstraint("CK_ShippingClasses_Surcharge", "[Surcharge] >= 0 AND [Surcharge] <= 999.99");
                });

            migrationBuilder.CreateTable(
                name: "TaxYears",
                columns: table => new
                {
                    Year = table.Column<int>(type: "int", nullable: false),
                    LegalForm = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ProfitRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false),
                    DividendRate = table.Column<decimal>(type: "decimal(6,4)", precision: 6, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaxYears", x => x.Year);
                    table.CheckConstraint("CK_TaxYears_DividendRate", "[DividendRate] >= 0 AND [DividendRate] < 1");
                    table.CheckConstraint("CK_TaxYears_ProfitRate", "[ProfitRate] >= 0 AND [ProfitRate] < 1");
                    table.CheckConstraint("CK_TaxYears_Year", "[Year] >= 2000 AND [Year] <= 2100");
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_ShippingMethods_CourierCost",
                table: "ShippingMethods",
                sql: "[CourierCost] IS NULL OR ([CourierCost] >= 0 AND [CourierCost] <= 999.99)");

            migrationBuilder.CreateIndex(
                name: "IX_ProductVariants_ShippingClassId",
                table: "ProductVariants",
                column: "ShippingClassId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProductVariants_CostPrice",
                table: "ProductVariants",
                sql: "[CostPrice] IS NULL OR [CostPrice] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_ShippingClasses_Name",
                table: "ShippingClasses",
                column: "Name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ProductVariants_ShippingClasses_ShippingClassId",
                table: "ProductVariants",
                column: "ShippingClassId",
                principalTable: "ShippingClasses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            // --- Данните (задача „Доставка с карта … „Печалба““, Етап 3) -------------
            //
            // Всяко обновяване е с точно условие: пипа само онова, което собственикът
            // не е сменял. Стари редове на поръчки остават без доставна цена (Р327) —
            // „Печалба“ ги показва като „без доставна цена“, докато не се попълнят.

            // Доставната цена от вече получената стока: среднопретеглената на
            // движенията „Получена стока“ с цена, до четири знака. Само за вариантите,
            // които имат такива, и само ако полето още е празно; нула не се пише
            // (`CK_ProductVariants_CostPrice`).
            migrationBuilder.Sql(
                """
                UPDATE v
                SET v.CostPrice = d.Sredna
                FROM ProductVariants v
                JOIN (
                    SELECT ProductVariantId,
                           ROUND(SUM(CAST(Quantity AS decimal(18,4)) * UnitCost) / SUM(Quantity), 4) AS Sredna
                    FROM StockMovements
                    WHERE Kind = N'Receipt' AND UnitCost IS NOT NULL AND Quantity > 0
                    GROUP BY ProductVariantId
                ) d ON d.ProductVariantId = v.Id
                WHERE v.CostPrice IS NULL AND d.Sredna > 0;
                """);

            // „До автомат“ е за двата куриера (Р317) — само засятият ред, непипнат.
            migrationBuilder.Sql(
                """
                UPDATE ShippingMethods
                SET Name = N'До автомат на Еконт или Спиди', Carrier = NULL
                WHERE Code = N'locker' AND Name = N'До автомат на Еконт' AND Carrier = N'Еконт';
                """);

            // Офисът се избира от картата на куриера (Р314), не от „над 400 офиса“.
            migrationBuilder.Sql(
                """
                UPDATE ShippingMethods
                SET Description = N'избираш го от картата на куриера'
                WHERE Code = N'office' AND Description = N'над 400 офиса в страната';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Същите два текста обратно, със същото условие: сменени от собственика
            // след миграцията не се пипат.
            migrationBuilder.Sql(
                """
                UPDATE ShippingMethods
                SET Name = N'До автомат на Еконт', Carrier = N'Еконт'
                WHERE Code = N'locker' AND Name = N'До автомат на Еконт или Спиди' AND Carrier IS NULL;
                """);

            migrationBuilder.Sql(
                """
                UPDATE ShippingMethods
                SET Description = N'над 400 офиса в страната'
                WHERE Code = N'office' AND Description = N'избираш го от картата на куриера';
                """);

            // Текстът на офиса от картата може да е до 500 знака: съкращава се,
            // преди колоната да се стесни, иначе стесняването пада.
            migrationBuilder.Sql(
                """
                UPDATE Orders
                SET OfficeLabel = LEFT(OfficeLabel, 300)
                WHERE DATALENGTH(OfficeLabel) > 600;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_ProductVariants_ShippingClasses_ShippingClassId",
                table: "ProductVariants");

            migrationBuilder.DropTable(
                name: "ShippingClasses");

            migrationBuilder.DropTable(
                name: "TaxYears");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ShippingMethods_CourierCost",
                table: "ShippingMethods");

            migrationBuilder.DropIndex(
                name: "IX_ProductVariants_ShippingClassId",
                table: "ProductVariants");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProductVariants_CostPrice",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "CourierCost",
                table: "ShippingMethods");

            migrationBuilder.DropColumn(
                name: "CostPrice",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "ShippingClassId",
                table: "ProductVariants");

            migrationBuilder.DropColumn(
                name: "CourierCost",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "OfficeCode",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingClassName",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "ShippingSurcharge",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "UnitCost",
                table: "OrderItems");

            migrationBuilder.AlterColumn<string>(
                name: "OfficeLabel",
                table: "Orders",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }
    }
}
