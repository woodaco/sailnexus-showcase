using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class AdaptiveLearningRuleMap : IEntityTypeConfiguration<AdaptiveLearningRule>
{
    public void Configure(EntityTypeBuilder<AdaptiveLearningRule> builder)
    {
        builder.ToTable("AdaptiveLearningRules");
        builder.HasKey(e => e.Id);

        // Configure decimal properties with precision
        builder.Property(e => e.ConfidenceScore)
            .HasPrecision(5, 4);

        builder.Property(e => e.ImpactScore)
            .HasPrecision(5, 4);

        builder.Property(e => e.Priority)
            .HasDefaultValue(0);

        // Configure string properties with max lengths
        builder.Property(e => e.RuleName)
            .HasMaxLength(200)
            .IsRequired();

        builder.Property(e => e.RuleType)
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.RuleCategory)
            .HasMaxLength(50);

        builder.Property(e => e.RuleDescription)
            .HasMaxLength(1000);

        builder.Property(e => e.ConditionsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ActionsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.MetadataJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.Domain)
            .HasMaxLength(255);

        builder.Property(e => e.FieldName)
            .HasMaxLength(100);

        builder.Property(e => e.RuleVersion)
            .HasDefaultValue(1);

        builder.Property(e => e.DeactivationReason)
            .HasMaxLength(500);

        builder.Property(e => e.DeactivationCategory)
            .HasConversion<int>();

        builder.Property(e => e.PerformanceScore)
            .HasPrecision(5, 4);

        // Configure boolean properties with defaults
        builder.Property(e => e.IsActive)
            .HasDefaultValue(true);

        // Configure datetime defaults
        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Configure relationships with controlled cascade behavior
        builder.HasOne(e => e.AdaptiveLearningResult)
            .WithMany(r => r.LearningRules)
            .HasForeignKey(e => e.AdaptiveLearningResultId)
            .OnDelete(DeleteBehavior.Cascade); // Safe because parent learning result

        builder.HasOne(e => e.ScraperConfiguration)
            .WithMany()
            .HasForeignKey(e => e.ScraperId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(e => e.AdaptiveLearningResultId)
            .HasDatabaseName("IX_AdaptiveLearningRules_AdaptiveLearningResultId");

        builder.HasIndex(e => e.RuleType)
            .HasDatabaseName("IX_AdaptiveLearningRules_RuleType");

        builder.HasIndex(e => e.IsActive)
            .HasDatabaseName("IX_AdaptiveLearningRules_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(e => e.Priority)
            .HasDatabaseName("IX_AdaptiveLearningRules_Priority");

        builder.HasIndex(e => e.ConfidenceScore)
            .HasDatabaseName("IX_AdaptiveLearningRules_ConfidenceScore");

        builder.HasIndex(e => e.ImpactScore)
            .HasDatabaseName("IX_AdaptiveLearningRules_ImpactScore");

        builder.HasIndex(e => new { e.ScraperId, e.Domain, e.FieldName, e.IsActive })
            .HasDatabaseName("IX_AdaptiveLearningRules_Scraper_Domain_Field_Active");

        // Composite index for rule evaluation
        builder.HasIndex(e => new { e.IsActive, e.Priority, e.ConfidenceScore })
            .HasDatabaseName("IX_AdaptiveLearningRules_Active_Priority_Confidence")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(e => new { e.RuleId, e.RuleVersion })
            .IsUnique()
            .HasDatabaseName("UX_AdaptiveLearningRules_RuleId_Version")
            .HasFilter("[RuleId] <> ''");
    }
}
