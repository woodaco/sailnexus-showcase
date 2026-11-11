using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Data.Mappings.LlmTemplates;

public class LlmTemplateMetricsMap : IEntityTypeConfiguration<LlmTemplateMetrics>
{
    public void Configure(EntityTypeBuilder<LlmTemplateMetrics> builder)
    {
        builder.ToTable("LlmTemplateMetrics");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.LlmTemplateId);

        builder.Property(x => x.Domain)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.MetricDate)
               .IsRequired()
               .HasDefaultValueSql("CAST(GETUTCDATE() AS DATE)");

        builder.Property(x => x.TemplatesGenerated)
               .HasDefaultValue(0);

        builder.Property(x => x.TemplatesValidated)
               .HasDefaultValue(0);

        builder.Property(x => x.TemplatesPromoted)
               .HasDefaultValue(0);

        builder.Property(x => x.TemplatesRefined)
               .HasDefaultValue(0);

        builder.Property(x => x.SuccessfulExtractions)
               .HasDefaultValue(0);

        builder.Property(x => x.FailedExtractions)
               .HasDefaultValue(0);

        builder.Property(x => x.TotalListingsExtracted)
               .HasDefaultValue(0);

        builder.Property(x => x.AverageConfidenceScore)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.AverageDataQuality)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.AverageGenerationTime)
               .IsRequired();

        builder.Property(x => x.AverageValidationTime)
               .IsRequired();

        builder.Property(x => x.AverageExtractionTime)
               .IsRequired();

        builder.Property(x => x.CommonErrors)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ImprovementSuggestions)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.CreatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        // Indexes
        builder.HasIndex(x => x.LlmTemplateId)
               .HasDatabaseName("IX_LlmTemplateMetrics_LlmTemplateId");

        builder.HasIndex(x => x.Domain)
               .HasDatabaseName("IX_LlmTemplateMetrics_Domain");

        builder.HasIndex(x => x.MetricDate)
               .HasDatabaseName("IX_LlmTemplateMetrics_MetricDate");

        builder.HasIndex(x => x.CreatedAt)
               .HasDatabaseName("IX_LlmTemplateMetrics_CreatedAt");

        builder.HasIndex(x => new { x.Domain, x.MetricDate })
               .IsUnique()
               .HasDatabaseName("IX_LlmTemplateMetrics_Domain_MetricDate");

        builder.HasIndex(x => new { x.LlmTemplateId, x.MetricDate })
               .HasDatabaseName("IX_LlmTemplateMetrics_TemplateId_MetricDate");

        // Foreign key relationship
        builder.HasOne(x => x.LlmGeneratedTemplate)
               .WithMany()
               .HasForeignKey(x => x.LlmTemplateId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
