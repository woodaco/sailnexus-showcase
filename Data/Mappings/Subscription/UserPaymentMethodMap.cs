using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Subscription;

namespace SailNexus.Data.Mappings.Subscription;

public class UserPaymentMethodMap : IEntityTypeConfiguration<UserPaymentMethod>
{
    public void Configure(EntityTypeBuilder<UserPaymentMethod> builder)
    {
        builder.ToTable("UserPaymentMethods");
        builder.HasKey(e => e.Id);

        // Configure properties
        builder.Property(e => e.UserId)
            .IsRequired()
            .HasMaxLength(450);

        builder.Property(e => e.StripePaymentMethodId)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.CardLast4)
            .HasMaxLength(4);

        builder.Property(e => e.CardBrand)
            .HasMaxLength(50);

        builder.Property(e => e.PostalCode)
            .HasMaxLength(100);

        builder.Property(e => e.Country)
            .HasMaxLength(2);

        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.IsActive)
            .HasDefaultValue(true);

        // Configure relationships
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .HasPrincipalKey(u => u.AspNetUserId) // Reference to AspNetUserId instead of Id
            .OnDelete(DeleteBehavior.Cascade);

        // Configure indexes
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_UserPaymentMethods_UserId");

        builder.HasIndex(e => e.StripePaymentMethodId)
            .IsUnique()
            .HasDatabaseName("IX_UserPaymentMethods_StripePaymentMethodId");

        builder.HasIndex(e => new { e.UserId, e.IsDefault })
            .HasDatabaseName("IX_UserPaymentMethods_UserId_IsDefault");
    }
}
