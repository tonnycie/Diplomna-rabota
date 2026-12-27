using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0019_ShortDescriptionHtml : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Редът е сменен на ръка и заявките са добавени (Р198). Старото кратко
            // описание е чист текст: първо се пази като такъв, после става HTML.
            migrationBuilder.AddColumn<string>(
                name: "ShortDescriptionText",
                table: "Products",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                "UPDATE [Products] SET [ShortDescriptionText] = [ShortDescription];");

            // Преди превръщането: с етикетите текстът може да не се събере в 600.
            migrationBuilder.AlterColumn<string>(
                name: "ShortDescription",
                table: "Products",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(600)",
                oldMaxLength: 600);

            // `&` е първи: иначе би превърнал и току-що написаното `&lt;`.
            migrationBuilder.Sql(
                """
                UPDATE [Products]
                SET [ShortDescription] = N'<p>'
                    + REPLACE(REPLACE(REPLACE(REPLACE(REPLACE(
                        [ShortDescription],
                        N'&', N'&amp;'),
                        N'<', N'&lt;'),
                        N'>', N'&gt;'),
                        NCHAR(13) + NCHAR(10), N'<br />'),
                        NCHAR(10), N'<br />')
                    + N'</p>'
                WHERE [ShortDescription] <> N'';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Форматирането се губи, а по-дългото от 600 знака се реже: старата
            // колона няма къде да ги побере.
            migrationBuilder.Sql(
                "UPDATE [Products] SET [ShortDescription] = LEFT([ShortDescriptionText], 600);");

            migrationBuilder.AlterColumn<string>(
                name: "ShortDescription",
                table: "Products",
                type: "nvarchar(600)",
                maxLength: 600,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.DropColumn(
                name: "ShortDescriptionText",
                table: "Products");
        }
    }
}
