using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// Strongly-typed class for extracted boat listing data from scraper pipeline.
/// Replaces Dictionary&lt;string, object&gt; for type safety and IntelliSense support.
/// Field names use snake_case to match Python/JSON serialization conventions.
/// </summary>
public class ExtractedListingData
{
    // ============ REQUIRED FIELDS ============

    /// <summary>The listing title/name</summary>
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    /// <summary>The asking price (numeric value only)</summary>
    [JsonPropertyName("price")]
    public decimal? Price { get; set; }

    /// <summary>The manufacturer/builder (e.g., Catalina, Beneteau, Hunter)</summary>
    [JsonPropertyName("make")]
    public string? Make { get; set; }

    /// <summary>The model name (e.g., 380, Oceanis 41)</summary>
    [JsonPropertyName("model")]
    public string? Model { get; set; }

    /// <summary>The year of manufacture</summary>
    [JsonPropertyName("year")]
    public int? Year { get; set; }

    /// <summary>The overall length in feet</summary>
    [JsonPropertyName("length_overall")]
    public decimal? LengthOverall { get; set; }

    /// <summary>The URL to the full listing details</summary>
    [JsonPropertyName("source_url")]
    public string? SourceUrl { get; set; }

    /// <summary>Website name (YachtWorld, Boats.com, etc.)</summary>
    [JsonPropertyName("source")]
    public string? Source { get; set; }

    // ============ IDENTIFICATION ============

    /// <summary>Listing ID from the source website</summary>
    [JsonPropertyName("external_listing_id")]
    public string? ExternalListingId { get; set; }

    /// <summary>Sailboat, Motorboat, etc.</summary>
    [JsonPropertyName("boat_type")]
    public string? BoatType { get; set; }

    // ============ LOCATION DETAILS ============

    /// <summary>The city location</summary>
    [JsonPropertyName("city")]
    public string? City { get; set; }

    /// <summary>The state/province</summary>
    [JsonPropertyName("state")]
    public string? State { get; set; }

    /// <summary>The country</summary>
    [JsonPropertyName("country")]
    public string? Country { get; set; }

    /// <summary>GPS latitude coordinate</summary>
    [JsonPropertyName("latitude")]
    public decimal? Latitude { get; set; }

    /// <summary>GPS longitude coordinate</summary>
    [JsonPropertyName("longitude")]
    public decimal? Longitude { get; set; }

    // ============ PHYSICAL SPECIFICATIONS ============

    /// <summary>Width in feet</summary>
    [JsonPropertyName("beam")]
    public decimal? Beam { get; set; }

    /// <summary>Depth in feet</summary>
    [JsonPropertyName("draft")]
    public decimal? Draft { get; set; }

    /// <summary>Weight in pounds</summary>
    [JsonPropertyName("displacement")]
    public decimal? Displacement { get; set; }

    // ============ CONSTRUCTION ============

    /// <summary>Hull construction material (Fiberglass, Steel, Wood, etc.)</summary>
    [JsonPropertyName("hull_material")]
    public string? HullMaterial { get; set; }

    /// <summary>Hull type (Monohull, Catamaran, Trimaran)</summary>
    [JsonPropertyName("hull_configuration")]
    public string? HullConfiguration { get; set; }

    /// <summary>Keel configuration (Full keel, Fin keel, Wing keel, etc.)</summary>
    [JsonPropertyName("keel_type")]
    public string? KeelType { get; set; }

    // ============ SAIL CONFIGURATION ============

    /// <summary>Sail rig type (Sloop, Cutter, Ketch, etc.)</summary>
    [JsonPropertyName("rig_type")]
    public string? RigType { get; set; }

    /// <summary>Mainsail area in square feet</summary>
    [JsonPropertyName("mainsail_area")]
    public decimal? MainsailArea { get; set; }

    /// <summary>Jib area in square feet</summary>
    [JsonPropertyName("jib_area")]
    public decimal? JibArea { get; set; }

    /// <summary>Total sail area in square feet</summary>
    [JsonPropertyName("total_sail_area")]
    public decimal? TotalSailArea { get; set; }

    // ============ ENGINE DETAILS ============

    /// <summary>Engine fuel type (Diesel, Gas, Electric, Outboard, etc.)</summary>
    [JsonPropertyName("engine_type")]
    public string? EngineType { get; set; }

