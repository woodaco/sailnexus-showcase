using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Constants;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Data.Mappings.LlmTemplates;

public class WebsiteAnalysisMap : IEntityTypeConfiguration<WebsiteAnalysis>
{
    public void Configure(EntityTypeBuilder<WebsiteAnalysis> builder)
    {
        builder.ToTable("WebsiteAnalyses");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        builder.Property(x => x.TargetUrl)
               .IsRequired()
               .HasMaxLength(200);

        builder.Property(x => x.Domain)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.WebsiteName)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.WebsiteType)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue("sailboat_marketplace");

        builder.Property(x => x.StructuralAnalysisJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ExtractedSampleDataJson)
               .IsRequired()
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.DetectedTechnologies)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AntiScrapingMeasures)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.PaginationPatterns)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.SearchFormAnalysis)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.AnalysisConfidenceScore)
               .HasPrecision(5, 4)
               .HasDefaultValue(0.0m);

        builder.Property(x => x.DetectedListingCount)
               .HasDefaultValue(0);

        builder.Property(x => x.SuccessfulFieldExtractions)
               .HasDefaultValue(0);

        builder.Property(x => x.TotalFieldAttempts)
               .HasDefaultValue(0);

        builder.Property(x => x.AnalyzedAt)
               .IsRequired()
               .HasDefaultValueSql("GETUTCDATE()");

        builder.Property(x => x.LastReanalyzedAt);

        builder.Property(x => x.LlmModel)
               .IsRequired()
               .HasMaxLength(50)
               .HasDefaultValue(LlmDefaults.ModelName);

        builder.Property(x => x.RequiresReanalysis)
               .HasDefaultValue(false);

        builder.Property(x => x.ReanalysisReason)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.ReanalysisCount)
               .HasDefaultValue(0);

        builder.Property(x => x.AnalyzedBy)
               .HasMaxLength(450);

        builder.Property(x => x.IsJavaScriptHeavy)
               .HasDefaultValue(false);

        builder.Property(x => x.RequiresBrowserRendering)
               .HasDefaultValue(false);

        builder.Property(x => x.HasDynamicContent)
               .HasDefaultValue(false);

        builder.Property(x => x.HasLazyLoading)
               .HasDefaultValue(false);

        builder.Property(x => x.RequiresAuthentication)
               .HasDefaultValue(false);

        builder.Property(x => x.PreferredScrapingMethod)
               .HasMaxLength(50);

        builder.Property(x => x.RecommendedDelayMs)
               .HasDefaultValue(2000);

        builder.Property(x => x.RecommendedRetries)
               .HasDefaultValue(3);

        // ExtractionSuccessRate is a computed property in C# code (NotMapped)
        // No database mapping needed as it's calculated from TotalFieldAttempts and SuccessfulFieldExtractions

        // Indexes
        builder.HasIndex(x => x.TargetUrl)
               .IsUnique()
               .HasDatabaseName("IX_WebsiteAnalyses_TargetUrl");

        builder.HasIndex(x => x.Domain)
               .HasDatabaseName("IX_WebsiteAnalyses_Domain");

        builder.HasIndex(x => x.WebsiteType)
               .HasDatabaseName("IX_WebsiteAnalyses_WebsiteType");

        builder.HasIndex(x => x.AnalyzedAt)
               .HasDatabaseName("IX_WebsiteAnalyses_AnalyzedAt");

        builder.HasIndex(x => x.RequiresReanalysis)
               .HasDatabaseName("IX_WebsiteAnalyses_RequiresReanalysis");

        builder.HasIndex(x => x.AnalysisConfidenceScore)
               .HasDatabaseName("IX_WebsiteAnalyses_AnalysisConfidenceScore");

        builder.HasIndex(x => new { x.Domain, x.AnalyzedAt })
               .HasDatabaseName("IX_WebsiteAnalyses_Domain_AnalyzedAt");

        // Navigation properties
        // W11-6: many-to-many join table needs an explicit cascade per
        // CLAUDE.md "every relationship must set DeleteBehavior". The join
        // rows are pure correlation artifacts — deleting either side
        // should remove the link, never block deletion. Cascade is the
        // right call for both sides of the join.
        builder.HasMany(x => x.GeneratedTemplates)
               .WithMany()
               .UsingEntity<Dictionary<string, object>>(
                   "WebsiteAnalysisLlmTemplates",
                   right => right
                       .HasOne<Models.LlmTemplates.LlmGeneratedTemplate>()
                       .WithMany()
                       .OnDelete(DeleteBehavior.Cascade),
                   left => left
                       .HasOne<Models.LlmTemplates.WebsiteAnalysis>()
                       .WithMany()
                       .OnDelete(DeleteBehavior.Cascade));

        builder.HasMany(x => x.FieldMappings)
               .WithOne(x => x.WebsiteAnalysis)
               .HasForeignKey(x => x.WebsiteAnalysisId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
