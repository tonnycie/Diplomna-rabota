using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pero.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class M0036_PotrebitelskiImenaIRoli : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AvatarMediaFileId",
                table: "Users",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NewsletterSubscribed",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PrivacyAcceptedAt",
                table: "Users",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TermsAcceptedAt",
                table: "Users",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSystem",
                table: "Roles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // True за заварените токени: дотук всяка бисквитка беше постоянна
            // (решение 13) и подновяването им трябва да запази това поведение.
            migrationBuilder.AddColumn<bool>(
                name: "Persistent",
                table: "RefreshTokens",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "RolePolicies",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Policy = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RolePolicies", x => new { x.RoleId, x.Policy });
                    table.ForeignKey(
                        name: "FK_RolePolicies_Roles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "Roles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_AvatarMediaFileId",
                table: "Users",
                column: "AvatarMediaFileId");

            migrationBuilder.AddForeignKey(
                name: "FK_Users_MediaAssets_AvatarMediaFileId",
                table: "Users",
                column: "AvatarMediaFileId",
                principalTable: "MediaAssets",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            // --- Данни: потребителските имена на заварените профили --------
            //
            // Същото правило като Usernames.OtImeyl (решение 5): частта преди
            // @, малки букви, непозволен знак става „-“, под 3 знака се
            // допълва с „0“, над 30 се реже; при сблъсък наставка 2, 3…
            // Курсор по Id (Guid v7 = ред на създаване), за да е предвидимо
            // кой от двама съименници получава наставката.
            migrationBuilder.Sql("""
                CREATE TABLE #zaeti (Ime varchar(30) PRIMARY KEY);

                DECLARE @id uniqueidentifier, @imeyl nvarchar(256);
                DECLARE @mestna nvarchar(256), @ime varchar(30), @kandidat varchar(30);
                DECLARE @i int, @znak nchar(1), @n int;

                DECLARE profili CURSOR LOCAL FAST_FORWARD FOR
                    SELECT Id, LOWER(Email) FROM Users ORDER BY Id;

                OPEN profili;
                FETCH NEXT FROM profili INTO @id, @imeyl;

                WHILE @@FETCH_STATUS = 0
                BEGIN
                    SET @mestna = CASE WHEN CHARINDEX('@', @imeyl) > 0
                                       THEN LEFT(@imeyl, CHARINDEX('@', @imeyl) - 1)
                                       ELSE @imeyl END;

                    SET @ime = '';
                    SET @i = 1;

                    WHILE @i <= LEN(@mestna + 'x') - 1 AND LEN(@ime + 'x') - 1 < 30
                    BEGIN
                        SET @znak = SUBSTRING(@mestna, @i, 1);

                        -- BIN2, за да хване само ASCII малки букви: LOWER на
                        -- кирилица остава кирилица и трябва да стане „-“.
                        SET @ime = @ime + CASE
                            WHEN @znak COLLATE Latin1_General_100_BIN2 LIKE '[a-z0-9._-]'
                            THEN CAST(@znak AS varchar(1))
                            ELSE '-' END;

                        SET @i = @i + 1;
                    END;

                    IF @ime = '' SET @ime = 'potrebitel';
                    WHILE LEN(@ime + 'x') - 1 < 3 SET @ime = @ime + '0';

                    SET @kandidat = @ime;
                    SET @n = 2;

                    WHILE EXISTS (SELECT 1 FROM #zaeti WHERE Ime = @kandidat)
                    BEGIN
                        SET @kandidat = LEFT(@ime, 30 - LEN(CAST(@n AS varchar(9))))
                            + CAST(@n AS varchar(9));
                        SET @n = @n + 1;
                    END;

                    INSERT INTO #zaeti (Ime) VALUES (@kandidat);

                    UPDATE Users
                    SET UserName = @kandidat, NormalizedUserName = UPPER(@kandidat)
                    WHERE Id = @id;

                    FETCH NEXT FROM profili INTO @id, @imeyl;
                END;

                CLOSE profili;
                DEALLOCATE profili;
                DROP TABLE #zaeti;
                """);

            // --- Данни: системните роли и правата им (решение 8) -----------
            migrationBuilder.Sql("""
                UPDATE Roles SET IsSystem = 1
                WHERE Name IN (N'Администратор', N'Управител', N'Редактор', N'Клиент');
                """);

            // Редовете по сегашната Policies.RolesByPolicy — картата остава
            // само като източник за сееда.
            migrationBuilder.Sql("""
                INSERT INTO RolePolicies (RoleId, Policy)
                SELECT r.Id, p.Policy
                FROM Roles r
                JOIN (VALUES
                    (N'Администратор', 'policy.admin'),
                    (N'Администратор', 'policy.catalog'),
                    (N'Администратор', 'policy.orders'),
                    (N'Администратор', 'policy.content'),
                    (N'Администратор', 'policy.staff'),
                    (N'Управител', 'policy.catalog'),
                    (N'Управител', 'policy.orders'),
                    (N'Управител', 'policy.staff'),
                    (N'Редактор', 'policy.content'),
                    (N'Редактор', 'policy.staff')
                ) AS p(Rolya, Policy) ON p.Rolya = r.Name;
                """);

            // Несистемна витринна роля (решение 8): показва, че собствените
            // роли се редактират и трият, без да носи права в панела.
            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM Roles WHERE NormalizedName = N'АФИЛИЕЙТ')
                INSERT INTO Roles (Id, Name, NormalizedName, ConcurrencyStamp, Description, IsSystem)
                VALUES (
                    NEWID(),
                    N'Афилиейт',
                    N'АФИЛИЕЙТ',
                    CONVERT(nvarchar(36), NEWID()),
                    N'Витринна роля без права в панела.',
                    0);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Връщане към старото: потребителското име отново е имейлът.
            migrationBuilder.Sql("""
                UPDATE Users SET UserName = Email, NormalizedUserName = UPPER(Email);

                DELETE FROM UserRoles
                WHERE RoleId IN (SELECT Id FROM Roles WHERE NormalizedName = N'АФИЛИЕЙТ');

                DELETE FROM Roles WHERE NormalizedName = N'АФИЛИЕЙТ';
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Users_MediaAssets_AvatarMediaFileId",
                table: "Users");

            migrationBuilder.DropTable(
                name: "RolePolicies");

            migrationBuilder.DropIndex(
                name: "IX_Users_AvatarMediaFileId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "AvatarMediaFileId",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "NewsletterSubscribed",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PrivacyAcceptedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TermsAcceptedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "IsSystem",
                table: "Roles");

            migrationBuilder.DropColumn(
                name: "Persistent",
                table: "RefreshTokens");
        }
    }
}
