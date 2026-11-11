using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class UrlClassificationPatternMap : IEntityTypeConfiguration<UrlClassificationPattern>
{
    public void Configure(EntityTypeBuilder<UrlClassificationPattern> builder)
    {
        builder.ToTable("UrlClassificationPatterns");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.Domain)
               .IsRequired()
               .HasMaxLength(255);

        builder.Property(x => x.Template)
               .IsRequired()
               .HasMaxLength(500);

        builder.Property(x => x.TemplateHash)
               .IsRequired()
               .HasMaxLength(64);

        builder.Property(x => x.Category)
               .IsRequired()
               .HasMaxLength(32)
               .HasDefaultValue(UrlClassificationDefaults.Category.Unknown);

        builder.Property(x => x.ScoreEma)
               .IsRequired()
               .HasPrecision(8, 4)
               .HasDefaultValue(0.0);

        builder.Property(x => x.Confidence)
               .IsRequired()
               .HasPrecision(8, 4)
               .HasDefaultValue(0.0);

        builder.Property(x => x.SupportCount)
               .IsRequired()
               .HasDefaultValue(0);

        builder.Property(x => x.PositiveOutcomes)
               .IsRequired()
               .HasDefaultValue(0);

        builder.Property(x => x.NegativeOutcomes)
               .IsRequired()
               .HasDefaultValue(0);

        builder.Property(x => x.IsBlacklisted)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(x => x.IsUserOverride)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(x => x.CreatedAt)
               .IsRequired();

        builder.Property(x => x.UpdatedAt)
               .IsRequired();

        // Unique lookup: one row per (domain, template hash). Two different
        // domains can share an identical normalized template — they're still
        // distinct patterns.
        builder.HasIndex(x => new { x.Domain, x.TemplateHash })
               .IsUnique()
               .HasDatabaseName("IX_UrlClassificationPatterns_Domain_TemplateHash");

        // Per-domain browse for admin UI and sync job filters.
        builder.HasIndex(x => new { x.Domain, x.Category })
               .HasDatabaseName("IX_UrlClassificationPatterns_Domain_Category");

        // Delta query driver for UrlPatternQdrantSyncJob.
        builder.HasIndex(x => x.UpdatedAt)
               .HasDatabaseName("IX_UrlClassificationPatterns_UpdatedAt");

        // Fast blacklist scan (used by exclusion gate + admin list view).
        builder.HasIndex(x => x.IsBlacklisted)
               .HasDatabaseName("IX_UrlClassificationPatterns_IsBlacklisted");
    }
}