    /// <summary>Engine manufacturer</summary>
    [JsonPropertyName("engine_make")]
    public string? EngineMake { get; set; }

    /// <summary>Engine horsepower</summary>
    [JsonPropertyName("engine_horsepower")]
    public int? EngineHorsepower { get; set; }

    /// <summary>Engine year</summary>
    [JsonPropertyName("engine_year")]
    public int? EngineYear { get; set; }

    /// <summary>Engine hours</summary>
    [JsonPropertyName("engine_hours")]
    public int? EngineHours { get; set; }

    // ============ ACCOMMODATIONS ============

    /// <summary>Number of sleeping berths</summary>
    [JsonPropertyName("berths")]
    public int? Berths { get; set; }

    /// <summary>Number of heads/bathrooms</summary>
    [JsonPropertyName("heads")]
    public int? Heads { get; set; }

    /// <summary>Number of cabins</summary>
    [JsonPropertyName("cabins")]
    public int? Cabins { get; set; }

    // ============ CAPACITIES ============

    /// <summary>Fuel tank capacity in gallons</summary>
    [JsonPropertyName("fuel_capacity")]
    public decimal? FuelCapacity { get; set; }

    /// <summary>Fresh water capacity in gallons</summary>
    [JsonPropertyName("water_capacity")]
    public decimal? WaterCapacity { get; set; }

    /// <summary>Holding tank capacity in gallons</summary>
    [JsonPropertyName("holding_tank_capacity")]
    public decimal? HoldingTankCapacity { get; set; }

    // ============ CONDITION & SURVEY ============

    /// <summary>Condition grade: New, Excellent, Good, Fair, Poor (canonical categories). Null if unknown.</summary>
    [JsonPropertyName("condition")]
    public string? Condition { get; set; }

    /// <summary>Last survey date (ISO format)</summary>
    [JsonPropertyName("last_survey_date")]
    public DateTime? LastSurveyDate { get; set; }

    /// <summary>Surveyor name</summary>
    [JsonPropertyName("surveyor")]
    public string? Surveyor { get; set; }

    // ============ FEATURES ============

    /// <summary>Equipment and features (list of short strings, e.g. ["Windlass","Bimini"])</summary>
    [JsonPropertyName("equipment")]
    public List<string>? Equipment { get; set; }

    /// <summary>Electronics and navigation equipment (list of short strings)</summary>
    [JsonPropertyName("electronics")]
    public List<string>? Electronics { get; set; }

    /// <summary>Safety equipment and features (list of short strings)</summary>
    [JsonPropertyName("safety")]
    public List<string>? Safety { get; set; }

    // ============ BROKER/SELLER INFO ============

    /// <summary>Broker or seller name</summary>
    [JsonPropertyName("broker_name")]
    public string? BrokerName { get; set; }

    /// <summary>Brokerage company name</summary>
    [JsonPropertyName("broker_company")]
    public string? BrokerCompany { get; set; }

    /// <summary>Contact phone number</summary>
    [JsonPropertyName("broker_phone")]
    public string? BrokerPhone { get; set; }

    /// <summary>Contact email address</summary>
    [JsonPropertyName("broker_email")]
    public string? BrokerEmail { get; set; }

    /// <summary>Dealer, Private Party, Broker, etc.</summary>
    [JsonPropertyName("seller_type")]
    public string? SellerType { get; set; }

    // ============ ADDITIONAL ENGINE FIELDS ============

    /// <summary>Engine model name (e.g., "3GM30F", "M25XPB")</summary>
    [JsonPropertyName("engine_model")]
    public string? EngineModel { get; set; }

    /// <summary>Fuel type separate from engine type (Diesel, Gasoline, Electric)</summary>
    [JsonPropertyName("fuel_type")]
    public string? FuelType { get; set; }

    /// <summary>Engine description string from marketplace listings</summary>
    [JsonPropertyName("engine_info")]
    public string? EngineInfo { get; set; }

    /// <summary>Total engine power in HP</summary>
    [JsonPropertyName("total_power")]
    public int? TotalPower { get; set; }

    // ============ ADDITIONAL SELLER FIELDS ============

