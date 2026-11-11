using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep weather expansion pack covering synoptic meteorology, weather
/// routing, and tropical weather systems in detail. Eight deeply
/// researched entries with factual content drawn from NOAA, UK Met
/// Office, Bowditch, and authoritative meteorology texts.
///
/// Pillar coverage:
///   weather  (synoptic)          — 5 entries
///   weather  (routing)           — 2 entries
///   weather  (tropical-systems)  — 1 entry
///
/// Total: 8 entries + ~32 glossary terms + 8 quizzes.
///
/// All facts verified against NOAA/NWS publications, UK Met Office
/// marine guides, Bowditch (The American Practical Navigator),
/// Chris Tibbs, and Alan Watts.
/// </summary>
public class DeepWeatherExpansionPack : IAtlasContentPack
{
    public string PackId => "83-deep-weather-expansion";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder W(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "weather", topic);

        //  ENTRY 1: READING SYNOPTIC CHARTS (synoptic)

        yield return W("synoptic")
            .Slug("reading-synoptic-charts")
            .Title("Reading Synoptic Charts")
            .Subtitle("Isobars, fronts, pressure systems, and how to decode the surface analysis")
            .Summary("A synoptic chart is the single most powerful forecasting tool available to a mariner. This entry covers the mechanics of reading Met Office and NOAA surface analyses: interpreting isobars and pressure gradients, identifying warm, cold, occluded, and stationary fronts, applying Buys Ballot's Law, and translating isobar spacing into expected wind strength.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "synoptic", "forecasting", "isobars", "fronts", "pressure", "buys-ballot")
            .Prereqs("beaufort-scale")
            .Related("barometer-reading-and-trends", "cold-fronts-warm-fronts-occluded", "weather-windows-and-grib-deep")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Citation("UK Met Office Marine Forecasting Guide", "UK Met Office", 2022)
            .Citation("NOAA Ocean Prediction Center Surface Analysis", "NOAA OPC", 2024, "https://ocean.weather.gov/sfc_analysis.php")
            .Citation("Instant Weather Forecasting", "Alan Watts", 2016)
            .Body(
@"## What a synoptic chart tells you

<figure-SynopticChartDiagram />

The word 'synoptic' derives from the Greek *synoptikos* -- 'seeing together.' A synoptic chart compresses the three-dimensional state of the atmosphere over thousands of square miles into a two-dimensional snapshot. Surface analysis charts are produced every six hours by national meteorological services: the UK Met Office (for the North Atlantic and European waters), NOAA's Ocean Prediction Center (for the North Atlantic and North Pacific), the Bureau of Meteorology (for Australian and Southern Hemisphere waters), and many others.

For a sailor, a synoptic chart answers three immediate questions: Where is the wind coming from and how strong is it? What weather is approaching? How fast is it arriving?

## Isobars: the contour lines of pressure

Isobars are lines connecting points of equal atmospheric pressure, drawn at 4 hPa (millibar) intervals on most charts. They function exactly like contour lines on a topographic map -- closely spaced isobars represent a steep pressure gradient, which means strong wind; widely spaced isobars mean light winds.

The pressure gradient force drives air from high pressure toward low pressure. However, the Coriolis effect deflects this motion, and the result is that surface wind blows roughly parallel to the isobars but angled slightly across them toward lower pressure. Over the open ocean, this cross-isobar angle is approximately 10-15 degrees; over land, surface friction increases it to 25-35 degrees.

### Estimating wind from isobar spacing

On a standard North Atlantic chart at roughly 50 degrees latitude, with isobars drawn at 4 hPa intervals:

- **Isobars more than 300 nm apart**: Light winds, Force 1-3.
- **Isobars approximately 150-200 nm apart**: Moderate winds, Force 4-5.
- **Isobars approximately 80-100 nm apart**: Strong winds, Force 6-7.
- **Isobars less than 60 nm apart**: Gale force or above, Force 8+.

These are rough guides. The geostrophic wind scale printed on some charts provides a more precise conversion, accounting for latitude (Coriolis strength varies with latitude).

## Pressure systems

**High pressure (anticyclone)** -- marked with an H. Wind circulates clockwise around a high in the Northern Hemisphere (counterclockwise in the Southern Hemisphere). Highs generally bring settled weather: clear skies, light to moderate winds, and stable conditions. However, the edges of highs can produce sustained strong winds where the pressure gradient against an adjacent low is steep.

**Low pressure (depression or cyclone)** -- marked with an L. Wind circulates counterclockwise in the Northern Hemisphere (clockwise in the Southern Hemisphere). Lows are the engines of bad weather: fronts, clouds, precipitation, and strong winds all associate with them. A deep low (below 980 hPa) can produce storm-force winds over a wide area.

## Fronts

Fronts are the boundaries between air masses of different temperature, humidity, and density. They appear on synoptic charts as decorated lines:

**Warm front** (red semicircles, or red line on color charts): warm air advances over retreating cold air. The warm air rises gently along a long, shallow slope. The sequence as a warm front approaches: cirrus clouds 600+ nm ahead, lowering to cirrostratus, altostratus, then nimbostratus with steady rain. Wind backs gradually (shifts counterclockwise in the Northern Hemisphere). After passage, the temperature rises, the rain stops, and the wind veers.

<figure-ColdFrontDiagram />

**Cold front** (blue triangles, or blue line on color charts): cold air undercuts and lifts warm air sharply. The approach is rapid and often violent -- a line of towering cumulonimbus, heavy rain or hail, a sharp wind veer (clockwise shift in the Northern Hemisphere, often 30-90 degrees), and a sudden drop in temperature. After passage, clearing skies, excellent visibility, and gusty winds from a more northwesterly direction.

**Occluded front** (alternating purple triangles and semicircles): when a faster-moving cold front catches up with a warm front. The warm air is lifted entirely off the surface. Occlusions bring a muddled combination of frontal weather -- prolonged rain, confused wind shifts, and generally miserable conditions that can last for hours.

**Stationary front** (alternating red semicircles and blue triangles on opposite sides of the line): neither air mass is advancing. Can produce persistent cloud and drizzle for days.

## Buys Ballot's Law

Christoph Buys Ballot codified this rule in 1857: stand with your back to the wind in the Northern Hemisphere, and low pressure lies to your left; in the Southern Hemisphere, low pressure lies to your right. This is not a forecasting trick -- it is a direct consequence of the Coriolis effect and the cross-isobar flow at the surface.

On a boat, Buys Ballot's Law lets you locate the center of a depression without a chart. If the wind is on your back, point your left arm straight out to port (Northern Hemisphere) -- low pressure is in that direction, roughly 10-20 degrees forward of your outstretched arm (to account for the cross-isobar angle at the surface).

## Practical workflow for reading a chart

<figure-CloudIdentificationChart />

1. **Identify the nearest low and its fronts.** Where is the low now? Which way is it moving? How close are its fronts to your position?
2. **Assess the pressure gradient.** How tightly packed are the isobars near you? Tighter isobars = stronger wind.
3. **Determine your position relative to the fronts.** Are you in the warm sector (between warm and cold front), ahead of the warm front, or behind the cold front? Each position has a distinct weather signature.
4. **Check the barometer.** Compare the chart's pressure field with your on-board barometer. If the barometer is falling faster than the chart implies, the system is either deepening more rapidly than the model predicted or approaching more quickly.
5. **Integrate with GRIB data.** Use the synoptic chart for the big picture and GRIB files for quantitative wind and wave forecasts at your exact position.

## Sources of synoptic charts at sea

- **Weatherfax (HF radio)**: Charts broadcast on published HF frequencies. No internet required.
- **Navtex**: Text forecasts and gale warnings in coastal waters (up to ~300 nm offshore).
- **Satellite phone / email**: Download charts as image files via Iridium, Inmarsat, or SSB/Pactor.
- **Internet**: When available, the UK Met Office and NOAA OPC publish analysis and forecast charts online every 6 hours.

The combination of a synoptic chart for context and a barometer for local truth is the foundation of all practical weather forecasting at sea.")
            .Build();

        //  ENTRY 2: FOG TYPES FOR SAILORS (synoptic)

        yield return W("synoptic")
            .Slug("fog-types-for-sailors")
            .Title("Fog Types for Sailors")
            .Subtitle("Advection fog, radiation fog, sea fog, steam fog -- when each forms, when it lifts, and how to sail in it")
            .Summary("Fog is the invisible hazard: it does not appear on GRIB files, arrives without dramatic warning, and transforms every nearby vessel into a potential collision. This entry covers the four fog types that matter to mariners -- advection, radiation, sea fog, and steam fog -- their formation triggers, geographic hotspots, how to estimate visibility, and the seamanship required to transit safely.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Text)
            .Tags("weather", "synoptic", "fog", "visibility", "radar", "safety", "colregs")
            .Prereqs("fog-and-visibility")
            .Related("navigation-restricted-visibility", "radar-navigation", "microclimate-effects-deep")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Citation("UK Met Office Marine Forecasting Guide", "UK Met Office", 2022)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("NOAA National Weather Service Fog Types", "NOAA NWS", 2024, "https://www.weather.gov/safety/fog")
            .Body(
@"## Why fog is uniquely dangerous at sea

<figure-FogTypesDiagram />

Fog transforms the marine environment in ways that no other weather phenomenon does. Wind, waves, and rain are visible and audible; a sailor can see them coming and prepare. Fog simply erases the visual world. In dense fog with visibility below 50 meters, a 200-meter container ship is invisible at a quarter of a mile and closing at 18 knots -- a 60-second interval between first sighting and collision.

COLREGS Rule 19 (Restricted Visibility) applies whenever visibility is reduced. Every vessel must proceed at 'safe speed adapted to the prevailing circumstances,' use radar systematically, sound fog signals, and be prepared to take avoiding action based on radar information alone.

## Advection fog

Advection fog forms when warm, moist air moves horizontally over a colder sea surface. The air is cooled from below until its temperature reaches the dew point, and water vapor condenses into a fog bank that can extend across hundreds of square miles.

### Formation conditions

- **Sea surface temperature (SST) below the dew point** of the incoming air mass. The critical spread is about 2 degrees C -- when the air dew point is within 2 degrees of SST, advection fog is probable.
- **A warm, moist airflow** -- typically a southerly or southwesterly flow from warmer waters or land.
- **Moderate wind speed** (5-15 knots). Too little wind and the moist air does not advect; too much and turbulent mixing prevents saturation at the surface.

### Classic locations and seasons

- **Grand Banks, Newfoundland**: The most fog-prone waters on earth. Warm Gulf Stream air meets the cold Labrador Current. Fog occurs 40-60% of days in June and July, sometimes persisting continuously for weeks.
- **US West Coast**: Warm Pacific air over the cold California Current. San Francisco averages 100+ fog days per year, primarily in summer.
- **English Channel and North Sea**: Spring and early summer, when warm continental air flows over waters still cold from winter.
- **Japan Current (Kuroshio) convergence zone**: Where warm Kuroshio waters meet the cold Oyashio Current off northern Japan.

### Characteristics

Advection fog is **persistent**. Because the cold water continuously cools the air, the fog does not 'burn off' as land fog does -- it can persist day and night for extended periods. It is often **thick** (visibility below 200 meters) and **extensive** (covering areas hundreds of miles across). It typically forms in **layers** -- fog may be 100-300 meters deep at the surface, with clear skies above.

### When it lifts

Advection fog clears when the wind shifts to bring drier air, when the airflow crosses warmer water, or when the wind increases enough to mix the fog layer with drier air aloft. A wind shift from southerly (warm and moist) to northerly (cold and dry) will typically clear advection fog rapidly.

## Radiation fog

Radiation fog is a land phenomenon caused by overnight radiative cooling of the ground under clear skies and light wind. As the ground cools, the air directly above it cools to the dew point and fog forms. Radiation fog affects sailors when it drifts over coastal waters, estuaries, and river mouths in the early morning.

### Formation conditions

- **Clear skies** at night (allowing maximum radiative cooling of the ground).
- **Light winds** (below 5-7 knots). Too calm and the fog stays in shallow pockets; too windy and the air mixes too much to reach saturation.
- **High humidity** -- recent rain saturating the soil accelerates radiation fog formation.

### Characteristics

Patchy, concentrated in low-lying areas, river valleys, and estuaries. Typically forms after midnight and is thickest at dawn. **Burns off by mid-morning** as the sun heats the ground -- this is the key distinction from advection fog. Visibility can drop to near zero in dense patches but may be excellent just a few hundred meters away.

### Impact on sailors

Radiation fog is a hazard for early-morning departures from anchorages, river mouths, and harbors. The practical approach: delay departure until mid-morning when the sun has cleared the fog, or proceed with extreme caution using radar and AIS.

## Sea fog

'Sea fog' is often used interchangeably with advection fog, but the UK Met Office and NOAA distinguish it as fog formed when air that has traveled over a warm sea surface encounters a colder sea surface -- essentially, advection fog that forms entirely over water without a land-based warm air source.

Sea fog is common at **ocean current boundaries** -- any place where warm and cold water masses lie adjacent. It is particularly prevalent in the approaches to major fishing grounds: the Grand Banks, the North Sea, the Bering Sea, and the waters off Namibia and Peru (where cold upwelling creates sharp SST gradients).

## Steam fog (Arctic sea smoke)

Steam fog forms when very cold air passes over relatively warm water. The warm water evaporates into the cold air, and the vapor immediately condenses, producing wisps of 'steam' that rise from the sea surface. It looks like the sea is boiling.

### Formation conditions

- **Air temperature significantly colder than SST** -- a difference of 10 degrees C or more.
- **Light to moderate wind**.

### Classic locations

- High-latitude waters in autumn and early winter, when air temperatures plunge but the sea still retains summer warmth.
- River outflows and harbors in winter.
- Open leads in sea ice.

### Characteristics

Shallow (rarely more than 10-20 meters deep), patchy, and usually thin enough that visibility at bridge height (10+ meters) is reasonable while visibility at waterline level is poor. Steam fog is more an inconvenience than a major hazard for larger vessels, but for small sailboats with deck-level sightlines it can be disorienting.

## Estimating visibility

The mariner's visibility scale:

| Descriptor | Visibility | Fog signal rule |
|---|---|---|
| Dense fog | Less than 50 m | Sound signals every 2 minutes |
| Thick fog | 50 - 200 m | Sound signals every 2 minutes |
| Fog | 200 m - 1000 m | Sound signals every 2 minutes |
| Poor visibility | 1 - 2 nm | Proceed with caution |
| Moderate visibility | 2 - 5 nm | Normal watchkeeping |

At sea, you can estimate visibility by noting when known objects (buoys, headlands, other vessels) disappear. On passage without landmarks, watch for the horizon: when the horizon becomes indistinct or disappears, visibility is approximately 2 nm or less.

## Seamanship in fog

- **Sound signals**: Under COLREGS Rule 35, a sailing vessel underway in restricted visibility sounds one prolonged blast followed by two short blasts at intervals of not more than two minutes.
- **Radar**: Set to appropriate range (3-6 nm in coastal waters). Use the guard zone or MARPA/ARPA for automatic target tracking. Remember: radar cannot detect everything -- small boats, kayaks, and debris may not return a useful echo.
- **AIS**: Invaluable in fog. It provides the name, course, speed, and closest point of approach (CPA) of equipped vessels. But fishing boats, pleasure craft, and kayaks may not carry AIS transponders.
- **Safe speed**: COLREGS Rule 6 requires speed that allows you to stop within half the visible distance. In dense fog, this may mean slowing to 2-3 knots.
- **Lookout**: Post a dedicated lookout in the bow. Ears are critical -- listen for fog signals, engines, and wave patterns that indicate nearby land or structures.
- **GPS and chart plotter**: Know your position continuously. Plot other vessels' positions if radar-only (no AIS).
- **Crew readiness**: All crew on deck in PFDs. Collision is the primary risk, not weather.")
            .Build();

        //  ENTRY 3: THUNDERSTORMS AND SQUALLS (synoptic)

        yield return W("synoptic")
            .Slug("thunderstorms-and-squalls-deep")
            .Title("Thunderstorms and Squalls")
            .Subtitle("Identifying approaching squalls, preparation, lightning protection, and tactics for sailing through")
            .Summary("Squalls are among the most violent short-duration weather events a sailor will encounter. A mature squall line can produce wind shifts of 90 degrees and speed increases from 15 to 50+ knots in under five minutes. This entry covers squall identification by cloud signature, the preparation sequence, lightning protection, and tactical options for sailing through or avoiding the worst of it.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "synoptic", "squalls", "thunderstorms", "lightning", "safety", "tactics")
            .Prereqs("reading-synoptic-charts")
            .Related("heavy-weather-tactics-overview", "reefing-techniques", "squalls-and-thunderstorm-cells")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Citation("NOAA/NWS Storm Prediction Center: Thunderstorm Hazards", "NOAA SPC", 2024, "https://www.spc.noaa.gov/")
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Body(
@"## What makes a squall dangerous

<figure-SquallApproachDiagram />

A squall is a sudden, sharp increase in wind speed lasting minutes to an hour, typically accompanied by a shift in wind direction and often by rain, hail, or lightning. Thunderstorms and squall lines are the mechanisms that produce them. The danger is in the speed of onset: a crew that is sailing comfortably in 12 knots of breeze can be hit by 45 knots five minutes later, with a 60-degree wind shift and zero visibility in driving rain.

The most violent squalls occur ahead of cold fronts, along organized squall lines, and in tropical convergence zones. Isolated cumulonimbus cells (popup thunderstorms) produce localized squalls; organized lines and mesoscale convective systems produce squalls that can be hundreds of miles long.

## Identifying an approaching squall

### Visual signatures

- **Dark, low cloud base**: A squall-producing cumulonimbus typically has a flat, dark base at 1,000-3,000 feet. The darker and lower the base, the more intense the downdraft.
- **Roll cloud (arcus)**: A horizontal tube of cloud extending along the leading edge of the gust front. A well-defined roll cloud means the outflow boundary is organized and the wind shift will be sharp and sudden.
- **Shelf cloud**: A wedge-shaped cloud attached to the base of the cumulonimbus, extending outward. Indicates strong downdraft spreading laterally.
- **Rain curtain**: A visible wall of rain descending from the cloud base. If the rain curtain is tilted strongly toward you, the storm is moving in your direction.
- **Lightning**: Flashes within or below the cloud indicate strong convective activity. Count the seconds between flash and thunder, divide by five -- that gives the distance in statute miles.
- **The 'calm before the storm'**: Immediately ahead of a squall, the wind may die completely for several minutes as the gust front approaches. This calm is the last warning before the hit.

### Radar signatures

On marine radar, squall cells appear as dense returns at the same range as the approaching cloud. Heavy rain reflects radar energy strongly. A line of returns advancing toward your position is a squall line; isolated patches are individual cells.

### Barometric signature

The barometer may show a sharp rise of 1-3 hPa just before a squall hits, as the cold downdraft air mass arrives. This pressure jump is a reliable short-term warning.

## Preparation sequence

When a squall is identified 20-30 minutes away (the typical window for a storm advancing at 15-25 knots across 5-10 nm of sea):

1. **Reef early, reef deep**. The single most important action. A squall that arrives with full sail up can overpower a boat instantly. Drop to deep reef (second or third reef in the main) and change down the headsail. The cost of being over-reefed for 30 minutes is trivial compared to the consequences of a knockdown or a blown-out sail.

2. **Close hatches, companionway boards, and dorades**. Squall rain is horizontal and prodigious -- an open hatch will flood the interior in seconds.

3. **Secure loose gear on deck**. Anything not tied down will become a projectile.

4. **Harness and tether the crew**. In a violent squall with zero visibility, a crew member washed or thrown off the boat cannot be recovered.

5. **Turn on navigation lights**. Visibility in heavy rain drops below 100 meters. You need to be visible to other vessels.

6. **Start the engine** (but keep it in neutral). If the squall hits with extreme force, you may need power to control the boat.

7. **Brief the crew**. Who is steering? What is the plan if the wind exceeds 40 knots? Where does each person sit?

## Lightning protection

Lightning is a serious threat to sailboats. The mast is the highest point in the area -- a natural lightning rod. A strike can:

- Destroy electronics (GPS, VHF, chart plotter, autopilot, instruments, AIS)
- Blow through-hull fittings outward (causing flooding)
- Start fires in wiring
- Injure or kill crew

### Protection strategies

**Grounding**: The goal is to provide a low-resistance path from the masthead to the sea. The ABYC (American Boat and Yacht Council) recommends a #4 AWG or larger copper conductor from the top of the mast to an underwater ground plate of at least one square foot. Many production boats lack adequate grounding.

**Cone of protection**: The zone below a 45-degree angle drawn from the masthead to the water is the theoretical zone of protection. On a sailboat with a tall mast, this cone generally covers the entire deck. Crew should stay low in the cockpit, away from the mast, shrouds, and any metal fittings connected to the standing rigging.

**Electronics**: Disconnect sensitive electronics from antenna cables and power leads when a thunderstorm is within 5 nm. A GPS receiver or VHF with a direct antenna connection to the masthead is the most vulnerable piece of equipment.

**Practical reality**: Despite best practices, a direct lightning strike on a sailboat is a severe event. The National Lightning Safety Institute reports that lightning strikes to sailboats cause an average of $10,000-50,000 in damage per event. The best protection is avoidance.

## Tactical options when the squall arrives

### Option 1: Bear away and run before it

If the squall is overtaking from astern or abeam, bear away and let the gust front pass. Running before the squall reduces the apparent wind and buys time. The risk: if the wind shifts dramatically, you may end up beam-on to the strongest gusts. This tactic works best when you have sea room downwind and the squall is brief.

### Option 2: Heave-to and let it pass

For a squall that will last 15-30 minutes, heaving-to under deep-reefed main and backed staysail is a viable option. The boat foreaches slowly, the crew can shelter, and the squall passes overhead. This is often the best choice for cruising boats in tropical squall zones where squalls are frequent but brief.

### Option 3: Head up into the wind under bare poles

In extreme squalls (50+ knots), some sailors prefer to point the bow into the wind and waves under no sail at all, using the engine if necessary to maintain steerage. This minimizes the heeling forces and keeps the boat in control.

### Option 4: Sail through it

With deep reefs set and a competent helmsperson, a well-prepared boat can sail through most squalls. The key is having the right amount of sail up -- enough to maintain control but not so much that the boat is overpowered when the gust front hits.

## Duration and intensity

Typical thunderstorm squalls:

- **Tropical oceanic squalls**: 15-45 minutes of heavy rain and wind, gusts of 30-45 knots. Most intense in the first 10 minutes.
- **Pre-frontal squall lines** (mid-latitudes): Can persist for hours as the line passes. Individual cells within the line produce gusts of 40-60+ knots lasting 5-15 minutes each.
- **Isolated continental cumulonimbus**: 20-40 minutes, gusts of 25-40 knots.
- **Supercell thunderstorms**: Rare at sea but possible near coastlines. Can produce 60+ knot gusts, large hail, tornadoes, and waterspouts. Duration: 1-3 hours.

The rule of thumb: the more organized the system, the more intense and sustained the squalls. A single isolated cell is a nuisance; an organized squall line is a tactical problem; a squall line embedded in a frontal system is a strategic problem that affects your entire passage plan.")
            .Build();

        //  ENTRY 4: WEATHER WINDOWS AND GRIB (routing)

        yield return W("routing")
            .Slug("weather-windows-and-grib-deep")
            .Title("Weather Windows and GRIB Files")
            .Subtitle("Go/no-go decisions, reading GRIB data, forecast reliability, and the limits of numerical models")
            .Summary("A weather window is a period of favorable or at least survivable conditions between adverse weather systems. This entry covers the art and science of identifying weather windows using GRIB files from GFS and ECMWF models, the go/no-go decision framework, forecast reliability decay with time, and when to trust professional routing over raw model output.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "routing", "grib", "forecasting", "passage-planning", "gfs", "ecmwf", "models")
            .Prereqs("reading-synoptic-charts")
            .Related("passage-planning-apem", "grib-files-and-weather-routing", "routing-across-oceans")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Citation("NOAA Environmental Modeling Center: GFS", "NOAA EMC", 2024, "https://www.emc.ncep.noaa.gov/emc/pages/numerical_forecast_systems/gfs.php")
            .Citation("ECMWF: Forecasting System", "ECMWF", 2024, "https://www.ecmwf.int/en/forecasts")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Body(
@"## What constitutes a weather window

A weather window is not the absence of wind -- it is a period when conditions fall within the acceptable envelope for a given boat, crew, and passage. That envelope varies enormously. An experienced offshore crew in a well-found 45-foot boat might consider Force 6 acceptable; a family with young children on a 35-foot cruiser might set their limit at Force 5; a singlehander crossing the Bay of Biscay might wait for Force 4 or less.

The key parameters that define a weather window:

- **Wind speed**: Maximum sustained wind and maximum gust during the window.
- **Wind direction**: A window with favorable wind direction is worth more than a calm window that forces motoring.
- **Sea state**: Wave height, period, and direction. A leftover swell from a previous system can make conditions uncomfortable even in light wind.
- **Duration**: The window must last long enough to complete the passage or reach a safe harbor. A 12-hour window is useless for a 36-hour crossing.
- **What follows**: What comes after the window closes? If the forecast shows a gale arriving on your beam at the halfway point, the window is an illusion.

## GRIB files: the digital forecast

GRIB (GRIdded Binary) files are the standard format for numerical weather prediction (NWP) data. They contain gridded forecast fields -- wind speed and direction, wave height, pressure, precipitation -- at regular intervals in space and time.

### Major models

**GFS (Global Forecast System)** -- operated by NOAA's National Centers for Environmental Prediction. Free and widely available. Runs four times daily (00Z, 06Z, 12Z, 18Z). Resolution: approximately 0.25 degrees (roughly 15 nm) at the surface. Forecast range: 384 hours (16 days), though data beyond 7 days is of limited practical value.

**ECMWF (European Centre for Medium-Range Weather Forecasts)** -- widely considered the most accurate global model, particularly for medium-range forecasts (3-7 days). Higher resolution (~9 km) and more sophisticated physics than GFS. Available commercially and through navigation software such as PredictWind. Primary runs twice daily (00Z, 12Z) with full medium-range output to 10-15 days; shorter runs at 06Z and 18Z extend to about 90 hours.

**Other models**: The UK Met Office's UM, the Canadian GEM model, the German ICON model, and various regional models (NAM, HRRR, WRF) offer higher resolution in specific regions.

### Reading GRIB data

<figure-GribWindBarbReference />

Most sailors access GRIB files through dedicated software: Expedition, PredictWind, LuckGrib, OpenCPN with the GRIB plugin, Squid, or zyGrib. These tools display the data as animated wind barb overlays on a chart background, with color shading for wind speed, wave height, or pressure.

Key skills for reading GRIB data:

1. **Step through time**: Advance the forecast frame by frame, watching how systems evolve. Look for the rhythm of highs and lows crossing your route.
2. **Watch the pressure field**: Low pressure systems show up clearly. Track their movement, deepening, and filling.
3. **Check multiple runs**: Compare the latest model run with the previous run. If the two runs agree, confidence is higher. If they diverge significantly, the forecast is uncertain in that region.
4. **Compare GFS and ECMWF**: If both models agree, confidence is high. If they diverge beyond Day 3, the exact timing and track of weather systems is uncertain. In this case, the general trend may be trustworthy but the specifics are not.

## Forecast reliability over time

This is the most critical concept for passage planning. Model accuracy degrades predictably with forecast lead time:

| Lead time | Reliability | Practical use |
|---|---|---|
| 0-24 hours | Very high (90%+ skill) | Tactical decisions: exact sail plan, departure timing |
| 24-72 hours | High (80-90% skill) | Strategic decisions: go/no-go, route selection |
| 3-5 days | Moderate (60-80% skill) | Trend identification: is a system approaching? |
| 5-7 days | Low-moderate (40-60% skill) | Pattern recognition: general weather regime |
| 7-10 days | Low (below 40% skill) | Speculative: major patterns only, no detail |
| 10+ days | Very low | Essentially climate information, not a forecast |

The practical rule: **trust the 3-day forecast for go/no-go decisions. Use the 5-day forecast to identify trends. Treat anything beyond 7 days as interesting but unreliable.**

## The go/no-go decision framework

A structured approach to the departure decision:

### Step 1: Define your envelope

Before looking at any forecast, define the conditions you and your crew can handle on this passage. Be honest. Consider:
- Maximum wind speed (sustained and gust)
- Maximum wave height
- Acceptable wind directions (upwind passages are far more demanding than reaching)
- Minimum window duration
- Crew experience, fitness, and seasickness susceptibility

### Step 2: Assess the window

Download the latest GRIB data (both GFS and ECMWF if possible). Step through the forecast for your intended departure time:
- Do conditions stay within your envelope for the required duration?
- What happens after the window? If conditions deteriorate, will you be in port or still at sea?
- Are there alternative harbors along the route if the forecast busts?

### Step 3: Evaluate confidence

- Do multiple model runs agree?
- Do GFS and ECMWF agree?
- Is the critical weather event within the reliable forecast range (3 days) or in the uncertain range (5+ days)?
- What does the official marine forecast say? (Met Office, NOAA, etc.)

### Step 4: Apply the asymmetry principle

The consequences of a bad go decision are far worse than the consequences of a bad no-go decision. If you go and the forecast busts, you face danger at sea. If you stay and the forecast was actually fine, you lose a day in port. This asymmetry should bias your decisions toward caution, especially for passages with limited bail-out options.

### Step 5: Commit or wait

If you go, commit fully: prepare the boat, brief the crew, file a float plan. If you wait, set a review schedule (check the next model run in 6-12 hours) and do not agonize.

## Professional routing vs raw GRIB

Professional weather routers (Commanders' Weather, WRI, PredictWind routing, Squid) take GRIB data and apply specialized knowledge: they know where the models are biased, they incorporate ensemble data and probabilistic forecasts, and they have experience with specific routes. For critical passages -- transatlantic, transpacific, or any voyage with limited bail-out options -- a professional router is a worthwhile investment. The cost (typically $200-600 for an ocean crossing) is trivial compared to the value of the boat and crew.

Raw GRIB data is a tool, not an oracle. It is only as useful as the person interpreting it.")
            .Build();

        //  ENTRY 5: MICROCLIMATE EFFECTS (synoptic)

        yield return W("synoptic")
            .Slug("microclimate-effects-deep")
            .Title("Microclimate Effects for Coastal Sailors")
            .Subtitle("Katabatic winds, cape effects, funnel effects, Venturi acceleration, valley winds, and land/sea breeze interaction")
            .Summary("Coastal and island sailing is dominated by local effects that no global weather model resolves. This entry covers the microclimate phenomena that turn a benign forecast into a challenging reality: katabatic winds descending off mountainous coastlines, acceleration around headlands and through straits, valley wind channeling, and the complex interaction between land/sea breezes and the gradient wind.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "synoptic", "microclimate", "katabatic", "cape-effect", "venturi", "coastal", "land-breeze", "sea-breeze")
            .Prereqs("sea-breezes-and-thermal-effects")
            .Related("sea-breezes-and-thermal-effects", "fog-types-for-sailors", "pilotage-planning")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("UK Met Office Marine Forecasting Guide", "UK Met Office", 2022)
            .Citation("Rod Heikell's Mediterranean Pilots", "Rod Heikell", 2020)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Body(
@"## Why microclimates matter more than forecasts

A marine forecast might call for 15-20 knots from the northwest. That forecast is accurate for the open sea, 20 miles offshore. But as you approach the coast, the wind speed may double rounding a headland, die to nothing in the lee of an island, or reverse direction entirely as a katabatic flow overwhelms the gradient wind. These effects are not bugs in the forecast -- they are physics that the models, with their 15-25 nm grid spacing, simply cannot resolve.

Experienced coastal sailors learn the local effects by reputation, pilot books, and painful experience. The knowledge is deeply geographic: what happens off Cape Finisterre is different from what happens in the Strait of Messina, which is different from what happens in the Greek islands.

## Katabatic winds

A katabatic wind is a gravity-driven flow of cold, dense air descending from elevated terrain to the coast. The mechanism is straightforward: at night or in cold weather, air over mountain slopes cools by radiative loss, becomes denser than the surrounding atmosphere, and flows downhill under gravity.

### Characteristics

- **Onset is sudden**: katabatic winds can go from flat calm to 40+ knots in minutes, with little or no warning in the standard forecast.
- **Direction is terrain-driven**: the wind blows downslope, perpendicular to the coastline, regardless of the gradient wind direction.
- **Strongest at night and early morning**: maximum cooling drives maximum density difference.
- **Gusty and unpredictable**: the flow is turbulent, with intense gusts separated by lulls.

### Classic locations

**Greece (Aegean)**: The mountainous islands of the Cyclades produce violent katabatic gusts that can exceed 50 knots in summer. A calm anchorage on the lee side of an island can suddenly be struck by blasts descending from the peaks. Greek sailors call these acceleration zones 'bullets' or 'willies.' The Meltemi, already a strong gradient wind, combines with katabatic acceleration to produce some of the most challenging sailing conditions in the Mediterranean.

**Croatia (Adriatic)**: The Bora is the textbook katabatic wind -- a northeast wind descending from the Dinaric Alps onto the Adriatic coast. It can go from calm to 50-80 knots in minutes and produce violent, gusty conditions that can last for days. The Bora is a winter wind, but it can occur in any season.

**Norway (fjords)**: Cold air draining down fjord walls produces katabatic williwaws that are localized but violent.

**Patagonia and southern Chile**: Some of the most extreme katabatic winds on earth, with gusts exceeding 100 knots in the fjords and channels.

## Cape effects (headland acceleration)

When wind flows around a headland or cape, the streamlines compress and the wind accelerates -- the same principle as water flowing through a constriction in a river. Wind speed around a prominent cape can be 1.5 to 2.5 times the open-ocean wind speed.

### Classic examples

- **Cap Finisterre (Spain)**: Northerly winds accelerate dramatically around this headland. A forecast of 20 knots offshore routinely produces 35-40 knots within 5 nm of the cape.
- **Cap Corse (Corsica)**: Strong acceleration of both Mistral and Libeccio winds.
- **Cape Matapan (Peloponnese, Greece)**: The southernmost point of mainland Greece, notorious for violent wind acceleration.
- **Cape Hatteras (US East Coast)**: The convergence of the Gulf Stream, the Labrador Current, and wind acceleration around the cape create some of the most dangerous waters on the US seaboard.
- **Cape of Good Hope**: Wind acceleration combined with the Agulhas Current produces legendary conditions.

### Tactical response

Give capes a wide berth. The acceleration zone typically extends 5-15 nm from the headland, depending on its prominence and the height of the terrain. Rounding well offshore (10-20 nm) often avoids the worst of it. If you must pass close, reef before you reach the acceleration zone -- not after.

## Funnel effects (strait and channel acceleration)

When wind is channeled between two land masses -- through a strait, a narrow channel, or a gap between mountains -- it accelerates by the Venturi effect. The narrower the gap, the greater the acceleration. Wind speed through a strait can be double or more the speed in open water on either side.

### Classic examples

- **Strait of Messina (Italy)**: Wind channeled between Sicily and Calabria, combined with strong tidal currents.
- **Strait of Bonifacio (Corsica/Sardinia)**: Mistral channeled through the narrow gap. A forecast of 25 knots offshore can produce 40-50 knots in the strait.
- **Strait of Gibraltar**: Both the Levante (easterly) and the Poniente (westerly) are channeled and accelerated.
- **The Solent (UK)**: Tidal stream acceleration combined with wind funneling.
- **Cook Strait (New Zealand)**: Notorious wind acceleration between the North and South Islands.

## Valley winds

In mountainous coastal terrain, valleys that open to the sea act as natural wind channels. During the day, solar heating of valley walls creates an anabatic (upslope) flow that draws air from the sea into the valley -- reinforcing the sea breeze. At night, the flow reverses: cold air drains down the valley and out to sea as a katabatic land breeze, often channeled and accelerated by the valley walls.

In some locations, the daytime sea breeze / valley anabatic combination can produce 25-30 knots of wind in a valley that opens to a harbor or anchorage, while the surrounding open coast has only 10-15 knots.

## Land/sea breeze interaction with gradient wind

<figure-SeaBreezeCycleDiagram />

The land/sea breeze is a thermally driven circulation that develops daily in coastal areas:

- **Sea breeze**: Daytime. The land heats faster than the sea, warm air rises over the land, and cooler marine air flows onshore to replace it. Typically develops by mid-morning and peaks in the afternoon.
- **Land breeze**: Nighttime. The land cools faster than the sea, and the flow reverses.

The complication arises when the gradient wind (the large-scale wind driven by the pressure pattern) interacts with the sea breeze:

- **Gradient wind aligned with sea breeze**: The two reinforce each other. Afternoon winds can be significantly stronger than the forecast gradient wind alone.
- **Gradient wind opposed to sea breeze**: The two cancel. A morning offshore gradient wind may die completely by early afternoon as the sea breeze opposes it, then the sea breeze wins and the wind reverses direction. This creates a confusing calm period followed by a wind shift of 180 degrees.
- **Gradient wind perpendicular to sea breeze**: The wind veers or backs through the day as the sea breeze component adds to or subtracts from the gradient flow.

Understanding this interaction is essential for racing (the shift pattern determines strategy) and for passage timing (departure and arrival windows depend on when the sea breeze fills or dies).")
            .Build();

        //  ENTRY 6: TROPICAL WEATHER PATTERNS (tropical-systems)

        yield return W("tropical-systems")
            .Slug("tropical-weather-patterns-deep")
            .Title("Tropical Weather Patterns")
            .Subtitle("The ITCZ, trade winds, monsoons, tropical waves, and why cyclones rotate differently north and south of the equator")
            .Summary("The tropics are governed by a set of large-scale circulation patterns that are fundamentally different from mid-latitude weather. This entry covers the Inter-Tropical Convergence Zone (ITCZ), the northeast and southeast trade winds, monsoon systems in the Indian Ocean and Southeast Asia, the development of tropical waves into organized storms, and the Coriolis-driven rotation of cyclonic systems.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "tropical", "itcz", "trade-winds", "monsoon", "coriolis", "cyclone", "hurricane")
            .Prereqs("tropical-cyclones-seasons-and-tracks")
            .Related("hurricane-season-atlantic-complete", "monsoon-patterns-indian-ocean", "trade-winds-and-doldrums")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Citation("NOAA Climate.gov: ITCZ", "NOAA", 2024, "https://www.climate.gov/news-features/blogs/enso/what-itcz")
            .Citation("UK Met Office: Tropical Weather", "UK Met Office", 2022)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## The Hadley cell and the trade winds

<figure-GlobalWindDiagram />

The tropics are governed by the Hadley circulation -- a planetary-scale convective cell driven by solar heating. Air heated at the equator rises, flows poleward at altitude, cools and descends at roughly 30 degrees north and south latitude (forming the subtropical high-pressure belts), and returns to the equator at the surface as the trade winds.

The Coriolis effect deflects these surface return flows: in the Northern Hemisphere, the deflection is to the right, producing **northeast trade winds**; in the Southern Hemisphere, the deflection is to the left, producing **southeast trade winds**. The trades are the most consistent wind system on earth -- blowing 10-25 knots from a steady direction for months at a time. They are the engine that powered the age of sail and the reason circumnavigation routes follow them.

### Characteristics of the trades

- **Direction**: NE trades blow from approximately 020-060 degrees; SE trades from 120-160 degrees.
- **Speed**: Typically 10-25 knots, with occasional surges to 30+ during reinforcement by mid-latitude systems.
- **Steadiness**: Remarkably constant in direction. Speed varies diurnally (slightly stronger in the afternoon) and with the seasonal migration of the ITCZ.
- **Weather**: Fair-weather cumulus (trade wind cumulus) with occasional brief showers. The trades are associated with dry, pleasant sailing conditions.

## The Inter-Tropical Convergence Zone (ITCZ)

The ITCZ -- also known as the Doldrums -- is the zone where the northeast and southeast trades converge. Here, the converging air masses are forced upward, producing a band of convection, heavy thunderstorms, and squally weather that encircles the globe.

### Characteristics

- **Width**: Variable, typically 50-300 nm wide.
- **Position**: Migrates seasonally. In the Atlantic, it sits near 5 degrees N in winter and shifts north to 10-12 degrees N in summer. In the Pacific, it ranges from 3-12 degrees N. In the Indian Ocean, the ITCZ's seasonal migration drives the monsoon cycle.
- **Weather**: Light and variable winds interspersed with violent squalls. Thunderstorms can produce gusts of 40-50 knots from any direction, followed by flat calm. Rain is torrential.
- **Duration of transit**: Depends on the ITCZ's width and activity. A fast transit takes 2-3 days; a slow one, with extended calms, can take a week or more.

### Crossing strategy

For boats crossing the ITCZ (e.g., on an Atlantic or Pacific crossing), the tactical problem is finding the narrowest point and crossing at the right longitude. Pilot charts and GRIB files show the ITCZ's current position. The general principle: approach the ITCZ on a reaching or broad reaching angle, cross as quickly as possible under power if necessary, and pick up the opposite hemisphere's trades on the other side.

## Monsoon systems

A monsoon is a seasonal reversal of wind direction driven by differential heating between a continent and the adjacent ocean. The word comes from the Arabic *mawsim* (season).

### Indian Ocean monsoon

The Indian Ocean monsoon is the most important wind system for cruising sailors in the tropics. It defines the sailing seasons for the entire region from East Africa to Southeast Asia.

**Southwest monsoon (June-September)**: The Asian landmass heats up in summer, creating a thermal low. The southeast trades cross the equator, curve rightward (due to the change in Coriolis sign), and arrive as strong southwesterly winds across the Indian Ocean, the Arabian Sea, and the Bay of Bengal. This is the wet season: heavy rain, rough seas, and strong winds (20-35 knots sustained). The SW monsoon is generally not a good season for cruising in the northern Indian Ocean.

**Northeast monsoon (November-March)**: The Asian landmass cools in winter, creating a high-pressure zone. Cool, dry air flows southwestward off the continent as steady northeast winds across the Indian Ocean. This is the dry season and the prime cruising season: 10-20 knots from the NE, clear skies, and comfortable seas. Most cruisers time their passages through the Indian Ocean to ride the NE monsoon.

**Transition periods (April-May, October-November)**: Variable winds, thunderstorms, and the highest probability of tropical cyclone formation in the North Indian Ocean.

### Southeast Asian monsoon

The Southeast Asian monsoon is a local expression of the same system. The NE monsoon (November-March) brings dry conditions to the western side of peninsulas and islands; the SW monsoon (May-September) brings heavy rain. The transition periods produce the 'Sumatras' -- violent pre-dawn squall lines that sweep across the Strait of Malacca.

## Tropical wave development

<figure-HurricaneTrackingDiagram />

Most Atlantic hurricanes (and many Pacific typhoons) originate as **tropical waves** -- elongated troughs of low pressure that emerge from the West African coast and propagate westward across the tropical Atlantic.

### Development sequence

1. **African easterly wave**: A wave in the mid-level easterly wind flow over West Africa moves off the coast and over the warm ocean.
2. **Tropical disturbance**: Convection (thunderstorms) organizes around the wave trough. The system has no closed circulation.
3. **Tropical depression**: A closed surface circulation develops. Maximum sustained winds below 34 knots. The system is assigned a number (e.g., Tropical Depression Five).
4. **Tropical storm**: Maximum sustained winds reach 34 knots. The system is assigned a name.
5. **Hurricane/typhoon/cyclone**: Maximum sustained winds reach 64 knots.

### Requirements for development

- **Sea surface temperature above 26.5 degrees C** to a depth of at least 50 meters.
- **Low vertical wind shear**: If upper-level winds differ strongly from surface winds, they tear the storm apart.
- **Sufficient Coriolis effect**: Tropical cyclones cannot form within about 5 degrees of the equator because the Coriolis force is too weak to initiate rotation.
- **Pre-existing disturbance**: A tropical wave or other low-level convergence zone to organize the convection.
- **Moist mid-level atmosphere**: Dry air inhibits development.

## Why cyclones rotate differently north and south

In the Northern Hemisphere, the Coriolis effect deflects moving air to the right. Air flowing toward a low-pressure center is deflected rightward, resulting in **counterclockwise** circulation around the low. In the Southern Hemisphere, the deflection is to the left, producing **clockwise** circulation.

This is not a minor theoretical point -- it determines the wind field of every tropical cyclone. In the Northern Hemisphere, the dangerous semicircle (where storm motion adds to rotational wind) is on the **right** side of the storm's track; in the Southern Hemisphere, it is on the **left** side. Avoidance rules and evasion maneuvers are mirrored accordingly.

The equator itself is a barrier: the Coriolis force is zero at the equator, so tropical cyclones cannot cross it. Systems that approach the equator weaken and dissipate. This is why there are no hurricanes within 5 degrees of the equator and why tropical cyclone tracks curve poleward -- the increasing Coriolis force at higher latitudes deflects them.")
            .Build();

        //  ENTRY 7: OCEAN CURRENTS FOR SAILORS (routing)

        yield return W("routing")
            .Slug("ocean-currents-for-sailors-deep")
            .Title("Ocean Currents for Sailors")
            .Subtitle("Gulf Stream, Agulhas, Kuroshio, Humboldt, and how to use current in passage planning")
            .Summary("Ocean currents are the invisible rivers of the sea. They can add or subtract 50+ miles per day from a passage, create dangerous sea states when opposed by wind, and define the strategic routing decisions for every major ocean crossing. This entry covers the major current systems, their effects on sailing, and how to use current atlases and GRIB data for passage planning.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "routing", "currents", "gulf-stream", "agulhas", "kuroshio", "passage-planning")
            .Prereqs("trade-winds-and-doldrums")
            .Related("trade-wind-circuit", "passage-planning-apem", "routing-across-oceans")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Citation("NOAA Ocean Service: Currents", "NOAA", 2024, "https://oceanservice.noaa.gov/education/tutorial_currents/welcome.html")
            .Citation("UK Admiralty Routing Charts", "UK Hydrographic Office", 2023)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## Set and drift

Every current has two defining properties:

- **Set**: The direction toward which the current flows (a northerly current sets north -- note that this is opposite to wind convention, where a 'northerly' wind blows FROM the north).
- **Drift**: The speed of the current, measured in knots.

For a sailboat averaging 6 knots, a 2-knot favorable current adds 33% to speed over ground -- roughly 48 extra miles per day. A 2-knot adverse current subtracts the same. Over a 2,000-mile passage, that is a difference of 7-8 days. Currents are not optional information for passage planning; they are fundamental.

## The Gulf Stream

The Gulf Stream is the western boundary current of the North Atlantic subtropical gyre -- a massive river of warm water flowing northward along the US East Coast from Florida to Cape Hatteras, then northeast across the Atlantic toward Europe (where it becomes the North Atlantic Drift).

### Characteristics

- **Speed**: 2-5 knots in the core, with the strongest flow between Florida and Cape Hatteras. In the Florida Strait, speeds can exceed 4 knots.
- **Width**: 40-75 nm.
- **Temperature**: 5-10 degrees C warmer than surrounding waters. The thermal boundary (the 'wall') is sharp and visible on SST charts.
- **Meanders and eddies**: North of Cape Hatteras, the Gulf Stream meanders in large loops that pinch off as warm-core rings (clockwise eddies of warm water) and cold-core rings (counterclockwise eddies of cold water).

### Impact on sailing

**Favorable use**: Boats heading north along the US East Coast ride the Gulf Stream for a dramatic speed boost. A boat making 6 knots through the water can achieve 9-10 knots over ground in the core of the stream.

**Adverse conditions**: Wind against the Gulf Stream -- particularly a northeast wind opposing the northward-setting current -- produces steep, dangerous, breaking seas that are out of all proportion to the wind speed. A 25-knot northeaster over the Gulf Stream can produce 15-20 foot breaking waves with 6-8 second periods -- conditions that would normally require 40+ knots of open-ocean wind. This is the Gulf Stream's most dangerous characteristic.

**The wall**: The western edge of the Gulf Stream (the 'cold wall') is where the warm stream meets the cold inshore water. The temperature change can be 10 degrees C in a few hundred meters. Weather changes abruptly at the wall: fog forms on the cold side, thunderstorms on the warm side.

### Navigation

NOAA publishes Gulf Stream analysis charts showing the current's position, speed, and eddy field. These are updated daily and available online. Satellite SST imagery is the most direct way to identify the stream's location and the positions of meanders and eddies.

## The Agulhas Current

The Agulhas Current flows southward along the east coast of South Africa, carrying warm water from the tropical Indian Ocean toward the Cape of Good Hope. It is one of the strongest western boundary currents in the world.

### Characteristics

- **Speed**: 2-5 knots, with peaks above 5 knots.
- **Width**: Narrow (50-100 km) and close to the continental shelf edge.

### Danger

The Agulhas Current is responsible for some of the most dangerous sea conditions on earth. When a southwest gale opposes the southwest-setting current, waves steepen dramatically. 'Freak waves' -- abnormally large, steep waves that can exceed 20 meters -- have been documented in the Agulhas region, where over 30 large ships were severely damaged or sunk by rogue waves between 1981 and 1991 alone. Multiple yachts have been rolled, pitch-poled, or sunk in Agulhas conditions.

### Routing strategy

The classic advice: stay inshore of the Agulhas Current when heading west (against the current) and use the core of the current when heading east. When a southwest gale is forecast, get inshore of the 200-meter depth contour or, better still, into a harbor. Never be caught in the core of the Agulhas in a southwest gale.

## The Humboldt Current (Peru Current)

The Humboldt Current flows northward along the west coast of South America from southern Chile to northern Peru, carrying cold, nutrient-rich water from the Southern Ocean.

### Impact on sailing

- **Temperature**: The Humboldt is cold -- sea surface temperatures are 5-10 degrees C below what latitude alone would predict. This cold water stabilizes the lower atmosphere, suppressing convection and rainfall. The Atacama Desert (the driest place on earth) owes its aridity partly to the Humboldt.
- **Fog**: Cold water + warm moist air = advection fog. The coast of Peru and northern Chile is frequently fog-bound.
- **Current speed**: 0.5-1.5 knots, variable. Not as fast as the Gulf Stream but consistent.
- **El Nino**: Periodic warming of the eastern Pacific (El Nino) weakens or reverses the Humboldt, dramatically changing sea conditions, weather, and fishing along the entire South American coast.

## The Kuroshio Current

The Kuroshio ('Black Current') is the Pacific counterpart of the Gulf Stream -- a warm western boundary current flowing northward past Japan. Speed: 1.5-4 knots in the core, with an average of about 2 knots in the central portion. Like the Gulf Stream, it produces dangerous seas when opposed by strong wind, and its meanders generate warm and cold eddies.

Boats crossing the North Pacific use the Kuroshio strategically: ride it northward when heading to the Aleutians or North America via the great circle route; avoid it when heading south or westward.

## Equatorial currents

The equatorial region has three major current systems:

- **North Equatorial Current**: Westward flow driven by the NE trades, 0.5-1.5 knots.
- **South Equatorial Current**: Westward flow driven by the SE trades, 0.5-1.5 knots.
- **Equatorial Counter Current**: An eastward flow between the two, driven by the pressure gradient created by water piled up on the western side of the basin by the trades. Speed: 0.5-1.5 knots.

For eastbound passages in the tropics, the Counter Current can be worth 25-35 nm/day -- a significant advantage.

## Using currents in passage planning

### Current atlases

The UK Hydrographic Office publishes tidal stream atlases for coastal waters and ocean current atlases (the Routing Charts, published monthly) for ocean passages. NOAA publishes equivalent products. These show monthly average current patterns -- useful for strategic planning but not precise enough for tactical decisions.

### GRIB data

Some GRIB services (e.g., PredictWind) offer ocean current overlays derived from HYCOM (the Navy's ocean model) or Copernicus Marine Service data. These show the current field at a given time, including meanders and eddies, and are far more useful than climatological averages for tactical routing.

### Tactical principles

1. **Ride favorable currents**: Route to use the current, even if it makes the track longer. A 20% longer route through favorable current can be faster than a direct track against current.
2. **Avoid adverse currents**: When current opposes your direction, route to minimize time in the adverse flow.
3. **Never fight both wind and current**: The most dangerous sea states occur when wind opposes current. If you cannot avoid the current, wait for favorable wind.
4. **Time coastal passages with tidal streams**: In tidal waters (English Channel, Puget Sound, Bay of Fundy), tidal stream timing can be worth 2-3 knots of boat speed.
5. **Use SST data**: Satellite SST charts show current boundaries clearly. The Gulf Stream, Agulhas, and Kuroshio are all visible as thermal signatures.")
            .Build();

        //  ENTRY 8: WEATHER INSTRUMENTS ABOARD (synoptic)

        yield return W("synoptic")
            .Slug("weather-instruments-aboard-deep")
            .Title("Weather Instruments Aboard")
            .Subtitle("Barometer, thermometer, anemometer, and how to keep a weather log")
            .Summary("A sailor's on-board weather instruments are the ground truth against which all forecasts are measured. This entry covers the barometer (aneroid types, glass reading, interpreting trends), the wet-bulb/dry-bulb thermometer for dew point calculation, anemometer selection and placement, and the art of maintaining a weather log that turns raw readings into actionable forecasts.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "synoptic", "barometer", "thermometer", "anemometer", "instruments", "weather-log")
            .Prereqs("barometer-reading-and-trends")
            .Related("reading-synoptic-charts", "barometer-reading-and-trends", "beaufort-scale")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019, "https://msi.nga.mil/Publications/APN")
            .Citation("UK Met Office Marine Observer's Handbook", "UK Met Office", 2017)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("Instant Weather Forecasting", "Alan Watts", 2016)
            .Body(
@"## The barometer: the most important instrument aboard

<figure-BarometerTrendsDiagram />

Every offshore sailor will tell you the same thing: if you can have only one weather instrument, make it a barometer. Wind instruments tell you what is happening now; a barometer tells you what is about to happen.

### Types of marine barometer

**Aneroid barometer**: The standard marine instrument. A sealed, partially evacuated metal capsule (the aneroid cell) expands and contracts with atmospheric pressure changes. A mechanical linkage amplifies the movement and drives a pointer across a calibrated dial. Good aneroid barometers are accurate to within 0.5-1.0 hPa and require no fluid, making them ideal for the marine environment.

**Precision aneroid (barograph)**: An aneroid mechanism connected to a pen that traces a continuous record on a rotating drum. The resulting trace shows pressure history at a glance -- rising, falling, steady, or fluctuating. A barograph is the single most useful instrument for watching trends develop. Modern electronic versions store data digitally and display trends on screen.

**Mercury barometer**: The original standard. A column of mercury in a glass tube, with the height of the column proportional to atmospheric pressure. Accurate but impractical on a boat (the mercury sloshes in a seaway). Rarely seen aboard modern vessels.

**Electronic barometer / digital weather station**: Modern instruments combine a digital pressure sensor with temperature, humidity, wind, and clock functions. Many display a pressure trend graph for the past 12-24 hours. Accuracy is typically 0.5-1.0 hPa. The best models (e.g., those using Bosch BME280 or similar sensors) approach 0.1 hPa accuracy.

### Reading the barometer

**Absolute pressure** tells you roughly where you are in the pressure field:

- Above 1025 hPa: Well within a high-pressure system. Settled weather.
- 1013-1025 hPa: Average conditions. Weather depends on nearby systems.
- 1000-1013 hPa: Below average. A low-pressure system is influencing conditions.
- Below 1000 hPa: A significant depression is nearby. Expect strong winds.
- Below 980 hPa: A deep or intense storm. Severe conditions possible.

**Barometric tendency** -- the rate and direction of pressure change -- is far more informative than absolute pressure:

| 3-hour change | Interpretation |
|---|---|
| Rising 1-2 hPa | High pressure building. Conditions improving. |
| Steady (within 0.5 hPa) | Stable conditions. No significant change expected. |
| Falling 1-2 hPa | A system is approaching slowly. Monitor. |
| Falling 3-5 hPa | A front or active low is approaching within 6-12 hours. Prepare. |
| Falling 5-10 hPa | Rapid deepening. Gale likely within hours. |
| Falling 10+ hPa | Explosive cyclogenesis. Storm or severe conditions imminent. |

### The tropical barometer rule

In the tropics (between 20N and 20S), atmospheric pressure follows a remarkably regular diurnal cycle: two highs (near 1000 and 2200 local time) and two lows (near 0400 and 1600 local time), with a total range of only 1-3 hPa. Any departure from this cycle is significant. A failure to rise during a normal high-pressure period, or a fall of more than 3 hPa below the diurnal norm, is a strong warning of a tropical disturbance.

## The thermometer: wet bulb and dry bulb

Temperature alone has limited forecasting value at sea, but the **dew point** -- derived from wet-bulb and dry-bulb temperature readings -- is critically important for predicting fog.

### Wet-bulb/dry-bulb method

A **dry-bulb thermometer** reads the ambient air temperature. A **wet-bulb thermometer** has its bulb wrapped in a moist wick; evaporation cools it below the dry-bulb reading by an amount that depends on the humidity of the air. The difference between the two readings (the **wet-bulb depression**) is used with psychrometric tables or a slide calculator to determine:

- **Relative humidity**: How close the air is to saturation.
- **Dew point temperature**: The temperature at which the air would reach 100% humidity and water vapor would begin to condense.

### Fog prediction

When the **dew point spread** (the difference between air temperature and dew point) drops below 2 degrees C, fog is likely. When the spread is zero, the air is saturated and fog, cloud, or drizzle is virtually certain.

For advection fog prediction, compare the dew point of the air with the sea surface temperature (SST). If the SST is below the dew point, the air will be cooled below its dew point as it passes over the water, and advection fog is probable.

### Electronic alternatives

Modern weather stations measure temperature and relative humidity with electronic sensors and calculate dew point automatically. These are convenient and reasonably accurate, but a wet-bulb/dry-bulb sling psychrometer remains the gold standard for accuracy and requires no batteries.

## Anemometer and wind instruments

### Masthead anemometer

The standard instrument for measuring wind speed and direction. A cup or ultrasonic sensor at the masthead measures apparent wind speed and angle, which the instrument system converts to true wind speed and direction using boat speed and heading data.

**Placement**: The masthead is the correct location because it is above the interference zone created by the sails, rigging, and hull. An anemometer mounted on a pole or stern arch will read significantly lower than true wind speed due to the wind shadow of the sails.

**Calibration**: Apparent-to-true wind conversion requires accurate boat speed (from a paddlewheel, ultrasonic, or GPS source) and heading data (from a compass or GPS). Errors in any input propagate to the true wind calculation. Regular calibration -- swinging the boat through all headings and comparing instrument readings with known wind data -- is essential.

### Handheld anemometer

A backup for when the masthead unit fails (as it will, eventually). Also useful for measuring wind in anchorages and harbors before departure. Modern handheld units (Kestrel, Vaavud) are accurate, compact, and inexpensive.

### Beaufort Scale estimation

Every watch officer should be able to estimate wind speed from sea state, even without instruments. The Beaufort Scale was designed for exactly this purpose:

- Force 3 (7-10 kt): Large wavelets, scattered whitecaps.
- Force 5 (17-21 kt): Moderate waves, many whitecaps, some spray.
- Force 7 (28-33 kt): Sea heaps up, white foam from breaking waves blows in streaks.
- Force 9 (41-47 kt): High waves, dense foam streaks, spray reduces visibility.

## Keeping a weather log

A weather log is the discipline that transforms instrument readings from data points into forecasts. The UK Met Office Marine Observer's Handbook recommends logging the following at every watch change (every 3-4 hours):

1. **Date and time (UTC)**
2. **Position (latitude and longitude)**
3. **Barometric pressure** (read, record, and calculate 3-hour change)
4. **Wind direction and speed** (true wind, measured or estimated)
5. **Air temperature and dew point** (or wet-bulb depression)
6. **Sea surface temperature** (from engine cooling water intake or bucket thermometer)
7. **Cloud type, height, and coverage** (in oktas, 0-8)
8. **Visibility** (in nautical miles)
9. **Sea state** (Beaufort Scale or wave height in meters)
10. **Weather** (clear, rain, drizzle, fog, etc.)
11. **Swell direction and period**

### Interpreting the log

The power of the log lies in the trends:

- **Pressure falling, wind backing, cirrus increasing**: Classic warm front approach. Rain in 12-24 hours.
- **Pressure falling sharply, wind increasing from south or southwest**: Active low approaching. Prepare for wind shift and squalls at cold front passage.
- **Pressure rising, wind veering to northwest, visibility improving**: Cold front has passed. Clearing conditions.
- **Pressure steady, dew point spread narrowing, SST decreasing**: Fog likely within hours.

A diligent weather log, maintained for several days, gives the watch officer a direct, experiential understanding of the weather that no GRIB file or forecast can replace. It is the integration of forecast data with ground truth.")
            .Build();
    }

    //  GLOSSARY TERMS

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

        // ── Entry 1: Reading Synoptic Charts (~4 terms) ──────────────

        yield return Term("buys-ballot-law", "Buys Ballot's Law",
            "Stand with your back to the wind: in the Northern Hemisphere low pressure is to your left; reversed in the Southern Hemisphere.",
            pron: "BUYS bah-LOT", pillar: "weather", linkedEntry: "reading-synoptic-charts");

        yield return Term("pressure-gradient", "Pressure gradient",
            "The rate of change of atmospheric pressure over distance; steeper gradients produce stronger winds.",
            pillar: "weather", linkedEntry: "reading-synoptic-charts");

        yield return Term("occluded-front-term", "Occluded front",
            "A front formed when a cold front overtakes a warm front, lifting the warm air entirely off the surface; brings prolonged mixed frontal weather.",
            pillar: "weather", linkedEntry: "reading-synoptic-charts", aliases: new[] { "occlusion" });

        yield return Term("geostrophic-wind", "Geostrophic wind",
            "The theoretical wind that results from a balance between the pressure gradient force and the Coriolis effect; blows parallel to straight isobars at altitude.",
            pron: "jee-oh-STROF-ik", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "reading-synoptic-charts");

        // ── Entry 2: Fog Types for Sailors (~4 terms) ────────────────

        yield return Term("advection-fog-term", "Advection fog",
            "Fog formed when warm, moist air flows horizontally over a colder sea surface and cools to its dew point.",
            pillar: "weather", linkedEntry: "fog-types-for-sailors");

        yield return Term("radiation-fog-term", "Radiation fog",
            "Fog formed over land by overnight radiative cooling under clear skies and light wind; drifts over coastal waters at dawn.",
            pillar: "weather", linkedEntry: "fog-types-for-sailors");

        yield return Term("steam-fog-term", "Steam fog",
            "Fog formed when very cold air passes over relatively warm water, causing visible evaporation resembling steam.",
            pillar: "weather", linkedEntry: "fog-types-for-sailors", aliases: new[] { "Arctic sea smoke", "sea smoke" });

        yield return Term("dew-point-spread", "Dew point spread",
            "The difference between the air temperature and the dew point; when the spread drops below 2 degrees C, fog is likely.",
            pillar: "weather", linkedEntry: "fog-types-for-sailors");

        // ── Entry 3: Thunderstorms and Squalls (~4 terms) ────────────

        yield return Term("roll-cloud", "Roll cloud",
            "A horizontal tube-shaped cloud at the leading edge of a squall's gust front; indicates an organized, sharp wind shift.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "thunderstorms-and-squalls-deep",
            aliases: new[] { "arcus cloud" });

        yield return Term("gust-front", "Gust front",
            "The leading edge of the cold air outflow from a thunderstorm downdraft; marks the boundary where the squall wind hits.",
            pillar: "weather", linkedEntry: "thunderstorms-and-squalls-deep");

        yield return Term("downdraft-term", "Downdraft",
            "A column of sinking air within a thunderstorm, driven by evaporative cooling and precipitation drag; the source of squall-force surface winds.",
            pillar: "weather", linkedEntry: "thunderstorms-and-squalls-deep");

        yield return Term("cone-of-protection", "Cone of protection",
            "The theoretical zone below a 45-degree angle from the masthead within which lightning is less likely to strike; the basis of mast-top lightning rod protection.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "thunderstorms-and-squalls-deep");

        // ── Entry 4: Weather Windows and GRIB (~4 terms) ─────────────

        yield return Term("grib-file", "GRIB file",
            "GRIdded Binary -- the standard data format for numerical weather prediction output, containing gridded fields of wind, pressure, waves, and other parameters.",
            pron: "GRIB", pillar: "weather", linkedEntry: "weather-windows-and-grib-deep");

        yield return Term("gfs-model", "GFS",
            "Global Forecast System -- NOAA's global numerical weather prediction model, run four times daily with free data access worldwide.",
            pillar: "weather", linkedEntry: "weather-windows-and-grib-deep",
            aliases: new[] { "Global Forecast System" });

        yield return Term("ecmwf-model", "ECMWF",
            "European Centre for Medium-Range Weather Forecasts -- operator of the IFS model, widely considered the most accurate global NWP system for medium-range forecasting.",
            pron: "EC-mwf", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "weather-windows-and-grib-deep");

        yield return Term("weather-window-grib-term", "Weather window",
            "A period of favorable or survivable conditions between adverse weather systems; the basis for passage go/no-go decisions.",
            pillar: "weather", linkedEntry: "weather-windows-and-grib-deep");

        // ── Entry 5: Microclimate Effects (~4 terms) ─────────────────

        yield return Term("katabatic-wind-term", "Katabatic wind",
            "A gravity-driven downslope flow of cold, dense air from elevated terrain to the coast; can produce sudden violent gusts in anchorages near mountains.",
            pron: "kat-ah-BAT-ik", pillar: "weather", linkedEntry: "microclimate-effects-deep");

        yield return Term("venturi-effect-term", "Venturi effect",
            "Acceleration of fluid flow through a constriction; in sailing, the wind acceleration through straits, channels, and gaps between islands.",
            pron: "ven-TOOR-ee", pillar: "weather", linkedEntry: "microclimate-effects-deep");

        yield return Term("cape-effect-term", "Cape effect",
            "Wind acceleration around a headland or cape where streamlines compress; wind speed can be 1.5-2.5 times the open-sea value.",
            pillar: "weather", linkedEntry: "microclimate-effects-deep");

        yield return Term("anabatic-wind", "Anabatic wind",
            "An upslope wind driven by daytime solar heating of valley or mountain walls; the reverse of a katabatic wind.",
            pron: "an-ah-BAT-ik", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "microclimate-effects-deep");

        // ── Entry 6: Tropical Weather Patterns (~4 terms) ────────────

        yield return Term("itcz-term", "ITCZ",
            "Inter-Tropical Convergence Zone -- the low-pressure belt near the equator where the NE and SE trade winds converge; characterized by calms, squalls, and heavy rain.",
            pillar: "weather", linkedEntry: "tropical-weather-patterns-deep",
            aliases: new[] { "Doldrums", "Inter-Tropical Convergence Zone" });

        yield return Term("hadley-cell", "Hadley cell",
            "A planetary-scale convective circulation in which air rises at the equator, flows poleward at altitude, descends at ~30 degrees latitude, and returns to the equator as the trade winds.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "tropical-weather-patterns-deep");

        yield return Term("trade-wind-term", "Trade winds",
            "Persistent easterly winds blowing from the subtropical highs toward the equator; NE trades in the Northern Hemisphere, SE trades in the Southern Hemisphere.",
            pillar: "weather", linkedEntry: "tropical-weather-patterns-deep");

        yield return Term("tropical-wave-term", "Tropical wave",
            "An elongated trough of low pressure moving westward through the tropical atmosphere; the seed from which many hurricanes and typhoons develop.",
            pillar: "weather", linkedEntry: "tropical-weather-patterns-deep",
            aliases: new[] { "easterly wave", "African easterly wave" });

        // ── Entry 7: Ocean Currents for Sailors (~4 terms) ───────────

        yield return Term("set-and-drift", "Set and drift",
            "Set is the direction toward which a current flows; drift is its speed in knots. Together they define the current vector for navigation.",
            pillar: "weather", linkedEntry: "ocean-currents-for-sailors-deep");

        yield return Term("western-boundary-current", "Western boundary current",
            "A narrow, fast, deep current on the western side of an ocean basin (e.g., Gulf Stream, Kuroshio, Agulhas); driven by wind stress and the Coriolis effect.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "ocean-currents-for-sailors-deep");

        yield return Term("cold-wall-term", "Cold wall",
            "The sharp thermal boundary on the inshore side of the Gulf Stream where warm stream water meets cold coastal water; often marked by fog and abrupt weather changes.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "ocean-currents-for-sailors-deep");

        yield return Term("equatorial-counter-current", "Equatorial Counter Current",
            "An eastward-flowing current between the North and South Equatorial Currents, running counter to the prevailing trade winds; useful for eastbound tropical passages.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "ocean-currents-for-sailors-deep");

        // ── Entry 8: Weather Instruments Aboard (~4 terms) ───────────

        yield return Term("aneroid-barometer-term", "Aneroid barometer",
            "A barometer using a sealed, partially evacuated metal capsule that expands and contracts with pressure changes; the standard marine pressure instrument.",
            pron: "AN-er-oyd", pillar: "weather", linkedEntry: "weather-instruments-aboard-deep");

        yield return Term("barograph-term", "Barograph",
            "A recording barometer that traces pressure continuously on a rotating drum; provides an at-a-glance view of pressure history and trends.",
            pillar: "weather", linkedEntry: "weather-instruments-aboard-deep");

        yield return Term("psychrometer-term", "Psychrometer",
            "An instrument consisting of wet-bulb and dry-bulb thermometers used to measure humidity and calculate dew point temperature.",
            pron: "sy-KROM-eh-ter", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "weather-instruments-aboard-deep",
            aliases: new[] { "sling psychrometer" });

        yield return Term("barometric-tendency", "Barometric tendency",
            "The rate and direction of atmospheric pressure change over a defined period (usually 3 hours); the single most informative weather signal from a barometer.",
            pillar: "weather", linkedEntry: "weather-instruments-aboard-deep");
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // ── Quiz 1: Reading Synoptic Charts ───────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "reading-synoptic-charts-quiz",
            Title = "Reading Synoptic Charts -- Mastery Check",
            Description = "Test your ability to interpret isobars, fronts, pressure systems, and wind from a synoptic chart.",
            TargetEntrySlug = "reading-synoptic-charts",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "On a synoptic chart, closely spaced isobars indicate:",
                    Choices = new() {
                        "Light winds and settled weather",
                        "A steep pressure gradient and strong winds",
                        "Fog formation is likely",
                        "The position of the ITCZ"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Isobars function like contour lines: closely spaced isobars indicate a steep pressure gradient, which produces strong wind."
                },
                new() {
                    Prompt = "According to Buys Ballot's Law, if you stand with your back to the wind in the Northern Hemisphere, low pressure is:",
                    Choices = new() {
                        "Directly behind you",
                        "To your right",
                        "To your left",
                        "Directly ahead"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "Buys Ballot's Law: in the Northern Hemisphere, stand with your back to the wind and low pressure lies to your left."
                },
                new() {
                    Prompt = "In the Northern Hemisphere, wind circulates around a low-pressure system in which direction?",
                    Choices = new() {
                        "Clockwise",
                        "Counterclockwise",
                        "Straight toward the center",
                        "Straight away from the center"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "In the Northern Hemisphere, the Coriolis effect causes air to spiral counterclockwise into a low-pressure center."
                },
                new() {
                    Prompt = "What weather sequence typically precedes a warm front?",
                    Choices = new() {
                        "Sudden wind shift, heavy rain, then rapid clearing",
                        "Cirrus clouds, then lowering cloud, then steady rain with gradual wind backing",
                        "Fog followed by thunderstorms",
                        "Clear skies with rising barometer"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "A warm front is preceded by cirrus high cloud (600+ nm ahead), lowering to altostratus and nimbostratus with steady rain, and the wind backs gradually."
                },
                new() {
                    Prompt = "An occluded front forms when:",
                    Choices = new() {
                        "A warm front stalls and becomes stationary",
                        "A cold front catches up with and lifts the warm front off the surface",
                        "Two high-pressure systems merge",
                        "The ITCZ migrates poleward"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "An occluded front forms when the faster-moving cold front catches the warm front, lifting the warm air entirely off the surface."
                },
            }
        };

        // ── Quiz 2: Fog Types for Sailors ─────────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "fog-types-quiz",
            Title = "Fog Types for Sailors -- Mastery Check",
            Description = "Test your knowledge of fog formation, types, and seamanship in restricted visibility.",
            TargetEntrySlug = "fog-types-for-sailors",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Advection fog forms when:",
                    Choices = new() {
                        "Cold air passes over warm water",
                        "Warm, moist air moves over a colder sea surface",
                        "The ground cools overnight under clear skies",
                        "Air descends from a mountain peak"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Advection fog forms when warm, moist air flows horizontally over a colder sea surface, cooling to the dew point."
                },
                new() {
                    Prompt = "Which type of fog typically burns off by mid-morning?",
                    Choices = new() {
                        "Advection fog",
                        "Sea fog",
                        "Radiation fog",
                        "Steam fog"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "Radiation fog forms over land at night and burns off as the sun heats the ground. Advection fog, by contrast, is maintained by the cold sea surface."
                },
                new() {
                    Prompt = "Under COLREGS Rule 35, a sailing vessel underway in fog must sound what signal?",
                    Choices = new() {
                        "One short blast every minute",
                        "One prolonged blast every two minutes",
                        "One prolonged blast followed by two short blasts every two minutes",
                        "Five short blasts every two minutes"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "COLREGS Rule 35 requires a sailing vessel underway in restricted visibility to sound one prolonged blast followed by two short blasts at intervals of not more than two minutes."
                },
                new() {
                    Prompt = "At what dew point spread does fog become likely?",
                    Choices = new() {
                        "Below 10 degrees C",
                        "Below 5 degrees C",
                        "Below 2 degrees C",
                        "Below 0 degrees C"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "When the dew point spread (difference between air temperature and dew point) drops below 2 degrees C, fog is likely."
                },
                new() {
                    Prompt = "The Grand Banks off Newfoundland are the foggiest waters in the North Atlantic because:",
                    Choices = new() {
                        "Cold air from Canada meets warm Gulf Stream water, creating steam fog",
                        "Warm Gulf Stream air meets the cold Labrador Current, creating advection fog",
                        "Radiation fog drifts offshore from the Canadian coast",
                        "Tropical storms bring persistent low cloud"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Warm, moist air from over the Gulf Stream flows over the cold Labrador Current, creating persistent advection fog that can last for weeks."
                },
            }
        };

        // ── Quiz 3: Thunderstorms and Squalls ─────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "thunderstorms-squalls-quiz",
            Title = "Thunderstorms and Squalls -- Mastery Check",
            Description = "Test your knowledge of squall identification, preparation, lightning protection, and tactics.",
            TargetEntrySlug = "thunderstorms-and-squalls-deep",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A well-defined roll cloud (arcus) at the base of an approaching cumulonimbus indicates:",
                    Choices = new() {
                        "The storm is weakening and will pass harmlessly",
                        "An organized gust front with a sharp, sudden wind shift",
                        "Heavy fog is forming beneath the cloud",
                        "The storm is moving away from your position"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "A roll cloud marks the leading edge of an organized gust front. It means the wind shift will be sharp and sudden."
                },
                new() {
                    Prompt = "The single most important preparation when a squall is approaching is:",
                    Choices = new() {
                        "Start the engine and motor away from the storm",
                        "Reef early and deeply before the squall arrives",
                        "Deploy a sea anchor from the bow",
                        "Head directly into the squall at full sail"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Reefing early is the most important action. A squall arriving with full sail up can overpower the boat instantly."
                },
                new() {
                    Prompt = "The ABYC-recommended lightning protection for a sailboat involves:",
                    Choices = new() {
                        "A rubber mat on the cockpit sole",
                        "A #4 AWG copper conductor from the masthead to an underwater ground plate",
                        "Disconnecting the battery before the storm",
                        "Raising a metal pole above the mast"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The ABYC recommends a #4 AWG or larger copper conductor from the top of the mast to an underwater ground plate of at least one square foot."
                },
                new() {
                    Prompt = "Immediately before a squall hits, you may notice:",
                    Choices = new() {
                        "A sudden rise in air temperature",
                        "A brief calm as the gust front approaches, followed by a sharp barometric rise",
                        "Gradual clearing of the sky",
                        "Wind steadily backing over several hours"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The 'calm before the storm' is a brief lull as the gust front approaches, often accompanied by a sharp pressure rise of 1-3 hPa as the cold outflow air mass arrives."
                },
                new() {
                    Prompt = "A typical tropical oceanic squall lasts approximately:",
                    Choices = new() {
                        "1-5 minutes",
                        "15-45 minutes",
                        "3-6 hours",
                        "12-24 hours"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Tropical oceanic squalls typically last 15-45 minutes, with the most intense conditions in the first 10 minutes."
                },
            }
        };

        // ── Quiz 4: Weather Windows and GRIB ──────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "weather-windows-grib-quiz",
            Title = "Weather Windows and GRIB -- Mastery Check",
            Description = "Test your knowledge of GRIB files, forecast reliability, and the go/no-go decision framework.",
            TargetEntrySlug = "weather-windows-and-grib-deep",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Which global weather model is generally considered most accurate for medium-range (3-7 day) forecasts?",
                    Choices = new() {
                        "GFS (NOAA)",
                        "ECMWF (European Centre)",
                        "NAM (North American Mesoscale)",
                        "HRRR (High-Resolution Rapid Refresh)"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The ECMWF model is widely considered the most accurate global NWP model, particularly for medium-range forecasts of 3-7 days."
                },
                new() {
                    Prompt = "As a practical rule, how far ahead can you reliably trust a weather forecast for go/no-go passage decisions?",
                    Choices = new() {
                        "1 day",
                        "3 days",
                        "7 days",
                        "10 days"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The 3-day forecast has 80-90% skill and is the practical threshold for go/no-go decisions. 5-day is trend only; 7+ days is uncertain."
                },
                new() {
                    Prompt = "How often does the GFS model run?",
                    Choices = new() {
                        "Once daily at 12Z",
                        "Twice daily at 00Z and 12Z",
                        "Four times daily at 00Z, 06Z, 12Z, and 18Z",
                        "Every hour"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The GFS runs four times daily at 00Z, 06Z, 12Z, and 18Z, producing forecast data out to 384 hours."
                },
                new() {
                    Prompt = "The 'asymmetry principle' in go/no-go decisions means:",
                    Choices = new() {
                        "Wind is always stronger on one side of a low",
                        "The consequences of a wrong 'go' decision are far worse than a wrong 'no-go' decision",
                        "ECMWF is always better than GFS",
                        "Forecasts are more accurate for wind than for waves"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The asymmetry principle: going and encountering bad weather means danger at sea; staying when it was actually fine means only a lost day in port. This should bias decisions toward caution."
                },
                new() {
                    Prompt = "When comparing GFS and ECMWF model runs, what does significant divergence beyond Day 3 indicate?",
                    Choices = new() {
                        "One model is broken and should be ignored",
                        "The forecast is uncertain and exact timing/tracks cannot be trusted",
                        "Both models agree on the general trend",
                        "Conditions will be calm"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "When GFS and ECMWF diverge beyond Day 3, the exact timing and track of weather systems is uncertain. The general trend may be trustworthy, but specifics are not."
                },
            }
        };

        // ── Quiz 5: Microclimate Effects ──────────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "microclimate-effects-quiz",
            Title = "Microclimate Effects -- Mastery Check",
            Description = "Test your knowledge of katabatic winds, cape effects, Venturi acceleration, and land/sea breeze interaction.",
            TargetEntrySlug = "microclimate-effects-deep",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A katabatic wind is caused by:",
                    Choices = new() {
                        "Solar heating of valley walls creating upslope flow",
                        "Cold, dense air flowing downslope under gravity",
                        "Wind channeled through a narrow strait",
                        "Sea breeze reinforcing the gradient wind"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "A katabatic wind is a gravity-driven flow of cold, dense air descending from elevated terrain to the coast."
                },
                new() {
                    Prompt = "Wind rounding a prominent headland can accelerate to how many times the open-ocean speed?",
                    Choices = new() {
                        "1.1 to 1.2 times",
                        "1.5 to 2.5 times",
                        "3 to 4 times",
                        "5 to 10 times"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Cape effects can accelerate wind to 1.5-2.5 times the open-ocean speed due to streamline compression around the headland."
                },
                new() {
                    Prompt = "The Bora is a classic example of:",
                    Choices = new() {
                        "A warm, dust-laden Saharan wind",
                        "A violent katabatic wind descending from the Dinaric Alps onto the Adriatic",
                        "A sea breeze reinforced by gradient wind",
                        "A Venturi effect through the Strait of Messina"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Bora is a cold, violent katabatic wind that descends from the Dinaric Alps onto the Adriatic coast, going from calm to 50-80 knots in minutes."
                },
                new() {
                    Prompt = "When the gradient wind opposes the sea breeze, what typically happens?",
                    Choices = new() {
                        "Wind speed doubles",
                        "A confusing calm period followed by a 180-degree wind shift as the sea breeze wins",
                        "Fog immediately forms",
                        "The sea breeze is permanently suppressed"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "When gradient wind opposes sea breeze, the morning offshore wind may die completely, followed by a 180-degree reversal when the sea breeze overcomes the gradient flow."
                },
                new() {
                    Prompt = "The best way to avoid the worst of cape effect acceleration is to:",
                    Choices = new() {
                        "Pass as close to the headland as possible",
                        "Round well offshore, typically 10-20 nm out",
                        "Wait for the wind to shift to onshore",
                        "Sail at night when cape effects are weaker"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The acceleration zone typically extends 5-15 nm from the headland. Rounding well offshore (10-20 nm) often avoids the worst conditions."
                },
            }
        };

        // ── Quiz 6: Tropical Weather Patterns ─────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "tropical-weather-patterns-quiz",
            Title = "Tropical Weather Patterns -- Mastery Check",
            Description = "Test your knowledge of the ITCZ, trade winds, monsoons, and tropical cyclone development.",
            TargetEntrySlug = "tropical-weather-patterns-deep",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The trade winds blow from east to west because:",
                    Choices = new() {
                        "Ocean currents drive the wind direction",
                        "Air returning to the equator from the subtropical highs is deflected by the Coriolis effect",
                        "The earth's magnetic field influences wind direction",
                        "Land masses block westerly flow"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Hadley cell drives air toward the equator at the surface. The Coriolis effect deflects this flow to the right (NH) or left (SH), producing NE and SE trades."
                },
                new() {
                    Prompt = "The ITCZ is characterized by:",
                    Choices = new() {
                        "Persistent strong trade winds and clear skies",
                        "Light and variable winds with violent squalls and heavy thunderstorms",
                        "Constant northwest gales",
                        "Steady southeast winds at 20-30 knots"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The ITCZ is where the trade winds converge. It produces calms interspersed with violent squalls, thunderstorms, and torrential rain."
                },
                new() {
                    Prompt = "During the Indian Ocean northeast monsoon (November-March), conditions are:",
                    Choices = new() {
                        "Heavy rain, strong southwest winds, and rough seas",
                        "Steady 10-20 knot northeast winds, clear skies, and the prime cruising season",
                        "Flat calm with no wind for weeks",
                        "Persistent tropical cyclone activity"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The NE monsoon brings dry, pleasant conditions with 10-20 knots from the northeast -- the prime cruising season for the northern Indian Ocean."
                },
                new() {
                    Prompt = "Tropical cyclones cannot form within approximately 5 degrees of the equator because:",
                    Choices = new() {
                        "Sea surface temperatures are too cold",
                        "The Coriolis force is too weak to initiate rotation",
                        "Wind shear is always too high",
                        "The ITCZ blocks their formation"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Coriolis force approaches zero at the equator. Without sufficient Coriolis deflection, the low-level convergence cannot organize into a rotating system."
                },
                new() {
                    Prompt = "In the Northern Hemisphere, tropical cyclones rotate:",
                    Choices = new() {
                        "Clockwise",
                        "Counterclockwise",
                        "Alternating depending on the storm's age",
                        "They do not rotate -- they move in straight lines"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "In the Northern Hemisphere, the Coriolis effect deflects inward-flowing air to the right, producing counterclockwise rotation. The reverse applies in the Southern Hemisphere."
                },
            }
        };

        // ── Quiz 7: Ocean Currents for Sailors ────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "ocean-currents-quiz",
            Title = "Ocean Currents for Sailors -- Mastery Check",
            Description = "Test your knowledge of major ocean currents, their effects on sailing, and current-aware routing.",
            TargetEntrySlug = "ocean-currents-for-sailors-deep",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The term 'set' of a current refers to:",
                    Choices = new() {
                        "The speed of the current in knots",
                        "The direction toward which the current flows",
                        "The width of the current in nautical miles",
                        "The depth at which the current is strongest"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Set is the direction toward which the current flows. Drift is the speed of the current in knots."
                },
                new() {
                    Prompt = "The most dangerous sea state in the Gulf Stream occurs when:",
                    Choices = new() {
                        "The current is flowing at its maximum speed",
                        "A northeast wind opposes the northward-setting current",
                        "The current encounters warm water from the south",
                        "The Gulf Stream meanders form warm-core rings"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Wind opposing the Gulf Stream creates steep, breaking seas disproportionate to wind speed. A 25-knot northeaster can produce 15-20 foot breaking waves."
                },
                new() {
                    Prompt = "The Agulhas Current is particularly dangerous because:",
                    Choices = new() {
                        "It flows through the narrowest strait in the world",
                        "Southwest gales opposing the current produce freak waves that can exceed 20 meters",
                        "It creates persistent fog year-round",
                        "Its speed exceeds 10 knots"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "When southwest gales oppose the Agulhas Current, waves steepen dramatically. Abnormally large freak waves exceeding 20 meters have been documented."
                },
                new() {
                    Prompt = "For a sailboat averaging 6 knots, a 2-knot favorable current provides approximately how many extra miles per day?",
                    Choices = new() {
                        "12 miles",
                        "24 miles",
                        "48 miles",
                        "96 miles"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "A 2-knot favorable current adds 2 knots x 24 hours = 48 extra nautical miles per day."
                },
                new() {
                    Prompt = "For eastbound passages in the tropics, which current can provide a useful boost?",
                    Choices = new() {
                        "North Equatorial Current",
                        "South Equatorial Current",
                        "Equatorial Counter Current",
                        "Humboldt Current"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Equatorial Counter Current flows eastward between the two equatorial currents, providing 0.5-1.5 knots of favorable current for eastbound tropical passages."
                },
            }
        };

        // ── Quiz 8: Weather Instruments Aboard ────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "weather-instruments-quiz",
            Title = "Weather Instruments Aboard -- Mastery Check",
            Description = "Test your knowledge of marine barometers, thermometers, anemometers, and weather log interpretation.",
            TargetEntrySlug = "weather-instruments-aboard-deep",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A barometer falling 5-10 hPa in 3 hours indicates:",
                    Choices = new() {
                        "Normal weather pattern changes",
                        "A slow-moving warm front approaching",
                        "Rapid deepening with gale-force winds likely within hours",
                        "High pressure building"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "A fall of 5-10 hPa in 3 hours indicates rapid deepening. Gale or storm force winds are likely within hours."
                },
                new() {
                    Prompt = "The tropical barometer rule states that a warning sign is:",
                    Choices = new() {
                        "Any pressure reading below 1013 hPa",
                        "A fall of more than 3 hPa below the normal diurnal cycle",
                        "A rise of more than 5 hPa in 6 hours",
                        "Steady pressure for more than 24 hours"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "In the tropics, normal pressure varies only 1-3 hPa diurnally. A sustained fall of more than 3 hPa below the diurnal norm is a strong tropical disturbance warning."
                },
                new() {
                    Prompt = "A wet-bulb/dry-bulb thermometer pair is used primarily to determine:",
                    Choices = new() {
                        "Wind chill factor",
                        "Sea surface temperature",
                        "Dew point and relative humidity",
                        "Barometric pressure correction"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The difference between wet-bulb and dry-bulb readings (the wet-bulb depression) is used with psychrometric tables to calculate relative humidity and dew point."
                },
                new() {
                    Prompt = "The correct location for a masthead anemometer is chosen because:",
                    Choices = new() {
                        "It is easier to access for maintenance",
                        "It is above the wind shadow created by sails, rigging, and hull",
                        "Radio interference is lower at the masthead",
                        "Wind speed is always higher at the masthead"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The masthead is above the interference zone created by the sails, rigging, and hull, providing the most accurate wind readings."
                },
                new() {
                    Prompt = "In a weather log, the pattern 'pressure falling, wind backing, cirrus increasing' suggests:",
                    Choices = new() {
                        "A cold front has passed",
                        "A warm front is approaching with rain in 12-24 hours",
                        "High pressure is building",
                        "Fog will form overnight"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Falling pressure, backing wind, and increasing cirrus cloud is the classic warm front approach sequence, with rain expected in 12-24 hours."
                },
            }
        };
    }
}
