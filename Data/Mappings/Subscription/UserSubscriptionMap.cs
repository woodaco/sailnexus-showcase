using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Subscription;

namespace SailNexus.Data.Mappings.Subscription;

public class UserSubscriptionMap : IEntityTypeConfiguration<UserSubscription>
{
    public void Configure(EntityTypeBuilder<UserSubscription> builder)
    {
        builder.ToTable("UserSubscriptions");

        builder.HasKey(e => e.Id);

        // Configure primary properties
        builder.Property(e => e.AspNetUserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(e => e.UserId)
            .IsRequired();

        // S12 (FIND-105): nullable — an admin grant carries no Stripe ids. The unique
        // index on StripeSubscriptionId is filtered to non-null values, so any number of
        // grants coexist while two Stripe rows still cannot share a subscription id.
        builder.Property(e => e.StripeSubscriptionId)
            .IsRequired(false)
            .HasMaxLength(255);

        builder.Property(e => e.StripeCustomerId)
            .IsRequired(false)
            .HasMaxLength(255);

        builder.Property(e => e.StripePriceId)
            .IsRequired(false)
            .HasMaxLength(255);

        builder.Property(e => e.PlanId)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(e => e.Status)
            .IsRequired()
            .HasMaxLength(50);

        // W1-6: provenance column; webhook handlers skip rows where Source != "stripe".
        builder.Property(e => e.Source)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue(SubscriptionSource.Stripe);

        builder.HasIndex(e => e.Source)
            .HasDatabaseName("IX_UserSubscriptions_Source");

        builder.Property(e => e.Currency)
            .HasMaxLength(3)
            .HasDefaultValue("USD");

        builder.Property(e => e.Interval)
            .HasMaxLength(20)
            .HasDefaultValue("month");

        builder.Property(e => e.IntervalCount)
            .HasDefaultValue(1);

        // Configure decimal properties
        builder.Property(e => e.Amount)
            .HasPrecision(18, 2);

        builder.Property(e => e.RowVersion).IsRowVersion();

        // Configure JSON columns
        builder.Property(e => e.Metadata)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.UsageData)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.PlanFeatures)
            .HasColumnType("nvarchar(max)");

        // Configure foreign key relationship to User table via UserId (int)
        builder.HasOne(e => e.User)
            .WithMany() // User doesn't have a collection of subscriptions
            .HasForeignKey(e => e.UserId)
            .HasPrincipalKey(u => u.Id) // Reference User.Id (int)
            .OnDelete(DeleteBehavior.Cascade);

        // Configure indexes
        builder.HasIndex(e => e.AspNetUserId)
            .HasDatabaseName("IX_UserSubscriptions_AspNetUserId");

        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_UserSubscriptions_UserId");

        builder.HasIndex(e => e.StripeSubscriptionId)
            .IsUnique()
            .HasFilter("[StripeSubscriptionId] IS NOT NULL")
            .HasDatabaseName("IX_UserSubscriptions_StripeSubscriptionId");

        builder.HasIndex(e => e.StripeCustomerId)
            .HasDatabaseName("IX_UserSubscriptions_StripeCustomerId");

        builder.HasIndex(e => e.Status)
            .HasDatabaseName("IX_UserSubscriptions_Status");
    }
}
