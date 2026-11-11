using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScraperAlertMap : IEntityTypeConfiguration<ScraperAlert>
{
    public void Configure(EntityTypeBuilder<ScraperAlert> builder)
    {
        builder.ToTable("ScraperAlerts");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.ScraperConfigurationId)
               .IsRequired();

        builder.Property(x => x.Name)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.AlertType)
               .IsRequired()
               .HasConversion<string>();

        builder.Property(x => x.Condition)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ThresholdValue)
               .HasDefaultValue(0);

        builder.Property(x => x.IsActive)
               .HasDefaultValue(true);

        builder.Property(x => x.NotificationEmails)
               .HasMaxLength(1000);

        builder.Property(x => x.LastDismissedAt)
               .IsRequired(false);

        builder.Property(x => x.SnoozedUntil)
               .IsRequired(false);

        builder.Property(x => x.CreatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
               .IsRequired()
               .HasMaxLength(450);

        // Indexes
        builder.HasIndex(x => x.ScraperConfigurationId)
               .HasDatabaseName("IX_ScraperAlerts_ScraperConfigurationId");

        builder.HasIndex(x => x.AlertType)
               .HasDatabaseName("IX_ScraperAlerts_AlertType");

        builder.HasIndex(x => x.IsActive)
               .HasDatabaseName("IX_ScraperAlerts_IsActive");

        builder.HasIndex(x => x.CreatedAt)
               .HasDatabaseName("IX_ScraperAlerts_CreatedAt");

        builder.HasIndex(x => new { x.ScraperConfigurationId, x.IsActive })
               .HasDatabaseName("IX_ScraperAlerts_ConfigId_IsActive");

        // Foreign key relationship
        builder.HasOne(x => x.ScraperConfiguration)
               .WithMany()
               .HasForeignKey(x => x.ScraperConfigurationId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
