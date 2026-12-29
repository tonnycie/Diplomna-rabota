using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0026_Nasrochvane : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Насрочването (Р225): кога продукт със статус „Насрочен“ да бъде
            // публикуван от фоновата задача. НЕ е в `PublishedAt`, защото тя е
            // „откога го има“ за 410/404 и за търсачките и не се пренаписва —
            // слага се чак в мига на истинското публикуване. Данни не се
            // пренасят: насрочване не е съществувало и колоната тръгва празна.
            // Новите състояния `PendingReview` и `Scheduled` не искат нищо тук:
            // състоянието се пази като низ (Д16) и старите редове не се пипат.
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ScheduledFor",
                table: "Products",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ScheduledFor",
                table: "Products");
        }
    }
}
