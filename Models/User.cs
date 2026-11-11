using SailNexus.Models.Alerts;
using SailNexus.Models.Analytics;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.LocationIntelligence;
using SailNexus.Models.SemanticIntelligence;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models;

/// <summary>
/// User model for the main application database context.
/// References ApplicationUser in IdentityContext via AspNetUserId.
/// This model contains business-specific user properties and relationships.
/// </summary>
[Table("Users")]
public class User
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// References ApplicationUser.Id from IdentityContext
    /// </summary>
    [Required]
    [MaxLength(450)]
    public string AspNetUserId { get; set; } = default!;

    /// <summary>
    /// Email address (synchronized from Identity)
    /// </summary>
    [MaxLength(256)]
    public string? Email { get; set; }

    /// <summary>
    /// Display name for the user (synchronized from Identity)
    /// </summary>
    [MaxLength(100)]
    public string? DisplayName { get; set; }

    /// <summary>
    /// User's first name (synchronized from Identity)
    /// </summary>
    [MaxLength(100)]
    public string? FirstName { get; set; }

    /// <summary>
    /// User's last name (synchronized from Identity)
    /// </summary>
    [MaxLength(100)]
    public string? LastName { get; set; }

    /// <summary>
    /// Stripe customer ID for payment processing
    /// </summary>
    [MaxLength(100)]
    public string? StripeCustomerId { get; set; }

    /// <summary>
    /// Whether the user account is active
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// User's timezone preference
    /// </summary>
    [MaxLength(50)]
    public string? TimeZone { get; set; }

    /// <summary>
    /// URL to user's profile image (synchronized from Identity)
    /// </summary>
    [MaxLength(500)]
    public string? ProfileImageUrl { get; set; }

    // User Boat Preferences (synchronized from Identity)
    public decimal MinPrice { get; set; } = 0;
    public decimal MaxPrice { get; set; } = 1000000;
    public decimal MinLength { get; set; } = 30;
    public decimal MaxLength { get; set; } = 80;
    public int MinYear { get; set; } = 1970;
    public int MaxYear { get; set; } = DateTime.Now.Year + 1;

    [MaxLength(500)]
    public string? PreferredLocations { get; set; } // JSON array

    [MaxLength(200)]
    public string? PreferredMakes { get; set; } // JSON array

    public bool OnlyBluewaterCapable { get; set; } = false;
    public decimal MinBluewaterRating { get; set; } = 0;

    // Notification Preferences (synchronized from Identity)
    public bool EmailAlerts { get; set; } = true;
    public bool SMSAlerts { get; set; } = false;
    public bool PushNotifications { get; set; } = true;
    public int AlertFrequency { get; set; } = 24; // Hours between alert checks

    /// <summary>
    /// User's preferred currency for listings
    /// </summary>
    [MaxLength(10)]
    public string? PreferredCurrency { get; set; } = "USD";

    /// <summary>
    /// User's location (general area, not precise)
    /// </summary>
    [MaxLength(200)]
    public string? Location { get; set; }

    /// <summary>
    /// User's profile bio
    /// </summary>
    [MaxLength(1000)]
    public string? Bio { get; set; }

    /// <summary>
    /// Self-reported sailing experience level
    /// (e.g. "beginner" | "intermediate" | "advanced" | "professional").
    /// </summary>
    [MaxLength(50)]
    public string? BoatingExperience { get; set; }

    /// <summary>Preferred boat types, stored as a JSON string array.</summary>
    public string? PreferredBoatTypes { get; set; }

    /// <summary>Sailing certifications held, stored as a JSON string array.</summary>
    public string? SailingCertifications { get; set; }

    /// <summary>
    /// When this user record was created
    /// </summary>
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Last time user data was synchronized from Identity
    /// </summary>
    public DateTime? LastSyncedDate { get; set; }

    /// <summary>
    /// Last login date (synchronized from Identity)
    /// </summary>
    public DateTime? LastLoginDate { get; set; }

    // User Submission Tracking
    /// <summary>
    /// Total number of submissions by this user (for trust calculation)
    /// </summary>
    public int SubmissionCount { get; set; } = 0;

    /// <summary>
    /// Number of approved submissions (for trust calculation)
    /// </summary>
    public int ApprovedSubmissionCount { get; set; } = 0;

    /// <summary>
    /// Whether this user is a verified submitter (manually approved, bypasses moderation)
    /// </summary>
    public bool IsVerifiedSubmitter { get; set; } = false;

    /// <summary>
    /// Phone number for contact purposes
    /// </summary>
    [MaxLength(20)]
    public string? Phone { get; set; }

    // Navigation Properties - One-to-One relationships
    public virtual UserPreferences? UserPreferences { get; set; }
    public virtual UserLocationPreferences? UserLocationPreferences { get; set; }

    // Navigation Properties - One-to-Many relationships
    public virtual ICollection<UserInteraction> UserInteractions { get; set; } = new List<UserInteraction>();
    public virtual ICollection<UserFavorite> UserFavorites { get; set; } = new List<UserFavorite>();
    public virtual ICollection<UserFavoriteBoat> UserFavoriteBoats { get; set; } = new List<UserFavoriteBoat>();
    public virtual ICollection<SavedSearch> SavedSearches { get; set; } = new List<SavedSearch>();
    public virtual ICollection<TravelAnalysis> TravelAnalyses { get; set; } = new List<TravelAnalysis>();
    public virtual ICollection<BrokerReview> BrokerReviews { get; set; } = new List<BrokerReview>();
    public virtual ICollection<UserPreferencesEntity> UserPreferencesEntities { get; set; } = new List<UserPreferencesEntity>();
    public virtual ICollection<BoatDocumentEntity> BoatDocuments { get; set; } = new List<BoatDocumentEntity>();
    public virtual ICollection<GeographicMarketIntelligence> GeographicMarketIntelligence { get; set; } = new List<GeographicMarketIntelligence>();
    public virtual ICollection<UserBoatView> UserBoatViews { get; set; } = new List<UserBoatView>();

    // User Submissions - Listings and Boat Models submitted by this user
    public virtual ICollection<BoatListing> SubmittedListings { get; set; } = new List<BoatListing>();
    public virtual ICollection<Boat> SubmittedBoatModels { get; set; } = new List<Boat>();
}
