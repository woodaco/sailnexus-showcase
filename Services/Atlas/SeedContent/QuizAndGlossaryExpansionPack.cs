using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Glossary-and-quiz-only expansion pack. Contributes ~100 new glossary
/// terms across all 15 pillars and 15 mastery quizzes targeting existing
/// codex entries that do not yet have quizzes. No new codex entries are
/// introduced — this pack exists purely to deepen the glossary beyond
/// 800 terms and to improve quiz coverage of the existing corpus.
/// </summary>
public class QuizAndGlossaryExpansionPack : IAtlasContentPack
{
    public string PackId => "90-quiz-glossary-expansion";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        yield break; // No new entries — glossary and quiz only
    }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm Term(string slug, string term, string shortDef,
            string? pron = null, GlossaryRarity rarity = GlossaryRarity.Common,
            string? pillar = null, string? linkedEntry = null, params string[] aliases)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug).Term(term).ShortDef(shortDef).Rarity(rarity);
            if (pron is not null) b.Pronunciation(pron);
            if (pillar is not null) b.Pillar(pillar);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // FUNDAMENTALS (15 terms)

        yield return Term("apparent-wind-angle", "Apparent Wind Angle",
            "The angle between the apparent wind direction and the boat's heading — the wind angle that instruments display and sails are trimmed to.",
            pillar: "fundamentals", linkedEntry: "apparent-vs-true-wind",
            aliases: new[] { "AWA" });

        yield return Term("bearing-away", "Bearing Away",
            "Turning the boat's bow away from the wind, moving from a close-hauled or reaching course toward a run.",
            pillar: "fundamentals", linkedEntry: "points-of-sail",
            aliases: new[] { "bear away", "bear off", "heading down" });

        yield return Term("coming-about", "Coming About",
            "Another term for tacking — turning the bow through the wind so the sails fill on the opposite side.",
            pillar: "fundamentals", linkedEntry: "points-of-sail",
            aliases: new[] { "come about" });

        yield return Term("in-irons", "In Irons",
            "A boat stuck head-to-wind in the no-go zone, with sails luffing and no forward momentum to complete a tack.",
            pillar: "fundamentals", linkedEntry: "points-of-sail",
            aliases: new[] { "in stays", "caught in irons" });

        yield return Term("pinching", "Pinching",
            "Sailing too close to the wind, causing the leading edge of the sails to luff and the boat to slow down without gaining meaningful upwind ground.",
            pillar: "fundamentals");

        yield return Term("footing", "Footing",
            "Sailing slightly below the optimal close-hauled angle to build boat speed at the expense of pointing height — useful in waves or light air.",
            pillar: "fundamentals");

        yield return Term("pointing", "Pointing",
            "A boat's ability to sail close to the wind. A boat that 'points well' can sail at a narrow angle to the true wind while maintaining speed.",
            pillar: "fundamentals");

        yield return Term("feathering", "Feathering",
            "Briefly heading up into the wind in gusts to depower the sails and reduce heel, then bearing away again as the gust passes.",
            rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");

        yield return Term("running-by-the-lee", "Running by the Lee",
            "Sailing downwind with the wind crossing the stern from the same side the boom is on — a dangerous angle that risks an accidental gybe.",
            rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");

        yield return Term("lee-helm", "Lee Helm",
            "A tendency for the boat to turn away from the wind if the tiller is released — caused by the center of effort being forward of the center of lateral resistance.",
            rarity: GlossaryRarity.Uncommon, pillar: "fundamentals",
            linkedEntry: "center-of-effort-and-lateral-resistance");

        yield return Term("neutral-helm", "Neutral Helm",
            "A perfectly balanced boat that tracks straight with no tiller input — the ideal but rarely achieved helm balance.",
            rarity: GlossaryRarity.Uncommon, pillar: "fundamentals",
            linkedEntry: "center-of-effort-and-lateral-resistance");

        yield return Term("slot-effect", "Slot Effect",
            "The acceleration of airflow between overlapping sails (jib and mainsail) that increases drive on the mainsail's leeward side.",
            rarity: GlossaryRarity.Uncommon, pillar: "fundamentals",
            linkedEntry: "apparent-vs-true-wind");

        yield return Term("backwind", "Backwind",
            "Disturbed airflow from one sail hitting the leeward side of another, causing it to luff — typically the jib backwinding the forward part of the mainsail.",
            rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");

        yield return Term("dirty-air", "Dirty Air",
            "Turbulent, slower wind behind and to leeward of another boat's sails — a significant tactical concern in racing.",
            pillar: "fundamentals");

        yield return Term("header-wind-shift", "Header",
            "A wind shift that forces you to bear away or sail lower than your current course — you 'head down' or tack to take advantage of the new wind angle.",
            pillar: "fundamentals",
            aliases: new[] { "headed" });

        // BOAT ANATOMY (15 terms)

        yield return Term("chainplate", "Chainplate",
            "A strong metal fitting bolted through the hull or deck that anchors a shroud or stay — the critical link between standing rigging and hull structure.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return Term("spreader", "Spreader",
            "Horizontal struts projecting from the mast that angle the shrouds outward, increasing their mechanical advantage in supporting the mast laterally.",
            pillar: "boat-anatomy");

        yield return Term("shroud", "Shroud",
            "A wire or rod that supports the mast laterally (side to side), running from the mast to chainplates on the hull.",
            pillar: "boat-anatomy",
            aliases: new[] { "cap shroud", "lower shroud" });

        yield return Term("turnbuckle", "Turnbuckle",
            "A threaded tensioning device used to adjust the tension on shrouds and stays — turned by hand or with a wrench to tune the rig.",
            pillar: "boat-anatomy",
            aliases: new[] { "rigging screw", "bottlescrew" });

        yield return Term("gooseneck", "Gooseneck",
            "The pivoting fitting that connects the boom to the mast, allowing the boom to swing horizontally and move vertically for reefing.",
            pillar: "boat-anatomy");

        yield return Term("topping-lift", "Topping Lift",
            "A line or wire running from the masthead to the end of the boom that supports the boom's weight when the mainsail is lowered or reefed.",
            pillar: "boat-anatomy");

        yield return Term("lazy-jack", "Lazy Jack",
            "Lines running from the mast to the boom on each side that cradle the mainsail as it is lowered, preventing it from falling on deck.",
            pillar: "boat-anatomy",
            aliases: new[] { "lazy jacks", "lazyjacks" });

        yield return Term("battens", "Battens",
            "Stiff strips of fiberglass, carbon, or wood inserted into pockets in the mainsail leech to support the roach and maintain sail shape.",
            pillar: "boat-anatomy",
            aliases: new[] { "batten" });

        yield return Term("roach", "Roach",
            "The curved area of sail extending beyond a straight line from head to clew — supported by battens and adding sail area.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            linkedEntry: "sail-types-inventory");

        yield return Term("leech", "Leech",
            "The trailing (aft) edge of a sail — the edge the wind exits from. Leech tension is controlled by the mainsheet, vang, and outhaul.",
            pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");

        yield return Term("foot-of-sail", "Foot",
            "The bottom edge of a sail — on the mainsail, the edge running along the boom from tack to clew.",
            pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");

        yield return Term("clew", "Clew",
            "The aft lower corner of a sail where the leech and foot meet — the attachment point for sheets on a headsail and the outhaul on a mainsail.",
            pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");

        yield return Term("head-of-sail", "Head",
            "The top corner of a triangular sail — attached to the halyard that hoists the sail up the mast.",
            pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");

        yield return Term("tack-corner", "Tack (Corner)",
            "The forward lower corner of a sail — the point where the luff and foot meet, attached to the deck or boom fitting.",
            pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");

        yield return Term("headstay", "Headstay",
            "The foremost stay running from the masthead (or near it) to the bow — supports the mast forward and is the wire on which headsails are hanked or furled.",
            pillar: "boat-anatomy",
            aliases: new[] { "forestay" });

        // SEAMANSHIP (14 terms)

        yield return Term("flemish-coil", "Flemish Coil",
            "A decorative and functional flat coil of line laid on deck in a tight spiral — keeps excess line neat and prevents tripping hazards.",
            rarity: GlossaryRarity.Uncommon, pillar: "seamanship",
            aliases: new[] { "cheese coil" });

        yield return Term("figure-eight-on-a-bight", "Figure Eight on a Bight",
            "A knot tied in a doubled line that creates two loops — used for clipping into harness attachment points or creating a two-point anchor.",
            rarity: GlossaryRarity.Uncommon, pillar: "seamanship");

        yield return Term("stopper-knot", "Stopper Knot",
            "Any knot tied at the end of a line to prevent it from running through a block or fairlead — the figure-eight is the standard sailing stopper knot.",
            pillar: "seamanship");

        yield return Term("fairlead", "Fairlead",
            "A fitting that guides a line in the desired direction while minimizing chafe — can be a ring, roller, or bullseye mounted on deck.",
            pillar: "seamanship",
            aliases: new[] { "fair lead" });

        yield return Term("snatch-block", "Snatch Block",
            "A block with a hinged side plate that opens to accept a line without threading it — allows quick rigging changes and lead adjustments.",
            rarity: GlossaryRarity.Uncommon, pillar: "seamanship");

        yield return Term("cam-cleat", "Cam Cleat",
            "A spring-loaded cleat with two serrated jaws that grip a line when loaded and release with an upward pull — used for quick adjustments on control lines.",
            pillar: "seamanship");

        yield return Term("horn-cleat", "Horn Cleat",
            "A traditional two-horned deck fitting around which a line is secured with figure-eight wraps — the most common cleat on docks and boats.",
            pillar: "seamanship");

        yield return Term("self-tailing-winch", "Self-Tailing Winch",
            "A winch with a grooved ring at the top that holds and feeds the line while being cranked, eliminating the need for a second crew member to tail.",
            pillar: "seamanship",
            aliases: new[] { "self-tailing" });

        yield return Term("coffee-grinder", "Coffee Grinder",
            "A large pedestal winch operated by standing crew members with two handles — found on racing yachts for grinding sheets and halyards at high speed.",
            rarity: GlossaryRarity.Rare, pillar: "seamanship");

        yield return Term("riding-turn", "Riding Turn",
            "A wrap of line on a winch that jams by climbing over an adjacent wrap — locks the line and can only be freed with a second line as a stopper.",
            rarity: GlossaryRarity.Uncommon, pillar: "seamanship",
            aliases: new[] { "override" });

        yield return Term("surge-line", "Surge",
            "To deliberately ease tension on a line around a winch or cleat by allowing controlled slipping — used for controlled easing of sheets and dock lines.",
            rarity: GlossaryRarity.Uncommon, pillar: "seamanship");

        yield return Term("ease-line", "Ease",
            "To let out a line gradually and under control — the opposite of trimming or hardening.",
            pillar: "seamanship");

        yield return Term("trim-sail", "Trim",
            "To adjust the set of a sail by pulling in or easing the sheet and other control lines to optimize shape for the current conditions.",
            pillar: "seamanship", linkedEntry: "telltales-and-sail-trim");

        yield return Term("harden-up", "Harden Up",
            "To steer closer to the wind while trimming the sails in — transitioning from a reach toward close-hauled.",
            pillar: "seamanship");

        // NAVIGATION (14 terms)

        yield return Term("magnetic-variation", "Variation",
            "The angular difference between true north and magnetic north at a given location — changes with position and slowly over time.",
            pillar: "navigation", linkedEntry: "dead-reckoning-method",
            aliases: new[] { "magnetic variation", "declination" });

        yield return Term("compass-deviation", "Deviation",
            "The error in a magnetic compass caused by ferrous metals and electrical equipment aboard the boat — unique to each vessel and heading.",
            rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "dead-reckoning-method");

        yield return Term("compass-error", "Compass Error",
            "The total difference between a compass reading and true north — the algebraic sum of variation and deviation.",
            rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "dead-reckoning-method");

        yield return Term("hand-bearing-compass", "Hand Bearing Compass",
            "A portable compass used to take bearings on landmarks, navigation aids, or other vessels for position fixing or collision avoidance.",
            pillar: "navigation");

        yield return Term("pelorus", "Pelorus",
            "A sighting device mounted on the compass platform used to take relative bearings — essentially a dumb compass card with a sighting vane.",
            pron: "peh-LOR-us", rarity: GlossaryRarity.Rare, pillar: "navigation");

        yield return Term("position-fix", "Fix",
            "A position determined by the intersection of two or more lines of position — the most reliable type of navigational position.",
            pillar: "navigation", linkedEntry: "coastal-piloting-basics",
            aliases: new[] { "navigational fix" });

        yield return Term("running-fix", "Running Fix",
            "A position obtained from two bearings on the same object taken at different times, with the first bearing advanced for the distance traveled between observations.",
            rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "coastal-piloting-basics");

        yield return Term("estimated-position", "Estimated Position",
            "A position derived from dead reckoning corrected for estimated current — less reliable than a fix but better than DR alone.",
            rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "dead-reckoning-method",
            aliases: new[] { "EP" });

        yield return Term("set-and-drift", "Set and Drift",
            "The direction (set) and speed (drift) of a current — determined by comparing a dead-reckoning position with a fix.",
            rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "dead-reckoning-method");

        yield return Term("leeway-angle", "Leeway",
            "The sideways drift of a boat to leeward caused by wind pressure on the hull and rig — measured as the angle between heading and course through the water.",
            pillar: "navigation", linkedEntry: "heeling-force-and-leeway");

        yield return Term("course-made-good", "Course Made Good",
            "The single resultant course from departure to arrival, accounting for all tacking, current, and leeway — what you actually achieved over the ground.",
            rarity: GlossaryRarity.Uncommon, pillar: "navigation",
            aliases: new[] { "CMG" });

        yield return Term("speed-over-ground", "Speed Over Ground",
            "The boat's actual speed relative to the earth's surface — includes the effects of current. GPS reports SOG directly.",
            pillar: "navigation", linkedEntry: "gps-ais-radar-ecdis-overview",
            aliases: new[] { "SOG" });

        yield return Term("course-over-ground", "Course Over Ground",
            "The actual direction of travel relative to the earth — the GPS-derived track that includes current and leeway effects.",
            pillar: "navigation", linkedEntry: "gps-ais-radar-ecdis-overview",
            aliases: new[] { "COG" });

        yield return Term("cross-track-error", "Cross Track Error",
            "The perpendicular distance from the boat's current position to the intended course line — displayed on GPS and chartplotters to show how far off track you are.",
            rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "gps-ais-radar-ecdis-overview",
            aliases: new[] { "XTE", "XTD" });

        // WEATHER (14 terms)

        yield return Term("backing-wind", "Backing Wind",
            "A wind that shifts counterclockwise (in the Northern Hemisphere) — for example, from west to south. Often indicates an approaching low-pressure system.",
            pillar: "weather");

        yield return Term("veering-wind", "Veering Wind",
            "A wind that shifts clockwise (in the Northern Hemisphere) — for example, from south to west. Typically associated with a passing cold front.",
            pillar: "weather");

        yield return Term("wind-shear", "Wind Shear",
            "A rapid change in wind speed or direction over a short distance — most dangerous near thunderstorms and squall lines.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather");

        yield return Term("convection-weather", "Convection",
            "Vertical air movement driven by surface heating — the engine behind cumulus clouds, thunderstorms, and sea breezes.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather");

        yield return Term("advection-weather", "Advection",
            "Horizontal transport of air masses and their properties (temperature, moisture) by the wind — advection fog forms when warm air moves over cold water.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather");

        yield return Term("adiabatic-lapse", "Adiabatic",
            "Relating to temperature change caused by pressure change without heat exchange — rising air cools adiabatically at roughly 3 degrees C per 1,000 feet.",
            pron: "ad-ee-ah-BAT-ik", rarity: GlossaryRarity.Rare, pillar: "weather");

        yield return Term("dewpoint", "Dewpoint",
            "The temperature at which air becomes saturated and water vapor begins to condense into liquid — a key indicator for fog and cloud formation.",
            pillar: "weather");

        yield return Term("relative-humidity", "Relative Humidity",
            "The percentage of moisture in the air compared to the maximum it could hold at that temperature — 100% means the air is fully saturated.",
            pillar: "weather");

        yield return Term("pressure-gradient", "Pressure Gradient",
            "The rate of change of atmospheric pressure over distance — tightly packed isobars mean a steep gradient and strong winds.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather");

        yield return Term("weather-trough", "Trough",
            "An elongated area of low pressure without a closed circulation — often brings wind shifts, clouds, and precipitation as it passes.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather");

        yield return Term("weather-ridge", "Ridge",
            "An elongated area of high pressure — typically brings fair weather, lighter winds, and stable conditions between frontal systems.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather");

        yield return Term("weather-col", "Col",
            "A neutral area between two highs and two lows on a weather chart — characterized by light, variable winds and unpredictable weather.",
            rarity: GlossaryRarity.Rare, pillar: "weather");

        yield return Term("isobar", "Isobar",
            "A line on a weather chart connecting points of equal atmospheric pressure — the backbone of surface weather analysis.",
            pillar: "weather");

        yield return Term("hectopascal", "Hectopascal",
            "The SI unit of atmospheric pressure used on modern weather charts — numerically identical to the millibar. Standard sea-level pressure is 1013.25 hPa.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather",
            aliases: new[] { "hPa", "millibar", "mbar" });

        // SAFETY (14 terms)

        yield return Term("jackline", "Jackline",
            "A strong webbing strap or wire running fore and aft on deck that crew clip their safety tethers to — allows movement along the deck while staying attached.",
            pillar: "safety",
            aliases: new[] { "jack line", "jackstay" });

        yield return Term("safety-tether", "Tether",
            "A short line with snap hooks at each end that connects a crew member's harness to a jackline or strong point — the lifeline in heavy weather.",
            pillar: "safety",
            aliases: new[] { "safety tether" });

        yield return Term("sailing-harness", "Harness",
            "A chest or waist harness worn by crew for clipping into jacklines and strong points — many modern inflatable PFDs incorporate a built-in harness.",
            pillar: "safety",
            aliases: new[] { "safety harness", "deck harness" });

        yield return Term("strong-point", "Strong Point",
            "A reinforced U-bolt or padeye on deck or in the cockpit specifically designed for clipping in a safety tether — load-rated for crew weight in a fall.",
            rarity: GlossaryRarity.Uncommon, pillar: "safety",
            aliases: new[] { "attachment point", "padeye" });

        yield return Term("horseshoe-buoy", "Horseshoe Buoy",
            "A U-shaped flotation device mounted on the stern rail that can be thrown quickly to a person in the water — a standard MOB rescue aid.",
            pillar: "safety", linkedEntry: "man-overboard-basics",
            aliases: new[] { "horseshoe life buoy" });

        yield return Term("dan-buoy", "Dan Buoy",
            "A tall, weighted pole with a flag and light that is deployed with the horseshoe buoy to mark the MOB's position — visible from a distance.",
            rarity: GlossaryRarity.Uncommon, pillar: "safety", linkedEntry: "man-overboard-basics");

        yield return Term("personal-ais-beacon", "Personal AIS Beacon",
            "A small transmitter worn by crew that broadcasts an AIS distress signal with GPS position if activated in the water — shows up on nearby chartplotters.",
            rarity: GlossaryRarity.Uncommon, pillar: "safety",
            aliases: new[] { "AIS MOB beacon", "personal locator beacon" });

        yield return Term("kill-cord", "Kill Cord",
            "A lanyard connecting the helmsperson to the engine's emergency stop switch — if the operator falls overboard, the engine shuts down instantly.",
            pillar: "safety",
            aliases: new[] { "engine cut-off switch", "kill switch lanyard" });

        yield return Term("guardrail", "Guardrail",
            "Wire or synthetic rope lifelines running between stanchions around the perimeter of the deck — the primary barrier preventing crew from going overboard.",
            pillar: "safety",
            aliases: new[] { "lifeline", "guard wire" });

        yield return Term("pulpit-bow", "Pulpit",
            "A stainless steel rail framework at the bow that supports the guardrails and provides a secure handhold for foredeck crew.",
            pillar: "safety",
            aliases: new[] { "bow pulpit" });

        yield return Term("pushpit", "Pushpit",
            "The stainless steel rail framework at the stern — the aft counterpart of the bow pulpit, supporting guardrails and often carrying safety equipment.",
            pillar: "safety",
            aliases: new[] { "stern pulpit", "stern rail" });

        yield return Term("toe-rail", "Toe Rail",
            "A low rail (typically 1-2 inches high) along the edge of the deck that provides a foothold when the boat heels and prevents items from sliding overboard.",
            pillar: "safety",
            aliases: new[] { "toerail" });

        yield return Term("non-skid", "Non-Skid",
            "A textured surface molded into or applied to deck surfaces that provides grip when wet — essential for safe footing on a heeled, spray-swept boat.",
            pillar: "safety",
            aliases: new[] { "non-slip", "deck grip" });

        yield return Term("strobe-light", "Strobe",
            "A high-intensity flashing light worn on a PFD or carried in a pocket that helps rescuers locate a person in the water at night.",
            pillar: "safety",
            aliases: new[] { "personal strobe", "rescue strobe" });

        // RACING (14 terms)

        yield return Term("windward-mark", "Windward Mark",
            "The buoy at the upwind end of a racing course — boats must round it after beating upwind, typically leaving it to port.",
            pillar: "racing");

        yield return Term("leeward-mark", "Leeward Mark",
            "The buoy at the downwind end of the course — boats round it after running or reaching downwind to begin the next upwind leg.",
            pron: "LOO-ard mark", pillar: "racing");

        yield return Term("gate-racing", "Gate",
            "A pair of marks at the bottom of the course that boats can round on either side — replacing a single leeward mark to reduce congestion.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing");

        yield return Term("offset-mark", "Offset Mark",
            "A mark set to one side of the windward mark that creates a short reaching leg before the downwind run — prevents dangerous bear-aways at the weather mark.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing");

        yield return Term("pin-end", "Pin End",
            "The mark at the port end of the start line — starting near the pin is favored when the line is skewed with the pin closer to the wind.",
            pillar: "racing");

        yield return Term("committee-boat", "Committee Boat",
            "The race committee vessel anchored at the starboard end of the start line — displays signals, starts the sequence, and judges the line.",
            pillar: "racing",
            aliases: new[] { "RC boat", "signal boat" });

        yield return Term("ocs-racing", "OCS",
            "On the Course Side — a boat that crosses the start line before the starting signal. Must return and restart or face disqualification.",
            pillar: "racing",
            aliases: new[] { "on the course side" });

        yield return Term("ufd-racing", "UFD",
            "Under Flag D rule — a first-start penalty: any boat OCS is disqualified without a hearing and cannot start again in that race.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing",
            aliases: new[] { "under flag D", "U flag" });

        yield return Term("bfd-racing", "BFD",
            "Black Flag Disqualification — under the black flag rule, any boat in the triangle formed by the start line and the first mark in the final minute is immediately disqualified.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing",
            aliases: new[] { "black flag" });

        yield return Term("dsq-racing", "DSQ",
            "Disqualification — a boat penalized for a rule violation during a race, scored as one more than the number of entries.",
            pillar: "racing",
            aliases: new[] { "disqualification" });

        yield return Term("dnf-racing", "DNF",
            "Did Not Finish — a boat that started but did not cross the finish line. Scored as one more than the number of starters.",
            pillar: "racing",
            aliases: new[] { "did not finish" });

        yield return Term("dns-racing", "DNS",
            "Did Not Start — a boat that did not cross the start line within the time limit. Scored as one more than the number of entries.",
            pillar: "racing",
            aliases: new[] { "did not start" });

        yield return Term("protest-flag", "Protest Flag",
            "A red flag (or International Code flag Bravo) displayed by a boat intending to protest another boat's rule violation — must be flown conspicuously and promptly.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing");

        yield return Term("mark-room", "Mark Room",
            "The space a boat needs to sail her proper course to round or pass a mark — an inside boat at the zone is entitled to mark room from outside boats.",
            pillar: "racing",
            aliases: new[] { "room at the mark" });
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // 1. Displacement vs Planing vs Semi-Displacement
        yield return new QuizSeedStub
        {
            Slug = "displacement-vs-planing-quiz",
            Title = "Displacement vs Planing Hulls — Mastery Check",
            TargetEntrySlug = "displacement-vs-planing-vs-semi-displacement",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A displacement hull's maximum speed is primarily limited by:",
                    Choices = new() { "Engine horsepower", "Waterline length", "Beam width", "Draft depth" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Displacement hulls are limited by hull speed, which is a function of waterline length: approximately 1.34 x sqrt(LWL in feet)."
                },
                new() {
                    Prompt = "What happens when a planing hull exceeds hull speed?",
                    Choices = new() { "It sinks deeper into the water", "It climbs over its own bow wave and rides on top of the water", "It capsizes", "Nothing — planing hulls don't have a hull speed" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A planing hull transitions from pushing water aside to riding on top of it, breaking free of the displacement speed barrier."
                },
                new() {
                    Prompt = "A semi-displacement hull is best described as:",
                    Choices = new() { "A hull that planes at all speeds", "A hull that can exceed hull speed somewhat but cannot fully plane", "A catamaran hull form", "A hull designed only for protected waters" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Semi-displacement hulls can exceed theoretical hull speed by partially lifting out of the water but do not achieve full planing."
                },
                new() {
                    Prompt = "Which D/L ratio range indicates a heavy displacement cruising boat?",
                    Choices = new() { "Below 100", "100-200", "200-300", "Above 300" },
                    CorrectChoiceIndex = 3,
                    Explanation = "A D/L ratio above 300 indicates a heavy displacement vessel — typical of bluewater cruisers and traditional designs."
                },
                new() {
                    Prompt = "In the displacement formula (speed = 1.34 x sqrt(LWL)), a 36-foot waterline gives a hull speed of approximately:",
                    Choices = new() { "6.0 knots", "8.0 knots", "10.0 knots", "12.0 knots" },
                    CorrectChoiceIndex = 1,
                    Explanation = "1.34 x sqrt(36) = 1.34 x 6 = 8.04 knots."
                },
            }
        };

        // 2. Hull Speed Formula
        yield return new QuizSeedStub
        {
            Slug = "hull-speed-formula-quiz",
            Title = "Hull Speed — Mastery Check",
            TargetEntrySlug = "hull-speed-formula",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The hull speed formula uses which measurement of length?",
                    Choices = new() { "Length Overall (LOA)", "Length on Deck (LOD)", "Length at Waterline (LWL)", "Beam" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Hull speed is based on the waterline length — the length of the hull in contact with the water at rest."
                },
                new() {
                    Prompt = "The constant in the hull speed formula (in knots and feet) is approximately:",
                    Choices = new() { "0.67", "1.00", "1.34", "2.43" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Hull speed in knots ≈ 1.34 × √(LWL in feet). The metric equivalent uses a different constant."
                },
                new() {
                    Prompt = "Hull speed is related to which physical phenomenon?",
                    Choices = new() { "Skin friction", "The bow wave wavelength matching the waterline length", "Propeller cavitation", "Wind resistance" },
                    CorrectChoiceIndex = 1,
                    Explanation = "At hull speed, the boat's bow wave wavelength equals the waterline length, creating a deep trough at the stern that traps the boat."
                },
                new() {
                    Prompt = "A boat with a 25-foot waterline has a theoretical hull speed of approximately:",
                    Choices = new() { "5.0 knots", "6.7 knots", "7.5 knots", "8.4 knots" },
                    CorrectChoiceIndex = 1,
                    Explanation = "1.34 × √25 = 1.34 × 5 = 6.7 knots."
                },
                new() {
                    Prompt = "Which type of hull is most strictly limited by hull speed?",
                    Choices = new() { "Planing hull", "Displacement hull", "Foiling hull", "Hydrofoil" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Displacement hulls cannot climb over their bow wave and are effectively capped at hull speed. Planing and foiling hulls can exceed it."
                },
            }
        };

        // 3. Righting Moment and Stability
        yield return new QuizSeedStub
        {
            Slug = "righting-moment-stability-quiz",
            Title = "Righting Moment & Stability — Mastery Check",
            TargetEntrySlug = "righting-moment-and-stability",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Righting moment is the product of:",
                    Choices = new() { "Wind speed and sail area", "Displacement and the horizontal distance between centers of gravity and buoyancy", "Hull length and beam", "Mast height and keel depth" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Righting moment = displacement × GZ (the horizontal distance between the center of gravity and center of buoyancy)."
                },
                new() {
                    Prompt = "The Angle of Vanishing Stability (AVS) is the heel angle where:",
                    Choices = new() { "The boat reaches maximum speed", "The righting moment becomes zero and the boat will not self-right", "The mast touches the water", "The rudder loses effectiveness" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Beyond the AVS, the righting moment becomes negative — the boat is pushed further over rather than returning upright."
                },
                new() {
                    Prompt = "A bluewater cruising boat should ideally have an AVS of at least:",
                    Choices = new() { "90°", "100°", "120°", "150°" },
                    CorrectChoiceIndex = 2,
                    Explanation = "An AVS of 120° or more is considered desirable for offshore passages, ensuring the boat can recover from a severe knockdown."
                },
                new() {
                    Prompt = "Which of these increases a boat's righting moment?",
                    Choices = new() { "Raising the center of gravity", "Adding ballast low in the keel", "Reducing beam", "Shortening the keel" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Lowering the center of gravity by adding ballast deep in the keel increases the righting arm (GZ) at any heel angle."
                },
                new() {
                    Prompt = "The GZ curve of a typical sailboat shows maximum righting moment at approximately:",
                    Choices = new() { "10-20° of heel", "40-70° of heel", "90° of heel", "120° of heel" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Maximum GZ typically occurs between 40° and 70° — the precise angle depends on the hull form and ballast ratio."
                },
            }
        };

        // 4. Full Keel vs Fin Keel
        yield return new QuizSeedStub
        {
            Slug = "full-keel-vs-fin-keel-quiz",
            Title = "Full Keel vs Fin Keel — Mastery Check",
            TargetEntrySlug = "full-keel-vs-fin-keel",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Which keel type generally allows a boat to point higher into the wind?",
                    Choices = new() { "Full keel", "Fin keel", "Bilge keel", "Centerboard (retracted)" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Fin keels have a higher aspect ratio, generating more lift per unit of drag, which allows better upwind pointing ability."
                },
                new() {
                    Prompt = "A full-keel boat is generally preferred for bluewater cruising because:",
                    Choices = new() { "It is faster upwind", "It tracks well, protects the rudder, and is more forgiving if grounded", "It has less wetted surface area", "It is lighter" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Full keels provide directional stability, protect the rudder in a grounding, and are structurally robust for ocean passages."
                },
                new() {
                    Prompt = "The term 'lateral resistance' in the context of keels refers to:",
                    Choices = new() { "The keel's weight", "The keel's resistance to sideways movement through the water", "The drag created by barnacles", "The keel's color" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Lateral resistance is the keel's ability to resist leeway — the sideways push of the wind on the sails."
                },
                new() {
                    Prompt = "A fin keel's primary disadvantage compared to a full keel is:",
                    Choices = new() { "Higher cost", "Less wetted surface", "Greater vulnerability to grounding damage and more dependent on a separate rudder", "Better light-air performance" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Fin keels concentrate structural loads, are more vulnerable when grounded, and leave the rudder exposed and unsupported."
                },
                new() {
                    Prompt = "A 'modified full keel' or 'cutaway forefoot' design combines:",
                    Choices = new() { "Two keels on the bilge", "A full keel's tracking with a fin keel's reduced wetted surface area forward", "A daggerboard and a fin", "A keel that retracts into the hull" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The cutaway forefoot removes the forward portion of a full keel, reducing drag while retaining much of the tracking stability."
                },
            }
        };

        // 5. Sail Types Inventory
        yield return new QuizSeedStub
        {
            Slug = "sail-types-inventory-quiz",
            Title = "Sail Types — Mastery Check",
            TargetEntrySlug = "sail-types-inventory",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A genoa differs from a jib primarily in that it:",
                    Choices = new() { "Is made of heavier cloth", "Overlaps the mast — its clew extends aft of the mast", "Can only be used downwind", "Is always self-tacking" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A genoa's defining feature is that it overlaps the mast. A jib's clew is forward of the mast within the foretriangle."
                },
                new() {
                    Prompt = "A spinnaker is designed for use on which points of sail?",
                    Choices = new() { "Close-hauled only", "Beam reach to running (downwind sailing)", "Upwind only", "All points of sail equally" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Spinnakers are large, lightweight sails flown from a pole or bowsprit for reaching and running downwind."
                },
                new() {
                    Prompt = "An asymmetric spinnaker (also called a gennaker) differs from a symmetric spinnaker in that it:",
                    Choices = new() { "Is flown from a spinnaker pole", "Is tacked to the bow or bowsprit and trimmed like a large jib", "Can only be used in light air", "Is smaller than a jib" },
                    CorrectChoiceIndex = 1,
                    Explanation = "An asymmetric spinnaker is tacked at the bow centerline and sheeted like a headsail — easier to handle but less effective dead downwind than a symmetric spinnaker."
                },
                new() {
                    Prompt = "Roller furling on a headsail allows the crew to:",
                    Choices = new() { "Replace the halyard", "Roll the sail around the headstay to reduce or stow it from the cockpit", "Fly the sail without sheets", "Automatically tack" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Roller furling wraps the headsail around the headstay, enabling easy reefing and stowing without going to the foredeck."
                },
                new() {
                    Prompt = "A storm jib (also called a 'No. 4' or 'spitfire jib') is characterized by:",
                    Choices = new() { "Very heavy cloth, small area, and high-clew design for extreme weather", "Lightweight nylon for light air", "Full-length battens", "Being the largest headsail aboard" },
                    CorrectChoiceIndex = 0,
                    Explanation = "Storm jibs are small, extremely strong sails set on an inner forestay or headstay for survival conditions — typically bright orange for visibility."
                },
            }
        };

        // 6. Marine Diesel Engines Basics
        yield return new QuizSeedStub
        {
            Slug = "marine-diesel-basics-quiz",
            Title = "Marine Diesel Engines — Mastery Check",
            TargetEntrySlug = "marine-diesel-engines-basics",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The raw water cooling system on a marine diesel draws water from:",
                    Choices = new() { "The freshwater tank", "A through-hull fitting below the waterline", "The exhaust pipe", "The bilge" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Raw water is drawn through a seacock and strainer from outside the hull, then passes through the heat exchanger to cool the engine's freshwater circuit."
                },
                new() {
                    Prompt = "The most common cause of marine diesel engine failure is:",
                    Choices = new() { "Bad spark plugs", "Contaminated or restricted fuel supply", "Overcharged batteries", "Propeller ventilation" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Diesel engines have no spark plugs. Dirty fuel, clogged filters, and water in fuel are the leading causes of failure — carry spare fuel filters."
                },
                new() {
                    Prompt = "A diesel engine's raw water impeller should be inspected or replaced:",
                    Choices = new() { "Every 5 years", "At least annually or every 200 engine hours", "Only when the engine overheats", "Never — it's a lifetime part" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Impellers degrade from heat, wear, and sitting idle. Annual replacement prevents catastrophic overheating from impeller failure."
                },
                new() {
                    Prompt = "Black exhaust smoke from a marine diesel typically indicates:",
                    Choices = new() { "Coolant leak into the combustion chamber", "Overloading, dirty air filter, or injector problems causing incomplete combustion", "Normal operation", "Low oil level" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Black smoke means unburned fuel — often from a dirty air filter, worn injectors, or running the engine under excessive load."
                },
                new() {
                    Prompt = "Before starting a marine diesel engine, a prudent sailor should always:",
                    Choices = new() { "Turn off all electronics", "Check the oil level, verify raw water seacock is open, and visually inspect the engine compartment", "Warm the glow plugs for 10 minutes", "Disconnect the shore power" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A pre-start check catches low oil, closed seacocks (causing immediate overheating), loose belts, and fuel leaks before they become emergencies."
                },
            }
        };

        // 7. Marine Electrical 12V/24V
        yield return new QuizSeedStub
        {
            Slug = "marine-electrical-quiz",
            Title = "Marine Electrical Systems — Mastery Check",
            TargetEntrySlug = "marine-electrical-12v-24v",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "On a typical cruising sailboat with a 12V system, a fully charged lead-acid battery bank reads approximately:",
                    Choices = new() { "11.0V", "12.0V", "12.7V", "14.4V" },
                    CorrectChoiceIndex = 2,
                    Explanation = "A fully charged 12V lead-acid battery at rest reads about 12.6-12.8V. Below 12.0V indicates a significantly discharged state."
                },
                new() {
                    Prompt = "Why do most marine electrical systems use a dedicated 'house' battery bank separate from the 'engine start' battery?",
                    Choices = new() { "To save weight", "So house loads don't deplete the starting battery — ensuring the engine can always be started", "Because different batteries use different voltages", "For aesthetic reasons" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Isolating the engine start battery ensures you can always start the engine even if house loads drain the house bank."
                },
                new() {
                    Prompt = "The proper wire type for marine DC wiring is:",
                    Choices = new() { "Standard residential copper wire (solid core)", "Tinned marine-grade stranded copper wire", "Aluminum wire", "Any insulated wire" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Marine wire must be tinned stranded copper to resist corrosion from the saltwater environment and withstand vibration without breaking."
                },
                new() {
                    Prompt = "Voltage drop in a long wire run can be reduced by:",
                    Choices = new() { "Using thinner wire", "Using thicker (larger gauge number) wire", "Using thicker (lower gauge number) wire to reduce resistance", "Adding more connections" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Lower AWG numbers mean thicker wire with less resistance per foot, reducing voltage drop over long runs."
                },
                new() {
                    Prompt = "A marine circuit breaker panel should have individual breakers for each circuit because:",
                    Choices = new() { "It looks better", "It allows isolating individual circuits for troubleshooting and protects each circuit from overload", "Circuit breakers are cheaper than switches", "It reduces total power consumption" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Individual breakers provide overcurrent protection for each wire gauge and allow selective isolation without affecting other systems."
                },
            }
        };

        // 8. GRIB Files and Weather Routing
        yield return new QuizSeedStub
        {
            Slug = "grib-weather-routing-quiz",
            Title = "GRIB Files & Weather Routing — Mastery Check",
            TargetEntrySlug = "grib-files-and-weather-routing",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "GRIB files contain:",
                    Choices = new() { "Satellite photographs of clouds", "Gridded numerical weather prediction data (wind, pressure, waves, etc.)", "Text weather forecasts", "Tide tables" },
                    CorrectChoiceIndex = 1,
                    Explanation = "GRIB (GRIdded Binary) files contain model output data in a compressed binary format — typically wind speed/direction, pressure, and wave parameters on a lat/lon grid."
                },
                new() {
                    Prompt = "A weather routing program optimizes a passage by combining:",
                    Choices = new() { "Crew preferences and meal schedules", "GRIB weather forecasts with the boat's polar diagram (speed vs. wind angle)", "Only tidal current data", "Historical weather averages only" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Weather routing uses forecast wind data and the boat's performance polars to calculate the fastest (or safest, or most comfortable) route."
                },
                new() {
                    Prompt = "GRIB files can be obtained offshore via:",
                    Choices = new() { "Only broadband internet", "SSB/HF radio email (SailMail/Winlink), satellite phone, or Iridium GO", "VHF radio", "They cannot be obtained offshore" },
                    CorrectChoiceIndex = 1,
                    Explanation = "GRIB files are compact enough to download via low-bandwidth offshore connections including SSB radio email and satellite data links."
                },
                new() {
                    Prompt = "The main limitation of relying solely on GRIB data for weather is:",
                    Choices = new() { "GRIB files are always wrong", "GRIB data shows model output, not observed conditions — localized phenomena like squalls and sea breezes may not appear", "GRIB files are too large to open", "GRIB data is only available for the Atlantic" },
                    CorrectChoiceIndex = 1,
                    Explanation = "GRIB files show numerical model predictions at fixed grid resolution — they smooth out small-scale weather features and can miss rapid developments."
                },
                new() {
                    Prompt = "A 'polar diagram' (or 'polar plot') for a sailboat shows:",
                    Choices = new() { "The boat's compass error", "Predicted boat speed for each wind angle and wind speed combination", "The location of magnetic north", "Historical racing results" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A polar diagram plots target boat speed as a function of true wind angle for various wind strengths — the essential performance data for weather routing."
                },
            }
        };

        // 9. Coastal Piloting Basics
        yield return new QuizSeedStub
        {
            Slug = "coastal-piloting-basics-quiz",
            Title = "Coastal Piloting — Mastery Check",
            TargetEntrySlug = "coastal-piloting-basics",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A three-bearing fix requires bearings on:",
                    Choices = new() { "The same object taken three times", "Three different charted objects, ideally spread about 60° apart", "Three GPS satellites", "Three crew members" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Three bearings from different charted landmarks form a triangle (cocked hat) — a small cocked hat indicates good accuracy."
                },
                new() {
                    Prompt = "Lateral buoys in IALA Region B (the Americas) use the convention:",
                    Choices = new() { "Red right returning — keep red marks to starboard when entering from seaward", "Red right returning — keep red marks to port when entering", "Green right returning", "Yellow right returning" },
                    CorrectChoiceIndex = 0,
                    Explanation = "'Red right returning' means red channel markers are kept to starboard when returning from sea (heading upstream or into port) in IALA Region B."
                },
                new() {
                    Prompt = "Charted depths on most modern nautical charts are referenced to:",
                    Choices = new() { "Mean sea level", "Mean Higher High Water", "Chart datum (usually Mean Lower Low Water or Lowest Astronomical Tide)", "Average water depth" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Chart datum is a conservative low-water reference so charted depths represent near-minimum conditions — actual water is almost always deeper."
                },
                new() {
                    Prompt = "A line of position (LOP) is:",
                    Choices = new() { "A confirmed position", "A line on the chart along which your boat must lie based on a single observation", "A GPS waypoint", "A course to steer" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A single bearing or distance observation gives one LOP — your position is somewhere on that line. Two LOPs that cross give a fix."
                },
                new() {
                    Prompt = "When taking a visual bearing, the most accurate results come from:",
                    Choices = new() { "Estimating with your arm", "Using a hand bearing compass on a distinct charted landmark at a moderate distance", "Using binoculars without a compass", "Taking the bearing while the boat is heeling sharply" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A hand bearing compass on a well-defined, charted feature at a reasonable distance (not too close, not too far) gives the most reliable visual bearing."
                },
            }
        };

        // 10. GPS, AIS, Radar & ECDIS Overview
        yield return new QuizSeedStub
        {
            Slug = "gps-ais-radar-ecdis-quiz",
            Title = "Electronic Navigation Systems — Mastery Check",
            TargetEntrySlug = "gps-ais-radar-ecdis-overview",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "AIS Class B transponders, commonly used on recreational sailboats, differ from Class A in that they:",
                    Choices = new() { "Transmit at lower power and less frequently", "Are more expensive", "Can only receive, not transmit", "Use satellite instead of VHF" },
                    CorrectChoiceIndex = 0,
                    Explanation = "Class B transponders transmit at 2W (vs 12.5W for Class A) and at longer intervals — adequate for recreational use but with reduced range."
                },
                new() {
                    Prompt = "The primary advantage of radar over AIS for collision avoidance is that radar:",
                    Choices = new() { "Is cheaper to install", "Can detect objects that do not carry transponders (land, unlit buoys, vessels without AIS)", "Gives the other vessel's name", "Works only in clear weather" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Radar detects any reflective target — including vessels without AIS, navigation aids, coastlines, and rain squalls."
                },
                new() {
                    Prompt = "ECDIS and chartplotter systems use which type of charts?",
                    Choices = new() { "Paper charts photographed as images", "Electronic Navigational Charts (ENCs) — digital vector chart data", "Satellite imagery only", "Hand-drawn pilot charts" },
                    CorrectChoiceIndex = 1,
                    Explanation = "ECDIS uses official vector ENCs that allow querying, layering, and automated alarms — fundamentally different from raster chart images."
                },
                new() {
                    Prompt = "GPS accuracy can be degraded by:",
                    Choices = new() { "Atmospheric interference, multipath reflections, and satellite geometry", "The color of the antenna", "Water temperature", "Wind speed" },
                    CorrectChoiceIndex = 0,
                    Explanation = "Ionospheric delays, signal reflections off nearby structures, and poor satellite geometry (all satellites in one part of the sky) degrade GPS accuracy."
                },
                new() {
                    Prompt = "A prudent navigator should treat GPS/chartplotter position as:",
                    Choices = new() { "Absolutely precise and infallible", "One source of information to be cross-checked with visual bearings, radar, depth, and dead reckoning", "Only useful offshore", "Less accurate than dead reckoning" },
                    CorrectChoiceIndex = 1,
                    Explanation = "No single system is infallible. Good seamanship requires cross-checking electronic positions with all available sources."
                },
            }
        };

        // 11. Dead Reckoning Method (replaces heavy-weather-tactics which already has a quiz)
        yield return new QuizSeedStub
        {
            Slug = "dead-reckoning-method-quiz",
            Title = "Dead Reckoning — Mastery Check",
            TargetEntrySlug = "dead-reckoning-method",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Dead reckoning (DR) determines position by:",
                    Choices = new() { "Taking bearings on landmarks", "Advancing a known position using course steered and distance traveled through the water", "Using GPS satellites", "Observing celestial bodies" },
                    CorrectChoiceIndex = 1,
                    Explanation = "DR uses the last known position, compass heading, speed, and elapsed time to project a new position — no external observations required."
                },
                new() {
                    Prompt = "The main source of error in dead reckoning over time is:",
                    Choices = new() { "The compass being too large", "Unaccounted current, leeway, and cumulative small steering errors", "Using a digital clock instead of analog", "Plotting on too small a chart" },
                    CorrectChoiceIndex = 1,
                    Explanation = "DR does not account for current or leeway — these uncompensated forces cause the DR position to drift from the actual position over time."
                },
                new() {
                    Prompt = "An Estimated Position (EP) improves on DR by adding:",
                    Choices = new() { "GPS data", "A correction for estimated current set and drift", "Radar ranges", "A second compass" },
                    CorrectChoiceIndex = 1,
                    Explanation = "An EP applies an estimated current vector to the DR position, giving a more realistic position — but it's still an estimate, not a fix."
                },
                new() {
                    Prompt = "On a chart, a DR position is conventionally marked as:",
                    Choices = new() { "A circle with a dot", "A small triangle", "A semicircle", "A square with a dot" },
                    CorrectChoiceIndex = 2,
                    Explanation = "A DR position is marked with a semicircle. A fix is a circle with a dot. An EP is a square with a dot."
                },
                new() {
                    Prompt = "Dead reckoning remains essential even with GPS because:",
                    Choices = new() { "It's more accurate", "GPS can fail due to equipment failure, jamming, or power loss — DR is the fundamental backup", "It's required by law", "It provides weather data" },
                    CorrectChoiceIndex = 1,
                    Explanation = "GPS is an electronic system that can fail. Maintaining a DR plot ensures you always have an approximate position to work from."
                },
            }
        };

        // 12. Provisioning for Ocean Passage
        yield return new QuizSeedStub
        {
            Slug = "provisioning-ocean-passage-quiz",
            Title = "Provisioning for Passage — Mastery Check",
            TargetEntrySlug = "provisioning-for-ocean-passage",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A common guideline for water provisioning on an ocean passage is:",
                    Choices = new() { "0.5 liters per person per day", "2-3 liters per person per day for drinking plus cooking allowance", "10 liters per person per day", "Water is only needed if there's no rain" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A minimum of 2-3 liters per person per day for drinking and cooking is standard planning — plus a safety margin for the passage duration and possible delays."
                },
                new() {
                    Prompt = "When provisioning for a long passage, which storage approach best prevents spoilage?",
                    Choices = new() { "Store everything in the same locker", "Plan meals in reverse order — eat perishables first, then move to canned and dried goods", "Freeze everything", "Only buy canned goods" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Eating fresh produce, dairy, and bread in the first week then transitioning to canned, dried, and preserved foods extends the provision life across a long passage."
                },
                new() {
                    Prompt = "Provisioning should always include extra stores beyond the planned passage time because:",
                    Choices = new() { "The crew might get bored", "Delays from calms, storms, equipment failure, or diversion to alternate ports are common at sea", "Food tastes better when there's a surplus", "Customs requires it" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Ocean passages routinely take longer than planned — provisioning for 150% of the expected duration provides a prudent safety margin."
                },
                new() {
                    Prompt = "For meals underway in heavy weather, the best approach is:",
                    Choices = new() { "Skip meals until the weather improves", "Pre-prepare simple one-pot meals and thermosed hot drinks that can be consumed with minimal galley time", "Cook elaborate meals to boost morale", "Only eat raw food" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Thermos bottles filled during calm periods and pre-prepared one-pot meals reduce time in the galley when the boat is pitching and rolling violently."
                },
                new() {
                    Prompt = "Fresh eggs for passage provisioning can last several weeks without refrigeration if:",
                    Choices = new() { "They are stored in water", "They are unwashed, turned regularly, and stored in a cool, ventilated location", "They are painted blue", "This is not possible — eggs always require refrigeration" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Unwashed eggs retain their natural protective cuticle. Turning them every few days and storing in a cool place keeps them viable for 3-4 weeks."
                },
            }
        };

        // 13. Racing Rules of Sailing Overview
        yield return new QuizSeedStub
        {
            Slug = "racing-rules-overview-quiz",
            Title = "Racing Rules — Mastery Check",
            TargetEntrySlug = "racing-rules-of-sailing-overview",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "In the Racing Rules of Sailing, a boat on port tack approaching a boat on starboard tack must:",
                    Choices = new() { "Stand on and maintain course", "Keep clear — starboard tack has right of way", "Hail for room", "Both boats alter course" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 10: a port-tack boat shall keep clear of a starboard-tack boat. This is the most fundamental right-of-way rule in racing."
                },
                new() {
                    Prompt = "The 'zone' around a mark (for mark-room purposes) is defined as:",
                    Choices = new() { "One boat length", "Three boat lengths of the nearest boat", "The distance a boat can drift in 10 seconds", "The width of the channel" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The zone is three hull lengths of the nearest boat — when boats are overlapped at the zone, the outside boat must give mark room."
                },
                new() {
                    Prompt = "A boat that accepts a two-turns penalty (720° turn) must:",
                    Choices = new() { "Continue racing normally", "Complete two full turns (two tacks and two gybes) as soon as possible after the incident", "Withdraw from the race", "Pay a fee to the race committee" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A two-turns penalty involves promptly making two complete 360° turns (including tacks and gybes) while keeping clear of other boats."
                },
                new() {
                    Prompt = "The standard racing starting sequence begins with the warning signal how many minutes before the start?",
                    Choices = new() { "1 minute", "3 minutes", "5 minutes", "10 minutes" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The standard sequence is: warning signal (5 min before start), preparatory signal (4 min), one-minute signal (1 min), start signal (0) — with flags and sound signals at each mark."
                },
                new() {
                    Prompt = "An 'overlap' between two boats exists when:",
                    Choices = new() { "Their masts are aligned", "Neither is clear astern — the bow of the trailing boat is forward of the stern of the leading boat", "They are on the same tack", "They are within shouting distance" },
                    CorrectChoiceIndex = 1,
                    Explanation = "An overlap exists when neither boat is clear astern of the other — meaning the trailing boat's bow has reached or passed the leading boat's stern."
                },
            }
        };

        // 14. Tacking vs Gybing Explained (replaces colregs-give-way which already has a quiz)
        yield return new QuizSeedStub
        {
            Slug = "tacking-vs-gybing-quiz",
            Title = "Tacking vs Gybing — Mastery Check",
            TargetEntrySlug = "tacking-vs-gybing-explained",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "During a tack, the bow passes through:",
                    Choices = new() { "The dead downwind zone", "The eye of the wind (head-to-wind)", "The beam reach zone", "The stern wake" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Tacking turns the bow through the wind — the sails momentarily luff as the boat passes through the no-go zone before filling on the new tack."
                },
                new() {
                    Prompt = "An accidental gybe is most dangerous because:",
                    Choices = new() { "The boat stops", "The boom sweeps violently across the cockpit with full wind load, potentially injuring crew or damaging rigging", "The sails luff", "The boat turns too slowly" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In a gybe, the boom swings across with the full force of the wind behind it. An uncontrolled gybe can cause serious injury, break the gooseneck, or damage the rig."
                },
                new() {
                    Prompt = "To prevent an accidental gybe when running downwind, a crew should:",
                    Choices = new() { "Remove the boom", "Use a preventer (boom vang to windward or line to the bow) and maintain awareness of the wind angle", "Sail faster", "Lower all sails" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A preventer line from the boom to the bow or a windward-side vang holds the boom forward if the wind catches the wrong side of the mainsail."
                },
                new() {
                    Prompt = "The command 'Ready about' followed by 'Lee ho' or 'Helm's alee' signals:",
                    Choices = new() { "A gybe is beginning", "A tack is beginning — the helm is being pushed to leeward", "Sails are being furled", "The anchor is being dropped" },
                    CorrectChoiceIndex = 1,
                    Explanation = "'Ready about' warns the crew to prepare; 'Helm's alee' or 'Lee ho' announces the tiller is being pushed to leeward, starting the tack."
                },
                new() {
                    Prompt = "When gybing in strong winds, the safest technique is to:",
                    Choices = new() { "Let the boom swing freely", "Trim the mainsheet to center the boom before the gybe, then ease it out on the new side in a controlled manner", "Drop the mainsail first", "Turn the boat as fast as possible" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Sheeting the boom to center before gybing limits the distance it travels and the force of the swing — then easing it controlled on the new side."
                },
            }
        };

        // 15. Man Overboard Basics
        yield return new QuizSeedStub
        {
            Slug = "man-overboard-basics-quiz",
            Title = "Man Overboard Recovery — Mastery Check",
            TargetEntrySlug = "man-overboard-basics",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The first action when someone falls overboard is:",
                    Choices = new() { "Turn the boat around immediately", "Shout 'MAN OVERBOARD,' point at the person, press the MOB button on the GPS, and throw flotation", "Call the Coast Guard", "Lower the sails" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Immediate actions: alert the crew, designate a pointer to never lose sight of the MOB, mark the GPS position, and deploy flotation — all before any maneuvering."
                },
                new() {
                    Prompt = "The 'quick-stop' MOB recovery method involves:",
                    Choices = new() { "Sailing away from the MOB for several minutes before tacking back", "Immediately tacking and circling back to the MOB in a tight loop, keeping the MOB close", "Dropping all sails and drifting", "Starting the engine only" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Quick-stop keeps the boat close to the MOB by tacking immediately and sailing a tight circle back — preferred because it minimizes the time and distance from the victim."
                },
                new() {
                    Prompt = "When approaching an MOB for pickup, the boat should ideally approach:",
                    Choices = new() { "From directly downwind at full speed", "Slowly, from a close-reaching angle on the leeward side, coming to a stop with the MOB alongside the lee shrouds", "From directly upwind", "At maximum hull speed" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A leeward approach lets the boat drift toward the MOB, and the hull shields them from waves. Speed must be controlled to stop alongside without overrunning."
                },
                new() {
                    Prompt = "Getting a conscious MOB back aboard is often the hardest part because:",
                    Choices = new() { "They refuse to come back", "A waterlogged person is extremely heavy, freeboard is high, and crew may lack the strength to lift them — a boarding ladder or sling is essential", "The boat is moving too fast", "They need to sign paperwork first" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A person in the water with soaked clothing and declining strength is very difficult to lift over the rail — dedicated MOB recovery gear (parbuckle sling, swim ladder, halyard) must be rigged."
                },
                new() {
                    Prompt = "Hypothermia can incapacitate a person in cold water (below 15°C / 59°F) within:",
                    Choices = new() { "Several hours — there is no rush", "15-45 minutes depending on water temperature, clothing, and body type", "Only after 24 hours", "Hypothermia only occurs in freezing water" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Cold water robs body heat 25 times faster than air. Loss of dexterity occurs in minutes; incapacitation in 15-45 minutes in cold water — speed is critical."
                },
            }
        };
    }
}
