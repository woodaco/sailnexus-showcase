using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class AdaptiveLearningRuleApplicationMap : IEntityTypeConfiguration<AdaptiveLearningRuleApplication>
{
    public void Configure(EntityTypeBuilder<AdaptiveLearningRuleApplication> builder)
    {
        builder.ToTable("AdaptiveLearningRuleApplications");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.AppliedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.Outcome)
            .HasConversion<int>()
            .IsRequired();

        builder.Property(e => e.ExtractedFieldName)
            .HasMaxLength(100);

        builder.Property(e => e.Domain)
            .HasMaxLength(255);

        builder.Property(e => e.BeforeValue)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.AfterValue)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ContextJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.FailureReason)
            .HasMaxLength(500);

        builder.HasOne(e => e.Rule)
            .WithMany(r => r.Applications)
            .HasForeignKey(e => e.RuleId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.ScraperRun)
            .WithMany()
            .HasForeignKey(e => e.ScraperRunId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => new { e.RuleId, e.AppliedAt })
            .HasDatabaseName("IX_AdaptiveLearningRuleApplications_Rule_AppliedAt");

        builder.HasIndex(e => new { e.Domain, e.ExtractedFieldName, e.AppliedAt })
            .HasDatabaseName("IX_AdaptiveLearningRuleApplications_Domain_Field_AppliedAt");

        builder.HasIndex(e => new { e.Outcome, e.AppliedAt })
            .HasDatabaseName("IX_AdaptiveLearningRuleApplications_Outcome_AppliedAt");

        builder.HasIndex(e => e.ScraperRunId)
            .HasDatabaseName("IX_AdaptiveLearningRuleApplications_ScraperRunId");
    }
}
