using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0022_SingleVariant : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Магазинът засега е без избор на вариант (Р211). Остава включен
            // вариантът, който продуктовата страница показва и сега: първият
            // наличен в нейния ред, а ако няма наличен, първият. Другите се
            // изключват, не се трият: цената, номерът, цветът и книгата им остават.
            migrationBuilder.Sql(
                """
                WITH [Vklyucheni] AS (
                    SELECT [IsActive],
                        ROW_NUMBER() OVER (
                            PARTITION BY [ProductId]
                            ORDER BY
                                CASE
                                    WHEN [TrackStock] = 1 AND [Stock] > 0 THEN 0
                                    WHEN [TrackStock] = 0 AND [StockStatus] = N'InStock' THEN 0
                                    ELSE 1
                                END,
                                [SortOrder], [Sku], [Id]) AS [Red]
                    FROM [ProductVariants]
                    WHERE [IsActive] = 1
                )
                UPDATE [Vklyucheni] SET [IsActive] = 0 WHERE [Red] > 1;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Връща избора. Вариант, изключен на ръка преди миграцията, също се
            // включва: базата не помни кой ред защо е изключен.
            migrationBuilder.Sql(
                """
                UPDATE variant
                SET [IsActive] = 1
                FROM [ProductVariants] AS variant
                WHERE variant.[IsActive] = 0
                    AND EXISTS (
                        SELECT 1
                        FROM [ProductVariants] AS drug
                        WHERE drug.[ProductId] = variant.[ProductId]
                            AND drug.[IsActive] = 1);
                """);
        }
    }
}
