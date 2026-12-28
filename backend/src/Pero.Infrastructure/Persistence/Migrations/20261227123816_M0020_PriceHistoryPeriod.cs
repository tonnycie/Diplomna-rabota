using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0020_PriceHistoryPeriod : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Двете заявки са добавени на ръка (Р203): без тях намаление на продукт
            // отпреди тази миграция излиза без зачертана цена.
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SaleEndsAt",
                table: "ProductPriceHistory",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SaleStartsAt",
                table: "ProductPriceHistory",
                type: "datetimeoffset",
                nullable: true);

            // Последният ред описва сегашната цена, затова неговият период е този на
            // варианта. По-старите остават без период: никой не го е пазил и
            // предположението би било измислена история.
            migrationBuilder.Sql(
                """
                WITH Posledni AS (
                    SELECT [ProductVariantId], [Price], [SalePrice], [SaleStartsAt], [SaleEndsAt],
                        ROW_NUMBER() OVER (
                            PARTITION BY [ProductVariantId]
                            ORDER BY [ChangedAt] DESC, [Id] DESC) AS Poreden
                    FROM [ProductPriceHistory]
                )
                UPDATE Posledni
                SET [SaleStartsAt] = variant.[SaleStartsAt], [SaleEndsAt] = variant.[SaleEndsAt]
                FROM Posledni
                INNER JOIN [ProductVariants] AS variant
                    ON variant.[Id] = Posledni.[ProductVariantId]
                WHERE Posledni.Poreden = 1
                    AND variant.[SalePrice] IS NOT NULL
                    AND Posledni.[SalePrice] = variant.[SalePrice]
                    AND Posledni.[Price] = variant.[Price];
                """);

            // Всяка смяна през услугите пише ред. Вариант без нито един значи, че
            // цената му не е сменяна от деня, в който е създаден.
            migrationBuilder.Sql(
                """
                INSERT INTO [ProductPriceHistory]
                    ([Id], [ProductVariantId], [Price], [SalePrice],
                     [SaleStartsAt], [SaleEndsAt], [ChangedAt], [ChangedByUserId])
                SELECT NEWID(), variant.[Id], variant.[Price], variant.[SalePrice],
                    variant.[SaleStartsAt], variant.[SaleEndsAt], variant.[CreatedAt], NULL
                FROM [ProductVariants] AS variant
                WHERE NOT EXISTS (
                    SELECT 1 FROM [ProductPriceHistory] AS red
                    WHERE red.[ProductVariantId] = variant.[Id]);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Началните редове остават: верни са и без периода.
            migrationBuilder.DropColumn(
                name: "SaleEndsAt",
                table: "ProductPriceHistory");

            migrationBuilder.DropColumn(
                name: "SaleStartsAt",
                table: "ProductPriceHistory");
        }
    }
}
