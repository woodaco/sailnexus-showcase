using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for LlmServerModelConfig entity
/// </summary>
public class LlmServerModelConfigMap : IEntityTypeConfiguration<LlmServerModelConfig>
{
    public void Configure(EntityTypeBuilder<LlmServerModelConfig> builder)
    {
        builder.ToTable("LlmServerModelConfigs");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.ModelName)
            .IsRequired()
            .HasMaxLength(200);

        // Enum configuration
        builder.Property(x => x.ModelType)
            .HasDefaultValue(LlmModelType.Unknown);

        builder.Property(x => x.ListMode)
            .HasDefaultValue(LlmModelListMode.None);

        // Boolean defaults
        builder.Property(x => x.IsEnabled)
            .HasDefaultValue(true);

        // Numeric defaults
        builder.Property(x => x.Priority)
            .HasDefaultValue(10);

        // Optional string fields
        builder.Property(x => x.Notes)
            .HasMaxLength(2000);

        // Timestamp defaults
        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Relationship configured in LlmServerMap

        // Indexes for efficient queries
        builder.HasIndex(x => x.ServerId)
            .HasDatabaseName("IX_LlmServerModelConfigs_ServerId");

        builder.HasIndex(x => x.ModelName)
            .HasDatabaseName("IX_LlmServerModelConfigs_ModelName");

        builder.HasIndex(x => x.ModelType)
            .HasDatabaseName("IX_LlmServerModelConfigs_ModelType");

        builder.HasIndex(x => x.ListMode)
            .HasDatabaseName("IX_LlmServerModelConfigs_ListMode");

        builder.HasIndex(x => new { x.ServerId, x.ModelName })
            .IsUnique()
            .HasDatabaseName("IX_LlmServerModelConfigs_Server_Model_Unique");

        builder.HasIndex(x => new { x.ServerId, x.ModelType, x.IsEnabled })
            .HasDatabaseName("IX_LlmServerModelConfigs_Server_Type_Enabled");
    }
}
