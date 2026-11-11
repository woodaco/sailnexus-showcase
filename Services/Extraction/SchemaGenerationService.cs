using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;
using System.Text.RegularExpressions;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Service for dynamically generating JSON schemas from C# models for scraping
/// This ensures our scraping schemas stay in sync with database models
/// </summary>
public partial class SchemaGenerationService : ISchemaGenerationService
{
    private const string JsonTypeString = "string";
    private const string JsonTypeInteger = "integer";
    private const string JsonTypeNumber = "number";
    private const string JsonTypeBoolean = "boolean";

    [GeneratedRegex("([A-Z])")]
    private static partial Regex CamelCaseBoundaryRegex();

    [GeneratedRegex("([A-Z])")]
    private static partial Regex SnakeCaseBoundaryRegex();

    private readonly ILogger<SchemaGenerationService> _logger;

    public SchemaGenerationService(ILogger<SchemaGenerationService> logger)
    {
        _logger = logger;
    }

    public object GenerateBoatSpecsSchema()
    {
        _logger.LogDebug("Generating schema for Boat specifications from Boat model");
        return GenerateSchemaFromType<Boat>();
    }

    public object GenerateBoatListingSchema()
    {
        _logger.LogDebug("Generating schema for BoatListing from BoatListing model");
        return GenerateSchemaFromType<BoatListing>();
    }

    public object GenerateSchemaFromType<T>()
    {
        var type = typeof(T);
        var properties = new Dictionary<string, object>();
        var requiredFields = new List<string>();

        foreach (var prop in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            // Skip navigation properties and computed properties
            if (prop.GetCustomAttribute<NotMappedAttribute>() != null ||
                prop.PropertyType.IsGenericType && prop.PropertyType.GetGenericTypeDefinition() == typeof(ICollection<>) ||
                (prop.PropertyType.IsClass && prop.PropertyType != typeof(string) && !prop.PropertyType.IsValueType && !prop.PropertyType.IsGenericType))
            {
                continue;
            }

            // Only skip true internal/system fields - we want to capture everything valuable
            if (IsSystemOnlyField(prop.Name, type))
            {
                continue;
            }

            var propertySchema = GeneratePropertySchema(prop, type);
            if (propertySchema != null)
            {
                var propertyName = GetJsonPropertyName(prop.Name);
                properties[propertyName] = propertySchema;

                // Check if field is required (for scraping, we focus on core fields)
                if (prop.GetCustomAttribute<RequiredAttribute>() != null || IsRequiredForScraping(prop.Name, type))
                {
                    requiredFields.Add(propertyName);
                }
            }
        }

        return new
        {
            type = "object",
            properties = properties,
            required = requiredFields.ToArray()
        };
    }

    private object? GeneratePropertySchema(PropertyInfo prop, Type modelType)
    {
        var propertyType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;
        string jsonType;
        string description = GetPropertyDescription(prop, modelType);

        // Map C# types to JSON schema types
        if (propertyType == typeof(string))
        {
            jsonType = JsonTypeString;
        }
        else if (propertyType == typeof(int) || propertyType == typeof(long) || propertyType == typeof(short))
        {
            jsonType = JsonTypeInteger;
        }
        else if (propertyType == typeof(decimal) || propertyType == typeof(double) || propertyType == typeof(float))
        {
            jsonType = JsonTypeNumber;
        }
        else if (propertyType == typeof(bool))
        {
            jsonType = JsonTypeBoolean;
        }
        else if (propertyType == typeof(DateTime))
        {
            jsonType = JsonTypeString;
            description += " (ISO 8601 format)";
        }
        else
        {
            // Skip unknown types
            return null;
        }

        var schema = new Dictionary<string, object>
        {
            ["type"] = jsonType,
            ["description"] = description
        };

        var maxLengthAttr = prop.GetCustomAttribute<MaxLengthAttribute>();
        if (maxLengthAttr != null && jsonType == JsonTypeString)
        {
            schema["maxLength"] = maxLengthAttr.Length;
        }

        var stringLengthAttr = prop.GetCustomAttribute<StringLengthAttribute>();
        if (stringLengthAttr != null && jsonType == JsonTypeString)
        {
            schema["maxLength"] = stringLengthAttr.MaximumLength;
            if (stringLengthAttr.MinimumLength > 0)
            {
                schema["minLength"] = stringLengthAttr.MinimumLength;
            }
        }

        return schema;
    }

