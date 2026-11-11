using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Travel;

public class FinancingInquiryMap : IEntityTypeConfiguration<FinancingInquiry>
{
    public void Configure(EntityTypeBuilder<FinancingInquiry> builder)
    {
        builder.ToTable("FinancingInquiries");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatListingId).IsRequired();

        builder.Property(e => e.ContactName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.ContactEmail)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(e => e.ContactPhone).HasMaxLength(20);

        builder.Property(e => e.BoatPrice)
            .HasPrecision(18, 2);

        builder.Property(e => e.DownPaymentPercent)
            .HasPrecision(5, 2)
            .HasDefaultValue(20m);

        builder.Property(e => e.LoanTermMonths).HasDefaultValue(120);

        builder.Property(e => e.CreditScoreRange)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("Good");

        builder.Property(e => e.EstimatedMonthlyPayment)
            .HasPrecision(18, 2);

        builder.Property(e => e.EstimatedAPR)
            .HasPrecision(5, 2);

        builder.Property(e => e.WantsPartnerContact).HasDefaultValue(false);
        builder.Property(e => e.RequestDate).HasDefaultValueSql("GETUTCDATE()");

        // Relationships
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.BoatListing)
            .WithMany()
            .HasForeignKey(e => e.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes
        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_FinancingInquiries_UserId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_FinancingInquiries_BoatListingId");

        builder.HasIndex(e => e.RequestDate)
            .HasDatabaseName("IX_FinancingInquiries_RequestDate");

        builder.HasIndex(e => e.WantsPartnerContact)
            .HasDatabaseName("IX_FinancingInquiries_WantsPartnerContact")
            .HasFilter("[WantsPartnerContact] = 1");
    }
}
