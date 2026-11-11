using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SailNexus.Models.Listings;
using SailNexus.Services.Extraction;

namespace SailNexus.Data.Mappings.Listings;

public class BoatListingMap : IEntityTypeConfiguration<BoatListing>
{
    public void Configure(EntityTypeBuilder<BoatListing> builder)
    {
        // Table configuration
        builder.ToTable("BoatListings");

        // Primary key
        builder.HasKey(bl => bl.Id);
        builder.Property(bl => bl.Id).ValueGeneratedOnAdd();

        // Required properties
        builder.Property(bl => bl.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(bl => bl.SourceUrl)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(bl => bl.Source)
            .IsRequired()
            .HasMaxLength(100);

        // Optional string properties with lengths
        builder.Property(bl => bl.ExternalListingId).HasMaxLength(50);
        builder.Property(bl => bl.HIN).HasMaxLength(17);
        builder.Property(bl => bl.NormalizedHIN).HasMaxLength(17);
        builder.Property(bl => bl.NormalizedSourceUrl).HasMaxLength(500);
        builder.Property(bl => bl.Make).HasMaxLength(100);
        builder.Property(bl => bl.Model).HasMaxLength(100);
        builder.Property(bl => bl.Currency).HasMaxLength(10);
        builder.Property(bl => bl.BoatType).HasMaxLength(50);
        builder.Property(bl => bl.MainImageUrl).HasMaxLength(500);
        builder.Property(bl => bl.EngineType).HasMaxLength(100);
        builder.Property(bl => bl.EngineMake).HasMaxLength(100);
        builder.Property(bl => bl.HullMaterial).HasMaxLength(200);
        builder.Property(bl => bl.HullConfiguration).HasMaxLength(50);
        builder.Property(bl => bl.KeelType).HasMaxLength(50);
        builder.Property(bl => bl.RigType).HasMaxLength(50);
        builder.Property(bl => bl.City).HasMaxLength(100);
        builder.Property(bl => bl.State).HasMaxLength(50);
        builder.Property(bl => bl.Country).HasMaxLength(50);
        builder.Property(bl => bl.Condition).HasMaxLength(50);
        builder.Property(bl => bl.Surveyor).HasMaxLength(100);
        builder.Property(bl => bl.BrokerName).HasMaxLength(100);
        builder.Property(bl => bl.BrokerCompany).HasMaxLength(100);
        builder.Property(bl => bl.BrokerPhone).HasMaxLength(15);
        builder.Property(bl => bl.BrokerEmail).HasMaxLength(100);
        builder.Property(bl => bl.SellerType);
        builder.Property(bl => bl.SourcePlatform).HasMaxLength(100);
        builder.Property(bl => bl.ExternalUrl).HasMaxLength(500);
        builder.Property(bl => bl.SourceId).HasMaxLength(100);

        // Decimal properties with precision
        builder.Property(bl => bl.Price).HasPrecision(18, 2);
        builder.Property(bl => bl.LengthOverall).HasPrecision(8, 2);
        builder.Property(bl => bl.Beam).HasPrecision(8, 2);
        builder.Property(bl => bl.Draft).HasPrecision(8, 2);
        builder.Property(bl => bl.Displacement).HasPrecision(10, 2);
        builder.Property(bl => bl.MainsailArea).HasPrecision(8, 2);
        builder.Property(bl => bl.JibArea).HasPrecision(8, 2);
        builder.Property(bl => bl.TotalSailArea).HasPrecision(8, 2);
        builder.Property(bl => bl.FuelCapacity).HasPrecision(8, 2);
        builder.Property(bl => bl.WaterCapacity).HasPrecision(8, 2);
        builder.Property(bl => bl.HoldingTankCapacity).HasPrecision(8, 2);
        builder.Property(bl => bl.Latitude).HasPrecision(10, 7);
        builder.Property(bl => bl.Longitude).HasPrecision(10, 7);
        builder.Property(bl => bl.ConfidenceScore).HasPrecision(3, 2).HasDefaultValue(0.5m);
        builder.Property(bl => bl.DealScore).HasPrecision(5, 2); // 0-100 deal scoring

        // Equipment / Electronics / Safety are stored as a JSON array of strings
        // in a single nvarchar(max) column. The converter is tolerant of legacy
        // shapes (description-wrapped objects, CSV, scalars) so rows written by
        // previous scrapes keep deserializing while the one-shot backfill runs.
        var featureListConverter = new ValueConverter<List<string>?, string?>(
            v => BoatFeatureListSerializer.Serialize(v),
            v => BoatFeatureListSerializer.Deserialize(v));

        var featureListComparer = new ValueComparer<List<string>?>(
            (a, b) => (a == null && b == null)
                || (a != null && b != null && a.SequenceEqual(b)),
            v => v == null
                ? 0
                : v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
            v => v == null ? null : v.ToList());

        builder.Property(bl => bl.Equipment)
            .HasColumnType("nvarchar(max)")
            .HasConversion(featureListConverter)
            .Metadata.SetValueComparer(featureListComparer);

        builder.Property(bl => bl.Electronics)
            .HasColumnType("nvarchar(max)")
            .HasConversion(featureListConverter)
            .Metadata.SetValueComparer(featureListComparer);

        builder.Property(bl => bl.Safety)
            .HasColumnType("nvarchar(max)")
            .HasConversion(featureListConverter)
            .Metadata.SetValueComparer(featureListComparer);

        // AI Analysis Persistence fields — per-component JSON columns
        builder.Property(bl => bl.ConditionAnalysisJson).HasColumnType("nvarchar(max)");
        builder.Property(bl => bl.MarketAnalysisJson).HasColumnType("nvarchar(max)");
        builder.Property(bl => bl.NegotiationAnalysisJson).HasColumnType("nvarchar(max)");
        builder.Property(bl => bl.AuthenticityAnalysisJson).HasColumnType("nvarchar(max)");

        builder.Property(bl => bl.ConditionScore).HasPrecision(5, 2);
        builder.Property(bl => bl.MarketPosition);
        builder.Property(bl => bl.AuthenticityScore).HasPrecision(5, 2);

        builder.Property(bl => bl.AnalysisStatus)
            .HasMaxLength(32)
            .HasDefaultValue(nameof(SailNexus.DTOs.Boats.Analysis.AnalysisStatus.NeverAnalyzed))
            .IsRequired();

        builder.Property(bl => bl.LastAnalysisErrorMessage).HasMaxLength(500);
        builder.Property(bl => bl.AnalysisFailureCount).HasDefaultValue(0);

        // Sweep job uses AnalysisStatus + component timestamps to find stale listings.

        // Watch rescrape tracking
        builder.Property(bl => bl.WatcherCount).HasDefaultValue(0);

        // Default values
        builder.Property(bl => bl.FirstSeenDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(bl => bl.LastSeenDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(bl => bl.LastUpdatedDate).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(bl => bl.IsActive).HasDefaultValue(true);
        builder.Property(bl => bl.IsDeleted).HasDefaultValue(false);

        // Ignore computed properties
        builder.Ignore(bl => bl.ImageCount);


        builder.Ignore(bl => bl.PricePerFoot);
        builder.Ignore(bl => bl.DisplacementToLengthRatio);
        builder.Ignore(bl => bl.EffectiveMake);
        builder.Ignore(bl => bl.EffectiveModel);
        builder.Ignore(bl => bl.EffectiveDesigner);
        builder.Ignore(bl => bl.EffectiveBuilder);
        builder.Ignore(bl => bl.EffectiveComfortRatio);
        builder.Ignore(bl => bl.EffectiveCapsizeScreening);
        builder.Ignore(bl => bl.EffectiveHullSpeed);
        builder.Ignore(bl => bl.EffectiveHullType);
        builder.Ignore(bl => bl.EffectiveRigType);
        builder.Ignore(bl => bl.EffectiveYearIntroduced);
        builder.Ignore(bl => bl.EffectiveYearDiscontinued);


        builder.Ignore(bl => bl.Location);
        builder.Ignore(bl => bl.Sails);



        // Foreign key relationships
        builder.HasOne(bl => bl.Boat)
            .WithMany(b => b.Listings)
            .HasForeignKey(bl => bl.BoatId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(bl => bl.Broker)
            .WithMany()
            .HasForeignKey(bl => bl.BrokerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(bl => bl.Marina)
            .WithMany()
            .HasForeignKey(bl => bl.MarinaId)
            .OnDelete(DeleteBehavior.Restrict);

        // Geographic region relationship (nullable)
        builder.HasOne(bl => bl.GeographicRegion)
            .WithMany()
            .HasForeignKey(bl => bl.GeographicRegionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Extraction pipeline capture relationship
        builder.HasOne(bl => bl.ExtractionPipelineCapture)
            .WithMany()
            .HasForeignKey(bl => bl.ExtractionPipelineCaptureId)
            .OnDelete(DeleteBehavior.SetNull);

        // User submission relationships
        // Using NoAction to avoid cascade path conflicts with other User relationships
        builder.HasOne(bl => bl.SubmittedByUser)
            .WithMany(u => u.SubmittedListings)
            .HasForeignKey(bl => bl.SubmittedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(bl => bl.ApprovedByUser)
            .WithMany()
            .HasForeignKey(bl => bl.ApprovedByUserId)
            .OnDelete(DeleteBehavior.NoAction);

        // User submission properties
        builder.Property(bl => bl.SubmissionStatus).HasMaxLength(20).HasDefaultValue("Approved");
        builder.Property(bl => bl.ModerationNotes).HasMaxLength(1000);
        builder.Property(bl => bl.ContactName).HasMaxLength(100);
        builder.Property(bl => bl.ContactEmail).HasMaxLength(100);
        builder.Property(bl => bl.ContactPhone).HasMaxLength(20);
        builder.Property(bl => bl.IsUserSubmitted).HasDefaultValue(false);
        builder.Property(bl => bl.ShowContactPublicly).HasDefaultValue(true);

        builder.Property(bl => bl.RowVersion).IsRowVersion();

        // Enrichment tracking properties
        builder.Property(bl => bl.IsEnriched).HasDefaultValue(false);
        builder.Property(bl => bl.EnrichmentSource).HasMaxLength(100);
        builder.Property(bl => bl.Designer).HasMaxLength(200);

        // Semantic indexing tracking properties
        builder.Property(bl => bl.IndexVersion).HasMaxLength(100);
        builder.Property(bl => bl.IndexFailureCount).HasDefaultValue(0);

        // Collection relationships
        builder.HasMany(bl => bl.PriceHistories)
            .WithOne(ph => ph.BoatListing)
            .HasForeignKey(ph => ph.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(bl => bl.Images)
            .WithOne(li => li.BoatListing)
            .HasForeignKey(li => li.BoatListingId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(bl => bl.UserFavorites)
            .WithOne(uf => uf.BoatListing)
            .HasForeignKey(uf => uf.BoatListingId)
            .OnDelete(DeleteBehavior.Restrict);


        // Indexes for performance
        builder.HasIndex(bl => bl.Source)
            .HasDatabaseName("IX_BoatListings_Source");

        builder.HasIndex(bl => bl.ExternalListingId)
            .HasDatabaseName("IX_BoatListings_ExternalListingId");

        builder.HasIndex(bl => new { bl.Source, bl.ExternalListingId })
            .HasDatabaseName("IX_BoatListings_Source_ExternalListingId")
            .IsUnique();

        builder.HasIndex(bl => bl.BoatId)
            .HasDatabaseName("IX_BoatListings_BoatId");

        builder.HasIndex(bl => new { bl.Make, bl.Model })
            .HasDatabaseName("IX_BoatListings_Make_Model");

        // Fuzzy matching composite index for year/make/model lookups
        builder.HasIndex(bl => new { bl.Year, bl.Make, bl.Model })
            .HasDatabaseName("IX_BoatListings_Year_Make_Model");

        // HIN index for cross-source deduplication - strongest identifier
        builder.HasIndex(bl => bl.NormalizedHIN)
            .HasDatabaseName("IX_BoatListings_NormalizedHIN")
            .HasFilter("[NormalizedHIN] IS NOT NULL");

        // Normalized URL unique constraint for URL-based deduplication
        builder.HasIndex(bl => bl.NormalizedSourceUrl)
            .HasDatabaseName("IX_BoatListings_NormalizedSourceUrl")
            .IsUnique()
            .HasFilter("[NormalizedSourceUrl] IS NOT NULL");

        // Index on SourceUrl for upsert lookups (GetByUrlAsync)
        builder.HasIndex(bl => bl.SourceUrl)
            .HasDatabaseName("IX_BoatListings_SourceUrl");

        builder.HasIndex(bl => bl.Price)
            .HasDatabaseName("IX_BoatListings_Price");

        builder.HasIndex(bl => bl.LengthOverall)
            .HasDatabaseName("IX_BoatListings_LengthOverall");

        builder.HasIndex(bl => bl.Year)
            .HasDatabaseName("IX_BoatListings_Year");

        builder.HasIndex(bl => new { bl.City, bl.State })
            .HasDatabaseName("IX_BoatListings_City_State");

        builder.HasIndex(bl => bl.IsActive)
            .HasDatabaseName("IX_BoatListings_IsActive")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(bl => bl.IsDeleted)
            .HasDatabaseName("IX_BoatListings_IsDeleted")
            .HasFilter("[IsDeleted] = 0");

        builder.HasIndex(bl => bl.FirstSeenDate)
            .HasDatabaseName("IX_BoatListings_FirstSeenDate");

        builder.HasIndex(bl => bl.LastSeenDate)
            .HasDatabaseName("IX_BoatListings_LastSeenDate");

        builder.HasIndex(bl => bl.BrokerId)
            .HasDatabaseName("IX_BoatListings_BrokerId");

        builder.HasIndex(bl => bl.MarinaId)
            .HasDatabaseName("IX_BoatListings_MarinaId");

        builder.HasIndex(bl => bl.GeographicRegionId)
            .HasDatabaseName("IX_BoatListings_GeographicRegionId");

        // Composite index for common searches
        builder.HasIndex(bl => new { bl.IsActive, bl.IsDeleted, bl.Price })
            .HasDatabaseName("IX_BoatListings_Active_NotDeleted_Price")
            .HasFilter("[IsActive] = 1 AND [IsDeleted] = 0");

        // User submission indexes
        builder.HasIndex(bl => bl.SubmittedByUserId)
            .HasDatabaseName("IX_BoatListings_SubmittedByUserId");

        builder.HasIndex(bl => bl.ApprovedByUserId)
            .HasDatabaseName("IX_BoatListings_ApprovedByUserId");

        builder.HasIndex(bl => bl.ExtractionPipelineCaptureId)
            .HasDatabaseName("IX_BoatListings_ExtractionPipelineCaptureId");

        builder.HasIndex(bl => bl.IsUserSubmitted)
            .HasDatabaseName("IX_BoatListings_IsUserSubmitted");

        builder.HasIndex(bl => bl.SubmissionStatus)
            .HasDatabaseName("IX_BoatListings_SubmissionStatus");

        // Index for moderation queue (pending user submissions)
        builder.HasIndex(bl => new { bl.IsUserSubmitted, bl.SubmissionStatus })
            .HasDatabaseName("IX_BoatListings_UserSubmission_Status")
            .HasFilter("[IsUserSubmitted] = 1");

        // AI Analysis Persistence indexes
        builder.HasIndex(bl => new { bl.AnalysisStatus, bl.AnalysisBatchId })
            .HasDatabaseName("IX_BoatListings_AnalysisStatus_BatchId");

        // Watch rescrape scheduling index
        builder.HasIndex(bl => bl.NextWatchScrapeAt)
            .HasDatabaseName("IX_BoatListings_NextWatchScrapeAt")
            .HasFilter("[NextWatchScrapeAt] IS NOT NULL AND [IsActive] = 1 AND [IsDeleted] = 0");

        // Enrichment tracking indexes
        builder.HasIndex(bl => bl.IsEnriched)
            .HasDatabaseName("IX_BoatListings_IsEnriched");

        builder.HasIndex(bl => bl.EnrichmentRequestId)
            .HasDatabaseName("IX_BoatListings_EnrichmentRequestId");

        // Composite index for finding listings needing enrichment
        builder.HasIndex(bl => new { bl.IsActive, bl.IsEnriched })
            .HasDatabaseName("IX_BoatListings_Active_Enrichment")
            .HasFilter("[IsActive] = 1 AND [IsDeleted] = 0 AND [IsEnriched] = 0");

        // Semantic indexing reconcile index - finds active listings that are unindexed or stale
        builder.HasIndex(bl => new { bl.IsActive, bl.IsDeleted, bl.LastIndexedAt })
            .HasDatabaseName("IX_BoatListings_Active_LastIndexedAt")
            .HasFilter("[IsActive] = 1 AND [IsDeleted] = 0");
    }
}
