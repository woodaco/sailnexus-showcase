using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Notifications;

namespace SailNexus.Data.Mappings.Notifications;

public class PushSubscriptionMap : IEntityTypeConfiguration<PushSubscription>
{
    public void Configure(EntityTypeBuilder<PushSubscription> builder)
    {
        builder.ToTable("PushSubscriptions");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).ValueGeneratedOnAdd();

        builder.Property(x => x.UserId).IsRequired();

        builder.Property(x => x.Endpoint)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(x => x.P256dh)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Auth)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.UserAgent).HasMaxLength(200);

        builder.Property(x => x.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.LastSeenAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.IsActive).HasDefaultValue(true);

        // Endpoint is globally unique — one push subscription per browser
        // registration, regardless of user. A change of user on the same
        // browser must first unsubscribe.
        builder.HasIndex(x => x.Endpoint)
            .HasDatabaseName("IX_PushSubscriptions_Endpoint_Unique")
            .IsUnique();

        // Hot path: "give me all active subscriptions for this user to push to"
        builder.HasIndex(x => new { x.UserId, x.IsActive })
            .HasDatabaseName("IX_PushSubscriptions_UserId_IsActive");

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
