using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScraperActivityLogMap : IEntityTypeConfiguration<ScraperActivityLog>
{
    public void Configure(EntityTypeBuilder<ScraperActivityLog> builder)
    {
        builder.ToTable("ScraperActivityLogs");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.Timestamp)
               .IsRequired();

        builder.Property(x => x.Phase)
               .IsRequired()
               .HasMaxLength(50);

        builder.Property(x => x.SubPhase)
               .HasMaxLength(50);

        builder.Property(x => x.PhaseDisplayName)
               .HasMaxLength(100);

        builder.Property(x => x.SubPhaseDisplayName)
               .HasMaxLength(100);

        builder.Property(x => x.CurrentUrl)
               .HasMaxLength(2000);

        builder.Property(x => x.CurrentAction)
               .HasMaxLength(500);

        builder.Property(x => x.CurrentElement)
               .HasMaxLength(500);

        builder.Property(x => x.AverageQualityScore)
               .HasPrecision(5, 4);

        builder.Property(x => x.ExtractionConfidence)
               .HasPrecision(5, 4);

        // Configure relationships to avoid cascade cycles
        // ScraperRun -> Cascade (primary relationship)
        builder.HasOne(x => x.ScraperRun)
               .WithMany()
               .HasForeignKey(x => x.ScraperRunId)
               .OnDelete(DeleteBehavior.Cascade);

        // ScraperConfiguration -> Restrict (to avoid cascade cycle)
        builder.HasOne(x => x.ScraperConfiguration)
               .WithMany()
               .HasForeignKey(x => x.ScraperConfigurationId)
               .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(x => x.ScraperRunId)
               .HasDatabaseName("IX_ScraperActivityLogs_ScraperRunId");

        builder.HasIndex(x => x.ScraperConfigurationId)
               .HasDatabaseName("IX_ScraperActivityLogs_ScraperConfigurationId");

        builder.HasIndex(x => x.Timestamp)
               .HasDatabaseName("IX_ScraperActivityLogs_Timestamp");

        builder.HasIndex(x => new { x.ScraperRunId, x.Timestamp })
               .HasDatabaseName("IX_ScraperActivityLogs_RunId_Timestamp");
    }
}
