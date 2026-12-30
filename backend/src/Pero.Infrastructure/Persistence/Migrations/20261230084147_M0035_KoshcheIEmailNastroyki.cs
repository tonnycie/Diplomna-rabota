using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0035_KoshcheIEmailNastroyki : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TrashedAt",
                table: "Orders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EmailSettings",
                columns: table => new
                {
                    Kind = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmailSettings", x => x.Kind);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_TrashedAt",
                table: "Orders",
                column: "TrashedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmailSettings");

            migrationBuilder.DropIndex(
                name: "IX_Orders_TrashedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "TrashedAt",
                table: "Orders");
        }
    }
}
