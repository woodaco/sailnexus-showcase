#nullable enable
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SailNexus.Models.Enrichment;

namespace SailNexus.Data.Mappings.Enrichment;

public class ApprovedBoatMappingMap : IEntityTypeConfiguration<ApprovedBoatMapping>
{
    public void Configure(EntityTypeBuilder<ApprovedBoatMapping> builder)
    {
        builder.ToTable("ApprovedBoatMappings");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
               .ValueGeneratedOnAdd();

        // Lookup key (normalized)
        builder.Property(x => x.MakeNormalized)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.ModelNormalized)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.LookupKey)
               .IsRequired()
               .HasMaxLength(250);

        // Original values
        builder.Property(x => x.MakeOriginal)
               .IsRequired()
               .HasMaxLength(100);

        builder.Property(x => x.ModelOriginal)
               .IsRequired()
               .HasMaxLength(100);

        // Mapping target
        builder.Property(x => x.SailboatDataUrl)
               .IsRequired()
               .HasMaxLength(500);

        builder.Property(x => x.SailboatDataSlug)
               .HasMaxLength(200);

        builder.Property(x => x.SailboatDataName)
               .HasMaxLength(200);

        // Cached specs
        builder.Property(x => x.CachedSpecsJson)
               .HasColumnType("nvarchar(max)");

        builder.Property(x => x.SpecsCacheHours)
               .IsRequired()
               .HasDefaultValue(720); // 30 days

        // Confidence & verification
        builder.Property(x => x.ConfidenceScore)
               .IsRequired()
               .HasPrecision(5, 4);

        builder.Property(x => x.IsVerified)
               .IsRequired()
               .HasDefaultValue(false);

        builder.Property(x => x.IsActive)
               .IsRequired()
               .HasDefaultValue(true);

        // Usage stats
        builder.Property(x => x.TimesUsed)
               .IsRequired()
               .HasDefaultValue(0);

        // Audit trail
        builder.Property(x => x.CreatedAt)
               .IsRequired();

        builder.Property(x => x.UpdatedAt)
               .IsRequired();

        builder.Property(x => x.Notes)
               .HasMaxLength(1000);

        builder.Property(x => x.CreationMethod)
               .HasMaxLength(50)
               .HasDefaultValue("moderator_approved");

        // Indexes - LookupKey is the primary search index
        builder.HasIndex(x => x.LookupKey)
               .HasDatabaseName("IX_ApprovedBoatMappings_LookupKey")
               .IsUnique();

        builder.HasIndex(x => new { x.MakeNormalized, x.ModelNormalized })
               .HasDatabaseName("IX_ApprovedBoatMappings_Make_Model");

        builder.HasIndex(x => x.SailboatDataUrl)
               .HasDatabaseName("IX_ApprovedBoatMappings_SailboatDataUrl");

        builder.HasIndex(x => x.IsActive)
               .HasDatabaseName("IX_ApprovedBoatMappings_IsActive");

        builder.HasIndex(x => x.TimesUsed)
               .HasDatabaseName("IX_ApprovedBoatMappings_TimesUsed");

        builder.HasIndex(x => x.CreatedAt)
               .HasDatabaseName("IX_ApprovedBoatMappings_CreatedAt");

        // Relationships
        builder.HasOne(x => x.CreatedByUser)
               .WithMany()
               .HasForeignKey(x => x.CreatedByUserId)
               .OnDelete(DeleteBehavior.SetNull);

    }
}