    private string GetPropertyDescription(PropertyInfo prop, Type modelType)
    {
        var name = prop.Name;
        var baseDescription = SplitCamelCase(name);
        var isBoatModel = modelType == typeof(Boat);
        var isListingModel = modelType == typeof(BoatListing);
        var isDiscoveryModel = false;

        // descriptions for ALL valuable fields we want to capture
        return name switch
        {
            // IDENTITY & BASIC INFO
            "Make" => isListingModel ? "Boat manufacturer/builder name from listing (e.g., Catalina, Beneteau, Hunter)" :
                      isDiscoveryModel ? "Boat manufacturer or brand name (e.g., Catalina, Beneteau, Hunter)" :
                      "Boat manufacturer name (e.g., Catalina, Beneteau, Hunter)",
            "Model" => isListingModel ? "Boat model name from listing (e.g., 380, Oceanis 41)" :
                       isDiscoveryModel ? "Boat model name (e.g., 380, Oceanis 41)" :
                       "Boat model name (e.g., 380, Oceanis 41)",
            "Title" => "Complete listing title as shown on the website",
            "Year" => isListingModel ? "Year of manufacture for this specific boat" : "Year model was introduced",
            "YearIntroduced" => "Year the model was first introduced/built",
            "YearDiscontinued" => "Year production ended (if discontinued)",
            "UnitsBuilt" => "Total number of boats built of this model",
            "BoatType" => "Boat category (Sailboat, Motorboat, Catamaran, Trawler, etc.)",
            "Category" => isDiscoveryModel ? "Type of boat (Sailboat, Motor Yacht, Catamaran, etc.)" : "Boat category (Sailboat, Motorboat, Catamaran, Trawler, etc.)",
            "SubCategory" => isDiscoveryModel ? "Boat subcategory (Cruising, Racing, etc.)" : "Boat subcategory",
            "DetailUrl" => "URL link to detailed boat specifications page",
            "ThumbnailUrl" => "URL to boat image or thumbnail",
            "Description" => isDiscoveryModel ? "Brief description or summary of the boat model" : "Complete boat description from listing",
            "IsDiscontinued" => "Whether this boat model is no longer in production",
            "AdditionalData" => "Additional data fields found during discovery",

            // DIMENSIONS - CONVERT ALL TO FEET
            "LengthOverall" => "Length Overall (LOA) in feet - convert from meters, cm, or any other units",
            "LengthWaterline" => "Length at Waterline (LWL) in feet - convert from any units",
            "Beam" => "Maximum beam/width in feet - convert from any units",
            "Draft" => "Draft depth in feet - convert from any units",
            "DraftMinimum" => "Minimum draft in feet (swing keel up, centerboard up, etc.)",
            "DraftMaximum" => "Maximum draft in feet (swing keel down, centerboard down, etc.)",

            // WEIGHT & DISPLACEMENT - CONVERT ALL TO POUNDS
            "Displacement" => "Displacement weight in pounds - convert from tons, kg, or any other units",
            "Ballast" => "Ballast weight in pounds - convert from any units",
            "BallastRatio" => "Ballast to displacement ratio (decimal, e.g., 0.42)",
            "BallastType" => "Ballast material (Lead, Iron, Steel, Water, etc.)",

            // HULL & CONSTRUCTION
            "HullType" => "Hull type (Monohull, Catamaran, Trimaran)",
            "HullMaterial" => "Hull construction material (Fiberglass, Steel, Aluminum, Wood, Carbon Fiber, etc.)",
            "HullConfiguration" => "Hull configuration (Fin keel, Full keel, etc.)",
            "HullTypeDetailed" => "Detailed hull description (e.g., 'Fin with rudder on skeg')",
            "ConstructionMethod" => "Construction method details (Hand layup, Vacuum bagged, etc.)",
            "KeelType" => "Keel type (Full, Fin, Wing, Swing, Bulb, etc.)",
            "KeelOptions" => "Available keel configurations for this model",

            // SAIL CONFIGURATION - CONVERT ALL TO SQUARE FEET
            "RigType" => "Rig type (Sloop, Cutter, Ketch, Yawl, Schooner, etc.)",
            "RiggingTypeDetailed" => "Detailed rigging configuration (e.g., 'Fractional Sloop')",
            "SailAreaTotal" => "Total sail area in square feet - convert from sq meters or any other units",
            "TotalSailArea" => "Total sail area in square feet - convert from sq meters or any other units",
            "SailAreaMain" => "Main sail area in square feet",
            "MainsailArea" => "Main sail area in square feet",
            "SailAreaJib" => "Jib/genoa sail area in square feet",
            "JibArea" => "Jib/genoa sail area in square feet",
            "SailAreaSpinnaker" => "Spinnaker sail area in square feet",
            "SailAreaReported" => "Reported sail area from manufacturer specs in square feet",

            // ENGINE & PROPULSION
            "EngineType" => "Engine type (Diesel, Gas/Petrol, Electric, Outboard, Inboard, Saildrive, etc.)",
            "EngineStandard" => "Standard factory engine type",
            "EngineMake" => "Engine manufacturer (Yanmar, Volvo, Universal, etc.)",
            "EngineMakeModel" => "Complete engine make and model",
            "EngineHorsepower" => "Engine horsepower (numeric)",
            "EngineHP" => "Engine horsepower (numeric)",
            "EngineHorsepowerStandard" => "Standard factory engine horsepower",
            "EngineFuelType" => "Engine fuel type (Diesel, Gas, Electric, etc.)",
            "EngineYear" => "Year of engine manufacture/installation",
            "EngineHours" => "Total engine hours on this specific boat",
            "EngineOptions" => "Available engine options for this model",

            // ACCOMMODATIONS
            "Berths" => "Number of sleeping berths/beds",
            "Cabins" => "Number of separate cabins",
            "Heads" => "Number of heads/bathrooms",
            "InteriorLayout" => "Interior layout description (2-cabin, 3-cabin, etc.)",

            // CAPACITIES - CONVERT TO GALLONS
            "FuelCapacity" => "Fuel tank capacity in gallons - convert from liters or any other units",
            "WaterCapacity" => "Fresh water tank capacity in gallons - convert from liters",
            "HoldingTankCapacity" => "Holding tank capacity in gallons - convert from liters",
            "HoldingCapacity" => "Holding tank capacity in gallons - convert from liters",

            // PERFORMANCE CALCULATIONS
            "HullSpeed" => "Theoretical hull speed in knots",
            "ComfortRatio" => "Comfort ratio calculation",
            "CapsizeScreeningFormula" => "Capsize screening value (lower is better)",
            "SailAreaDisplacementRatio" => "Sail area to displacement ratio",
            "DisplacementLengthRatio" => "Displacement to length ratio",
            "BalanceDisplacementRatio" => "Ballast to displacement ratio",
            "PoundsPerInchImmersion" => "Pounds per inch immersion",
            "MaxSpeed" => "Maximum speed in knots under power",
            "CruisingSpeed" => "Cruising speed in knots under power",
            "MotorRange" => "Range under power in nautical miles",

            // DESIGN & PRODUCTION
            "Designer" => "Naval architect or designer name",
            "DesignerFull" => "Complete designer information",
            "Builder" => "Boat builder or manufacturer name (may differ from Make)",
            "BuilderHistory" => "Builder information, history, and location details",
            "LastKnownBuilder" => "Most recent builder name and location",
            "BuildQuality" => "Build quality level (Production, Semi-custom, Custom)",
            "ClassApprovals" => "Class approvals and certifications",

            // PRICING & MARKET INFO
            "Price" => "Asking price in the local currency - extract numeric value only",
            "OriginalPrice" => "Original MSRP when new",
            "CurrentMarketValueLow" => "Current market value low estimate",
            "CurrentMarketValueHigh" => "Current market value high estimate",
            "DealScore" => "Deal quality score (0-100)",
            "PricePerFoot" => "Price per foot calculation",

            // LOCATION
            "City" => "City where boat is located",
            "State" => "State/province where boat is located",
            "Country" => "Country where boat is located",
            "Latitude" => "GPS latitude coordinate (decimal degrees)",
            "Longitude" => "GPS longitude coordinate (decimal degrees)",

            // CONDITION & SURVEY
            "Condition" => "Boat condition (New, Excellent, Good, Fair, Poor, etc.)",
            "LastSurveyDate" => "Date of last marine survey (ISO format YYYY-MM-DD)",
            "Surveyor" => "Name of surveyor who performed last survey",

            // BROKER/SELLER INFO
            "BrokerName" => "Broker or salesperson name",
            "BrokerCompany" => "Brokerage company name",
            "BrokerPhone" => "Broker phone number",
            "BrokerEmail" => "Broker email address",
            "SellerType" => "Seller type (Dealer, Private Party, Broker, etc.)",

            // FEATURES & EQUIPMENT
            "Equipment" => "List of equipment and features included",
            "Electronics" => "Electronic equipment and navigation gear",
            "Safety" => "Safety equipment included",

            // IMAGES & DOCUMENTATION
            "MainImageUrl" => "URL of the primary/main image",
            "Images" => "Array of image URLs",
            "Documents" => "Array of document URLs (brochures, specifications, etc.)",

            // EXTERNAL LINKS & SOURCES
            "SourceUrl" => "Direct URL to the full listing or boat page",
            "Source" => "Website source name (YachtWorld, Boats.com, SailboatData, etc.)",
            "SourcePlatform" => "Alternative name for source platform",
            "ExternalUrl" => "External URL reference",
            "ExternalListingId" => "Listing ID from the source website",
            "SourceId" => "Source-specific identifier",
            "SailboatDataUrl" => "Link to sailboatdata.com page if available",
            "WikipediaUrl" => "Wikipedia link if available",
            "OfficialWebsite" => "Manufacturer's official website",
            "AssociationLinks" => "Class association or owner group links",

            // RATINGS & CLASSIFICATIONS
            "PHRFRating" => "PHRF handicap rating",
            "CECategory" => "CE category rating (A, B, C, D)",
            "IntendedUse" => "Primary intended use (Coastal, Offshore, Racing, Day sailing, etc.)",

            // HISTORICAL & ADDITIONAL INFO
            "HistoricalNotes" => "Historical information, design notes, and interesting facts",
            "Notes" => "Any additional notes or variations",

            // CONFIDENCE & QUALITY
            "ConfidenceScore" => "Confidence in data extraction accuracy (0.0 to 1.0)",
            "DataQualityScore" => "Data quality score (0.0 to 1.0)",

            _ => $"{baseDescription} - capture any relevant information found on the page"
        };
    }

