using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Ownership;

namespace SailNexus.Data.Mappings.Ownership;

public class OwnershipRecordMap : IEntityTypeConfiguration<OwnershipRecord>
{
    public void Configure(EntityTypeBuilder<OwnershipRecord> builder)
    {
        builder.ToTable("OwnershipRecords");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.OwnerName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.PurchaseDate).IsRequired();

        builder.Property(e => e.PurchasePrice)
            .HasPrecision(18, 2);

        builder.Property(e => e.SalePrice)
            .HasPrecision(18, 2);

        builder.Property(e => e.OwnershipType).HasMaxLength(100);

        builder.Property(e => e.Notes)
            .HasColumnType("nvarchar(max)");

        // Indexes
        builder.HasIndex(e => e.OwnerName)
            .HasDatabaseName("IX_OwnershipRecords_OwnerName");

        builder.HasIndex(e => e.PurchaseDate)
            .HasDatabaseName("IX_OwnershipRecords_PurchaseDate");

        builder.HasIndex(e => e.SaleDate)
            .HasDatabaseName("IX_OwnershipRecords_SaleDate");
    }
}
