using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ResilienceConfigurationMap : IEntityTypeConfiguration<ResilienceConfiguration>
{
    public void Configure(EntityTypeBuilder<ResilienceConfiguration> builder)
    {
        builder.ToTable("ResilienceConfigurations");

        builder.HasKey(x => x.Id);

        // General Retry Settings
        builder.Property(x => x.MaxRetries)
            .IsRequired()
            .HasDefaultValue(3);

        builder.Property(x => x.BaseDelaySeconds)
            .IsRequired()
            .HasDefaultValue(1);

        builder.Property(x => x.MaxDelaySeconds)
            .IsRequired()
            .HasDefaultValue(30);

        builder.Property(x => x.TimeoutSeconds)
            .IsRequired()
            .HasDefaultValue(30);

        // Circuit Breaker Settings
        builder.Property(x => x.CircuitBreakerFailureThreshold)
            .IsRequired()
            .HasDefaultValue(5);

        builder.Property(x => x.CircuitBreakerDurationSeconds)
            .IsRequired()
            .HasDefaultValue(60);

        builder.Property(x => x.EnableCircuitBreaker)
            .IsRequired()
            .HasDefaultValue(true);

        // Bulkhead Settings
        builder.Property(x => x.BulkheadMaxParallelization)
            .IsRequired()
            .HasDefaultValue(10);

        builder.Property(x => x.BulkheadMaxQueuingActions)
            .IsRequired()
            .HasDefaultValue(20);

        // Python Scraper Service Settings
        builder.Property(x => x.PythonScraperMaxRetries)
            .IsRequired()
            .HasDefaultValue(10);

        builder.Property(x => x.PythonScraperBaseDelay)
            .IsRequired()
            .HasDefaultValue(2);

        builder.Property(x => x.PythonScraperMaxDelay)
            .IsRequired()
            .HasDefaultValue(60);

        builder.Property(x => x.PythonScraperTimeout)
            .IsRequired()
            .HasDefaultValue(300);

        builder.Property(x => x.PythonScraperCBDuration)
            .IsRequired()
            .HasDefaultValue(120);

        // Audit Fields
        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.UpdatedAt)
            .IsRequired();
    }
}
