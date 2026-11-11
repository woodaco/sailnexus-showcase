using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SailNexus.Migrations.SailboatNexus
{
    /// <summary>
    /// Intentionally empty. Every schema change the Market Map needed
    /// (Origin/IdempotencyKey/IsActiveAnalysis on SemanticAnalysisResults,
    /// SilhouetteScore/AlgorithmUsed/CentroidPriceP10..P90/Version on
    /// SemanticClusters, IsPrimary/PriceResidual on SemanticClusterItems,
    /// the new SemanticConfigChangeAudits table, and filtered unique indexes)
    /// landed in the prior migration <c>20260512015137_SyncPendingModelChanges</c>.
    /// This stub stays in tree because it was already applied to dev DBs.
    /// </summary>
    public partial class MarketMapReclusterAudit : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
