using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Notifications;

namespace SailNexus.Data.Mappings.Notifications;

public class NotificationTemplateMap : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> builder)
    {
        // Table configuration
        builder.ToTable("NotificationTemplates");

        // Primary key
        builder.HasKey(nt => nt.Id);
        builder.Property(nt => nt.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(nt => nt.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(nt => nt.TemplateType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(nt => nt.EventType)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(nt => nt.Subject)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(nt => nt.HtmlBody)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        builder.Property(nt => nt.PlainTextBody)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        builder.Property(nt => nt.Category)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(nt => nt.CreatedBy)
            .IsRequired()
            .HasMaxLength(450); // Standard ASP.NET Identity UserId length

        // Optional properties
        builder.Property(nt => nt.VariableNames)
            .HasMaxLength(1000);

        // Default values
        builder.Property(nt => nt.IsActive).HasDefaultValue(true);
        builder.Property(nt => nt.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(nt => nt.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(nt => nt.LastModified).HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(nt => nt.Name)
            .HasDatabaseName("IX_NotificationTemplates_Name")
            .IsUnique();

        builder.HasIndex(nt => nt.TemplateType)
            .HasDatabaseName("IX_NotificationTemplates_TemplateType");

        builder.HasIndex(nt => nt.EventType)
            .HasDatabaseName("IX_NotificationTemplates_EventType");

        builder.HasIndex(nt => nt.Category)
            .HasDatabaseName("IX_NotificationTemplates_Category");

        builder.HasIndex(nt => nt.IsActive)
            .HasDatabaseName("IX_NotificationTemplates_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(nt => nt.CreatedAt)
            .HasDatabaseName("IX_NotificationTemplates_CreatedAt");

        // Composite indexes for common queries
        builder.HasIndex(nt => new { nt.TemplateType, nt.EventType })
            .HasDatabaseName("IX_NotificationTemplates_TemplateType_EventType");

        builder.HasIndex(nt => new { nt.IsActive, nt.Category })
            .HasDatabaseName("IX_NotificationTemplates_IsActive_Category")
            .HasFilter("[IsActive] = 1");
    }
}
