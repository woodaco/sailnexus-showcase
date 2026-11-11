using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.LocationIntelligence;

namespace SailNexus.Data.Mappings.LocationIntelligence;

/// <summary>
/// Entity Framework mapping configuration for GeographicMarketIntelligence
/// </summary>
public class GeographicMarketIntelligenceMap : IEntityTypeConfiguration<GeographicMarketIntelligence>
{
    public void Configure(EntityTypeBuilder<GeographicMarketIntelligence> builder)
    {
        builder.ToTable("GeographicMarketIntelligence");

        builder.HasKey(g => g.Id);

        builder.Property(g => g.Id)
            .ValueGeneratedOnAdd();

        // Geographic Context
        builder.Property(g => g.City)
            .HasMaxLength(100)
            .IsUnicode();

        builder.Property(g => g.State)
            .HasMaxLength(50)
            .IsUnicode();

        builder.Property(g => g.Country)
            .HasMaxLength(50)
            .IsUnicode();

        // Demand Analytics with proper precision
        builder.Property(g => g.UserDemandScore)
            .HasPrecision(5, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.InventoryTurnover)
            .HasPrecision(8, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.SeasonalDemandVariance)
            .HasPrecision(5, 2)
            .HasDefaultValue(0);

        // Market Performance
        builder.Property(g => g.AverageDaysOnMarket)
            .HasPrecision(6, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.PriceAppreciationRate)
            .HasPrecision(5, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.NegotiationStrength)
            .HasPrecision(5, 2)
            .HasDefaultValue(50); // Neutral starting point

        // Travel & Logistics
        builder.Property(g => g.AverageTransportCost)
            .HasPrecision(8, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.FlightAccessibility)
            .HasPrecision(5, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.LogisticsNotes)
            .HasMaxLength(500)
            .IsUnicode();

        // Risk Factors
        builder.Property(g => g.WeatherRiskScore)
            .HasPrecision(5, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.EconomicStability)
            .HasPrecision(5, 2)
            .HasDefaultValue(50); // Neutral starting point

        builder.Property(g => g.InsuranceConsiderations)
            .HasMaxLength(500)
            .IsUnicode();

        // Market Intelligence Metrics
        builder.Property(g => g.MedianPrice)
            .HasPrecision(10, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.AveragePrice)
            .HasPrecision(10, 2)
            .HasDefaultValue(0);

        builder.Property(g => g.MarketVelocity)
            .HasPrecision(5, 2)
            .HasDefaultValue(0);

        // Timestamps
        builder.Property(g => g.AnalysisDate)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(g => g.NextUpdateDue)
            .HasDefaultValueSql("DATEADD(day, 7, GETUTCDATE())");

        builder.Property(g => g.CreatedDate)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(g => new { g.City, g.State })
            .HasDatabaseName("IX_GeographicMarketIntelligence_Location");

        builder.HasIndex(g => g.MarinaId)
            .HasDatabaseName("IX_GeographicMarketIntelligence_Marina");

        builder.HasIndex(g => g.GeographicRegionId)
            .HasDatabaseName("IX_GeographicMarketIntelligence_Region");

        builder.HasIndex(g => g.AnalysisDate)
            .HasDatabaseName("IX_GeographicMarketIntelligence_AnalysisDate");

        // Foreign Key Relationships with controlled cascade behavior
        builder.HasOne(g => g.Marina)
            .WithMany()
            .HasForeignKey(g => g.MarinaId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(g => g.GeographicRegion)
            .WithMany()
            .HasForeignKey(g => g.GeographicRegionId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
