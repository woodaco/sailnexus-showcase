using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class UrlExclusionRuleMap : IEntityTypeConfiguration<UrlExclusionRule>
{
    public void Configure(EntityTypeBuilder<UrlExclusionRule> builder)
    {
        builder.ToTable("UrlExclusionRules");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.Domain)
               .HasMaxLength(255);

        builder.Property(x => x.RuleType)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue(UrlClassificationDefaults.ExclusionRuleType.Keyword);

        builder.Property(x => x.Pattern)
               .IsRequired()
               .HasMaxLength(500);

        builder.Property(x => x.Reason)
               .HasMaxLength(500);

        builder.Property(x => x.IsActive)
               .IsRequired()
               .HasDefaultValue(true);

        builder.Property(x => x.Priority)
               .IsRequired()
               .HasDefaultValue(100);

        builder.Property(x => x.CreatedAt)
               .IsRequired();

        builder.Property(x => x.UpdatedAt)
               .IsRequired();

        // Primary filter path — "give me every active rule for this domain
        // (or global)" runs on every URL discovery. Index both.
        builder.HasIndex(x => new { x.Domain, x.IsActive })
               .HasDatabaseName("IX_UrlExclusionRules_Domain_IsActive");

        builder.HasIndex(x => x.RuleType)
               .HasDatabaseName("IX_UrlExclusionRules_RuleType");
    }
}
