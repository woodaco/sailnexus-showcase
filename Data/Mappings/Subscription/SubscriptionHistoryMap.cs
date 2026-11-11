using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Subscription;

namespace SailNexus.Data.Mappings.Subscription;

public class SubscriptionHistoryMap : IEntityTypeConfiguration<SubscriptionHistory>
{
    public void Configure(EntityTypeBuilder<SubscriptionHistory> builder)
    {
        builder.ToTable("SubscriptionHistories");

        builder.HasKey(e => e.Id);

        // Configure primary properties
        builder.Property(e => e.SubscriptionId)
            .IsRequired();

        builder.Property(e => e.UserId)
            .IsRequired();

        builder.Property(e => e.AspNetUserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(e => e.EventType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.Action)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.Description)
            .HasMaxLength(500);

        builder.Property(e => e.PreviousStatus)
            .HasMaxLength(50);

        builder.Property(e => e.NewStatus)
            .HasMaxLength(50);

        builder.Property(e => e.PreviousPlanId)
            .HasMaxLength(255);

        builder.Property(e => e.NewPlanId)
            .HasMaxLength(255);

        // Configure decimal properties
        builder.Property(e => e.Amount)
            .HasPrecision(18, 2);

        builder.Property(e => e.Currency)
            .HasMaxLength(3);

        builder.Property(e => e.StripeEventId)
            .HasMaxLength(255);

        // Configure JSON columns
        builder.Property(e => e.EventMetadata)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.Metadata)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ErrorDetails)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.IpAddress)
            .HasMaxLength(45);

        builder.Property(e => e.UserAgent)
            .HasMaxLength(500);

        // Configure foreign key relationship to User table via UserId (int)
        // Use Restrict to avoid cascade cycles (User -> UserSubscription -> SubscriptionHistory and User -> SubscriptionHistory)
        builder.HasOne(e => e.User)
            .WithMany() // User doesn't have a collection of history entries
            .HasForeignKey(e => e.UserId)
            .HasPrincipalKey(u => u.Id) // Reference User.Id (int)
            .OnDelete(DeleteBehavior.Restrict);

        // Configure relationship to UserSubscription - use Restrict to avoid cascade cycles
        // (User -> UserSubscription -> SubscriptionHistory would create multiple cascade paths)
        builder.HasOne(e => e.UserSubscription)
            .WithMany() // UserSubscription doesn't have a collection
            .HasForeignKey(e => e.UserSubscriptionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Configure indexes
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_SubscriptionHistories_UserId");

        builder.HasIndex(e => e.AspNetUserId)
            .HasDatabaseName("IX_SubscriptionHistories_AspNetUserId");

        builder.HasIndex(e => e.SubscriptionId)
            .HasDatabaseName("IX_SubscriptionHistories_SubscriptionId");

        builder.HasIndex(e => e.UserSubscriptionId)
            .HasDatabaseName("IX_SubscriptionHistories_UserSubscriptionId");

        builder.HasIndex(e => e.EventType)
            .HasDatabaseName("IX_SubscriptionHistories_EventType");

        builder.HasIndex(e => e.EventDate)
            .HasDatabaseName("IX_SubscriptionHistories_EventDate");

        builder.HasIndex(e => new { e.UserId, e.EventDate })
            .HasDatabaseName("IX_SubscriptionHistories_UserId_EventDate");
    }
}
