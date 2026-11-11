using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class SemanticClusterMap : IEntityTypeConfiguration<SemanticCluster>
{
    public void Configure(EntityTypeBuilder<SemanticCluster> builder)
    {
        builder.ToTable("SemanticClusters");
        builder.HasKey(e => e.Id);

        // Decimal precision
        builder.Property(e => e.CoherenceScore).HasPrecision(5, 4);
        builder.Property(e => e.AveragePriceFrom).HasPrecision(12, 2);
        builder.Property(e => e.AveragePriceTo).HasPrecision(12, 2);

        // Configure relationship with semantic analysis result
        builder.HasOne(e => e.SemanticAnalysisResult)
            .WithMany(r => r.SemanticClusters)
            .HasForeignKey(e => e.SemanticAnalysisResultId)
            .OnDelete(DeleteBehavior.Cascade);

        // Configure cluster items collection
        builder.HasMany(e => e.Items)
            .WithOne(i => i.SemanticCluster)
            .HasForeignKey(i => i.SemanticClusterId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes
        builder.HasIndex(e => e.SemanticAnalysisResultId)
            .HasDatabaseName("IX_SemanticClusters_SemanticAnalysisResultId");

        // Market Map additions: promoted fields from MetadataJson
        builder.Property(e => e.SilhouetteScore).HasPrecision(5, 4);
        builder.Property(e => e.AlgorithmUsed).HasMaxLength(50).IsRequired().HasDefaultValue("");
        builder.Property(e => e.CentroidPriceP10).HasPrecision(12, 2);
        builder.Property(e => e.CentroidPriceP50).HasPrecision(12, 2);
        builder.Property(e => e.CentroidPriceP90).HasPrecision(12, 2);
        builder.Property(e => e.Version).IsRequired().HasDefaultValue(1);

        builder.HasIndex(e => new { e.Version, e.CreatedAt })
            .HasDatabaseName("IX_SemanticClusters_Version_CreatedAt");

        // Cluster lineage additions (Slice 1)
        builder.Property(e => e.ClusterKey).HasMaxLength(80).IsRequired().HasDefaultValue("");
        builder.Property(e => e.ParentClusterKey).HasMaxLength(80);
        builder.Property(e => e.IsOutlier).IsRequired().HasDefaultValue(false);

        // ClusterKey is unique within an analysis result — admin URLs and
        // recommendation lookups treat (analysisResultId, clusterKey) as the
        // identity. Filtered so the migration's "" default doesn't collide
        // across legacy rows before backfill.
        builder.HasIndex(e => new { e.SemanticAnalysisResultId, e.ClusterKey })
            .HasDatabaseName("IX_SemanticClusters_ClusterKey_AnalysisId")
            .IsUnique()
            .HasFilter("[ClusterKey] <> ''");

        builder.HasIndex(e => e.ParentClusterKey)
            .HasDatabaseName("IX_SemanticClusters_ParentClusterKey")
            .HasFilter("[ParentClusterKey] IS NOT NULL");

        builder.HasIndex(e => e.LineageOriginAnalysisId)
            .HasDatabaseName("IX_SemanticClusters_LineageOriginAnalysisId")
            .HasFilter("[LineageOriginAnalysisId] IS NOT NULL");
    }
}
