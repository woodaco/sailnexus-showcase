using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class AdaptiveLearningConfigurationMap : IEntityTypeConfiguration<AdaptiveLearningConfiguration>
{
    public void Configure(EntityTypeBuilder<AdaptiveLearningConfiguration> builder)
    {
        builder.ToTable("AdaptiveLearningConfigurations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.AdaptationStrategy)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("balanced");

        builder.Property(x => x.LearningRate)
            .IsRequired()
            .HasPrecision(5, 4)
            .HasDefaultValue(0.1m);

        builder.Property(x => x.ConfidenceThreshold)
            .IsRequired()
            .HasPrecision(5, 4)
            .HasDefaultValue(0.7m);

        builder.Property(x => x.MaxRulesPerScraper)
            .IsRequired()
            .HasDefaultValue(50);

        builder.Property(x => x.OptimizationFrequency)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("weekly");

        builder.Property(x => x.PerformanceThreshold)
            .IsRequired()
            .HasPrecision(5, 4)
            .HasDefaultValue(0.6m);

        builder.Property(x => x.AutoOptimization)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.FeedbackIncorporation)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.ExperimentalFeatures)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.RuleCacheTtlMinutes)
            .IsRequired()
            .HasDefaultValue(15);

        builder.Property(x => x.OptimizerWindowDays)
            .IsRequired()
            .HasDefaultValue(14);

        builder.Property(x => x.OrphanRuleArchiveDays)
            .IsRequired()
            .HasDefaultValue(90);

        builder.Property(x => x.DismissalTtlDays)
            .IsRequired()
            .HasDefaultValue(30);

        builder.Property(x => x.EffectivenessWeightsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedBy)
            .HasMaxLength(100);
    }
}
