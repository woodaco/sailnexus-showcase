using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Security;

namespace SailNexus.Data.Mappings.Security;

/// <summary>
/// Entity configuration for LogIntegrityHash table.
/// Optimized for both sequential writes and verification queries.
/// </summary>
public class LogIntegrityHashMap : IEntityTypeConfiguration<LogIntegrityHash>
{
    public void Configure(EntityTypeBuilder<LogIntegrityHash> builder)
    {
        // Table configuration
        builder.ToTable("LogIntegrityHashes");

        // Primary key
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedOnAdd();

        // Sequence number - critical for chain ordering
        builder.Property(h => h.SequenceNumber)
            .IsRequired();

        // Log type classification
        builder.Property(h => h.LogType)
            .IsRequired()
            .HasMaxLength(50);

        // Hash properties - fixed length for SHA-256 hex representation
        builder.Property(h => h.ContentHash)
            .IsRequired()
            .HasMaxLength(64)
            .IsFixedLength();

        builder.Property(h => h.PreviousHash)
            .HasMaxLength(64)
            .IsFixedLength();

        builder.Property(h => h.ChainHash)
            .IsRequired()
            .HasMaxLength(64)
            .IsFixedLength();

        // Timestamps
        builder.Property(h => h.CreatedAt)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(h => h.LastVerifiedAt);

        // Verification tracking
        builder.Property(h => h.IsVerified)
            .HasDefaultValue(false);

        builder.Property(h => h.VerificationCount)
            .HasDefaultValue(0);

        builder.Property(h => h.VerificationError)
            .HasMaxLength(500);

        // Unique constraint on sequence number to prevent duplicates
        builder.HasIndex(h => h.SequenceNumber)
            .HasDatabaseName("IX_LogIntegrityHashes_SequenceNumber")
            .IsUnique();

        // Index for chain verification queries (ordered by sequence)
        builder.HasIndex(h => new { h.SequenceNumber, h.ChainHash })
            .HasDatabaseName("IX_LogIntegrityHashes_Sequence_ChainHash");

        // Index for audit log lookups
        builder.HasIndex(h => h.AuditLogId)
            .HasDatabaseName("IX_LogIntegrityHashes_AuditLogId")
            .HasFilter("[AuditLogId] IS NOT NULL");

        // Index for date range queries during verification
        builder.HasIndex(h => h.CreatedAt)
            .HasDatabaseName("IX_LogIntegrityHashes_CreatedAt");

        // Index for finding unverified entries
        builder.HasIndex(h => h.IsVerified)
            .HasDatabaseName("IX_LogIntegrityHashes_IsVerified")
            .HasFilter("[IsVerified] = 0");

        // Index for log type filtering
        builder.HasIndex(h => h.LogType)
            .HasDatabaseName("IX_LogIntegrityHashes_LogType");

        // Composite index for efficient chain traversal
        builder.HasIndex(h => new { h.LogType, h.SequenceNumber })
            .HasDatabaseName("IX_LogIntegrityHashes_LogType_Sequence");

        // Index for verification status queries
        builder.HasIndex(h => new { h.IsVerified, h.LastVerifiedAt })
            .HasDatabaseName("IX_LogIntegrityHashes_Verification");
    }
}
