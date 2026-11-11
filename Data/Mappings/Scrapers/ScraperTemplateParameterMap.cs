using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Scrapers;

namespace SailNexus.Data.Mappings.Scrapers;

public class ScraperTemplateParameterMap : IEntityTypeConfiguration<ScraperTemplateParameter>
{
    public void Configure(EntityTypeBuilder<ScraperTemplateParameter> builder)
    {
        builder.ToTable("ScraperTemplateParameters");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.ScraperTemplateId)
               .IsRequired();

        builder.Property(x => x.Name)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.DisplayName)
               .HasMaxLength(150);

        builder.Property(x => x.Description)
               .HasMaxLength(500);

        builder.Property(x => x.Type)
               .IsRequired()
               .HasConversion<string>();

        builder.Property(x => x.IsRequired)
               .HasDefaultValue(false);

        builder.Property(x => x.DefaultValue)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ValidationRegex)
               .HasMaxLength(500);

        builder.Property(x => x.ValidationMessage)
               .HasMaxLength(200);

        builder.Property(x => x.MinValue);

        builder.Property(x => x.MaxValue);

        builder.Property(x => x.AllowedValues)
               .HasMaxLength(2000);

        builder.Property(x => x.HelpText)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.DisplayOrder)
               .HasDefaultValue(0);

        builder.Property(x => x.Group)
               .HasMaxLength(50);

        builder.Property(x => x.IsAdvanced)
               .HasDefaultValue(false);

        builder.Property(x => x.PlaceholderText)
               .HasMaxLength(200);

        // Indexes
        builder.HasIndex(x => x.ScraperTemplateId)
               .HasDatabaseName("IX_ScraperTemplateParameters_ScraperTemplateId");

        builder.HasIndex(x => x.Name)
               .HasDatabaseName("IX_ScraperTemplateParameters_Name");

        builder.HasIndex(x => x.DisplayOrder)
               .HasDatabaseName("IX_ScraperTemplateParameters_DisplayOrder");

        builder.HasIndex(x => x.Group)
               .HasDatabaseName("IX_ScraperTemplateParameters_Group");

        builder.HasIndex(x => new { x.ScraperTemplateId, x.DisplayOrder })
               .HasDatabaseName("IX_ScraperTemplateParameters_TemplateId_DisplayOrder");

        // Foreign key relationship
        builder.HasOne(x => x.ScraperTemplate)
               .WithMany(x => x.Parameters)
               .HasForeignKey(x => x.ScraperTemplateId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
