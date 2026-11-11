using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.FeatureFlags;

namespace SailNexus.Data.Mappings.FeatureFlags;

public class FeatureFlagStateMap : IEntityTypeConfiguration<FeatureFlagState>
{
    public void Configure(EntityTypeBuilder<FeatureFlagState> builder)
    {
        builder.ToTable("FeatureFlagStates");

        builder.HasKey(e => e.Name);

        builder.Property(e => e.Name)
            .IsRequired()
            .HasMaxLength(128)
            .HasColumnType("nvarchar(128)");

        builder.Property(e => e.Value)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.UpdatedAtUtc)
            .IsRequired()
            .HasColumnType("datetime2")
            .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(e => e.UpdatedByUserId)
            .HasMaxLength(64)
            .HasColumnType("nvarchar(64)");

        builder.Property(e => e.UpdatedByUserName)
            .HasMaxLength(256)
            .HasColumnType("nvarchar(256)");
    }
}
