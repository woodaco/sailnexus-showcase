using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Subscription;

namespace SailNexus.Data.Mappings.Subscription;

public class PaymentRecordMap : IEntityTypeConfiguration<PaymentRecord>
{
    public void Configure(EntityTypeBuilder<PaymentRecord> builder)
    {
        builder.ToTable("PaymentRecords");
        builder.HasKey(e => e.Id);

        // Configure properties
        builder.Property(e => e.UserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(e => e.StripePaymentIntentId)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Amount)
            .HasPrecision(18, 2)
            .IsRequired();

        builder.Property(e => e.Currency)
            .HasMaxLength(3)
            .HasDefaultValue("USD");

        builder.Property(e => e.Status)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.Description)
            .HasMaxLength(500);

        builder.Property(e => e.FailureMessage)
            .HasMaxLength(500);

        builder.Property(e => e.RefundedAmount)
            .HasPrecision(18, 2);

        builder.Property(e => e.RefundStatus)
            .HasMaxLength(50);

        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.SubscriptionId)
            .HasMaxLength(100);

        builder.Property(e => e.InvoiceId)
            .HasMaxLength(100);

        builder.Property(e => e.CustomerId)
            .HasMaxLength(100);

        builder.Property(e => e.ReceiptUrl)
            .HasMaxLength(500);

        builder.Property(e => e.MetadataJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.RowVersion).IsRowVersion();

        // Configure relationships
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .HasPrincipalKey(u => u.AspNetUserId) // Reference to AspNetUserId instead of Id
            .OnDelete(DeleteBehavior.Restrict);

        // Configure indexes
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_PaymentRecords_UserId");

        builder.HasIndex(e => e.StripePaymentIntentId)
            .IsUnique()
            .HasDatabaseName("IX_PaymentRecords_StripePaymentIntentId");

        builder.HasIndex(e => e.Status)
            .HasDatabaseName("IX_PaymentRecords_Status");

        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("IX_PaymentRecords_CreatedAt");

        builder.HasIndex(e => new { e.UserId, e.Status })
            .HasDatabaseName("IX_PaymentRecords_UserId_Status");
    }
}
