using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class EnumMappingMap : IEntityTypeConfiguration<EnumMapping>
{
    public void Configure(EntityTypeBuilder<EnumMapping> builder)
    {
        builder.ToTable("EnumMappings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.GroupId).IsRequired();
        builder.Property(x => x.RawValue).IsRequired().HasMaxLength(200);
        builder.Property(x => x.CanonicalValue).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Confidence).IsRequired().HasPrecision(5, 4).HasDefaultValue(1.0m);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        // Group FK is configured via the Cascade navigation on EnumMappingGroupMap.
        builder.HasIndex(x => new { x.GroupId, x.RawValue })
            .IsUnique()
            .HasDatabaseName("IX_EnumMappings_GroupId_RawValue");
    }
}
