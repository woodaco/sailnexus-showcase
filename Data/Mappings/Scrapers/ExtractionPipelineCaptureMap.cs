using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ExtractionPipelineCaptureMap : IEntityTypeConfiguration<ExtractionPipelineCapture>
{
    public void Configure(EntityTypeBuilder<ExtractionPipelineCapture> builder)
    {
        builder.ToTable("ExtractionPipelineCaptures");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.ScraperRunId)
               .IsRequired(false);

        builder.Property(x => x.ScraperConfigurationId)
               .IsRequired(false);

        builder.Property(x => x.CapturedAt)
               .IsRequired();

        builder.Property(x => x.SourceUrl)
               .IsRequired()
               .HasMaxLength(2048);

        builder.Property(x => x.Domain)
               .HasMaxLength(255);

        builder.Property(x => x.ExtractionSuccess)
               .IsRequired();

        builder.Property(x => x.FinalStage)
               .HasMaxLength(100);

        builder.Property(x => x.TotalDurationMs)
               .IsRequired();

        builder.Property(x => x.OverallError)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.QualityScore)
               .IsRequired();

        builder.Property(x => x.QualityLevel)
               .HasMaxLength(20);

        builder.Property(x => x.ExtractedDataJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.LastReplayedAt);

        builder.Property(x => x.ReplayResultJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ReplayImproved);

        builder.Property(x => x.ReplayRegressed);

        // Indexes for efficient querying
        builder.HasIndex(x => x.ScraperRunId)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_ScraperRunId");

        builder.HasIndex(x => x.ScraperConfigurationId)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_ScraperConfigurationId");

        builder.HasIndex(x => x.CapturedAt)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_CapturedAt");

        builder.HasIndex(x => x.Domain)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_Domain");

        builder.HasIndex(x => x.ExtractionSuccess)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_ExtractionSuccess");

        builder.HasIndex(x => new { x.ScraperRunId, x.ExtractionSuccess })
               .HasDatabaseName("IX_ExtractionPipelineCaptures_RunId_Success");

        // Foreign key relationships - use Restrict to avoid cascade cycles
        builder.HasOne(x => x.ScraperRun)
               .WithMany()
               .HasForeignKey(x => x.ScraperRunId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ScraperConfiguration)
               .WithMany()
               .HasForeignKey(x => x.ScraperConfigurationId)
               .OnDelete(DeleteBehavior.Restrict);

        // One-to-many relationship with pipeline steps
        builder.HasMany(x => x.Steps)
               .WithOne(x => x.Capture)
               .HasForeignKey(x => x.CaptureId)
               .OnDelete(DeleteBehavior.Cascade);

        // New review status properties
        builder.Property(x => x.HasVisualCapture)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(x => x.ReviewStatus)
               .HasMaxLength(50);

        // One-to-one relationship with DOM replay capture
        builder.HasOne(x => x.DomReplayCapture)
               .WithOne(x => x.ExtractionCapture)
               .HasForeignKey<Models.Extractions.DomReplayCapture>(x => x.ExtractionCaptureId)
               .OnDelete(DeleteBehavior.Cascade);

        // One-to-one relationship with extraction review
        builder.HasOne(x => x.ExtractionReview)
               .WithOne(x => x.ExtractionCapture)
               .HasForeignKey<Models.Extractions.ExtractionReview>(x => x.ExtractionCaptureId)
               .OnDelete(DeleteBehavior.Cascade);

        // Index for review status filtering
        builder.HasIndex(x => x.ReviewStatus)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_ReviewStatus");

        // Frontier metadata — threaded from FrontierEntry at pop time
        builder.Property(x => x.FrontierScore)
               .HasPrecision(8, 4);

        builder.Property(x => x.FrontierCategory)
               .HasMaxLength(32);

        builder.Property(x => x.FrontierScoreTier)
               .HasMaxLength(32);

        builder.Property(x => x.FrontierTemplateHash)
               .HasMaxLength(64);

        builder.HasIndex(x => x.FrontierCategory)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_FrontierCategory");

        // Learning rules tracking
        builder.Property(x => x.AppliedLearningRulesJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AppliedLearningRulesCount)
               .IsRequired()
               .HasDefaultValue(0);

        // Index for captures with learning rules applied
        builder.HasIndex(x => x.AppliedLearningRulesCount)
               .HasDatabaseName("IX_ExtractionPipelineCaptures_AppliedLearningRulesCount");
    }
}
