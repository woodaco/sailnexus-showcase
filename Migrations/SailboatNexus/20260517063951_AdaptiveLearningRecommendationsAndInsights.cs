using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AdaptiveLearningRecommendationsAndInsights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DismissalTtlDays",
                table: "AdaptiveLearningConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.CreateTable(
                name: "AdaptiveLearningInsightDismissals",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InsightId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<int>(type: "int", nullable: false),
                    DismissalCategory = table.Column<int>(type: "int", nullable: false),
                    DismissedByAspNetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    DismissedByEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    DismissedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RelatedRuleId = table.Column<int>(type: "int", nullable: true),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdaptiveLearningInsightDismissals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningInsightDismissals_AdaptiveLearningRules_RelatedRuleId",
                        column: x => x.RelatedRuleId,
                        principalTable: "AdaptiveLearningRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "AdaptiveLearningRecommendationOutcomes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    InsightId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<int>(type: "int", nullable: false),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    AspNetUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    MetricKey = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    ScraperId = table.Column<int>(type: "int", nullable: true),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    RelatedRuleId = table.Column<int>(type: "int", nullable: true),
                    BeforeMetricValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    AfterMetricValue = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: true),
                    ImprovementPct = table.Column<decimal>(type: "decimal(8,4)", precision: 8, scale: 4, nullable: true),
                    MeasuredAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MeasurementWindowDays = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdaptiveLearningRecommendationOutcomes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningRecommendationOutcomes_AdaptiveLearningRules_RelatedRuleId",
                        column: x => x.RelatedRuleId,
                        principalTable: "AdaptiveLearningRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AdaptiveLearningRecommendationOutcomes_ScraperConfigurations_ScraperId",
                        column: x => x.ScraperId,
                        principalTable: "ScraperConfigurations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningInsightDismissals_ExpiresAt",
                table: "AdaptiveLearningInsightDismissals",
                column: "ExpiresAt",
                filter: "[ExpiresAt] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningInsightDismissals_RelatedRuleId",
                table: "AdaptiveLearningInsightDismissals",
                column: "RelatedRuleId");

            migrationBuilder.CreateIndex(
                name: "UX_AdaptiveLearningInsightDismissals_User_Insight_Action",
                table: "AdaptiveLearningInsightDismissals",
                columns: new[] { "DismissedByAspNetUserId", "InsightId", "Action" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRecommendationOutcomes_Insight_AcceptedAt",
                table: "AdaptiveLearningRecommendationOutcomes",
                columns: new[] { "InsightId", "AcceptedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRecommendationOutcomes_Pending",
                table: "AdaptiveLearningRecommendationOutcomes",
                columns: new[] { "AfterMetricValue", "AcceptedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRecommendationOutcomes_RelatedRuleId",
                table: "AdaptiveLearningRecommendationOutcomes",
                column: "RelatedRuleId");

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningRecommendationOutcomes_ScraperId",
                table: "AdaptiveLearningRecommendationOutcomes",
                column: "ScraperId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdaptiveLearningInsightDismissals");

            migrationBuilder.DropTable(
                name: "AdaptiveLearningRecommendationOutcomes");

            migrationBuilder.DropColumn(
                name: "DismissalTtlDays",
                table: "AdaptiveLearningConfigurations");
        }
    }
}
