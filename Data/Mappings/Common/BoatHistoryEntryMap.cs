using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Common;

namespace SailNexus.Data.Mappings.Common;

public class BoatHistoryEntryMap : IEntityTypeConfiguration<BoatHistoryEntry>
{
    public void Configure(EntityTypeBuilder<BoatHistoryEntry> builder)
    {
        builder.ToTable("BoatHistoryEntries");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.HasOne(e => e.Boat)
            .WithMany()
            .HasForeignKey(e => e.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.EventDate).IsRequired();

        builder.Property(e => e.EventType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(e => e.Description)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.Source).HasMaxLength(200);
        builder.Property(e => e.Location).HasMaxLength(200);

        builder.Property(e => e.Cost)
            .HasPrecision(18, 2);

        builder.Property(e => e.Vendor).HasMaxLength(200);

        builder.Property(e => e.DocumentsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.IsVerified).HasDefaultValue(false);
        builder.Property(e => e.VerifiedBy).HasMaxLength(450);

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.CreatedBy).HasMaxLength(450);

        // Ignore computed property
        builder.Ignore(e => e.Documents);

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_BoatHistoryEntries_BoatId");

        builder.HasIndex(e => e.EventDate)
            .HasDatabaseName("IX_BoatHistoryEntries_EventDate");

        builder.HasIndex(e => e.EventType)
            .HasDatabaseName("IX_BoatHistoryEntries_EventType");

        builder.HasIndex(e => e.IsVerified)
            .HasDatabaseName("IX_BoatHistoryEntries_IsVerified");

        builder.HasIndex(e => new { e.BoatId, e.EventDate })
            .HasDatabaseName("IX_BoatHistoryEntries_BoatId_EventDate")
            .IsDescending(false, true);
    }
}
