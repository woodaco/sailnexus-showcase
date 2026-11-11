using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class AdaptiveLearningInsightDismissalMap : IEntityTypeConfiguration<AdaptiveLearningInsightDismissal>
{
    public void Configure(EntityTypeBuilder<AdaptiveLearningInsightDismissal> builder)
    {
        builder.ToTable("AdaptiveLearningInsightDismissals");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.InsightId)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.Kind).HasConversion<int>().IsRequired();
        builder.Property(e => e.Action).HasConversion<int>().IsRequired();
        builder.Property(e => e.DismissalCategory).HasConversion<int>().IsRequired();

        builder.Property(e => e.DismissedByAspNetUserId)
            .IsRequired()
            .HasMaxLength(450);
        builder.Property(e => e.DismissedByEmail).HasMaxLength(256);

        builder.Property(e => e.DismissedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.Notes).HasMaxLength(1000);

        // Optional FK to a rule the action concerned. SetNull on delete so
        // hard-deleting a rule doesn't lose the historical dismissal trail.
        builder.HasOne(e => e.RelatedRule)
            .WithMany()
            .HasForeignKey(e => e.RelatedRuleId)
            .OnDelete(DeleteBehavior.SetNull)
            .IsRequired(false);

        // UNIQUE: same admin can't double-record the same (id, action).
        // Re-recording is an upsert in the repo.
        builder.HasIndex(e => new { e.DismissedByAspNetUserId, e.InsightId, e.Action })
            .IsUnique()
            .HasDatabaseName("UX_AdaptiveLearningInsightDismissals_User_Insight_Action");

        // Cleanup job scans by ExpiresAt — partial index keeps it cheap
        // since most production rows will have NULL ExpiresAt eventually.
        builder.HasIndex(e => e.ExpiresAt)
            .HasDatabaseName("IX_AdaptiveLearningInsightDismissals_ExpiresAt")
            .HasFilter("[ExpiresAt] IS NOT NULL");
    }
}
