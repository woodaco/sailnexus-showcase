using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data.Mappings.Extraction;

public class TruncationPolicyMap : IEntityTypeConfiguration<TruncationPolicy>
{
    public void Configure(EntityTypeBuilder<TruncationPolicy> builder)
    {
        builder.ToTable("TruncationPolicies");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(1000);

        builder.Property(x => x.PreserveBeginning).IsRequired().HasDefaultValue(true);
        builder.Property(x => x.PreserveEnding).IsRequired().HasDefaultValue(true);

        builder.Property(x => x.BeginningRatio).IsRequired().HasPrecision(5, 4).HasDefaultValue(0.8m);
        builder.Property(x => x.EndingRatio).IsRequired().HasPrecision(5, 4).HasDefaultValue(0.2m);

        builder.Property(x => x.SafetyMarginTokens).IsRequired().HasDefaultValue(256);
        builder.Property(x => x.TruncationMarker).IsRequired().HasMaxLength(500);

        builder.Property(x => x.CreatedAt).IsRequired();
        builder.Property(x => x.UpdatedAt).IsRequired();

        builder.HasIndex(x => x.Name).IsUnique().HasDatabaseName("IX_TruncationPolicies_Name");
    }
}
