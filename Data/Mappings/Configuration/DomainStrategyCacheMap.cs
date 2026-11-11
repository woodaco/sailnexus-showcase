using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class DomainStrategyCacheMap : IEntityTypeConfiguration<DomainStrategyCache>
{
    public void Configure(EntityTypeBuilder<DomainStrategyCache> builder)
    {
        builder.ToTable("DomainStrategyCaches");

        builder.HasKey(e => e.Domain);
        builder.Property(e => e.Domain).HasMaxLength(255).IsRequired();

        builder.Property(e => e.NeedsFlareSolverr);
        builder.Property(e => e.UseProxy);
        builder.Property(e => e.LastProxyId);
        builder.Property(e => e.SuccessCount).HasDefaultValue(0);
        builder.Property(e => e.FailureCount).HasDefaultValue(0);
        builder.Property(e => e.LastSuccessAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");

        // FK to ProxyProviderConfiguration so rotation can cascade-clear
        // learnings. SetNull so deleting a provider doesn't nuke the row —
        // the learner re-probes on next use.
        builder.HasOne<ProxyProviderConfiguration>()
            .WithMany()
            .HasForeignKey(e => e.LastProxyId)
            .OnDelete(DeleteBehavior.SetNull);

        // Queries filter by UpdatedAt for 24h eviction
        builder.HasIndex(e => e.UpdatedAt)
            .HasDatabaseName("IX_DomainStrategyCaches_UpdatedAt");
    }
}
