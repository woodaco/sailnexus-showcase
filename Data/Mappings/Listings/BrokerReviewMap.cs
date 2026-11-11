using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Listings;

public class BrokerReviewMap : IEntityTypeConfiguration<BrokerReview>
{
    public void Configure(EntityTypeBuilder<BrokerReview> builder)
    {
        // Table configuration
        builder.ToTable("BrokerReviews");

        // Primary key
        builder.HasKey(br => br.Id);
        builder.Property(br => br.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(br => br.UserId)
            .IsRequired()
            .HasColumnType("int"); // References User.Id in main database context

        // Optional string properties with lengths
        builder.Property(br => br.Comment).HasMaxLength(2000);
        builder.Property(br => br.ReviewerName).HasMaxLength(100);
        builder.Property(br => br.Title).HasMaxLength(200);
        builder.Property(br => br.ReviewText).HasMaxLength(3000);
        builder.Property(br => br.TransactionType).HasMaxLength(500);
        builder.Property(br => br.ModerationNotes).HasMaxLength(1000);

        // Default values
        builder.Property(br => br.ReviewDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(br => br.IsVerified).HasDefaultValue(false);
        builder.Property(br => br.IsApproved).HasDefaultValue(true);
        builder.Property(br => br.IsFlagged).HasDefaultValue(false);

        // Foreign key relationships
        builder.HasOne(br => br.User)
            .WithMany(u => u.BrokerReviews)
            .HasForeignKey(br => br.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(br => br.Broker)
            .WithMany(b => b.Reviews)
            .HasForeignKey(br => br.BrokerId)
            .OnDelete(DeleteBehavior.Cascade);

        // Indexes for performance
        builder.HasIndex(br => br.BrokerId)
            .HasDatabaseName("IX_BrokerReviews_BrokerId");

        builder.HasIndex(br => br.UserId)
            .HasDatabaseName("IX_BrokerReviews_UserId");

        builder.HasIndex(br => br.Rating)
            .HasDatabaseName("IX_BrokerReviews_Rating");

        builder.HasIndex(br => br.ReviewDate)
            .HasDatabaseName("IX_BrokerReviews_ReviewDate");

        builder.HasIndex(br => br.IsApproved)
            .HasDatabaseName("IX_BrokerReviews_IsApproved")
            .HasFilter("[IsApproved] = 1");

        builder.HasIndex(br => br.IsVerified)
            .HasDatabaseName("IX_BrokerReviews_IsVerified");

        // Composite indexes for common queries
        builder.HasIndex(br => new { br.BrokerId, br.IsApproved, br.ReviewDate })
            .HasDatabaseName("IX_BrokerReviews_Broker_Approved_Date")
            .HasFilter("[IsApproved] = 1");
    }
}
