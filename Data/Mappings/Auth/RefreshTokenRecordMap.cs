using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Auth;

namespace SailNexus.Data.Mappings.Auth;

public class RefreshTokenRecordMap : IEntityTypeConfiguration<RefreshTokenRecord>
{
    public void Configure(EntityTypeBuilder<RefreshTokenRecord> builder)
    {
        builder.ToTable("RefreshTokenRecords");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.TokenHash)
            .IsRequired()
            .HasMaxLength(64);

        builder.Property(e => e.AspNetUserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(e => e.FamilyId)
            .IsRequired();

        builder.Property(e => e.RevokedReason)
            .HasMaxLength(100);

        builder.Property(e => e.CreatedIpAddress)
            .HasMaxLength(45);

        // Unique — duplicate hash means we're either reusing across
        // families (impossible if CSPRNG works) or accidentally double-issued.
        builder.HasIndex(e => e.TokenHash)
            .IsUnique()
            .HasDatabaseName("IX_RefreshTokenRecords_TokenHash");

        builder.HasIndex(e => e.AspNetUserId)
            .HasDatabaseName("IX_RefreshTokenRecords_AspNetUserId");

        builder.HasIndex(e => e.FamilyId)
            .HasDatabaseName("IX_RefreshTokenRecords_FamilyId");

        builder.HasIndex(e => new { e.ExpiresAt, e.ConsumedAt, e.RevokedAt })
            .HasDatabaseName("IX_RefreshTokenRecords_Lifecycle");
    }
}
