using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class SystemSettingsHistoryMap : IEntityTypeConfiguration<SystemSettingsHistory>
{
    public void Configure(EntityTypeBuilder<SystemSettingsHistory> builder)
    {
        builder.ToTable("SystemSettingsHistory");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Version)
            .IsRequired();

        builder.Property(x => x.ChangedByUserId)
            .HasMaxLength(450);

        builder.Property(x => x.ChangedByUserName)
            .HasMaxLength(256);

        builder.Property(x => x.ChangeType)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("Updated");

        builder.Property(x => x.ChangeDescription)
            .HasMaxLength(500);

        builder.Property(x => x.SettingsSnapshot)
            .IsRequired();

        builder.Property(x => x.ChangesDiff);

        builder.Property(x => x.IpAddress)
            .HasMaxLength(45);

        builder.Property(x => x.UserAgent)
            .HasMaxLength(500);

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.IsStable)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.Notes)
            .HasMaxLength(1000);

        // Snapshot fields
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

        builder.Property(x => x.EnableLogging)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.LogLevel)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("Information");

        builder.Property(x => x.LoadBalancingStrategy)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("RoundRobin");

        builder.Property(x => x.MinDelayBetweenScrapersSeconds)
            .IsRequired()
            .HasDefaultValue(30);

        // Indexes for efficient querying
        builder.HasIndex(x => x.Version);
        builder.HasIndex(x => x.CreatedAt);
        builder.HasIndex(x => x.ChangedByUserId);
        builder.HasIndex(x => x.ChangeType);
        builder.HasIndex(x => x.IsStable);
    }
}
