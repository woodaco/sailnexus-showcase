using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class AdaptiveLearningResultNullableScraperRun : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdaptiveLearningResults_ScraperRuns_ScraperRunId",
                table: "AdaptiveLearningResults");

            migrationBuilder.AlterColumn<int>(
                name: "ScraperRunId",
                table: "AdaptiveLearningResults",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddForeignKey(
                name: "FK_AdaptiveLearningResults_ScraperRuns_ScraperRunId",
                table: "AdaptiveLearningResults",
                column: "ScraperRunId",
                principalTable: "ScraperRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AdaptiveLearningResults_ScraperRuns_ScraperRunId",
                table: "AdaptiveLearningResults");

            migrationBuilder.AlterColumn<int>(
                name: "ScraperRunId",
                table: "AdaptiveLearningResults",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AdaptiveLearningResults_ScraperRuns_ScraperRunId",
                table: "AdaptiveLearningResults",
                column: "ScraperRunId",
                principalTable: "ScraperRuns",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
