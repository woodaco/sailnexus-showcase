using SailNexus.Models;
using SailNexus.Models.Alerts;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Fluent builder for creating test data in E2E tests.
/// Provides a clean, readable API for constructing domain entities with test values.
/// </summary>
public static class TestDataBuilder
{
    private static int _nextBoatId = 1000;
    private static int _nextUserId = 1000;
    private static int _nextAlertId = 1000;
    private static int _nextSearchId = 1000;
    private static int _nextFavoriteId = 1000;
    private static int _nextPriceHistoryId = 1000;

    /// <summary>
    /// Reset all ID counters. Call this at the start of each test class/fixture.
    /// Uses Interlocked.Exchange for thread safety since other tests may be
    /// calling Interlocked.Increment concurrently on these fields.
    /// </summary>
    public static void ResetIdCounters()
    {
        Interlocked.Exchange(ref _nextBoatId, 1000);
        Interlocked.Exchange(ref _nextUserId, 1000);
        Interlocked.Exchange(ref _nextAlertId, 1000);
        Interlocked.Exchange(ref _nextSearchId, 1000);
        Interlocked.Exchange(ref _nextFavoriteId, 1000);
        Interlocked.Exchange(ref _nextPriceHistoryId, 1000);
    }

    /// <summary>
    /// Creates a new boat listing builder with default values.
    /// </summary>
    public static BoatListingBuilder Boat() => new();

    /// <summary>
    /// Creates a new user builder with default values.
    /// </summary>
    public static UserBuilder User() => new();

    /// <summary>
    /// Creates a new price alert builder with default values.
    /// </summary>
    public static AlertSubscriptionBuilder AlertSubscription() => new();

    /// <summary>
    /// Creates a new saved search builder with default values.
    /// </summary>
    public static SavedSearchBuilder SavedSearch() => new();

    /// <summary>
    /// Creates a new user favorite builder with default values.
    /// </summary>
    public static UserFavoriteBuilder Favorite() => new();

    /// <summary>
    /// Creates a new price history builder with default values.
    /// </summary>
    public static PriceHistoryBuilder PriceHistory() => new();

    #region Boat Listing Builder

    /// <summary>
    /// Fluent builder for BoatListing entities.
    /// </summary>
    public class BoatListingBuilder
    {
        private readonly BoatListing _boat;
        private readonly List<PriceHistory> _priceHistories = new();

        public BoatListingBuilder()
        {
            var id = Interlocked.Increment(ref _nextBoatId);
            _boat = new BoatListing
            {
                Id = id,
                Title = $"Test Boat {id}",
                Make = "Catalina",
                Model = "34",
                Year = 2015,
                Price = 75000m,
                LengthOverall = 34.0m,
                Beam = 11.5m,
                Draft = 5.5m,
                SourceUrl = $"https://test-source.com/boats/{id}",
                Source = "E2E Test Source",
                FirstSeenDate = DateTime.UtcNow.AddDays(-30),
                LastSeenDate = DateTime.UtcNow,
                LastUpdatedDate = DateTime.UtcNow,
                IsActive = true,
                ConfidenceScore = 0.85m,
                RowVersion = new byte[] { 0, 0, 0, 0, 0, 0, 0, 1 }
            };
        }

        public BoatListingBuilder WithId(int id)
        {
            _boat.Id = id;
            return this;
        }

        public BoatListingBuilder WithTitle(string title)
        {
            _boat.Title = title;
            return this;
        }

        public BoatListingBuilder WithMake(string make)
        {
            _boat.Make = make;
            return this;
        }

        public BoatListingBuilder WithModel(string model)
        {
            _boat.Model = model;
            return this;
        }

        public BoatListingBuilder WithMakeModel(string make, string model)
        {
            _boat.Make = make;
            _boat.Model = model;
            _boat.Title = $"{_boat.Year} {make} {model}";
            return this;
        }

        public BoatListingBuilder WithYear(int year)
        {
            _boat.Year = year;
            return this;
        }

        public BoatListingBuilder WithPrice(decimal price)
        {
            _boat.Price = price;
            return this;
        }

        public BoatListingBuilder WithLength(decimal length)
        {
            _boat.LengthOverall = length;
            return this;
        }

        public BoatListingBuilder WithDimensions(decimal length, decimal beam, decimal draft)
        {
            _boat.LengthOverall = length;
            _boat.Beam = beam;
            _boat.Draft = draft;
            return this;
        }

        public BoatListingBuilder WithLocation(string city, string state, string? country = "USA")
        {
            _boat.City = city;
            _boat.State = state;
            _boat.Country = country;
            return this;
        }

        public BoatListingBuilder WithCoordinates(decimal latitude, decimal longitude)
        {
            _boat.Latitude = latitude;
            _boat.Longitude = longitude;
            return this;
        }

