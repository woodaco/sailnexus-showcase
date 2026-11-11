using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Ownership;

namespace SailNexus.Data.Mappings.Ownership;

public class OwnershipHistoryMap : IEntityTypeConfiguration<OwnershipHistory>
{
    public void Configure(EntityTypeBuilder<OwnershipHistory> builder)
    {
        builder.ToTable("OwnershipHistories");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.HasOne(e => e.Boat)
            .WithMany()
            .HasForeignKey(e => e.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(e => e.CurrentTitleStatus).IsRequired();

        builder.Property(e => e.LastUpdated).IsRequired();

        // Collection relationships
        builder.HasMany(e => e.Owners)
            .WithOne()
            .HasForeignKey("OwnershipHistoryId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.LienHistory)
            .WithOne()
            .HasForeignKey("OwnershipHistoryId")
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_OwnershipHistories_BoatId");

        builder.HasIndex(e => e.LastUpdated)
            .HasDatabaseName("IX_OwnershipHistories_LastUpdated");

        builder.HasIndex(e => e.CurrentTitleStatus)
            .HasDatabaseName("IX_OwnershipHistories_CurrentTitleStatus");
    }
}
