using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class PatternRecognitionResultMap : IEntityTypeConfiguration<PatternRecognitionResult>
{
    public void Configure(EntityTypeBuilder<PatternRecognitionResult> builder)
    {
        builder.ToTable("PatternRecognitionResults");
        builder.HasKey(e => e.Id);

        // Configure string properties with max lengths
        builder.Property(e => e.PatternId)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.PatternName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.PatternDescription)
            .HasMaxLength(1000);

        builder.Property(e => e.PatternType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.PatternCategory)
            .HasMaxLength(50);

        // Configure decimal properties with precision
        builder.Property(e => e.ConfidenceScore)
            .HasPrecision(5, 4)
            .IsRequired();

        builder.Property(e => e.PatternStrength)
            .HasPrecision(5, 4)
            .IsRequired();

        builder.Property(e => e.BusinessImpactScore)
            .HasPrecision(5, 4)
            .IsRequired();

        builder.Property(e => e.SuccessRate)
            .HasPrecision(5, 4)
            .IsRequired();

        // Configure datetime defaults
        builder.Property(e => e.DiscoveredAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure JSON column types
        builder.Property(e => e.ExamplesJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.SupportingEvidenceJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.FeatureImportanceJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ImplementationRecommendationsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.MetadataJson)
            .HasColumnType("nvarchar(max)");

        // Configure relationship with semantic analysis result
        builder.HasOne(e => e.SemanticAnalysisResult)
            .WithMany(r => r.PatternRecognitionResults)
            .HasForeignKey(e => e.SemanticAnalysisResultId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(e => e.PatternId)
            .IsUnique()
            .HasDatabaseName("IX_PatternRecognitionResults_PatternId");

        builder.HasIndex(e => e.PatternType)
            .HasDatabaseName("IX_PatternRecognitionResults_PatternType");

        builder.HasIndex(e => e.PatternCategory)
            .HasDatabaseName("IX_PatternRecognitionResults_PatternCategory");

        builder.HasIndex(e => e.ConfidenceScore)
            .HasDatabaseName("IX_PatternRecognitionResults_ConfidenceScore");

        builder.HasIndex(e => e.DiscoveredAt)
            .HasDatabaseName("IX_PatternRecognitionResults_DiscoveredAt");

        builder.HasIndex(e => e.IsActive)
            .HasDatabaseName("IX_PatternRecognitionResults_IsActive");

        builder.HasIndex(e => e.SemanticAnalysisResultId)
            .HasDatabaseName("IX_PatternRecognitionResults_SemanticAnalysisId");

        // Composite indexes for common queries
        builder.HasIndex(e => new { e.PatternType, e.ConfidenceScore })
            .HasDatabaseName("IX_PatternRecognitionResults_Type_Confidence");

        builder.HasIndex(e => new { e.IsActive, e.PatternType, e.DiscoveredAt })
            .HasDatabaseName("IX_PatternRecognitionResults_Active_Type_Date");
    }
}
