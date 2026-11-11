using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Notifications;

namespace SailNexus.Data.Mappings.Notifications;

public class DigestBatchMap : IEntityTypeConfiguration<DigestBatch>
{
    public void Configure(EntityTypeBuilder<DigestBatch> builder)
    {
        builder.ToTable("DigestBatches");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id)
            .IsRequired()
            .ValueGeneratedOnAdd()
            .HasColumnType("bigint");

        builder.Property(e => e.UserId)
            .IsRequired()
            .HasColumnType("int");

        builder.Property(e => e.Channel)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.Frequency)
            .IsRequired()
            .HasConversion<byte>();

        builder.Property(e => e.OpenedAt)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.FlushAt)
            .IsRequired()
            .HasColumnType("datetime2");

        builder.Property(e => e.Status)
            .IsRequired()
            .HasConversion<byte>()
            .HasDefaultValue(DigestStatus.Open);

        builder.Property(e => e.EventCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(e => e.AttemptCount)
            .IsRequired()
            .HasDefaultValue(0);

        builder.Property(e => e.SentAt)
            .HasColumnType("datetime2");

        // ===== RELATIONSHIPS =====

        // User FK with Cascade — deleting a user cleans up their digest queue.
        builder.HasOne<SailNexus.Models.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // ===== INDEXES =====

        // GetOrCreateOpenBatch lookup: open batches for (user, channel, frequency).
        builder.HasIndex(e => new { e.UserId, e.Channel, e.Frequency, e.Status })
            .HasFilter("[Status] = 0")
            .HasDatabaseName("IX_DigestBatches_Open_Lookup");

        // DigestFlushJob scan: find batches whose flush window has elapsed.
        builder.HasIndex(e => new { e.Status, e.FlushAt })
            .HasFilter("[Status] = 0")
            .HasDatabaseName("IX_DigestBatches_Flush_Scan");
    }
}
