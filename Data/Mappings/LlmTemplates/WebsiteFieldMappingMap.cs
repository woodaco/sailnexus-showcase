using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Data.Mappings.LlmTemplates;

public class WebsiteFieldMappingMap : IEntityTypeConfiguration<WebsiteFieldMapping>
{
    public void Configure(EntityTypeBuilder<WebsiteFieldMapping> builder)
    {
        builder.ToTable("WebsiteFieldMappings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.WebsiteAnalysisId)
               .IsRequired();

        builder.Property(x => x.SailboatField)
               .IsRequired()
               .HasMaxLength(50);

        builder.Property(x => x.CssSelector)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AlternativeSelectors)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.FieldConfidenceScore)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.ExtractionMethod)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue("text");

        builder.Property(x => x.ExtractionPattern)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AttributeName)
               .HasMaxLength(100);

        builder.Property(x => x.DataType)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue("string");

        builder.Property(x => x.ValidationRules)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.TransformationRules)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.IsRequired)
               .HasDefaultValue(true);

        builder.Property(x => x.IsReliable)
               .HasDefaultValue(true);

        builder.Property(x => x.SuccessfulExtractions)
               .HasDefaultValue(0);

        builder.Property(x => x.TotalExtractionAttempts)
               .HasDefaultValue(0);

        builder.Property(x => x.LastExtractedValue)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.LastSuccessfulExtractionAt);

        builder.Property(x => x.CreatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        // FieldSuccessRate is a computed property in C# code (NotMapped)
        // No database mapping needed as it's calculated from TotalExtractionAttempts and SuccessfulExtractions

        // Indexes
        builder.HasIndex(x => x.WebsiteAnalysisId)
               .HasDatabaseName("IX_WebsiteFieldMappings_WebsiteAnalysisId");

        builder.HasIndex(x => x.SailboatField)
               .HasDatabaseName("IX_WebsiteFieldMappings_SailboatField");

        builder.HasIndex(x => x.DataType)
               .HasDatabaseName("IX_WebsiteFieldMappings_DataType");

        builder.HasIndex(x => x.IsRequired)
               .HasDatabaseName("IX_WebsiteFieldMappings_IsRequired");

        builder.HasIndex(x => x.IsReliable)
               .HasDatabaseName("IX_WebsiteFieldMappings_IsReliable");

        builder.HasIndex(x => x.FieldConfidenceScore)
               .HasDatabaseName("IX_WebsiteFieldMappings_FieldConfidenceScore");

        builder.HasIndex(x => new { x.WebsiteAnalysisId, x.SailboatField })
               .IsUnique()
               .HasDatabaseName("IX_WebsiteFieldMappings_WebsiteId_SailboatField");

        // Foreign key relationship
        builder.HasOne(x => x.WebsiteAnalysis)
               .WithMany(x => x.FieldMappings)
               .HasForeignKey(x => x.WebsiteAnalysisId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