        public BoatListingBuilder WithHullMaterial(string material)
        {
            _boat.HullMaterial = material;
            return this;
        }

        public BoatListingBuilder WithHullConfiguration(string configuration)
        {
            _boat.HullConfiguration = configuration;
            return this;
        }

        public BoatListingBuilder WithRigType(string rigType)
        {
            _boat.RigType = rigType;
            return this;
        }

        public BoatListingBuilder WithKeelType(string keelType)
        {
            _boat.KeelType = keelType;
            return this;
        }

        public BoatListingBuilder WithEngine(string? type = null, string? make = null, int? horsepower = null, int? hours = null)
        {
            _boat.EngineType = type ?? "Diesel";
            _boat.EngineMake = make ?? "Yanmar";
            _boat.EngineHorsepower = horsepower ?? 40;
            _boat.EngineHours = hours ?? 500;
            return this;
        }

        public BoatListingBuilder WithAccommodations(int? berths = null, int? heads = null, int? cabins = null)
        {
            _boat.Berths = berths ?? 6;
            _boat.Heads = heads ?? 1;
            _boat.Cabins = cabins ?? 2;
            return this;
        }

        public BoatListingBuilder WithTankCapacity(decimal? fuel = null, decimal? water = null, decimal? holding = null)
        {
            _boat.FuelCapacity = fuel ?? 40m;
            _boat.WaterCapacity = water ?? 80m;
            _boat.HoldingTankCapacity = holding ?? 30m;
            return this;
        }

        public BoatListingBuilder WithCondition(string condition)
        {
            _boat.Condition = condition;
            return this;
        }

        public BoatListingBuilder WithBroker(string? name = null, string? company = null, string? phone = null, string? email = null)
        {
            _boat.BrokerName = name ?? "Test Broker";
            _boat.BrokerCompany = company ?? "Test Yacht Sales";
            _boat.BrokerPhone = phone ?? "(555) 123-4567";
            _boat.BrokerEmail = email ?? "broker@testyachts.com";
            return this;
        }

        public BoatListingBuilder WithDescription(string description)
        {
            _boat.Description = description;
            return this;
        }

        public BoatListingBuilder WithSource(string source, string sourceUrl)
        {
            _boat.Source = source;
            _boat.SourceUrl = sourceUrl;
            return this;
        }

        public BoatListingBuilder WithExternalId(string externalId)
        {
            _boat.ExternalListingId = externalId;
            return this;
        }

        public BoatListingBuilder WithHIN(string hin)
        {
            _boat.HIN = hin;
            _boat.NormalizedHIN = hin.ToUpperInvariant().Replace("-", "").Replace(" ", "");
            return this;
        }

        public BoatListingBuilder WithMainImage(string imageUrl)
        {
            _boat.MainImageUrl = imageUrl;
            return this;
        }

        public BoatListingBuilder WithDealScore(decimal score)
        {
            _boat.DealScore = score;
            return this;
        }

        public BoatListingBuilder WithConditionScore(decimal score)
        {
            _boat.ConditionScore = score;
            return this;
        }

        public BoatListingBuilder WithMarketPosition(MarketPosition position)
        {
            _boat.MarketPosition = position;
            return this;
        }

        public BoatListingBuilder IsEnriched(bool enriched = true, string? source = "sailboatdata.com")
        {
            _boat.IsEnriched = enriched;
            _boat.EnrichmentSource = source;
            _boat.LastEnrichedAt = enriched ? DateTime.UtcNow : null;
            return this;
        }

        public BoatListingBuilder IsInactive()
        {
            _boat.IsActive = false;
            return this;
        }

        public BoatListingBuilder IsSold(DateTime? soldDate = null)
        {
            _boat.IsActive = false;
            _boat.SoldDate = soldDate ?? DateTime.UtcNow.AddDays(-7);
            return this;
        }

        public BoatListingBuilder WithCreatedDate(DateTime date)
        {
            _boat.FirstSeenDate = date;
            return this;
        }

        public BoatListingBuilder WithPriceHistory(params decimal[] prices)
        {
            var baseDate = DateTime.UtcNow.AddDays(-prices.Length * 7);
            for (int i = 0; i < prices.Length; i++)
            {
                _priceHistories.Add(new PriceHistory
                {
                    Id = Interlocked.Increment(ref _nextPriceHistoryId),
                    BoatListingId = _boat.Id,
                    Price = prices[i],
                    RecordedDate = baseDate.AddDays(i * 7)
                });
            }
            return this;
        }

