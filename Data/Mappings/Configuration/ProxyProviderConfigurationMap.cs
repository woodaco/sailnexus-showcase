using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

/// <summary>
/// Entity configuration for ProxyProviderConfiguration.
/// Maps encrypted credential fields and ignores NotMapped properties.
/// </summary>
public class ProxyProviderConfigurationMap : IEntityTypeConfiguration<ProxyProviderConfiguration>
{
    public void Configure(EntityTypeBuilder<ProxyProviderConfiguration> builder)
    {
        builder.ToTable("ProxyProviderConfigurations");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.ProviderType)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("IPRoyal");

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.IsEnabled)
            .IsRequired()
            .HasDefaultValue(true);

        // Credentials Configuration Key (points to .env section)
        builder.Property(x => x.CredentialsConfigKey)
            .HasMaxLength(200);

        // Ignore NotMapped properties (runtime-loaded from config)
        builder.Ignore(x => x.Username);
        builder.Ignore(x => x.Password);
        builder.Ignore(x => x.ApiKey);

        // Endpoint Configuration
        builder.Property(x => x.ProxyHost)
            .HasMaxLength(500);

        builder.Property(x => x.ProxyPort)
            .IsRequired()
            .HasDefaultValue(32101);

        builder.Property(x => x.Protocol)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("http");

        // Proxy Settings
        builder.Property(x => x.Country)
            .HasMaxLength(10);

        builder.Property(x => x.City)
            .HasMaxLength(100);

        builder.Property(x => x.State)
            .HasMaxLength(100);

        builder.Property(x => x.SessionType)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("rotating");

        builder.Property(x => x.SessionDurationMinutes)
            .IsRequired()
            .HasDefaultValue(10);

        builder.Property(x => x.UseResidential)
            .IsRequired()
            .HasDefaultValue(true);

        builder.Property(x => x.UseDatacenter)
            .IsRequired()
            .HasDefaultValue(false);

        builder.Property(x => x.UseMobile)
            .IsRequired()
            .HasDefaultValue(false);

        // Rate Limiting
        builder.Property(x => x.MaxRequestsPerMinute)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(x => x.MaxConcurrentConnections)
            .IsRequired()
            .HasDefaultValue(10);

        builder.Property(x => x.ConnectionTimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(30);

        // Health & Metrics
        builder.Property(x => x.TotalRequests)
            .IsRequired()
            .HasDefaultValue(0L);

        builder.Property(x => x.SuccessfulRequests)
            .IsRequired()
            .HasDefaultValue(0L);

        builder.Property(x => x.FailedRequests)
            .IsRequired()
            .HasDefaultValue(0L);

        builder.Property(x => x.AverageResponseTimeMs)
            .IsRequired()
            .HasDefaultValue(0.0);

        builder.Property(x => x.LastErrorMessage)
            .HasMaxLength(1000);

        // Audit Fields
        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();

        // Index for quick lookup by provider type
        builder.HasIndex(x => x.ProviderType);

        // Index for enabled providers
        builder.HasIndex(x => x.IsEnabled);

        // Unique constraint on Name
        builder.HasIndex(x => x.Name)
            .IsUnique();
    }
}
