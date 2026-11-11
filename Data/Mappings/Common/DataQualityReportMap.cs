using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.DataQuality;

namespace SailNexus.Data.Mappings.Common;

public class DataQualityReportMap : IEntityTypeConfiguration<DataQualityReport>
{
    public void Configure(EntityTypeBuilder<DataQualityReport> builder)
    {
        builder.ToTable("DataQualityReports");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.ListingId).IsRequired();

        builder.Property(e => e.ListingTitle)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(e => e.Source)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.ValidationDate).IsRequired();

        var stringListComparer = new ValueComparer<List<string>>(
            (c1, c2) => c1!.SequenceEqual(c2!),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToList());

        // Store Issues as JSON
        builder.Property(e => e.Issues)
            .HasConversion(
                v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>())
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(stringListComparer);

        // Store Suggestions as JSON
        builder.Property(e => e.Suggestions)
            .HasConversion(
                v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>())
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(stringListComparer);

        builder.Property(e => e.QualityScore).IsRequired();
        builder.Property(e => e.PassesValidation).HasDefaultValue(false);

        var detailedIssuesComparer = new ValueComparer<List<DataQualityIssue>>(
            (c1, c2) => System.Text.Json.JsonSerializer.Serialize(c1, (System.Text.Json.JsonSerializerOptions?)null) ==
                        System.Text.Json.JsonSerializer.Serialize(c2, (System.Text.Json.JsonSerializerOptions?)null),
            c => System.Text.Json.JsonSerializer.Serialize(c, (System.Text.Json.JsonSerializerOptions?)null).GetHashCode(),
            c => System.Text.Json.JsonSerializer.Deserialize<List<DataQualityIssue>>(
                System.Text.Json.JsonSerializer.Serialize(c, (System.Text.Json.JsonSerializerOptions?)null),
                (System.Text.Json.JsonSerializerOptions?)null)!);

        // Store DetailedIssues as JSON
        builder.Property(e => e.DetailedIssues)
            .HasConversion(
                v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                v => System.Text.Json.JsonSerializer.Deserialize<List<DataQualityIssue>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<DataQualityIssue>())
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(detailedIssuesComparer);

        // Indexes
        builder.HasIndex(e => e.ListingId)
            .HasDatabaseName("IX_DataQualityReports_ListingId");

        builder.HasIndex(e => e.ValidationDate)
            .HasDatabaseName("IX_DataQualityReports_ValidationDate");

        builder.HasIndex(e => e.QualityScore)
            .HasDatabaseName("IX_DataQualityReports_QualityScore");

        builder.HasIndex(e => e.PassesValidation)
            .HasDatabaseName("IX_DataQualityReports_PassesValidation");

        builder.HasIndex(e => e.Source)
            .HasDatabaseName("IX_DataQualityReports_Source");

        builder.HasIndex(e => new { e.ListingId, e.ValidationDate })
            .HasDatabaseName("IX_DataQualityReports_ListingId_ValidationDate")
            .IsDescending(false, true);
    }
}
