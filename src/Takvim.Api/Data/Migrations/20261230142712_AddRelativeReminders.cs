using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Takvim.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRelativeReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reminders_EventId",
                table: "Reminders");

            migrationBuilder.AddColumn<bool>(
                name: "IsEnabled",
                table: "Reminders",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "MinutesBefore",
                table: "Reminders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Kesin zamanlar "başlangıçtan kaç dakika önce"ye çevrilir. Yeni
            // sınırların dışında kalanlar en yakın sınıra alınır.
            migrationBuilder.Sql("""
                UPDATE "Reminders" AS r
                SET "MinutesBefore" = GREATEST(
                    CASE WHEN e."IsAllDay" THEN -1439 ELSE 0 END,
                    LEAST(40320, ROUND(
                        EXTRACT(EPOCH FROM e."StartAtUtc" - r."RemindAtUtc") / 60)))
                FROM "Events" AS e
                WHERE e."Id" = r."EventId";
                """);

            // Aynı etkinlikte aynı zamana denk gelenlerden ilki kalır
            migrationBuilder.Sql("""
                DELETE FROM "Reminders" AS r
                USING "Reminders" AS x
                WHERE x."EventId" = r."EventId"
                    AND x."MinutesBefore" = r."MinutesBefore"
                    AND x."Id" < r."Id";
                """);

            migrationBuilder.DropColumn(
                name: "IsSent",
                table: "Reminders");

            migrationBuilder.DropColumn(
                name: "RemindAtUtc",
                table: "Reminders");

            migrationBuilder.CreateIndex(
                name: "IX_Reminders_EventId_MinutesBefore",
                table: "Reminders",
                columns: new[] { "EventId", "MinutesBefore" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Reminders_MinutesBefore",
                table: "Reminders",
                sql: "\"MinutesBefore\" BETWEEN -1439 AND 40320");

            migrationBuilder.Sql("""
                UPDATE "Events" SET "EndAtUtc" = "StartAtUtc"
                WHERE "EndAtUtc" < "StartAtUtc";
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Events_EndAfterStart",
                table: "Events",
                sql: "\"EndAtUtc\" >= \"StartAtUtc\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reminders_EventId_MinutesBefore",
                table: "Reminders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Reminders_MinutesBefore",
                table: "Reminders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Events_EndAfterStart",
                table: "Events");

            migrationBuilder.AddColumn<bool>(
                name: "IsSent",
                table: "Reminders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "RemindAtUtc",
                table: "Reminders",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.Sql("""
                UPDATE "Reminders" AS r
                SET "RemindAtUtc" = e."StartAtUtc" - r."MinutesBefore" * INTERVAL '1 minute'
                FROM "Events" AS e
                WHERE e."Id" = r."EventId";
                """);

            migrationBuilder.DropColumn(
                name: "IsEnabled",
                table: "Reminders");

            migrationBuilder.DropColumn(
                name: "MinutesBefore",
                table: "Reminders");

            migrationBuilder.CreateIndex(
                name: "IX_Reminders_EventId",
                table: "Reminders",
                column: "EventId");
        }
    }
}
