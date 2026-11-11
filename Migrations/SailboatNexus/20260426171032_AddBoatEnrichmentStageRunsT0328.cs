using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AddBoatEnrichmentStageRunsT0328 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents");

            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents");

            migrationBuilder.AddColumn<bool>(
                name: "WasDryRun",
                table: "ScraperRuns",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "BoatEnrichmentStageRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BoatEnrichmentJobId = table.Column<int>(type: "int", nullable: false),
                    ListingKey = table.Column<int>(type: "int", nullable: false),
                    Stage = table.Column<int>(type: "int", nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    IdempotencyToken = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Success = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    FailureReason = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BoatEnrichmentStageRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BoatEnrichmentStageRuns_BoatEnrichmentJobs_BoatEnrichmentJobId",
                        column: x => x.BoatEnrichmentJobId,
                        principalTable: "BoatEnrichmentJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents",
                column: "CatalogDomainEventId",
                filter: "[CatalogDomainEventId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents",
                column: "RolledUpIntoId",
                filter: "[RolledUpIntoId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentStageRuns_JobId",
                table: "BoatEnrichmentStageRuns",
                column: "BoatEnrichmentJobId");

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentStageRuns_ListingKey_Stage",
                table: "BoatEnrichmentStageRuns",
                columns: new[] { "ListingKey", "Stage" });

            migrationBuilder.CreateIndex(
                name: "IX_BoatEnrichmentStageRuns_Token",
                table: "BoatEnrichmentStageRuns",
                column: "IdempotencyToken",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BoatEnrichmentStageRuns");

            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents");

            migrationBuilder.DropIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents");

            migrationBuilder.DropColumn(
                name: "WasDryRun",
                table: "ScraperRuns");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_CatalogDomainEventId",
                table: "NotificationEvents",
                column: "CatalogDomainEventId");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationEvents_RolledUpIntoId",
                table: "NotificationEvents",
                column: "RolledUpIntoId");
        }
    }
}
