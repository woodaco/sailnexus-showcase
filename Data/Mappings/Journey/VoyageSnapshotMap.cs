using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Journey;

namespace SailNexus.Data.Mappings.Journey;

public class VoyageSnapshotMap : IEntityTypeConfiguration<VoyageSnapshot>
{
    public void Configure(EntityTypeBuilder<VoyageSnapshot> builder)
    {
        builder.ToTable("VoyageSnapshots");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.Token).IsRequired().HasMaxLength(64);
        builder.Property(e => e.AspNetUserId).IsRequired().HasMaxLength(450);
        builder.Property(e => e.DisplayName).HasMaxLength(200);

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(e => e.ExpiresAt).IsRequired();
        builder.Property(e => e.ViewCount).HasDefaultValue(0);

        builder.Property(e => e.PayloadJson).IsRequired().HasColumnType("nvarchar(max)");

        builder.HasIndex(e => e.Token).IsUnique().HasDatabaseName("IX_VoyageSnapshots_Token");
        builder.HasIndex(e => e.AspNetUserId).HasDatabaseName("IX_VoyageSnapshots_AspNetUserId");
        builder.HasIndex(e => e.ExpiresAt).HasDatabaseName("IX_VoyageSnapshots_ExpiresAt");
    }
}