    private string SplitCamelCase(string input)
    {
        return CamelCaseBoundaryRegex().Replace(input, " $1").Trim();
    }

    private string GetJsonPropertyName(string propertyName)
    {
        // Map ASP.NET property names to Python service expected names
        var mappedName = propertyName switch
        {
            // Map to Python service expected field names
            "LengthOverall" => "loa",
            "LengthWaterline" => "lwl",
            "SailAreaTotal" => "sail_area_reported",
            "SailAreaReported" => "sail_area_reported",
            "ConstructionMethod" => "construction",
            "RiggingTypeDetailed" => "rigging_type",
            "YearIntroduced" => "year_introduced",
            "YearDiscontinued" => "year_discontinued",
            "UnitsBuilt" => "units_built",
            "HullTypeDetailed" => "hull_type",
            "BallastType" => "ballast_type",
            "SailAreaDisplacementRatio" => "sail_area_displacement_ratio",
            "BalanceDisplacementRatio" => "ballast_displacement_ratio",
            "DisplacementLengthRatio" => "displacement_length_ratio",
            "ComfortRatio" => "comfort_ratio",
            "CapsizeScreeningFormula" => "capsize_screening",
            "HullSpeed" => "hull_speed",
            "PoundsPerInchImmersion" => "pounds_per_inch_immersion",
            _ => SnakeCaseBoundaryRegex().Replace(propertyName, "_$1")
                .Trim('_')
                .ToLowerInvariant()
        };

        return mappedName;
    }

