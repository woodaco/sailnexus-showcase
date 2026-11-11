using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class SiteProfileMap : IEntityTypeConfiguration<SiteProfile>
{
    public void Configure(EntityTypeBuilder<SiteProfile> builder)
    {
        builder.ToTable("SiteProfiles");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Domain).IsRequired().HasMaxLength(300);
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.Property(x => x.ExtractionTemplateId).IsRequired();
        builder.Property(x => x.OverridePromptTemplateId);
        builder.Property(x => x.OverrideCleaningRuleIdsJson);
        builder.Property(x => x.OverrideLlmConfigJson);

        builder.Property(x => x.PreExtractionHook).HasMaxLength(500);
        builder.Property(x => x.ContentSelectorOverride).HasMaxLength(500);

        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        // Restrict on both FKs — deleting a template that still has site
        // profiles pointing at it should fail loudly.
        builder.HasOne(x => x.ExtractionTemplate)
            .WithMany()
            .HasForeignKey(x => x.ExtractionTemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.OverridePromptTemplate)
            .WithMany()
            .HasForeignKey(x => x.OverridePromptTemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Domain).IsUnique().HasDatabaseName("IX_SiteProfiles_Domain");
        builder.HasIndex(x => x.ExtractionTemplateId)
            .HasDatabaseName("IX_SiteProfiles_ExtractionTemplateId");
    }
}
