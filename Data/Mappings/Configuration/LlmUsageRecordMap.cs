using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for LlmUsageRecord entity
/// </summary>
public class LlmUsageRecordMap : IEntityTypeConfiguration<LlmUsageRecord>
{
    public void Configure(EntityTypeBuilder<LlmUsageRecord> builder)
    {
        builder.ToTable("LlmUsageRecords");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.ProviderId)
            .IsRequired();

        builder.Property(x => x.ModelId)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.OperationType)
            .IsRequired()
            .HasMaxLength(100);

        // Token counts
        builder.Property(x => x.PromptTokens)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.CompletionTokens)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.TotalTokens)
            .IsRequired()
            .HasDefaultValue(0);

        // Cost tracking with precision for small amounts
        builder.Property(x => x.InputCost)
            .IsRequired()
            .HasPrecision(18, 8)
            .HasDefaultValue(0m);

        builder.Property(x => x.OutputCost)
            .IsRequired()
            .HasPrecision(18, 8)
            .HasDefaultValue(0m);

        builder.Property(x => x.TotalCost)
            .IsRequired()
            .HasPrecision(18, 8)
            .HasDefaultValue(0m);

        // Historical cost rates
        builder.Property(x => x.InputCostPer1kAtTime)
            .HasPrecision(18, 6);

        builder.Property(x => x.OutputCostPer1kAtTime)
            .HasPrecision(18, 6);

        // Optional string fields
        builder.Property(x => x.RequestId)
            .HasMaxLength(100);

        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(2000);

        // Boolean defaults
        builder.Property(x => x.Success)
            .HasDefaultValue(true);

        // Duration
        builder.Property(x => x.DurationMs)
            .HasDefaultValue(0L);

        // Timestamp
        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes for reporting and analytics
        builder.HasIndex(x => x.CreatedAt)
            .HasDatabaseName("IX_LlmUsageRecords_CreatedAt");

        builder.HasIndex(x => x.ProviderId)
            .HasDatabaseName("IX_LlmUsageRecords_ProviderId");

        builder.HasIndex(x => x.ModelId)
            .HasDatabaseName("IX_LlmUsageRecords_ModelId");

        builder.HasIndex(x => x.UserId)
            .HasDatabaseName("IX_LlmUsageRecords_UserId");

        builder.HasIndex(x => x.OperationType)
            .HasDatabaseName("IX_LlmUsageRecords_OperationType");

        builder.HasIndex(x => x.RequestId)
            .HasDatabaseName("IX_LlmUsageRecords_RequestId");

        builder.HasIndex(x => x.Success)
            .HasDatabaseName("IX_LlmUsageRecords_Success");

        // Composite indexes for common queries
        builder.HasIndex(x => new { x.ProviderId, x.CreatedAt })
            .HasDatabaseName("IX_LlmUsageRecords_ProviderId_CreatedAt");

        builder.HasIndex(x => new { x.UserId, x.CreatedAt })
            .HasDatabaseName("IX_LlmUsageRecords_UserId_CreatedAt");

        builder.HasIndex(x => new { x.ModelId, x.CreatedAt })
            .HasDatabaseName("IX_LlmUsageRecords_ModelId_CreatedAt");

        // User relationship (optional)
        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Provider relationship configured in LlmProviderMap (parent side)
    }
}
