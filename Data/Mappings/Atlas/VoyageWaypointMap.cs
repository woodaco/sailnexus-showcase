using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class VoyageWaypointMap : IEntityTypeConfiguration<VoyageWaypoint>
{
    public void Configure(EntityTypeBuilder<VoyageWaypoint> builder)
    {
        builder.ToTable("Atlas_VoyageWaypoints");

        builder.HasKey(w => w.Id);
        builder.Property(w => w.Id).ValueGeneratedOnAdd();

        builder.Property(w => w.Name).IsRequired().HasMaxLength(200);
        builder.Property(w => w.EventDescription).HasMaxLength(500);
        builder.Property(w => w.EventDate).HasMaxLength(50);
        builder.Property(w => w.Latitude).HasColumnType("float");
        builder.Property(w => w.Longitude).HasColumnType("float");

        builder.HasOne(w => w.FamousVoyage)
            .WithMany(v => v.Waypoints)
            .HasForeignKey(w => w.FamousVoyageId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(w => new { w.FamousVoyageId, w.SortOrder })
            .HasDatabaseName("IX_Atlas_VoyageWaypoints_Voyage_Order");
    }
}
