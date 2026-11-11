using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class FieldSchemaMap : IEntityTypeConfiguration<FieldSchema>
{
    public void Configure(EntityTypeBuilder<FieldSchema> builder)
    {
        builder.ToTable("FieldSchemas");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ExtractionTemplateId).IsRequired();
        builder.Property(x => x.FieldName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.DataType).IsRequired().HasMaxLength(50).HasDefaultValue("string");
        builder.Property(x => x.Required).IsRequired().HasDefaultValue(false);
        // Description is rendered directly into the LLM prompt — some
        // field descriptions ("Polished 2-4 paragraph marketing synthesis …")
        // run well past the old 500-char cap. Leave it as NVARCHAR(MAX)
        // rather than guessing an arbitrary ceiling.
        builder.Property(x => x.Description);

        builder.Property(x => x.MinValue);
        builder.Property(x => x.MaxValue);
        builder.Property(x => x.EnumMappingGroupId);

        builder.Property(x => x.AliasesJson);
        builder.Property(x => x.DisplayOrder).IsRequired().HasDefaultValue(0);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        // Cascade with ExtractionTemplate: delete the template, field schemas go with it.
        builder.HasOne(x => x.ExtractionTemplate)
            .WithMany(t => t.FieldSchemas)
            .HasForeignKey(x => x.ExtractionTemplateId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict on EnumMappingGroup — deleting a shared group that's still
        // referenced should fail loudly so the admin has to clean up first.
        builder.HasOne(x => x.EnumMappingGroup)
            .WithMany()
            .HasForeignKey(x => x.EnumMappingGroupId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ExtractionTemplateId, x.FieldName })
            .IsUnique()
            .HasDatabaseName("IX_FieldSchemas_ExtractionTemplateId_FieldName");
        builder.HasIndex(x => x.EnumMappingGroupId)
            .HasDatabaseName("IX_FieldSchemas_EnumMappingGroupId");
    }
}
