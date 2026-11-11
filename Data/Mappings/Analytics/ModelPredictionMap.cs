using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class ModelPredictionMap : IEntityTypeConfiguration<ModelPrediction>
{
    public void Configure(EntityTypeBuilder<ModelPrediction> builder)
    {
        builder.ToTable("ModelPredictions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.PredictedValue).HasPrecision(18, 4);
        builder.Property(e => e.ConfidenceLower).HasPrecision(18, 4);
        builder.Property(e => e.ConfidenceUpper).HasPrecision(18, 4);
        builder.Property(e => e.ConfidenceScore).HasPrecision(5, 4);

        builder.Property(e => e.PredictionKind)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.ModelVersion)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.FeaturesJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        builder.Property(e => e.PredictedAt).IsRequired();

        builder.HasOne(e => e.Listing)
            .WithMany()
            .HasForeignKey(e => e.ListingId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => new { e.ListingId, e.PredictionKind, e.PredictedAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("IX_ModelPredictions_Listing_Kind_PredictedAt");
    }
}
