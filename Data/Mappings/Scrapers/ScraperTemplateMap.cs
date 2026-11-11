using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScraperTemplateMap : IEntityTypeConfiguration<ScraperTemplate>
{
    public void Configure(EntityTypeBuilder<ScraperTemplate> builder)
    {
        builder.ToTable("ScraperTemplates");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.Name)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.Description)
               .HasMaxLength(500);

        builder.Property(x => x.TargetUrl)
               .HasMaxLength(2000);

        builder.Property(x => x.ConfigurationJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.IconUrl)
               .HasMaxLength(255);

        builder.Property(x => x.Tags)
               .HasMaxLength(255);

        builder.Property(x => x.DifficultyLevel)
               .IsRequired()
               .HasConversion<string>();

        builder.Property(x => x.IsBuiltIn)
               .HasDefaultValue(false);

        builder.Property(x => x.IsActive)
               .HasDefaultValue(true);

        builder.Property(x => x.CreatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.UpdatedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.CreatedBy)
               .HasMaxLength(450);

        builder.Property(x => x.UpdatedBy)
               .HasMaxLength(450);

        builder.Property(x => x.PreviewUrl)
               .HasMaxLength(255);

        builder.Property(x => x.DocumentationUrl)
               .HasMaxLength(255);

        builder.Property(x => x.Version)
               .HasMaxLength(20);

        builder.Property(x => x.SupportedFeatures)
               .HasMaxLength(1000);

        builder.Property(x => x.ParametersJson)
               .HasColumnType("nvarchar(max)")
               .HasDefaultValue("[]");

        // Indexes
        builder.HasIndex(x => x.Name)
               .IsUnique()
               .HasDatabaseName("IX_ScraperTemplates_Name");

        builder.HasIndex(x => x.IsActive)
               .HasDatabaseName("IX_ScraperTemplates_IsActive");

        builder.HasIndex(x => x.IsBuiltIn)
               .HasDatabaseName("IX_ScraperTemplates_IsBuiltIn");

        builder.HasIndex(x => x.DifficultyLevel)
               .HasDatabaseName("IX_ScraperTemplates_DifficultyLevel");

        builder.HasIndex(x => x.CreatedAt)
               .HasDatabaseName("IX_ScraperTemplates_CreatedAt");

        builder.HasIndex(x => x.Tags)
               .HasDatabaseName("IX_ScraperTemplates_Tags");

        // Navigation properties
        builder.HasMany(x => x.Parameters)
               .WithOne(x => x.ScraperTemplate)
               .HasForeignKey(x => x.ScraperTemplateId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.CreatedScrapers)
               .WithOne(x => x.ScraperTemplate)
               .HasForeignKey(x => x.ScraperTemplateId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}
