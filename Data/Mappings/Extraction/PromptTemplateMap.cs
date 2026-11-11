using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class PromptTemplateMap : IEntityTypeConfiguration<PromptTemplate>
{
    public void Configure(EntityTypeBuilder<PromptTemplate> builder)
    {
        builder.ToTable("PromptTemplates");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);

        // Prompt bodies can be large — no max length on purpose.
        builder.Property(x => x.SystemPrompt).IsRequired();
        builder.Property(x => x.UserPromptTemplate).IsRequired();
        builder.Property(x => x.SchemaText);

        builder.Property(x => x.MeasuredOverheadTokens).IsRequired().HasDefaultValue(0);
        builder.Property(x => x.IsActive).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasOne(x => x.ContentType)
            .WithMany()
            .HasForeignKey(x => x.ContentTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("IX_PromptTemplates_Name");
        builder.HasIndex(x => new { x.ContentTypeId, x.IsActive })
            .HasDatabaseName("IX_PromptTemplates_ContentTypeId_IsActive");
    }
}
