using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class DataQualityAssessmentMap : IEntityTypeConfiguration<DataQualityAssessment>
{
    public void Configure(EntityTypeBuilder<DataQualityAssessment> builder)
    {
        builder.ToTable("DataQualityAssessments");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.OverallScore).HasPrecision(5, 2);

        // nvarchar(max) for JSON breakdown
        builder.Property(e => e.Breakdown)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(e => e.EngineVersion)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.AssessedAt).IsRequired();

        builder.HasOne(e => e.Listing)
            .WithMany()
            .HasForeignKey(e => e.ListingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => new { e.ListingId, e.AssessedAt })
            .IsDescending(false, true)
            .HasDatabaseName("IX_DataQualityAssessments_Listing_AssessedAt");
    }
}
