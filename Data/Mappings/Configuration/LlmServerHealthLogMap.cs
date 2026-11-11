using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for LlmServerHealthLog entity
/// </summary>
public class LlmServerHealthLogMap : IEntityTypeConfiguration<LlmServerHealthLog>
{
    public void Configure(EntityTypeBuilder<LlmServerHealthLog> builder)
    {
        builder.ToTable("LlmServerHealthLogs");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.ServerId)
            .IsRequired();

        builder.Property(x => x.Timestamp)
            .IsRequired();

        builder.Property(x => x.HealthStatus)
            .IsRequired()
            .HasDefaultValue(LlmServerHealthStatus.Unknown);

        // Use float column type for double properties (SQL Server float = C# double)
        builder.Property(x => x.CpuPercent)
            .HasColumnType("float");

        builder.Property(x => x.MemoryPercent)
            .HasColumnType("float");

        builder.Property(x => x.GpuMemoryPercent)
            .HasColumnType("float");

        builder.Property(x => x.LoadScore)
            .HasColumnType("float");

        builder.Property(x => x.ResponseTimeMs)
            .HasColumnType("float");

        builder.Property(x => x.SuccessRate)
            .HasColumnType("float");

        // JSON field for loaded models
        builder.Property(x => x.LoadedModels)
            .HasColumnType("nvarchar(max)");

        // Foreign key relationship
        builder.HasOne(x => x.Server)
            .WithMany()
            .HasForeignKey(x => x.ServerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for efficient queries
        builder.HasIndex(x => x.Timestamp)
            .HasDatabaseName("IX_LlmServerHealthLogs_Timestamp");

        builder.HasIndex(x => new { x.ServerId, x.Timestamp })
            .HasDatabaseName("IX_LlmServerHealthLogs_ServerId_Timestamp");

        builder.HasIndex(x => new { x.HealthStatus, x.Timestamp })
            .HasDatabaseName("IX_LlmServerHealthLogs_HealthStatus_Timestamp");
    }
}
