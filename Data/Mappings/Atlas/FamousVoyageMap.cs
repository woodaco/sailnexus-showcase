using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class FamousVoyageMap : IEntityTypeConfiguration<FamousVoyage>
{
    public void Configure(EntityTypeBuilder<FamousVoyage> builder)
    {
        builder.ToTable("Atlas_FamousVoyages");

        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedOnAdd();

        builder.Property(v => v.Slug).IsRequired().HasMaxLength(128);
        builder.Property(v => v.Title).IsRequired().HasMaxLength(256);
        builder.Property(v => v.PersonName).HasMaxLength(128);
        builder.Property(v => v.VesselName).HasMaxLength(128);
        builder.Property(v => v.Summary).HasMaxLength(4000);
        // TrackGeoJson is nvarchar(max) — polylines can be large.
        builder.Property(v => v.VesselType).HasMaxLength(100);
        builder.Property(v => v.VesselDescription).HasMaxLength(500);
        builder.Property(v => v.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(v => v.LinkedCodexEntry)
            .WithMany()
            .HasForeignKey(v => v.LinkedCodexEntryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(v => v.Slug)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_FamousVoyages_Slug");

        builder.HasIndex(v => new { v.StartYear, v.EndYear })
            .HasDatabaseName("IX_Atlas_FamousVoyages_Years");
    }
}
