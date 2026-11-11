using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Data.Mappings.LlmTemplates;

public class LlmTemplateRefinementMap : IEntityTypeConfiguration<LlmTemplateRefinement>
{
    public void Configure(EntityTypeBuilder<LlmTemplateRefinement> builder)
    {
        builder.ToTable("LlmTemplateRefinements");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.LlmTemplateId)
               .IsRequired();

        builder.Property(x => x.RefinementIteration)
               .IsRequired();

        builder.Property(x => x.RefinedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.PreviousTemplateJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.RefinedTemplateJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.RefinementReason)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.FailurePatterns)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ImprovementsSummary)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.PreviousConfidenceScore)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.NewConfidenceScore)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.RefinementMethod)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue("llm_analysis");

        builder.Property(x => x.RefinedBy)
               .HasMaxLength(450);

        // ImprovementDelta is a computed property in C# code (NotMapped)
        // No database mapping needed as it's calculated from NewConfidenceScore - PreviousConfidenceScore

        // Indexes
        builder.HasIndex(x => x.LlmTemplateId)
               .HasDatabaseName("IX_LlmTemplateRefinements_LlmTemplateId");

        builder.HasIndex(x => x.RefinedAt)
               .HasDatabaseName("IX_LlmTemplateRefinements_RefinedAt");

        builder.HasIndex(x => x.RefinementIteration)
               .HasDatabaseName("IX_LlmTemplateRefinements_RefinementIteration");

        builder.HasIndex(x => x.RefinementMethod)
               .HasDatabaseName("IX_LlmTemplateRefinements_RefinementMethod");

        builder.HasIndex(x => new { x.LlmTemplateId, x.RefinementIteration })
               .IsUnique()
               .HasDatabaseName("IX_LlmTemplateRefinements_TemplateId_Iteration");

        // Foreign key relationship
        builder.HasOne(x => x.LlmGeneratedTemplate)
               .WithMany(x => x.Refinements)
               .HasForeignKey(x => x.LlmTemplateId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
