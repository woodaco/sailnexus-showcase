using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Analytics;

namespace SailNexus.Data.Mappings.Analytics;

public class SemanticSearchEventMap : IEntityTypeConfiguration<SemanticSearchEvent>
{
    public void Configure(EntityTypeBuilder<SemanticSearchEvent> builder)
    {
        builder.ToTable("SemanticSearchEvents");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.Query).IsRequired().HasMaxLength(500);
        builder.Property(e => e.ExtractedFiltersJson).HasColumnType("nvarchar(max)");
        builder.Property(e => e.SemanticWeight).HasPrecision(4, 3);
        builder.Property(e => e.SessionId).HasMaxLength(64);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Dashboard query indexes:
        //  - CreatedAt desc: "search metrics in last N days" time-window queries
        //  - UserId: per-user search history
        //  - ClickedBoatId IS NOT NULL: feedback-loop sync job looks up rows with clicks
        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("IX_SemanticSearchEvents_CreatedAt");

        builder.HasIndex(e => e.UserId)
            .HasDatabaseName("IX_SemanticSearchEvents_UserId");

        builder.HasIndex(e => e.ClickedBoatId)
            .HasDatabaseName("IX_SemanticSearchEvents_ClickedBoatId")
            .HasFilter("[ClickedBoatId] IS NOT NULL");

        // Filtered index for zero-result rate dashboard query
        builder.HasIndex(e => new { e.ZeroResults, e.CreatedAt })
            .HasDatabaseName("IX_SemanticSearchEvents_ZeroResults_CreatedAt")
            .HasFilter("[ZeroResults] = 1");
    }
}
