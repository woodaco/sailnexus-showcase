using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScraperStatisticsMap : IEntityTypeConfiguration<ScraperStatistics>
{
    public void Configure(EntityTypeBuilder<ScraperStatistics> builder)
    {
        builder.ToTable("ScraperStatistics");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.ScraperConfigurationId)
               .IsRequired();

        builder.Property(x => x.Date)
               .IsRequired();

        builder.Property(x => x.TotalRuns)
               .HasDefaultValue(0);

        builder.Property(x => x.SuccessfulRuns)
               .HasDefaultValue(0);

        builder.Property(x => x.FailedRuns)
               .HasDefaultValue(0);

        builder.Property(x => x.TotalItemsScraped)
               .HasDefaultValue(0);

        builder.Property(x => x.TotalRunTime)
               .IsRequired();

        builder.Property(x => x.AverageRunTime)
               .IsRequired();

        builder.Property(x => x.LastUpdated)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        // SuccessRate is a computed property in C# code (NotMapped)
        // No database mapping needed as it's calculated from SuccessfulRuns and TotalRuns

        // Indexes
        builder.HasIndex(x => x.ScraperConfigurationId)
               .HasDatabaseName("IX_ScraperStatistics_ScraperConfigurationId");

        builder.HasIndex(x => x.Date)
               .HasDatabaseName("IX_ScraperStatistics_Date");

        builder.HasIndex(x => x.LastUpdated)
               .HasDatabaseName("IX_ScraperStatistics_LastUpdated");

        builder.HasIndex(x => new { x.ScraperConfigurationId, x.Date })
               .IsUnique()
               .HasDatabaseName("IX_ScraperStatistics_ConfigId_Date");

        // Foreign key relationship
        builder.HasOne(x => x.ScraperConfiguration)
               .WithMany()
               .HasForeignKey(x => x.ScraperConfigurationId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
