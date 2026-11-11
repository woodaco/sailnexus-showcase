using SailNexus.Models.Enums;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers
{
    /// <summary>
    /// Generic JSON converter that serializes any enum as snake_case_lower string for Python compatibility.
    /// Uses built-in JsonStringEnumConverter with SnakeCaseLower naming policy.
    /// </summary>
    public class SnakeCaseEnumConverter<T> : JsonStringEnumConverter<T> where T : struct, Enum
    {
        public SnakeCaseEnumConverter() : base(JsonNamingPolicy.SnakeCaseLower) { }
    }

    /// <summary>
    /// Resilient converter for ExtractionMode that defaults to Llm for any unknown/invalid values.
    /// This handles legacy data that may have had other extraction modes like "hybrid", "css", etc.
    /// </summary>
    public class ResilientExtractionModeConverter : JsonConverter<ExtractionMode>
    {
        public override ExtractionMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null)
            {
                return ExtractionMode.Llm;
            }

            if (reader.TokenType == JsonTokenType.String)
            {
                var value = reader.GetString();
                if (string.IsNullOrEmpty(value) ||
                    value.Equals("llm", StringComparison.OrdinalIgnoreCase))
                {
                    return ExtractionMode.Llm;
                }
                // Any other value (hybrid, css, xpath, json_css, etc.) defaults to Llm
                // since Llm is now the only supported extraction method
                return ExtractionMode.Llm;
            }

            // For any other token type, default to Llm
            return ExtractionMode.Llm;
        }

        public override void Write(Utf8JsonWriter writer, ExtractionMode value, JsonSerializerOptions options)
        {
            writer.WriteStringValue("llm");
        }
    }

    public class Crawl4AiRequest
    {
        [JsonPropertyName("url")]
        public required string Url { get; set; }

        [JsonPropertyName("config")]
        public required CrawlerRunConfig Config { get; set; }

        [JsonPropertyName("run_id")]
        public required int RunId { get; set; }


        [JsonPropertyName("scraper_id")]
        public required int ScraperId { get; set; }  // The scraper configuration ID

        [JsonPropertyName("browser_config")]
        public BrowserConfig? BrowserConfig { get; set; }

        [JsonPropertyName("data_type")]
        [JsonConverter(typeof(SnakeCaseEnumConverter<ScraperDataType>))]
        public ScraperDataType DataType { get; set; } = ScraperDataType.Generic;

        [JsonPropertyName("use_intelligent_discovery")]
        public bool UseIntelligentDiscovery { get; set; } = false;

        [JsonPropertyName("discovery_config")]
        public DiscoveryConfig? DiscoveryConfig { get; set; }

        [JsonPropertyName("force_rescrape")]
        public bool ForceRescrape { get; set; } = false;  // Bypass visited URL tracking to allow re-scraping
    }

    public class BrowserConfig
    {
        [JsonPropertyName("headless")]
        public bool Headless { get; set; } = true;

        [JsonPropertyName("java_script_enabled")]
        public bool JavaScriptEnabled { get; set; } = true;

        [JsonPropertyName("user_agent")]
        public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36";
    }

    /// <summary>
    /// Extraction mode for the scraper. LLM is the ONLY supported method.
    /// </summary>
    public enum ExtractionMode
    {
        /// <summary>Use LLM for extraction - the ONLY supported method</summary>
        Llm
    }

    public class CrawlerRunConfig
    {
        [JsonPropertyName("wait_until")]
        public string WaitUntil { get; set; } = "networkidle";

        [JsonPropertyName("page_timeout")]
        public int PageTimeout { get; set; } = 45000;

        [JsonPropertyName("simulate_user")]
        public bool SimulateUser { get; set; } = true;

        [JsonPropertyName("magic")]
        public bool Magic { get; set; } = true;

        [JsonPropertyName("override_navigator")]
        public bool OverrideNavigator { get; set; } = true;

        [JsonPropertyName("screenshot")]
        public bool Screenshot { get; set; } = false;

        [JsonPropertyName("exclude_external_links")]
        public bool ExcludeExternalLinks { get; set; } = true;

        [JsonPropertyName("excluded_tags")]
        public List<string> ExcludedTags { get; set; } = new List<string> { "nav", "footer", "aside", "script", "style" };

        /// <summary>
        /// Extraction mode - LLM is the ONLY supported method
        /// </summary>
        [JsonPropertyName("extraction_mode")]
        [JsonConverter(typeof(ResilientExtractionModeConverter))]
        public ExtractionMode ExtractionMode { get; set; } = ExtractionMode.Llm;

        /// <summary>
        /// Domain hint for the site-template seeder.
        /// </summary>
        [JsonPropertyName("template_domain")]
        public string? TemplateDomain { get; set; }

        /// <summary>
        /// LLM extraction strategy configuration
        /// </summary>
        [JsonPropertyName("extraction_strategy")]
        public LLMExtractionStrategy? ExtractionStrategy { get; set; }
    }

    public class LLMExtractionStrategy
    {
        [JsonPropertyName("provider")]
        public required string Provider { get; set; }

        [JsonPropertyName("model")]
        public required string Model { get; set; }

        [JsonPropertyName("base_url")]
        public required string BaseUrl { get; set; }

        [JsonPropertyName("instruction")]
        public required string Instruction { get; set; }

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; } = 0.1;

        [JsonPropertyName("extraction_schema")]
        public BoatListingSchema? Schema { get; set; }
    }

    public class VirtualScrollConfig
    {
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; } = true;

        [JsonPropertyName("container_selector")]
        public string ContainerSelector { get; set; } = "body";

        [JsonPropertyName("scroll_count")]
        public int ScrollCount { get; set; } = 10;

        [JsonPropertyName("scroll_by")]
        public string ScrollBy { get; set; } = "viewport";

        [JsonPropertyName("wait_after_scroll")]
        public double WaitAfterScroll { get; set; } = 1.0;

        [JsonPropertyName("check_interval")]
        public double CheckInterval { get; set; } = 0.5;

        [JsonPropertyName("timeout")]
        public int Timeout { get; set; } = 30;

        [JsonPropertyName("auto_merge_content")]
        public bool AutoMergeContent { get; set; } = true;

        [JsonPropertyName("merge_method")]
        public string MergeMethod { get; set; } = "append";
    }

    public class AdaptiveStrategyConfig
    {
        [JsonPropertyName("strategy")]
        public string Strategy { get; set; } = "embedding";

        [JsonPropertyName("confidence_threshold")]
        public double ConfidenceThreshold { get; set; } = 0.8;

        [JsonPropertyName("min_gain_threshold")]
        public double MinGainThreshold { get; set; } = 0.1;

        [JsonPropertyName("top_k_links")]
        public int TopKLinks { get; set; } = 10;

        [JsonPropertyName("max_pages")]
        public int MaxPages { get; set; } = 100;

        [JsonPropertyName("patience")]
        public int Patience { get; set; } = 3;

        [JsonPropertyName("score_decay_factor")]
        public double ScoreDecayFactor { get; set; } = 0.95;

        [JsonPropertyName("adaptive_threshold")]
        public double AdaptiveThreshold { get; set; } = 0.5;

        [JsonPropertyName("max_retries")]
        public int MaxRetries { get; set; } = 2;

        [JsonPropertyName("concurrent_requests")]
        public int ConcurrentRequests { get; set; } = 5;

        [JsonPropertyName("enable_feedback_loop")]
        public bool EnableFeedbackLoop { get; set; } = true;

        [JsonPropertyName("diversification_factor")]
        public double DiversificationFactor { get; set; } = 0.2;

        // Embedding strategy specific
        [JsonPropertyName("embedding_model")]
        public string EmbeddingModel { get; set; } = "sentence-transformers/all-MiniLM-L6-v2";

        [JsonPropertyName("n_query_variations")]
        public int NQueryVariations { get; set; } = 15;

        [JsonPropertyName("embedding_min_confidence_threshold")]
        public double EmbeddingMinConfidenceThreshold { get; set; } = 0.2;

        [JsonPropertyName("semantic_similarity_threshold")]
        public double SemanticSimilarityThreshold { get; set; } = 0.6;

        [JsonPropertyName("query_expansion_method")]
        public string QueryExpansionMethod { get; set; } = "llm";

        [JsonPropertyName("enable_query_refinement")]
        public bool EnableQueryRefinement { get; set; } = true;

        [JsonPropertyName("clustering_threshold")]
        public double ClusteringThreshold { get; set; } = 0.7;

        [JsonPropertyName("cross_reference_boost")]
        public double CrossReferenceBoost { get; set; } = 1.2;

        [JsonPropertyName("topic_drift_detection")]
        public bool TopicDriftDetection { get; set; } = true;

        [JsonPropertyName("adaptive_query_weights")]
        public bool AdaptiveQueryWeights { get; set; } = true;

        // Statistical strategy specific
        [JsonPropertyName("feature_extractors")]
        public List<string> FeatureExtractors { get; set; } = new List<string> { "url_pattern", "content_similarity", "link_density" };

        [JsonPropertyName("statistical_model")]
        public string StatisticalModel { get; set; } = "logistic_regression";

        [JsonPropertyName("feature_weights")]
        public Dictionary<string, double> FeatureWeights { get; set; } = new Dictionary<string, double>
        {
            { "url_pattern", 0.3 },
            { "content_similarity", 0.4 },
            { "link_density", 0.3 }
        };

        [JsonPropertyName("learning_rate")]
        public double LearningRate { get; set; } = 0.01;

        [JsonPropertyName("regularization")]
        public double Regularization { get; set; } = 0.1;
    }

    public class DispatcherConfig
    {
        [JsonPropertyName("dispatcher_type")]
        public string DispatcherType { get; set; } = "auto";

        [JsonPropertyName("memory_threshold_percent")]
        public double MemoryThresholdPercent { get; set; } = 70.0;

        [JsonPropertyName("max_concurrent_sessions")]
        public int MaxConcurrentSessions { get; set; } = 10;

        [JsonPropertyName("memory_check_interval")]
        public double MemoryCheckInterval { get; set; } = 1.0;

        [JsonPropertyName("dispatcher_grace_period")]
        public double DispatcherGracePeriod { get; set; } = 5.0;

        [JsonPropertyName("dispatcher_aggressive_mode")]
        public bool DispatcherAggressiveMode { get; set; } = false;

        [JsonPropertyName("memory_recovery_threshold")]
        public double MemoryRecoveryThreshold { get; set; } = 60.0;

        [JsonPropertyName("dispatcher_burst_allowance")]
        public int DispatcherBurstAllowance { get; set; } = 3;
    }

    public class DiscoveryConfig
    {
        [JsonPropertyName("url_patterns")]
        public List<string> UrlPatterns { get; set; } = new List<string> { "*" };

        [JsonPropertyName("exclude_patterns")]
        public List<string> ExcludePatterns { get; set; } = new List<string>();

        [JsonPropertyName("keywords")]
        public List<string> Keywords { get; set; } = new List<string>();

        [JsonPropertyName("content_query")]
        public string ContentQuery { get; set; } = "";

        [JsonPropertyName("max_depth")]
        public int MaxDepth { get; set; } = 2;

        [JsonPropertyName("max_pages")]
        public int MaxPages { get; set; } = 50;

        [JsonPropertyName("max_listings_to_process")]
        public int MaxListingsToProcess { get; set; } = 10;

        [JsonPropertyName("score_threshold")]
        public double ScoreThreshold { get; set; } = 0.3;

        [JsonPropertyName("relevance_threshold")]
        public double RelevanceThreshold { get; set; } = 0.4;

        [JsonPropertyName("fallback_patterns")]
        public List<string> FallbackPatterns { get; set; } = new List<string>();

        [JsonPropertyName("strategy")]
        public string Strategy { get; set; } = "best_first";

        [JsonPropertyName("include_external")]
        public bool IncludeExternal { get; set; } = false;

        [JsonPropertyName("scorer_weight")]
        public double ScorerWeight { get; set; } = 0.8;

        [JsonPropertyName("page_timeout")]
        public int PageTimeout { get; set; } = 30000;

        [JsonPropertyName("simulate_user")]
        public bool SimulateUser { get; set; } = true;

        [JsonPropertyName("magic")]
        public bool Magic { get; set; } = true;

        [JsonPropertyName("word_count_threshold")]
        public int WordCountThreshold { get; set; } = 50;

        [JsonPropertyName("bypass_cache")]
        public bool BypassCache { get; set; } = true;

        [JsonPropertyName("use_sitemap_fallback")]
        public bool UseSitemapFallback { get; set; } = true;

        [JsonPropertyName("use_adaptive_fallback")]
        public bool UseAdaptiveFallback { get; set; } = false;

        [JsonPropertyName("min_results_threshold")]
        public int MinResultsThreshold { get; set; } = 3;

        [JsonPropertyName("adaptive_query")]
        public string AdaptiveQuery { get; set; } = "";

        [JsonPropertyName("adaptive_confidence")]
        public double AdaptiveConfidence { get; set; } = 0.6;

        [JsonPropertyName("adaptive_strategy")]
        public string AdaptiveStrategy { get; set; } = "statistical";

        [JsonPropertyName("adaptive_max_pages")]
        public int AdaptiveMaxPages { get; set; } = 20;

        [JsonPropertyName("adaptive_top_k")]
        public int AdaptiveTopK { get; set; } = 10;

        [JsonPropertyName("verbose")]
        public bool Verbose { get; set; } = true;

        [JsonPropertyName("validation_config")]
        public ValidationConfig? ValidationConfig { get; set; }

        [JsonPropertyName("extraction_config")]
        public ExtractionConfig? ExtractionConfig { get; set; }

        // New virtual scrolling and adaptive features
        [JsonPropertyName("virtual_scroll_config")]
        public VirtualScrollConfig? VirtualScrollConfig { get; set; }

        [JsonPropertyName("adaptive_strategy_config")]
        public AdaptiveStrategyConfig? AdaptiveStrategyConfig { get; set; }

        [JsonPropertyName("dispatcher_config")]
        public DispatcherConfig? DispatcherConfig { get; set; }
    }

    public class ValidationConfig
    {
        [JsonPropertyName("required_fields")]
        public List<string> RequiredFields { get; set; } = new List<string>();

        [JsonPropertyName("min_description_length")]
        public int MinDescriptionLength { get; set; } = 50;

        [JsonPropertyName("max_description_length")]
        public int MaxDescriptionLength { get; set; } = 50000;

        [JsonPropertyName("forbidden_indicators")]
        public List<string> ForbiddenIndicators { get; set; } = new List<string>();

        [JsonPropertyName("quality_indicators")]
        public List<string> QualityIndicators { get; set; } = new List<string>();

        [JsonPropertyName("min_quality_score")]
        public int MinQualityScore { get; set; } = 2;

        [JsonPropertyName("min_numeric_fields")]
        public int MinNumericFields { get; set; } = 2;

        [JsonPropertyName("min_price")]
        public double MinPrice { get; set; } = 1000;

        [JsonPropertyName("max_price")]
        public double MaxPrice { get; set; } = 50000000;
    }

    public class ExtractionConfig
    {
        [JsonPropertyName("css_selectors")]
        public Dictionary<string, string> CssSelectors { get; set; } = new Dictionary<string, string>();

        [JsonPropertyName("xpath_selectors")]
        public Dictionary<string, string> XpathSelectors { get; set; } = new Dictionary<string, string>();

        [JsonPropertyName("content_areas")]
        public List<string> ContentAreas { get; set; } = new List<string>();

        [JsonPropertyName("exclude_areas")]
        public List<string> ExcludeAreas { get; set; } = new List<string>();

        [JsonPropertyName("data_array_key")]
        public string? DataArrayKey { get; set; }

        [JsonPropertyName("data_type_mappings")]
        public Dictionary<string, string> DataTypeMappings { get; set; } = new Dictionary<string, string>();

        [JsonPropertyName("url_fields")]
        public List<string> UrlFields { get; set; } = new List<string> { "detail_url", "url", "link", "href" };
    }

    public class DomainConfig
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("target_data_types")]
        public List<string> TargetDataTypes { get; set; } = new List<string>();

        [JsonPropertyName("target_domains")]
        public List<string> TargetDomains { get; set; } = new List<string>();

        [JsonPropertyName("url_patterns")]
        public List<string> UrlPatterns { get; set; } = new List<string>();

        [JsonPropertyName("keywords")]
        public List<string> Keywords { get; set; } = new List<string>();

        [JsonPropertyName("enhanced_data_type")]
        public string? EnhancedDataType { get; set; }

        [JsonPropertyName("extraction_strategy")]
        public DomainExtractionStrategyConfig? ExtractionStrategy { get; set; }
    }

    /// <summary>
    /// Strongly-typed extraction strategy configuration for domain configs.
    /// Replaces Dictionary&lt;string, object&gt; for type safety.
    /// </summary>
    public class DomainExtractionStrategyConfig
    {
        /// <summary>Strategy type (css, xpath, llm, json_css, etc.)</summary>
        [JsonPropertyName("type")]
        public string Type { get; set; } = "llm";

        /// <summary>Instruction for LLM-based extraction</summary>
        [JsonPropertyName("instruction")]
        public string? Instruction { get; set; }

        /// <summary>JSON schema for structured extraction</summary>
        [JsonPropertyName("schema")]
        public BoatListingSchema? Schema { get; set; }

        /// <summary>CSS selectors for CSS-based extraction</summary>
        [JsonPropertyName("css_selectors")]
        public Dictionary<string, string>? CssSelectors { get; set; }

        /// <summary>XPath selectors for XPath-based extraction</summary>
        [JsonPropertyName("xpath_selectors")]
        public Dictionary<string, string>? XpathSelectors { get; set; }

        /// <summary>Fields to extract</summary>
        [JsonPropertyName("fields")]
        public List<string>? Fields { get; set; }

        /// <summary>Provider for LLM extraction (local, openai, etc.)</summary>
        [JsonPropertyName("provider")]
        public string? Provider { get; set; }

        /// <summary>Model for LLM extraction</summary>
        [JsonPropertyName("model")]
        public string? Model { get; set; }

        /// <summary>Base URL for LLM service</summary>
        [JsonPropertyName("base_url")]
        public string? BaseUrl { get; set; }

        /// <summary>Temperature for LLM extraction</summary>
        [JsonPropertyName("temperature")]
        public double? Temperature { get; set; }

        /// <summary>Base selector for scoped extraction</summary>
        [JsonPropertyName("base_selector")]
        public string? BaseSelector { get; set; }

        /// <summary>Whether extraction is verbose</summary>
        [JsonPropertyName("verbose")]
        public bool? Verbose { get; set; }
    }

    // STRONGLY-TYPED SCHEMA CLASSES FOR TYPE SAFETY
    public class BoatListingSchema
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "array";

        [JsonPropertyName("items")]
        public BoatListingItem Items { get; set; } = new BoatListingItem();
    }

    public class BoatListingItem
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "object";

        [JsonPropertyName("properties")]
        public BoatListingProperties Properties { get; set; } = new BoatListingProperties();

        [JsonPropertyName("required")]
        public List<string> Required { get; set; } = new List<string> { "title", "source_url" };
    }

    public class BoatListingProperties
    {
        // REQUIRED FIELDS
        [JsonPropertyName("title")]
        public SchemaProperty Title { get; set; } = new SchemaProperty { Type = "string", Description = "The listing title/name" };

        [JsonPropertyName("price")]
        public SchemaProperty Price { get; set; } = new SchemaProperty { Type = "number", Description = "The asking price (numeric value only, remove currency symbols and commas)" };

        [JsonPropertyName("make")]
        public SchemaProperty Make { get; set; } = new SchemaProperty { Type = "string", Description = "The manufacturer/builder (e.g., Catalina, Beneteau, Hunter)" };

        [JsonPropertyName("model")]
        public SchemaProperty Model { get; set; } = new SchemaProperty { Type = "string", Description = "The model name (e.g., 380, Oceanis 41)" };

        [JsonPropertyName("year")]
        public SchemaProperty Year { get; set; } = new SchemaProperty { Type = "integer", Description = "The year of manufacture" };

        [JsonPropertyName("length_overall")]
        public SchemaProperty LengthOverall { get; set; } = new SchemaProperty { Type = "number", Description = "The overall length in feet (numeric, remove 'ft')" };

        [JsonPropertyName("source_url")]
        public SchemaProperty SourceUrl { get; set; } = new SchemaProperty { Type = "string", Description = "The URL to the full listing details" };

        [JsonPropertyName("source")]
        public SchemaProperty Source { get; set; } = new SchemaProperty { Type = "string", Description = "Website name (YachtWorld, Boats.com, etc.)" };

        // IDENTIFICATION
        [JsonPropertyName("external_listing_id")]
        public SchemaProperty ExternalListingId { get; set; } = new SchemaProperty { Type = "string", Description = "Listing ID from the source website" };

        [JsonPropertyName("boat_type")]
        public SchemaProperty BoatType { get; set; } = new SchemaProperty { Type = "string", Description = "Sailboat, Motorboat, etc." };

        // LOCATION DETAILS
        [JsonPropertyName("city")]
        public SchemaProperty City { get; set; } = new SchemaProperty { Type = "string", Description = "The city location" };

        [JsonPropertyName("state")]
        public SchemaProperty State { get; set; } = new SchemaProperty { Type = "string", Description = "The state/province" };

        [JsonPropertyName("country")]
        public SchemaProperty Country { get; set; } = new SchemaProperty { Type = "string", Description = "The country" };

        [JsonPropertyName("latitude")]
        public SchemaProperty Latitude { get; set; } = new SchemaProperty { Type = "number", Description = "GPS latitude coordinate" };

        [JsonPropertyName("longitude")]
        public SchemaProperty Longitude { get; set; } = new SchemaProperty { Type = "number", Description = "GPS longitude coordinate" };

        // PHYSICAL SPECIFICATIONS
        [JsonPropertyName("beam")]
        public SchemaProperty Beam { get; set; } = new SchemaProperty { Type = "number", Description = "Width in feet (numeric)" };

        [JsonPropertyName("draft")]
        public SchemaProperty Draft { get; set; } = new SchemaProperty { Type = "number", Description = "Depth in feet (numeric)" };

        [JsonPropertyName("displacement")]
        public SchemaProperty Displacement { get; set; } = new SchemaProperty { Type = "number", Description = "Weight in pounds (numeric)" };

        // CONSTRUCTION
        [JsonPropertyName("hull_material")]
        public SchemaProperty HullMaterial { get; set; } = new SchemaProperty { Type = "string", Description = "Hull construction material (Fiberglass, Steel, Wood, etc.)" };

        [JsonPropertyName("hull_configuration")]
        public SchemaProperty HullConfiguration { get; set; } = new SchemaProperty { Type = "string", Description = "Hull type (Monohull, Catamaran, Trimaran)" };

        [JsonPropertyName("keel_type")]
        public SchemaProperty KeelType { get; set; } = new SchemaProperty { Type = "string", Description = "Keel configuration (Full keel, Fin keel, Wing keel, etc.)" };

        // SAIL CONFIGURATION
        [JsonPropertyName("rig_type")]
        public SchemaProperty RigType { get; set; } = new SchemaProperty { Type = "string", Description = "Sail rig type (Sloop, Cutter, Ketch, etc.)" };

        [JsonPropertyName("mainsail_area")]
        public SchemaProperty MainsailArea { get; set; } = new SchemaProperty { Type = "number", Description = "Mainsail area in square feet" };

        [JsonPropertyName("jib_area")]
        public SchemaProperty JibArea { get; set; } = new SchemaProperty { Type = "number", Description = "Jib area in square feet" };

        [JsonPropertyName("total_sail_area")]
        public SchemaProperty TotalSailArea { get; set; } = new SchemaProperty { Type = "number", Description = "Total sail area in square feet" };

        // ENGINE DETAILS
        [JsonPropertyName("engine_type")]
        public SchemaProperty EngineType { get; set; } = new SchemaProperty { Type = "string", Description = "Engine fuel type (Diesel, Gas, Electric, Outboard, etc.)" };

        [JsonPropertyName("engine_make")]
        public SchemaProperty EngineMake { get; set; } = new SchemaProperty { Type = "string", Description = "Engine manufacturer" };

        [JsonPropertyName("engine_horsepower")]
        public SchemaProperty EngineHorsepower { get; set; } = new SchemaProperty { Type = "integer", Description = "Engine horsepower (numeric)" };

        [JsonPropertyName("engine_year")]
        public SchemaProperty EngineYear { get; set; } = new SchemaProperty { Type = "integer", Description = "Engine year (numeric)" };

        [JsonPropertyName("engine_hours")]
        public SchemaProperty EngineHours { get; set; } = new SchemaProperty { Type = "integer", Description = "Engine hours (numeric)" };

        // ACCOMMODATIONS
        [JsonPropertyName("berths")]
        public SchemaProperty Berths { get; set; } = new SchemaProperty { Type = "integer", Description = "Number of sleeping berths" };

        [JsonPropertyName("heads")]
        public SchemaProperty Heads { get; set; } = new SchemaProperty { Type = "integer", Description = "Number of heads/bathrooms" };

        [JsonPropertyName("cabins")]
        public SchemaProperty Cabins { get; set; } = new SchemaProperty { Type = "integer", Description = "Number of cabins" };

        // CAPACITIES
        [JsonPropertyName("fuel_capacity")]
        public SchemaProperty FuelCapacity { get; set; } = new SchemaProperty { Type = "number", Description = "Fuel tank capacity in gallons" };

        [JsonPropertyName("water_capacity")]
        public SchemaProperty WaterCapacity { get; set; } = new SchemaProperty { Type = "number", Description = "Fresh water capacity in gallons" };

        [JsonPropertyName("holding_tank_capacity")]
        public SchemaProperty HoldingTankCapacity { get; set; } = new SchemaProperty { Type = "number", Description = "Holding tank capacity in gallons" };

        // CONDITION & SURVEY
        [JsonPropertyName("condition")]
        public SchemaProperty Condition { get; set; } = new SchemaProperty { Type = "string", Description = "Overall condition (New, Used, Excellent, Good, Fair, Poor)" };

        [JsonPropertyName("last_survey_date")]
        public SchemaProperty LastSurveyDate { get; set; } = new SchemaProperty { Type = "string", Description = "Last survey date (ISO format)" };

        [JsonPropertyName("surveyor")]
        public SchemaProperty Surveyor { get; set; } = new SchemaProperty { Type = "string", Description = "Surveyor name" };

        // FEATURES
        [JsonPropertyName("equipment")]
        public SchemaProperty Equipment { get; set; } = new SchemaProperty { Type = "string", Description = "Equipment and features description" };

        [JsonPropertyName("electronics")]
        public SchemaProperty Electronics { get; set; } = new SchemaProperty { Type = "string", Description = "Electronics and navigation equipment" };

        [JsonPropertyName("safety")]
        public SchemaProperty Safety { get; set; } = new SchemaProperty { Type = "string", Description = "Safety equipment and features" };

        // BROKER/SELLER INFO
        [JsonPropertyName("broker_name")]
        public SchemaProperty BrokerName { get; set; } = new SchemaProperty { Type = "string", Description = "Broker or seller name" };

        [JsonPropertyName("broker_company")]
        public SchemaProperty BrokerCompany { get; set; } = new SchemaProperty { Type = "string", Description = "Brokerage company name" };

        [JsonPropertyName("broker_phone")]
        public SchemaProperty BrokerPhone { get; set; } = new SchemaProperty { Type = "string", Description = "Contact phone number" };

        [JsonPropertyName("broker_email")]
        public SchemaProperty BrokerEmail { get; set; } = new SchemaProperty { Type = "string", Description = "Contact email address" };

        [JsonPropertyName("seller_type")]
        public SchemaProperty SellerType { get; set; } = new SchemaProperty { Type = "string", Description = "Dealer, Private Party, Broker, etc." };

        // IMAGES
        [JsonPropertyName("main_image_url")]
        public SchemaProperty MainImageUrl { get; set; } = new SchemaProperty { Type = "string", Description = "Primary listing image URL" };

        // CONTENT
        [JsonPropertyName("description")]
        public SchemaProperty Description { get; set; } = new SchemaProperty { Type = "string", Description = "Full detailed description" };
    }

    public class SchemaProperty
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "";

        [JsonPropertyName("description")]
        public string Description { get; set; } = "";
    }
}
