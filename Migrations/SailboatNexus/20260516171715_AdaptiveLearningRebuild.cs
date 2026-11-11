using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AdaptiveLearningRebuild : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdaptiveLearningRules_ScraperConfigurations_ScraperId",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropIndex(
                name: "IX_AdaptiveLearningRules_ScraperId",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "ApplicationHistory",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "RuleConditions",
                table: "AdaptiveLearningRules");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeactivatedAt",
                table: "AdaptiveLearningRules",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeactivationReason",
                table: "AdaptiveLearningRules",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Domain",
                table: "AdaptiveLearningRules",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FieldName",
                table: "AdaptiveLearningRules",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RuleVersion",
                table: "AdaptiveLearningRules",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "EffectivenessWeightsJson",
                table: "AdaptiveLearningConfigurations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AdaptiveLearningRuleApplications",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RuleId = table.Column<int>(type: "int", nullable: false),
                    ScraperRunId = table.Column<int>(type: "int", nullable: true),
                    BoatListingId = table.Column<int>(type: "int", nullable: true),
                    AppliedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Outcome = table.Column<int>(type: "int", nullable: false),
                    ExtractedFieldName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    BeforeValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    AfterValue = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ContextJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DurationMs = table.Column<long>(type: "bigint", nullable: false),
                    FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdaptiveLearningRuleApplications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningRuleApplications_AdaptiveLearningRules_RuleId",
                        column: x => x.RuleId,
                        principalTable: "AdaptiveLearningRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningRuleApplications_BoatListings_BoatListingId",
                        column: x => x.BoatListingId,
                        principalTable: "BoatListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningRuleApplications_ScraperRuns_ScraperRunId",
                        column: x => x.ScraperRunId,
                        principalTable: "ScraperRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_Scraper_Domain_Field_Active",
                table: "AdaptiveLearningRules",
                columns: new[] { "ScraperId", "Domain", "FieldName", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "UX_AdaptiveLearningRules_RuleId_Version",
                table: "AdaptiveLearningRules",
                columns: new[] { "RuleId", "RuleVersion" },
                unique: true,
                filter: "[RuleId] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRuleApplications_BoatListingId",
                table: "AdaptiveLearningRuleApplications",
                column: "BoatListingId");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRuleApplications_Domain_Field_AppliedAt",
                table: "AdaptiveLearningRuleApplications",
                columns: new[] { "Domain", "ExtractedFieldName", "AppliedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRuleApplications_Outcome_AppliedAt",
                table: "AdaptiveLearningRuleApplications",
                columns: new[] { "Outcome", "AppliedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRuleApplications_Rule_AppliedAt",
                table: "AdaptiveLearningRuleApplications",
                columns: new[] { "RuleId", "AppliedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRuleApplications_ScraperRunId",
                table: "AdaptiveLearningRuleApplications",
                column: "ScraperRunId");

            migrationBuilder.AddForeignKey(
                name: "FK_AdaptiveLearningRules_ScraperConfigurations_ScraperId",
                table: "AdaptiveLearningRules",
                column: "ScraperId",
                principalTable: "ScraperConfigurations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdaptiveLearningRules_ScraperConfigurations_ScraperId",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropTable(
                name: "AdaptiveLearningRuleApplications");

            migrationBuilder.DropIndex(
                name: "IX_AdaptiveLearningRules_Scraper_Domain_Field_Active",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropIndex(
                name: "UX_AdaptiveLearningRules_RuleId_Version",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "DeactivatedAt",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "DeactivationReason",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "Domain",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "FieldName",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "RuleVersion",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "EffectivenessWeightsJson",
                table: "AdaptiveLearningConfigurations");

            migrationBuilder.AddColumn<string>(
                name: "ApplicationHistory",
                table: "AdaptiveLearningRules",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RuleConditions",
                table: "AdaptiveLearningRules",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRules_ScraperId",
                table: "AdaptiveLearningRules",
                column: "ScraperId");

            migrationBuilder.AddForeignKey(
                name: "FK_AdaptiveLearningRules_ScraperConfigurations_ScraperId",
                table: "AdaptiveLearningRules",
                column: "ScraperId",
                principalTable: "ScraperConfigurations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
