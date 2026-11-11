using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Atlas;

namespace SailNexus.Data.Mappings.Atlas;

public class AtlasAuthoringJobMap : IEntityTypeConfiguration<AtlasAuthoringJob>
{
    public void Configure(EntityTypeBuilder<AtlasAuthoringJob> builder)
    {
        builder.ToTable("Atlas_AuthoringJobs");

        builder.HasKey(j => j.Id);
        builder.Property(j => j.Id).ValueGeneratedOnAdd();

        builder.Property(j => j.SourceReference).IsRequired().HasMaxLength(1024);
        builder.Property(j => j.TargetPillarSlug).HasMaxLength(64);
        builder.Property(j => j.TargetTopicSlug).HasMaxLength(64);
        builder.Property(j => j.DraftTitle).HasMaxLength(256);
        builder.Property(j => j.DraftSummary).HasMaxLength(1024);
        builder.Property(j => j.DraftTagsJson).HasMaxLength(2048);
        builder.Property(j => j.ErrorMessage).HasMaxLength(4000);
        builder.Property(j => j.ReviewNotes).HasMaxLength(2000);
        builder.Property(j => j.CreatedDate).HasDefaultValueSql("GETUTCDATE()");
        // RawText and DraftBodyMdx are nvarchar(max).

        builder.HasOne(j => j.ResultingCodexEntry)
            .WithMany()
            .HasForeignKey(j => j.ResultingCodexEntryId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(j => j.Status)
            .HasDatabaseName("IX_Atlas_AuthoringJobs_Status");

        builder.HasIndex(j => j.Source)
            .HasDatabaseName("IX_Atlas_AuthoringJobs_Source");
    }
}
