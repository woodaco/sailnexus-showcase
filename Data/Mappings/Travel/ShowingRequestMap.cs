using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Travel;

public class ShowingRequestMap : IEntityTypeConfiguration<ShowingRequest>
{
    public void Configure(EntityTypeBuilder<ShowingRequest> builder)
    {
        builder.ToTable("ShowingRequests");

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

        builder.Property(e => e.PreferredDate1).IsRequired();

        builder.Property(e => e.PreferredTimeSlot)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("Flexible");

        builder.Property(e => e.Notes).HasMaxLength(1000);

        builder.Property(e => e.Status)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("Pending");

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
            .HasDatabaseName("IX_ShowingRequests_UserId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_ShowingRequests_BoatListingId");

        builder.HasIndex(e => e.Status)
            .HasDatabaseName("IX_ShowingRequests_Status");

        builder.HasIndex(e => e.RequestDate)
            .HasDatabaseName("IX_ShowingRequests_RequestDate");

        builder.HasIndex(e => e.PreferredDate1)
            .HasDatabaseName("IX_ShowingRequests_PreferredDate1");

        builder.HasIndex(e => new { e.Status, e.RequestDate })
            .HasDatabaseName("IX_ShowingRequests_Status_RequestDate");
    }
}
