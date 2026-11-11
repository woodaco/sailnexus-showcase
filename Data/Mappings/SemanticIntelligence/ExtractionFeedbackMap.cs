using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class ExtractionFeedbackMap : IEntityTypeConfiguration<ExtractionFeedback>
{
    public void Configure(EntityTypeBuilder<ExtractionFeedback> builder)
    {
        builder.ToTable("ExtractionFeedbacks");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        // Required fields
        builder.Property(x => x.Domain)
               .IsRequired()
               .HasMaxLength(255);

        builder.Property(x => x.RejectionCategory)
               .IsRequired()
               .HasMaxLength(50);

        // Optional string fields
        builder.Property(x => x.SourceUrl)
               .HasMaxLength(2000);

        builder.Property(x => x.FeedbackNotes)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AffectedFieldsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.FailedElementsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.CorrectValuesJson)
               .HasColumnType("nvarchar(max)");

        // Quality metrics
        builder.Property(x => x.QualityScore)
               .HasPrecision(5, 4);

        builder.Property(x => x.QualityLevel)
               .HasMaxLength(20);

        // Pattern identification
        builder.Property(x => x.PatternHash)
               .HasMaxLength(64);

        builder.Property(x => x.PatternConfidence)
               .HasPrecision(5, 4);

        // Timestamps
        builder.Property(x => x.RejectedAt)
               .IsRequired();

        builder.Property(x => x.CreatedAt)
               .IsRequired();

        // Indexes for efficient querying
        builder.HasIndex(x => x.Domain)
               .HasDatabaseName("IX_ExtractionFeedbacks_Domain");

        builder.HasIndex(x => x.RejectionCategory)
               .HasDatabaseName("IX_ExtractionFeedbacks_RejectionCategory");

        builder.HasIndex(x => x.PatternHash)
               .HasDatabaseName("IX_ExtractionFeedbacks_PatternHash");

        builder.HasIndex(x => x.LearningProcessed)
               .HasDatabaseName("IX_ExtractionFeedbacks_LearningProcessed");

        builder.HasIndex(x => x.CreatedAt)
               .HasDatabaseName("IX_ExtractionFeedbacks_CreatedAt");

        builder.HasIndex(x => new { x.Domain, x.RejectionCategory })
               .HasDatabaseName("IX_ExtractionFeedbacks_Domain_Category");

        builder.HasIndex(x => new { x.LearningProcessed, x.CreatedAt })
               .HasDatabaseName("IX_ExtractionFeedbacks_Unprocessed");

        // Foreign key relationships - use Restrict/NoAction to avoid cascade cycles
        // ExtractionReview already cascades to ExtractionPipelineCapture,
        // so we need to break the cascade path here
        builder.HasOne(x => x.ExtractionReview)
               .WithMany()
               .HasForeignKey(x => x.ExtractionReviewId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ExtractionCapture)
               .WithMany()
               .HasForeignKey(x => x.ExtractionCaptureId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ScraperConfiguration)
               .WithMany()
               .HasForeignKey(x => x.ScraperConfigurationId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.AdaptiveLearningResult)
               .WithMany()
               .HasForeignKey(x => x.AdaptiveLearningResultId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
