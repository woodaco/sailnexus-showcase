using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Security;

namespace SailNexus.Data.Mappings.Security;

/// <summary>
/// Entity configuration for the RevokedTokens table.
/// Optimized for fast hash lookups and cleanup of expired entries.
/// </summary>
public class RevokedTokenMap : IEntityTypeConfiguration<RevokedToken>
{
    public void Configure(EntityTypeBuilder<RevokedToken> builder)
    {
        builder.ToTable("RevokedTokens");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedOnAdd();

        builder.Property(t => t.TokenHash)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(t => t.UserId)
            .HasMaxLength(450);

        builder.Property(t => t.RevokedAt)
            .IsRequired();

        builder.Property(t => t.ExpiresAt)
            .IsRequired();

        // Unique index on TokenHash for fast revocation checks
        builder.HasIndex(t => t.TokenHash)
            .HasDatabaseName("IX_RevokedTokens_TokenHash")
            .IsUnique();

        // Index on ExpiresAt for cleanup queries
        builder.HasIndex(t => t.ExpiresAt)
            .HasDatabaseName("IX_RevokedTokens_ExpiresAt");

        // Index on UserId for revoking all tokens for a user
        builder.HasIndex(t => t.UserId)
            .HasDatabaseName("IX_RevokedTokens_UserId")
            .HasFilter("[UserId] IS NOT NULL");
    }
}
