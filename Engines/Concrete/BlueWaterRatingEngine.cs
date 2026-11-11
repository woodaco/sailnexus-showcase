using SailNexus.Engines.Abstract;
using SailNexus.Models.Listings;

namespace SailNexus.Engines.Concrete;

public class BlueWaterRatingEngine : IBlueWaterRatingEngine
{
    // ── Score bounds ──
    private const int MaxScore = 10;

    // ── Rated-by attribution ──
    private const string SystemRatedBy = "System";

    // ── Overall weighted score weights ──
    private const decimal SeaworthinessWeight = 0.25m;
    private const decimal SelfSufficiencyWeight = 0.15m;
    private const decimal HandlingWeight = 0.15m;
    private const decimal SafetyWeight = 0.20m;
    private const decimal ComfortWeight = 0.10m;
    private const decimal ReliabilityWeight = 0.15m;
    private const int OverallScoreDecimals = 1;

    // ── Capacity thresholds ──
    private const decimal MinWaterCapacityFloorGallons = 50m;
    private const decimal WaterCapacityPerFootMultiplier = 2m;
    private const decimal MinFuelCapacityFloorGallons = 40m;
    private const decimal FuelCapacityPerFootMultiplier = 1.5m;
    private const decimal AdequateStorageMinLengthFeet = 35m;

    // ── Seaworthiness scoring ──
    private const int SeaworthinessBaseline = 3;
    private const int MetalHullBonus = 3;
    private const int FiberglassHullBonus = 2;
    private const int FullKeelBonus = 2;
    private const int FinKeelBonus = 1;
    private const decimal LargeBoatLengthFeet = 40m;
    private const decimal MidBoatLengthFeet = 33m;
    private const int LargeBoatLengthBonus = 2;
    private const int MidBoatLengthBonus = 1;
    private const int SolidGlassHullBonus = 1;
    private const int SkegRudderBonus = 1;

    // ── Self-sufficiency scoring ──
    private const int SelfSufficiencyBaseline = 3;
    private const int WaterCapacityBonus = 2;
    private const int FuelCapacityBonus = 1;
    private const int WatermakerBonus = 2;
    private const int SolarPanelsBonus = 1;
    private const int AdequateStorageBonus = 1;

    // ── Handling scoring ──
    private const int HandlingBaseline = 4;
    private const int CutterRigBonus = 3;
    private const int KetchYawlRigBonus = 2;
    private const int SloopRigBonus = 1;
    private const int ReefableMainsailBonus = 1;
    private const int FurlingJibBonus = 1;
    private const int StaysailBonus = 1;
    private const int WindVaneBonus = 1;

    // ── Safety scoring ──
    private const int SafetyBaseline = 2;
    private const int LiferaftBonus = 2;
    private const int EpirbBonus = 2;
    private const int RadarBonus = 1;
    private const int SsbRadioBonus = 1;
    private const int AisBonus = 1;
    private const int VhfRadioBonus = 1;
    private const int StormSailsBonus = 1;
    private const int ProtectedCockpitBonus = 1;

    // ── Comfort scoring ──
    private const int ComfortBaseline = 3;
    private const int ManyCabinsThreshold = 3;
    private const int ModerateCabinsThreshold = 2;
    private const int ManyCabinsBonus = 2;
    private const int ModerateCabinsBonus = 1;
    private const int ManyBerthsThreshold = 6;
    private const int ModerateBerthsThreshold = 4;
    private const int ManyBerthsBonus = 2;
    private const int ModerateBerthsBonus = 1;
    private const int MultipleHeadsThreshold = 2;
    private const int AnyHeadsThreshold = 1;
    private const int MultipleHeadsBonus = 1;
    private const int AnyHeadsBonus = 1;
    private const decimal HighComfortRatio = 30m;
    private const decimal ModerateComfortRatio = 20m;
    private const int HighComfortRatioBonus = 2;
    private const int ModerateComfortRatioBonus = 1;

    // ── Reliability scoring ──
    private const int ReliabilityBaseline = 4;
    private const int DieselEngineBonus = 2;
    private const int NewBoatAgeThresholdYears = 15;
    private const int MidBoatAgeThresholdYears = 25;
    private const int NewBoatAgeBonus = 2;
    private const int MidBoatAgeBonus = 1;
    private const int SparePartsKitBonus = 1;
    private const int ExcellentConditionBonus = 1;

