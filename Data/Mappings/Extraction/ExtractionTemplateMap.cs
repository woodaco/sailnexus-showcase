using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class ExtractionTemplateMap : IEntityTypeConfiguration<ExtractionTemplate>
{
    public void Configure(EntityTypeBuilder<ExtractionTemplate> builder)
    {
        builder.ToTable("ExtractionTemplates");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Key).IsRequired().HasMaxLength(100);
        builder.Property(x => x.DisplayName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.Property(x => x.ContentTypeId).IsRequired();
        builder.Property(x => x.PromptTemplateId).IsRequired();
        builder.Property(x => x.TruncationPolicyId).IsRequired();

        builder.Property(x => x.QualityWeightsJson);
        builder.Property(x => x.QualityThresholdsJson);

        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        // Restrict on all three FKs — deleting a referenced prompt template,
        // content type, or truncation policy should fail loudly so the admin
        // has to explicitly retarget or delete the ExtractionTemplate first.
        builder.HasOne(x => x.ContentType)
            .WithMany()
            .HasForeignKey(x => x.ContentTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.PromptTemplate)
            .WithMany()
            .HasForeignKey(x => x.PromptTemplateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.TruncationPolicy)
            .WithMany()
            .HasForeignKey(x => x.TruncationPolicyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Key).IsUnique().HasDatabaseName("IX_ExtractionTemplates_Key");
        builder.HasIndex(x => new { x.ContentTypeId, x.IsActive })
            .HasDatabaseName("IX_ExtractionTemplates_ContentTypeId_IsActive");
        builder.HasIndex(x => x.PromptTemplateId)
            .HasDatabaseName("IX_ExtractionTemplates_PromptTemplateId");
        builder.HasIndex(x => x.TruncationPolicyId)
            .HasDatabaseName("IX_ExtractionTemplates_TruncationPolicyId");
    }
}