        /// <summary>
        /// Creates a sailboat with typical cruising sailboat specifications.
        /// </summary>
        public BoatListingBuilder AsCruisingSailboat()
        {
            return WithHullMaterial("Fiberglass")
                .WithHullConfiguration("Monohull")
                .WithRigType("Sloop")
                .WithKeelType("Fin")
                .WithEngine("Diesel", "Yanmar", 40, 800)
                .WithAccommodations(6, 1, 2)
                .WithTankCapacity(40, 80, 30)
                .WithCondition("Good");
        }

        /// <summary>
        /// Creates a catamaran with typical specifications.
        /// </summary>
        public BoatListingBuilder AsCatamaran()
        {
            return WithHullMaterial("Fiberglass")
                .WithHullConfiguration("Catamaran")
                .WithRigType("Sloop")
                .WithDimensions(42, 24, 4)
                .WithEngine("Diesel", "Yanmar", 57, 600)
                .WithAccommodations(8, 4, 4)
                .WithTankCapacity(80, 200, 60)
                .WithCondition("Excellent");
        }

        /// <summary>
        /// Creates a racing sailboat with typical specifications.
        /// </summary>
        public BoatListingBuilder AsRacingSailboat()
        {
            return WithHullMaterial("Carbon Fiber")
                .WithHullConfiguration("Monohull")
                .WithRigType("Sloop")
                .WithKeelType("Canting")
                .WithEngine("Diesel", "Volvo Penta", 30, 200)
                .WithAccommodations(4, 1, 1)
                .WithTankCapacity(20, 40, 20)
                .WithCondition("Excellent");
        }

        public BoatListing Build() => _boat;

        public (BoatListing Boat, List<PriceHistory> PriceHistories) BuildWithHistory()
        {
            return (_boat, _priceHistories);
        }
    }

    #endregion

    #region User Builder

    /// <summary>
    /// Fluent builder for User entities.
    /// </summary>
    public class UserBuilder
    {
        private readonly User _user;
        private readonly List<BoatListing> _favoriteBoats = new();
        private string _role = "User";

        public UserBuilder()
        {
            var id = Interlocked.Increment(ref _nextUserId);
            _user = new User
            {
                Id = id,
                Email = $"testuser{id}@example.com",
                FirstName = "Test",
                LastName = $"User{id}",
                AspNetUserId = Guid.NewGuid().ToString(),
                CreatedDate = DateTime.UtcNow,
                IsActive = true,
                EmailAlerts = true,
                PushNotifications = true,
                MinPrice = 0,
                MaxPrice = 1000000,
                MinLength = 20,
                MaxLength = 80,
                MinYear = 1970,
                MaxYear = DateTime.Now.Year + 1
            };
        }

        public UserBuilder WithId(int id)
        {
            _user.Id = id;
            return this;
        }

        public UserBuilder WithEmail(string email)
        {
            _user.Email = email;
            return this;
        }

        public UserBuilder WithName(string firstName, string lastName)
        {
            _user.FirstName = firstName;
            _user.LastName = lastName;
            _user.DisplayName = $"{firstName} {lastName}";
            return this;
        }

        public UserBuilder WithDisplayName(string displayName)
        {
            _user.DisplayName = displayName;
            return this;
        }

        public UserBuilder WithAspNetUserId(string aspNetUserId)
        {
            _user.AspNetUserId = aspNetUserId;
            return this;
        }

        public UserBuilder WithRole(string role)
        {
            _role = role;
            return this;
        }

        public UserBuilder WithStripeCustomerId(string stripeId)
        {
            _user.StripeCustomerId = stripeId;
            return this;
        }

        public UserBuilder WithBoatPreferences(
            decimal? minPrice = null,
            decimal? maxPrice = null,
            decimal? minLength = null,
            decimal? maxLength = null,
            int? minYear = null,
            int? maxYear = null)
        {
            if (minPrice.HasValue) _user.MinPrice = minPrice.Value;
            if (maxPrice.HasValue) _user.MaxPrice = maxPrice.Value;
            if (minLength.HasValue) _user.MinLength = minLength.Value;
            if (maxLength.HasValue) _user.MaxLength = maxLength.Value;
            if (minYear.HasValue) _user.MinYear = minYear.Value;
            if (maxYear.HasValue) _user.MaxYear = maxYear.Value;
            return this;
        }

        public UserBuilder WithPreferredLocations(params string[] locations)
        {
            _user.PreferredLocations = System.Text.Json.JsonSerializer.Serialize(locations);
            return this;
        }

        public UserBuilder WithPreferredMakes(params string[] makes)
        {
            _user.PreferredMakes = System.Text.Json.JsonSerializer.Serialize(makes);
            return this;
        }

        public UserBuilder WithBluewaterPreference(bool onlyBluewater = true, decimal minRating = 3.0m)
        {
            _user.OnlyBluewaterCapable = onlyBluewater;
            _user.MinBluewaterRating = minRating;
            return this;
        }

