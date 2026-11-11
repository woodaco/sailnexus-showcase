using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class FixturePipelineRunMap : IEntityTypeConfiguration<FixturePipelineRun>
{
    public void Configure(EntityTypeBuilder<FixturePipelineRun> builder)
    {
        // Table configuration
        builder.ToTable("FixturePipelineRuns");

        // Primary key
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(f => f.Status)
            .IsRequired()
            .HasMaxLength(50);

        // String properties with max lengths
        builder.Property(f => f.PythonRunId)
            .HasMaxLength(100);

        builder.Property(f => f.CurrentFixture)
            .HasMaxLength(500);

        builder.Property(f => f.TriggeredBy)
            .HasMaxLength(50);

        // nvarchar(max) properties
        builder.Property(f => f.ErrorMessage)
            .HasColumnType("nvarchar(max)");

        builder.Property(f => f.RunMetadataJson)
            .HasColumnType("nvarchar(max)");

        // Default values
        builder.Property(f => f.CreatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(f => f.UpdatedAt)
            .HasDefaultValueSql("GETUTCDATE()");

        // Indexes for performance
        builder.HasIndex(f => f.Status)
            .HasDatabaseName("IX_FixturePipelineRuns_Status");

        builder.HasIndex(f => f.StartedAt)
            .HasDatabaseName("IX_FixturePipelineRuns_StartedAt");

        builder.HasIndex(f => f.CompletedAt)
            .HasDatabaseName("IX_FixturePipelineRuns_CompletedAt")
            .HasFilter("[CompletedAt] IS NOT NULL");

        builder.HasIndex(f => f.PythonRunId)
            .HasDatabaseName("IX_FixturePipelineRuns_PythonRunId");

        // Composite index for status + time range queries
        builder.HasIndex(f => new { f.Status, f.StartedAt })
            .HasDatabaseName("IX_FixturePipelineRuns_Status_StartedAt");

        // Composite index for recent run lookups
        builder.HasIndex(f => new { f.Status, f.CompletedAt })
            .HasDatabaseName("IX_FixturePipelineRuns_Status_CompletedAt");
    }
}
