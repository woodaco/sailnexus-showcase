using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Ownership;

namespace SailNexus.Data.Mappings.Ownership;

public class LienRecordMap : IEntityTypeConfiguration<LienRecord>
{
    public void Configure(EntityTypeBuilder<LienRecord> builder)
    {
        builder.ToTable("LienRecords");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.LienHolder)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.LienAmount)
            .HasPrecision(18, 2);

        builder.Property(e => e.LienDate).IsRequired();

        builder.Property(e => e.IsReleased).HasDefaultValue(false);

        builder.Property(e => e.Notes)
            .HasColumnType("nvarchar(max)");

        // Indexes
        builder.HasIndex(e => e.LienHolder)
            .HasDatabaseName("IX_LienRecords_LienHolder");

        builder.HasIndex(e => e.LienDate)
            .HasDatabaseName("IX_LienRecords_LienDate");

        builder.HasIndex(e => e.IsReleased)
            .HasDatabaseName("IX_LienRecords_IsReleased");

        builder.HasIndex(e => e.ReleaseDate)
            .HasDatabaseName("IX_LienRecords_ReleaseDate");
    }
}
