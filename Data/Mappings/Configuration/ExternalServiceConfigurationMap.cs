using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ExternalServiceConfigurationMap : IEntityTypeConfiguration<ExternalServiceConfiguration>
{
    public void Configure(EntityTypeBuilder<ExternalServiceConfiguration> builder)
    {
        builder.ToTable("ExternalServiceConfigurations");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        // Geocoding Service
        builder.Property(e => e.NominatimBaseUrl)
            .HasMaxLength(500)
            .HasDefaultValue("https://nominatim.openstreetmap.org/");
        builder.Property(e => e.NominatimRequestIntervalMs).HasDefaultValue(1100);

        // IP Geolocation Service
        builder.Property(e => e.IpApiBaseUrl)
            .HasMaxLength(500)
            .HasDefaultValue("http://ip-api.com/");
        builder.Property(e => e.IpApiRequestIntervalMs).HasDefaultValue(1400);

        // Boat Data Sources
        builder.Property(e => e.SailboatDataUrl)
            .HasMaxLength(500)
            .HasDefaultValue("https://sailboatdata.com/");
        builder.Property(e => e.YachtSurveyUrl)
            .HasMaxLength(500)
            .HasDefaultValue("https://www.yachtsurvey.com/");
        builder.Property(e => e.BluewaterBoatsUrl)
            .HasMaxLength(500)
            .HasDefaultValue("https://bluewaterboats.org/");
        builder.Property(e => e.SailingMagazineUrl)
            .HasMaxLength(500)
            .HasDefaultValue("https://www.sailingmagazine.net/");

        // LLM Service
        builder.Property(e => e.LocalLlmFallbackUrl)
            .HasMaxLength(500)
            .HasDefaultValue(LlmDefaults.LocalLlmUrl);

        // Request Timeouts
        builder.Property(e => e.DefaultRequestTimeoutSeconds).HasDefaultValue(30);
        builder.Property(e => e.GeocodingTimeoutSeconds).HasDefaultValue(10);
        builder.Property(e => e.IpGeolocationTimeoutSeconds).HasDefaultValue(10);
        builder.Property(e => e.BoatDataScrapingTimeoutSeconds).HasDefaultValue(30);

        // Service Health
        builder.Property(e => e.HealthCheckTimeoutSeconds).HasDefaultValue(5);
        builder.Property(e => e.ServiceDiscoveryTimeoutSeconds).HasDefaultValue(15);
        builder.Property(e => e.ServiceReadinessPollSeconds).HasDefaultValue(5);
        builder.Property(e => e.DefaultServiceReadyTimeoutMinutes).HasDefaultValue(2);
        builder.Property(e => e.ServiceEndpointCacheMinutes).HasDefaultValue(5);
        builder.Property(e => e.ServiceStatusUnknownThresholdMinutes).HasDefaultValue(10);

        // Location Intelligence
        builder.Property(e => e.TravelMealCostDollars)
            .HasPrecision(8, 2)
            .HasDefaultValue(15m);
        builder.Property(e => e.HoursBetweenMeals).HasDefaultValue(4);
        builder.Property(e => e.MaxDrivingHoursPerDay).HasDefaultValue(8);
        builder.Property(e => e.DailyTripHoursWithStops).HasDefaultValue(10);
        builder.Property(e => e.HoursPerStop).HasDefaultValue(2);

        // Audit Fields
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
