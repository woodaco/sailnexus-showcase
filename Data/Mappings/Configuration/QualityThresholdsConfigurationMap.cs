using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class QualityThresholdsConfigurationMap : IEntityTypeConfiguration<QualityThresholdsConfiguration>
{
    public void Configure(EntityTypeBuilder<QualityThresholdsConfiguration> builder)
    {
        builder.ToTable("QualityThresholdsConfigurations");

        builder.HasKey(x => x.Id);

        // Quality Thresholds
        builder.Property(x => x.SailboatQualityThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(25.0f);

        builder.Property(x => x.GeneralQualityThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(35.0f);

        builder.Property(x => x.BoatListingThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(25.0f);

        builder.Property(x => x.YachtListingThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(25.0f);

        // Confidence Thresholds
        builder.Property(x => x.MinConfidenceScore)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(0.5f);

        builder.Property(x => x.ConfidenceValidityThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(0.2f);

        // Success Rate Thresholds
        builder.Property(x => x.SuccessRateThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(0.8f);

        builder.Property(x => x.FieldSuccessRateThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(0.6f);

        // Extraction Review Thresholds
        builder.Property(x => x.ExtractionAutoApprovalThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(0.9f);

        builder.Property(x => x.ExtractionReviewThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(0.7f);

        builder.Property(x => x.ExtractionRejectionThreshold)
            .IsRequired()
            .HasColumnType("real")
            .HasDefaultValue(0.3f);

        // Year Validation
        builder.Property(x => x.MinimumYear)
            .IsRequired()
            .HasDefaultValue(1950);

        builder.Property(x => x.MaximumYear)
            .IsRequired()
            .HasDefaultValue(2030);

        // Price Validation
        builder.Property(x => x.MinPrice)
            .IsRequired()
            .HasPrecision(18, 2)
            .HasDefaultValue(0m);

        builder.Property(x => x.MaxPrice)
            .IsRequired()
            .HasPrecision(18, 2)
            .HasDefaultValue(100000000m);

        // Length Validation
        builder.Property(x => x.MinLength)
            .IsRequired()
            .HasPrecision(10, 2)
            .HasDefaultValue(10m);

        builder.Property(x => x.MaxLength)
            .IsRequired()
            .HasPrecision(10, 2)
            .HasDefaultValue(200m);

        // Required Fields
        builder.Property(x => x.RequiredFields)
            .IsRequired()
            .HasMaxLength(1000)
            .HasDefaultValue("[\"title\", \"price\"]");

        // Audit Fields
        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();
    }
}
