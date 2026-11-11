using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class DropOrphanedNotificationSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NotificationSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotificationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DataQualityIssuesEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EmailFrequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    EnableEmailNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EnablePushNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    EnableSmsNotifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PerformanceAlertsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    QuietHoursEnd = table.Column<TimeSpan>(type: "time", nullable: true),
                    QuietHoursStart = table.Column<TimeSpan>(type: "time", nullable: true),
                    ScheduleConflictsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperCompletedEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperErrorsEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperFailedEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    ScraperStartEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    SummaryFrequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    TimeZone = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationSettings_UpdatedAt",
                table: "NotificationSettings",
                column: "UpdatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationSettings_UserId",
                table: "NotificationSettings",
                column: "UserId",
                unique: true);
        }
    }
}
