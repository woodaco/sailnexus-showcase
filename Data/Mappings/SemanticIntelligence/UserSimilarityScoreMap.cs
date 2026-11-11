using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class UserSimilarityScoreMap : IEntityTypeConfiguration<UserSimilarityScore>
{
    public void Configure(EntityTypeBuilder<UserSimilarityScore> builder)
    {
        builder.ToTable("UserSimilarityScores");
        builder.HasKey(e => e.Id);

        // Configure decimal properties with precision
        builder.Property(e => e.SimilarityScore)
            .HasPrecision(5, 4)
            .IsRequired();

        // Configure datetime defaults
        builder.Property(e => e.LastCalculated)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.ExpiresAt)
            .IsRequired();

        // Configure relationships with controlled cascade behavior
        builder.HasOne(e => e.User1)
            .WithMany()
            .HasForeignKey(e => e.UserId1)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(e => e.User2)
            .WithMany()
            .HasForeignKey(e => e.UserId2)
            .OnDelete(DeleteBehavior.Restrict); // Prevent cascade from second user

        // Unique constraint on user pair (ensures no duplicate pairs)
        builder.HasIndex(e => new { e.UserId1, e.UserId2 })
            .IsUnique()
            .HasDatabaseName("IX_UserSimilarityScores_UserPair");

        // Index for finding similar users quickly
        builder.HasIndex(e => e.UserId1)
            .HasDatabaseName("IX_UserSimilarityScores_UserId1");

        builder.HasIndex(e => e.UserId2)
            .HasDatabaseName("IX_UserSimilarityScores_UserId2");

        // Index for similarity score lookups
        builder.HasIndex(e => e.SimilarityScore)
            .HasDatabaseName("IX_UserSimilarityScores_Score");

        // Index for expiration checks
        builder.HasIndex(e => e.ExpiresAt)
            .HasDatabaseName("IX_UserSimilarityScores_Expiry");
    }
}
