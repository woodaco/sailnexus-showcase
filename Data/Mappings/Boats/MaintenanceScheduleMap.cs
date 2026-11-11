using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Boats;

namespace SailNexus.Data.Mappings.Boats;

public class MaintenanceScheduleMap : IEntityTypeConfiguration<MaintenanceSchedule>
{
    public void Configure(EntityTypeBuilder<MaintenanceSchedule> builder)
    {
        builder.ToTable("MaintenanceSchedules");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.Property(e => e.ItemName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.Category)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Description)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.EstimatedCost)
            .HasPrecision(18, 2);

        builder.Property(e => e.Priority)
            .HasMaxLength(100)
            .HasDefaultValue("Medium");

        builder.Property(e => e.IsActive).HasDefaultValue(true);
        builder.Property(e => e.IsOverdue).HasDefaultValue(false);

        builder.Property(e => e.NotesJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Ignore computed property
        builder.Ignore(e => e.Notes);

        // Relationships
        builder.HasOne(e => e.Boat)
            .WithMany()
            .HasForeignKey(e => e.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_MaintenanceSchedules_BoatId");

        builder.HasIndex(e => e.Category)
            .HasDatabaseName("IX_MaintenanceSchedules_Category");

        builder.HasIndex(e => e.NextDue)
            .HasDatabaseName("IX_MaintenanceSchedules_NextDue");

        builder.HasIndex(e => e.IsOverdue)
            .HasDatabaseName("IX_MaintenanceSchedules_IsOverdue")
            .HasFilter("[IsOverdue] = 1");

        builder.HasIndex(e => e.IsActive)
            .HasDatabaseName("IX_MaintenanceSchedules_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(e => new { e.BoatId, e.IsActive, e.NextDue })
            .HasDatabaseName("IX_MaintenanceSchedules_BoatId_Active_NextDue");
    }
}
