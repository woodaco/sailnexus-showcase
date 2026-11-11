using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.LocationIntelligence;

namespace SailNexus.Data.Mappings.LocationIntelligence;

/// <summary>
/// Entity Framework mapping configuration for TravelAnalysis
/// </summary>
public class TravelAnalysisMap : IEntityTypeConfiguration<TravelAnalysis>
{
    public void Configure(EntityTypeBuilder<TravelAnalysis> builder)
    {
        builder.ToTable("TravelAnalysis");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id)
            .ValueGeneratedOnAdd();

        // User and boat relationships - required
        builder.Property(t => t.UserId)
            .IsRequired();

        builder.Property(t => t.BoatListingId)
            .IsRequired();

        // Trip coordinates with high precision
        builder.Property(t => t.FromLatitude)
            .HasPrecision(10, 6)
            .IsRequired();

        builder.Property(t => t.FromLongitude)
            .HasPrecision(10, 6)
            .IsRequired();

        builder.Property(t => t.ToLatitude)
            .HasPrecision(10, 6)
            .IsRequired();

        builder.Property(t => t.ToLongitude)
            .HasPrecision(10, 6)
            .IsRequired();

        builder.Property(t => t.Distance)
            .HasPrecision(8, 2)
            .IsRequired();

        // Travel options - nullable for when not applicable
        builder.Property(t => t.DrivingCost)
            .HasPrecision(8, 2);

        builder.Property(t => t.DrivingTimeHours)
            .HasPrecision(6, 2);

        builder.Property(t => t.FlightCost)
            .HasPrecision(8, 2);

        builder.Property(t => t.FlightTimeHours)
            .HasPrecision(6, 2);

        builder.Property(t => t.NearestAirport)
            .HasMaxLength(10); // IATA code

        builder.Property(t => t.AirportDistance)
            .HasPrecision(8, 2);

        // Boat transport options
        builder.Property(t => t.OverlandTransportCost)
            .HasPrecision(10, 2);

        builder.Property(t => t.SeaTransportCost)
            .HasPrecision(10, 2);

        // Recommendations
        builder.Property(t => t.RecommendedTravelMethod)
            .HasMaxLength(20)
            .HasDefaultValue("Driving");

        builder.Property(t => t.RecommendedTotalCost)
            .HasPrecision(8, 2)
            .IsRequired();

        builder.Property(t => t.TravelNotes)
            .HasMaxLength(500)
            .IsUnicode();

        builder.Property(t => t.LogisticsAdvice)
            .HasMaxLength(500)
            .IsUnicode();

        // Analysis metadata with defaults
        builder.Property(t => t.AnalysisDate)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(t => t.ExpiresDate)
            .HasDefaultValueSql("DATEADD(day, 30, GETUTCDATE())");

        // Indexes for performance
        builder.HasIndex(t => t.UserId)
            .HasDatabaseName("IX_TravelAnalysis_UserId");

        builder.HasIndex(t => t.BoatListingId)
            .HasDatabaseName("IX_TravelAnalysis_BoatListingId");

        builder.HasIndex(t => new { t.UserId, t.BoatListingId })
            .HasDatabaseName("IX_TravelAnalysis_UserBoat");

        builder.HasIndex(t => t.AnalysisDate)
            .HasDatabaseName("IX_TravelAnalysis_AnalysisDate");

        builder.HasIndex(t => t.ExpiresDate)
            .HasDatabaseName("IX_TravelAnalysis_ExpiresDate");

        // Composite index for geographic queries
        builder.HasIndex(t => new { t.FromLatitude, t.FromLongitude, t.ToLatitude, t.ToLongitude })
            .HasDatabaseName("IX_TravelAnalysis_Coordinates");

        // Foreign Key Relationships - Reference User.Id from main database context
        builder.HasOne(t => t.User)
            .WithMany(u => u.TravelAnalyses)
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.BoatListing)
            .WithMany()
            .HasForeignKey(t => t.BoatListingId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
