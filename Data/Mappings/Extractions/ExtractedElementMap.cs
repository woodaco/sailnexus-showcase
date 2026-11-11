using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions;

namespace SailNexus.Data.Mappings.Extractions;

public class ExtractedElementMap : IEntityTypeConfiguration<ExtractedElement>
{
    public void Configure(EntityTypeBuilder<ExtractedElement> builder)
    {
        builder.ToTable("ExtractedElements");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.DomReplayCaptureId)
               .IsRequired();

        // Element identification
        builder.Property(x => x.XPath)
               .IsRequired()
               .HasMaxLength(1000);

        builder.Property(x => x.CssSelector)
               .HasMaxLength(500);

        builder.Property(x => x.ElementId)
               .HasMaxLength(200);

        // Position
        builder.Property(x => x.BoundingBoxJson)
               .IsRequired()
               .HasMaxLength(200);

        // Extraction info
        builder.Property(x => x.FieldName)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.ExtractedValue)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.Confidence)
               .IsRequired();

        // Element content
        builder.Property(x => x.InnerHtml)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.OuterHtml)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.TextContent)
               .HasColumnType("nvarchar(max)");

        // Stage info
        builder.Property(x => x.ExtractedAtStage)
               .IsRequired()
               .HasMaxLength(50);

        builder.Property(x => x.StepNumber)
               .IsRequired();

        // Validation
        builder.Property(x => x.IsFlagged)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(x => x.FlagReason)
               .HasMaxLength(500);

        builder.Property(x => x.WasCorrected)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(x => x.CorrectedValue)
               .HasColumnType("nvarchar(max)");

        // Indexes
        builder.HasIndex(x => x.DomReplayCaptureId)
               .HasDatabaseName("IX_ExtractedElements_DomReplayCaptureId");

        builder.HasIndex(x => x.FieldName)
               .HasDatabaseName("IX_ExtractedElements_FieldName");

        builder.HasIndex(x => new { x.DomReplayCaptureId, x.FieldName })
               .HasDatabaseName("IX_ExtractedElements_CaptureId_FieldName");

        builder.HasIndex(x => x.IsFlagged)
               .HasDatabaseName("IX_ExtractedElements_IsFlagged");
    }
}
