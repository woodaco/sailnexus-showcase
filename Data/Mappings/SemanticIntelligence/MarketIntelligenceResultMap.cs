using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Data.Mappings.SemanticIntelligence;

public class MarketIntelligenceResultMap : IEntityTypeConfiguration<MarketIntelligenceResult>
{
    public void Configure(EntityTypeBuilder<MarketIntelligenceResult> builder)
    {
        builder.ToTable("MarketIntelligenceResults");
        builder.HasKey(e => e.Id);

        // Decimal precision
        builder.Property(e => e.ConfidenceScore).HasPrecision(5, 4);

        // Configure relationship with scraper run
        builder.HasOne(e => e.ScraperRun)
            .WithMany()
            .HasForeignKey(e => e.ScraperRunId)
            .OnDelete(DeleteBehavior.Restrict);

        // Configure relationship with scraper configuration
        builder.HasOne(e => e.ScraperConfiguration)
            .WithMany()
            .HasForeignKey(e => e.ScraperId)
            .OnDelete(DeleteBehavior.Restrict);

        // Configure market segments collection
        builder.HasMany(e => e.MarketSegments)
            .WithOne(s => s.MarketIntelligenceResult)
            .HasForeignKey(s => s.MarketIntelligenceResultId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