        public UserBuilder WithNotificationSettings(bool email = true, bool sms = false, bool push = true, int frequencyHours = 24)
        {
            _user.EmailAlerts = email;
            _user.SMSAlerts = sms;
            _user.PushNotifications = push;
            _user.AlertFrequency = frequencyHours;
            return this;
        }

        public UserBuilder WithPhone(string phone)
        {
            _user.Phone = phone;
            return this;
        }

        public UserBuilder WithLocation(string location)
        {
            _user.Location = location;
            return this;
        }

        public UserBuilder WithTimeZone(string timeZone)
        {
            _user.TimeZone = timeZone;
            return this;
        }

        public UserBuilder WithPreferredCurrency(string currency)
        {
            _user.PreferredCurrency = currency;
            return this;
        }

        public UserBuilder WithBio(string bio)
        {
            _user.Bio = bio;
            return this;
        }

        public UserBuilder WithProfileImage(string imageUrl)
        {
            _user.ProfileImageUrl = imageUrl;
            return this;
        }

        public UserBuilder IsVerifiedSubmitter(bool verified = true)
        {
            _user.IsVerifiedSubmitter = verified;
            return this;
        }

        public UserBuilder WithSubmissionStats(int total, int approved)
        {
            _user.SubmissionCount = total;
            _user.ApprovedSubmissionCount = approved;
            return this;
        }

        public UserBuilder IsInactive()
        {
            _user.IsActive = false;
            return this;
        }

        public UserBuilder WithFavorites(params BoatListing[] boats)
        {
            _favoriteBoats.AddRange(boats);
            return this;
        }

        public UserBuilder WithCreatedDate(DateTime date)
        {
            _user.CreatedDate = date;
            return this;
        }

        public UserBuilder WithLastLogin(DateTime date)
        {
            _user.LastLoginDate = date;
            return this;
        }

        /// <summary>
        /// Configures user as a standard free tier user.
        /// </summary>
        public UserBuilder AsStandardUser()
        {
            return WithRole("User")
                .WithNotificationSettings(true, false, true, 24);
        }

        /// <summary>
        /// Configures user as a premium/pro user.
        /// </summary>
        public UserBuilder AsPremiumUser()
        {
            return WithRole("Pro")
                .WithStripeCustomerId($"cus_test_{_user.Id}")
                .WithNotificationSettings(true, true, true, 1);
        }

        /// <summary>
        /// Configures user as an admin.
        /// </summary>
        public UserBuilder AsAdmin()
        {
            return WithRole("Admin");
        }

        public User Build() => _user;

        public (User User, List<BoatListing> FavoriteBoats, string Role) BuildWithDetails()
        {
            return (_user, _favoriteBoats, _role);
        }

        /// <summary>
        /// Gets the role associated with this user.
        /// </summary>
        public string GetRole() => _role;
    }

    #endregion

    #region Alert Subscription Builder

    /// <summary>
    /// Fluent builder for <see cref="AlertSubscription"/> entities, the
    /// polymorphic table that replaced the legacy <c>PriceAlert</c> union.
    /// Per-kind criteria is constructed in-memory and serialized to
    /// <see cref="AlertSubscription.CriteriaJson"/> on <see cref="Build"/>.
    /// </summary>
    public class AlertSubscriptionBuilder
    {
        private readonly AlertSubscription _sub;
        private AlertSubscriptionKind _kind = AlertSubscriptionKind.BoatWatch;

        // Mode-specific criteria state — only the fields appropriate to
        // <see cref="_kind"/> are materialized into CriteriaJson at Build().
        private int? _boatListingId;
        private decimal? _targetPrice;
        private decimal? _priceDropAbs;
        private decimal? _priceDropPct;

        private int? _savedSearchId;
        private string? _make;
        private string? _model;
        private List<string>? _makes;
        private List<string>? _locations;
        private List<string>? _boatTypes;
        private List<string>? _requiredFeatures;
        private int? _minYear;
        private int? _maxYear;
        private decimal? _minLength;
        private decimal? _maxLength;
        private decimal? _minPrice;
        private decimal? _maxPrice;
        private decimal? _minBluewaterRating;

        private decimal? _minDealScore;
        private decimal? _minConditionScore;
        private string? _marketPosition;

        private int? _seedBoatId;
        private bool _seedFavorites;
        private decimal? _similarityThreshold;

        public AlertSubscriptionBuilder()
        {
            var id = Interlocked.Increment(ref _nextAlertId);
            _sub = new AlertSubscription
            {
                Id = id,
                Name = $"Test Alert {id}",
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
                CriteriaJson = "{}"
            };
        }

        public AlertSubscriptionBuilder WithId(int id) { _sub.Id = id; return this; }
        public AlertSubscriptionBuilder WithName(string name) { _sub.Name = name; return this; }
        public AlertSubscriptionBuilder WithDescription(string description) { _sub.Description = description; return this; }

