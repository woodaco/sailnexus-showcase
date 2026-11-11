using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class SemanticAnalysisResultMap : IEntityTypeConfiguration<SemanticAnalysisResult>
{
    public void Configure(EntityTypeBuilder<SemanticAnalysisResult> builder)
    {
        builder.ToTable("SemanticAnalysisResults");
        builder.HasKey(e => e.Id);

        // Configure decimal properties with precision
        builder.Property(e => e.ConfidenceScore)
            .HasPrecision(5, 2);

        builder.Property(e => e.SimilarityScore)
            .HasPrecision(5, 2);

        // Configure string properties with max lengths
        builder.Property(e => e.AnalysisType)
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.ResultData)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.Category)
            .HasMaxLength(50);

        builder.Property(e => e.Tags)
            .HasMaxLength(500);

        // Configure datetime defaults
        builder.Property(e => e.CreatedDate)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure relationships with controlled cascade behavior
        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.Restrict); // Restrict to avoid cascade cycles

        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.SetNull); // Preserve analysis when user deleted

        // ScraperRun - nullable for manual-trigger analyses. Restrict prevents
        // cascade-cycles with ScraperConfigurations -> ScraperRuns -> Semantic*.
        builder.HasOne(e => e.ScraperRun)
            .WithMany()
            .HasForeignKey(e => e.ScraperRunId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // ScraperConfiguration - nullable for manual-trigger analyses; Restrict
        // for the same cascade-cycle reason.
        builder.HasOne(e => e.ScraperConfiguration)
            .WithMany()
            .HasForeignKey(e => e.ScraperId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_SemanticAnalysisResults_BoatListingId");

        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_SemanticAnalysisResults_UserId");

        builder.HasIndex(e => e.AnalysisType)
            .HasDatabaseName("IX_SemanticAnalysisResults_AnalysisType");

        builder.HasIndex(e => e.CreatedDate)
            .HasDatabaseName("IX_SemanticAnalysisResults_CreatedDate");

        // Schema versioning + validation pipeline fields
        builder.Property(e => e.SchemaVersion)
            .HasMaxLength(10)
            .IsRequired()
            .HasDefaultValue("v1");

        builder.Property(e => e.ValidationStatus)
            .HasMaxLength(20)
            .IsRequired()
            .HasDefaultValue("pending");

        // Composite index to support "latest results per category" style queries
        // (this entity has no SegmentKey/AnalyzedAt — Category + CreatedAt is the
        // closest reasonable proxy).
        builder.HasIndex(e => new { e.Category, e.CreatedAt })
            .HasDatabaseName("IX_SemanticAnalysisResults_Category_CreatedAt");

        // Market Map additions
        builder.Property(e => e.Origin)
            .HasConversion<int>()
            .IsRequired()
            .HasDefaultValue(AnalysisOrigin.ScraperRunCompletion);

        builder.Property(e => e.IdempotencyKey)
            .HasMaxLength(200);

        // Unique-where-non-null: SQL Server filtered unique index. Lets repeat
        // deliveries (same idempotency_key) get rejected at the DB level even
        // if application-level idempotency is bypassed.
        builder.HasIndex(e => e.IdempotencyKey)
            .HasDatabaseName("IX_SemanticAnalysisResults_IdempotencyKey")
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL");

        builder.Property(e => e.IsActiveAnalysis)
            .IsRequired()
            .HasDefaultValue(false);

        // Filtered unique index: at most one Clustering row may be the active
        // analysis at a time. AnalysisType is stored as int (enum), Clustering=0.
        builder.HasIndex(e => new { e.IsActiveAnalysis, e.AnalysisType })
            .HasDatabaseName("UX_SemanticAnalysisResults_ActiveClustering")
            .IsUnique()
            .HasFilter("[IsActiveAnalysis] = 1 AND [AnalysisType] = 0");
    }
}
