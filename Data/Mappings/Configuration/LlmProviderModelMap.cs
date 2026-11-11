using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for LlmProviderModel entity
/// </summary>
public class LlmProviderModelMap : IEntityTypeConfiguration<LlmProviderModel>
{
    public void Configure(EntityTypeBuilder<LlmProviderModel> builder)
    {
        builder.ToTable("LlmProviderModels");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.ProviderId)
            .IsRequired();

        builder.Property(x => x.ModelId)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.DisplayName)
            .IsRequired()
            .HasMaxLength(200);

        // Enum stored as int - sentinel ensures DB default is only used for None (CLR default)
        builder.Property(x => x.Capabilities)
            .IsRequired()
            .HasDefaultValue(LlmModelCapability.Text)
            .HasSentinel(LlmModelCapability.None);

        // Optional string fields
        builder.Property(x => x.Notes)
            .HasMaxLength(2000);

        // Boolean defaults
        builder.Property(x => x.IsEnabled)
            .HasDefaultValue(true);

        builder.Property(x => x.IsDefaultText)
            .HasDefaultValue(false);

        builder.Property(x => x.IsDefaultVision)
            .HasDefaultValue(false);

        builder.Property(x => x.IsDefaultEmbedding)
            .HasDefaultValue(false);

        builder.Property(x => x.Priority)
            .HasDefaultValue(10);

        // Decimal precision for cost tracking
        builder.Property(x => x.InputCostPer1k)
            .HasPrecision(18, 6);

        builder.Property(x => x.OutputCostPer1k)
            .HasPrecision(18, 6);

        // Timestamps
        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes
        builder.HasIndex(x => new { x.ProviderId, x.ModelId })
            .IsUnique()
            .HasDatabaseName("IX_LlmProviderModels_ProviderId_ModelId_Unique");

        builder.HasIndex(x => x.IsEnabled)
            .HasDatabaseName("IX_LlmProviderModels_IsEnabled");

        builder.HasIndex(x => x.IsDefaultText)
            .HasDatabaseName("IX_LlmProviderModels_IsDefaultText");

        builder.HasIndex(x => x.IsDefaultVision)
            .HasDatabaseName("IX_LlmProviderModels_IsDefaultVision");

        builder.HasIndex(x => x.IsDefaultEmbedding)
            .HasDatabaseName("IX_LlmProviderModels_IsDefaultEmbedding");

        builder.HasIndex(x => x.Capabilities)
            .HasDatabaseName("IX_LlmProviderModels_Capabilities");

        // Relationship configured in LlmProviderMap (parent side)
    }
}