    public BlueWaterRating ComputeRating(BoatListing listing)
    {
        ArgumentNullException.ThrowIfNull(listing);

        var rating = new BlueWaterRating
        {
            BoatListingId = listing.Id,
            RatingDate = DateTime.UtcNow,
            LastUpdatedDate = DateTime.UtcNow,
            RatedBy = SystemRatedBy,
        };

        // Gather text for equipment keyword detection
        var text = string.Join(" ",
            listing.Description ?? "",
            listing.Equipment is null ? "" : string.Join(" ", listing.Equipment),
            listing.Electronics is null ? "" : string.Join(" ", listing.Electronics),
            listing.Safety is null ? "" : string.Join(" ", listing.Safety)
        ).ToLowerInvariant();

        // ── Feature flag detection from description/equipment text ──
        rating.HasWatermaker = ContainsAny(text, "watermaker", "water maker", "desalinator");
        rating.HasSSBRadio = ContainsAny(text, "ssb", "single sideband", "ham radio");
        rating.HasSolarPanels = ContainsAny(text, "solar panel", "solar");
        rating.HasWindVane = ContainsAny(text, "wind vane", "windvane", "self-steering");
        rating.HasLiferaft = ContainsAny(text, "liferaft", "life raft", "life-raft");
        rating.HasEPIRB = ContainsAny(text, "epirb", "emergency beacon", "personal locator");
        rating.HasRadar = ContainsAny(text, "radar");
        rating.HasGPS = ContainsAny(text, "gps", "chartplotter", "chart plotter");
        rating.HasAutopilot = ContainsAny(text, "autopilot", "auto pilot", "auto-pilot");
        rating.HasChartplotter = ContainsAny(text, "chartplotter", "chart plotter", "multifunction display", "mfd");
        rating.HasVHFRadio = ContainsAny(text, "vhf");
        rating.HasAIS = ContainsAny(text, " ais ", "ais transponder", "automatic identification");
        rating.HasStormSails = ContainsAny(text, "storm sail", "storm jib", "trysail");
        rating.HasProtectedCockpit = ContainsAny(text, "center cockpit", "pilot house", "pilothouse", "enclosed cockpit", "dodger");
        rating.HasReefableMainsail = ContainsAny(text, "reef", "reefing", "in-mast furling", "in-boom furling", "slab reef");
        rating.HasStaysail = ContainsAny(text, "staysail", "cutter rig", "inner forestay");
        rating.HasFurlingJib = ContainsAny(text, "furling jib", "roller furling", "furler");
        rating.HasReliableDieselEngine = (listing.EngineType?.Contains("Diesel", StringComparison.OrdinalIgnoreCase) ?? false)
            || (listing.Boat?.EngineFuelType?.Contains("Diesel", StringComparison.OrdinalIgnoreCase) ?? false);
        rating.HasSparePartsKit = ContainsAny(text, "spare parts", "spares kit");
        rating.HasSolidGlassHull = ContainsAny(text, "solid fiberglass", "solid glass", "solid layup", "no balsa", "no core");
        rating.HasReinforcedBow = ContainsAny(text, "reinforced bow", "bow reinforcement");
        rating.HasSkegRudder = ContainsAny(text, "skeg", "skeg-hung", "skeg rudder");

        // Capacity checks
        var effectiveLength = listing.LengthOverall ?? listing.Boat?.LengthOverall ?? 0;
        var waterCap = listing.WaterCapacity ?? listing.Boat?.WaterCapacity ?? 0;
        var fuelCap = listing.FuelCapacity ?? listing.Boat?.FuelCapacity ?? 0;
        rating.MeetsMinimumWaterCapacity = waterCap >= Math.Max(MinWaterCapacityFloorGallons, effectiveLength * WaterCapacityPerFootMultiplier);
        rating.MeetsMinimumFuelCapacity = fuelCap >= Math.Max(MinFuelCapacityFloorGallons, effectiveLength * FuelCapacityPerFootMultiplier);
        rating.HasAdequateStorage = effectiveLength >= AdequateStorageMinLengthFeet;

        // ── Core scores (0-10) ──
        rating.SeaworthinessScore = ScoreSeaworthiness(listing, rating);
        rating.SelfSufficiencyScore = ScoreSelfSufficiency(listing, rating);
        rating.HandlingScore = ScoreHandling(listing, rating);
        rating.SafetyScore = ScoreSafety(rating);
        rating.ComfortScore = ScoreComfort(listing);
        rating.ReliabilityScore = ScoreReliability(listing, rating);

        // Weighted overall: seaworthiness and safety matter most for bluewater
        rating.OverallScore = Math.Round(
            rating.SeaworthinessScore * SeaworthinessWeight +
            rating.SelfSufficiencyScore * SelfSufficiencyWeight +
            rating.HandlingScore * HandlingWeight +
            rating.SafetyScore * SafetyWeight +
            rating.ComfortScore * ComfortWeight +
            rating.ReliabilityScore * ReliabilityWeight
        , OverallScoreDecimals);

        return rating;
    }

    private static int ScoreSeaworthiness(BoatListing listing, BlueWaterRating rating)
    {
        var score = SeaworthinessBaseline;

        // Hull material
        var hull = (listing.HullMaterial ?? listing.Boat?.HullMaterial ?? "").ToLowerInvariant();
        if (hull.Contains("steel") || hull.Contains("aluminum") || hull.Contains("aluminium"))
            score += MetalHullBonus;
        else if (hull.Contains("fiberglass") || hull.Contains("fibreglass") || hull.Contains("grp"))
            score += FiberglassHullBonus;

        // Keel type — full keel is more seaworthy offshore
        var keel = (listing.KeelType ?? listing.Boat?.KeelType ?? "").ToLowerInvariant();
        if (keel.Contains("full keel") || keel.Contains("long keel"))
            score += FullKeelBonus;
        else if (keel.Contains("modified fin") || keel.Contains("fin keel"))
            score += FinKeelBonus;

        // Length — longer boats handle heavy seas better
        var length = listing.LengthOverall ?? listing.Boat?.LengthOverall ?? 0;
        if (length >= LargeBoatLengthFeet) score += LargeBoatLengthBonus;
        else if (length >= MidBoatLengthFeet) score += MidBoatLengthBonus;

        // Construction quality flags
        if (rating.HasSolidGlassHull) score += SolidGlassHullBonus;
        if (rating.HasSkegRudder) score += SkegRudderBonus;

        return Math.Min(MaxScore, score);
    }

