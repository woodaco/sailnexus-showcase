using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Catalog;

namespace SailNexus.Data.Mappings.Catalog;

public class CatalogDomainEventMap : IEntityTypeConfiguration<CatalogDomainEvent>
{
    public void Configure(EntityTypeBuilder<CatalogDomainEvent> builder)
    {
        builder.ToTable("CatalogDomainEvents");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd()
            .HasColumnType("bigint");

        builder.Property(e => e.EventType)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.BoatListingId)
            .HasColumnType("int");

        builder.Property(e => e.SemanticClusterId)
            .HasColumnType("int");

        builder.Property(e => e.SegmentKey)
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");

        builder.Property(e => e.OccurredAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.PayloadJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasDefaultValue("{}");

        builder.Property(e => e.Status)
            .IsRequired()
            .HasConversion<byte>()
            .HasDefaultValue(CatalogDomainEventStatus.Pending);

        builder.Property(e => e.ProcessedAt)
            .HasColumnType("datetime2");

        builder.Property(e => e.AttemptCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(e => e.LastError)
            .HasMaxLength(1000)
            .HasColumnType("nvarchar(1000)");

        // ===== RELATIONSHIPS =====
        // No FK to BoatListings — events must survive listing deletion so the
        // inbox history (derived from these events via NotificationEvent rows)
        // remains intact. Referential integrity is a matcher concern, not a
        // schema concern.

        // ===== INDEXES =====

        // Matcher drain: pick up pending events oldest-first.
        builder.HasIndex(e => new { e.Status, e.OccurredAt })
            .HasFilter("[Status] = 0")
            .HasDatabaseName("IX_CatalogDomainEvents_Drain");

        // Per-listing timeline (useful for debugging + forensic queries).
        builder.HasIndex(e => new { e.BoatListingId, e.EventType, e.OccurredAt })
            .HasFilter("[BoatListingId] IS NOT NULL")
            .HasDatabaseName("IX_CatalogDomainEvents_Listing_Timeline")
            .IsDescending(false, false, true);
    }
}
