using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scheduling;

namespace SailNexus.Data.Mappings.Scheduling;

public class ScheduleTemplateMap : IEntityTypeConfiguration<ScheduleTemplate>
{
    public void Configure(EntityTypeBuilder<ScheduleTemplate> builder)
    {
        builder.ToTable("ScheduleTemplates");

        builder.HasKey(x => x.Id);

        // Basic properties
        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.DefaultPriority).IsRequired().HasConversion<int>();
        builder.Property(x => x.DefaultRecurrenceType).IsRequired().HasConversion<int>();
        builder.Property(x => x.DefaultCronExpression).HasMaxLength(100);
        builder.Property(x => x.DefaultDurationMinutes).IsRequired();
        builder.Property(x => x.DefaultMaxRetries).HasDefaultValue(3);
        builder.Property(x => x.DefaultRetryDelayMinutes).HasDefaultValue(5);

        // Configuration
        builder.Property(x => x.DefaultTags).HasMaxLength(1000);
        builder.Property(x => x.ConfigurationDefaults).HasMaxLength(1000);

        // Template metadata
        builder.Property(x => x.CreatedBy).IsRequired();
        builder.Property(x => x.CreatedDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.ModifiedDate);
        builder.Property(x => x.ModifiedBy);

        // Usage tracking
        builder.Property(x => x.TimesUsed).HasDefaultValue(0);
        builder.Property(x => x.LastUsedDate);
        builder.Property(x => x.IsActive).HasDefaultValue(true);
        builder.Property(x => x.IsSystemTemplate).HasDefaultValue(false);

        // Category and organization
        builder.Property(x => x.Category).HasMaxLength(50);
        builder.Property(x => x.Keywords).HasMaxLength(1000);

        // Validation and constraints
        builder.Property(x => x.ValidationRules).HasMaxLength(1000);

        // Relationships
        builder.HasOne(x => x.CreatedByUser)
            .WithMany()
            .HasForeignKey(x => x.CreatedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ModifiedByUser)
            .WithMany()
            .HasForeignKey(x => x.ModifiedBy)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.ScheduledJobs)
            .WithOne(x => x.Template)
            .HasForeignKey(x => x.TemplateId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes
        builder.HasIndex(x => x.Name);
        builder.HasIndex(x => x.Category);
        builder.HasIndex(x => x.CreatedBy);
        builder.HasIndex(x => x.IsActive);
        builder.HasIndex(x => x.IsSystemTemplate);
        builder.HasIndex(x => new { x.IsActive, x.Category });
    }
}
