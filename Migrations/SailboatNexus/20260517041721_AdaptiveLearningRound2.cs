using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AdaptiveLearningRound2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DeactivationCategory",
                table: "AdaptiveLearningRules",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EventCategory",
                table: "AdaptiveLearningResults",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RuleId",
                table: "AdaptiveLearningResults",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OptimizerWindowDays",
                table: "AdaptiveLearningConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 14);

            migrationBuilder.AddColumn<int>(
                name: "OrphanRuleArchiveDays",
                table: "AdaptiveLearningConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 90);

            migrationBuilder.AddColumn<int>(
                name: "RuleCacheTtlMinutes",
                table: "AdaptiveLearningConfigurations",
                type: "int",
                nullable: false,
                defaultValue: 15);

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningResults_Category_CreatedAt",
                table: "AdaptiveLearningResults",
                columns: new[] { "EventCategory", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AdaptiveLearningResults_Rule_CreatedAt",
                table: "AdaptiveLearningResults",
                columns: new[] { "RuleId", "CreatedAt" },
                filter: "[RuleId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_AdaptiveLearningResults_AdaptiveLearningRules_RuleId",
                table: "AdaptiveLearningResults",
                column: "RuleId",
                principalTable: "AdaptiveLearningRules",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdaptiveLearningResults_AdaptiveLearningRules_RuleId",
                table: "AdaptiveLearningResults");

            migrationBuilder.DropIndex(
                name: "IX_AdaptiveLearningResults_Category_CreatedAt",
                table: "AdaptiveLearningResults");

            migrationBuilder.DropIndex(
                name: "IX_AdaptiveLearningResults_Rule_CreatedAt",
                table: "AdaptiveLearningResults");

            migrationBuilder.DropColumn(
                name: "DeactivationCategory",
                table: "AdaptiveLearningRules");

            migrationBuilder.DropColumn(
                name: "EventCategory",
                table: "AdaptiveLearningResults");

            migrationBuilder.DropColumn(
                name: "RuleId",
                table: "AdaptiveLearningResults");

            migrationBuilder.DropColumn(
                name: "OptimizerWindowDays",
                table: "AdaptiveLearningConfigurations");

            migrationBuilder.DropColumn(
                name: "OrphanRuleArchiveDays",
                table: "AdaptiveLearningConfigurations");

            migrationBuilder.DropColumn(
                name: "RuleCacheTtlMinutes",
                table: "AdaptiveLearningConfigurations");
        }
    }
}
