using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takvim.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCalendarManagementAndRecurrence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ColorHex",
                table: "Events",
                type: "character varying(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsCancelled",
                table: "Events",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "OriginalStartUtc",
                table: "Events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RecurrenceEndUtc",
                table: "Events",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RecurrenceRule",
                table: "Events",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SeriesId",
                table: "Events",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TimeZoneId",
                table: "Events",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "Europe/Istanbul");

            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "Categories",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDefault",
                table: "Calendars",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsVisible",
                table: "Calendars",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateIndex(
                name: "IX_Events_SeriesId_OriginalStartUtc",
                table: "Events",
                columns: new[] { "SeriesId", "OriginalStartUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Categories_UserId",
                table: "Categories",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Calendars_UserId_Default",
                table: "Calendars",
                column: "UserId",
                unique: true,
                filter: "\"IsDefault\"");

            migrationBuilder.AddForeignKey(
                name: "FK_Categories_Users_UserId",
                table: "Categories",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Events_Events_SeriesId",
                table: "Events",
                column: "SeriesId",
                principalTable: "Events",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            // Mevcut kullanıcıların en eski takvimi varsayılan olur
            migrationBuilder.Sql("""
                UPDATE "Calendars" AS c
                SET "IsDefault" = TRUE
                WHERE c."Id" = (
                    SELECT MIN(x."Id")
                    FROM "Calendars" AS x
                    WHERE x."UserId" = c."UserId");
                """);

            // Bütün kullanıcıların gördüğü hazır kategoriler (UserId boş).
            // Kimlik verilmez; böylece PostgreSQL'in sayaç değeri doğru ilerler.
            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Name", "ColorHex" },
                values: new object[,]
                {
                    { "İş", "#0878B8" },
                    { "Ders", "#6F5AD8" },
                    { "Toplantı", "#C44F00" },
                    { "Kişisel", "#0B7F78" },
                    { "Aile", "#1F8540" },
                    { "Sağlık", "#CC2F40" },
                    { "Doğum günü", "#C93084" },
                    { "Seyahat", "#A16600" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // İptal kayıtları eski şemada gerçek etkinlik gibi görünürdü
            migrationBuilder.Sql("""DELETE FROM "Events" WHERE "IsCancelled";""");

            migrationBuilder.Sql("""
                DELETE FROM "Categories"
                WHERE "UserId" IS NULL AND "Name" IN
                    ('İş', 'Ders', 'Toplantı', 'Kişisel',
                     'Aile', 'Sağlık', 'Doğum günü', 'Seyahat');
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Categories_Users_UserId",
                table: "Categories");

            migrationBuilder.DropForeignKey(
                name: "FK_Events_Events_SeriesId",
                table: "Events");

            migrationBuilder.DropIndex(
                name: "IX_Events_SeriesId_OriginalStartUtc",
                table: "Events");

            migrationBuilder.DropIndex(
                name: "IX_Categories_UserId",
                table: "Categories");

            migrationBuilder.DropIndex(
                name: "IX_Calendars_UserId_Default",
                table: "Calendars");

            migrationBuilder.DropColumn(
                name: "ColorHex",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "IsCancelled",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "OriginalStartUtc",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "RecurrenceEndUtc",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "RecurrenceRule",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "SeriesId",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "TimeZoneId",
                table: "Events");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "IsDefault",
                table: "Calendars");

            migrationBuilder.DropColumn(
                name: "IsVisible",
                table: "Calendars");
        }
    }
}
