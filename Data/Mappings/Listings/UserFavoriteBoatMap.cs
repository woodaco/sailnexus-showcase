using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

/// <summary>
/// Entity configuration for UserFavoriteBoat - favorites of boat models (designs/specifications).
/// </summary>
public class UserFavoriteBoatMap : IEntityTypeConfiguration<UserFavoriteBoat>
{
    public void Configure(EntityTypeBuilder<UserFavoriteBoat> builder)
    {
        // Table configuration
        builder.ToTable("UserFavoriteBoats");

        // Primary key
        builder.HasKey(uf => uf.Id);
        builder.Property(uf => uf.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(uf => uf.UserId)
            .IsRequired()
            .HasColumnType("int"); // References User.Id in main database context

        builder.Property(uf => uf.BoatId)
            .IsRequired();

        builder.Property(uf => uf.CreatedDate)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Optional properties
        builder.Property(uf => uf.Notes)
            .HasMaxLength(500);

        // Foreign key relationships
        builder.HasOne(uf => uf.User)
            .WithMany(u => u.UserFavoriteBoats)
            .HasForeignKey(uf => uf.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(uf => uf.Boat)
            .WithMany(b => b.UserFavoriteBoats)
            .HasForeignKey(uf => uf.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(uf => uf.UserId)
            .HasDatabaseName("IX_UserFavoriteBoats_UserId");

        builder.HasIndex(uf => uf.BoatId)
            .HasDatabaseName("IX_UserFavoriteBoats_BoatId");

        // Unique constraint: user can only favorite a boat model once
        builder.HasIndex(uf => new { uf.UserId, uf.BoatId })
            .HasDatabaseName("IX_UserFavoriteBoats_UserId_BoatId")
            .IsUnique();

        builder.HasIndex(uf => uf.CreatedDate)
            .HasDatabaseName("IX_UserFavoriteBoats_CreatedDate");

        // Composite index for user's favorites ordered by date
        builder.HasIndex(uf => new { uf.UserId, uf.CreatedDate })
            .HasDatabaseName("IX_UserFavoriteBoats_UserId_CreatedDate");
    }
}
