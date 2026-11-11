using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class HistoricalPortMap : IEntityTypeConfiguration<HistoricalPort>
{
    public void Configure(EntityTypeBuilder<HistoricalPort> builder)
    {
        builder.ToTable("Atlas_HistoricalPorts");

        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedOnAdd();

        builder.Property(h => h.Slug).IsRequired().HasMaxLength(128);
        builder.Property(h => h.Name).IsRequired().HasMaxLength(256);
        builder.Property(h => h.Summary).HasMaxLength(4000);
        builder.Property(h => h.CulturalArtworkUrl).HasMaxLength(1024);
        builder.Property(h => h.CulturalArtworkAttribution).HasMaxLength(512);
        builder.Property(h => h.Latitude).HasPrecision(9, 6);
        builder.Property(h => h.Longitude).HasPrecision(9, 6);
        builder.Property(h => h.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(h => h.LinkedCodexEntry)
            .WithMany()
            .HasForeignKey(h => h.LinkedCodexEntryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(h => h.Slug)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_HistoricalPorts_Slug");

        builder.HasIndex(h => new { h.EraStartYear, h.EraEndYear })
            .HasDatabaseName("IX_Atlas_HistoricalPorts_Era");
    }
}
