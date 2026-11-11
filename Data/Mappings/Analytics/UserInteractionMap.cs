using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class UserInteractionMap : IEntityTypeConfiguration<UserInteraction>
{
    public void Configure(EntityTypeBuilder<UserInteraction> builder)
    {
        // Table configuration
        builder.ToTable("UserInteractions");

        // Primary key
        builder.HasKey(ui => ui.Id);
        builder.Property(ui => ui.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(ui => ui.UserId)
            .IsRequired();

        builder.Property(ui => ui.InteractionType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(ui => ui.InteractionDate)
            .IsRequired()
            .HasDefaultValueSql("GETUTCDATE()");

        // Optional string properties with lengths
        builder.Property(ui => ui.Details).HasMaxLength(1000);
        builder.Property(ui => ui.IpAddress).HasMaxLength(45);
        builder.Property(ui => ui.UserAgent).HasMaxLength(500);
        builder.Property(ui => ui.Referrer).HasMaxLength(500);
        builder.Property(ui => ui.Properties).HasMaxLength(1000);

        // Foreign key relationships
        builder.HasOne(ui => ui.BoatListing)
            .WithMany()
            .HasForeignKey(ui => ui.BoatListingId)
            .OnDelete(DeleteBehavior.SetNull);

        // Configure relationship to User in main database context
        builder.HasOne(ui => ui.User)
            .WithMany(u => u.UserInteractions)
            .HasForeignKey(ui => ui.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes for performance
        builder.HasIndex(ui => ui.UserId)
            .HasDatabaseName("IX_UserInteractions_UserId");

        builder.HasIndex(ui => ui.BoatListingId)
            .HasDatabaseName("IX_UserInteractions_BoatListingId");

        builder.HasIndex(ui => ui.InteractionType)
            .HasDatabaseName("IX_UserInteractions_InteractionType");

        builder.HasIndex(ui => ui.InteractionDate)
            .HasDatabaseName("IX_UserInteractions_InteractionDate");

        builder.HasIndex(ui => ui.BoatId)
            .HasDatabaseName("IX_UserInteractions_BoatId");

        // Composite indexes for common queries
        builder.HasIndex(ui => new { ui.UserId, ui.InteractionDate })
            .HasDatabaseName("IX_UserInteractions_UserId_InteractionDate");

        builder.HasIndex(ui => new { ui.UserId, ui.InteractionType })
            .HasDatabaseName("IX_UserInteractions_UserId_InteractionType");

        builder.HasIndex(ui => new { ui.BoatListingId, ui.InteractionType })
            .HasDatabaseName("IX_UserInteractions_BoatListingId_InteractionType");

        builder.HasIndex(ui => new { ui.InteractionType, ui.InteractionDate })
            .HasDatabaseName("IX_UserInteractions_InteractionType_InteractionDate");

        // Analytics composite index
        builder.HasIndex(ui => new { ui.UserId, ui.BoatListingId, ui.InteractionType, ui.InteractionDate })
            .HasDatabaseName("IX_UserInteractions_Analytics");
    }
}