        public AlertSubscriptionBuilder ForUser(User user) { _sub.UserId = user.Id; return this; }
        public AlertSubscriptionBuilder ForUserId(int userId) { _sub.UserId = userId; return this; }

        public AlertSubscriptionBuilder ForBoat(BoatListing boat)
        {
            _kind = AlertSubscriptionKind.BoatWatch;
            _boatListingId = boat.Id;
            return this;
        }

        public AlertSubscriptionBuilder ForBoatId(int boatId)
        {
            _kind = AlertSubscriptionKind.BoatWatch;
            _boatListingId = boatId;
            return this;
        }

        public AlertSubscriptionBuilder WithTargetPrice(decimal price) { _targetPrice = price; return this; }
        public AlertSubscriptionBuilder WithPercentageDropThreshold(decimal percentage) { _priceDropPct = percentage; return this; }
        public AlertSubscriptionBuilder WithPriceDropAmount(decimal amount) { _priceDropAbs = amount; return this; }

        public AlertSubscriptionBuilder WithPriceRange(decimal? min = null, decimal? max = null)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _minPrice = min;
            _maxPrice = max;
            return this;
        }

        public AlertSubscriptionBuilder WithMake(string make)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _make = make;
            return this;
        }

        public AlertSubscriptionBuilder WithModel(string model)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _model = model;
            return this;
        }

        public AlertSubscriptionBuilder WithMakeModel(string make, string? model = null)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _make = make;
            _model = model;
            return this;
        }

        public AlertSubscriptionBuilder WithMakes(params string[] makes)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _makes = makes.ToList();
            return this;
        }

        public AlertSubscriptionBuilder WithYearRange(int? minYear = null, int? maxYear = null)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _minYear = minYear;
            _maxYear = maxYear;
            return this;
        }

        public AlertSubscriptionBuilder WithLengthRange(decimal? minLength = null, decimal? maxLength = null)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _minLength = minLength;
            _maxLength = maxLength;
            return this;
        }

        public AlertSubscriptionBuilder WithLocation(string location)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _locations = new List<string> { location };
            return this;
        }

        public AlertSubscriptionBuilder WithLocations(params string[] locations)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _locations = locations.ToList();
            return this;
        }

        public AlertSubscriptionBuilder WithMinBluewaterRating(decimal rating)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _minBluewaterRating = rating;
            return this;
        }

        public AlertSubscriptionBuilder WithBoatTypes(params string[] types)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _boatTypes = types.ToList();
            return this;
        }

        public AlertSubscriptionBuilder WithRequiredFeatures(params string[] features)
        {
            if (_kind == AlertSubscriptionKind.BoatWatch) _kind = AlertSubscriptionKind.SavedSearchWatch;
            _requiredFeatures = features.ToList();
            return this;
        }

        /// <summary>
        /// Channel selection now lives in NotificationPreferences (global +
        /// per-kind hierarchy). The E2E test seed layer doesn't tune those —
        /// this method is a no-op kept for call-site compatibility.
        /// </summary>
        public AlertSubscriptionBuilder WithNotificationSettings(bool email = true, bool sms = false, bool push = true) => this;

        /// <summary>
        /// Digest frequency now lives in NotificationPreferences, not per
        /// subscription. Kept for call-site compatibility.
        /// </summary>
        public AlertSubscriptionBuilder WithAlertFrequency(string frequency) => this;

        public AlertSubscriptionBuilder WithNotes(string notes)
        {
            _sub.Description = notes;
            return this;
        }

        public AlertSubscriptionBuilder IsTriggered(DateTime? triggeredDate = null)
        {
            _sub.LastMatchedAt = triggeredDate ?? DateTime.UtcNow;
            _sub.MatchCount++;
            return this;
        }

        public AlertSubscriptionBuilder IsInactive()
        {
            _sub.IsActive = false;
            return this;
        }


        public AlertSubscriptionBuilder AsGreatDealAlert(decimal minDealScore = 80m)
        {
            _kind = AlertSubscriptionKind.DealWatch;
            _minDealScore = minDealScore;
            return this;
        }

        public AlertSubscriptionBuilder AsUndervaluedAlert(decimal? minConditionScore = null)
        {
            _kind = AlertSubscriptionKind.DealWatch;
            _minDealScore ??= 70m;
            _minConditionScore = minConditionScore;
            _marketPosition = "undervalued";
            return this;
        }

        public AlertSubscriptionBuilder AsSimilarToBoatAlert(BoatListing boat, decimal similarityThreshold = 0.7m)
        {
            _kind = AlertSubscriptionKind.SimilarBoatWatch;
            _seedBoatId = boat.Id;
            _similarityThreshold = similarityThreshold;
            return this;
        }

        public AlertSubscriptionBuilder AsSimilarToFavoritesAlert(decimal similarityThreshold = 0.7m)
        {
            _kind = AlertSubscriptionKind.SimilarBoatWatch;
            _seedFavorites = true;
            _similarityThreshold = similarityThreshold;
            return this;
        }

        /// <summary>
        /// Maps legacy smart alert type integers to modern
        /// <see cref="AlertSubscriptionKind"/> values so existing E2E seeds
        /// that call <c>AsSmartAlert(20)</c> keep producing the right kind.
        /// </summary>
        public AlertSubscriptionBuilder AsSmartAlert(int legacySmartAlertType)
        {
            _kind = legacySmartAlertType switch
            {
                0 or 50 => AlertSubscriptionKind.BoatWatch,
                1 or 40 => AlertSubscriptionKind.SavedSearchWatch,
                10 or 11 => AlertSubscriptionKind.DealWatch,
                20 or 21 or 22 => AlertSubscriptionKind.SimilarBoatWatch,
                30 => AlertSubscriptionKind.MarketWatch,
                _ => AlertSubscriptionKind.BoatWatch
            };
            if (_kind == AlertSubscriptionKind.DealWatch)
            {
                _minDealScore ??= 75m;
            }
            if (_kind == AlertSubscriptionKind.SimilarBoatWatch)
            {
                _seedFavorites |= legacySmartAlertType == 21;
                _similarityThreshold ??= 0.7m;
            }
            return this;
        }

        public AlertSubscriptionBuilder LinkedToSavedSearch(SavedSearch search)
        {
            _kind = AlertSubscriptionKind.SavedSearchWatch;
            _savedSearchId = search.Id;
            return this;
        }

        public AlertSubscriptionBuilder LinkedToFavorite(UserFavorite favorite)
        {
            _kind = AlertSubscriptionKind.BoatWatch;
            _boatListingId = favorite.BoatListingId;
            return this;
        }

        public AlertSubscriptionBuilder WithCreatedDate(DateTime date)
        {
            _sub.CreatedAt = date;
            return this;
        }

        public AlertSubscription Build()
        {
            _sub.Kind = _kind;
            _sub.CriteriaJson = BuildCriteriaJson();
            return _sub;
        }

        private string BuildCriteriaJson()
        {
            object criteria = _kind switch
            {
                AlertSubscriptionKind.BoatWatch => new SailNexus.Models.Alerts.Criteria.BoatWatchCriteria
                {
                    BoatListingId = _boatListingId ?? 0,
                    BasisPrice = _targetPrice,
                    PriceDropAbs = _priceDropAbs,
                    PriceDropPct = _priceDropPct,
                    WatchAnyPriceChange = _priceDropAbs == null && _priceDropPct == null,
                    WatchListingRemoved = true,
                    WatchListingReturned = true,
                    WatchSellerActivity = true
                },
                AlertSubscriptionKind.SavedSearchWatch => new SailNexus.Models.Alerts.Criteria.SavedSearchWatchCriteria
                {
                    SavedSearchId = _savedSearchId,
                    Makes = BuildMakesList(),
                    Models = _model != null ? new List<string> { _model } : null,
                    BoatTypes = _boatTypes,
                    Locations = _locations,
                    MinYear = _minYear,
                    MaxYear = _maxYear,
                    MinPrice = _minPrice,
                    MaxPrice = _maxPrice,
                    MinLength = _minLength,
                    MaxLength = _maxLength,
                    RequiredFeatures = _requiredFeatures,
                    MinBluewaterRating = _minBluewaterRating,
                    TriggerOnNewListing = true,
                    TriggerOnUpdatedListing = true
                },
                AlertSubscriptionKind.DealWatch => new SailNexus.Models.Alerts.Criteria.DealWatchCriteria
                {
                    MinDealScore = _minDealScore ?? 80m,
                    MinConditionScore = _minConditionScore,
                    MarketPosition = _marketPosition,
                    BoatTypes = _boatTypes,
                    MinPrice = _minPrice,
                    MaxPrice = _maxPrice,
                    MinLength = _minLength,
                    MaxLength = _maxLength,
                    Locations = _locations
                },
                AlertSubscriptionKind.SimilarBoatWatch => new SailNexus.Models.Alerts.Criteria.SimilarBoatWatchCriteria
                {
                    Seed = _seedFavorites
                        ? (SailNexus.Models.Alerts.Criteria.SimilarBoatSeed)new SailNexus.Models.Alerts.Criteria.FavoritesSeed()
                        : new SailNexus.Models.Alerts.Criteria.SingleBoatSeed { BoatListingId = _seedBoatId ?? 0 },
                    SimilarityThreshold = _similarityThreshold ?? 0.7m,
                    MaxMatchesPerEvent = 10
                },
                AlertSubscriptionKind.MarketWatch => new SailNexus.Models.Alerts.Criteria.MarketWatchCriteria
                {
                    Target = new SailNexus.Models.Alerts.Criteria.SegmentMarketTarget { SegmentKey = "test-segment" },
                    PriceMovementThresholdPct = 5m,
                    InventoryMovementThresholdPct = 10m,
                    AggregationWindow = "7d"
                },
                _ => new { }
            };

            return SailNexus.Services.Alerts.CriteriaSerializer.Serialize(criteria);
        }

        private List<string>? BuildMakesList()
        {
            if (_makes != null) return _makes;
            if (_make != null) return new List<string> { _make };
            return null;
        }
    }

    #endregion

    #region Saved Search Builder

    /// <summary>
    /// Fluent builder for SavedSearch entities.
    /// </summary>
    public class SavedSearchBuilder
    {
        private readonly SavedSearch _search;

        public SavedSearchBuilder()
        {
            var id = Interlocked.Increment(ref _nextSearchId);
            _search = new SavedSearch
            {
                Id = id,
                Name = $"Test Search {id}",
                SearchType = "listings",
                IsActive = true,
                EnableAlerts = true,
                NotificationEnabled = true,
                AlertFrequency = 24,
                CreatedDate = DateTime.UtcNow,
                ResultCount = 0
            };
        }

        public SavedSearchBuilder WithId(int id)
        {
            _search.Id = id;
            return this;
        }

        public SavedSearchBuilder WithName(string name)
        {
            _search.Name = name;
            return this;
        }

        public SavedSearchBuilder ForUser(User user)
        {
            _search.UserId = user.Id;
            _search.User = user;
            return this;
        }

        public SavedSearchBuilder ForUserId(int userId)
        {
            _search.UserId = userId;
            return this;
        }

        public SavedSearchBuilder ForBoatModels()
        {
            _search.SearchType = "models";
            return this;
        }

        public SavedSearchBuilder WithMake(string make)
        {
            _search.Make = make;
            return this;
        }

        public SavedSearchBuilder WithModel(string model)
        {
            _search.Model = model;
            return this;
        }

        public SavedSearchBuilder WithMakeModel(string make, string? model = null)
        {
            _search.Make = make;
            _search.Model = model;
            return this;
        }

        public SavedSearchBuilder WithYearRange(int? minYear = null, int? maxYear = null)
        {
            _search.MinYear = minYear;
            _search.MaxYear = maxYear;
            return this;
        }

        public SavedSearchBuilder WithPriceRange(decimal? minPrice = null, decimal? maxPrice = null)
        {
            _search.MinPrice = minPrice;
            _search.MaxPrice = maxPrice;
            return this;
        }

        public SavedSearchBuilder WithLengthRange(decimal? minLength = null, decimal? maxLength = null)
        {
            _search.MinLength = minLength;
            _search.MaxLength = maxLength;
            return this;
        }

        public SavedSearchBuilder WithBeamRange(decimal? minBeam = null, decimal? maxBeam = null)
        {
            _search.MinBeam = minBeam;
            _search.MaxBeam = maxBeam;
            return this;
        }

        public SavedSearchBuilder WithDraftRange(decimal? minDraft = null, decimal? maxDraft = null)
        {
            _search.MinDraft = minDraft;
            _search.MaxDraft = maxDraft;
            return this;
        }

        public SavedSearchBuilder WithLocation(string location, int? maxDistance = null)
        {
            _search.Location = location;
            _search.MaxDistanceFromLocation = maxDistance;
            return this;
        }

        public SavedSearchBuilder WithHullMaterial(string material)
        {
            _search.HullMaterial = material;
            return this;
        }

        public SavedSearchBuilder WithHullConfiguration(string configuration)
        {
            _search.HullConfiguration = configuration;
            return this;
        }

        public SavedSearchBuilder WithEngineType(string engineType)
        {
            _search.EngineType = engineType;
            return this;
        }

        public SavedSearchBuilder WithBerthRange(int? minBerths = null, int? maxBerths = null)
        {
            _search.MinBerths = minBerths;
            _search.MaxBerths = maxBerths;
            return this;
        }

        public SavedSearchBuilder WithMinHeads(int minHeads)
        {
            _search.MinHeads = minHeads;
            return this;
        }

        public SavedSearchBuilder WithBluewaterPreference(bool onlyBluewater = true, decimal? minRating = null)
        {
            _search.OnlyBluewaterCapable = onlyBluewater;
            _search.MinBluewaterRating = minRating;
            return this;
        }

        public SavedSearchBuilder WithKeywords(string keywords)
        {
            _search.Keywords = keywords;
            return this;
        }

        public SavedSearchBuilder WithSources(params string[] sources)
        {
            _search.Sources = System.Text.Json.JsonSerializer.Serialize(sources);
            return this;
        }

        public SavedSearchBuilder WithAlertSettings(bool enabled = true, int frequencyHours = 24)
        {
            _search.EnableAlerts = enabled;
            _search.NotificationEnabled = enabled;
            _search.AlertFrequency = frequencyHours;
            return this;
        }

        public SavedSearchBuilder WithResultCount(int count)
        {
            _search.ResultCount = count;
            _search.LastResultCount = count;
            return this;
        }

        public SavedSearchBuilder WithLastRunDate(DateTime date)
        {
            _search.LastRunDate = date;
            _search.LastExecutedDate = date;
            return this;
        }

        public SavedSearchBuilder IsInactive()
        {
            _search.IsActive = false;
            return this;
        }

        public SavedSearchBuilder WithCreatedDate(DateTime date)
        {
            _search.CreatedDate = date;
            return this;
        }

        /// <summary>
        /// Configures a typical cruising sailboat search.
        /// </summary>
        public SavedSearchBuilder ForCruisingSailboats()
        {
            return WithName("Cruising Sailboats")
                .WithLengthRange(35, 50)
                .WithHullConfiguration("Monohull")
                .WithMinHeads(1)
                .WithBerthRange(4, null);
        }

        /// <summary>
        /// Configures a typical catamaran search.
        /// </summary>
        public SavedSearchBuilder ForCatamarans()
        {
            return WithName("Catamarans")
                .WithHullConfiguration("Catamaran")
                .WithLengthRange(38, 55);
        }

        /// <summary>
        /// Configures a budget boat search.
        /// </summary>
        public SavedSearchBuilder ForBudgetBoats()
        {
            return WithName("Budget Boats")
                .WithPriceRange(null, 100000)
                .WithYearRange(2000, null);
        }

        public SavedSearch Build() => _search;
    }

    #endregion

    #region User Favorite Builder

    /// <summary>
    /// Fluent builder for UserFavorite entities.
    /// </summary>
    public class UserFavoriteBuilder
    {
        private readonly UserFavorite _favorite;

        public UserFavoriteBuilder()
        {
            var id = Interlocked.Increment(ref _nextFavoriteId);
            _favorite = new UserFavorite
            {
                Id = id,
                CreatedDate = DateTime.UtcNow
            };
        }

        public UserFavoriteBuilder WithId(int id)
        {
            _favorite.Id = id;
            return this;
        }

        public UserFavoriteBuilder ForUser(User user)
        {
            _favorite.UserId = user.Id;
            _favorite.User = user;
            return this;
        }

        public UserFavoriteBuilder ForUserId(int userId)
        {
            _favorite.UserId = userId;
            return this;
        }

        public UserFavoriteBuilder ForBoat(BoatListing boat)
        {
            _favorite.BoatListingId = boat.Id;
            _favorite.BoatListing = boat;
            return this;
        }

        public UserFavoriteBuilder ForBoatId(int boatId)
        {
            _favorite.BoatListingId = boatId;
            return this;
        }

        public UserFavoriteBuilder WithNotes(string notes)
        {
            _favorite.Notes = notes;
            return this;
        }

        public UserFavoriteBuilder WithCreatedDate(DateTime date)
        {
            _favorite.CreatedDate = date;
            return this;
        }

        public UserFavorite Build() => _favorite;
    }

    #endregion

    #region Price History Builder

    /// <summary>
    /// Fluent builder for PriceHistory entities.
    /// </summary>
    public class PriceHistoryBuilder
    {
        private readonly PriceHistory _history;

        public PriceHistoryBuilder()
        {
            var id = Interlocked.Increment(ref _nextPriceHistoryId);
            _history = new PriceHistory
            {
                Id = id,
                RecordedDate = DateTime.UtcNow
            };
        }

        public PriceHistoryBuilder WithId(int id)
        {
            _history.Id = id;
            return this;
        }

        public PriceHistoryBuilder ForBoat(BoatListing boat)
        {
            _history.BoatListingId = boat.Id;
            _history.BoatListing = boat;
            return this;
        }

        public PriceHistoryBuilder ForBoatId(int boatId)
        {
            _history.BoatListingId = boatId;
            return this;
        }

        public PriceHistoryBuilder WithPrice(decimal price)
        {
            _history.Price = price;
            return this;
        }

        public PriceHistoryBuilder WithOldPrice(decimal oldPrice)
        {
            _history.OldPrice = oldPrice;
            return this;
        }

        public PriceHistoryBuilder WithRecordedDate(DateTime date)
        {
            _history.RecordedDate = date;
            return this;
        }

        public PriceHistoryBuilder WithNotes(string notes)
        {
            _history.Notes = notes;
            return this;
        }

        public PriceHistory Build() => _history;
    }

    #endregion
}