    private bool IsSystemOnlyField(string propertyName, Type modelType)
    {
        // Only skip true system/internal fields - we want to capture everything valuable
        var systemFields = new HashSet<string>
        {
            "Id", "CreatedDate", "LastUpdatedDate", "FirstSeenDate", "LastSeenDate",
            "CreatedAt", "UpdatedAt", "IsActive", "IsDeleted", "Listings",
            "PriceHistories", "Images", "UserFavorites", "PriceAlerts", "BlueWaterRating",
            "Length", "Location" // These are computed/alias properties
        };

        return systemFields.Contains(propertyName);
    }

    private bool IsRequiredForScraping(string propertyName, Type modelType)
    {
        var isBoatModel = modelType == typeof(Boat);
        var isListingModel = modelType == typeof(BoatListing);
        var isDiscoveryModel = false;

        // Define core fields that should be marked as required for scraping
        var requiredBoatFields = new HashSet<string> { "Make", "Model" };
        var requiredListingFields = new HashSet<string> { "Title", "Price", "SourceUrl", "Source", "LengthOverall" };
        var requiredDiscoveryFields = new HashSet<string> { "Make", "Model" }; // DetailUrl could be nice but not required

        return (isBoatModel && requiredBoatFields.Contains(propertyName)) ||
               (isListingModel && requiredListingFields.Contains(propertyName)) ||
               (isDiscoveryModel && requiredDiscoveryFields.Contains(propertyName));
    }
}
