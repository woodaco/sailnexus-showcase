using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Safety;

namespace SailNexus.Data.Mappings.Safety;

public class SafetyComplianceReportMap : IEntityTypeConfiguration<SafetyComplianceReport>
{
    public void Configure(EntityTypeBuilder<SafetyComplianceReport> builder)
    {
        builder.ToTable("SafetyComplianceReports");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.Property(e => e.InspectionDate).IsRequired();

        builder.Property(e => e.InspectorName)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.InspectionAgency)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.PassedInspection).HasDefaultValue(false);

        var certificatesComparer = new ValueComparer<List<SafetyCertificate>>(
            (c1, c2) => System.Text.Json.JsonSerializer.Serialize(c1, (System.Text.Json.JsonSerializerOptions?)null) ==
                        System.Text.Json.JsonSerializer.Serialize(c2, (System.Text.Json.JsonSerializerOptions?)null),
            c => System.Text.Json.JsonSerializer.Serialize(c, (System.Text.Json.JsonSerializerOptions?)null).GetHashCode(),
            c => System.Text.Json.JsonSerializer.Deserialize<List<SafetyCertificate>>(
                System.Text.Json.JsonSerializer.Serialize(c, (System.Text.Json.JsonSerializerOptions?)null),
                (System.Text.Json.JsonSerializerOptions?)null)!);

        // Store Certificates as JSON
        builder.Property(e => e.Certificates)
            .HasConversion(
                v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                v => System.Text.Json.JsonSerializer.Deserialize<List<SafetyCertificate>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<SafetyCertificate>())
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(certificatesComparer);

        var stringListComparer = new ValueComparer<List<string>>(
            (c1, c2) => c1!.SequenceEqual(c2!),
            c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
            c => c.ToList());

        // Store Deficiencies as JSON
        builder.Property(e => e.Deficiencies)
            .HasConversion(
                v => System.Text.Json.JsonSerializer.Serialize(v, (System.Text.Json.JsonSerializerOptions?)null),
                v => System.Text.Json.JsonSerializer.Deserialize<List<string>>(v, (System.Text.Json.JsonSerializerOptions?)null) ?? new List<string>())
            .HasColumnType("nvarchar(max)")
            .Metadata.SetValueComparer(stringListComparer);

        builder.Property(e => e.Notes)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_SafetyComplianceReports_BoatId");

        builder.HasIndex(e => e.InspectionDate)
            .HasDatabaseName("IX_SafetyComplianceReports_InspectionDate");

        builder.HasIndex(e => e.PassedInspection)
            .HasDatabaseName("IX_SafetyComplianceReports_PassedInspection");

        builder.HasIndex(e => e.NextInspectionDue)
            .HasDatabaseName("IX_SafetyComplianceReports_NextInspectionDue");

        builder.HasIndex(e => new { e.BoatId, e.InspectionDate })
            .HasDatabaseName("IX_SafetyComplianceReports_BoatId_InspectionDate")
            .IsDescending(false, true);
    }
}
