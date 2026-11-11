using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class SemanticAnalysisManualTriggerNullableFKs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SemanticAnalysisResults_ScraperConfigurations_ScraperId",
                table: "SemanticAnalysisResults");

            migrationBuilder.AlterColumn<int>(
                name: "ScraperRunId",
                table: "SemanticAnalysisResults",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "ScraperId",
                table: "SemanticAnalysisResults",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "ScraperRunId",
                table: "ArchivedSemanticAnalysisResults",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<int>(
                name: "ScraperId",
                table: "ArchivedSemanticAnalysisResults",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddForeignKey(
                name: "FK_SemanticAnalysisResults_ScraperConfigurations_ScraperId",
                table: "SemanticAnalysisResults",
                column: "ScraperId",
                principalTable: "ScraperConfigurations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SemanticAnalysisResults_ScraperConfigurations_ScraperId",
                table: "SemanticAnalysisResults");

            migrationBuilder.AlterColumn<int>(
                name: "ScraperRunId",
                table: "SemanticAnalysisResults",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ScraperId",
                table: "SemanticAnalysisResults",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ScraperRunId",
                table: "ArchivedSemanticAnalysisResults",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ScraperId",
                table: "ArchivedSemanticAnalysisResults",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_SemanticAnalysisResults_ScraperConfigurations_ScraperId",
                table: "SemanticAnalysisResults",
                column: "ScraperId",
                principalTable: "ScraperConfigurations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
