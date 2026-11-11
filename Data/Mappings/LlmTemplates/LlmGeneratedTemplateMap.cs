using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Data.Mappings.LlmTemplates;

public class LlmGeneratedTemplateMap : IEntityTypeConfiguration<LlmGeneratedTemplate>
{
    public void Configure(EntityTypeBuilder<LlmGeneratedTemplate> builder)
    {
        builder.ToTable("LlmGeneratedTemplates");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.TargetUrl)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(x => x.Domain)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.WebsiteName)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.GeneratedTemplateJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.LlmAnalysisJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ConfidenceScore)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.Status)
               .IsRequired()
               .HasConversion<string>()
               .HasDefaultValue(LlmTemplateStatus.Generated);

        builder.Property(x => x.ValidationAttempts)
               .HasDefaultValue(0);

        builder.Property(x => x.SuccessfulExtractions)
               .HasDefaultValue(0);

        builder.Property(x => x.FailedExtractions)
               .HasDefaultValue(0);

        builder.Property(x => x.LastValidationError)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.LastValidatedAt);

        builder.Property(x => x.LastSuccessfulExtractionAt);

        builder.Property(x => x.LlmModel)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue(LlmDefaults.ModelName);

        builder.Property(x => x.LlmVersion)
               .IsRequired()
               .HasMaxLength(20)
               .HasDefaultValue("1.0");

        builder.Property(x => x.GeneratedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.GeneratedBy)
               .HasMaxLength(450);

        builder.Property(x => x.CreatedBy)
               .HasMaxLength(450);

        builder.Property(x => x.UpdatedBy)
               .HasMaxLength(450);

        builder.Property(x => x.IsActive)
               .HasDefaultValue(true);

        builder.Property(x => x.RequiresHumanReview)
               .HasDefaultValue(false);

        builder.Property(x => x.PromotedToScraperTemplateId);

        // SuccessRate is a computed property in C# code (NotMapped)
        // No database mapping needed as it's calculated from ValidationAttempts and SuccessfulExtractions

        // Indexes
        builder.HasIndex(x => x.TargetUrl)
               .HasDatabaseName("IX_LlmGeneratedTemplates_TargetUrl");

        builder.HasIndex(x => x.Domain)
               .HasDatabaseName("IX_LlmGeneratedTemplates_Domain");

        builder.HasIndex(x => x.Status)
               .HasDatabaseName("IX_LlmGeneratedTemplates_Status");

        builder.HasIndex(x => x.IsActive)
               .HasDatabaseName("IX_LlmGeneratedTemplates_IsActive");

        builder.HasIndex(x => x.GeneratedAt)
               .HasDatabaseName("IX_LlmGeneratedTemplates_GeneratedAt");

        builder.HasIndex(x => x.ConfidenceScore)
               .HasDatabaseName("IX_LlmGeneratedTemplates_ConfidenceScore");

        builder.HasIndex(x => x.RequiresHumanReview)
               .HasDatabaseName("IX_LlmGeneratedTemplates_RequiresHumanReview");

        builder.HasIndex(x => new { x.Domain, x.Status })
               .HasDatabaseName("IX_LlmGeneratedTemplates_Domain_Status");

        // Foreign key relationships
        builder.HasOne(x => x.PromotedToScraperTemplate)
               .WithMany()
               .HasForeignKey(x => x.PromotedToScraperTemplateId)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(x => x.ValidationResults)
               .WithOne(x => x.LlmGeneratedTemplate)
               .HasForeignKey(x => x.LlmTemplateId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.Refinements)
               .WithOne(x => x.LlmGeneratedTemplate)
               .HasForeignKey(x => x.LlmTemplateId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.CreatedScrapers)
               .WithOne(x => x.LlmGeneratedTemplate)
               .HasForeignKey(x => x.LlmGeneratedTemplateId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
