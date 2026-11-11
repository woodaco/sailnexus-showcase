using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class ExtractionRuleMap : IEntityTypeConfiguration<ExtractionRule>
{
    public void Configure(EntityTypeBuilder<ExtractionRule> builder)
    {
        builder.ToTable("ExtractionRules");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        // Required fields
        builder.Property(x => x.Domain)
               .IsRequired()
               .HasMaxLength(255);

        builder.Property(x => x.FieldName)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.RuleType)
               .IsRequired()
               .HasMaxLength(50);

        // Optional string fields
        builder.Property(x => x.Selector)
               .HasMaxLength(500);

        builder.Property(x => x.RuleConfigJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.Reason)
               .HasMaxLength(500);

        // Numeric fields with precision
        builder.Property(x => x.Confidence)
               .HasPrecision(5, 4);

        // Timestamps
        builder.Property(x => x.CreatedAt)
               .IsRequired();

        builder.Property(x => x.UpdatedAt)
               .IsRequired();

        // Indexes for efficient rule lookup
        builder.HasIndex(x => x.Domain)
               .HasDatabaseName("IX_ExtractionRules_Domain");

        builder.HasIndex(x => x.RuleType)
               .HasDatabaseName("IX_ExtractionRules_RuleType");

        builder.HasIndex(x => x.IsActive)
               .HasDatabaseName("IX_ExtractionRules_IsActive");

        builder.HasIndex(x => new { x.Domain, x.FieldName })
               .HasDatabaseName("IX_ExtractionRules_Domain_FieldName");

        builder.HasIndex(x => new { x.Domain, x.IsActive })
               .HasDatabaseName("IX_ExtractionRules_Domain_Active");

        builder.HasIndex(x => new { x.Domain, x.RuleType, x.IsActive })
               .HasDatabaseName("IX_ExtractionRules_Domain_Type_Active");
    }
}
