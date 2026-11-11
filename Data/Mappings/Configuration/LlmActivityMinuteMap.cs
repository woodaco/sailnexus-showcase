using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// EF configuration for <see cref="LlmActivityMinute"/> — composite PK on
/// (MinuteUtc, ServerId), descending index on MinuteUtc for time-series scans.
/// </summary>
public class LlmActivityMinuteMap : IEntityTypeConfiguration<LlmActivityMinute>
{
    public void Configure(EntityTypeBuilder<LlmActivityMinute> builder)
    {
        builder.ToTable("LlmActivityMinutes");

        builder.HasKey(x => new { x.MinuteUtc, x.ServerId });

        builder.Property(x => x.MinuteUtc)
            .IsRequired();

        builder.Property(x => x.ServerId)
            .IsRequired();

        builder.Property(x => x.AvgGenerationMs)
            .HasColumnType("float");

        builder.Property(x => x.AvgQueueWaitMs)
            .HasColumnType("float");

        builder.Property(x => x.MaxCpuPct)
            .HasColumnType("float");

        builder.Property(x => x.MaxGpuPct)
            .HasColumnType("float");

        builder.HasOne(x => x.Server)
            .WithMany()
            .HasForeignKey(x => x.ServerId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.MinuteUtc)
            .IsDescending()
            .HasDatabaseName("IX_LlmActivityMinutes_MinuteUtc_Desc");
    }
}
