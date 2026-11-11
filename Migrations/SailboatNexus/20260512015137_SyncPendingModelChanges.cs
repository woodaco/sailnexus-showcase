using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class SyncPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_SemanticClusterItems_BoatListingId",
                table: "SemanticClusterItems");

            migrationBuilder.AddColumn<string>(
                name: "AlgorithmUsed",
                table: "SemanticClusters",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "CentroidPriceP10",
                table: "SemanticClusters",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CentroidPriceP50",
                table: "SemanticClusters",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CentroidPriceP90",
                table: "SemanticClusters",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SilhouetteScore",
                table: "SemanticClusters",
                type: "decimal(5,4)",
                precision: 5,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "SemanticClusters",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "IsPrimary",
                table: "SemanticClusterItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceResidual",
                table: "SemanticClusterItems",
                type: "decimal(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "SemanticAnalysisResults",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActiveAnalysis",
                table: "SemanticAnalysisResults",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Origin",
                table: "SemanticAnalysisResults",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Caller",
                table: "LlmRequestLogs",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CorrelationId",
                table: "LlmRequestLogs",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorkerAttemptCount",
                table: "LlmRequestLogs",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "LlmActivityMinutes",
                columns: table => new
                {
                    MinuteUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ServerId = table.Column<int>(type: "int", nullable: false),
                    RequestCount = table.Column<int>(type: "int", nullable: false),
                    FailureCount = table.Column<int>(type: "int", nullable: false),
                    TotalTokens = table.Column<long>(type: "bigint", nullable: false),
                    AvgGenerationMs = table.Column<double>(type: "float", nullable: false),
                    AvgQueueWaitMs = table.Column<double>(type: "float", nullable: false),
                    MaxCpuPct = table.Column<double>(type: "float", nullable: false),
                    MaxGpuPct = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LlmActivityMinutes", x => new { x.MinuteUtc, x.ServerId });
                    table.ForeignKey(
                        name: "FK_LlmActivityMinutes_LlmServers_ServerId",
                        column: x => x.ServerId,
                        principalTable: "LlmServers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SemanticConfigChangeAudits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    ChangeType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ResultingAnalysisId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Success = table.Column<bool>(type: "bit", nullable: false),
                    ErrorMessage = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SemanticConfigChangeAudits", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusters_Version_CreatedAt",
                table: "SemanticClusters",
                columns: new[] { "Version", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_BoatListingId_Primary",
                table: "SemanticClusterItems",
                column: "BoatListingId",
                filter: "[IsPrimary] = 1 AND [BoatListingId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_Cluster_PriceResidual",
                table: "SemanticClusterItems",
                columns: new[] { "SemanticClusterId", "PriceResidual" });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticAnalysisResults_IdempotencyKey",
                table: "SemanticAnalysisResults",
                column: "IdempotencyKey",
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_SemanticAnalysisResults_ActiveClustering",
                table: "SemanticAnalysisResults",
                columns: new[] { "IsActiveAnalysis", "AnalysisType" },
                unique: true,
                filter: "[IsActiveAnalysis] = 1 AND [AnalysisType] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_Caller_RequestTimestamp",
                table: "LlmRequestLogs",
                columns: new[] { "Caller", "RequestTimestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_LlmRequestLogs_CorrelationId",
                table: "LlmRequestLogs",
                column: "CorrelationId");

            migrationBuilder.CreateIndex(
                name: "IX_LlmActivityMinutes_MinuteUtc_Desc",
                table: "LlmActivityMinutes",
                column: "MinuteUtc",
                descending: new bool[0]);

            migrationBuilder.CreateIndex(
                name: "IX_LlmActivityMinutes_ServerId",
                table: "LlmActivityMinutes",
                column: "ServerId");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticConfigChangeAudits_CreatedAt",
                table: "SemanticConfigChangeAudits",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticConfigChangeAudits_UserId_CreatedAt",
                table: "SemanticConfigChangeAudits",
                columns: new[] { "UserId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LlmActivityMinutes");

            migrationBuilder.DropTable(
                name: "SemanticConfigChangeAudits");

            migrationBuilder.DropIndex(
                name: "IX_SemanticClusters_Version_CreatedAt",
                table: "SemanticClusters");

            migrationBuilder.DropIndex(
                name: "IX_SemanticClusterItems_BoatListingId_Primary",
                table: "SemanticClusterItems");

            migrationBuilder.DropIndex(
                name: "IX_SemanticClusterItems_Cluster_PriceResidual",
                table: "SemanticClusterItems");

            migrationBuilder.DropIndex(
                name: "IX_SemanticAnalysisResults_IdempotencyKey",
                table: "SemanticAnalysisResults");

            migrationBuilder.DropIndex(
                name: "UX_SemanticAnalysisResults_ActiveClustering",
                table: "SemanticAnalysisResults");

            migrationBuilder.DropIndex(
                name: "IX_LlmRequestLogs_Caller_RequestTimestamp",
                table: "LlmRequestLogs");

            migrationBuilder.DropIndex(
                name: "IX_LlmRequestLogs_CorrelationId",
                table: "LlmRequestLogs");

            migrationBuilder.DropColumn(
                name: "AlgorithmUsed",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "CentroidPriceP10",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "CentroidPriceP50",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "CentroidPriceP90",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "SilhouetteScore",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "IsPrimary",
                table: "SemanticClusterItems");

            migrationBuilder.DropColumn(
                name: "PriceResidual",
                table: "SemanticClusterItems");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "SemanticAnalysisResults");

            migrationBuilder.DropColumn(
                name: "IsActiveAnalysis",
                table: "SemanticAnalysisResults");

            migrationBuilder.DropColumn(
                name: "Origin",
                table: "SemanticAnalysisResults");

            migrationBuilder.DropColumn(
                name: "Caller",
                table: "LlmRequestLogs");

            migrationBuilder.DropColumn(
                name: "CorrelationId",
                table: "LlmRequestLogs");

            migrationBuilder.DropColumn(
                name: "WorkerAttemptCount",
                table: "LlmRequestLogs");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusterItems_BoatListingId",
                table: "SemanticClusterItems",
                column: "BoatListingId");
        }
    }
}
