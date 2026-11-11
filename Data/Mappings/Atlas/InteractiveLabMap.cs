using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class InteractiveLabMap : IEntityTypeConfiguration<InteractiveLab>
{
    public void Configure(EntityTypeBuilder<InteractiveLab> builder)
    {
        builder.ToTable("Atlas_InteractiveLabs");

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedOnAdd();

        builder.Property(l => l.Slug).IsRequired().HasMaxLength(128);
        builder.Property(l => l.Title).IsRequired().HasMaxLength(256);
        builder.Property(l => l.Description).HasMaxLength(2000);
        builder.Property(l => l.HeroImageUrl).HasMaxLength(1024);
        builder.Property(l => l.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // ConfigJson is nvarchar(max) by default — lab-specific payloads
        // may include scenario banks or knot lists that exceed 4000 chars.

        builder.HasOne(l => l.Pillar)
            .WithMany()
            .HasForeignKey(l => l.PillarId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(l => l.Slug)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_InteractiveLabs_Slug");

        builder.HasIndex(l => l.Kind)
            .HasDatabaseName("IX_Atlas_InteractiveLabs_Kind");
    }
}
