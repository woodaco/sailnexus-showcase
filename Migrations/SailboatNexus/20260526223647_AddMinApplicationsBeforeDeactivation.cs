using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AddMinApplicationsBeforeDeactivation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // W11-1: existing rows backfill to 5 (matches the prior hardcoded
            // floor in AdaptiveLearningOptimizer.OptimizeSingleScraperAsync).
            // New rows default to the entity initializer (also 5).
            migrationBuilder.AddColumn<int>(
                name: "MinApplicationsBeforeDeactivation",
                table: "AdaptiveLearningConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 5);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MinApplicationsBeforeDeactivation",
                table: "AdaptiveLearningConfigurations");
        }
    }
}
