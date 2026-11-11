using SailNexus.Models.Alerts;
using SailNexus.Models.Analytics;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Listings;

public class BoatListing
{
    public int Id { get; set; }

    [Required]
    [MaxLength(200)]
    public required string Title { get; set; }

    [Required]
    [MaxLength(500)]
    public required string SourceUrl { get; set; }

    [Required]
    [MaxLength(100)]
    public required string Source { get; set; } // YachtWorld, Boats.com, etc.

    [MaxLength(50)]
    public string? ExternalListingId { get; set; }

    /// <summary>
    /// Hull Identification Number - unique physical boat identifier for cross-source deduplication.
    /// HIN is the strongest identifier - if HIN matches, it's the same physical boat regardless of source.
    /// </summary>
    [MaxLength(17)]
    public string? HIN { get; set; }

    /// <summary>
    /// Normalized HIN for consistent matching (uppercase, no separators).
    /// </summary>
    [MaxLength(17)]
    public string? NormalizedHIN { get; set; }

    /// <summary>
    /// Normalized source URL for stable deduplication (lowercased host, removed tracking params, sorted query).
    /// </summary>
    [MaxLength(500)]
    public string? NormalizedSourceUrl { get; set; }

    // Boat Model Reference
    public int? BoatId { get; set; } // Foreign key to Boat entity
    public virtual Boat? Boat { get; set; } // Navigation property

    // Listing-specific boat identification (fallback when Boat not matched)
    [MaxLength(100)]
    public string? Make { get; set; } // Fallback if not linked to Boat

    [MaxLength(100)]
    public string? Model { get; set; } // Fallback if not linked to Boat

    public int? Year { get; set; } // Specific year of this individual boat

    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    [MaxLength(10)]
    public string? Currency { get; set; } // USD, EUR, GBP, etc.

    // Listing-specific dimensions
    [Column(TypeName = "decimal(8,2)")]
    public decimal? LengthOverall { get; set; } // LOA in feet - individual boat may vary slightly

