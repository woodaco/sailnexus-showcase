using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class EnumMappingGroupMap : IEntityTypeConfiguration<EnumMappingGroup>
{
    public void Configure(EntityTypeBuilder<EnumMappingGroup> builder)
    {
        builder.ToTable("EnumMappingGroups");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Description).HasMaxLength(500);
        builder.Property(x => x.CanonicalValuesJson).IsRequired();

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("IX_EnumMappingGroups_Name");

        builder.HasMany(x => x.Mappings)
            .WithOne(m => m.Group)
            .HasForeignKey(m => m.GroupId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
