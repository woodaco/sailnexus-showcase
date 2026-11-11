using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class GlossaryTermMap : IEntityTypeConfiguration<GlossaryTerm>
{
    public void Configure(EntityTypeBuilder<GlossaryTerm> builder)
    {
        builder.ToTable("Atlas_GlossaryTerms");

        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).ValueGeneratedOnAdd();

        builder.Property(g => g.Slug).IsRequired().HasMaxLength(128);
        builder.Property(g => g.Term).IsRequired().HasMaxLength(128);
        builder.Property(g => g.Pronunciation).HasMaxLength(128);
        builder.Property(g => g.ShortDefinition).IsRequired().HasMaxLength(512);
        builder.Property(g => g.LongDefinition).HasMaxLength(4000);
        builder.Property(g => g.AliasesJson).HasMaxLength(1024);
        builder.Property(g => g.ImageUrl).HasMaxLength(1024);
        builder.Property(g => g.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        builder.HasOne(g => g.LinkedCodexEntry)
            .WithMany()
            .HasForeignKey(g => g.LinkedCodexEntryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(g => g.PrimaryPillar)
            .WithMany()
            .HasForeignKey(g => g.PrimaryPillarId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(g => g.Slug)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_GlossaryTerms_Slug");

        builder.HasIndex(g => g.Term)
            .HasDatabaseName("IX_Atlas_GlossaryTerms_Term");
    }
}
