using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Travel;

public class BrokerInquiryMap : IEntityTypeConfiguration<BrokerInquiry>
{
    public void Configure(EntityTypeBuilder<BrokerInquiry> builder)
    {
        builder.ToTable("BrokerInquiries");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatListingId).IsRequired();

        builder.Property(e => e.UserName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.UserEmail)
            .IsRequired()
            .HasMaxLength(255);

        builder.Property(e => e.UserPhone).HasMaxLength(20);

        builder.Property(e => e.PreferredContactMethod)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("Email");

        builder.Property(e => e.Message)
            .IsRequired()
            .HasMaxLength(2000);

        builder.Property(e => e.SentDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.IsForwarded).HasDefaultValue(false);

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
            .HasDatabaseName("IX_BrokerInquiries_UserId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_BrokerInquiries_BoatListingId");

        builder.HasIndex(e => e.SentDate)
            .HasDatabaseName("IX_BrokerInquiries_SentDate");

        builder.HasIndex(e => e.IsForwarded)
            .HasDatabaseName("IX_BrokerInquiries_IsForwarded")
            .HasFilter("[IsForwarded] = 0");

        builder.HasIndex(e => new { e.BoatListingId, e.SentDate })
            .HasDatabaseName("IX_BrokerInquiries_BoatListingId_SentDate");
    }
}
