using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for LlmProvider entity
/// </summary>
public class LlmProviderMap : IEntityTypeConfiguration<LlmProvider>
{
    public void Configure(EntityTypeBuilder<LlmProvider> builder)
    {
        builder.ToTable("LlmProviders");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.ProviderType)
            .IsRequired()
            .HasDefaultValue(LlmProviderType.Local);

        // Optional string fields with max lengths
        builder.Property(x => x.BaseUrl)
            .HasMaxLength(500);

        builder.Property(x => x.ApiKeyConfigKey)
            .HasMaxLength(500);  // Configuration key path (e.g., "LlmProviders:OpenAI:ApiKey")

        builder.Property(x => x.DefaultModelId)
            .HasMaxLength(200);

        builder.Property(x => x.OrganizationId)
            .HasMaxLength(200);

        builder.Property(x => x.AzureDeploymentName)
            .HasMaxLength(200);

        builder.Property(x => x.AzureApiVersion)
            .HasMaxLength(50);

        builder.Property(x => x.Notes)
            .HasMaxLength(2000);

        // Boolean defaults
        builder.Property(x => x.IsEnabled)
            .HasDefaultValue(true);

        builder.Property(x => x.IsDefault)
            .HasDefaultValue(false);

        // Numeric defaults
        builder.Property(x => x.Priority)
            .HasDefaultValue(10);

        builder.Property(x => x.MaxRetries)
            .HasDefaultValue(3);

        builder.Property(x => x.TimeoutSeconds)
            .HasDefaultValue(120);

        // Decimal precision for cost tracking
        builder.Property(x => x.DefaultInputCostPer1k)
            .HasPrecision(18, 6);

        builder.Property(x => x.DefaultOutputCostPer1k)
            .HasPrecision(18, 6);

        // Timestamps
        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes
        builder.HasIndex(x => x.Name)
            .IsUnique()
            .HasDatabaseName("IX_LlmProviders_Name_Unique");

        builder.HasIndex(x => x.IsEnabled)
            .HasDatabaseName("IX_LlmProviders_IsEnabled");

        builder.HasIndex(x => x.IsDefault)
            .HasDatabaseName("IX_LlmProviders_IsDefault");

        builder.HasIndex(x => x.ProviderType)
            .HasDatabaseName("IX_LlmProviders_ProviderType");

        builder.HasIndex(x => new { x.IsEnabled, x.Priority })
            .HasDatabaseName("IX_LlmProviders_IsEnabled_Priority");

        // Relationships
        // One provider can have many servers (for Local provider type)
        builder.HasMany(x => x.Servers)
            .WithOne(s => s.Provider)
            .HasForeignKey(s => s.ProviderId)
            .OnDelete(DeleteBehavior.SetNull);

        // One provider can have many available models
        builder.HasMany(x => x.AvailableModels)
            .WithOne(m => m.Provider)
            .HasForeignKey(m => m.ProviderId)
            .OnDelete(DeleteBehavior.Cascade);

        // One provider can have many usage records
        builder.HasMany(x => x.UsageRecords)
            .WithOne(u => u.Provider)
            .HasForeignKey(u => u.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);  // Don't delete usage history
    }
}