    /// <summary>Seller/dealer name (distinct from broker_name in some schemas)</summary>
    [JsonPropertyName("seller_name")]
    public string? SellerName { get; set; }

    // ============ PRICING METADATA ============

    /// <summary>Currency code: USD, EUR, GBP, CAD, AUD</summary>
    [JsonPropertyName("price_currency")]
    public string? PriceCurrency { get; set; }

    /// <summary>Price status: listed, reduced, contact, auction</summary>
    [JsonPropertyName("price_status")]
    public string? PriceStatus { get; set; }

    // ============ PERFORMANCE ============

    /// <summary>Cruising speed in knots</summary>
    [JsonPropertyName("cruising_speed")]
    public decimal? CruisingSpeed { get; set; }

    /// <summary>Maximum speed in knots</summary>
    [JsonPropertyName("max_speed")]
    public decimal? MaxSpeed { get; set; }

    // ============ ADDITIONAL DIMENSIONS ============

    /// <summary>Bridge clearance / mast height in feet</summary>
    [JsonPropertyName("bridge_clearance")]
    public decimal? BridgeClearance { get; set; }

    // ============ CLASSIFICATION ============

    /// <summary>Boat class: Monohull, Catamaran, Trimaran</summary>
    [JsonPropertyName("boat_class")]
    public string? BoatClass { get; set; }

    /// <summary>Naval architect/designer name</summary>
    [JsonPropertyName("designer")]
    public string? Designer { get; set; }

    // ============ COMBINED LOCATION ============

    /// <summary>Combined location string (city, state/country) from Python listing schema</summary>
    [JsonPropertyName("location")]
    public string? Location { get; set; }

    // ============ SAFETY ALIAS ============

    /// <summary>Safety equipment alias (Python listing schema uses safety_equipment instead of safety)</summary>
    [JsonPropertyName("safety_equipment")]
    public List<string>? SafetyEquipment { get; set; }

    // ============ ADDITIONAL CONTENT ============

    /// <summary>Brief 1-2 sentence summary</summary>
    [JsonPropertyName("short_description")]
    public string? ShortDescription { get; set; }

    /// <summary>Recent upgrades as JSON array string</summary>
    [JsonPropertyName("recent_upgrades")]
    public string? RecentUpgrades { get; set; }

    // ============ IMAGES ============

    /// <summary>Primary listing image URL</summary>
    [JsonPropertyName("main_image_url")]
    public string? MainImageUrl { get; set; }

    /// <summary>List of all image URLs</summary>
    [JsonPropertyName("images")]
    public List<string>? Images { get; set; }

    // ============ CONTENT ============

    /// <summary>Polished LLM-synthesized marketing description (primary UI display).</summary>
    [JsonPropertyName("description")]
    public string? Description { get; set; }

    // ============ EXTRACTION METADATA ============

    /// <summary>Confidence score from the extraction process (0.0 to 1.0)</summary>
    [JsonPropertyName("confidence_score")]
    public decimal? ConfidenceScore { get; set; }

    /// <summary>Extraction quality score (0.0 to 1.0)</summary>
    [JsonPropertyName("extraction_quality")]
    public double? ExtractionQuality { get; set; }

    /// <summary>URL of the detail page (alias for source_url used by some extractors)</summary>
    [JsonPropertyName("detail_url")]
    public string? DetailUrl { get; set; }

    // ============ HELPER METHODS ============

    /// <summary>
    /// Gets the effective source URL, preferring source_url over detail_url
    /// </summary>
    public string? GetEffectiveSourceUrl() => SourceUrl ?? DetailUrl;

    /// <summary>
    /// Checks if this listing has minimum required data to be valid
    /// </summary>
    public bool HasMinimumRequiredData() =>
        !string.IsNullOrWhiteSpace(Title) ||
        !string.IsNullOrWhiteSpace(Make) ||
        !string.IsNullOrWhiteSpace(Model) ||
        Price > 0;

    /// <summary>
    /// Creates a shallow copy of this listing data
    /// </summary>
    public ExtractedListingData Clone()
    {
        var clone = (ExtractedListingData)MemberwiseClone();
        // Deep copy the images list
        if (Images != null)
        {
            clone.Images = new List<string>(Images);
        }
        return clone;
    }
}
