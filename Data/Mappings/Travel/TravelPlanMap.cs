using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Travel;

namespace SailNexus.Data.Mappings.Travel;

public class TravelPlanMap : IEntityTypeConfiguration<TravelPlan>
{
    public void Configure(EntityTypeBuilder<TravelPlan> builder)
    {
        builder.ToTable("TravelPlans");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.UserId).IsRequired();
        builder.Property(e => e.BoatListingId).IsRequired(false);

        builder.Property(e => e.BoatTitle).HasMaxLength(200);

        builder.Property(e => e.TravelMethod)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("Driving");

        builder.Property(e => e.EstimatedCost)
            .HasPrecision(18, 2);

        builder.Property(e => e.Travelers).HasDefaultValue(1);

        builder.Property(e => e.TravelDate).IsRequired();

        builder.Property(e => e.Notes).HasMaxLength(1000);

        builder.Property(e => e.DrivingDetailsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.FlightDetailsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Relationships
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_TravelPlans_UserId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_TravelPlans_BoatListingId");

        builder.HasIndex(e => e.TravelDate)
            .HasDatabaseName("IX_TravelPlans_TravelDate");

        builder.HasIndex(e => new { e.UserId, e.TravelDate })
            .HasDatabaseName("IX_TravelPlans_UserId_TravelDate");
    }
}
