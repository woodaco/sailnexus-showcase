using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class UserFavoriteMap : IEntityTypeConfiguration<UserFavorite>
{
    public void Configure(EntityTypeBuilder<UserFavorite> builder)
    {
        // Table configuration
        builder.ToTable("UserFavorites");

        // Primary key
        builder.HasKey(uf => uf.Id);
        builder.Property(uf => uf.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(uf => uf.UserId)
            .IsRequired()
            .HasColumnType("int"); // References User.Id in main database context

        builder.Property(uf => uf.BoatListingId)
            .IsRequired();

        builder.Property(uf => uf.CreatedDate)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Optional properties
        builder.Property(uf => uf.Notes)
            .HasMaxLength(500);

        // Foreign key relationships
        builder.HasOne(uf => uf.User)
            .WithMany(u => u.UserFavorites)
            .HasForeignKey(uf => uf.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(uf => uf.BoatListing)
            .WithMany(bl => bl.UserFavorites)
            .HasForeignKey(uf => uf.BoatListingId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(uf => uf.UserId)
            .HasDatabaseName("IX_UserFavorites_UserId");

        builder.HasIndex(uf => uf.BoatListingId)
            .HasDatabaseName("IX_UserFavorites_BoatListingId");

        builder.HasIndex(uf => new { uf.UserId, uf.BoatListingId })
            .HasDatabaseName("IX_UserFavorites_UserId_BoatListingId")
            .IsUnique();

        builder.HasIndex(uf => uf.CreatedDate)
            .HasDatabaseName("IX_UserFavorites_CreatedDate");

        // Composite index for user's favorites ordered by date
        builder.HasIndex(uf => new { uf.UserId, uf.CreatedDate })
            .HasDatabaseName("IX_UserFavorites_UserId_CreatedDate");
    }
}