    [Column(TypeName = "decimal(8,2)")]
    public decimal? Beam { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal? Draft { get; set; } // Depth in feet - this specific boat's draft

    [Column(TypeName = "decimal(8,2)")]
    public decimal? Displacement { get; set; } // Weight in pounds - this specific boat

    // Missing properties for RecommendationService
    [MaxLength(50)]
    public string? BoatType { get; set; } // Sailboat, Motorboat, etc.

    public decimal? DealScore { get; set; } // 0-100 deal scoring

    // ===== AI ANALYSIS PERSISTENCE =====

    [Column(TypeName = "nvarchar(max)")]
    public string? ConditionAnalysisJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? MarketAnalysisJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? NegotiationAnalysisJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? AuthenticityAnalysisJson { get; set; }

    public Guid? AnalysisBatchId { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? ConditionScore { get; set; }

    public MarketPosition? MarketPosition { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? AuthenticityScore { get; set; }

    [MaxLength(32)]
    public string AnalysisStatus { get; set; } = nameof(SailNexus.DTOs.Boats.Analysis.AnalysisStatus.NeverAnalyzed);

    public DateTime? ConditionAnalyzedAt { get; set; }
    public DateTime? MarketAnalyzedAt { get; set; }
    public DateTime? NegotiationAnalyzedAt { get; set; }
    public DateTime? AuthenticityAnalyzedAt { get; set; }

    [MaxLength(500)]
    public string? LastAnalysisErrorMessage { get; set; }

    public int AnalysisFailureCount { get; set; }

    // ===== END AI ANALYSIS PERSISTENCE =====

    [MaxLength(500)]
    public string? MainImageUrl { get; set; } // Primary image URL

    // Cooldown marker: set to UtcNow when ListingImageProcessingJob starts
    // processing this listing; checked at the top of that job to dedupe
    // parallel enqueues (e.g. initial seeder enqueue + UnprocessedImageSweepJob).
    public DateTime? ImageProcessingStartedAt { get; set; }

    // Computed property for image count
    [NotMapped]
    public int ImageCount => Images?.Count ?? 0;

    // Engine Details
    [MaxLength(100)]
    public string? EngineType { get; set; } // Diesel, Gas, Electric, etc.

    [MaxLength(100)]
    public string? EngineMake { get; set; }

    [MaxLength(100)]
    public string? EngineModel { get; set; }

    public int? EngineHorsepower { get; set; }



    public int? EngineYear { get; set; }

    public int? EngineHours { get; set; }

    // Hull and Construction
    [MaxLength(200)]
    public string? HullMaterial { get; set; } // Fiberglass, Steel, Aluminum, etc.

    [MaxLength(50)]
    public string? HullConfiguration { get; set; } // Monohull, Catamaran, Trimaran

    [MaxLength(50)]
    public string? KeelType { get; set; } // Full, Fin, Wing, etc.

    // Sail Configuration
    [MaxLength(50)]
    public string? RigType { get; set; } // Sloop, Cutter, Ketch, etc.

    [Column(TypeName = "decimal(8,2)")]
    public decimal? MainsailArea { get; set; } // Square feet

    [Column(TypeName = "decimal(8,2)")]
    public decimal? JibArea { get; set; } // Square feet

    [Column(TypeName = "decimal(8,2)")]
    public decimal? TotalSailArea { get; set; } // Square feet

    // Accommodations
    public int? Berths { get; set; }

    public int? Heads { get; set; } // Bathrooms

    public int? Cabins { get; set; }

    // Tanks and Capacity
    [Column(TypeName = "decimal(8,2)")]
    public decimal? FuelCapacity { get; set; } // Gallons

    [Column(TypeName = "decimal(8,2)")]
    public decimal? WaterCapacity { get; set; } // Gallons

    [Column(TypeName = "decimal(8,2)")]
    public decimal? HoldingTankCapacity { get; set; } // Gallons



    // Location - NEW: Normalized location relationship
    public int? MarinaId { get; set; } // Foreign key to Marina entity
    public int? GeographicRegionId { get; set; } // Foreign key to GeographicRegion entity

    // Legacy location fields for fallback when MarinaId is null
    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(50)]
    public string? State { get; set; }

    [MaxLength(50)]
    public string? Country { get; set; }

    [Column(TypeName = "decimal(10,7)")]
    public decimal? Latitude { get; set; }

    [Column(TypeName = "decimal(10,7)")]
    public decimal? Longitude { get; set; }

    // Condition grade: New, Excellent, Good, Fair, Poor (canonical categories)
    [MaxLength(50)]
    public string? Condition { get; set; }

    public DateTime? LastSurveyDate { get; set; }

    [MaxLength(100)]
    public string? Surveyor { get; set; }

    // Broker/Seller Information - NEW: Normalized broker relationship
    public int? BrokerId { get; set; } // Foreign key to Broker entity

    // Legacy broker fields for fallback when BrokerId is null
    [MaxLength(100)]
    public string? BrokerName { get; set; }

    [MaxLength(100)]
    public string? BrokerCompany { get; set; }

    [MaxLength(15)]
    public string? BrokerPhone { get; set; }

    [MaxLength(100)]
    public string? BrokerEmail { get; set; }



    // Seller information
    public SellerType? SellerType { get; set; }

    [MaxLength(100)]
    public string? SourcePlatform { get; set; }
    [MaxLength(500)]
    public string? ExternalUrl { get; set; }
    [MaxLength(100)]
    public string? SourceId { get; set; }

    // Description and Features
    /// <summary>
    /// Polished, LLM-synthesized 2-4 paragraph marketing narrative. Paragraph
    /// breaks are real '\n\n' in storage. This is the primary text block shown
    /// on every boat listing and boat model surface.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>Equipment / deck features (e.g. ["Windlass","Bimini"]). Persisted as JSON in a single column.</summary>
    public List<string>? Equipment { get; set; }

    /// <summary>Electronics (e.g. ["GPS","Radar","VHF"]). Persisted as JSON in a single column.</summary>
    public List<string>? Electronics { get; set; }

    /// <summary>Safety equipment (e.g. ["Liferaft","EPIRB"]). Persisted as JSON in a single column.</summary>
    public List<string>? Safety { get; set; }

    // ===== ENRICHMENT TRACKING =====

    /// <summary>
    /// Whether this listing has been enriched with sailboatdata.com specifications
    /// </summary>
    public bool IsEnriched { get; set; } = false;

    /// <summary>
    /// Source of enrichment data (e.g., "sailboatdata.com")
    /// </summary>
    [MaxLength(100)]
    public string? EnrichmentSource { get; set; }

    /// <summary>
    /// When this listing was last enriched with external data
    /// </summary>
    public DateTime? LastEnrichedAt { get; set; }

    /// <summary>
    /// Foreign key to the enrichment request that provided the data
    /// </summary>
    public int? EnrichmentRequestId { get; set; }

    /// <summary>
    /// Foreign key to the extraction pipeline capture that created/updated this listing
    /// </summary>
    public int? ExtractionPipelineCaptureId { get; set; }

    /// <summary>
    /// Designer name from enrichment (copied from Boat for display convenience)
    /// </summary>
    [MaxLength(200)]
    public string? Designer { get; set; }

    // ===== END ENRICHMENT TRACKING =====

    // ===== SEMANTIC INDEXING TRACKING =====

    /// <summary>
    /// Timestamp of last successful Qdrant vector upsert for this listing.
    /// Null means the listing has never been indexed into the semantic search vector store.
    /// </summary>
    public DateTime? LastIndexedAt { get; set; }

    /// <summary>
    /// Embedding model/version used for the last successful index. Example: "nomic-embed-text:v1".
    /// When this doesn't match the currently configured embedding model, reconcile jobs will re-index.
    /// </summary>
    [MaxLength(100)]
    public string? IndexVersion { get; set; }

    /// <summary>
    /// Number of consecutive failed indexing attempts. Reset to 0 on success.
    /// After MaxIndexingFailures the reconcile job will stop retrying this listing.
    /// </summary>
    public int IndexFailureCount { get; set; } = 0;

    // ===== END SEMANTIC INDEXING TRACKING =====

    // Metadata
    public DateTime FirstSeenDate { get; set; }

    public DateTime LastSeenDate { get; set; }

    public DateTime LastUpdatedDate { get; set; }



    public bool IsActive { get; set; } = true;

    public bool IsDeleted { get; set; } = false;

    // Watch rescrape tracking
    public DateTime? LastWatchScrapedAt { get; set; }
    public DateTime? NextWatchScrapeAt { get; set; }
    public int WatcherCount { get; set; } = 0;

    // Sales tracking
    public DateTime? SoldDate { get; set; }

    // User Submission Tracking
    /// <summary>
    /// User who submitted this listing (null for scraped listings)
    /// </summary>
    public int? SubmittedByUserId { get; set; }

    /// <summary>
    /// Whether this listing was submitted by a user (vs scraped)
    /// </summary>
    public bool IsUserSubmitted { get; set; } = false;

    /// <summary>
    /// Submission status: Pending, Approved, Rejected
    /// </summary>
    [MaxLength(20)]
    public string SubmissionStatus { get; set; } = "Approved";

    /// <summary>
    /// Date when the submission was approved/rejected
    /// </summary>
    public DateTime? ApprovedDate { get; set; }

    /// <summary>
    /// Admin user who approved/rejected the submission
    /// </summary>
    public int? ApprovedByUserId { get; set; }

    /// <summary>
    /// Moderation notes (for rejected submissions or admin notes)
    /// </summary>
    [MaxLength(1000)]
    public string? ModerationNotes { get; set; }

    // Seller Contact Information (for user-submitted listings)
    /// <summary>
    /// Seller's contact name (for user-submitted listings)
    /// </summary>
    [MaxLength(100)]
    public string? ContactName { get; set; }

    /// <summary>
    /// Seller's contact email (for user-submitted listings)
    /// </summary>
    [MaxLength(100)]
    public string? ContactEmail { get; set; }

    /// <summary>
    /// Seller's contact phone (for user-submitted listings)
    /// </summary>
    [MaxLength(20)]
    public string? ContactPhone { get; set; }

    public bool ShowContactPublicly { get; set; } = true;

    [NotMapped]
    public string? Sails => Equipment is null || Equipment.Count == 0
        ? null
        : string.Join(", ", Equipment);

    // Analysis Properties
    [Column(TypeName = "decimal(3,2)")]
    public decimal ConfidenceScore { get; set; } = 0.5m; // 0.0 to 1.0 confidence in data extraction

    // Computed Properties for Analysis
    public decimal? PricePerFoot => LengthOverall > 0 ? Price / LengthOverall : null;

    public decimal? DisplacementToLengthRatio =>
        LengthOverall > 0 && Displacement.HasValue ?
            Displacement.Value / (decimal)Math.Pow((double)LengthOverall, 3) * 100 : null;

    // Computed properties that get data from linked Boat when available, fallback to listing data
    [NotMapped]
    public string EffectiveMake => Boat?.Make ?? Make ?? "Unknown";

    [NotMapped]
    public string EffectiveModel => Boat?.Model ?? Model ?? "Unknown";

    [NotMapped]
    public string? EffectiveDesigner => Boat?.DesignerFull ?? Boat?.Designer;

    [NotMapped]
    public string? EffectiveBuilder => Boat?.Builder;

    [NotMapped]
    public decimal? EffectiveComfortRatio => Boat?.ComfortRatio;

    [NotMapped]
    public decimal? EffectiveCapsizeScreening => Boat?.CapsizeScreeningFormula;

    [NotMapped]
    public decimal? EffectiveHullSpeed => Boat?.HullSpeed;

    [NotMapped]
    public string? EffectiveHullType => Boat?.HullTypeDetailed ?? HullConfiguration;

    [NotMapped]
    public string? EffectiveRigType => Boat?.RiggingTypeDetailed ?? RigType;

    [NotMapped]
    public int? EffectiveYearIntroduced => Boat?.YearIntroduced;

    [NotMapped]
    public int? EffectiveYearDiscontinued => Boat?.YearDiscontinued;



    /// <summary>
    /// Human-readable location. Prefers loaded Marina City/State, falls back
    /// to the legacy City/State/Country columns on this listing. Returns
    /// <c>null</c> when no location parts are known — callers can use
    /// <c>string.IsNullOrEmpty</c> to decide whether to render the field.
    /// </summary>
    [NotMapped]
    public string? Location
    {
        get
        {
            if (Marina is not null)
            {
                var marinaParts = new[] { Marina.City, Marina.State }
                    .Where(p => !string.IsNullOrWhiteSpace(p))
                    .Select(p => p!.Trim())
                    .ToArray();
                if (marinaParts.Length > 0)
                    return string.Join(", ", marinaParts);
            }

            var parts = new[] { City, State, Country }
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p!.Trim())
                .ToArray();
            return parts.Length == 0 ? null : string.Join(", ", parts);
        }
    }

    // Navigation Properties
    public virtual Broker? Broker { get; set; } // Link to broker information
    public virtual Marina? Marina { get; set; } // Link to marina/location
    public virtual GeographicRegion? GeographicRegion { get; set; } // Link to geographic region
    public virtual User? SubmittedByUser { get; set; } // User who submitted this listing
    public virtual User? ApprovedByUser { get; set; } // Admin who approved this listing

    // Collections
    public virtual ICollection<PriceHistory> PriceHistories { get; set; } = new List<PriceHistory>();
    public virtual ICollection<ListingImage> Images { get; set; } = new List<ListingImage>();
    public virtual ICollection<UserFavorite> UserFavorites { get; set; } = new List<UserFavorite>();
    public virtual ICollection<UserBoatView> UserBoatViews { get; set; } = new List<UserBoatView>();
    public virtual BlueWaterRating? BlueWaterRating { get; set; }

    // Analytics relationships
    public virtual ICollection<MarketComparable> MarketComparables { get; set; } = new List<MarketComparable>();

    // Extraction pipeline relationship
    public virtual ExtractionPipelineCapture? ExtractionPipelineCapture { get; set; }

    [Timestamp]
    public byte[] RowVersion { get; set; } = new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 };
}
