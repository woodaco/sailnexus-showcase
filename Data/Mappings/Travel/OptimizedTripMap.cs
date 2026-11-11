using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Travel;

namespace SailNexus.Data.Mappings.Travel;

/// <summary>
/// Entity Framework mapping configuration for OptimizedTrip
/// </summary>
public class OptimizedTripMap : IEntityTypeConfiguration<OptimizedTrip>
{
    public void Configure(EntityTypeBuilder<OptimizedTrip> builder)
    {
        builder.ToTable("OptimizedTrips");

        builder.HasKey(t => t.Id);

        builder.Property(t => t.Id)
            .ValueGeneratedOnAdd();

        // User relationship - required
        builder.Property(t => t.UserId)
            .IsRequired();

        // Trip name - required
        builder.Property(t => t.Name)
            .HasMaxLength(100)
            .IsRequired();

        // Boat count
        builder.Property(t => t.BoatCount)
            .IsRequired();

        // Cost with precision
        builder.Property(t => t.TotalCost)
            .HasPrecision(18, 2)
            .IsRequired();

        // Distance
        builder.Property(t => t.TotalDistance)
            .IsRequired();

        // Time
        builder.Property(t => t.TotalTimeHours)
            .IsRequired();

        // Recommended method
        builder.Property(t => t.RecommendedMethod)
            .HasMaxLength(50)
            .HasDefaultValue("Driving");

        // Notes
        builder.Property(t => t.Notes)
            .HasMaxLength(2000)
            .IsUnicode();

        // JSON details - no max length for large JSON
        builder.Property(t => t.OptimizationDetailsJson)
            .IsUnicode();

        // Timestamps
        builder.Property(t => t.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(t => t.UserId)
            .HasDatabaseName("IX_OptimizedTrips_UserId");

        builder.HasIndex(t => t.CreatedAt)
            .HasDatabaseName("IX_OptimizedTrips_CreatedAt");

        builder.HasIndex(t => t.TripDate)
            .HasDatabaseName("IX_OptimizedTrips_TripDate");

        builder.HasIndex(t => new { t.UserId, t.CreatedAt })
            .HasDatabaseName("IX_OptimizedTrips_UserCreated");

        // Foreign Key Relationships - Reference User.Id from main database context
        builder.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