    private static int ScoreSelfSufficiency(BoatListing listing, BlueWaterRating rating)
    {
        var score = SelfSufficiencyBaseline;

        if (rating.MeetsMinimumWaterCapacity) score += WaterCapacityBonus;
        if (rating.MeetsMinimumFuelCapacity) score += FuelCapacityBonus;
        if (rating.HasWatermaker) score += WatermakerBonus;
        if (rating.HasSolarPanels) score += SolarPanelsBonus;
        if (rating.HasAdequateStorage) score += AdequateStorageBonus;

        return Math.Min(MaxScore, score);
    }

    private static int ScoreHandling(BoatListing listing, BlueWaterRating rating)
    {
        var score = HandlingBaseline;

        // Rig type — cutters and ketches are better for offshore sail management
        var rig = (listing.RigType ?? listing.Boat?.RiggingTypeDetailed ?? "").ToLowerInvariant();
        if (rig.Contains("cutter"))
            score += CutterRigBonus;
        else if (rig.Contains("ketch") || rig.Contains("yawl"))
            score += KetchYawlRigBonus;
        else if (rig.Contains("sloop"))
            score += SloopRigBonus;

        if (rating.HasReefableMainsail) score += ReefableMainsailBonus;
        if (rating.HasFurlingJib) score += FurlingJibBonus;
        if (rating.HasStaysail) score += StaysailBonus;
        if (rating.HasWindVane) score += WindVaneBonus;

        return Math.Min(MaxScore, score);
    }

    private static int ScoreSafety(BlueWaterRating rating)
    {
        var score = SafetyBaseline;

        if (rating.HasLiferaft) score += LiferaftBonus;
        if (rating.HasEPIRB) score += EpirbBonus;
        if (rating.HasRadar) score += RadarBonus;
        if (rating.HasSSBRadio) score += SsbRadioBonus;
        if (rating.HasAIS) score += AisBonus;
        if (rating.HasVHFRadio) score += VhfRadioBonus;
        if (rating.HasStormSails) score += StormSailsBonus;
        if (rating.HasProtectedCockpit) score += ProtectedCockpitBonus;

        return Math.Min(MaxScore, score);
    }

    private static int ScoreComfort(BoatListing listing)
    {
        var score = ComfortBaseline;

        var berths = listing.Berths ?? listing.Boat?.Berths ?? 0;
        var cabins = listing.Cabins ?? listing.Boat?.Cabins ?? 0;
        var heads = listing.Heads ?? listing.Boat?.Heads ?? 0;

        if (cabins >= ManyCabinsThreshold) score += ManyCabinsBonus;
        else if (cabins >= ModerateCabinsThreshold) score += ModerateCabinsBonus;

        if (berths >= ManyBerthsThreshold) score += ManyBerthsBonus;
        else if (berths >= ModerateBerthsThreshold) score += ModerateBerthsBonus;

        if (heads >= MultipleHeadsThreshold) score += MultipleHeadsBonus;
        else if (heads >= AnyHeadsThreshold) score += AnyHeadsBonus;

        // Comfort ratio from linked boat model
        var comfortRatio = listing.Boat?.ComfortRatio;
        if (comfortRatio.HasValue && comfortRatio > HighComfortRatio) score += HighComfortRatioBonus;
        else if (comfortRatio.HasValue && comfortRatio > ModerateComfortRatio) score += ModerateComfortRatioBonus;

        return Math.Min(MaxScore, score);
    }

    private static int ScoreReliability(BoatListing listing, BlueWaterRating rating)
    {
        var score = ReliabilityBaseline;

        if (rating.HasReliableDieselEngine) score += DieselEngineBonus;

        // Newer boats are generally more reliable
        if (listing.Year.HasValue)
        {
            var age = DateTime.UtcNow.Year - listing.Year.Value;
            if (age >= 0 && age < NewBoatAgeThresholdYears) score += NewBoatAgeBonus;
            else if (age >= NewBoatAgeThresholdYears && age < MidBoatAgeThresholdYears) score += MidBoatAgeBonus;
        }

        if (rating.HasSparePartsKit) score += SparePartsKitBonus;

        // Condition
        var condition = (listing.Condition ?? "").ToLowerInvariant();
        if (condition is "new" or "excellent") score += ExcellentConditionBonus;

        return Math.Min(MaxScore, score);
    }

    private static bool ContainsAny(string text, params string[] keywords)
    {
        foreach (var keyword in keywords)
        {
            if (text.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
