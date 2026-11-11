using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Travel;

public class SurveyRequestMap : IEntityTypeConfiguration<SurveyRequest>
{
    public void Configure(EntityTypeBuilder<SurveyRequest> builder)
    {
        builder.ToTable("SurveyRequests");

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

        builder.Property(e => e.SurveyType)
            .IsRequired()
            .HasMaxLength(50)
            .HasDefaultValue("PrePurchase");

        builder.Property(e => e.PreferredSurveyor).HasMaxLength(200);

        builder.Property(e => e.PreferredStartDate).IsRequired();

        builder.Property(e => e.SpecialRequirements).HasMaxLength(1000);

        builder.Property(e => e.Status)
            .IsRequired()
            .HasMaxLength(20)
            .HasDefaultValue("Pending");

        builder.Property(e => e.RequestDate).HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.ScheduledDate);
        builder.Property(e => e.CompletedDate);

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
            .HasDatabaseName("IX_SurveyRequests_UserId");

        builder.HasIndex(e => e.BoatListingId)
            .HasDatabaseName("IX_SurveyRequests_BoatListingId");

        builder.HasIndex(e => e.Status)
            .HasDatabaseName("IX_SurveyRequests_Status");

        builder.HasIndex(e => e.SurveyType)
            .HasDatabaseName("IX_SurveyRequests_SurveyType");

        builder.HasIndex(e => e.RequestDate)
            .HasDatabaseName("IX_SurveyRequests_RequestDate");

        builder.HasIndex(e => new { e.Status, e.RequestDate })
            .HasDatabaseName("IX_SurveyRequests_Status_RequestDate");
    }
}
