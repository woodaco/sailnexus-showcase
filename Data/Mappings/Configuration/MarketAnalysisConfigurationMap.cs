using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class MarketAnalysisConfigurationMap : IEntityTypeConfiguration<MarketAnalysisConfiguration>
{
    public void Configure(EntityTypeBuilder<MarketAnalysisConfiguration> builder)
    {
        builder.ToTable("MarketAnalysisConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Deal Detection
        builder.Property(e => e.SignificantPriceDropPercent)
            .HasPrecision(5, 2)
            .HasDefaultValue(5m);
        builder.Property(e => e.HotDealThreshold)
            .HasPrecision(5, 2)
            .HasDefaultValue(85m);
        builder.Property(e => e.DaysOnMarketScoringDivisor)
            .HasPrecision(5, 2)
            .HasDefaultValue(3m);

        // Comparable Matching
        builder.Property(e => e.MinimumSimilarityThreshold)
            .HasPrecision(5, 2)
            .HasDefaultValue(60m);
        builder.Property(e => e.HighSimilarityThreshold)
            .HasPrecision(5, 2)
            .HasDefaultValue(85m);
        builder.Property(e => e.MaxComparablesPerListing).HasDefaultValue(10);
        builder.Property(e => e.SemanticSearchMinSimilarity)
            .HasPrecision(5, 2)
            .HasDefaultValue(0.3m);

        // Financing Defaults
        builder.Property(e => e.DefaultDownPaymentPercent)
            .HasPrecision(5, 2)
            .HasDefaultValue(0.20m);
        builder.Property(e => e.DefaultInterestRate)
            .HasPrecision(5, 3)
            .HasDefaultValue(0.065m);
        builder.Property(e => e.DefaultLoanTermYears).HasDefaultValue(15);

        // Collaborative Filtering
        builder.Property(e => e.MinInteractionsPerUser).HasDefaultValue(3);
        builder.Property(e => e.MinInteractionsPerBoat).HasDefaultValue(2);
        builder.Property(e => e.CollaborativeMinSimilarity)
            .HasPrecision(5, 2)
            .HasDefaultValue(0.1m);
        builder.Property(e => e.MaxSimilaritiesPerEntity).HasDefaultValue(50);
        builder.Property(e => e.SimilarityExpirationDays).HasDefaultValue(7);

        // User Submission Trust
        builder.Property(e => e.ApprovalsForTrustedUser).HasDefaultValue(3);
        builder.Property(e => e.HighQualitySubmissionThreshold)
            .HasPrecision(5, 2)
            .HasDefaultValue(0.7m);

        // Extraction Learning
        builder.Property(e => e.MinPatternsForExtractionRule).HasDefaultValue(3);
        builder.Property(e => e.MinExtractionRuleConfidence)
            .HasPrecision(5, 2)
            .HasDefaultValue(0.6m);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
