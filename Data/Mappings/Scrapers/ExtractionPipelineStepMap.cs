using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ExtractionPipelineStepMap : IEntityTypeConfiguration<ExtractionPipelineStep>
{
    public void Configure(EntityTypeBuilder<ExtractionPipelineStep> builder)
    {
        builder.ToTable("ExtractionPipelineSteps");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.CaptureId)
               .IsRequired();

        builder.Property(x => x.StepNumber)
               .IsRequired();

        builder.Property(x => x.StageName)
               .IsRequired()
               .HasMaxLength(50);

        builder.Property(x => x.Timestamp)
               .IsRequired();

        builder.Property(x => x.DurationMs)
               .IsRequired();

        builder.Property(x => x.Success)
               .IsRequired();

        builder.Property(x => x.Error)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.InputJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.OutputJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.MetadataJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.Decision)
               .HasMaxLength(100);

        builder.Property(x => x.FieldCount);

        builder.Property(x => x.ErrorCount);

        builder.Property(x => x.WarningCount);

        // LLM-specific fields
        builder.Property(x => x.LlmModel)
               .HasMaxLength(100);

        builder.Property(x => x.TokenCount);

        builder.Property(x => x.RepairMethodUsed)
               .HasMaxLength(50);

        builder.Property(x => x.RepairNotesJson)
               .HasColumnType("nvarchar(max)");

        // Validation-specific fields
        builder.Property(x => x.ValidationErrorsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ValidationWarningsJson)
               .HasColumnType("nvarchar(max)");

        // Quality score fields
        builder.Property(x => x.CompletenessScore)
               .HasPrecision(5, 4);

        builder.Property(x => x.SemanticRelevanceScore)
               .HasPrecision(5, 4);

        builder.Property(x => x.SchemaComplianceScore)
               .HasPrecision(5, 4);

        builder.Property(x => x.ContentAccuracyScore)
               .HasPrecision(5, 4);

        builder.Property(x => x.ExtractionConfidenceScore)
               .HasPrecision(5, 4);

        // Indexes for efficient querying
        builder.HasIndex(x => x.CaptureId)
               .HasDatabaseName("IX_ExtractionPipelineSteps_CaptureId");

        builder.HasIndex(x => x.StageName)
               .HasDatabaseName("IX_ExtractionPipelineSteps_StageName");

        builder.HasIndex(x => x.Success)
               .HasDatabaseName("IX_ExtractionPipelineSteps_Success");

        builder.HasIndex(x => new { x.CaptureId, x.StepNumber })
               .HasDatabaseName("IX_ExtractionPipelineSteps_CaptureId_StepNumber");

        // Foreign key relationship - configured on parent side in ExtractionPipelineCaptureMap
    }
}
