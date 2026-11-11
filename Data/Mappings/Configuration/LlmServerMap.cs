using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Data.Encryption;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity Framework configuration for LlmServer entity
/// </summary>
public class LlmServerMap : IEntityTypeConfiguration<LlmServer>
{
    public void Configure(EntityTypeBuilder<LlmServer> builder)
    {
        builder.ToTable("LlmServers");
        builder.HasKey(x => x.Id);

        // Required fields
        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Url)
            .IsRequired()
            .HasMaxLength(500);

        // Optional string fields
        builder.Property(x => x.Tags)
            .HasMaxLength(500)
            .HasDefaultValue(string.Empty);

        builder.Property(x => x.LoadedModels)
            .HasMaxLength(2000)
            .HasDefaultValue(string.Empty);

        builder.Property(x => x.Notes)
            .HasMaxLength(2000)
            .HasDefaultValue(string.Empty);

        // Numeric defaults
        builder.Property(x => x.Priority)
            .HasDefaultValue(10);

        builder.Property(x => x.Weight)
            .HasDefaultValue(100);

        builder.Property(x => x.MaxConcurrentRequests)
            .HasDefaultValue(LlmDefaults.MaxConcurrentRequestsPerServer);

        builder.Property(x => x.IsEnabled)
            .HasDefaultValue(true);

        builder.Property(x => x.HealthStatus)
            .HasDefaultValue(LlmServerHealthStatus.Unknown);

        builder.Property(x => x.ServerType)
            .HasDefaultValue(LlmServerType.OpenAICompatible);

        // Precision for decimal fields
        builder.Property(x => x.LastResponseTimeMs)
            .HasPrecision(18, 2);

        builder.Property(x => x.LastCpuPercent)
            .HasPrecision(5, 2);

        builder.Property(x => x.LastMemoryPercent)
            .HasPrecision(5, 2);

        builder.Property(x => x.LastGpuMemoryPercent)
            .HasPrecision(5, 2);

        builder.Property(x => x.AverageResponseTimeMs)
            .HasPrecision(18, 2);

        // Timestamp defaults
        builder.Property(x => x.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes for efficient queries
        builder.HasIndex(x => x.IsEnabled)
            .HasDatabaseName("IX_LlmServers_IsEnabled");

        builder.HasIndex(x => x.HealthStatus)
            .HasDatabaseName("IX_LlmServers_HealthStatus");

        builder.HasIndex(x => new { x.IsEnabled, x.HealthStatus })
            .HasDatabaseName("IX_LlmServers_IsEnabled_HealthStatus");

        builder.HasIndex(x => x.Priority)
            .HasDatabaseName("IX_LlmServers_Priority");

        builder.HasIndex(x => x.Name)
            .IsUnique()
            .HasDatabaseName("IX_LlmServers_Name_Unique");

        // Per-model naming lives on LlmServerModelConfig.ModelName. The old
        // LlmServers.ModelTag column was dropped in the
        // MoveTuningFromServerToModelConfig migration.

        // Model whitelist/blacklist mode defaults
        builder.Property(x => x.UseModelWhitelist)
            .HasDefaultValue(false);

        builder.Property(x => x.UseModelBlacklist)
            .HasDefaultValue(false);

        // Provider FK index
        builder.HasIndex(x => x.ProviderId)
            .HasDatabaseName("IX_LlmServers_ProviderId");

        // API key encrypted at rest via Data Protection — same converter as
        // the DockerEngine TLS fields. nvarchar(max) is enough for the
        // base64-encoded ciphertext; the plaintext is a 32-byte random key.
        builder.Property(x => x.ApiKey).HasColumnType("nvarchar(max)");
        var encryptedConverter = FieldEncryption.GetConverterOrNull();
        if (encryptedConverter is not null)
        {
            builder.Property(x => x.ApiKey).HasConversion(encryptedConverter);
        }

        // Navigation property - one-to-many relationship with model configs
        builder.HasMany(x => x.ModelConfigs)
            .WithOne(m => m.Server)
            .HasForeignKey(m => m.ServerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Provider relationship - configured from LlmProviderMap (parent side)
        // This just ensures the FK is properly set up
    }
}
