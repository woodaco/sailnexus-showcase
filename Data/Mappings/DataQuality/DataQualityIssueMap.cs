using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.DataQuality;

namespace SailNexus.Data.Mappings.DataQuality;

public class DataQualityIssueMap : IEntityTypeConfiguration<DataQualityIssue>
{
    public void Configure(EntityTypeBuilder<DataQualityIssue> builder)
    {
        // Table configuration
        builder.ToTable("DataQualityIssues");

        // Primary key
        builder.HasKey(dqi => dqi.Id);
        builder.Property(dqi => dqi.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(dqi => dqi.IssueType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(dqi => dqi.Description)
            .IsRequired()
            .HasMaxLength(1000);

        // Optional string properties with lengths
        builder.Property(dqi => dqi.Status).HasMaxLength(20).HasDefaultValue("Open");
        builder.Property(dqi => dqi.ResolvedBy).HasMaxLength(450);
        builder.Property(dqi => dqi.SuggestedFix).HasMaxLength(1000);
        builder.Property(dqi => dqi.ResolutionNotes).HasMaxLength(2000);

        // Default values
        builder.Property(dqi => dqi.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(dqi => dqi.Listing)
            .WithMany()
            .HasForeignKey(dqi => dqi.ListingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(dqi => dqi.ListingId)
            .HasDatabaseName("IX_DataQualityIssues_ListingId");

        builder.HasIndex(dqi => dqi.IssueType)
            .HasDatabaseName("IX_DataQualityIssues_IssueType");

        builder.HasIndex(dqi => dqi.Status)
            .HasDatabaseName("IX_DataQualityIssues_Status");

        builder.HasIndex(dqi => dqi.CreatedDate)
            .HasDatabaseName("IX_DataQualityIssues_CreatedDate");

        builder.HasIndex(dqi => dqi.ResolvedDate)
            .HasDatabaseName("IX_DataQualityIssues_ResolvedDate");

        // Composite indexes for common queries
        builder.HasIndex(dqi => new { dqi.Status, dqi.CreatedDate })
            .HasDatabaseName("IX_DataQualityIssues_Status_Created");

        builder.HasIndex(dqi => new { dqi.ListingId, dqi.Status })
            .HasDatabaseName("IX_DataQualityIssues_Listing_Status");
    }
}
