using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class ArchivedSemanticAnalysisResultMap : IEntityTypeConfiguration<ArchivedSemanticAnalysisResult>
{
    public void Configure(EntityTypeBuilder<ArchivedSemanticAnalysisResult> builder)
    {
        // Table configuration
        builder.ToTable("ArchivedSemanticAnalysisResults");

        // Primary key
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedOnAdd();

        // String properties with max lengths
        builder.Property(a => a.AnalysisId)
            .HasMaxLength(100);

        builder.Property(a => a.Category)
            .HasMaxLength(50);

        builder.Property(a => a.Tags)
            .HasMaxLength(500);

        builder.Property(a => a.ComponentsUsed)
            .HasMaxLength(500);

        builder.Property(a => a.InsightsSummary)
            .HasColumnType("nvarchar(max)");

        builder.Property(a => a.ErrorMessage)
            .HasMaxLength(1000);

        builder.Property(a => a.ArchiveReason)
            .HasMaxLength(100);

        // nvarchar(max) properties
        builder.Property(a => a.ResultData)
            .HasColumnType("nvarchar(max)");

        builder.Property(a => a.MetadataJson)
            .HasColumnType("nvarchar(max)");

        // Decimal properties with precision
        builder.Property(a => a.ConfidenceScore)
            .HasPrecision(5, 4);

        builder.Property(a => a.SimilarityScore)
            .HasPrecision(5, 2);

        // Default values
        builder.Property(a => a.ArchivedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(a => a.Success)
            .HasDefaultValue(true);

        // Indexes for performance
        builder.HasIndex(a => a.PermanentDeletionDate)
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_PermanentDeletionDate")
            .HasFilter("[PermanentDeletionDate] IS NOT NULL");

        builder.HasIndex(a => a.ArchivedAt)
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_ArchivedAt");

        builder.HasIndex(a => a.OriginalCreatedAt)
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_OriginalCreatedAt");

        builder.HasIndex(a => a.AnalysisType)
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_AnalysisType");

        builder.HasIndex(a => a.ScraperRunId)
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_ScraperRunId");

        builder.HasIndex(a => a.BoatListingId)
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_BoatListingId");

        // Composite index for archive cleanup queries
        builder.HasIndex(a => new { a.ArchiveReason, a.ArchivedAt })
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_ArchiveReason_ArchivedAt");

        // Composite index for original record lookups
        builder.HasIndex(a => new { a.OriginalId, a.AnalysisType })
            .HasDatabaseName("IX_ArchivedSemanticAnalysisResults_OriginalId_AnalysisType");
    }
}
