using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scheduling;

namespace SailNexus.Data.Mappings.Scheduling;

public class ScheduleConflictMap : IEntityTypeConfiguration<ScheduleConflict>
{
    public void Configure(EntityTypeBuilder<ScheduleConflict> builder)
    {
        builder.ToTable("ScheduleConflicts");

        builder.HasKey(x => x.Id);

        // Basic properties
        builder.Property(x => x.PrimaryJobId).IsRequired();
        builder.Property(x => x.ConflictingJobId).IsRequired();
        builder.Property(x => x.Type).IsRequired().HasConversion<int>();
        builder.Property(x => x.Severity).IsRequired().HasConversion<int>();
        builder.Property(x => x.ConflictStartTime).IsRequired();
        builder.Property(x => x.ConflictEndTime).IsRequired();
        builder.Property(x => x.Message).IsRequired().HasMaxLength(500);
        builder.Property(x => x.DetailedDescription).HasMaxLength(1000);
        builder.Property(x => x.SuggestedResolutions).HasMaxLength(2000);

        // Resolution tracking
        builder.Property(x => x.IsResolved).HasDefaultValue(false);
        builder.Property(x => x.ResolvedDate);
        builder.Property(x => x.ResolvedBy);
        builder.Property(x => x.ResolutionMethod).HasMaxLength(500);
        builder.Property(x => x.ResolutionNotes).HasMaxLength(1000);

        // Detection metadata
        builder.Property(x => x.DetectedDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(x => x.DetectedBy);

        // Impact analysis
        builder.Property(x => x.ImpactScore).HasPrecision(5, 2);
        builder.Property(x => x.AffectedResourceCount);
        builder.Property(x => x.ImpactAnalysis).HasMaxLength(1000);

        // Auto-resolution
        builder.Property(x => x.CanAutoResolve).HasDefaultValue(false);
        builder.Property(x => x.AutoResolutionAttemptDate);
        builder.Property(x => x.AutoResolutionSucceeded).HasDefaultValue(false);
        builder.Property(x => x.AutoResolutionMethod).HasMaxLength(500);

        // Relationships
        builder.HasOne(x => x.PrimaryJob)
            .WithMany(x => x.PrimaryConflicts)
            .HasForeignKey(x => x.PrimaryJobId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ConflictingJob)
            .WithMany(x => x.SecondaryConflicts)
            .HasForeignKey(x => x.ConflictingJobId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(x => x.PrimaryJobId);
        builder.HasIndex(x => x.ConflictingJobId);
        builder.HasIndex(x => x.Type);
        builder.HasIndex(x => x.Severity);
        builder.HasIndex(x => x.IsResolved);
        builder.HasIndex(x => x.DetectedDate);
        builder.HasIndex(x => new { x.IsResolved, x.Severity });
        builder.HasIndex(x => new { x.PrimaryJobId, x.ConflictingJobId, x.IsResolved });
    }
}
