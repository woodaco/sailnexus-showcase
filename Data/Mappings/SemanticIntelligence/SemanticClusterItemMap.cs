using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class SemanticClusterItemMap : IEntityTypeConfiguration<SemanticClusterItem>
{
    public void Configure(EntityTypeBuilder<SemanticClusterItem> builder)
    {
        builder.ToTable("SemanticClusterItems");
        builder.HasKey(e => e.Id);

        // Configure decimal properties with precision
        builder.Property(e => e.DistanceFromCentroid)
            .HasPrecision(8, 4);

        builder.Property(e => e.SimilarityScore)
            .HasPrecision(5, 2);

        builder.Property(e => e.ClusterWeight)
            .HasPrecision(5, 4)
            .HasDefaultValue(1.0m);

        // Configure string properties with max lengths
        builder.Property(e => e.ItemType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.FeatureVector)
            .HasColumnType("nvarchar(max)");

        // Configure datetime defaults
        builder.Property(e => e.AddedDate)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure relationships with controlled cascade behavior
        builder.HasOne(e => e.SemanticCluster)
            .WithMany(c => c.Items)
            .HasForeignKey(e => e.SemanticClusterId)
            .OnDelete(DeleteBehavior.Cascade); // Safe because cluster is the parent

        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.Restrict); // Restrict to avoid cascade cycle via SemanticAnalysisResult

        // Indexes for performance
        builder.HasIndex(e => e.SemanticClusterId)
            .HasDatabaseName("IX_SemanticClusterItems_SemanticClusterId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_SemanticClusterItems_BoatListingId");

        builder.HasIndex(e => e.ItemType)
            .HasDatabaseName("IX_SemanticClusterItems_ItemType");

        builder.HasIndex(e => e.SimilarityScore)
            .HasDatabaseName("IX_SemanticClusterItems_SimilarityScore");

        // Composite index for cluster analysis
        builder.HasIndex(e => new { e.SemanticClusterId, e.SimilarityScore })
            .HasDatabaseName("IX_SemanticClusterItems_Cluster_Score");

        // Market Map additions
        builder.Property(e => e.IsPrimary).IsRequired().HasDefaultValue(false);
        builder.Property(e => e.PriceResidual).HasPrecision(12, 2);

        // Filtered index for /api/marketmap/boats/{id}/segment lookups.
        // Only rows where IsPrimary=true are interesting; with the active-pointer
        // invariant there's at most one such row per BoatListingId.
        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_SemanticClusterItems_BoatListingId_Primary")
            .HasFilter("[IsPrimary] = 1 AND [BoatListingId] IS NOT NULL");

        // Outlier-ranking index: best deals = largest PriceResidual within a cluster.
        builder.HasIndex(e => new { e.SemanticClusterId, e.PriceResidual })
            .HasDatabaseName("IX_SemanticClusterItems_Cluster_PriceResidual");

        // Slice 1: per-item outlier flag for admin "mark as outlier".
        builder.Property(e => e.IsOutlier).IsRequired().HasDefaultValue(false);
    }
}
