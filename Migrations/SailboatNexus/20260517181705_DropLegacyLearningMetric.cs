using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class DropLegacyLearningMetric : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LearningMetrics");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LearningMetrics",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ActualImprovement = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    AdaptationsApplied = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    Domain = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ExpectedImprovement = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ImprovedCount = table.Column<int>(type: "int", nullable: false),
                    LearningValue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NewRulesCreated = table.Column<int>(type: "int", nullable: false),
                    PatternsProcessed = table.Column<int>(type: "int", nullable: false),
                    ReprocessCompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReprocessedCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LearningMetrics", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_CreatedAt",
                table: "LearningMetrics",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_Domain",
                table: "LearningMetrics",
                column: "Domain");

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_Domain_Category",
                table: "LearningMetrics",
                columns: new[] { "Domain", "Category" });

            migrationBuilder.CreateIndex(
                name: "IX_LearningMetrics_Domain_CreatedAt",
                table: "LearningMetrics",
                columns: new[] { "Domain", "CreatedAt" });
        }
    }
}
