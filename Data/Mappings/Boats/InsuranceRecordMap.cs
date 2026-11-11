using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Boats;

namespace SailNexus.Data.Mappings.Boats;

public class InsuranceRecordMap : IEntityTypeConfiguration<InsuranceRecord>
{
    public void Configure(EntityTypeBuilder<InsuranceRecord> builder)
    {
        builder.ToTable("InsuranceRecords");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedOnAdd();

        builder.Property(e => e.BoatId).IsRequired();

        builder.Property(e => e.InsuranceCompany)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(e => e.PolicyNumber)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.PolicyType)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.CoverageAmount)
            .HasPrecision(18, 2);

        builder.Property(e => e.AnnualPremium)
            .HasPrecision(18, 2);

        builder.Property(e => e.Deductible)
            .HasPrecision(18, 2);

        builder.Property(e => e.PolicyStartDate).IsRequired();
        builder.Property(e => e.PolicyEndDate).IsRequired();

        builder.Property(e => e.CoverageDetailsJson)
            .HasColumnType("nvarchar(max)");

        builder.Property(e => e.AgentName).HasMaxLength(200);
        builder.Property(e => e.AgentPhone).HasMaxLength(100);
        builder.Property(e => e.AgentEmail).HasMaxLength(200);

        builder.Property(e => e.IsActive).HasDefaultValue(true);
        builder.Property(e => e.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

        // Ignore computed property
        builder.Ignore(e => e.CoverageDetails);

        // Relationships
        builder.HasOne(e => e.Boat)
            .WithMany()
            .HasForeignKey(e => e.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        // Indexes
        builder.HasIndex(e => e.BoatId)
            .HasDatabaseName("IX_InsuranceRecords_BoatId");

        builder.HasIndex(e => e.PolicyNumber)
            .HasDatabaseName("IX_InsuranceRecords_PolicyNumber");

        builder.HasIndex(e => e.PolicyEndDate)
            .HasDatabaseName("IX_InsuranceRecords_PolicyEndDate");

        builder.HasIndex(e => e.IsActive)
            .HasDatabaseName("IX_InsuranceRecords_IsActive")
            .HasFilter("[IsActive] = 1");
    }
}
