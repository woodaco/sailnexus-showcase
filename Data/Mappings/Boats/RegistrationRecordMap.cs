using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Boats;

namespace SailNexus.Data.Mappings.Boats;

public class RegistrationRecordMap : IEntityTypeConfiguration<RegistrationRecord>
{
    public void Configure(EntityTypeBuilder<RegistrationRecord> builder)
    {
        builder.ToTable("RegistrationRecords");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.Property(e => e.RegistrationNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.RegistrationState)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.RegistrationType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.RegistrationDate).IsRequired();
        builder.Property(e => e.ExpirationDate).IsRequired();

        builder.Property(e => e.RegistrationFee)
            .HasPrecision(18, 2);

        builder.Property(e => e.IsActive).HasDefaultValue(true);

        builder.Property(e => e.DocumentPath)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Relationships
        builder.HasOne(e => e.Boat)
            .WithMany()
            .HasForeignKey(e => e.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_RegistrationRecords_BoatId");

        builder.HasIndex(e => e.RegistrationNumber)
            .HasDatabaseName("IX_RegistrationRecords_RegistrationNumber");

        builder.HasIndex(e => e.ExpirationDate)
            .HasDatabaseName("IX_RegistrationRecords_ExpirationDate");

        builder.HasIndex(e => e.IsActive)
            .HasDatabaseName("IX_RegistrationRecords_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(e => new { e.BoatId, e.IsActive })
            .HasDatabaseName("IX_RegistrationRecords_BoatId_IsActive");
    }
}
