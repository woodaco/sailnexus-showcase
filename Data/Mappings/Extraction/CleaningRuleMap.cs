using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class CleaningRuleMap : IEntityTypeConfiguration<CleaningRule>
{
    public void Configure(EntityTypeBuilder<CleaningRule> builder)
    {
        builder.ToTable("CleaningRules");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(500);

        builder.Property(x => x.Pattern).IsRequired();
        builder.Property(x => x.PatternType).IsRequired().HasMaxLength(20).HasDefaultValue("regex");
        builder.Property(x => x.Action).IsRequired().HasMaxLength(20).HasDefaultValue("remove");
        builder.Property(x => x.ReplacementText);

        builder.Property(x => x.Priority).IsRequired().HasDefaultValue(100);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        // Optional FK — cleaning rules can be global (null) or per-template.
        // Use Cascade so deleting a template drops its per-template rules;
        // global rules (null FK) are unaffected.
        builder.HasOne(x => x.ExtractionTemplate)
            .WithMany(t => t.CleaningRules)
            .HasForeignKey(x => x.ExtractionTemplateId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.ExtractionTemplateId, x.Priority })
            .HasDatabaseName("IX_CleaningRules_ExtractionTemplateId_Priority");
        builder.HasIndex(x => x.IsActive)
            .HasDatabaseName("IX_CleaningRules_IsActive");
    }
}
