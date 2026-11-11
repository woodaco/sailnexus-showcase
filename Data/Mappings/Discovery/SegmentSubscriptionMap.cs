using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Discovery;

namespace SailNexus.Data.Mappings.Discovery;

public sealed class SegmentSubscriptionMap : IEntityTypeConfiguration<SegmentSubscription>
{
    public void Configure(EntityTypeBuilder<SegmentSubscription> builder)
    {
        builder.ToTable("SegmentSubscriptions");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.AspNetUserId).HasMaxLength(450).IsRequired();
        builder.Property(e => e.ClusterKey).HasMaxLength(80).IsRequired();
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.IsActive).HasDefaultValue(true);

        // One subscription per (user, cluster) — composite unique index gives
        // us idempotent "follow" + cheap lookup in the digest job.
        builder.HasIndex(e => new { e.AspNetUserId, e.ClusterKey })
            .IsUnique()
            .HasDatabaseName("IX_SegmentSubscriptions_User_Cluster");

        builder.HasIndex(e => e.AspNetUserId)
            .HasDatabaseName("IX_SegmentSubscriptions_User");

        builder.HasIndex(e => e.ClusterKey)
            .HasDatabaseName("IX_SegmentSubscriptions_Cluster");
    }
}
