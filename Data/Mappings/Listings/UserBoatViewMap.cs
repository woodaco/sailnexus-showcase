using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

/// <summary>
/// Entity configuration for UserBoatView - tracks user views of boat listings
/// for the Recently Viewed dashboard feature.
/// </summary>
public class UserBoatViewMap : IEntityTypeConfiguration<UserBoatView>
{
    public void Configure(EntityTypeBuilder<UserBoatView> builder)
    {
        // Table configuration
        builder.ToTable("UserBoatViews");

        // Primary key
        builder.HasKey(ubv => ubv.Id);
        builder.Property(ubv => ubv.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(ubv => ubv.UserId)
            .IsRequired()
            .HasColumnType("int");

        builder.Property(ubv => ubv.BoatListingId)
            .IsRequired();

        builder.Property(ubv => ubv.ViewedAt)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Foreign key relationships
        builder.HasOne(ubv => ubv.User)
            .WithMany(u => u.UserBoatViews)
            .HasForeignKey(ubv => ubv.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ubv => ubv.BoatListing)
            .WithMany(bl => bl.UserBoatViews)
            .HasForeignKey(ubv => ubv.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(ubv => ubv.UserId)
            .HasDatabaseName("IX_UserBoatViews_UserId");

        builder.HasIndex(ubv => ubv.BoatListingId)
            .HasDatabaseName("IX_UserBoatViews_BoatListingId");

        // Composite index for efficient "recently viewed by user" queries (sorted by date desc)
        builder.HasIndex(ubv => new { ubv.UserId, ubv.ViewedAt })
            .HasDatabaseName("IX_UserBoatViews_UserId_ViewedAt");

        builder.HasIndex(ubv => ubv.ViewedAt)
            .HasDatabaseName("IX_UserBoatViews_ViewedAt");
    }
}
