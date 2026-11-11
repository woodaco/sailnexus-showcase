using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Boats;

namespace SailNexus.Data.Mappings.Boats;

public class MaintenanceRecordMap : IEntityTypeConfiguration<MaintenanceRecord>
{
    public void Configure(EntityTypeBuilder<MaintenanceRecord> builder)
    {
        builder.ToTable("MaintenanceRecords");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.Property(e => e.MaintenanceDate).IsRequired();

        builder.Property(e => e.MaintenanceType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(e => e.Description)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ServiceProvider).HasMaxLength(200);

        builder.Property(e => e.Cost)
            .HasPrecision(18, 2);

        builder.Property(e => e.PartsUsedJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.WarrantyInfo)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.DocumentsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.IsScheduledMaintenance).HasDefaultValue(false);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.CreatedBy).HasMaxLength(450);

        // Ignore computed properties
        builder.Ignore(e => e.PartsUsed);
        builder.Ignore(e => e.Documents);

        // Relationships
        builder.HasOne(e => e.Boat)
            .WithMany()
            .HasForeignKey(e => e.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_MaintenanceRecords_BoatId");

        builder.HasIndex(e => e.MaintenanceDate)
            .HasDatabaseName("IX_MaintenanceRecords_MaintenanceDate");

        builder.HasIndex(e => e.MaintenanceType)
            .HasDatabaseName("IX_MaintenanceRecords_MaintenanceType");

        builder.HasIndex(e => e.NextServiceDue)
            .HasDatabaseName("IX_MaintenanceRecords_NextServiceDue");

        builder.HasIndex(e => new { e.BoatId, e.MaintenanceDate })
            .HasDatabaseName("IX_MaintenanceRecords_BoatId_MaintenanceDate");
    }
}
