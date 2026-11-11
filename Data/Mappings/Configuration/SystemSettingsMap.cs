using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class SystemSettingsMap : IEntityTypeConfiguration<SystemSettings>
{
    public void Configure(EntityTypeBuilder<SystemSettings> builder)
    {
        builder.ToTable("SystemSettings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ApplicationName)
            .IsRequired()
            .HasMaxLength(100)
            .HasDefaultValue("SailNexus");

        builder.Property(x => x.Environment)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("Development");

        builder.Property(x => x.Timezone)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("UTC");

        builder.Property(x => x.MaxConcurrentScrapers)
            .IsRequired()
            .HasDefaultValue(5);

        builder.Property(x => x.DefaultTimeout)
            .IsRequired()
            .HasDefaultValue(30);

        builder.Property(x => x.RetryAttempts)
            .IsRequired()
            .HasDefaultValue(3);

        // ValueGeneratedNever: the POCO carries CLR defaults for these
        // columns (EnableLogging=true, LoadBalancingStrategy=RoundRobin),
        // so EF can INSERT the value directly without issuing OUTPUT INSERTED
        // to read server-side defaults back. Without this, Microsoft.Data.SqlClient
        // on Linux fails to decode the OUTPUT-streamed values with
        // "Microsoft.SqlServer.Server assembly not found" — a known
        // cross-platform SqlClient issue. HasDefaultValue stays so manual SQL
        // inserts still get sensible defaults; EF just stops round-tripping them.
        builder.Property(x => x.EnableLogging)
            .IsRequired()
            .HasDefaultValue(true)
            .ValueGeneratedNever();

        builder.Property(x => x.LogLevel)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("Information")
            .ValueGeneratedNever();

        // Scheduling Configuration
        builder.Property(x => x.LoadBalancingStrategy)
            .IsRequired()
            .HasDefaultValue(Models.Scheduling.LoadBalancingStrategy.RoundRobin)
            .HasConversion<int>()
            .ValueGeneratedNever();

        builder.Property(x => x.MinDelayBetweenScrapersSeconds)
            .IsRequired()
            .HasDefaultValue(30)
            .ValueGeneratedNever();

        builder.Property(x => x.LastExecutedScraperId)
            .IsRequired(false);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();
    }
}
