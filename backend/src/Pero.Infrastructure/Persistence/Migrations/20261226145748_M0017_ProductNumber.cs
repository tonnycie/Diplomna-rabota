using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0017_ProductNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Редът е сменен на ръка. Генерираната миграция добавя колоната
            // направо задължителна, с `NEXT VALUE FOR`, и тогава базата раздава
            // номерата в произволен ред. Тук първо се номерират сегашните
            // продукти, по реда на създаването им (Р177).
            migrationBuilder.AddColumn<int>(
                name: "Number",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.Sql(
                """
                WITH Podredeni AS (
                    SELECT [Number], ROW_NUMBER() OVER (ORDER BY [CreatedAt], [Id]) AS Poreden
                    FROM [Products]
                )
                UPDATE Podredeni SET [Number] = Poreden;
                """);

            // `START WITH` не приема променлива, затова е сглобен низ. В празна
            // таблица няма най-голям номер и се тръгва от 1.
            //
            // `NO CACHE`: с кеш рестарт на SQL Server прескача десетки номера.
            // `CreateSequence` в тази версия на EF Core не може да го каже.
            migrationBuilder.Sql(
                """
                DECLARE @parvi int = (SELECT ISNULL(MAX([Number]), 0) + 1 FROM [Products]);
                DECLARE @zayavka nvarchar(200) =
                    N'CREATE SEQUENCE [ProductNumbers] AS int START WITH '
                    + CAST(@parvi AS nvarchar(11)) + N' INCREMENT BY 1 NO CACHE;';
                EXEC sp_executesql @zayavka;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "Number",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValueSql: "NEXT VALUE FOR [ProductNumbers]",
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Products_Number",
                table: "Products",
                column: "Number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_Number",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "Products");

            migrationBuilder.DropSequence(
                name: "ProductNumbers");
        }
    }
}
