using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions;

namespace SailNexus.Data.Mappings.Extractions;

public class ExtractionReviewMap : IEntityTypeConfiguration<ExtractionReview>
{
    public void Configure(EntityTypeBuilder<ExtractionReview> builder)
    {
        builder.ToTable("ExtractionReviews");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.ExtractionCaptureId)
               .IsRequired();

        builder.Property(x => x.BoatListingId);

        // Review status
        builder.Property(x => x.Status)
               .IsRequired()
               .HasConversion<string>()
               .HasMaxLength(50);

        builder.Property(x => x.ReviewedAt);

        builder.Property(x => x.ReviewedByUserId);

        builder.Property(x => x.ReviewNotes)
               .HasMaxLength(2000);

        // Quality routing
        builder.Property(x => x.AutoApproved)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(x => x.QualityScore)
               .IsRequired();

        builder.Property(x => x.QualityLevel)
               .HasMaxLength(20);

        // Field-level review
        builder.Property(x => x.FieldCorrectionsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.FlaggedFieldsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.FieldsEditedCount)
               .IsRequired()
               .HasDefaultValue(0);

        // Timestamps
        builder.Property(x => x.CreatedAt)
               .IsRequired();

        builder.Property(x => x.UpdatedAt)
               .IsRequired();

        // Indexes
        builder.HasIndex(x => x.ExtractionCaptureId)
               .HasDatabaseName("IX_ExtractionReviews_ExtractionCaptureId")
               .IsUnique();

        builder.HasIndex(x => x.Status)
               .HasDatabaseName("IX_ExtractionReviews_Status");

        builder.HasIndex(x => x.ReviewedByUserId)
               .HasDatabaseName("IX_ExtractionReviews_ReviewedByUserId");

        builder.HasIndex(x => x.CreatedAt)
               .HasDatabaseName("IX_ExtractionReviews_CreatedAt");

        builder.HasIndex(x => x.QualityLevel)
               .HasDatabaseName("IX_ExtractionReviews_QualityLevel");

        builder.HasIndex(x => new { x.Status, x.CreatedAt })
               .HasDatabaseName("IX_ExtractionReviews_Status_CreatedAt");

        // Rejection feedback fields
        builder.Property(x => x.RejectionCategory)
               .HasMaxLength(50);

        builder.Property(x => x.AffectedFieldsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.FeedbackProcessed)
               .IsRequired()
               .HasDefaultValue(false);

        // Additional indexes
        builder.HasIndex(x => x.RejectionCategory)
               .HasDatabaseName("IX_ExtractionReviews_RejectionCategory");

        builder.HasIndex(x => x.FeedbackProcessed)
               .HasDatabaseName("IX_ExtractionReviews_FeedbackProcessed");

        // Foreign key relationships
        // NOTE: ExtractionCapture relationship is configured in ExtractionPipelineCaptureMap.cs
        // as a one-to-one relationship. Do NOT configure it here to avoid conflicts.

        builder.HasOne(x => x.BoatListing)
               .WithMany()
               .HasForeignKey(x => x.BoatListingId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.ReviewedByUser)
               .WithMany()
               .HasForeignKey(x => x.ReviewedByUserId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
