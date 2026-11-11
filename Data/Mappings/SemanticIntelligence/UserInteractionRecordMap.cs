using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class UserInteractionRecordMap : IEntityTypeConfiguration<UserInteractionRecord>
{
    public void Configure(EntityTypeBuilder<UserInteractionRecord> builder)
    {
        builder.ToTable("UserInteractionRecords");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.InteractionType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.InteractionScore)
            .HasPrecision(5, 4);

        builder.Property(e => e.Timestamp)
            .IsRequired();

        builder.Property(e => e.Source)
            .HasMaxLength(100);

        builder.Property(e => e.SessionId)
            .HasMaxLength(100);

        // Configure relationships
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.RecommendationItem)
            .WithMany()
            .HasForeignKey(e => e.RecommendationItemId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes for efficient querying by Python service
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_UserInteractionRecords_UserId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_UserInteractionRecords_BoatListingId");

        builder.HasIndex(e => e.Timestamp)
            .HasDatabaseName("IX_UserInteractionRecords_Timestamp");

        builder.HasIndex(e => e.InteractionType)
            .HasDatabaseName("IX_UserInteractionRecords_InteractionType");

        builder.HasIndex(e => new { e.UserId, e.Timestamp })
            .HasDatabaseName("IX_UserInteractionRecords_UserId_Timestamp");

        builder.HasIndex(e => new { e.UserId, e.BoatListingId, e.InteractionType })
            .HasDatabaseName("IX_UserInteractionRecords_User_Boat_Type");
    }
}
