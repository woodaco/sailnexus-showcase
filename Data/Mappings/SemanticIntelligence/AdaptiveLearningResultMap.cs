using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class AdaptiveLearningResultMap : IEntityTypeConfiguration<AdaptiveLearningResult>
{
    public void Configure(EntityTypeBuilder<AdaptiveLearningResult> builder)
    {
        builder.ToTable("AdaptiveLearningResults");
        builder.HasKey(e => e.Id);

        // Decimal precision
        builder.Property(e => e.LearningValue).HasPrecision(6, 4);
        builder.Property(e => e.PerformanceImprovement).HasPrecision(6, 2);
        builder.Property(e => e.ConfidenceScore).HasPrecision(5, 3);

        // Scraper run is nullable so stream-anchored rule rows (no run
        // attribution) satisfy the FK.
        builder.HasOne(e => e.ScraperRun)
            .WithMany()
            .HasForeignKey(e => e.ScraperRunId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);

        // Configure relationship with scraper configuration
        builder.HasOne(e => e.ScraperConfiguration)
            .WithMany()
            .HasForeignKey(e => e.ScraperId)
            .OnDelete(DeleteBehavior.Restrict);

        // Configure learning rules collection
        builder.HasMany(e => e.LearningRules)
            .WithOne(r => r.AdaptiveLearningResult)
            .HasForeignKey(r => r.AdaptiveLearningResultId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(e => e.EventCategory)
            .HasConversion<int>()
            .IsRequired()
            .HasDefaultValue(Models.Enums.LearningEventCategory.Unspecified);

        // Optional FK from event → rule. NoAction (rather than SetNull or
        // Cascade) because AdaptiveLearningRule.AdaptiveLearningResultId
        // already cascade-deletes rules when a result is deleted; SQL Server
        // rejects any additional cascade path through Result.RuleId. NoAction
        // means a rule can't be hard-deleted while events still reference it
        // — which is fine: the canonical path is deactivation, not deletion.
        builder.HasOne(e => e.Rule)
            .WithMany()
            .HasForeignKey(e => e.RuleId)
            .OnDelete(DeleteBehavior.NoAction)
            .IsRequired(false);

        builder.HasIndex(e => new { e.EventCategory, e.CreatedAt })
            .HasDatabaseName("IX_AdaptiveLearningResults_Category_CreatedAt");

        builder.HasIndex(e => new { e.RuleId, e.CreatedAt })
            .HasDatabaseName("IX_AdaptiveLearningResults_Rule_CreatedAt")
            .HasFilter("[RuleId] IS NOT NULL");
    }
}
