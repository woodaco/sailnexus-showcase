using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class UserRejectionMap : IEntityTypeConfiguration<UserRejection>
{
    public void Configure(EntityTypeBuilder<UserRejection> builder)
    {
        builder.ToTable("UserRejections");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Reason)
            .HasMaxLength(500);

        builder.Property(e => e.RejectionCategory)
            .HasMaxLength(50);

        builder.Property(e => e.Source)
            .HasMaxLength(100);

        builder.Property(e => e.RejectedAt)
            .IsRequired();

        // Configure relationships
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.RecommendationItem)
            .WithMany()
            .HasForeignKey(e => e.RecommendationItemId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes for efficient querying
        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => e.BoatListingId);
        builder.HasIndex(e => e.RejectedAt);
        builder.HasIndex(e => new { e.UserId, e.BoatListingId });
        builder.HasIndex(e => new { e.UserId, e.IsProcessed });
    }
}
