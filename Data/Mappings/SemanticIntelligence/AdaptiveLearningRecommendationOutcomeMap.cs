using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class AdaptiveLearningRecommendationOutcomeMap : IEntityTypeConfiguration<AdaptiveLearningRecommendationOutcome>
{
    public void Configure(EntityTypeBuilder<AdaptiveLearningRecommendationOutcome> builder)
    {
        builder.ToTable("AdaptiveLearningRecommendationOutcomes");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.InsightId)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.Kind).HasConversion<int>().IsRequired();
        builder.Property(e => e.Action).HasConversion<int>().IsRequired();
        builder.Property(e => e.AcceptedAt).HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.AspNetUserId).HasMaxLength(450);

        builder.Property(e => e.MetricKey)
            .IsRequired()
            .HasMaxLength(80);

        builder.Property(e => e.Domain).HasMaxLength(255);

        builder.Property(e => e.BeforeMetricValue).HasPrecision(18, 4);
        builder.Property(e => e.AfterMetricValue).HasPrecision(18, 4);
        builder.Property(e => e.ImprovementPct).HasPrecision(8, 4);

        // SetNull: hard-deleting a scraper or rule doesn't lose the outcome
        // history (useful for "we deleted scraper X — what improved? what didn't?").
        builder.HasOne(e => e.ScraperConfiguration)
            .WithMany()
            .HasForeignKey(e => e.ScraperId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);

        builder.HasOne(e => e.RelatedRule)
            .WithMany()
            .HasForeignKey(e => e.RelatedRuleId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);

        // Measurement job scans for rows that are due to be measured.
        builder.HasIndex(e => new { e.AfterMetricValue, e.AcceptedAt })
            .HasDatabaseName("IX_AdaptiveLearningRecommendationOutcomes_Pending");

        builder.HasIndex(e => new { e.InsightId, e.AcceptedAt })
            .HasDatabaseName("IX_AdaptiveLearningRecommendationOutcomes_Insight_AcceptedAt");
    }
}
