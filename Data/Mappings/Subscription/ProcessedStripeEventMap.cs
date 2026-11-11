using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Subscription;

namespace SailNexus.Data.Mappings.Subscription;

public class ProcessedStripeEventMap : IEntityTypeConfiguration<ProcessedStripeEvent>
{
    public void Configure(EntityTypeBuilder<ProcessedStripeEvent> builder)
    {
        builder.ToTable("ProcessedStripeEvents");

        builder.HasKey(e => e.EventId);

        builder.Property(e => e.EventId)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(e => e.EventType)
            .IsRequired()
            .HasMaxLength(100);

        builder.HasIndex(e => e.ProcessedAt)
            .HasDatabaseName("IX_ProcessedStripeEvents_ProcessedAt");
    }
}
