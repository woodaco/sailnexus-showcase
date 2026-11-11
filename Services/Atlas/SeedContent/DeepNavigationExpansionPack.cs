using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep navigation expansion covering chart datum, radar, AIS, electronic
/// charts, pilotage planning, passage planning (APEM), restricted visibility
/// navigation, and GPS limitations with backup methods. Eight deeply
/// researched entries with ~30 glossary terms and 8 quizzes, all scoped
/// to the "navigation" pillar.
///
/// Pillar coverage:
///   navigation (charts-and-piloting) — 4 entries
///   navigation (electronics)         — 4 entries
///
/// Total: 8 entries + ~30 glossary terms + 8 quizzes.
///
/// All content verified against Bowditch (The American Practical Navigator),
/// Chapman's Piloting and Seamanship, RYA training publications, COLREGS,
/// IMO resolutions, IHO standards, and USCG Navigation Center publications.
/// </summary>
public class DeepNavigationExpansionPack : IAtlasContentPack
{
    public string PackId => "81-deep-navigation-expansion";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "navigation", topic);

        //  1. CHART DATUM AND TIDAL HEIGHTS

        yield return E("charts-and-piloting")
            .Slug("chart-datum-and-tidal-heights")
            .Title("Chart Datum and Tidal Heights")
            .Subtitle("Understanding LAT, tidal levels, the Rule of Twelfths, and how charted depths relate to actual water depth")
            .Summary("Chart datum is the reference plane from which all depths on a nautical chart are measured. In most modern charts this is Lowest Astronomical Tide (LAT). Understanding how tidal heights, charted depths, and drying heights combine to give you actual water depth beneath your keel is essential for safe pilotage in tidal waters.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "charts-and-piloting", "tides", "chart-datum", "LAT", "rule-of-twelfths", "depth")
            .Prereqs("reading-a-chart", "tides-and-currents")
            .Related("pilotage-planning", "passage-planning-apem", "navigation-restricted-visibility", "tides-and-currents", "reading-a-chart")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Citation("Reeds Nautical Almanac", "Bloomsbury Publishing", 2024)
            .Citation("Admiralty Tide Tables", "UK Hydrographic Office", 2024)
            .Body(
@"## What is chart datum?

<figure-TidalHeightDiagram />

Every depth printed on a nautical chart is measured downward from a reference plane called **chart datum**. This plane is chosen so that the actual water level is almost always above it -- meaning charted depths are almost always pessimistic. You will nearly always have more water than the chart shows.

The international standard, adopted by the IHO (International Hydrographic Organization) and used on virtually all modern charts, is **Lowest Astronomical Tide (LAT)** -- the lowest tide level that can be predicted under average meteorological conditions. LAT does not account for storm surges or extreme barometric lows, so on rare occasions the actual water level can fall below chart datum, producing a negative tide height.

In the United States, NOAA charts historically used **Mean Lower Low Water (MLLW)** as chart datum. MLLW is the average of the lower of the two daily low tides over a 19-year tidal epoch (the National Tidal Datum Epoch). MLLW is slightly higher than LAT, so US charts are marginally less conservative than those using LAT. The difference is typically 0.1 to 0.3 meters.

## The tidal height stack

To calculate the actual depth of water at any point and time, you combine three quantities:

**Actual depth = Charted depth + Height of tide**

Or, if the chart shows a drying height (a feature that is above water at low tide, shown with an underline on the chart):

**Actual depth = Height of tide - Drying height**

The **height of tide** is the vertical distance from chart datum to the current water surface, as predicted in the tide tables or observed on a tide gauge. At high water springs, the height of tide is at its maximum. At LAT, the height of tide is zero by definition.

## Standard tidal levels

Navigators work with a hierarchy of tidal levels, all measured above chart datum:

| Abbreviation | Level | Meaning |
|---|---|---|
| LAT | Lowest Astronomical Tide | Chart datum on most modern charts |
| MLWS | Mean Low Water Springs | Average height of spring low tides |
| MLWN | Mean Low Water Neaps | Average height of neap low tides |
| MSL | Mean Sea Level | Average water level over all tidal states |
| MHWN | Mean High Water Neaps | Average height of neap high tides |
| MHWS | Mean High Water Springs | Average height of spring high tides |
| HAT | Highest Astronomical Tide | Highest predicted tide level |

Charted heights of structures above water -- bridge clearances, light elevations, cliff heights -- are measured from MHWS (or MHW in some jurisdictions). This means bridge clearances are pessimistic in the same way as depths: at any state of tide lower than MHWS, you have more clearance than shown.

## Using tide tables

Tide tables give predicted times and heights of high and low water for standard ports, plus differences for secondary ports. To find the height of tide at an intermediate time, you can use one of several methods:

### The Rule of Twelfths

The Rule of Twelfths approximates a sinusoidal tidal curve by dividing the tidal range into twelfths and the tidal period (typically about 6 hours 12 minutes for a semi-diurnal tide) into six equal intervals:

| Hour | Rise/fall this hour | Cumulative |
|---|---|---|
| 1st hour | 1/12 of range | 1/12 |
| 2nd hour | 2/12 of range | 3/12 |
| 3rd hour | 3/12 of range | 6/12 |
| 4th hour | 3/12 of range | 9/12 |
| 5th hour | 2/12 of range | 11/12 |
| 6th hour | 1/12 of range | 12/12 |

The tide rises or falls most rapidly during the 3rd and 4th hours (the middle of the cycle) and most slowly at the beginning and end (near high and low water). This is why anchored boats barely swing for an hour either side of slack, then move rapidly mid-tide.

**Worked example:** Low water is 0.8m at 0600, high water is 4.4m at 1212. The range is 3.6m. By the Rule of Twelfths, after 2 hours (0800) the tide has risen 3/12 of the range = 0.9m. Height of tide at 0800 = 0.8 + 0.9 = 1.7m.

### Admiralty tidal curves

For more precise work, the Admiralty Tide Tables provide tidal curve diagrams for standard ports. These handle the asymmetry between flood and ebb duration (the tide often rises faster than it falls, or vice versa) that the Rule of Twelfths ignores.

## Practical depth calculations

Suppose you need to enter a harbor where the chart shows a least depth of 1.2m over a bar. Your boat draws 1.8m and you want a safety margin of 0.5m beneath the keel. You need at least 1.8 + 0.5 = 2.3m of actual water. The charted depth is 1.2m, so you need a height of tide of at least 2.3 - 1.2 = 1.1m. Consulting the tide tables, you determine that the height of tide exceeds 1.1m from 0730 to 1645. That is your tidal window.

## Drying heights

Features that uncover at low water -- sandbanks, rocks, wrecks -- are shown on charts with their drying height, which is the height above chart datum. On BA (British Admiralty) charts, drying heights are underlined. On NOAA charts, they are shown in parentheses or with an asterisk.

If a rock has a drying height of 0.6m, it means the top of the rock is 0.6m above LAT. When the height of tide is 0.6m or less, the rock is exposed or awash. When the height of tide is 2.0m, the depth over the rock is 2.0 - 0.6 = 1.4m.

## Barometric and wind effects

Tide tables predict astronomical tides only. Actual water levels are affected by atmospheric pressure and sustained wind:

- **Barometric pressure:** a 1 hPa drop in pressure raises the water level by approximately 1 cm (the inverse barometer effect). A deep low of 980 hPa versus a standard 1013 hPa can add roughly 0.33m to the tide.
- **Wind setup:** sustained onshore wind piles water against the coast, raising levels; offshore wind lowers them. In shallow, funnel-shaped estuaries, wind setup can exceed 1m during gales.
- **Storm surge:** the combination of low pressure and onshore wind during storms can raise levels dramatically -- the 1953 North Sea floods saw surges exceeding 3m in places.

These effects mean that charted depths and tide table predictions are guidelines, not guarantees. In heavy weather, always add a generous safety margin.

## Under-keel clearance

The minimum acceptable under-keel clearance (UKC) depends on the seabed, the sea state, and the consequences of grounding. In calm conditions over a soft mud bottom, 0.3m may be acceptable. In an ocean swell over a rocky bottom, 2.0m or more is prudent. The boat does not sit flat in a seaway -- she pitches, rolls, and squats (sinks deeper at speed), all of which reduce effective UKC.

Squat is particularly important in shallow, confined channels. At hull speed in a narrow channel, a displacement cruiser can squat 0.2 to 0.5m below its static waterline. Commercial vessels in dredged channels can squat over 1.0m, which is why port authorities publish specific UKC requirements.")
            .Build();

        //  2. RADAR NAVIGATION

        yield return E("electronics")
            .Slug("radar-navigation")
            .Title("Radar Navigation")
            .Subtitle("Interpreting radar returns, using range and bearing for fixes, MARPA target tracking, and radar in fog")
            .Summary("Marine radar is the primary tool for navigation and collision avoidance in restricted visibility. Understanding how to interpret returns, use range rings and electronic bearing lines for position fixing, and employ MARPA for target tracking transforms radar from a confusing screen of echoes into a reliable navigation system.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "electronics", "radar", "MARPA", "collision-avoidance", "fog", "position-fixing")
            .Prereqs("electronic-navigation-overview", "coastal-piloting-basics")
            .Related("ais-collision-avoidance", "navigation-restricted-visibility", "gps-limitations-backup-nav", "gps-ais-radar-ecdis-overview")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Citation("RYA Radar", "Royal Yachting Association", 2020)
            .Citation("Chapman Piloting and Seamanship", "Elbert S. Maloney / Jonathan Eaton", 2013)
            .Body(
@"## How marine radar works

<figure-RadarDisplayDiagram />

Marine radar transmits pulses of microwave energy from a rotating antenna and listens for echoes bouncing back from objects. The time delay between transmission and return gives the range; the antenna's pointing direction gives the bearing. The result is a plan-position-indicator (PPI) display -- a top-down view of the world with your vessel at the center and targets painted as bright spots around you.

Most recreational and small commercial vessels use X-band radar (9 GHz, 3 cm wavelength). X-band provides good target definition and narrow beam widths in a compact antenna. S-band radar (3 GHz, 10 cm wavelength), common on large commercial vessels, penetrates rain better but requires a much larger antenna.

## Display orientation

Radar displays can be oriented in three ways:

- **Head-up:** the top of the screen is always the vessel's heading. Simple and intuitive, but the picture rotates as the vessel turns, making it difficult to correlate with a chart.
- **North-up:** the top of the screen is always north. The picture is stable and correlates directly with a chart, but the vessel's heading line moves.
- **Course-up:** the top of the screen is the vessel's course. A compromise -- stable during straight-line sailing, resets when the course changes.

For coastal piloting and chart comparison, north-up is strongly preferred. For collision avoidance in open water, head-up or course-up can be easier to read.

## Range scales and range rings

The operator selects a range scale (e.g., 0.5, 1, 3, 6, 12, 24 nm) that determines how much of the surrounding area is visible. Range rings are concentric circles at fixed intervals within the selected scale. On a 6 nm scale with 4 range rings, each ring represents 1.5 nm.

Choosing the right scale is critical. Too large a scale compresses nearby targets into a cluttered mass at the center. Too small a scale misses distant targets. Good practice is to alternate between a short-range scale (1-3 nm) for piloting and a longer range (6-12 nm) for traffic awareness, switching regularly.

## Using radar for position fixing

Radar provides two types of position information:

### Range and bearing fix

Place the cursor or electronic bearing line (EBL) on a charted target -- a headland, a lighthouse, a conspicuous building -- and read the bearing and range. Plot the bearing as a line of position on the chart and swing a range arc. The intersection is your position. Two targets give two LOPs; three give a cocked hat.

**Radar ranges are more accurate than radar bearings.** The beam width of a typical small-boat antenna is 4-6 degrees, which means bearing accuracy is no better than plus or minus 2-3 degrees. But range accuracy is typically plus or minus 1-2% of the range scale, or better. For this reason, two-range fixes (plotting range arcs from two targets and using their intersection) are preferred over range-and-bearing fixes.

### Parallel indexing

Set an electronic range marker (ERM) or variable range marker (VRM) to the desired passing distance off a charted feature, then monitor the target echo as it tracks along the range ring. If the target moves inside the ring, you are closer than planned; if it moves outside, you are farther. This is an efficient way to monitor progress along a planned track without repeatedly plotting fixes.

## Interpreting radar returns

Not all objects give good radar echoes:

| Target | Typical detection range (X-band) | Notes |
|---|---|---|
| Large ship | 10-20 nm | Strong return from steel hull and superstructure |
| Coastline (cliffs) | 15-25 nm | Strong, but beach or low marsh may be invisible |
| Buoy with radar reflector | 3-5 nm | Small target; may be lost in sea clutter |
| Small fiberglass yacht | 2-4 nm | Weak return; radar reflector helps |
| Wooden fishing boat | 1-3 nm | Very poor return |
| Rain squall | 5-15 nm | Appears as a bright area; can obscure targets behind it |

**Radar shadows:** tall objects near the coast (hills, buildings, bridges) can shadow targets behind them. A harbor entrance behind a breakwater may not be visible on radar until you are close.

**False echoes:** side-lobe returns, indirect echoes bouncing off your own rigging, and multiple-bounce echoes from nearby large ships can produce ghost targets. These typically appear at incorrect bearings or ranges and move erratically.

## Clutter controls

Two critical controls manage interference:

- **Sea clutter (STC):** reduces returns from wave crests close to the vessel. Turn it up until the sea clutter ring around the center just disappears. Too much STC suppresses real targets near the boat -- dangerous.
- **Rain clutter (FTC):** differentiates solid targets from rain by comparing successive pulses. Helps see through precipitation, but degrades target definition if overused.

The key principle: **always start with clutter controls at minimum and increase only until the clutter is manageable.** Over-filtering hides real targets.

## MARPA and target tracking

Mini Automatic Radar Plotting Aid (MARPA) allows the operator to acquire a target and have the radar computer track it automatically, calculating:

- **CPA (Closest Point of Approach):** the minimum distance the target will pass if both vessels maintain course and speed.
- **TCPA (Time to CPA):** when the closest approach will occur.
- **Target course and speed:** derived from tracking the target's movement over successive sweeps.

MARPA typically needs 3-5 antenna rotations (1-3 minutes) to establish a stable track. The computed vectors are only as good as the input data -- if either vessel alters course or speed, the predictions change.

On recreational radar sets, MARPA can typically track 10-30 targets simultaneously. Acquire any target that poses a potential collision risk -- generally any target with a CPA below your comfort threshold (2 nm in open water, less in confined waters).

## Radar in fog

Radar becomes the primary navigation tool when visibility drops. Key practices:

1. **Reduce speed.** COLREGS Rule 6 requires safe speed, and in fog that means slow enough to stop within the visible distance. Radar does not change this -- you cannot assume every target will appear on radar.
2. **Use short range scales** for close-in piloting (0.5-3 nm), switching to longer ranges periodically to check for approaching traffic.
3. **Post a dedicated radar watch.** In fog, the radar display demands continuous attention. If shorthanded, use MARPA with alarms set for a CPA threshold.
4. **Cross-reference with AIS.** AIS provides vessel identity and intentions that radar cannot. Use both together -- AIS tells you what a target is; radar tells you where it actually is.
5. **Sound appropriate fog signals** per COLREGS Rule 35. A power-driven vessel underway sounds one prolonged blast every two minutes. A sailing vessel sounds one prolonged plus two short blasts every two minutes.
6. **Plot radar positions frequently.** In fog, a DR position can drift rapidly due to unseen current. Radar fixes every few minutes keep the plot honest.")
            .Build();

        //  3. AIS AND COLLISION AVOIDANCE

        yield return E("electronics")
            .Slug("ais-collision-avoidance")
            .Title("AIS and Collision Avoidance")
            .Subtitle("Class A and Class B transponders, MMSI, CPA/TCPA assessment, and the limitations every skipper must understand")
            .Summary("The Automatic Identification System (AIS) broadcasts vessel identity, position, course, and speed via VHF radio, enabling collision avoidance and traffic awareness. Understanding the difference between Class A and Class B transponders, how to interpret CPA and TCPA data, and the critical limitations of AIS is essential for safe navigation in busy waters.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Tags("navigation", "electronics", "AIS", "collision-avoidance", "CPA", "TCPA", "MMSI", "VHF")
            .Prereqs("electronic-navigation-overview", "colregs-give-way")
            .Related("radar-navigation", "navigation-restricted-visibility", "electronic-chart-systems", "colregs-rule-7-risk-of-collision", "gps-ais-radar-ecdis-overview")
            .Citation("IMO Resolution A.1106(29) — Revised Guidelines for AIS", "International Maritime Organization", 2015)
            .Citation("USCG Navigation Center — AIS Overview", "United States Coast Guard", null, "https://navcen.uscg.gov/ais-overview")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Body(
@"## What AIS does

<figure-AisDisplayDiagram />

The Automatic Identification System is a ship-to-ship and ship-to-shore reporting system that broadcasts vessel data on two dedicated VHF frequencies (161.975 MHz and 162.025 MHz). Each AIS-equipped vessel automatically transmits:

- **Static data** (every 6 minutes or on request): MMSI number, IMO number, vessel name, call sign, ship type, dimensions.
- **Dynamic data** (every 2-10 seconds for Class A; every 30 seconds to 3 minutes for Class B): position (from GPS), SOG, COG, heading, rate of turn, navigation status.
- **Voyage-related data** (every 6 minutes): destination, ETA, draught, cargo type.

AIS uses Self-Organizing Time Division Multiple Access (SOTDMA for Class A, CSTDMA for Class B) to share the VHF channel without a central controller. Each vessel claims time slots for its transmissions, avoiding collisions on the radio channel.

## Class A vs Class B

| Feature | Class A | Class B (CS) | Class B+ (SO) |
|---|---|---|---|
| Required on | SOLAS vessels (300+ GT international, 500+ GT domestic) | Voluntary; common on recreational vessels | Voluntary; higher spec |
| Transmit power | 12.5 W | 2 W | 5 W |
| Typical range | 20-40 nm (ship-to-ship) | 5-10 nm | 10-15 nm |
| Position update | Every 2-10 seconds (speed-dependent) | Every 30 seconds (at speed) to 3 minutes (at anchor) | Every 5-30 seconds |
| Transmits rate of turn | Yes | No | Yes |
| Transmits voyage data | Yes | No | Some models |
| Receives safety messages | Yes | Yes | Yes |

For recreational sailors, Class B is the standard choice. It is affordable, compact, and provides enough range and update rate for most situations. The key limitation is that Class B updates less frequently and at lower power, meaning a fast-moving commercial vessel might not see your Class B signal as early as you would like.

## MMSI registration

Every AIS transponder must be programmed with a **Maritime Mobile Service Identity (MMSI)** -- a unique nine-digit number assigned by your national authority (the FCC in the United States, Ofcom in the UK). The MMSI links to your vessel's name, call sign, and emergency contact information. It is also used by DSC (Digital Selective Calling) on VHF radios for distress alerts.

**Never operate an AIS transponder without a properly registered MMSI.** An unregistered or incorrectly programmed MMSI means search and rescue authorities cannot identify you in an emergency, and your AIS data is meaningless to other vessels.

## CPA and TCPA

The two most important numbers on any AIS display are:

- **CPA (Closest Point of Approach):** the minimum distance between your vessel and the target if both maintain current course and speed. A CPA of 0.0 nm means a collision.
- **TCPA (Time to CPA):** how long until the closest approach occurs. A negative TCPA means the vessel is moving away -- the closest point has already passed.

### Assessing risk

There is no universal safe CPA. Context matters:

| Situation | Minimum comfortable CPA |
|---|---|
| Open ocean, good visibility | 1-2 nm |
| Coastal waters, moderate traffic | 0.5-1 nm |
| Traffic separation scheme | 0.3-0.5 nm (unavoidable in lanes) |
| Narrow channel | As required by the channel |
| Restricted visibility (fog) | Double the clear-weather values |

When CPA is below your comfort threshold and TCPA is decreasing, **you need to act.** Apply the COLREGS: determine who is the give-way vessel and take early, substantial action that is visible to the other vessel on their radar and AIS.

## Using AIS for collision avoidance

AIS complements radar but does not replace it. Best practices:

1. **Set CPA alarms.** Most chartplotters and AIS displays allow you to set an alarm radius. Set it generously -- 1 nm in open water, 0.5 nm in coastal waters.

2. **Watch the vector lines.** AIS targets are displayed with a vector showing their predicted track. If a target's vector passes through or very close to your position, risk of collision exists.

3. **Check the heading-COG discrepancy.** A vessel's heading and COG may differ due to current or crab angle. The COG is what matters for collision assessment, but the heading tells you which way the bridge is looking.

4. **Call on VHF if in doubt.** AIS gives you the vessel's name and MMSI. You can call them on Channel 16 (or a working channel) and arrange a passing agreement. This is good seamanship but never a substitute for proper COLREGS action.

5. **Cross-reference with radar.** An AIS target should have a corresponding radar echo. If it does not, investigate -- the AIS position may be wrong (GPS offset, antenna position error), or the vessel may be obscured by rain or sea clutter on radar.

## Limitations of AIS

AIS is powerful but imperfect. These limitations can be safety-critical:

### Not all vessels carry AIS
Small fishing boats, kayaks, rowing boats, jet skis, and many recreational vessels under 20m have no AIS transponder. In coastal waters, the majority of vessels you encounter may be invisible on AIS.

### AIS can be turned off
While SOLAS vessels are required to keep AIS operational at all times (with limited exceptions for security), recreational and smaller commercial vessels may switch off their transponder. Some fishermen do so routinely to avoid revealing their fishing grounds.

### Position accuracy depends on GPS
AIS positions come from the vessel's GPS receiver. If the GPS has an offset (antenna position not correctly configured), the AIS position can be wrong by tens of meters -- enough to matter in close-quarters situations.

### Antenna position is not always center of vessel
The AIS antenna is typically on the mast or superstructure, but the position broadcast is the GPS antenna position. Large ships may have their GPS antenna 100m or more from the bow. The AIS message includes the vessel's dimensions and the antenna position offset, but not all displays render this correctly.

### VHF range limits
AIS is line-of-sight VHF. In hilly or mountainous coastal waters, terrain can block signals. Class B at 2W may not be received beyond 5-7 nm by a ship antenna at 20m height.

### Data quality varies
Voyage data (destination, ETA, draught) is manually entered and often wrong or outdated. Navigation status (underway, at anchor, moored) is also manually set and frequently incorrect. Never rely on these fields for safety decisions.

## AIS-SART and MOB beacons

AIS technology is also used in search-and-rescue transponders (AIS-SART) and man-overboard beacons. An AIS-SART transmits a distinctive circular pattern of 12 dots on AIS displays, alerting nearby vessels to a distress. Personal AIS MOB beacons transmit the wearer's position if they fall overboard. Both are valuable safety tools, but they depend on nearby vessels having AIS receivers.")
            .Build();

        //  4. ELECTRONIC CHART SYSTEMS

        yield return E("electronics")
            .Slug("electronic-chart-systems")
            .Title("Electronic Chart Systems")
            .Subtitle("ECS vs ECDIS, raster vs vector charts, chart data standards, and why paper backup still matters")
            .Summary("Electronic charts have transformed navigation, but the technology comes in different forms with different legal standing. Understanding the distinction between ECDIS and ECS, raster and vector chart formats, the S-57 and S-101 data standards, and the importance of keeping charts updated is essential for safe electronic navigation.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Tags("navigation", "electronics", "ECDIS", "ECS", "charts", "S-57", "S-101", "raster", "vector")
            .Prereqs("electronic-navigation-overview", "reading-a-chart")
            .Related("radar-navigation", "ais-collision-avoidance", "gps-limitations-backup-nav", "gps-ais-radar-ecdis-overview", "reading-a-chart", "waypoints-and-route-planning")
            .Citation("IHO S-57 — Transfer Standard for Digital Hydrographic Data", "International Hydrographic Organization", 2000)
            .Citation("IHO S-101 — Electronic Navigational Chart Product Specification", "International Hydrographic Organization", 2023)
            .Citation("IMO MSC.232(82) — Revised Performance Standards for ECDIS", "International Maritime Organization", 2006)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Body(
@"## Two classes of electronic chart display

There is a critical legal and technical distinction between the two types of electronic chart system:

### ECDIS (Electronic Chart Display and Information System)

ECDIS is a type-approved navigation system that meets IMO performance standards (MSC.232(82)). It uses official Electronic Navigational Charts (ENCs) in the IHO S-57 (or S-101) vector format, issued by national hydrographic offices. An ECDIS can legally replace paper charts on SOLAS vessels -- it is the legal equivalent of the official paper chart.

ECDIS is required on most commercial vessels under the SOLAS carriage requirements that were phased in between 2012 and 2018. Vessels must carry two independent ECDIS systems (primary and backup) or retain an approved portfolio of paper charts as backup.

### ECS (Electronic Chart System)

ECS is everything else -- chartplotters, tablet navigation apps, computer-based chart software used by recreational and smaller commercial vessels. An ECS is a navigation **aid**, not a legal substitute for paper charts. Even the best recreational chartplotter running official charts does not meet ECDIS standards because the hardware, software, and display have not been type-approved.

For recreational sailors, this distinction is largely academic -- you will use an ECS. But understanding it matters because it underscores a fundamental truth: **your chartplotter is an aid, not the primary navigation system.**

## Raster vs vector charts

Electronic charts come in two fundamentally different formats:

### Raster charts (RNC)

A raster chart is a digital photograph of a paper chart. Each pixel stores a color value -- the chart is a flat image. NOAA Raster Navigational Charts (RNCs) and BA raster charts are examples.

**Advantages:** looks exactly like the paper chart; easy to interpret; no ambiguity about symbology.

**Disadvantages:** fixed scale -- zooming in makes the image blurry and adds no detail; zooming out compresses details into illegibility. Cannot query individual features (you cannot tap a depth sounding and get metadata). Large file sizes.

### Vector charts (ENC)

A vector chart is a database of geographic objects -- each depth sounding, buoy, depth contour, and coastline segment is a discrete, queryable object with attributes. IHO S-57 and S-101 ENCs are vector charts.

**Advantages:** scale-independent -- you can zoom in and out and the chart redraws at appropriate detail. You can query objects (tap a buoy and see its light character, IALA region, and radar conspicuity). Safety features like automatic depth shading and route checking are possible because the system understands the data. Smaller file sizes.

**Disadvantages:** symbology varies between chart display systems (the same ENC can look different on different plotters). Unfamiliar symbology can be confusing to navigators trained on paper charts. Data completeness depends on the hydrographic office -- some areas have sparse vector coverage.

## IHO data standards

### S-57

S-57 is the international standard for encoding hydrographic data into vector ENCs. Adopted in 2000, it defines a comprehensive feature/attribute model: every charted object (buoy, light, depth area, cable, wreck, etc.) is encoded as a feature with standardized attributes. S-57 has been the backbone of ECDIS navigation for over two decades.

### S-101

S-101 is the next-generation ENC standard, part of the IHO S-100 framework. It provides richer data, better symbology, and support for supplementary data layers (bathymetric surfaces, water level data, marine protected areas). S-101 is being phased in gradually and will eventually replace S-57. The transition is expected to take many years, with dual-fuel systems supporting both formats during the changeover.

### Commercial chart data

Companies like C-MAP and Navionics compile chart data from multiple hydrographic offices and supplement it with user-submitted and survey data. These charts are widely used on recreational chartplotters and are generally reliable, but they are not official government charts. Errors and omissions can and do occur, particularly in less-surveyed areas.

## Chart corrections and updates

Paper charts are corrected through weekly Notices to Mariners. Electronic charts must also be updated:

- **ECDIS systems** receive official ENC updates (chart corrections) electronically, typically weekly. Failure to apply updates is a port state control deficiency.
- **Recreational chartplotters** receive updates through manufacturer-specific processes -- often quarterly or annually via download. Some support automatic updates over cellular or satellite connections.
- **The update gap matters.** A new wreck reported in a Notice to Mariners may be on the corrected official ENC within days but not appear on your recreational plotter for months. Checking Notices to Mariners for your cruising area remains good practice even with electronic charts.

## Chart accuracy and survey data

A digital chart is only as good as the survey data behind it. Many charted depths in remote areas are based on surveys conducted in the 19th century using lead lines. The ZOC (Zone of Confidence) indicators on modern ENCs tell you the quality of the survey data:

| ZOC | Survey quality | Position accuracy | Depth accuracy |
|---|---|---|---|
| A1 | Controlled, full seafloor | +/- 5m | 0.5m + 1% depth |
| A2 | Controlled, full seafloor | +/- 20m | 1.0m + 2% depth |
| B | Systematic survey | +/- 50m | 1.0m + 2% depth |
| C | Low-accuracy survey | +/- 500m | 2.0m + 5% depth |
| D | Poor or no survey | Worse than C | Worse than C |
| U | Unassessed | Unknown | Unknown |

In remote Pacific or Arctic waters, vast areas are ZOC C, D, or U. The charted depths in these areas may be wrong by meters or tens of meters. Coral heads, pinnacles, and uncharted rocks are real possibilities.

## Why paper backup matters

Electronic charts fail. Screens crack. Chartplotters overheat, lose power, or reboot at the worst possible moment. GPS can be jammed or spoofed. For these reasons, every prudent navigator carries paper charts for their cruising area, even if they navigate primarily by electronics.

A paper chart does not need batteries, does not reboot, is not affected by GPS failure, and works in direct sunlight. It also provides a large-area situational awareness that is difficult to achieve on a small screen. The ideal setup is electronic primary, paper backup, and a navigator who is competent with both.")
            .Build();

        //  5. PILOTAGE PLANNING

        yield return E("charts-and-piloting")
            .Slug("pilotage-planning")
            .Title("Pilotage Planning")
            .Subtitle("Transit marks, leading lines, clearing bearings, waypoint selection, and preparation before entering port")
            .Summary("Pilotage is the art of navigating in confined or coastal waters using visual references, depth, and local knowledge. A well-prepared pilotage plan -- drawn up before the approach -- uses transit marks, clearing bearings, and pre-plotted waypoints to guide the vessel safely through the most hazardous phase of any passage.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "charts-and-piloting", "pilotage", "transits", "leading-lines", "clearing-bearings", "port-approach")
            .Prereqs("reading-a-chart", "coastal-piloting-basics")
            .Related("passage-planning-apem", "chart-datum-and-tidal-heights", "navigation-restricted-visibility", "reading-a-chart")
            .Citation("Chapman Piloting and Seamanship", "Elbert S. Maloney / Jonathan Eaton", 2013)
            .Citation("RYA Day Skipper Shorebased Notes", "Royal Yachting Association", 2022)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Body(
@"## What pilotage is

<figure-ChartSymbolsReference />

Pilotage is navigation in waters where precision matters -- harbor approaches, narrow channels, river entrances, and any area where the margins between safe water and danger are small. Unlike ocean passage navigation where a position accurate to a mile is adequate, pilotage demands accuracy measured in boat lengths.

The defining characteristic of good pilotage is **preparation**. The plan is made on the chart before you reach the pilotage area. When you arrive, you execute the plan. If you are making navigation decisions on the fly in a narrow channel with rocks on both sides and a tidal stream pushing you sideways, you have already failed at pilotage -- not because you are a bad sailor, but because you did not do the work in advance.

## The pilotage plan

A proper pilotage plan, drawn up on the chart and transferred to a notebook or checklist, includes:

### 1. Course legs and distances

Draw your intended track on the chart as a series of straight-line legs between waypoints. For each leg, note:
- The compass course (corrected for variation and deviation)
- The distance
- The expected time on that leg at your planned speed
- Any tidal stream correction needed

### 2. Transit marks and leading lines

A **transit** (called a **range** in the US) is the alignment of two charted objects. When the two objects are in line, you are on a known line of position. Many harbor entrances have official leading lights or leading marks -- two structures, one behind the other, that when aligned define the safe channel centerline.

Transits are the most accurate visual position line available -- far more accurate than a compass bearing because the human eye can detect very small angular misalignments. Always look for transits during pilotage planning, whether official leading marks or natural features (a church spire behind a headland, a chimney over a pier end).

### 3. Clearing bearings

A **clearing bearing** is a pre-plotted compass bearing on a charted object that defines the boundary between safe and dangerous water. If the actual bearing to the object remains on the safe side of the clearing bearing, you are in safe water.

For example, if a rocky shoal extends south from a headland, you might note: ""Lighthouse bearing must remain greater than 045T to clear the shoal."" As long as the lighthouse bears more than 045, you are south of the danger. If it bears less than 045, you are too close.

Clearing bearings are drawn on the chart and highlighted. They are a one-glance safety check during the approach -- far easier to use under pressure than plotting a full fix.

### 4. Depth contours as safety limits

Identify a depth contour that defines the safe water boundary. If your vessel draws 2m and the shoal area is 1m, the 5m contour is a conservative safety boundary. Mark it clearly on the chart and monitor the depth sounder during the approach. If the depth drops toward your safety contour, you are drifting into danger.

### 5. Abort points and alternatives

For every pilotage plan, identify the point beyond which you are committed -- and what you will do if things go wrong before that point. If the visibility drops, or the tide is not what you expected, or you cannot identify the leading marks, the plan should include a safe course to deeper water or an alternative anchorage.

## Buoy-hopping vs compass courses

Two basic pilotage strategies:

### Buoy-hopping

Navigate from one buoy to the next, identifying each before leaving the last. Simple and effective in well-buoyed channels. The risk is misidentification -- especially at night, when buoys may be unlit, moved, or missing.

### Compass courses with position checks

Steer pre-plotted compass courses between waypoints, using transits, bearings, and depth to confirm position along each leg. More work to plan but far more reliable when buoys are sparse, moved, or hard to see.

The best pilotage plans use both: steer compass courses, but use buoys as confirmation marks along the way.

## Using GPS waypoints in pilotage

GPS waypoints are enormously useful for pilotage, but they carry risks:

- **Never place a waypoint directly on a buoy or mark.** Multiple vessels converging on the same GPS waypoint creates collision risk. Offset your waypoints to the safe side of the channel.
- **Remember datum differences.** Older charts may use a different horizontal datum than your GPS (typically WGS84). The offset can be tens of meters -- enough to matter in a narrow channel. Check the chart title block for datum information.
- **GPS gives position, not safety.** Your GPS shows where you are, not whether you are in safe water. The chart tells you that. Cross-reference GPS position with depth, visual marks, and radar.

## Preparing to enter

Before reaching the pilotage area:

1. **Brief the crew.** Everyone should know the plan, the expected timing, and their role (lookout, line handler, fender placement).
2. **Prepare the boat.** Fenders out, dock lines ready, anchor clear for dropping if needed, engine running and tested in gear.
3. **Confirm the tidal window.** Review the tide tables to ensure adequate depth over any bars or shallow patches. Know when the window closes.
4. **Review VHF procedures.** Some ports require a VHF call to port control or a bridge operator before entry. Know the channel and the expected communication.
5. **Have the plan visible.** The pilotage notes should be at the helm -- on a clipboard, taped to the binnacle, or on a tablet at eye level. You should not need to go below to check the plan during execution.

## Night pilotage

Night pilotage demands even more preparation because visual marks are replaced by lights with specific characteristics that must be identified correctly. Before a night approach:

- Study the light characteristics of every mark on your route (flashing patterns, colors, sectors).
- Note the range at which each light should become visible (nominal range from the chart, adjusted for your height of eye).
- Identify any sector lights that define safe water. Sector lights show different colors in different arcs -- green for safe, red for danger, white for the channel -- and are one of the most powerful pilotage tools available at night.
- Be aware that background lights (street lights, car headlights, neon signs) can make navigation lights very difficult to pick out. A lit-up marina frontage can completely obscure a flashing red buoy.")
            .Build();

        //  6. PASSAGE PLANNING (APEM)

        yield return E("charts-and-piloting")
            .Slug("passage-planning-apem")
            .Title("Passage Planning: The APEM Framework")
            .Subtitle("Appraisal, Planning, Execution, and Monitoring -- the systematic approach to safe passage making")
            .Summary("The APEM framework (Appraisal, Planning, Execution, Monitoring) is the internationally recognized systematic approach to passage planning, endorsed by the IMO and required for commercial vessels. It applies equally to a weekend coastal hop and a transoceanic crossing, providing a structured process that reduces risk and prevents the errors that come from ad hoc decision-making.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(11)
            .Tags("navigation", "charts-and-piloting", "passage-planning", "APEM", "route-planning", "weather-routing")
            .Prereqs("reading-a-chart", "coastal-piloting-basics", "pilotage-planning")
            .Related("pilotage-planning", "chart-datum-and-tidal-heights", "navigation-restricted-visibility", "gps-limitations-backup-nav", "grib-files-and-weather-routing", "weather-windows-and-passage-timing")
            .Citation("IMO Resolution A.893(21) — Guidelines for Voyage Planning", "International Maritime Organization", 1999)
            .Citation("MCA Marine Guidance Note MGN 315 — Voyage Planning", "Maritime and Coastguard Agency", 2015)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Citation("RYA Yachtmaster Shorebased Notes", "Royal Yachting Association", 2022)
            .Body(
@"## Why systematic planning matters

The IMO adopted Resolution A.893(21) in 1999, establishing formal guidelines for voyage planning that apply to all vessels. The resolution recognized what experienced mariners have always known: most groundings, collisions, and navigational casualties result not from equipment failure or freak weather, but from inadequate planning and monitoring.

The APEM framework structures the entire passage -- from first chart review to final docking -- into four phases. Each phase has specific tasks and outputs. Skipping or rushing any phase introduces risk.

## Phase 1: Appraisal

Appraisal is the information-gathering phase. Before drawing a single line on a chart, you need to understand what you are dealing with.

### Charts and publications

Identify and gather all charts needed for the passage, from large-scale ocean charts for the offshore legs to harbor plans for departure and arrival. Check that charts are corrected to the latest Notice to Mariners.

Consult relevant publications:
- **Sailing Directions (Pilots):** published by national hydrographic offices, these provide harbor descriptions, approach information, local hazards, and recommended routes.
- **Tide Tables and Tidal Stream Atlases:** essential for coastal passages and harbor approaches.
- **List of Lights:** confirms light characteristics and ranges.
- **Radio Signal publications:** VHF channels, coast radio stations, weather broadcast schedules.

### Weather

<figure-SynopticChartDiagram />

Obtain a detailed weather forecast for the entire passage duration, plus a margin for delays. For longer passages, study climatological data (pilot charts, routing charts) to understand prevailing wind and current patterns for the season.

Key weather questions: Is there a gale forecast? What is the sea state? Is visibility expected to be restricted? Are there frontal systems crossing the route?

### Vessel assessment

Honestly assess your vessel's capabilities and limitations. How much fuel do you carry, and what is your range under power? What is your comfortable sea state limit? What is your draft, and does it limit any ports of refuge? Are all safety equipment items current and functional?

### Crew assessment

Equally important: assess your crew. How experienced are they? Can they stand watches? Are they prone to seasickness? A passage plan for two experienced sailors is very different from one for a family with children who have never been offshore.

## Phase 2: Planning

With the appraisal complete, draw up the plan.

### Route selection

Plot the route on the chart, leg by leg. For each leg:

- **Course:** true course, then apply variation and deviation to get compass course.
- **Distance and ETA:** calculate expected time for each leg based on realistic boat speed (not the optimistic number -- the honest one).
- **Hazards:** identify and highlight every danger along or near the route. Plot clearing bearings, safe-water contours, and no-go areas.
- **Waypoints:** mark turning points with latitude/longitude for GPS entry. Offset waypoints from marks and headlands to maintain safe passing distance.

### Tidal planning

For coastal passages, calculate tidal streams for each hour of the passage. Determine tidal gates -- points where you need to arrive within a specific time window to carry a fair tide or cross a bar with adequate depth.

### Contingency planning

Identify ports of refuge and safe anchorages along the route. For each, note the approach requirements, tidal constraints, and VHF channels. The question is always: if conditions deteriorate or equipment fails at this point in the passage, where do I go?

### Plan documentation

Write the plan down. A passage plan is not a plan if it exists only in the skipper's head. The minimum documentation includes:
- Route with courses, distances, and ETAs for each leg
- Tidal data for critical points
- Weather forecast and go/no-go criteria
- Ports of refuge with approach information
- Watch schedule (for longer passages)
- Communication plan (VHF channels, reporting points)

## Phase 3: Execution

Execution is doing what the plan says -- with adjustments as reality unfolds.

### Departure

Confirm weather is within plan parameters. Conduct a pre-departure safety brief with the crew. Log departure time and position. Begin the first leg.

### Navigation underway

Fix your position at regular intervals. The frequency depends on the waters:
- **Open ocean:** GPS fix logged every hour; celestial or radar check twice daily.
- **Coastal waters:** fix every 15-30 minutes, more frequently near hazards.
- **Pilotage waters:** continuous position monitoring.

Compare actual progress against the plan. If ETAs diverge significantly, reassess: is current stronger than expected? Is boat speed lower than planned? Does the tidal gate at the destination still work?

### Watch keeping

On passages longer than a few hours, establish a watch system. The off-watch crew must sleep -- fatigue is the single greatest cause of navigational error on small vessels. A tired navigator makes mistakes that a rested one would never make.

## Phase 4: Monitoring

Monitoring runs continuously throughout execution. It is the feedback loop that catches errors before they become emergencies.

### Cross-track error

Most GPS and chartplotter systems display cross-track error (XTE) -- the perpendicular distance between your actual position and the planned track. In open water, XTE of a few tenths of a mile is irrelevant. In coastal waters or near hazards, XTE of 0.1 nm may be significant.

### ETA tracking

Compare actual ETAs with planned ETAs at each waypoint. Consistent late arrivals may mean the tidal stream is adverse, the weather is worse than forecast, or the boat is slower than assumed. Early arrivals may mean you will arrive at the destination before the tidal window opens.

### Weather monitoring

Continue receiving weather updates throughout the passage. Compare actual conditions with the forecast. If conditions are deteriorating faster than forecast, consider diverting early rather than pressing on.

### Position cross-checking

Never rely on a single position source. Cross-check GPS with radar ranges, depth soundings, visual bearings, or AIS-derived positions. If two independent sources disagree, investigate immediately -- one of them is wrong, and you need to know which.

### The monitoring mindset

The most dangerous moment in any passage is when everything appears to be going well. Complacency kills. The purpose of monitoring is to maintain a healthy skepticism: the plan is probably right, the GPS is probably accurate, the depth is probably adequate -- but verify, verify, verify.")
            .Build();

        //  7. NAVIGATION IN RESTRICTED VISIBILITY

        yield return E("charts-and-piloting")
            .Slug("navigation-restricted-visibility")
            .Title("Navigation in Restricted Visibility")
            .Subtitle("Safe speed, radar plotting, sound signals, COLREGS Rule 19, and systematic position fixing in fog")
            .Summary("Restricted visibility -- fog, heavy rain, snow, or sandstorms -- transforms navigation from a visual exercise into an instrument-based discipline. COLREGS Rule 19 imposes specific obligations on all vessels in or near an area of restricted visibility, including safe speed, radar use, and sound signals. Mastering fog navigation is a core competence for any offshore sailor.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(11)
            .Tags("navigation", "charts-and-piloting", "fog", "restricted-visibility", "COLREGS", "Rule-19", "sound-signals", "radar")
            .Prereqs("reading-a-chart", "coastal-piloting-basics", "radar-navigation")
            .Related("radar-navigation", "passage-planning-apem", "ais-collision-avoidance", "sound-signals-in-fog", "colregs-rules-19-restricted-visibility")
            .Citation("International Regulations for Preventing Collisions at Sea (COLREGS)", "International Maritime Organization", 1972)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Citation("Chapman Piloting and Seamanship", "Elbert S. Maloney / Jonathan Eaton", 2013)
            .Body(
@"## What counts as restricted visibility

COLREGS Rule 3(l) defines restricted visibility as ""any condition in which visibility is restricted by fog, mist, falling snow, heavy rainstorms, sandstorms, or any similar causes."" The rules apply whether or not you can actually see anything -- if you are in or near an area of restricted visibility, the obligations apply.

Fog is the most common cause on temperate coasts. Advection fog forms when warm, moist air flows over cold water -- common on the US East Coast, the English Channel, and the waters off Newfoundland. Radiation fog forms over land and drifts offshore in the early morning. Sea fog can form and dissipate with startling speed.

## COLREGS Rule 19: Conduct in restricted visibility

Rule 19 applies to vessels not in sight of one another when navigating in or near an area of restricted visibility. Key requirements:

### Safe speed (Rule 6)

Every vessel must proceed at a safe speed adapted to the prevailing circumstances. Factors include visibility, traffic density, sea state, draft relative to depth, and the vessel's stopping distance. For a recreational sailboat in fog, safe speed typically means under engine at slow ahead -- fast enough to maintain steerage, slow enough to stop or alter course in time.

The legal test is whether you can take ""proper and effective action to avoid collision and be stopped within a distance appropriate to the prevailing circumstances."" If you cannot stop within the range of your visibility, you are going too fast.

### Radar obligations

Rule 19(b): a vessel detecting another vessel by radar alone shall determine if a close-quarters situation is developing or risk of collision exists. If so, she shall take avoiding action in ample time.

Rule 19(d) specifies the avoiding action for a vessel detecting a target by radar:
- **If the target is forward of the beam:** avoid altering course to port (unless you are overtaking). The reasoning is that two vessels altering to port simultaneously could turn into each other.
- **If the target is abeam or abaft the beam:** avoid altering course toward the target.

These are specific to radar-only situations and differ from the clear-weather give-way/stand-on rules of Rules 12-15. In restricted visibility, there is no stand-on vessel -- both vessels are expected to take action to avoid collision.

### Sound signals in restricted visibility (Rule 35)

Vessels must sound fog signals at the prescribed intervals:

| Vessel type | Signal | Interval |
|---|---|---|
| Power-driven vessel making way | One prolonged blast (4-6 seconds) | Every 2 minutes |
| Power-driven vessel stopped | Two prolonged blasts with 2-second gap | Every 2 minutes |
| Sailing vessel, fishing vessel, vessel restricted in ability to maneuver | One prolonged + two short blasts | Every 2 minutes |
| Vessel at anchor (under 100m) | Rapid ringing of bell for 5 seconds | Every 1 minute |
| Vessel aground | Three distinct bell strokes + bell ringing + three bell strokes | Every 1 minute |

A whistle ""prolonged blast"" is 4 to 6 seconds. A ""short blast"" is about 1 second. These signals are required by law. Many recreational sailors neglect them, but a court will note the failure if a collision occurs.

## Systematic navigation in fog

When visibility drops, switch from visual navigation to instrument navigation:

### 1. Fix your position immediately

The moment visibility deteriorates, fix your position by the best means available -- GPS, radar, depth, or visual bearing if anything is still visible. Log the fix with time. This is your last known good position.

### 2. Establish a DR plot

From the last fix, maintain a dead reckoning plot. Log every course change, speed change, and the time of each. Apply estimated tidal stream set and drift to get an estimated position (EP). Even with GPS, maintaining a DR plot provides a cross-check and a fallback if GPS fails.

### 3. Use depth as a position check

The depth sounder is a fog navigator's best friend. Compare actual depth with charted depth at your estimated position. If the chart shows 15m and you read 8m, your position is wrong -- investigate immediately. Depth contour navigation -- following a depth contour to stay in safe water -- is a powerful technique when fog prevents visual piloting.

### 4. Radar position fixing

If you have radar, use it for continuous position fixing (as described in the radar navigation entry). Two-range fixes from identifiable charted targets are the gold standard. In fog, fix your position every 5-10 minutes in coastal waters.

### 5. GPS cross-check

GPS remains available in fog and provides continuous position updates. But do not rely on it blindly. Cross-check with radar and depth. If the GPS shows you in the center of the channel but the depth reads 3m and the channel is dredged to 10m, trust the depth sounder.

## Decision-making in fog

### To stop or to continue?

The safest response to sudden fog is often to stop, anchor if in suitable depth, and wait for visibility to improve. This is not always possible (deep water, shipping lanes, lee shore), but when it is possible, it eliminates the risk of collision and grounding simultaneously.

### When to call on VHF

If you hear fog signals from another vessel and cannot determine the situation by radar, call on VHF Channel 16. Identify yourself, give your position, course, and speed, and request the other vessel's intentions. This is seamanship, not weakness.

If you are in or approaching a traffic separation scheme, consider calling the relevant VTS (Vessel Traffic Service) on the published VHF channel. VTS operators have radar coverage of the scheme and can provide traffic information.

### Crew management

In fog, the crew's primary roles are:
- **Lookout:** posted forward, listening for sound signals, watching for shapes emerging from the murk. COLREGS Rule 5 requires a proper lookout ""by sight and hearing"" at all times.
- **Helm:** steering accurately on compass courses. In fog, wandering off course by even 10 degrees can put you on the wrong side of a channel.
- **Navigator:** monitoring position continuously by all available means.

### Fog anxiety

Fog is psychologically challenging. The loss of visual references is disorienting and can cause anxiety even in experienced sailors. The antidote is preparation and procedure. A well-briefed crew following a rehearsed fog routine is far safer than a crew that improvises.

## Common fog errors

1. **Maintaining full speed.** The most dangerous and most common error. Slow down.
2. **Abandoning the plan.** The passage plan was made in clear conditions when you could think calmly. The fog is not the time to improvise a new route.
3. **Fixating on the chartplotter.** The GPS position is one data source. The depth sounder, radar, and your ears are equally important.
4. **Neglecting sound signals.** They exist for a reason. Sound them.
5. **Assuming AIS shows all traffic.** Most small vessels have no AIS. Fishing boats, kayaks, and other recreational vessels are invisible on AIS.
6. **Failing to log.** In fog, the DR plot is a lifeline. Every course change and time must be recorded.")
            .Build();

        //  8. GPS LIMITATIONS AND BACKUP NAVIGATION

        yield return E("electronics")
            .Slug("gps-limitations-backup-nav")
            .Title("GPS Limitations and Backup Navigation")
            .Subtitle("Multipath errors, jamming and spoofing, HDOP, and what to do when the satellites go dark")
            .Summary("GPS has revolutionized marine navigation, but it is a system with known vulnerabilities: multipath errors in harbors, deliberate jamming and spoofing, geometric dilution of precision, and simple equipment failure. Understanding these limitations and maintaining competence in backup methods -- dead reckoning, radar fixing, and depth contour navigation -- is the mark of a complete navigator.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(11)
            .Tags("navigation", "electronics", "GPS", "GNSS", "jamming", "spoofing", "HDOP", "dead-reckoning", "backup-navigation")
            .Prereqs("electronic-navigation-overview")
            .Related("radar-navigation", "passage-planning-apem", "electronic-chart-systems", "navigation-restricted-visibility", "dead-reckoning-method", "celestial-navigation-intro")
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2019)
            .Citation("USCG Navigation Center — GPS Problem Reporting", "United States Coast Guard", null, "https://navcen.uscg.gov/gps-problem-reporting")
            .Citation("Royal Institute of Navigation — Resilient PNT", "General Lighthouse Authorities of the UK and Ireland", 2022)
            .Citation("Chapman Piloting and Seamanship", "Elbert S. Maloney / Jonathan Eaton", 2013)
            .Body(
@"## How GPS works (briefly)

The Global Positioning System uses a constellation of at least 24 satellites in medium Earth orbit (approximately 20,200 km altitude). Each satellite broadcasts a precise timing signal. A GPS receiver measures the time delay from multiple satellites and, using the known speed of radio waves, calculates the range to each satellite. With ranges from four or more satellites, the receiver computes a three-dimensional position fix and a clock correction.

Under ideal conditions, civilian GPS provides horizontal accuracy of approximately 3-5 meters (95% confidence). With augmentation systems (WAAS in the US, EGNOS in Europe), accuracy improves to 1-2 meters.

## Sources of GPS error

### Multipath errors

GPS signals can bounce off buildings, cliffs, bridges, and large vessels before reaching the receiver antenna. These reflected signals travel a longer path, creating range errors of up to 50 meters or more. Multipath is worst in harbors, near container ships, and close to steep terrain -- precisely the places where position accuracy matters most.

**Mitigation:** use a quality antenna with a ground plane, mounted as high as practical with a clear view of the sky. Modern receivers use multipath-resistant algorithms, but no receiver completely eliminates the problem.

### Atmospheric effects

The GPS signal passes through the ionosphere and troposphere, where it is refracted and delayed. The ionospheric delay is the largest single source of error for single-frequency receivers (most recreational units). Dual-frequency receivers (L1/L2 or L1/L5) can measure and correct for ionospheric delay, significantly improving accuracy.

### Geometric Dilution of Precision (DOP)

The geometry of the visible satellite constellation affects position accuracy. If all visible satellites are clustered in one part of the sky, the resulting position fix has poor geometry -- like trying to fix your position from bearings on two objects that are close together. The measure of this geometric quality is called DOP:

- **HDOP (Horizontal Dilution of Precision):** values below 1.5 indicate excellent geometry; 1.5-3 is good; above 6 is poor and the position should be treated with caution.
- **PDOP (Position DOP):** includes vertical accuracy. Values above 6 indicate degraded performance.

DOP varies with time and location as satellites move. In high latitudes, the satellite geometry is generally poorer because satellites orbit near the equatorial plane. In canyons (urban or natural), satellites below the horizon line are blocked, degrading geometry.

### Satellite clock and orbit errors

The control segment (ground stations operated by the US Space Force) monitors satellite clocks and orbits and uploads corrections. Occasionally, a satellite broadcasts incorrect data before the error is detected and corrected. These events are rare but can produce position errors of tens to hundreds of meters for minutes or hours.

## GPS jamming

GPS signals are extremely weak -- approximately 10^-16 watts at the receiver. This makes them easy to overpower. A GPS jammer is a radio transmitter that broadcasts noise on the GPS frequencies, preventing receivers from acquiring satellite signals.

Jamming is illegal but readily available online. It is used by truck drivers to defeat fleet tracking systems, by criminals to defeat stolen vehicle trackers, and by state actors for military purposes. A personal privacy device (PPD) -- a small GPS jammer -- can affect GPS receivers for hundreds of meters around it.

**What happens when GPS is jammed:** the receiver either reports no position fix (loss of lock) or, worse, provides a degraded position with poor accuracy and no warning. Some receivers display a high HDOP or a position quality warning; others fail silently.

**Jamming incidents at sea:** documented cases include the eastern Mediterranean (persistent, believed to be state-sponsored), the Black Sea, and the Sea of Azov. The effects can extend over hundreds of nautical miles from the jamming source.

## GPS spoofing

Spoofing is more insidious than jamming. A spoofer broadcasts fake GPS signals that mimic real satellite signals but carry false position and timing data. The receiver locks onto the spoofed signals and reports a position that is wrong -- potentially by miles -- with no indication of error.

Spoofing attacks have been demonstrated in controlled tests and are suspected in real-world incidents. A spoofed GPS could show a vessel in the center of a channel when it is actually heading for a sandbank.

**Mitigation:** cross-check GPS with independent position sources (radar, depth, visual bearings, AIS-derived positions from shore stations). If two independent systems disagree with the GPS, distrust the GPS.

## Equipment failure

The most common GPS failure mode is the most mundane: the chartplotter crashes, the antenna connector corrodes, the power supply fails, or the screen cracks. On a small vessel with a single GPS receiver and a single chartplotter, a hardware failure means total loss of electronic position data.

**Mitigation:** carry a backup GPS -- a handheld unit with its own batteries, stored in a dry bag. Many smartphones have GPS receivers that work independently of cell service. A backup GPS does not need to be sophisticated; it just needs to give you a latitude and longitude that you can plot on a paper chart.

## Backup navigation methods

When GPS is unavailable, the navigator falls back on traditional methods:

### Dead reckoning (DR)

<figure-DeadReckoningDiagram />

DR is the foundation of all navigation. From a known position, apply course steered and distance run (speed times time) to estimate the current position. A DR position degrades over time as small errors in heading and speed accumulate, and it does not account for current or leeway.

To improve DR, apply estimated current set and drift and estimated leeway to get an **estimated position (EP)**. An EP is better than a raw DR but still degrades over time.

**DR discipline:** log every course change, speed change, and the time of each. Without a log, DR is impossible.

### Radar position fixing

Radar is entirely independent of GPS. Two radar ranges from identified charted targets give a position fix. Radar bearings are less accurate than ranges but still useful. In coastal waters with identifiable targets, radar alone can provide position accuracy of 0.1-0.2 nm -- more than adequate for safe navigation.

### Depth contour navigation

The depth sounder is independent of GPS and provides continuous data. By comparing the depth reading with charted depth contours, the navigator can determine which side of a channel they are on, follow a depth contour to stay in safe water, or cross-check a DR position.

In featureless waters (mid-ocean, flat sandy bottom), depth is less useful. But in coastal waters with varying bathymetry, depth is a powerful position check.

### Visual and celestial methods

<figure-CompassRoseDiagram />

In clear weather, visual bearings on charted objects (lighthouses, headlands, church spires) provide position fixes using compass and parallel ruler. Celestial navigation -- sun sights, star sights, and moon sights worked with a sextant and the Nautical Almanac -- remains the ultimate backup, providing position fixes that are entirely independent of any electronic system.

Few recreational sailors practice celestial navigation today, but the skill is worth acquiring for offshore passages. A noon sun sight for latitude is straightforward and provides a daily cross-check on GPS.

## Building GPS resilience

1. **Carry a backup GPS.** A $100 handheld in a dry bag is cheap insurance.
2. **Carry paper charts.** They work when everything else fails.
3. **Practice radar navigation.** Plot radar fixes regularly, even when GPS is working, so the skill is sharp when you need it.
4. **Monitor HDOP.** If your chartplotter displays DOP values, check them. High DOP means low confidence.
5. **Cross-check continuously.** Never rely on a single source. GPS should agree with radar should agree with depth. If they disagree, investigate.
6. **Maintain a log.** Time, course, speed, and position at regular intervals. The log is the foundation of DR and the evidence that proves competence if the worst happens.")
            .Build();
    }

    //  GLOSSARY TERMS

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm Term(string slug, string term, string shortDef,
            string? pron = null, GlossaryRarity rarity = GlossaryRarity.Common,
            string? linkedEntry = null, params string[] aliases)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug).Term(term).ShortDef(shortDef).Rarity(rarity)
                .Pillar("navigation");
            if (pron is not null) b.Pronunciation(pron);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // ═══════════════════════════════════════════════════════════════
        //  CHART DATUM AND TIDAL HEIGHTS
        // ═══════════════════════════════════════════════════════════════

        yield return Term("lat-datum", "LAT", "Lowest Astronomical Tide -- the lowest tide level predictable under average meteorological conditions; the standard chart datum on most modern nautical charts.",
            linkedEntry: "chart-datum-and-tidal-heights");
        yield return Term("mhws", "MHWS", "Mean High Water Springs -- the average height of spring high tides above chart datum.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "chart-datum-and-tidal-heights");
        yield return Term("mllw", "MLLW", "Mean Lower Low Water -- the average of the lower of the two daily low tides over a 19-year epoch; used as chart datum on US NOAA charts.",
            pron: "M-L-L-W", rarity: GlossaryRarity.Uncommon, linkedEntry: "chart-datum-and-tidal-heights");
        yield return Term("drying-height", "Drying height", "The height of a feature above chart datum that is exposed at low water; shown on charts with an underline (BA) or parentheses (NOAA).",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "chart-datum-and-tidal-heights");
        yield return Term("hat-datum", "HAT", "Highest Astronomical Tide -- the highest tide level predictable under average meteorological conditions; bridge and cable clearances are measured from MHWS or HAT.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "chart-datum-and-tidal-heights");
        yield return Term("under-keel-clearance", "Under-keel clearance", "The distance between the lowest point of the vessel's hull and the seabed; must account for tide, squat, pitch, and roll.",
            linkedEntry: "chart-datum-and-tidal-heights", aliases: new[] { "UKC" });

        // ═══════════════════════════════════════════════════════════════
        //  RADAR NAVIGATION
        // ═══════════════════════════════════════════════════════════════

        yield return Term("ppi-display", "PPI", "Plan Position Indicator -- the circular radar display showing the vessel at center with targets painted as bright spots at their range and bearing.",
            pron: "P-P-I", linkedEntry: "radar-navigation");
        yield return Term("ebl", "EBL", "Electronic Bearing Line -- a cursor line on a radar display used to measure the bearing from own ship to a target.",
            linkedEntry: "radar-navigation");
        yield return Term("vrm", "VRM", "Variable Range Marker -- an adjustable range ring on a radar display used to measure the distance from own ship to a target.",
            linkedEntry: "radar-navigation");
        yield return Term("sea-clutter", "Sea clutter", "Radar returns from wave crests near the vessel that can obscure real targets; controlled by the STC (Sensitivity Time Control) adjustment.",
            linkedEntry: "radar-navigation", aliases: new[] { "STC" });
        yield return Term("rain-clutter", "Rain clutter", "Radar returns from precipitation that can obscure targets behind the rain; controlled by the FTC (Fast Time Constant) adjustment.",
            linkedEntry: "radar-navigation", aliases: new[] { "FTC" });
        yield return Term("radar-shadow", "Radar shadow", "An area behind a large object (hill, building, ship) where radar pulses cannot reach, hiding targets from detection.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "radar-navigation");

        // ═══════════════════════════════════════════════════════════════
        //  AIS AND COLLISION AVOIDANCE
        // ═══════════════════════════════════════════════════════════════

        yield return Term("mmsi", "MMSI", "Maritime Mobile Service Identity -- a unique nine-digit number assigned to a vessel's radio equipment for AIS and DSC identification.",
            pron: "M-M-S-I", linkedEntry: "ais-collision-avoidance");
        yield return Term("sotdma", "SOTDMA", "Self-Organizing Time Division Multiple Access -- the channel access protocol used by Class A AIS transponders to share VHF bandwidth.",
            pron: "SOT-dma", rarity: GlossaryRarity.Rare, linkedEntry: "ais-collision-avoidance");
        yield return Term("class-b-ais", "Class B AIS", "A lower-cost, lower-power AIS transponder designed for recreational and small commercial vessels, transmitting at 2W with less frequent position updates than Class A.",
            linkedEntry: "ais-collision-avoidance");
        yield return Term("ais-sart", "AIS-SART", "An AIS Search and Rescue Transponder that broadcasts a distinctive circular pattern on AIS displays to alert nearby vessels to a distress situation.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "ais-collision-avoidance");

        // ═══════════════════════════════════════════════════════════════
        //  ELECTRONIC CHART SYSTEMS
        // ═══════════════════════════════════════════════════════════════

        yield return Term("enc", "ENC", "Electronic Navigational Chart -- an official vector chart in IHO S-57 or S-101 format, issued by a national hydrographic office.",
            linkedEntry: "electronic-chart-systems");
        yield return Term("rnc", "RNC", "Raster Navigational Chart -- a digital scan of a paper chart; an exact image reproduction without queryable objects.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "electronic-chart-systems");
        yield return Term("s-57", "S-57", "The IHO transfer standard for encoding hydrographic data into vector ENCs; the current production standard for ECDIS charts worldwide.",
            rarity: GlossaryRarity.Rare, linkedEntry: "electronic-chart-systems");
        yield return Term("zoc", "ZOC", "Zone of Confidence -- a quality indicator on ENCs rating the accuracy and reliability of the underlying survey data from A1 (best) to D (worst) or U (unassessed).",
            rarity: GlossaryRarity.Rare, linkedEntry: "electronic-chart-systems");

        // ═══════════════════════════════════════════════════════════════
        //  PILOTAGE PLANNING
        // ═══════════════════════════════════════════════════════════════

        yield return Term("leading-line", "Leading line", "The alignment of two charted marks (leading marks or range markers) that defines a safe channel centerline; the most accurate visual position line available.",
            linkedEntry: "pilotage-planning", aliases: new[] { "range", "transit line" });
        yield return Term("abort-point", "Abort point", "A pre-planned position in a pilotage plan beyond which the vessel is committed to the approach; before this point, a safe withdrawal route is available.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "pilotage-planning");

        // ═══════════════════════════════════════════════════════════════
        //  PASSAGE PLANNING (APEM)
        // ═══════════════════════════════════════════════════════════════

        yield return Term("apem", "APEM", "Appraisal, Planning, Execution, Monitoring -- the four-phase framework for systematic passage planning endorsed by the IMO.",
            linkedEntry: "passage-planning-apem");
        yield return Term("tidal-gate", "Tidal gate", "A point on a passage where arrival must be timed to coincide with a specific state of tide -- for adequate depth over a bar, a fair stream through a narrows, or a bridge opening.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "passage-planning-apem");
        yield return Term("cross-track-error", "Cross-track error", "The perpendicular distance between the vessel's actual position and the planned track; displayed by GPS and chartplotters as XTE.",
            linkedEntry: "passage-planning-apem", aliases: new[] { "XTE" });

        // ═══════════════════════════════════════════════════════════════
        //  NAVIGATION IN RESTRICTED VISIBILITY
        // ═══════════════════════════════════════════════════════════════

        yield return Term("advection-fog", "Advection fog", "Fog formed when warm, moist air flows over a cold sea surface; common on the US East Coast, the English Channel, and the Grand Banks.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "navigation-restricted-visibility");
        yield return Term("fog-signal", "Fog signal", "A sound signal prescribed by COLREGS Rule 35 for vessels operating in restricted visibility; varies by vessel type and status.",
            linkedEntry: "navigation-restricted-visibility");
        yield return Term("prolonged-blast", "Prolonged blast", "A whistle or horn blast of 4 to 6 seconds duration, as defined by COLREGS; used in fog signals and maneuvering signals.",
            linkedEntry: "navigation-restricted-visibility");

        // ═══════════════════════════════════════════════════════════════
        //  GPS LIMITATIONS AND BACKUP NAVIGATION
        // ═══════════════════════════════════════════════════════════════

        yield return Term("hdop", "HDOP", "Horizontal Dilution of Precision -- a dimensionless measure of GPS position geometry quality; lower is better, with values below 1.5 indicating excellent accuracy.",
            linkedEntry: "gps-limitations-backup-nav");
        yield return Term("multipath-error", "Multipath", "GPS error caused by satellite signals reflecting off buildings, cliffs, or large vessels before reaching the receiver, producing false range measurements.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "gps-limitations-backup-nav");
        yield return Term("gps-spoofing", "GPS spoofing", "The broadcast of counterfeit GPS signals to deceive a receiver into reporting a false position; more insidious than jamming because the receiver shows no error.",
            rarity: GlossaryRarity.Rare, linkedEntry: "gps-limitations-backup-nav");
        yield return Term("depth-contour-nav", "Depth contour navigation", "A backup navigation technique using the depth sounder and charted depth contours to determine position and maintain safe water when GPS or visual references are unavailable.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "gps-limitations-backup-nav");
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // ═══════════════════════════════════════════════════════════════
        //  1. CHART DATUM AND TIDAL HEIGHTS
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "chart-datum-tidal-heights-quiz",
            Title = "Chart Datum and Tidal Heights -- Mastery Check",
            TargetEntrySlug = "chart-datum-and-tidal-heights",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the standard chart datum used on most modern nautical charts worldwide?",
                    Choices = new() { "Mean Sea Level (MSL)", "Mean Lower Low Water (MLLW)", "Lowest Astronomical Tide (LAT)", "Mean High Water Springs (MHWS)" },
                    CorrectChoiceIndex = 2,
                    Explanation = "LAT (Lowest Astronomical Tide) is the IHO standard chart datum. MLLW is used on US NOAA charts. MHWS is used for measuring heights of structures above water, not depths."
                },
                new() {
                    Prompt = "Using the Rule of Twelfths, how much of the total tidal range has the tide risen after the first two hours of a six-hour flood?",
                    Choices = new() { "1/12", "2/12", "3/12", "6/12" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Rule of Twelfths: 1/12 in the first hour, 2/12 in the second = 3/12 cumulative after two hours (one quarter of the range)."
                },
                new() {
                    Prompt = "A chart shows a drying height of 0.8m on a rock. The current height of tide is 2.5m. What is the depth of water over the rock?",
                    Choices = new() { "0.8m", "1.7m", "2.5m", "3.3m" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Depth over a drying feature = height of tide minus drying height = 2.5 - 0.8 = 1.7m."
                },
                new() {
                    Prompt = "A drop in barometric pressure of 33 hPa below standard (1013 hPa) would raise the water level by approximately:",
                    Choices = new() { "3.3 cm", "10 cm", "33 cm", "1 meter" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The inverse barometer effect raises water level by approximately 1 cm per 1 hPa drop in pressure. A 33 hPa drop raises the level by about 33 cm."
                },
                new() {
                    Prompt = "Bridge clearances on British Admiralty charts are measured above which tidal level?",
                    Choices = new() { "LAT (Lowest Astronomical Tide)", "MSL (Mean Sea Level)", "MHWS (Mean High Water Springs)", "HAT (Highest Astronomical Tide)" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Charted heights of structures above water (bridges, cables) are measured from MHWS, making the clearances conservative -- at most states of tide you have more clearance than shown."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  2. RADAR NAVIGATION
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "radar-navigation-quiz",
            Title = "Radar Navigation -- Mastery Check",
            TargetEntrySlug = "radar-navigation",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "For radar position fixing, which measurement is generally more accurate?",
                    Choices = new() { "Radar bearing", "Radar range", "Both are equally accurate", "Neither -- use GPS instead" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Radar ranges are more accurate than bearings because beam width (4-6 degrees) limits bearing accuracy, while range accuracy is typically 1-2% of the range scale."
                },
                new() {
                    Prompt = "What is the correct approach to adjusting sea clutter (STC) on a radar display?",
                    Choices = new() { "Turn it to maximum to eliminate all clutter", "Start at minimum and increase only until clutter is manageable", "Set it at 50% and leave it", "Turn it off entirely for best target visibility" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Always start with STC at minimum and increase gradually. Over-filtering suppresses real targets near the boat, which is dangerous."
                },
                new() {
                    Prompt = "MARPA (Mini Automatic Radar Plotting Aid) calculates which of the following?",
                    Choices = new() { "Chart datum and tidal heights", "CPA, TCPA, and target course/speed", "Wind speed and direction", "GPS accuracy metrics" },
                    CorrectChoiceIndex = 1,
                    Explanation = "MARPA tracks radar targets and computes CPA (Closest Point of Approach), TCPA (Time to CPA), and the target's course and speed from successive sweeps."
                },
                new() {
                    Prompt = "Which radar display orientation is best for correlating the radar picture with a chart?",
                    Choices = new() { "Head-up", "North-up", "Course-up", "Stern-up" },
                    CorrectChoiceIndex = 1,
                    Explanation = "North-up orientation keeps the top of the screen pointing north, matching chart orientation and making it straightforward to correlate radar targets with charted features."
                },
                new() {
                    Prompt = "A small fiberglass yacht without a radar reflector is typically detectable on X-band radar at what approximate range?",
                    Choices = new() { "10-15 nm", "5-10 nm", "2-4 nm", "Always detectable at any range" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Small fiberglass yachts give weak radar returns and are typically detectable at only 2-4 nm on X-band radar, underscoring the value of carrying a radar reflector."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  3. AIS AND COLLISION AVOIDANCE
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "ais-collision-avoidance-quiz",
            Title = "AIS and Collision Avoidance -- Mastery Check",
            TargetEntrySlug = "ais-collision-avoidance",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the typical transmit power of a Class B (CS) AIS transponder?",
                    Choices = new() { "12.5 W", "5 W", "2 W", "25 W" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Class B (CS) AIS transponders transmit at 2W, compared to 12.5W for Class A and 5W for Class B+ (SO) units."
                },
                new() {
                    Prompt = "Which AIS data field is manually entered and frequently unreliable?",
                    Choices = new() { "MMSI number", "GPS-derived position", "Navigation status (underway, at anchor, etc.)", "Speed over ground" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Navigation status is manually set by the crew and is frequently incorrect or outdated. MMSI is programmed once; position and SOG come from GPS automatically."
                },
                new() {
                    Prompt = "A CPA of 0.0 nm indicates:",
                    Choices = new() { "The target is stationary", "A collision will occur if both vessels maintain course and speed", "The target is at maximum range", "The target has no AIS transponder" },
                    CorrectChoiceIndex = 1,
                    Explanation = "CPA (Closest Point of Approach) of 0.0 nm means the two tracks intersect -- a collision will occur unless one or both vessels alter course or speed."
                },
                new() {
                    Prompt = "What is the most critical limitation of AIS for collision avoidance?",
                    Choices = new() { "It requires an internet connection", "Not all vessels carry AIS transponders", "It only works in daylight", "It cannot determine vessel speed" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Many vessels -- small fishing boats, kayaks, jet skis, and many recreational craft -- have no AIS transponder and are completely invisible on AIS displays."
                },
                new() {
                    Prompt = "An MMSI number is required for AIS operation. Who assigns it in the United States?",
                    Choices = new() { "The International Maritime Organization", "The Federal Communications Commission (FCC)", "The US Coast Guard", "The vessel manufacturer" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In the US, MMSI numbers are assigned by the FCC (or by approved organizations like BoatUS for recreational vessels). In the UK, Ofcom assigns them."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  4. ELECTRONIC CHART SYSTEMS
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "electronic-chart-systems-quiz",
            Title = "Electronic Chart Systems -- Mastery Check",
            TargetEntrySlug = "electronic-chart-systems",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the key legal difference between ECDIS and ECS?",
                    Choices = new() { "ECDIS uses color displays; ECS is monochrome", "ECDIS can legally replace paper charts on SOLAS vessels; ECS cannot", "ECS is more accurate than ECDIS", "There is no practical difference" },
                    CorrectChoiceIndex = 1,
                    Explanation = "ECDIS is type-approved to IMO standards and can legally replace paper charts. ECS (including all recreational chartplotters) is a navigation aid, not a legal chart substitute."
                },
                new() {
                    Prompt = "What is the main advantage of vector charts (ENCs) over raster charts (RNCs)?",
                    Choices = new() { "Vector charts look exactly like paper charts", "Vector charts are scale-independent and allow querying individual features", "Vector charts are always more up to date", "Vector charts require less processing power" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Vector charts store features as database objects, allowing zoom without loss of detail and the ability to query individual objects (tap a buoy to see its characteristics)."
                },
                new() {
                    Prompt = "A chart area marked as ZOC D indicates:",
                    Choices = new() { "Excellent survey quality with full seafloor coverage", "Systematic survey with good accuracy", "Poor or minimal survey -- depths may be significantly inaccurate", "The area has never been charted" },
                    CorrectChoiceIndex = 2,
                    Explanation = "ZOC D indicates poor survey quality with position accuracy worse than 500m and unreliable depths. Uncharted hazards may exist in ZOC D areas."
                },
                new() {
                    Prompt = "S-57 is:",
                    Choices = new() { "A satellite navigation system", "The IHO standard for encoding vector electronic navigational charts", "A radar frequency band", "A COLREGS rule number" },
                    CorrectChoiceIndex = 1,
                    Explanation = "S-57 is the International Hydrographic Organization's transfer standard for digital hydrographic data, used to encode vector ENCs for ECDIS and chartplotters worldwide."
                },
                new() {
                    Prompt = "Why do prudent navigators carry paper charts even when using modern electronic chart systems?",
                    Choices = new() { "Paper charts are legally required on all vessels", "Electronic systems can fail, be jammed, or lose power; paper charts work without electricity", "Paper charts are always more accurate", "Paper charts update automatically" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Electronic systems are vulnerable to power loss, hardware failure, GPS jamming, and software crashes. Paper charts provide a reliable backup that works without batteries."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  5. PILOTAGE PLANNING
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "pilotage-planning-quiz",
            Title = "Pilotage Planning -- Mastery Check",
            TargetEntrySlug = "pilotage-planning",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Why are transit marks (ranges) more accurate than compass bearings for position fixing?",
                    Choices = new() { "Transit marks are always lit at night", "The human eye can detect very small angular misalignments between two objects", "Transit marks are plotted by GPS", "Compass bearings are never used in pilotage" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The eye can detect misalignment of two objects with great precision, making transits the most accurate visual position line available -- far more accurate than a single compass bearing."
                },
                new() {
                    Prompt = "When using GPS waypoints for pilotage, why should you never place a waypoint directly on a buoy?",
                    Choices = new() { "GPS cannot detect buoys", "Multiple vessels converging on the same GPS waypoint creates collision risk", "Buoys are never charted accurately", "Waypoints must always be placed on land" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Placing waypoints directly on marks causes multiple vessels to converge on the same point, creating collision risk. Offset waypoints to the safe side of the channel."
                },
                new() {
                    Prompt = "A clearing bearing is used to:",
                    Choices = new() { "Clear the deck of lines before entering port", "Define the boundary between safe water and a danger using a pre-plotted compass bearing", "Calculate the magnetic variation", "Determine the vessel's speed" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A clearing bearing is a pre-plotted bearing on a charted object that separates safe water from danger. As long as the actual bearing stays on the safe side, you are clear."
                },
                new() {
                    Prompt = "What is the defining characteristic of good pilotage?",
                    Choices = new() { "Fast speed through the channel", "Preparation -- the plan is made on the chart before reaching the pilotage area", "Relying entirely on GPS for guidance", "Following other boats through the entrance" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Good pilotage is defined by preparation. The plan is drawn up on the chart in advance and executed on arrival. Making navigation decisions on the fly in a narrow channel is a sign of inadequate planning."
                },
                new() {
                    Prompt = "During a night approach, sector lights are valuable because they:",
                    Choices = new() { "Flash rapidly to attract attention", "Show different colors in different arcs, defining safe water and dangers", "Are always visible from 20 nm", "Replace the need for a pilotage plan" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Sector lights show different colors (typically green, white, red) over different arcs, visually defining the safe channel and marking dangers on either side."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  6. PASSAGE PLANNING (APEM)
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "passage-planning-apem-quiz",
            Title = "Passage Planning (APEM) -- Mastery Check",
            TargetEntrySlug = "passage-planning-apem",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What does the 'A' in the APEM framework stand for?",
                    Choices = new() { "Action", "Appraisal", "Anchoring", "Arrival" },
                    CorrectChoiceIndex = 1,
                    Explanation = "APEM stands for Appraisal, Planning, Execution, Monitoring. Appraisal is the information-gathering phase before any route is drawn."
                },
                new() {
                    Prompt = "During the Appraisal phase, which of the following should you NOT consult?",
                    Choices = new() { "Tide tables and tidal stream atlases", "Sailing directions (pilot books)", "Social media sailing forums for route advice", "List of lights and radio signal publications" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Appraisal phase relies on official publications: charts, sailing directions, tide tables, list of lights, and radio signal publications. Social media may provide anecdotal input but is not a substitute for official sources."
                },
                new() {
                    Prompt = "What is a 'tidal gate' in the context of passage planning?",
                    Choices = new() { "A physical gate in a harbor entrance", "A point where arrival must be timed to coincide with a specific state of tide", "A GPS waypoint at the entrance to a TSS", "The lock gate of a canal" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A tidal gate is a point where timing matters -- for adequate depth over a bar, a fair tidal stream through a narrows, or similar tide-dependent constraints."
                },
                new() {
                    Prompt = "In the Monitoring phase, cross-track error (XTE) tells you:",
                    Choices = new() { "How fast you are going", "The perpendicular distance between your actual position and the planned track", "The wind direction", "The depth of water beneath the keel" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Cross-track error (XTE) is the perpendicular distance from the planned track to your actual position. It tells you how far off course you have drifted."
                },
                new() {
                    Prompt = "According to the APEM framework, why is a passage plan not a plan if it exists only in the skipper's head?",
                    Choices = new() { "Because the crew cannot follow a plan they do not know about", "Because it is required by law to print it on paper", "Because GPS needs written waypoints", "Because the chartplotter cannot read minds" },
                    CorrectChoiceIndex = 0,
                    Explanation = "A plan that only the skipper knows cannot be followed by the crew if the skipper becomes incapacitated, and cannot be reviewed, questioned, or improved before execution. Documentation is essential."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  7. NAVIGATION IN RESTRICTED VISIBILITY
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "navigation-restricted-visibility-quiz",
            Title = "Navigation in Restricted Visibility -- Mastery Check",
            TargetEntrySlug = "navigation-restricted-visibility",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Under COLREGS Rule 35, a sailing vessel underway in fog must sound which signal every two minutes?",
                    Choices = new() { "One prolonged blast", "Two prolonged blasts with a 2-second gap", "One prolonged blast followed by two short blasts", "Rapid ringing of a bell" },
                    CorrectChoiceIndex = 2,
                    Explanation = "A sailing vessel in restricted visibility sounds one prolonged plus two short blasts every two minutes (the same signal as a fishing vessel or vessel restricted in ability to maneuver)."
                },
                new() {
                    Prompt = "Under COLREGS Rule 19, when a vessel detects another by radar alone forward of the beam, it should avoid altering course to which side?",
                    Choices = new() { "Starboard", "Port", "Either side is equally dangerous", "No restriction on course alteration direction" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 19(d)(i): a vessel detecting a target forward of the beam by radar should avoid altering course to port, except when overtaking. This prevents two vessels from turning into each other."
                },
                new() {
                    Prompt = "What is the MOST common and dangerous error made by vessels navigating in fog?",
                    Choices = new() { "Sounding fog signals too loudly", "Maintaining full speed", "Using radar too frequently", "Anchoring too early" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Maintaining full speed in restricted visibility is the most common and dangerous error. COLREGS Rule 6 requires safe speed -- you must be able to stop within the visible distance."
                },
                new() {
                    Prompt = "Which navigation instrument is described as a 'fog navigator's best friend'?",
                    Choices = new() { "The sextant", "The depth sounder", "The compass", "The anemometer" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The depth sounder provides continuous, independent data that can be compared with charted depths to verify position and maintain safe water when visual references are lost."
                },
                new() {
                    Prompt = "Advection fog forms when:",
                    Choices = new() { "Cold air flows over warm water", "Warm, moist air flows over cold water", "The barometric pressure drops rapidly", "The tide changes from flood to ebb" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Advection fog forms when warm, moist air moves over a cold sea surface. The air is cooled to its dew point by contact with the cold water, producing fog."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  8. GPS LIMITATIONS AND BACKUP NAVIGATION
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "gps-limitations-backup-nav-quiz",
            Title = "GPS Limitations and Backup Navigation -- Mastery Check",
            TargetEntrySlug = "gps-limitations-backup-nav",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What does HDOP measure?",
                    Choices = new() { "The signal strength of the strongest satellite", "The quality of the satellite geometry for horizontal position accuracy", "The horizontal distance to the nearest waypoint", "The vessel's depth below the surface" },
                    CorrectChoiceIndex = 1,
                    Explanation = "HDOP (Horizontal Dilution of Precision) measures the quality of the visible satellite constellation geometry. Lower values indicate better geometry and more accurate horizontal positions."
                },
                new() {
                    Prompt = "What is GPS spoofing?",
                    Choices = new() { "Interfering with GPS by broadcasting noise on GPS frequencies", "Broadcasting counterfeit GPS signals that cause the receiver to report a false position", "Using multiple GPS receivers simultaneously", "Connecting a GPS to an incorrect chart datum" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Spoofing broadcasts fake GPS signals that mimic real satellite signals but carry false data. The receiver locks on and reports a wrong position with no error indication."
                },
                new() {
                    Prompt = "Multipath errors are worst in which environment?",
                    Choices = new() { "Open ocean with clear horizon", "Harbors near tall buildings, cliffs, and large vessels", "High latitudes near the poles", "When the vessel is stationary at anchor" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Multipath errors occur when GPS signals bounce off reflective surfaces before reaching the antenna. They are worst near buildings, cliffs, bridges, and large vessels -- exactly where position accuracy matters most."
                },
                new() {
                    Prompt = "When GPS is unavailable, which backup method provides the most accurate position fix in coastal waters?",
                    Choices = new() { "Dead reckoning alone", "Two radar range arcs from identified charted targets", "Estimating position from sea temperature", "Listening for fog signals" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Radar is entirely independent of GPS. Two range arcs from identified charted targets provide a position fix accurate to 0.1-0.2 nm -- more than adequate for safe coastal navigation."
                },
                new() {
                    Prompt = "Civilian GPS provides horizontal accuracy of approximately:",
                    Choices = new() { "0.1 meters", "3-5 meters (95% confidence)", "50-100 meters", "1 nautical mile" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Under ideal conditions, civilian GPS provides horizontal accuracy of approximately 3-5 meters at the 95% confidence level. With WAAS/EGNOS augmentation, this improves to 1-2 meters."
                },
            }
        };
    }
}
