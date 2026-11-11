using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Data.Mappings.LlmTemplates;

public class LlmTemplateValidationResultMap : IEntityTypeConfiguration<LlmTemplateValidationResult>
{
    public void Configure(EntityTypeBuilder<LlmTemplateValidationResult> builder)
    {
        builder.ToTable("LlmTemplateValidationResults");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.LlmTemplateId)
               .IsRequired();

        builder.Property(x => x.ValidatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.WasSuccessful)
               .IsRequired();

        builder.Property(x => x.ExtractedListingCount)
               .HasDefaultValue(0);

        builder.Property(x => x.DataQualityScore)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.ValidationError)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ExtractedSampleJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ValidationDetails)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.TestUrl)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.ValidationType)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue("automated");

        builder.Property(x => x.ValidatedBy)
               .HasMaxLength(450);

        builder.Property(x => x.ProcessingDuration)
               .IsRequired();

        // Indexes
        builder.HasIndex(x => x.LlmTemplateId)
               .HasDatabaseName("IX_LlmTemplateValidationResults_LlmTemplateId");

        builder.HasIndex(x => x.ValidatedAt)
               .HasDatabaseName("IX_LlmTemplateValidationResults_ValidatedAt");

        builder.HasIndex(x => x.WasSuccessful)
               .HasDatabaseName("IX_LlmTemplateValidationResults_WasSuccessful");

        builder.HasIndex(x => x.ValidationType)
               .HasDatabaseName("IX_LlmTemplateValidationResults_ValidationType");

        builder.HasIndex(x => x.DataQualityScore)
               .HasDatabaseName("IX_LlmTemplateValidationResults_DataQualityScore");

        builder.HasIndex(x => new { x.LlmTemplateId, x.ValidatedAt })
               .HasDatabaseName("IX_LlmTemplateValidationResults_TemplateId_ValidatedAt");

        // Foreign key relationship
        builder.HasOne(x => x.LlmGeneratedTemplate)
               .WithMany(x => x.ValidationResults)
               .HasForeignKey(x => x.LlmTemplateId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
