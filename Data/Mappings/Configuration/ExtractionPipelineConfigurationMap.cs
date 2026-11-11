using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Configuration;

namespace SailNexus.Data.Mappings.Configuration;

public class ExtractionPipelineConfigurationMap : IEntityTypeConfiguration<ExtractionPipelineConfiguration>
{
    public void Configure(EntityTypeBuilder<ExtractionPipelineConfiguration> builder)
    {
        builder.ToTable("ExtractionPipelineConfigurations", tb =>
            tb.HasCheckConstraint("CK_ExtractionPipelineConfig_SingleRow", "Id = 1"));

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.ContextTokenBudget).HasDefaultValue(15000);
        builder.Property(e => e.OutputTokenBudget).HasDefaultValue(4000);
        builder.Property(e => e.PromptReservationTokens).HasDefaultValue(1000);
        builder.Property(e => e.MaxListingsPerExtraction).HasDefaultValue(50);

        builder.Property(e => e.QualityScoreAutoApprove)
            .HasPrecision(5, 4)
            .HasDefaultValue(0.9m);
        builder.Property(e => e.ConfidenceScoreAutoApprove)
            .HasPrecision(5, 4)
            .HasDefaultValue(0.85m);

        builder.Property(e => e.UpdatedAt).HasDefaultValueSql("GETUTCDATE()");
    }
}
