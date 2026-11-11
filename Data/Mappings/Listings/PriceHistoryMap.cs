using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class PriceHistoryMap : IEntityTypeConfiguration<PriceHistory>
{
    public void Configure(EntityTypeBuilder<PriceHistory> builder)
    {
        // Table configuration
        builder.ToTable("PriceHistory");

        // Primary key
        builder.HasKey(ph => ph.Id);
        builder.Property(ph => ph.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(ph => ph.BoatListingId)
            .IsRequired();

        builder.Property(ph => ph.Price)
            .IsRequired()
            .HasPrecision(18, 2);

        builder.Property(ph => ph.RecordedDate)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Optional properties
        builder.Property(ph => ph.Notes)
            .HasMaxLength(500);

        // Ignore computed properties
        builder.Ignore(ph => ph.NewPrice);
        builder.Ignore(ph => ph.OldPrice);

        // Foreign key relationships
        builder.HasOne(ph => ph.BoatListing)
            .WithMany(bl => bl.PriceHistories)
            .HasForeignKey(ph => ph.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(ph => ph.BoatListingId)
            .HasDatabaseName("IX_PriceHistory_BoatListingId");

        builder.HasIndex(ph => ph.RecordedDate)
            .HasDatabaseName("IX_PriceHistory_RecordedDate");

        builder.HasIndex(ph => new { ph.BoatListingId, ph.RecordedDate })
            .HasDatabaseName("IX_PriceHistory_BoatListingId_RecordedDate")
            .IsDescending(false, true);

        builder.HasIndex(ph => ph.Price)
            .HasDatabaseName("IX_PriceHistory_Price");
    }
}
