using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <inheritdoc />
    public partial class ClusterLineageAndOperations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClusterKey",
                table: "SemanticClusters",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IsOutlier",
                table: "SemanticClusters",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "LineageOriginAnalysisId",
                table: "SemanticClusters",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ParentClusterKey",
                table: "SemanticClusters",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsOutlier",
                table: "SemanticClusterItems",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "ClusterOperationAudits",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Operation = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ActorUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    AnalysisResultId = table.Column<int>(type: "int", nullable: false),
                    ClusterKeyBefore = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ClusterKeyAfter = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    ItemsAffected = table.Column<int>(type: "int", nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClusterOperationAudits", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusters_ClusterKey_AnalysisId",
                table: "SemanticClusters",
                columns: new[] { "SemanticAnalysisResultId", "ClusterKey" },
                unique: true,
                filter: "[ClusterKey] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusters_LineageOriginAnalysisId",
                table: "SemanticClusters",
                column: "LineageOriginAnalysisId",
                filter: "[LineageOriginAnalysisId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SemanticClusters_ParentClusterKey",
                table: "SemanticClusters",
                column: "ParentClusterKey",
                filter: "[ParentClusterKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ClusterOperationAudits_AnalysisId",
                table: "ClusterOperationAudits",
                column: "AnalysisResultId");

            migrationBuilder.CreateIndex(
                name: "IX_ClusterOperationAudits_OccurredAt",
                table: "ClusterOperationAudits",
                column: "OccurredAt",
                descending: new bool[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClusterOperationAudits");

            migrationBuilder.DropIndex(
                name: "IX_SemanticClusters_ClusterKey_AnalysisId",
                table: "SemanticClusters");

            migrationBuilder.DropIndex(
                name: "IX_SemanticClusters_LineageOriginAnalysisId",
                table: "SemanticClusters");

            migrationBuilder.DropIndex(
                name: "IX_SemanticClusters_ParentClusterKey",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "ClusterKey",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "IsOutlier",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "LineageOriginAnalysisId",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "ParentClusterKey",
                table: "SemanticClusters");

            migrationBuilder.DropColumn(
                name: "IsOutlier",
                table: "SemanticClusterItems");
        }
    }
}
