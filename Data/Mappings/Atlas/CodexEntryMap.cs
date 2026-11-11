using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class CodexEntryMap : IEntityTypeConfiguration<CodexEntry>
{
    public void Configure(EntityTypeBuilder<CodexEntry> builder)
    {
        builder.ToTable("Atlas_CodexEntries");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.Slug).IsRequired().HasMaxLength(128);
        builder.Property(e => e.Title).IsRequired().HasMaxLength(256);
        builder.Property(e => e.Subtitle).HasMaxLength(512);
        builder.Property(e => e.Summary).IsRequired().HasMaxLength(1024);

        // Body is MDX; size generously. nvarchar(max) in SQL Server.
        builder.Property(e => e.BodyMdx).IsRequired();

        builder.Property(e => e.HeroImageUrl).HasMaxLength(1024);
        builder.Property(e => e.HeroImageAttribution).HasMaxLength(512);

        builder.Property(e => e.TagsJson).HasMaxLength(2048);
        builder.Property(e => e.PrerequisiteSlugsJson).HasMaxLength(2048);
        builder.Property(e => e.RelatedEntrySlugsJson).HasMaxLength(2048);
        builder.Property(e => e.BoatAnchorSpecsJson).HasMaxLength(2048);

        // Citations can be long (nvarchar(max)).
        builder.Property(e => e.SourceCitationsJson);

        builder.Property(e => e.ContentHash).HasMaxLength(128);
        builder.Property(e => e.IndexVersion).HasMaxLength(128);

        builder.Property(e => e.CreatedDate).HasDefaultValueSql("GETUTCDATE()");

        // Relationships — DeleteBehavior.Restrict prevents cascade cycles
        // through Pillar → Topic → CodexEntry (EF would otherwise complain).
        builder.HasOne(e => e.Pillar)
            .WithMany(p => p.CodexEntries)
            .HasForeignKey(e => e.PillarId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Topic)
            .WithMany(t => t.CodexEntries)
            .HasForeignKey(e => e.TopicId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.InteractiveLab)
            .WithMany()
            .HasForeignKey(e => e.InteractiveLabId)
            .OnDelete(DeleteBehavior.SetNull);

        // Indexes
        builder.HasIndex(e => e.Slug)
            .IsUnique()
            .HasDatabaseName("IX_Atlas_CodexEntries_Slug");

        builder.HasIndex(e => e.PillarId)
            .HasDatabaseName("IX_Atlas_CodexEntries_PillarId");

        builder.HasIndex(e => e.TopicId)
            .HasDatabaseName("IX_Atlas_CodexEntries_TopicId");

        builder.HasIndex(e => e.Status)
            .HasDatabaseName("IX_Atlas_CodexEntries_Status");

        builder.HasIndex(e => e.LastIndexedAt)
            .HasDatabaseName("IX_Atlas_CodexEntries_LastIndexedAt");

        builder.HasIndex(e => new { e.Status, e.PillarId, e.Difficulty })
            .HasDatabaseName("IX_Atlas_CodexEntries_Status_Pillar_Difficulty");
    }
}
