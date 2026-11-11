using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Listings;

namespace SailNexus.Data.Mappings.Boats;

public class SurveyReportMap : IEntityTypeConfiguration<SurveyReport>
{
    public void Configure(EntityTypeBuilder<SurveyReport> builder)
    {
        builder.ToTable("SurveyReports");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.Property(e => e.SurveyDate).IsRequired();

        builder.Property(e => e.SurveyType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.SurveyorName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.SurveyorCompany)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.SurveyorLicense)
            .HasMaxLength(100);

        builder.Property(e => e.EstimatedValue)
            .HasPrecision(18, 2);

        builder.Property(e => e.ReplacementValue)
            .HasPrecision(18, 2);

        // Condition scores with precision
        builder.Property(e => e.OverallCondition).HasPrecision(5, 2);
        builder.Property(e => e.HullCondition).HasPrecision(5, 2);
        builder.Property(e => e.EngineCondition).HasPrecision(5, 2);
        builder.Property(e => e.ElectricalCondition).HasPrecision(5, 2);
        builder.Property(e => e.PlumbingCondition).HasPrecision(5, 2);
        builder.Property(e => e.SailsRiggingCondition).HasPrecision(5, 2);

        builder.Property(e => e.SummaryFindings)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.RecommendationsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.DeficienciesJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.ReportFilePath).HasMaxLength(500);

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Ignore computed properties
        builder.Ignore(e => e.Recommendations);
        builder.Ignore(e => e.Deficiencies);

        // Relationships
        builder.HasOne(e => e.Boat)
            .WithMany()
            .HasForeignKey(e => e.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_SurveyReports_BoatId");

        builder.HasIndex(e => e.SurveyDate)
            .HasDatabaseName("IX_SurveyReports_SurveyDate");

        builder.HasIndex(e => e.SurveyType)
            .HasDatabaseName("IX_SurveyReports_SurveyType");

        builder.HasIndex(e => e.OverallCondition)
            .HasDatabaseName("IX_SurveyReports_OverallCondition");

        builder.HasIndex(e => new { e.BoatId, e.SurveyDate })
            .HasDatabaseName("IX_SurveyReports_BoatId_SurveyDate")
            .IsDescending(false, true);
    }
}
