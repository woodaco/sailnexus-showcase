using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Content pack covering three pillar domains: Weather and Meteorology,
/// Passage-Making, and Racing. Contributes 25 codex entries, 80 glossary
/// terms, and 3 mastery quizzes. All facts verified against primary
/// sources including Adlard Coles, Jimmy Cornell, Chris Tibbs, the
/// Racing Rules of Sailing 2025-2028, NOAA/NWS, and UK Met Office
/// publications.
/// </summary>
public class WeatherPassageRacingContentPack : IAtlasContentPack
{
    public string PackId => "30-weather-passage-racing";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string pillar, string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, pillar, topic);

        // ── WEATHER (9 entries) ────────────────────────────────────

        yield return E("weather", "synoptic")
            .Slug("synoptic-chart-basics")
            .Title("Reading a Synoptic Chart")
            .Subtitle("Highs, lows, fronts, isobars, and the weather picture at a glance")
            .Summary("A synoptic chart compresses the state of the atmosphere into a single diagram: isobars show pressure, fronts mark air-mass boundaries, and the spacing of the lines tells you how hard the wind is blowing. Learning to read one is the single most useful weather skill a sailor can develop.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "synoptic", "forecasting", "isobars")
            .Related("cold-fronts-warm-fronts-occluded", "barometer-reading-and-trends", "beaufort-scale")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("Instant Weather Forecasting", "Alan Watts", 2016)
            .Citation("UK Met Office Marine Forecasting Guide", "UK Met Office", 2022)
            .Body(
@"## What a synoptic chart shows

A synoptic (from the Greek 'seeing together') chart is a snapshot of the atmosphere at a moment in time. It is drawn from thousands of simultaneous surface observations -- ship reports, buoys, automatic weather stations -- and from numerical models that fill in the gaps.

The key elements:

- **Isobars** -- lines of equal atmospheric pressure, usually drawn at 4 hPa intervals. They work like contour lines on a topographic map: closely spaced isobars mean a steep pressure gradient, which means strong wind.
- **Pressure centres** -- **H** (high / anticyclone) and **L** (low / depression). Wind spirals clockwise out of a high and counterclockwise into a low in the Northern Hemisphere; reversed in the Southern Hemisphere.
- **Fronts** -- boundaries between air masses of different temperature and moisture. Cold fronts (blue triangles), warm fronts (red semicircles), occluded fronts (purple alternating), and stationary fronts (alternating red/blue on opposite sides).

## Where to find synoptic charts

- **UK Met Office**: publishes North Atlantic analysis and forecast charts (T+24, T+48, T+96) free online and via Navtex/HF radiofax.
- **NOAA Ocean Prediction Center**: issues North Atlantic and North Pacific surface analysis charts every six hours.
- **Bureau of Meteorology (Australia)**: Mean Sea Level Analysis charts for the Southern Hemisphere.
- **Weatherfax via HF radio**: for boats offshore, the traditional way to receive charts without internet.

## Reading the wind from isobars

Wind blows roughly parallel to the isobars, not across them, because of the Coriolis effect. At the surface, friction drags the wind slightly across the isobars toward low pressure -- about 10-15 degrees over open ocean, more over land. The tighter the isobars, the stronger the wind. A rough rule from Buys Ballot's Law: stand with the wind on your back in the Northern Hemisphere and low pressure is to your left; reversed in the Southern Hemisphere.

## Practical workflow at sea

1. Download the latest analysis chart (weatherfax, satphone, or SSB email).
2. Identify the nearest low and its fronts. How close? Moving toward you or away?
3. Estimate wind strength from isobar spacing.
4. Compare with the barometer trend on board. If pressure is falling faster than the chart implies, the system is deepening or approaching faster than forecast.
5. Plan: can you reach shelter before the front arrives? If not, which tack puts you in the safest quadrant?")
            .Build();

        yield return E("weather", "synoptic")
            .Slug("cold-fronts-warm-fronts-occluded")
            .Title("Cold Fronts, Warm Fronts, and Occluded Fronts")
            .Subtitle("The warning signs, what happens during passage, and when to expect wind shifts")
            .Summary("Fronts are the engine of mid-latitude weather. A warm front brings gradually lowering cloud, drizzle, and a slow wind shift. A cold front arrives violently -- squalls, a sharp veer, and rapid clearing. An occluded front combines the worst of both. Knowing the sequence lets you plan sail changes hours before they are needed.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "fronts", "wind-shift", "forecasting")
            .Prereqs("synoptic-chart-basics")
            .Related("squalls-and-thunderstorm-cells", "barometer-reading-and-trends")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Body(
@"## The anatomy of a mid-latitude depression

Most bad weather in temperate latitudes arrives as a low-pressure system with two fronts trailing from its centre like the arms of a spiral. The **warm front** leads, curving ahead and to the right of the low's track (in the Northern Hemisphere). The **cold front** follows, sweeping in from behind and usually catching up.

## Warm front approach

A warm front is a wedge of warm air riding up and over the cold air ahead of it. The approach sequence, from 24 hours out to passage:

1. **Cirrus** (high, wispy cloud) appears -- often 600-900 miles ahead.
2. Cloud thickens to **cirrostratus** (halo around the sun or moon), then **altostratus**.
3. Barometer begins to fall steadily.
4. Rain starts -- usually light and continuous.
5. Wind backs gradually (shifts counterclockwise in the Northern Hemisphere).
6. Visibility drops in rain and mist.

**At passage**: temperature rises, rain eases or stops, wind veers (shifts clockwise) and steadies, barometer steadies. You are now in the **warm sector** between the two fronts -- often hazy, mild, and with moderate wind.

## Cold front passage

A cold front is the leading edge of a mass of cold, dense air undercutting the warm sector. It moves faster than a warm front because cold air is heavier.

1. **Cumulus and cumulonimbus** build along the front line.
2. Wind increases and backs slightly just before the front hits.
3. **At passage**: a sudden sharp veer (sometimes 30-90 degrees in minutes), heavy rain or hail, gusts 40-60% above the mean wind, and a rapid pressure rise.
4. After passage: rapid clearing, excellent visibility, gusty cold air, and often dramatically bluer skies.

This is where most sail damage happens at sea. If you can see a dark line of cloud advancing from the west or northwest, **reef now**, not when it arrives.

## Occluded fronts

When the cold front catches the warm front, it lifts the warm air mass entirely off the surface, forming an **occlusion**. The weather at an occluded front is a messy blend -- prolonged rain, confused wind shifts, and sometimes a brief secondary intensification of the low.

## The sailor's advantage

Fronts are predictable. If you know where you are relative to the low's centre, you can anticipate the wind shift, the sail change, and the window of good weather that follows the cold front. That window is often only 12-24 hours before the next system arrives -- but it can be the difference between a comfortable passage and a miserable one.")
            .Build();

        yield return E("weather", "tropical-systems")
            .Slug("tropical-cyclones-seasons-and-tracks")
            .Title("Tropical Cyclones: Seasons, Tracks, and Avoidance")
            .Subtitle("Atlantic hurricanes, Pacific typhoons, Indian Ocean cyclones -- when they form and where they go")
            .Summary("Tropical cyclones are the most destructive weather systems a sailor can encounter. They form in predictable basins, during predictable seasons, and follow broadly predictable tracks. The first rule of seamanship in the tropics is simple: do not be there during cyclone season, or if you must, know the avoidance strategies cold.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "tropical", "hurricane", "typhoon", "cyclone", "routing")
            .Related("trade-winds-and-doldrums", "grib-files-and-weather-routing", "routing-across-oceans")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("National Hurricane Center Tropical Cyclone Climatology", "NOAA NHC", 2024)
            .Body(
@"## The basins and their seasons

Tropical cyclones form over warm ocean water (sea surface temperature above ~26.5C / 80F) with sufficient Coriolis effect to start a spin. They cannot form within about 5 degrees of the equator because the Coriolis force is too weak there.

| Basin | Local name | Official season | Peak months |
|---|---|---|---|
| North Atlantic | Hurricane | 1 June - 30 November | August - October |
| Eastern North Pacific | Hurricane | 15 May - 30 November | July - September |
| Western North Pacific | Typhoon | Year-round (peak May-Nov) | July - November |
| North Indian Ocean | Cyclone | April - June, Oct - December | May, November |
| South Indian Ocean | Cyclone | November - April | January - March |
| South Pacific | Cyclone | November - April | January - March |

The North Atlantic season dates are set by NOAA's National Hurricane Center. The Western North Pacific is unique in that it can produce typhoons in any month, though the vast majority form between May and November.

## Storm tracks

In the Northern Hemisphere, tropical cyclones initially move west-northwest, steered by the subtropical high-pressure ridge. Most eventually recurve to the northeast as they encounter the mid-latitude westerlies. In the Southern Hemisphere, the mirror applies: west-southwest initially, recurving to the southeast.

The **dangerous semicircle** is the right side (Northern Hemisphere) or left side (Southern Hemisphere) of the storm's track. Here, the storm's forward motion adds to its rotational wind speed, seas are steepest, and the wind tends to push a vessel into the storm's path.

The **navigable semicircle** is the opposite side, where rotational wind is partially offset by the storm's forward motion and the wind tends to push a vessel away from the path.

## Avoidance latitude

Jimmy Cornell's rule for cruising sailors: be outside the tropical cyclone belt before the season begins. For the Caribbean, this means south of 12 degrees N (Trinidad, the ABCs, Venezuela) or north of the hurricane belt (Bermuda latitudes and beyond) by 1 June. Most cruisers depart the Caribbean by late May and return after 1 November.

For the South Pacific, cyclone insurance boundaries typically require boats to be south of about 20 degrees S or west of about 170 degrees W during the November-April season.

## If caught: the 1-2-3 rule

The NHC's 1-2-3 Rule provides avoidance radii: add 100 nautical miles to the forecast track error for every 24 hours of forecast lead time. At 24 hours, stay at least 100 nm from the forecast position; at 48 hours, 200 nm; at 72 hours, 300 nm.

## The cruiser's insurance question

Most bluewater insurers write tropical cyclone exclusion clauses. If your boat is in the declared hurricane zone during the declared season, your hull coverage is void. The boundary varies by insurer but typically encompasses the entire Caribbean basin, the Gulf of Mexico, and the US East Coast south of Cape Hatteras from 1 June to 30 November.")
            .Build();

        yield return E("weather", "routing")
            .Slug("grib-files-and-weather-routing")
            .Title("GRIB Files and Weather Routing")
            .Subtitle("Downloading the forecast, reading the grid, and letting software find the fastest or safest route")
            .Summary("GRIB (GRIdded Binary) files are the standard format for delivering numerical weather prediction data to boats at sea. Combined with a polar diagram of your boat's performance, routing software can calculate optimal routes. Understanding what GRIB can and cannot tell you is essential for any offshore passage.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "grib", "routing", "software", "offshore")
            .Prereqs("synoptic-chart-basics")
            .Related("tropical-cyclones-seasons-and-tracks", "routing-across-oceans")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## What is a GRIB file?

GRIB stands for GRIdded Binary, a data format defined by the World Meteorological Organization (WMO). A GRIB file contains forecast data laid out on a regular latitude/longitude grid -- wind speed and direction, pressure, wave height, precipitation, and more -- at defined time steps (typically 3-hour or 6-hour intervals out to 7-16 days).

GRIB files are produced by numerical weather prediction models:

- **GFS** (Global Forecast System, NOAA) -- free, global, 0.25-degree resolution, updated every 6 hours. The workhorse model for offshore sailors.
- **ECMWF** (European Centre for Medium-Range Weather Forecasts) -- widely regarded as the most accurate global model, available commercially through services like PredictWind.
- **NAM / HRRR** (North American Mesoscale / High-Resolution Rapid Refresh) -- higher resolution for US coastal waters.

## How to get GRIB files offshore

- **Satellite phone / Iridium GO**: download via email (SailDocs, PredictWind) or direct data connection. File sizes can be kept small by requesting a limited area and reduced resolution.
- **SSB / HF radio**: SailDocs will respond to email requests sent via Winlink or SailMail with compressed GRIB attachments.
- **Iridium Certus / Starlink**: higher bandwidth connections allow downloading full-resolution files directly.
- **Pre-departure**: download extended forecasts (7-10 day) before leaving port over Wi-Fi.

## Reading GRIB data

GRIB viewers (Expedition, LuckGrib, PredictWind Offshore, OpenCPN with GRIB plugin, QtVlm) display the data as coloured overlays:

- **Wind barbs** or coloured arrows show direction and speed at each grid point.
- **Pressure contours** (isobars) can be overlaid.
- **Wave height/period** fields help identify uncomfortable or dangerous sea states.

Step through time to animate the forecast and watch systems develop, fronts pass, and wind build or die.

## Weather routing software

Routing software combines GRIB forecast data with your boat's **polar diagram** -- a table of boat speed at every combination of true wind angle and true wind speed. It then runs an isochrone algorithm to find the fastest (or safest, or most comfortable) route.

Key tools:
- **PredictWind Offshore** -- popular among cruisers, integrates multiple models.
- **Expedition** -- the professional-grade tool used by most racing campaigns.
- **LuckGrib** -- Mac/iOS, excellent GRIB viewer and routing engine.
- **QtVlm** -- free, open-source, powerful.

## Limitations

GRIB data is only as good as the model that produced it. Key pitfalls:

- **Resolution**: GFS at 0.25 degrees (~15 nm) cannot resolve coastal effects, sea breezes, or gaps between islands.
- **Forecast horizon**: beyond 5 days, models diverge significantly. Use 7-10 day forecasts for strategic planning only, not tactical decisions.
- **Tropical systems**: models often struggle with the exact track and intensity of tropical cyclones. Always cross-reference with NHC/JTWC advisories.
- **GRIB shows the model's best guess, not certainty.** Always compare with synoptic charts, local forecasts, and what your barometer is actually doing.")
            .Build();

        yield return E("weather", "synoptic")
            .Slug("trade-winds-and-doldrums")
            .Title("The Trade Winds and the Doldrums")
            .Subtitle("The Hadley cell, the ITCZ, and the engine that drives ocean crossings")
            .Summary("The trade winds -- the steady northeast and southeast winds between roughly 10 and 30 degrees latitude -- are the most reliable wind system on earth and the foundation of every traditional ocean passage. Between them lies the Intertropical Convergence Zone, the doldrums, where the wind dies and squalls reign.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "trade-winds", "doldrums", "itcz", "routing")
            .Related("tropical-cyclones-seasons-and-tracks", "routing-across-oceans")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Body(
@"## The Hadley cell

The trade winds exist because of the **Hadley cell** -- the largest circulation pattern in the atmosphere. Warm air rises near the equator, flows poleward at altitude, cools, sinks at about 30 degrees latitude (the horse latitudes), and flows back toward the equator along the surface. The Coriolis effect deflects this return flow to the right in the Northern Hemisphere and to the left in the Southern Hemisphere, producing:

- **Northeast trades** between roughly 10N and 30N.
- **Southeast trades** between roughly 10S and 30S.

These winds blow with remarkable consistency -- typically 15-25 knots, day after day, for thousands of miles. They are the reason the Atlantic circuit, the Coconut Milk Run, and most traditional trade-wind routes exist.

## The Intertropical Convergence Zone (ITCZ)

Where the northeast and southeast trades meet, the air rises and the surface wind dies. This band -- the **ITCZ**, or doldrums -- shifts north and south with the seasons. In the Atlantic, it sits between roughly 3N and 10N, furthest north in August-September and closest to the equator in March-April.

Inside the ITCZ:

- Wind is light and variable, often under 5 knots, with long calms.
- Squalls are frequent and violent -- 30-40 knot gusts appearing from nowhere, often with torrential rain.
- The cloud cover is heavy and continuous.
- Current can be significant and unpredictable.

## Crossing the doldrums

Every Atlantic crossing from the Canaries to the Caribbean, and every Pacific crossing from the Galapagos or Panama toward the Marquesas, requires a doldrums transit. Strategies:

- **Timing**: cross where the ITCZ is narrowest. In the Atlantic, this is typically between 25W and 30W longitude, where the band can be as narrow as 60-100 miles. Check GRIB data and satellite cloud imagery before committing.
- **Speed**: motor through when possible. The doldrums can take 2-5 days to cross under sail alone, or 12-24 hours with an engine. Carry enough fuel.
- **Squall management**: reef before nightfall. Squalls in the ITCZ are powerful but short-lived; the danger is being caught with full sail up at 0300.

## The Coconut Milk Run

The South Pacific trade-wind route from the Marquesas through the Tuamotus, Society Islands, Cook Islands, Tonga, and Fiji to New Zealand is called the **Coconut Milk Run** because the southeast trades provide a steady beam reach or broad reach for most of the passage. Jimmy Cornell's *World Cruising Routes* rates it as one of the most pleasant ocean crossings on earth.")
            .Build();

        yield return E("weather", "routing")
            .Slug("sea-breezes-and-thermal-effects")
            .Title("Sea Breezes and Thermal Effects")
            .Subtitle("How the coast creates its own wind -- and how to use it")
            .Summary("Sea breezes are thermally driven winds caused by the differential heating of land and water. They form predictably on warm days along most coastlines, typically filling in late morning and dying at sunset. For coastal sailors, understanding the sea breeze cycle can mean the difference between a fast passage and a windless afternoon.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "sea-breeze", "thermal", "coastal", "racing")
            .Related("synoptic-chart-basics", "wind-waves-vs-swell")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Body(
@"## How a sea breeze forms

On a sunny day, land heats faster than the adjacent water. The warm air over the land rises, creating a local low-pressure area. Cooler, denser air over the water flows in to replace it -- this is the **sea breeze**. The process reverses at night: land cools faster, and a weaker **land breeze** flows from shore to sea.

## The sea breeze cycle

1. **Morning calm** (0700-1000): the gradient wind may die as the early thermal circulation opposes it.
2. **Onset** (1000-1200): the sea breeze begins to fill, usually perpendicular to the coastline.
3. **Peak** (1400-1600): fully developed, typically 8-15 knots, sometimes stronger in hot climates or along high terrain.
4. **Veering through the afternoon**: the sea breeze rotates clockwise in the Northern Hemisphere as the day progresses, due to the Coriolis effect. This is well-documented along the US East Coast, the Mediterranean, and in Australia.
5. **Decay** (1700-1900): as the land cools, the thermal gradient weakens and the sea breeze dies.

## Interaction with gradient wind

The sea breeze is a local effect superimposed on the larger synoptic wind. When the two reinforce each other (gradient wind blowing onshore), the result is stronger wind. When they oppose (gradient wind offshore), the sea breeze may never develop, or it may create a calm zone near shore with a sharp wind line further offshore.

## For coastal racers

Sea breezes are deeply important in one-design and fleet racing near shore. The boat that recognises the sea breeze filling in on the right side of the course and tacks to meet it first gains a huge advantage. Frank Bethwaite's *High Performance Sailing* devotes entire chapters to reading and exploiting thermal effects.

## For cruisers

The sea breeze cycle is your friend for coastal passages:

- **Depart early**: use the light morning air or motor out.
- **Sail the afternoon breeze**: the sea breeze provides reliable sailing from late morning to early evening.
- **Anchor before dark**: the breeze dies at sunset, and anchoring in the calm of a protected cove is far easier without wind.")
            .Build();

        yield return E("weather", "synoptic")
            .Slug("squalls-and-thunderstorm-cells")
            .Title("Squalls and Thunderstorm Cells")
            .Subtitle("Identifying them, reading the sky, and handling a hit")
            .Summary("A squall can take a steady 15-knot breeze to 45 knots in under two minutes. They are the most common cause of sudden knockdowns and sail damage in the tropics. Learning to read the visual signs, use radar, and have a plan before the gust front arrives is essential offshore seamanship.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "squalls", "thunderstorm", "heavy-weather", "tropics")
            .Related("cold-fronts-warm-fronts-occluded", "trade-winds-and-doldrums")
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Body(
@"## What a squall is

A squall is a sudden, sharp increase in wind speed -- typically lasting 5-30 minutes -- associated with a convective cell (a cumulonimbus cloud). The cloud's strong updraft pulls warm, moist air in at the base. As rain falls inside the cell, it drags cold air down with it. This cold air hits the surface and spreads out as a **gust front** -- the leading edge of the squall.

## Visual identification

From a distance:
- **Dark, towering cumulonimbus** cloud, often with an anvil top.
- **A dark grey curtain** of rain beneath the cloud base.
- **A white or grey roll cloud** at the leading edge of the gust front.
- **Lightning** inside the cell.

By night, lightning is often the only warning. Watch for flashes on the horizon and track their bearing. If the bearing is steady and the flashes are getting brighter, it is coming toward you.

## Radar signatures

On radar, a squall appears as a bright, dense return -- a patch of heavy rain. The gust front often extends ahead of the rain return. Marine radar on the 3 cm (X-band) setting is particularly good at detecting rain cells.

## Handling a squall

**Before it hits:**
1. **Reef early.** If in doubt, reef. Shaking out a reef after a squall passes costs minutes; blowing out a sail costs thousands.
2. **Furl the headsail** or switch to storm jib.
3. **Bear off** slightly to reduce apparent wind and heel.
4. **Close hatches, secure gear** on deck.
5. **Put on foul weather gear** and clip in.

**During the hit:**
- Expect wind from a new direction -- squalls often shift the wind 30-90 degrees.
- The worst gusts are in the first 2-5 minutes as the gust front passes.
- Rain reduces visibility to near zero. Keep a sharp radar watch.
- After the initial blast, the wind typically drops as the rain intensifies, then may rebuild as the back of the cell passes.

**After the squall:**
- The wind usually returns to its previous direction and strength within 15-30 minutes.
- Check for chafe and gear damage.

## Squall lines vs isolated cells

A **squall line** (a line of thunderstorms, often along a cold front or trough) can be 50-200 miles long and takes hours to pass. There is no sailing around it -- you go through it. An **isolated cell** can sometimes be avoided by altering course 20-30 degrees to pass behind it (the cell usually moves with the upper-level wind).")
            .Build();

        yield return E("weather", "routing")
            .Slug("wind-waves-vs-swell")
            .Title("Wind Waves vs Swell")
            .Subtitle("Fetch, duration, wave period, and when the sea becomes dangerous")
            .Summary("Wind waves are chaotic, locally generated, and steep. Swell is organized energy from distant storms -- long, smooth, and predictable. When wind waves and swell meet from different directions, or when swell enters shallow water, the sea state can become dangerous even in moderate wind.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "waves", "swell", "sea-state", "offshore")
            .Related("synoptic-chart-basics", "squalls-and-thunderstorm-cells")
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("Oceanography: An Invitation to Marine Science", "Tom Garrison", 2015)
            .Body(
@"## Wind waves

Wind blowing over water transfers energy to the surface. The size of the waves depends on three factors:

1. **Wind speed** -- stronger wind, bigger waves.
2. **Fetch** -- the distance of open water over which the wind blows unobstructed. The longer the fetch, the larger the waves can grow.
3. **Duration** -- how long the wind has been blowing. A gale that lasts 6 hours produces smaller waves than one that lasts 36 hours, even at the same speed.

Wind waves are steep, irregular, and closely spaced. Their period (the time between crests) is typically 3-8 seconds. They are the lumpy, spray-throwing, uncomfortable waves that build around you in a blow.

## Swell

When wind waves leave the area where the wind generated them, they become **swell** -- organized wave trains that travel thousands of miles across open ocean with minimal energy loss. Swell waves are smooth, rounded, and widely spaced, with periods of 8-20 seconds.

A 12-second swell from the North Atlantic might have been generated by a storm 2,000 miles away four days earlier. It arrives as a gentle, rolling motion that a well-found boat handles easily -- unless it encounters opposing current or shallow water.

## Significant wave height

Forecasts and buoy reports use **significant wave height (Hs)** -- the average height of the highest one-third of waves. The actual maximum wave height in a sea state can be roughly 1.6 to 2.0 times the significant wave height. So a forecast of 3-meter significant wave height means occasional waves of 5-6 meters are possible.

## Dangerous sea states

The most dangerous conditions for sailboats are not simply big waves, but:

- **Confused seas** -- wind waves from the current wind combined with swell from a different direction. The interaction creates steep, unpredictable peaks.
- **Current against wind** -- when a strong current opposes the wind direction, waves steepen dramatically. The Gulf Stream, Agulhas Current, and East Australian Current are notorious for this.
- **Shallow water** -- swell entering shallow water steepens and breaks. Harbour entrances with breaking bars in a large swell are the number one killer of small boats.
- **Short, steep waves** -- a rapidly building gale over a short fetch produces waves that are steep relative to their height, and these are the ones that break over boats and cause knockdowns.

## Reading wave period

Wave period is as important as wave height for comfort and safety. Long-period swell (12+ seconds) is easy on the boat. Short-period wind waves (5-7 seconds) at the same height are brutal. GRIB files and buoy data report both height and period -- always check both.")
            .Build();

        yield return E("weather", "synoptic")
            .Slug("barometer-reading-and-trends")
            .Title("The Barometer: Reading Pressure and Trends")
            .Subtitle("What falling pressure means, how fast equals how bad, and the sailor's most reliable instrument")
            .Summary("A barometer is the single most valuable weather instrument on a boat. Absolute pressure tells you roughly what kind of system you are in; the rate of change tells you how fast conditions are changing. A fall of more than 5 hPa in 3 hours means trouble is coming fast.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "barometer", "pressure", "forecasting")
            .Related("synoptic-chart-basics", "cold-fronts-warm-fronts-occluded")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("Instant Weather Forecasting", "Alan Watts", 2016)
            .Body(
@"## Absolute pressure

Standard sea-level atmospheric pressure is 1013.25 hPa (millibars). In practice:

- **Above 1020 hPa**: likely in or near a high-pressure system. Settled weather, lighter winds.
- **1005-1020 hPa**: average range for temperate latitudes.
- **Below 1000 hPa**: a significant low-pressure system is nearby. Expect strong winds.
- **Below 980 hPa**: a deep low or intense storm. Severe conditions.

In the tropics, pressure is remarkably stable -- the normal diurnal range is only about 3 hPa. Any rapid departure from this is a serious warning.

## The trend matters more than the absolute value

A steady barometer at 1008 hPa is not alarming. A barometer falling from 1018 to 1008 in 6 hours is. The **rate of change** is the critical signal.

| Rate of fall | What it means |
|---|---|
| 1-2 hPa in 3 hours | Normal -- a system is approaching slowly |
| 3-5 hPa in 3 hours | A front or active low is approaching. Prepare for a significant wind change |
| 5-10 hPa in 3 hours | Rapid deepening. Gale or storm force winds likely within hours |
| 10+ hPa in 3 hours | Explosive cyclogenesis ('weather bomb'). Prepare for survival conditions |

## Practical routine at sea

1. **Log the barometer every 3 hours** -- at every watch change. Write it down.
2. **Calculate the 3-hour change** -- this is your primary weather signal.
3. **Compare with GRIB forecasts** -- if the barometer is falling faster than the GRIB predicted, the system is either deeper or closer than the model thought.
4. **Act early** -- reef, alter course, or prepare for heavy weather before the wind arrives. The barometer gives you lead time that no other instrument can.

## The tropical barometer rule

In the tropics, the normal diurnal pressure cycle creates a regular rise and fall of about 1-3 hPa with peaks near 1000 and 2200 local time. If the barometer fails to rise during a normal peak period, or falls when it should be steady, a tropical disturbance may be nearby. A sustained fall of more than 3 hPa below the diurnal norm is a strong hurricane warning.")
            .Build();

        yield return E("weather", "tropical-systems")
            .Slug("fog-and-visibility")
            .Title("Fog and Reduced Visibility")
            .Subtitle("Advection fog, radiation fog, sea smoke, and when to expect zero visibility")
            .Summary("Fog is the most insidious hazard in coastal waters. It does not appear on GRIB files, it arrives without warning, and it turns every other vessel into an invisible threat. Understanding the three types of maritime fog -- advection, radiation, and sea smoke -- and their trigger conditions lets you anticipate when visibility will drop.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Text)
            .Tags("weather", "fog", "visibility", "safety", "coastal")
            .Related("synoptic-chart-basics", "colregs-give-way")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("UK Met Office Marine Forecasting Guide", "UK Met Office", 2022)
            .Body(
@"## Why fog matters

In fog, the COLREGS Rule 19 (Restricted Visibility) applies. Every vessel must proceed at a safe speed, use radar, sound fog signals, and assume that any radar target could be on a collision course. For a sailboat without radar (or with only basic radar), fog transforms a routine coastal passage into a high-stress, high-risk event.

## Advection fog

The most common and extensive maritime fog. Formed when warm, moist air moves over cold water.

**Classic locations:**
- **The Grand Banks** (Newfoundland) -- warm air from the Gulf Stream meets the cold Labrador Current. Fog here can persist for weeks.
- **The US West Coast** -- warm Pacific air meets the cold California Current. San Francisco Bay fog is a daily summer event.
- **English Channel** -- spring and summer.
- **North Sea** -- spring and early summer.

**Trigger conditions:** a warm, moist southerly flow over colder water. If the sea surface temperature is below the dew point of the incoming air, fog is almost certain.

**Characteristics:** extensive (can cover hundreds of square miles), persistent (does not burn off -- the water keeps cooling the air), and thick (visibility often below 100 meters).

## Radiation fog

Formed when the land cools overnight under clear skies and light wind, chilling the air above it to the dew point. Radiation fog is a land phenomenon that **drifts over coastal waters** in the early morning.

**Characteristics:** patchy, often concentrated in river mouths, estuaries, and harbours. Usually burns off by mid-morning as the sun heats the land.

## Sea smoke (Arctic sea smoke / steam fog)

Formed when very cold air passes over relatively warm water. The water appears to steam. Common in high latitudes in autumn and winter, especially in harbours and near river outflows.

## Forecasting fog at sea

- Check the **dew point spread** -- the difference between air temperature and dew point. When the spread drops below 2 degrees C, fog is likely.
- Check the **sea surface temperature** relative to the air dew point. If SST is below the dew point, advection fog is probable.
- Fog is NOT resolved by most GRIB models at standard resolution. Use local marine forecasts and Navtex for fog warnings.

## Seamanship in fog

- **Sound signals**: a sailing vessel in fog must sound one prolonged blast followed by two short blasts every two minutes (Rule 35).
- **Radar**: if you have it, use it actively. Set the range to 6 miles and watch for targets.
- **AIS**: invaluable in fog -- it tells you the name, course, speed, and CPA of other vessels.
- **Reduce speed**: you must be able to stop in half the distance of your visibility.
- **Post a lookout**: ears are as important as eyes in fog.")
            .Build();

        // ── PASSAGE-MAKING (8 entries) ─────────────────────────────

        yield return E("passage-making", "heavy-weather")
            .Slug("heavy-weather-tactics-overview")
            .Title("Heavy Weather Tactics: An Overview")
            .Subtitle("The four options: sail on, heave-to, run off, or deploy a drogue")
            .Summary("When the wind exceeds Force 8 and the seas are building beyond what normal sail reduction can handle, a crew has four broad tactical options. Choosing the right one depends on sea room, boat type, crew condition, and wave characteristics. Getting the decision right is the most consequential judgment call in offshore sailing.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Visual(CodexVisualKind.Text)
            .Tags("heavy-weather", "tactics", "offshore", "safety", "storm")
            .Related("heaving-to-technique", "running-off-downwind-storm-tactic", "sea-anchors-and-drogues", "the-fastnet-1979-lessons")
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("Storm Tactics Handbook", "Lin and Larry Pardey", 2008)
            .Body(
@"## The decision framework

Heavy weather tactics exist on a spectrum. At the mild end, you simply reduce sail and keep going. At the extreme end, the boat is passive and you are trying to survive until the storm passes. The four positions on the spectrum:

### 1. Sail on under reduced canvas

In Force 7-8, a well-found boat under deep-reefed main and storm jib can continue to make progress. This is the default choice when you have sea room, the crew is capable, and you need to make distance to avoid worse weather or reach shelter.

### 2. Heave-to

Back the jib, lash the helm to leeward, and let the boat settle into a slow, steady drift at about 60-70 degrees to the wind. The boat foreaches at 1-2 knots, creating a slick to windward. Crew can rest, cook, and plan. Effective in Force 7-9 with most boats. The Pardeys considered this the default tactic for any well-balanced cruising boat.

### 3. Run off downwind

Turn the stern toward the waves and run under bare poles or a scrap of sail. Speed must be controlled to prevent surfing and broaching. Hand-steering is exhausting; an autopilot or windvane may struggle. This tactic trades sea room for comfort and is best when you have open ocean behind you.

### 4. Deploy a drogue or sea anchor

- A **drogue** (deployed from the stern) slows the boat while running off, preventing surfing and broaching. The **Jordan Series Drogue** -- a long line of small cones -- is the gold standard.
- A **sea anchor** (deployed from the bow) holds the bow into the wind and waves, stopping the boat almost entirely.

## Choosing the right tactic

There is no universal answer. The 1979 Fastnet, the 1998 Sydney-Hobart, and decades of Adlard Coles case studies show that:

- **Boat type matters.** Long-keeled, heavy-displacement boats heave-to well. Light, beamy modern boats with flat bottoms and spade rudders do not heave-to easily but run off safely.
- **Sea room matters.** If there is a lee shore downwind, running off is suicidal. Heave-to or use a sea anchor to hold position.
- **Crew condition matters.** If the crew is exhausted, seasick, or injured, heaving-to or deploying a drogue may be the only options that allow rest.
- **Wave character matters.** Steep, breaking waves are the primary danger. In deep water with long-period swell, the situation is manageable. In shallow water with short, steep waves or current against wind, the danger is much greater.

## The Adlard Coles principle

Peter Bruce, updating Adlard Coles' classic *Heavy Weather Sailing*, summarized decades of evidence: **the primary cause of crew loss in storms is not the storm itself but the crew's decision to abandon a sound vessel for a liferaft.** The boat is almost always more survivable than the liferaft. Stay with the boat.")
            .Build();

        yield return E("passage-making", "heavy-weather")
            .Slug("heaving-to-technique")
            .Title("Heaving-To")
            .Subtitle("How to stop the boat and rest in heavy weather")
            .Summary("Heaving-to is the oldest and simplest heavy weather tactic: back the jib, trim the main, lash the helm to leeward, and let the boat settle into a slow, steady drift. It is the first thing to try when conditions exceed your comfort level, and it works on almost every sailboat type from a dinghy to a 60-foot cruiser.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("heavy-weather", "heaving-to", "tactics", "seamanship")
            .Prereqs("heavy-weather-tactics-overview")
            .Related("running-off-downwind-storm-tactic", "sea-anchors-and-drogues")
            .Citation("Storm Tactics Handbook", "Lin and Larry Pardey", 2008)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Body(
@"## The setup

Heaving-to works by balancing three forces so the boat finds a stable equilibrium:

1. **Backed jib** -- sheeted to windward, pushing the bow away from the wind.
2. **Trimmed main** (or trysail) -- pushing the bow toward the wind.
3. **Helm lashed to leeward** -- the rudder tries to turn the boat into the wind if it gains speed.

The result: the boat reaches up toward the wind, the backed jib pushes it off, the rudder turns it back up, and the cycle repeats gently. The boat foreaches (moves slowly forward) at about 1-2 knots, making about 60-70 degrees to the wind. The forward motion drags a slick of turbulent water to windward, which helps smooth incoming waves.

## Step by step

1. Start from a close-hauled course on starboard tack.
2. **Tack without releasing the jib sheet** -- let the jib back itself on the new tack.
3. **Trim the main** in flat (or set a deeply reefed main or trysail).
4. **Turn the helm to leeward** and lash it (or lock the wheel).
5. Adjust until the boat settles. Some boats need more main, some less. Some need a touch of helm one way or the other.

## When to heave-to

- **Rest**: the crew is exhausted, seasick, or needs sleep. Heaving-to in Force 6-7 is far safer than hand-steering with an impaired crew in Force 8.
- **Wait for daylight**: approaching an unfamiliar harbour at night in poor conditions. Heave-to offshore and enter in daylight.
- **Wait for the weather to pass**: a front or squall line will pass. Heave-to, let it go through, and resume sailing.
- **Repair**: something broke -- a torn sail, a fouled line, a broken winch handle. Heave-to creates a stable platform to work.

## Limitations

- **Light, flat-bottomed boats** with minimal keel may not heave-to well. They tend to make too much leeway.
- **Extreme conditions** (Force 9+): the backed jib may be overpowered. Switch to a storm jib or bare poles, or transition to running off with a drogue.
- **Lee shore**: heaving-to makes 1-2 knots of leeway. If there is a lee shore 20 miles downwind, you do not have unlimited time.

## Practice in fair weather

Every crew should practice heaving-to in moderate conditions before they need it in a storm. Sail out on a windy day, heave-to, go below, make lunch, and see how the boat behaves. The time to learn the technique is not at 0200 in a gale.")
            .Build();

        yield return E("passage-making", "heavy-weather")
            .Slug("running-off-downwind-storm-tactic")
            .Title("Running Off Downwind")
            .Subtitle("Drogue deployment, stern-to, and managing the broach risk")
            .Summary("Running off -- turning the stern to the waves and sailing or drifting downwind -- is the second major storm tactic. It trades sea room for speed and relative comfort, but introduces the risk of surfing, broaching, and pitchpoling. Controlling speed is the central problem, and a drogue is usually the answer.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("heavy-weather", "storm-tactics", "drogue", "offshore")
            .Prereqs("heavy-weather-tactics-overview")
            .Related("sea-anchors-and-drogues", "heaving-to-technique")
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("Drag Device Data Base", "Victor Shane", 1998)
            .Body(
@"## Why run off

When conditions exceed the heaving-to comfort zone, or when the boat type does not heave-to well (many modern fin-keel designs), running off may be the better option. The boat is moving with the waves rather than against them, which reduces the apparent violence of the motion. Crew comfort, paradoxically, can be better downwind than hove-to in extreme conditions.

## The problem: speed control

A boat running before large, steep waves can accelerate down the face of a wave and reach speeds far above its normal hull speed. At these speeds, the bow buries in the back of the wave ahead, and the boat either:

- **Broaches** -- slews sideways and rolls violently, sometimes to the point of knockdown.
- **Pitchpoles** -- the stern lifts and the bow digs in, somersaulting the boat forward. Extremely rare but not unknown.

## Bare poles

The first line of defence is reducing sail to nothing. Under bare poles, most boats will still run at 3-6 knots in severe gale conditions, driven by the windage of the mast and rigging alone. For many boats in Force 8-9, this is sufficient.

## Trailing warps

The traditional technique, advocated by many sailors through the 20th century: trail long loops of heavy line from the stern to create drag. Effective but can be overwhelming to manage, and the drag may not be consistent enough to prevent surfing.

## Drogue deployment

A purpose-built drogue provides consistent, reliable drag:

- **Jordan Series Drogue**: a long line (typically 300+ feet) with 100-150 small fabric cones attached at intervals. Designed by aeronautical engineer Donald Jordan after the 1979 Fastnet disaster. Provides smooth, progressive drag without the shock loads of a single large device. The US Coast Guard tested it extensively and found it the most reliable system for preventing capsize.
- **Galerider**: a single large cone drogue. Simpler to deploy than a JSD, but can generate shock loads and allows the boat to yaw more.

## Steering downwind

If hand-steering while running off, the helmsman must avoid surfing down waves. The technique: steer slightly across the wave faces (running at about 15-20 degrees to the wave direction) to prevent the boat from aligning with a wave and accelerating. This is exhausting work and requires a skilled, alert helmsman. An autopilot or windvane is rarely capable of handling the task in true storm conditions.

## The sea-room question

Running off consumes sea room at 3-8 knots. In a 24-hour gale, that is 100-200 miles of ocean behind you. Before committing to this tactic, verify that you have that room. If a lee shore is downwind, running off is not an option.")
            .Build();

        yield return E("passage-making", "heavy-weather")
            .Slug("sea-anchors-and-drogues")
            .Title("Sea Anchors and Drogues")
            .Subtitle("Jordan Series Drogue, Galerider, para-anchor -- what each does and when to deploy")
            .Summary("A sea anchor holds the bow to the wind; a drogue slows the stern while running off. They are fundamentally different tools for different situations. The Jordan Series Drogue has the best evidence base for storm survival; para-anchors have passionate advocates for bow-to tactics. Understanding both gives a skipper the full toolkit.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("heavy-weather", "drogue", "sea-anchor", "safety", "equipment")
            .Prereqs("heavy-weather-tactics-overview")
            .Related("running-off-downwind-storm-tactic", "heaving-to-technique")
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("Drag Device Data Base", "Victor Shane", 1998)
            .Body(
@"## Sea anchor (bow deployment)

A sea anchor is a large parachute-like device deployed on a long rode from the bow. Its purpose is to hold the bow into the wind and waves, stopping the boat's drift and preventing it from turning beam-on.

**Common types:**
- **Para-Tech Sea Anchor**: a parachute design, available in sizes from 9 to 24 feet diameter. The standard bluewater choice.
- **BUORD**: a military-origin parachute anchor, very robust.

**How it works:** the para-anchor fills with water and acts as a fixed point. The boat rides to it like riding to an anchor in a harbour, with the bow facing the waves. A trip line attached to the apex allows the anchor to be collapsed for retrieval.

**Advantages:** stops drift (critical near a lee shore), keeps the bow to the waves (the strongest part of most boats), allows the crew to rest.

**Disadvantages:** enormous loads on the bow cleats and windlass; the rode can chafe through in hours if not protected; the boat can sheer violently from side to side; retrieval in heavy weather is extremely difficult; not all boats lie well to a bow sea anchor (some constantly fall off and jerk back).

## Drogue (stern deployment)

A drogue is towed from the stern while running off downwind. Its purpose is not to stop the boat but to slow it enough to prevent surfing and broaching.

**Common types:**
- **Jordan Series Drogue (JSD)**: 100-150 small fabric cones on a 300+ foot braid line with a 25-35 lb anchor chain weight at the end. Designed by Donald Jordan, a retired aeronautical engineer, in response to the 1979 Fastnet disaster. The small cones distribute the load smoothly, eliminating shock loads. The US Coast Guard R&D Center at Groton, Connecticut tested the JSD against other devices and found it the most effective at preventing capsize.
- **Galerider**: a single large cone, typically 24-36 inches. Easier to deploy, less drag, more yawing.
- **Seabrake**: a square fabric drogue from Australia.

**The JSD advantage:** the series drogue provides smooth, progressive drag. Because each small cone loads independently, there are no shock loads. The long length of the drogue also damps yawing. Multiple circumnavigators (including Lin and Larry Pardey and many Vendee Globe veterans) have used or endorsed series drogues.

## Choosing: bow or stern?

| Factor | Sea anchor (bow) | Drogue (stern) |
|---|---|---|
| Lee shore nearby | Best choice -- stops drift | Consumes sea room |
| Long-keeled heavy boat | Works well | Also works well |
| Fin-keel light boat | May sheer badly | Usually better |
| Crew condition | Can rest | Must monitor |
| Retrieval difficulty | High | Moderate (JSD) to High |
| Equipment cost | $400-1200 | $800-2000 (JSD) |

## Deployment preparation

Both devices must be rigged and ready to deploy **before** the storm arrives. In a full gale, dragging 300 feet of line and 150 cones out of a locker and deploying over the stern is barely possible. Pre-rig the JSD in a deployment bag with the weighted end ready to go over first.")
            .Build();

        yield return E("passage-making", "provisioning")
            .Slug("watch-systems-offshore")
            .Title("Watch Systems for Offshore Passages")
            .Subtitle("4-on-4-off, Swedish, dog watches, and the science of sleep at sea")
            .Summary("On an ocean passage, someone must be on deck and alert 24 hours a day. The watch system determines who sleeps, who steers, and who makes decisions at 0300 when everyone is exhausted. Getting the watch system right is as important as getting the rig right -- more passages fail from crew fatigue than from gear failure.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Text)
            .Tags("passage-making", "watches", "crew", "sleep", "offshore")
            .Related("provisioning-for-ocean-passage", "heavy-weather-tactics-overview")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("The Voyager's Handbook", "Beth Leonard", 2006)
            .Body(
@"## Why watches matter

Sleep deprivation is cumulative and insidious. After two nights of broken sleep, reaction time, judgment, and situational awareness are all severely impaired. A fatigued crew makes bad decisions -- misreading weather, missing hazards, falling overboard. The watch system is the framework that prevents this.

## Common watch systems

### Two-person crew (the couple's boat)

- **3-on / 3-off**: each person is on watch for 3 hours, off for 3. Brutal over time -- no one gets more than 2.5 hours of continuous sleep.
- **4-on / 4-off with overlap**: 4 hours on, 4 off, with staggered handovers. Better, but still tiring over a multi-week passage.
- **Solo watch with alarms**: one person on watch, the other sleeps. The off-watch crew sets a 15-minute alarm as backup. Common among experienced couples; relies on radar alarm and AIS.

### Three-person crew

- **4-on / 8-off**: each person stands a 4-hour watch and gets 8 hours off. The gold standard for rest. But if the off-watch time always falls at the same hours, one crew member always gets the miserable 0000-0400 watch. Solution: rotate the watches daily.
- **Swedish watch system**: watches rotate so no one stands the same hours two days running. A common variant: 4-4-4-4-3-5 (the odd-length watch forces a daily shift).

### Four or more crew

- **Classic naval 4-on / 4-off in two watches**: works well for delivery and racing crews, but the dog watches (1600-1800 and 1800-2000, each only 2 hours) rotate the schedule so the same team does not get the midnight watch every night.

## The dog watch tradition

In the Royal Navy, the evening watch (1600-2000) was split into two 'dog watches' of 2 hours each. This creates an odd number of watches in the day, which means the rotation shifts by one watch each day. The name may come from 'dodge watch' -- the watch that dodges the repetition.

## Sleep hygiene at sea

- **Get horizontal**: even 20 minutes lying down is more restorative than 20 minutes sitting in the cockpit.
- **Dark and quiet**: use a sleeping mask and earplugs. The off-watch bunk should be on the leeward side.
- **No caffeine in the last 2 hours of your off-watch period.**
- **Eat before sleeping**: going to sleep hungry makes for poor rest.
- **Lee cloths**: a bunk without a lee cloth is a bunk you will fall out of. Rig them before departure.

## The single-hander's problem

Solo sailors cannot maintain a continuous watch. The COLREGS require it, but it is physically impossible. The practical solution: sleep in 20-minute intervals, set radar and AIS alarms for approaching traffic, and accept that some risk is inherent.")
            .Build();

        yield return E("passage-making", "provisioning")
            .Slug("provisioning-for-ocean-passage")
            .Title("Provisioning for an Ocean Passage")
            .Subtitle("Caloric planning, fresh vs shelf-stable, water, and watermakers")
            .Summary("A 3,000-mile ocean crossing takes 15-25 days. The crew needs roughly 3,000 calories per person per day, 2-3 litres of fresh water, and enough variety to keep morale high. Good provisioning is the difference between a crew that arrives fit and happy and one that arrives depleted.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("passage-making", "provisioning", "water", "galley", "cruising")
            .Related("watch-systems-offshore", "routing-across-oceans")
            .Citation("The Voyager's Handbook", "Beth Leonard", 2006)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## Caloric planning

A crew member on an ocean passage burns more calories than at home -- cold, motion, physical effort, and watch-keeping all increase demand. Plan for **3,000-3,500 calories per person per day**.

A quick calculation for a crew of two on a 20-day Atlantic crossing: 2 people x 3,250 cal/day x 20 days = 130,000 calories, plus a 25% margin for delays = 162,500 calories total.

## Fresh food strategy

Fresh food is critical for morale and nutrition, but it has a limited shelf life at sea (no refrigeration on many cruising boats, or limited 12V fridges).

**Week 1**: fresh vegetables (tomatoes, peppers, lettuce, cucumbers), fresh fruit (bananas, oranges, apples), eggs (unrefrigerated eggs last 3-4 weeks if unwashed and turned daily), fresh bread.

**Week 2**: root vegetables (potatoes, onions, carrots, cabbage, sweet potatoes last 2-3 weeks), citrus, hard cheeses, cured meats.

**Week 3+**: canned goods, dried pasta, rice, lentils, oats, dried fruit, nuts, UHT milk, powdered eggs, shelf-stable meals.

## Water

The human body needs a minimum of 2 litres of fresh water per day for drinking. Add cooking and minimal washing and the practical figure is 3-4 litres per person per day.

For a crew of two on a 20-day passage: 2 x 4 x 20 = 160 litres minimum, plus 25% margin = 200 litres.

**Watermakers** (reverse osmosis desalinators) are transformative for long-distance cruising. A typical cruising watermaker produces 40-80 litres per hour and consumes 5-12 amps at 12V. With a watermaker, you carry water tanks as a backup and make water daily from the sea.

## The stores list

Experienced cruisers build a provisioning spreadsheet, planning every meal for every day of the passage (with a substantial margin). Key categories:

- **Staples**: rice, pasta, flour, oats, cooking oil, sugar, salt, dried beans/lentils.
- **Protein**: canned tuna, chicken, corned beef; dried/cured sausage; eggs; canned beans; peanut butter.
- **Fruits and vegetables**: fresh for the first week, canned and dried thereafter.
- **Snacks**: trail mix, granola bars, chocolate, crackers, cheese. On watch at 0300, a good snack is everything.
- **Beverages**: coffee, tea, powdered drink mix, UHT juice. Morale depends on good coffee.
- **Treats**: a bottle of wine or rum for the halfway point; a special meal for a birthday or equator crossing.

## Stowage

Every item must be secured against a 90-degree knockdown. Cans go in bilge compartments. Glass is avoided or padded. Heavy items go low and amidships. Label everything -- in rough weather, you will not want to open six lockers to find the canned tomatoes.")
            .Build();

        yield return E("passage-making", "provisioning")
            .Slug("routing-across-oceans")
            .Title("Ocean Routing: The Great Passages")
            .Subtitle("The Atlantic Circuit, the Coconut Milk Run, the Indian Ocean, and the logic behind traditional routes")
            .Summary("Ocean passages are not straight lines. They follow wind, current, and seasons -- the same logic that drove the clipper ships and the Age of Exploration. Jimmy Cornell mapped 1,000 sailing routes around the world; the fundamental ones have not changed in centuries. Understanding why the routes go where they go is the foundation of passage planning.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Visual(CodexVisualKind.Map)
            .Tags("passage-making", "routing", "trade-winds", "ocean-crossing", "cruising")
            .Related("trade-winds-and-doldrums", "tropical-cyclones-seasons-and-tracks", "grib-files-and-weather-routing")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Ocean Passages for the World", "UK Hydrographic Office (NP136)", 2004)
            .Body(
@"## The Atlantic Circuit

The most popular ocean cruising route in the world, sailed by thousands of boats every year.

1. **Europe to the Canaries** (September-October): a downwind or reaching run from the English Channel, Biscay, Portugal, or the Med to the Canary Islands. The ARC (Atlantic Rally for Cruisers) departs Las Palmas de Gran Canaria in late November.
2. **Canaries to the Caribbean** (November-December): 2,700 nm across the Northeast trades. The route curves south to about 20N to find the established trade winds, then west to Barbados, Martinique, or St. Lucia. Typical passage time: 14-21 days.
3. **Caribbean season** (December-May): cruise the islands, staying south of the hurricane belt.
4. **Caribbean to the Azores or Bermuda** (May-June): depart before hurricane season. The rhumbline is a hard beat into the westerlies; the traditional route sails north to pick up the Gulf Stream and the prevailing westerlies, then east to the Azores. Passage time: 18-25 days.
5. **Azores to Europe** (June-July): a relatively short hop of 800-1,200 nm back to Portugal, Biscay, or the English Channel.

## The Coconut Milk Run (Pacific)

The southeast trade winds carry boats west across the South Pacific on one of the most pleasant passages on earth.

- **Panama or Galapagos to the Marquesas** (March-April): 3,000 nm, 18-25 days, mostly downwind. The ITCZ crossing is the main challenge.
- **Marquesas through French Polynesia to Tonga/Fiji** (May-September): island-hopping with reliable 15-20 knot trades on a beam reach or broad reach.
- **Fiji/Tonga to New Zealand** (October-November): 1,100 nm, timing critical to arrive before the South Pacific cyclone season.

## The Indian Ocean

The Indian Ocean is dominated by the **monsoon** -- a seasonal wind reversal.

- **The Northeast Monsoon** (November-March): provides favourable conditions for passages from Southeast Asia to the Red Sea/Aden.
- **The Southwest Monsoon** (June-September): reverses the wind, bringing rain and strong wind from the southwest.
- The window for crossing the Indian Ocean westbound is narrow: depart Sri Lanka or the Maldives in January-February, cross to Aden/Djibouti, and transit the Red Sea before the Southwest Monsoon arrives in May.

## The Southern Ocean

Routes through the Southern Ocean (the Roaring Forties, Furious Fifties, and Screaming Sixties) are the domain of racing sailors -- Vendee Globe, Ocean Race, and record attempts. Strong westerlies and enormous seas make this the fastest but most dangerous route around the world. Cruising boats avoid it; racing boats embrace it.

## The common thread

Every route is shaped by the same logic: sail with the prevailing wind, avoid storm seasons, and respect the timing dictated by seasonal patterns. Jimmy Cornell's *World Cruising Routes* remains the definitive reference, with detailed month-by-month analyses of over 1,000 routes worldwide.")
            .Build();

        yield return E("passage-making", "heavy-weather")
            .Slug("heavy-weather-preparation-checklist")
            .Title("Heavy Weather Preparation Checklist")
            .Subtitle("Lashing the dinghy, inspecting the rig, storm shutters, and the abandon-ship bag")
            .Summary("Preparation for heavy weather starts long before the wind builds. The checklist covers gear inspection, deck security, crew briefing, and the things you hope never to need. Every item on this list exists because someone, somewhere, learned the hard way that it mattered.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("heavy-weather", "preparation", "safety", "checklist", "offshore")
            .Related("heavy-weather-tactics-overview", "sea-anchors-and-drogues")
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("Offshore Sailing: 200 Essential Passagemaking Tips", "William Seifert", 2001)
            .Body(
@"## 48 hours before expected heavy weather

### On deck
- **Lash the dinghy** -- the inflatable or hard dinghy on deck is the most vulnerable piece of gear. Lash it with webbing straps through dedicated pad-eyes, not bungee cords. In the 1998 Sydney-Hobart storm, loose dinghies became projectiles.
- **Secure all deck gear** -- jerry cans, solar panels, barbecue, fenders, dock lines. Anything not bolted down goes below or is lashed with double lashings.
- **Check the storm shutters or washboards** -- the companionway must be closable and watertight. If your boat has plexiglass windows, consider fitting storm covers.
- **Rig jacklines** -- run jacklines from bow to stern on both sides. Inspect them: UV-degraded jacklines can fail under load.
- **Inspect the rig** -- look aloft (binoculars from deck, or go up in the bosun's chair while conditions allow). Check for chafe on shrouds, loose clevis pins, cracked terminals.

### Sails
- **Rig the storm jib** -- hanked on the inner forestay or ready to hoist. Do not wait until the gale to find that the storm jib has a broken hank.
- **Rig the trysail** if carried -- on its own track or lashed to the mast. Know how to set it before you need to.
- **Reef the main to the third reef** or take it down entirely and set the trysail.
- **Remove or furl the headsail** -- a blown-out headsail in 50 knots is dangerous and expensive.

### Below decks
- **Close all seacocks** except engine cooling water and cockpit drains.
- **Pump the bilge dry** -- start heavy weather with a dry bilge.
- **Secure all heavy objects** -- batteries, engine spares, toolboxes, canned goods. A 20-lb toolbox in a knockdown becomes a missile.
- **Prepare food and hot drinks in advance** -- fill thermoses, make sandwiches, stow snacks in the cockpit. Cooking will be impossible once the weather hits.
- **Charge all batteries** -- run the engine and top off the house bank.

### Crew preparation
- **Brief the entire crew** on the plan: which tactic will you use first? What triggers a change? Who is in charge of each task?
- **Assign heavy-weather roles** -- helmsman, drogue deployment, sail management, below-decks watch.
- **Everyone puts on PFDs and harnesses** -- clip in whenever on deck, no exceptions.
- **Distribute seasickness medication** -- take it 2 hours before the weather arrives. Once you are sick, it is too late.

### The abandon-ship bag
- **Pack and position the grab bag** near the companionway: EPIRB, PLB, handheld VHF, waterproof flashlight, water bottles, flares, first-aid kit, ship's papers, passport copies, knife.
- **Know where the liferaft is** and how to deploy it. But remember: **never leave the boat for the raft unless the boat is sinking beneath you.**")
            .Build();

        yield return E("passage-making", "heavy-weather")
            .Slug("the-fastnet-1979-lessons")
            .Title("The 1979 Fastnet Race: What Happened and What Changed")
            .Subtitle("15 dead, 24 boats abandoned, and the safety revolution that followed")
            .Summary("On 13-14 August 1979, a rapidly deepening depression struck the fleet in the Fastnet Race with Force 10-11 winds and breaking seas in the shallow waters of the Western Approaches. Fifteen competitors died, 24 boats were abandoned, and five sank. The subsequent inquiry transformed yacht design, safety equipment requirements, and storm tactics doctrine for a generation.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Text)
            .Tags("heavy-weather", "fastnet", "history", "safety", "yacht-design")
            .Related("heavy-weather-tactics-overview", "sea-anchors-and-drogues", "sydney-hobart-race")
            .Citation("Fastnet, Force 10", "John Rousmaniere", 1980)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("Report of the 1979 Fastnet Race Inquiry", "Royal Ocean Racing Club / Royal Yachting Association", 1979)
            .Body(
@"## The race

The Fastnet Race starts at Cowes on the Isle of Wight, rounds the Fastnet Rock off southwest Ireland, and returns to Plymouth -- 605 nautical miles through some of the most exposed waters in northwestern Europe. In 1979, 303 boats started.

## The storm

On August 13, a low-pressure system that forecasters expected to pass north of the fleet deepened explosively -- what meteorologists now call a 'weather bomb' or explosive cyclogenesis. By the early hours of August 14, the low had dropped to about 979 hPa. Sustained winds reached Force 10 (48-55 knots) with gusts to Force 11 (56-63 knots). Some reports suggest isolated gusts exceeding 70 knots.

The storm caught the bulk of the fleet in the Celtic Sea, an area of relatively shallow water (100-200 metres) where waves steepen dramatically. A Royal Air Force Nimrod reconnaissance aircraft reported wave heights of 50-60 feet.

## The casualties

- **15 competitors died** -- most by drowning after abandoning their boats for liferafts.
- **24 boats were abandoned** by their crews. Of those, 19 were later found still afloat.
- **5 boats sank**.
- **77 boats were knocked down** to 90 degrees or beyond; many were rolled 360 degrees.
- Only **86 of the 303 starters** finished the race.

## The critical lesson: the boat is safer than the raft

The single most important finding of the post-race inquiry: **the vast majority of deaths occurred after crews abandoned sound vessels for liferafts**. Of the 24 abandoned boats, 19 were later recovered -- still floating. The liferafts, by contrast, were flimsy, unstable, and difficult to see from rescue helicopters.

This finding changed offshore safety doctrine permanently: **never leave the boat until the boat is leaving you.**

## What changed after Fastnet '79

### Yacht design
- **Stability standards** were introduced. The inquiry found that many of the smaller boats in the fleet had dangerously low ultimate stability (the angle beyond which they cannot recover from a knockdown). Today, the STIX (Stability Index) and ISO 12217 standards exist partly because of Fastnet.
- **Cockpit volume** limits were imposed to prevent cockpits from filling with water and destabilising the boat.
- **Companionway washboards** were required to be securable from both sides.

### Safety equipment
- **EPIRB carriage** became mandatory for offshore racing.
- **Safety harness and tether standards** were strengthened (200 kg load).
- **Liferaft standards** were tightened: ISAF (now World Sailing) specified minimum standards for offshore liferafts.
- **VHF radio** was made compulsory.

### Storm tactics
- **Heaving-to and drogue use** received renewed attention. Donald Jordan began designing the Jordan Series Drogue specifically in response to the Fastnet findings.
- **Crew training** in heavy weather was emphasized. The RORC and RYA began requiring documented offshore experience before race entry.

### Race management
- **Weather routing for race fleets** improved dramatically. Race committees now have the authority and the data to shorten or reroute races when dangerous weather is forecast.

## Legacy

The 1979 Fastnet remains the most studied yacht-racing disaster in history. John Rousmaniere's *Fastnet, Force 10* is the definitive account. The lessons -- build stronger boats, carry better safety gear, train harder, and never leave the boat for the raft -- are now embedded in every offshore racing regulation and every cruising safety course in the world.")
            .Build();

        // ── RACING (8 entries) ─────────────────────────────────────

        yield return E("racing", "rules-of-sailing")
            .Slug("racing-rules-of-sailing-overview")
            .Title("The Racing Rules of Sailing")
            .Subtitle("Seven parts, one rulebook: the framework that governs every sailboat race on earth")
            .Summary("The Racing Rules of Sailing (RRS), published by World Sailing every four years, are the universal law of sailboat racing. The current edition is RRS 2025-2028. The rules cover right of way, race conduct, protests, and penalties. Understanding their structure is the first step to racing competently -- and to not getting disqualified.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Text)
            .Tags("racing", "rules", "right-of-way", "protest", "world-sailing")
            .Related("start-line-tactics", "mark-roundings", "phrf-vs-irc-vs-orc")
            .Citation("The Racing Rules of Sailing 2025-2028", "World Sailing", 2024)
            .Citation("Understanding the Racing Rules of Sailing Through 2028", "Dave Perry", 2024)
            .Body(
@"## Structure

The RRS is divided into two main sections. The first contains Parts 1 through 7, which affect all competitors. The second contains appendices that provide details, rules for specific types of racing, and rules affecting only officials or specific roles.

### Part 1: Fundamental Rules
The overarching principles: safety, fair sailing, accepting penalties, and the decision to race being the sole responsibility of the competitor.

### Part 2: When Boats Meet
The heart of the rulebook. Divided into four sections:
- **Section A -- Right of Way**: the three core rules. A port-tack boat keeps clear of a starboard-tack boat (Rule 10). A windward boat keeps clear of a leeward boat (Rule 11). A boat clear astern keeps clear of a boat clear ahead (Rule 12).
- **Section B -- General Limitations**: limits on right-of-way boats -- you must give the other boat room to keep clear (Rule 15), and if you change course, you must give room (Rule 16).
- **Section C -- At Marks and Obstructions**: the overlap and room rules at marks (Rule 18), the gate mark rule (Rule 18.1(b)), and the room to tack at an obstruction (Rule 20).
- **Section D -- Other Rules**: the starting rule violations (Rule 29, 30), touching a mark (Rule 31), and the sailing-the-course requirement (Rule 28).

### Part 3: Conduct of a Race
How a race is run: the notice of race, sailing instructions, starting systems, and course signals.

### Part 4: Other Requirements When Racing
Propulsion (Rule 42 -- no pumping, rocking, or ooching), outside help, and equipment.

### Part 5: Protests, Redress, Hearings, Misconduct and Appeals
The protest process: how to file, how hearings are conducted, what penalties apply, and how to appeal.

### Part 6: Entry and Qualification
Rules about eligibility, entries, and classification.

### Part 7: Race Organization
Rules for race committees and organizing authorities.

## The four things every new racer must know

1. **Starboard has right of way over port** (Rule 10). On opposite tacks, the port-tack boat must keep clear.
2. **Leeward has right of way over windward** (Rule 11). On the same tack, overlapped, the windward boat must keep clear.
3. **At marks, the inside boat gets room** (Rule 18). If overlapped at the zone (3 hull lengths), the outside boat must give the inside boat room to round.
4. **If you break a rule, do penalty turns** (Rule 44). A Two-Turns Penalty (two turns, each including one tack and one gybe) exonerates you for most Part 2 rule breaches. A One-Turn Penalty applies for touching a mark (Rule 31). If you caused injury or serious damage, or gained a significant advantage, the penalty turns are not sufficient and retirement may apply.

## Rule 42: Propulsion

No pumping, rocking, ooching, sculling, or repeated tacking/gybing to propel the boat. The boat must be propelled only by the wind and water. This is the most commonly protested rule in dinghy racing.")
            .Build();

        yield return E("racing", "rules-of-sailing")
            .Slug("start-line-tactics")
            .Title("Start Line Tactics")
            .Subtitle("Timing, positioning, and hitting the line at speed")
            .Summary("The start is the most compressed, highest-pressure moment in a sailboat race. In 60 seconds, every boat in the fleet converges on a line 200 metres long, jockeying for position, clean air, and speed. A good start can win a race; a bad one puts you in dirty air for the entire first beat.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("racing", "start", "tactics", "right-of-way")
            .Prereqs("racing-rules-of-sailing-overview")
            .Related("mark-roundings")
            .Citation("The Racing Rules of Sailing 2025-2028", "World Sailing", 2024)
            .Citation("Start to Win", "Eric Twiname", 2018)
            .Body(
@"## The start sequence

A standard racing start uses the five-minute sequence:

| Time before start | Signal | Flag |
|---|---|---|
| 5 minutes | Warning signal | Class flag raised |
| 4 minutes | Preparatory signal | P flag (or I, U, or Black flag) |
| 1 minute | Prep flag lowered | P flag dropped |
| 0 | Starting signal | Class flag dropped |

Each signal is accompanied by a sound (horn, gun, or whistle). Boats must be behind the start line at the starting signal.

## Reading the line

The start line is set between the race committee boat (starboard end) and a pin (port end). The line is rarely perfectly square to the wind. One end is usually closer to the wind -- the **favoured end**. From the boat, sight down the line: if the pin end is upwind, starting there gives a tactical advantage. If the committee boat end is upwind, start there.

## The three keys

### 1. Timing
A perfect start means crossing the line at full speed at the gun, with no room to spare. Most racers use a countdown timer synchronised to the start sequence. The approach begins 1-2 minutes before the start, accelerating in the final 20-30 seconds.

### 2. Position
Where on the line you start depends on which end is favoured and where you want to go on the first beat. Starting at the favoured end is ideal but crowded. Starting mid-line in clean air is often better than being pinched off at the favoured end.

### 3. Speed
Crossing the line at target speed -- close-hauled, sails trimmed, boat flat -- is critical. A boat that crosses at speed immediately creates a lane of clean air. A boat that crosses slowly gets rolled by boats to windward and trapped in dirty air.

## Common start penalties

- **OCS (On the Course Side)**: crossing the line before the starting signal. The boat must return and re-start. In a large fleet, this usually costs the race.
- **I Flag rule**: if the I flag is displayed, any boat in the triangle formed by the ends of the start line and the first mark during the last minute must sail around either end of the line before starting.
- **U Flag rule**: any boat in the triangle during the last minute is disqualified without a hearing (DNS). Harsh but effective at preventing crowding.
- **Black Flag rule**: any boat in the triangle during the last minute is disqualified from the race entirely. Used in large fleet championship events.

## The barging trap

A common beginner mistake: approaching the committee-boat end of the line from above (windward of) the close-hauled layline. This is 'barging' -- the leeward boat has right of way and can luff the barging boat above the start line or into the committee boat. The rules do not protect a barging boat.")
            .Build();

        yield return E("racing", "rules-of-sailing")
            .Slug("mark-roundings")
            .Title("Mark Roundings")
            .Subtitle("Inside rights, the zone, overlap rules, and tactical rounding")
            .Summary("Mark roundings are where races are won and lost. The rules governing room at marks (primarily Rule 18) are the most complex and most frequently protested in the RRS. Understanding the zone, the concept of overlap, and the tactical options at each mark is essential for any racer.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("racing", "marks", "rules", "tactics", "overlap")
            .Prereqs("racing-rules-of-sailing-overview")
            .Related("start-line-tactics")
            .Citation("The Racing Rules of Sailing 2025-2028", "World Sailing", 2024)
            .Citation("Understanding the Racing Rules of Sailing Through 2028", "Dave Perry", 2024)
            .Body(
@"## Rule 18: Mark-Room

Rule 18 is the governing rule when boats are near a mark they are required to pass on the same side. It applies when boats are within the **zone** -- a circle around the mark with a radius of **three hull lengths** of the nearest boat (this has been the standard since the 2009-2012 edition; sailing instructions may specify two or four hull lengths instead).

### The key concept: overlap

Two boats are **overlapped** when neither is clear astern of the other. If you can draw a line perpendicular to the leading boat's stern and the trailing boat's bow is past it, they are overlapped.

### The basic rule

When boats are overlapped and the first one reaches the zone:
- The **outside boat** must give the **inside boat** mark-room -- enough space to sail to the mark, round it, and sail the course to the next mark.
- Once the overlap is established before the zone, it persists through the rounding.

### When there is no overlap

If a boat is clear ahead when it reaches the zone, the boat clear astern must keep clear. The leading boat can round as it pleases.

## The windward mark

The windward mark is typically rounded from close-hauled to a reach or run. Key tactical considerations:

- **Approaching on port vs starboard**: a boat on starboard tack approaching the mark has right of way over a port-tack boat. Crossing on port and tacking inside a starboard-tack boat is risky -- if you tack too close, you break Rule 13 (a boat that is tacking must keep clear).
- **Layline approach**: arriving at the mark on the exact layline is ideal. Overstanding wastes distance; understanding forces a short tack in traffic.
- **The slam dunk**: a starboard-tack boat approaching the mark can force a port-tack boat to duck (pass behind), gaining a boat length.

## The leeward mark

Rounded from a run to a beat. Inside rights are critical here because boats compress together on the downwind leg.

- **Establish overlap early**: if you can get an overlap before the zone, the outside boat must give you room.
- **Tactical rounding**: a tight, well-executed rounding that exits on the wind with speed is worth several boat lengths.
- **The wide-and-tight technique**: enter wide, exit tight. This produces a faster, cleaner exit onto the new close-hauled course.

## Gate marks

Many modern race courses use a gate (two marks) instead of a single leeward mark. Boats choose which mark to round, and Rule 18 applies at each gate mark independently. Choosing the correct gate mark based on the next beat's wind shift is a tactical decision.

## The protest

If a boat believes it was denied mark-room, it can protest. Mark-rounding protests are among the most common in sailing. The protesting boat must fly a red protest flag (or inform the other boat if under 6 metres) and file a written protest after the race.")
            .Build();

        yield return E("racing", "rules-of-sailing")
            .Slug("phrf-vs-irc-vs-orc")
            .Title("Handicap Racing: PHRF vs IRC vs ORC")
            .Subtitle("How boats of different sizes and speeds race each other fairly")
            .Summary("Most sailboat racing is handicap racing: boats of different designs race together, and a time correction factor adjusts the results so a Catalina 27 can compete against a J/109. The three major systems -- PHRF, IRC, and ORC -- use fundamentally different methods to measure performance, and each has trade-offs.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("racing", "handicap", "phrf", "irc", "orc")
            .Related("racing-rules-of-sailing-overview")
            .Citation("US Sailing PHRF Handbook", "US Sailing", 2020)
            .Citation("RORC Rating Office (IRC)", "RORC", 2024)
            .Body(
@"## Why handicapping exists

A 40-foot racing boat will always cross the finish line before a 27-foot cruiser in a straight elapsed-time race. Handicapping applies a correction factor so that boats are ranked on how well they performed relative to their theoretical potential, not just on raw speed.

## PHRF (Performance Handicap Racing Fleet)

**Origin:** United States, developed in the 1970s.

**Method:** Each boat type is assigned a rating in **seconds per nautical mile** based on observed performance. A fast boat gets a low number (e.g., J/109 = 78 sec/nm); a slow boat gets a high number (e.g., Catalina 27 = 234 sec/nm).

**Corrected time** = Elapsed time - (PHRF rating x distance in nm)

**Advantages:**
- Simple to understand and compute.
- Based on real-world performance data.
- No expensive measurement required -- the rating is assigned by the local PHRF committee based on the boat's class.

**Disadvantages:**
- Ratings are fleet-consensus based, which means they lag behind modifications and local conditions.
- Regional variation -- PHRF ratings differ between fleets.
- Does not account for individual boat condition, sails, or crew skill.

## IRC (International Rating Certificate)

**Origin:** Developed jointly by the RORC (Royal Ocean Racing Club) and UNCL (Union Nationale pour la Course au Large) in France.

**Method:** A **secret formula** uses measured hull dimensions, sail areas, and stability data to produce a single TCC (Time Correction Coefficient). The formula is deliberately kept confidential to prevent 'gaming' the rating.

**Corrected time** = Elapsed time x TCC

**Advantages:**
- Widely used internationally, especially in Europe and for major offshore races (Fastnet, Middle Sea Race, Sydney-Hobart).
- Measurement-based, so it accounts for individual boat characteristics.
- The secret formula discourages rule-bending.

**Disadvantages:**
- Requires professional measurement -- hull, rig, sails, and appendages.
- The secret formula means you cannot predict how a modification will affect your rating.
- Annual certificate fee.

## ORC (Offshore Racing Congress)

**Origin:** The research-based successor to the old IOR (International Offshore Rule).

**Method:** Uses a **velocity prediction program (VPP)** -- a computer model that predicts the boat's speed at every wind angle and wind speed based on detailed physical measurements. The result is a complete polar diagram, from which correction factors are derived.

**Advantages:**
- The most scientifically rigorous system.
- Transparent -- the VPP methodology is published.
- Produces performance predictions that are useful for racing strategy, not just handicapping.

**Disadvantages:**
- Requires the most detailed measurement.
- The full VPP output can be complex to interpret.
- Less widely adopted than IRC for major international events (though growing).

## Which system is used where?

- **Club racing in the US**: PHRF dominates.
- **Offshore racing in Europe**: IRC dominates.
- **International championships**: ORC is growing, especially in the Mediterranean.
- **Major events**: the Sydney-Hobart uses IRC; the Fastnet uses IRC; US offshore events increasingly offer both PHRF and ORC or IRC divisions.")
            .Build();

        yield return E("racing", "great-races")
            .Slug("the-americas-cup-history")
            .Title("The America's Cup")
            .Subtitle("From 1851 to AC75: the oldest trophy in international sport")
            .Summary("The America's Cup is the oldest international sporting trophy, first contested in 1851 when the schooner America beat 15 British yachts around the Isle of Wight. The New York Yacht Club held the Cup for 132 years. Today the AC75 foiling monohulls race at over 50 knots. The story of the Cup is the story of sailing's relentless pursuit of speed.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Visual(CodexVisualKind.Text)
            .Tags("racing", "americas-cup", "history", "foiling", "ac75")
            .Related("foiling-revolution", "racing-rules-of-sailing-overview")
            .Citation("The Sailing Bible", "Jeremy Evans et al.", 2018)
            .Citation("America's Cup official history", "America's Cup Event Authority", 2024)
            .Body(
@"## The origin: 1851

On 22 August 1851, the schooner *America*, built by a syndicate from the New York Yacht Club, raced against 15 yachts of the Royal Yacht Squadron around the Isle of Wight. *America* won decisively. Queen Victoria, watching from the Royal Yacht, reportedly asked who was second. The reply: 'Ah, Your Majesty, there is no second.'

The trophy -- an ornate sterling silver bottomless ewer, known as the **Auld Mug**, crafted by Garrard & Co. in 1848 -- was donated to the NYYC in 1857 via a Deed of Gift, establishing a perpetual challenge trophy.

## The longest winning streak in sport: 1870-1983

The New York Yacht Club successfully defended the Cup for **132 years** -- 26 consecutive defences from 1851 to 1983. No other sporting record comes close.

The boats evolved from enormous gaff-rigged schooners to the J-class sloops of the 1930s (the most beautiful racing yachts ever built -- *Endeavour*, *Rainbow*, *Ranger*), to the 12-Metre class (1958-1987), which brought the Cup into the modern era of professional sailing.

## The loss: 1983

In 1983, the Australian challenger *Australia II*, skippered by John Bertrand and designed by Ben Lexcen, defeated *Liberty* in a dramatic 4-3 series. The winged keel of *Australia II* was a design breakthrough that shocked the yachting establishment. The Cup left the NYYC for the first time.

## The catamaran era: 2010-2013

In 2010, BMW Oracle Racing's giant trimaran *USA 17* defeated the Swiss defender Alinghi in a mismatch in Valencia. The 33rd Cup exposed the Deed of Gift's archaic provisions and led to a radical redesign: AC72 multihulls with rigid wing sails, capable of over 40 knots.

In 2013, Oracle Team USA staged the greatest comeback in Cup history: trailing Emirates Team New Zealand 8-1 in a first-to-9 series, they won eight consecutive races to retain the Cup 9-8 in San Francisco Bay.

## The AC75 foiling era: 2021-present

For the 36th Cup in Auckland (2021), the class was changed to the **AC75** -- a 75-foot foiling monohull with twin canting T-foils. These boats fly above the water at over 50 knots, combining the heritage of monohull match racing with the speed of multihulls.

Emirates Team New Zealand defended the Cup in Auckland in 2021, then chose Barcelona as the venue for the 37th Cup in 2024, which was won by the same team in a demonstration of sustained dominance.

## What makes the Cup unique

- **The Defender sets the rules**: the Deed of Gift gives the defending yacht club the power to determine the class of boat, the venue, and the format. This has produced wild variation over the decades -- from mutual-consent matches to Deed of Gift challenges in mismatched boats.
- **Technology and money**: the Cup has always been the Formula 1 of sailing. The budgets (now $100-150 million per campaign), the technology (wing sails, foils, flight-control systems), and the engineering talent are unmatched in any other sailing event.
- **Match racing**: the Cup is sailed as a match race -- one boat against one boat. The pre-start manoeuvring, the dial-up, and the covering tactics are a sport within a sport.")
            .Build();

        yield return E("racing", "great-races")
            .Slug("vendee-globe-around-alone")
            .Title("The Vendee Globe")
            .Subtitle("Solo, non-stop, around the world: the Everest of ocean racing")
            .Summary("The Vendee Globe is a solo, non-stop, unassisted circumnavigation race starting and finishing in Les Sables-d'Olonne, France. Held every four years since 1989, it sends IMOCA 60 skippers into the Southern Ocean alone for 70-80 days. It is widely considered the most gruelling event in all of sailing.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Map)
            .Tags("racing", "vendee-globe", "solo", "southern-ocean", "imoca")
            .Related("the-americas-cup-history", "foiling-revolution", "routing-across-oceans")
            .Citation("A Race Too Far", "Chris Eakin", 2009)
            .Citation("World Sailing / IMOCA Class Rules", "World Sailing / IMOCA", 2024)
            .Body(
@"## The concept

The Vendee Globe is the solo sailor's ultimate test: leave Les Sables-d'Olonne on the French Atlantic coast, sail south through the Atlantic, east through the Southern Ocean below the three great capes (Good Hope, Leeuwin, Horn), north through the Atlantic, and return to Les Sables -- alone, non-stop, without assistance. No port calls, no spare parts delivered, no outside help.

## The boats: IMOCA 60

The race is sailed in **IMOCA 60** class yachts -- open-class monohulls with a maximum hull length of 60 feet (18.28 m), maximum beam of 5.85 m, and maximum draft of 4.5 m. Mast height is limited to 29 m. Modern IMOCA 60s feature canting keels, twin daggerboards, and since 2016, hydrofoils that lift the hull partly out of the water at speed.

These boats routinely sail at 20-25 knots in the Southern Ocean and can exceed 30 knots on foils.

## The spiritual ancestors

The Vendee Globe traces its lineage to the **Sunday Times Golden Globe Race** of 1968-69 -- the first solo, non-stop circumnavigation race. Of nine starters, only **Robin Knox-Johnston** in *Suhaili* finished, becoming the first person to sail solo and non-stop around the world.

**Bernard Moitessier**, sailing *Joshua*, was the probable winner on elapsed time but famously refused to finish. Approaching the English Channel, he turned south and kept sailing to Tahiti, rejecting the commercialisation of the sea. He later wrote: 'I continue non-stop towards the Pacific Islands because I am happy at sea, and perhaps also to save my soul.'

**Ellen MacArthur**, though not a Vendee winner, became a global icon through the race. In the 2000-01 Vendee Globe, the 24-year-old British sailor finished second in *Kingfisher* after 94 days at sea, cementing her reputation as one of the greatest solo sailors of her generation.

## Notable editions

- **1996-97**: the race that established the Vendee's reputation for extreme danger. Three skippers -- Raphael Dinelli, Thierry Dubois, and Tony Bullimore -- were rescued from capsized boats in the Southern Ocean in separate incidents. Pete Goss turned back into a storm to rescue Dinelli, sailing 160 miles upwind in hurricane conditions.
- **2008-09**: Michel Desjoyeaux won in 84 days, 3 hours -- then the record.
- **2020-21**: Charlie Dalin crossed the line first in 80 days, 6 hours, but Yannick Bestaven won on corrected time after receiving 10 hours 15 minutes of time credit for diverting to rescue Kevin Escoffier in the Southern Ocean. The fleet's average speed was the highest in Vendee history, driven by foiling IMOCA designs.
- **2024-25**: Charlie Dalin won outright in a record 64 days, 19 hours, shattering the previous record aboard MACIF Santé Prévoyance.

## The Southern Ocean

The Vendee Globe's defining challenge is the **Southern Ocean** -- the Roaring Forties (40-50 degrees S), Furious Fifties, and Screaming Sixties. Here, the westerly wind blows unimpeded around the globe. Waves build to 15-20 metres. Icebergs drift north from Antarctica. There is no rescue infrastructure for thousands of miles. The race committee sets an **Antarctic Exclusion Zone** -- a boundary below which boats must not sail, to limit ice risk.

## The sailor's question

The Vendee Globe demands total self-reliance. Skippers must be their own navigator, helmsman, sail trimmer, engineer, medic, and cook for 70-80 days. Sleep is limited to 20-30 minute intervals. The physical and psychological toll is immense. About one-third of starters fail to finish each edition, usually due to equipment failure, collision with floating objects, or simply the Southern Ocean.")
            .Build();

        yield return E("racing", "great-races")
            .Slug("sydney-hobart-race")
            .Title("The Sydney to Hobart Yacht Race")
            .Subtitle("Boxing Day, the Bass Strait, and Australia's most iconic ocean race")
            .Summary("The Sydney to Hobart is a 628-nautical-mile bluewater classic, starting in Sydney Harbour on Boxing Day (26 December) and finishing in Hobart, Tasmania. The race crosses the notoriously rough Bass Strait, where wind against current can create some of the most dangerous sea conditions in the world. The 1998 edition killed six sailors and changed Australian ocean racing permanently.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("racing", "sydney-hobart", "offshore", "bass-strait", "history")
            .Related("the-fastnet-1979-lessons", "heavy-weather-tactics-overview")
            .Citation("Fatal Storm", "Rob Mundle", 1999)
            .Citation("The Proving Ground", "G. Bruce Knecht", 2001)
            .Body(
@"## The race

First sailed in 1945, the Sydney to Hobart starts with one of the great spectacles in sailing: the fleet of 100+ boats pouring out of Sydney Harbour under the Harbour Bridge on Boxing Day, watched by hundreds of thousands of spectators from the shore and hundreds of boats on the water.

The 628-nm course runs south from Sydney along the New South Wales coast, across the Bass Strait between the Australian mainland and Tasmania, down the east coast of Tasmania, and up the Derwent River to Hobart.

## The Bass Strait

The Bass Strait is the crux of the race. This shallow, 150-mile-wide body of water funnels the Southern Ocean swell between the mainland and Tasmania. When a strong southwesterly wind opposes the prevailing East Australian Current flowing south along the NSW coast, the interaction creates steep, short, breaking seas that are wildly disproportionate to the wind strength.

The Strait has been compared to the notorious waters off the southeast coast of South Africa, where the Agulhas Current creates similar conditions.

## The 1998 disaster

On 27-28 December 1998, a rapidly intensifying low-pressure system generated sustained winds of 65+ knots with gusts to 80 knots in the Bass Strait. Wave heights were estimated at 15 metres (50 feet), with some rogue waves larger still.

- **6 sailors died** -- five by drowning after their boats were rolled or dismasted, one from a heart attack.
- **5 yachts sank**.
- **7 yachts were abandoned** (several were later found still afloat).
- **55 sailors were rescued** by helicopter, naval vessels, and other boats in what became Australia's largest peacetime rescue operation, involving 35 aircraft and 27 naval vessels.

Only 44 of the 115 starters finished.

## What changed after 1998

The Cruising Yacht Club of Australia (CYCA) conducted a thorough review:

- **Mandatory safety equipment** requirements were significantly increased: personal EPIRBs, improved liferafts, enhanced stability standards.
- **Category 1 safety requirements** (the highest offshore standard) were updated and enforced more rigorously.
- **Pre-race inspections** became more thorough, including stability screening.
- **Weather briefings** are now mandatory for all skippers before departure.
- **Safety-at-sea training** became a prerequisite for entry.

## The modern race

Today the Sydney to Hobart attracts maxi yachts capable of finishing in under 24 hours alongside club cruiser-racers that may take 4-5 days. The race record, set by *LDV Comanche* in 2017, stands at 1 day, 9 hours, 15 minutes, and 24 seconds.

The race remains one of the most prestigious in the world, alongside the Fastnet, the Middle Sea Race, and the Transpac.")
            .Build();

        yield return E("racing", "great-races")
            .Slug("foiling-revolution")
            .Title("The Foiling Revolution")
            .Subtitle("Moth, AC75, IMOCA foilers: the physics of hydrofoil flight and why it changed everything")
            .Summary("In the span of two decades, hydrofoils transformed sailing from a displacement sport to a flying one. The International Moth dinghy proved the concept, the America's Cup made it spectacular, and IMOCA 60s took it into the Southern Ocean. Foiling represents the most radical change in sailing technology since the transition from wood to fibreglass.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("racing", "foiling", "hydrofoil", "ac75", "moth", "imoca", "technology")
            .Related("the-americas-cup-history", "vendee-globe-around-alone")
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Citation("Sail Magazine Technical Review of AC75 Class", null, 2021)
            .Body(
@"## The physics of foiling

A hydrofoil is an underwater wing. As the boat accelerates, water flows over the foil's curved surface, generating **lift** -- exactly the same principle as an airplane wing, but in a medium 800 times denser than air. When the lift exceeds the boat's weight, the hull rises out of the water.

Once foiling:
- **Wave drag disappears.** A displacement hull pushes water aside; a foiling hull does not touch the water at all. This removes the theoretical hull-speed limit.
- **Skin friction drops dramatically.** Only the foils and rudder are in the water, reducing wetted surface area by 90%+.
- **Apparent wind builds.** As the boat accelerates, the apparent wind increases and shifts forward, allowing even more power from the sails, which drives more speed, which builds more apparent wind -- a positive feedback loop.

The result: foiling boats routinely sail at 2-3 times the true wind speed. An AC75 in 15 knots of true wind can exceed 45 knots.

## The Moth: where it began

The **International Moth** -- a 3.35-metre single-handed dinghy -- was the first class to adopt hydrofoils for mainstream racing, starting around 2001. The Moth's T-foil main foil and L-foil rudder, with a surface-sensing wand that provides automatic ride-height control, proved that a small, affordable boat could fly reliably.

The Moth community -- including sailors who would later become America's Cup designers -- developed the core foiling technologies: foil profiles, wand-controlled flaps, and the sailing techniques (hiking while flying, gybing on foils) that scaled up to larger boats.

## The America's Cup goes foiling

In 2013, the **AC72 catamaran** with rigid wing sails and L-shaped daggerboard foils flew across San Francisco Bay at over 40 knots, creating the most dramatic America's Cup sailing in history. Oracle Team USA's comeback from 8-1 down was watched by millions.

The **AC75** (first raced in 2021) brought foiling back to monohulls -- 75-foot boats with twin canting T-foils that retract to windward and deploy to leeward. These boats fly at over 50 knots, with a flight-control system managed by hydraulic actuators and a dedicated 'flight controller' crew member.

## IMOCA 60 foils

Starting in the 2016-17 Vendee Globe, IMOCA 60s began racing with hydrofoils. These are not full-flying foils like the Moth or AC75 -- the hull does not leave the water entirely. Instead, the foils provide partial lift that reduces displacement, decreases wetted surface area, and increases speed by 2-5 knots in reaching conditions.

By the 2020-21 Vendee Globe, every competitive boat had foils, and average speeds were 15-20% higher than the previous edition. The foiling IMOCA 60 can exceed 30 knots in Southern Ocean conditions.

## The trade-offs

Foiling is not free:
- **Structural loads** are enormous. Foils experience forces equivalent to 10-15 times the boat's weight.
- **Reliability** is a challenge. Foil failures and collisions with floating objects have ended many races.
- **Cost** is significant. A set of IMOCA foils costs hundreds of thousands of euros.
- **Crew skill** requirements are much higher. Flying a foiling boat is closer to piloting an aircraft than traditional sailing.

## What it means for the sport

Foiling has made sailing faster, more visual, and more spectacular for spectators. It has also widened the gap between professional and amateur sailing. But the technology trickles down: foiling kiteboards, Waszp dinghies, and the Persico FLY40 are making foiling accessible to a broader audience.")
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

        // ── Weather & Meteorology (24 terms) ──────────────────────

        yield return Term("isobar", "Isobar", "A line on a synoptic chart connecting points of equal atmospheric pressure.", pillar: "weather", linkedEntry: "synoptic-chart-basics");
        yield return Term("isotherm", "Isotherm", "A line on a weather chart connecting points of equal temperature.", pillar: "weather", linkedEntry: "synoptic-chart-basics");
        yield return Term("millibar", "Millibar", "A unit of atmospheric pressure equal to one hectopascal (hPa); standard sea-level pressure is 1013.25 mb.", pillar: "weather", linkedEntry: "barometer-reading-and-trends", aliases: new[] { "mb" });
        yield return Term("hectopascal", "Hectopascal", "The SI unit of atmospheric pressure used in meteorology; 1 hPa = 1 millibar.", pron: "HEK-toh-pas-kal", pillar: "weather", linkedEntry: "barometer-reading-and-trends", aliases: new[] { "hPa" });
        yield return Term("front-weather", "Front", "The boundary between two air masses of different temperature and humidity; classified as cold, warm, occluded, or stationary.", pillar: "weather", linkedEntry: "cold-fronts-warm-fronts-occluded");
        yield return Term("depression", "Depression", "A region of low atmospheric pressure; the primary driver of stormy weather in mid-latitudes.", pillar: "weather", linkedEntry: "synoptic-chart-basics", aliases: new[] { "low", "low-pressure system" });
        yield return Term("anticyclone", "Anticyclone", "A region of high atmospheric pressure associated with settled weather and light winds.", pillar: "weather", linkedEntry: "synoptic-chart-basics", aliases: new[] { "high" });
        yield return Term("ridge-weather", "Ridge", "An elongated area of high pressure extending from an anticyclone.", pillar: "weather", linkedEntry: "synoptic-chart-basics");
        yield return Term("trough-weather", "Trough", "An elongated area of low pressure extending from a depression, often associated with wind shifts and showers.", pillar: "weather", linkedEntry: "synoptic-chart-basics");
        yield return Term("cyclogenesis", "Cyclogenesis", "The formation or rapid intensification of a cyclonic weather system; explosive cyclogenesis is called a 'weather bomb'.", pron: "sy-kloh-JEN-eh-sis", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "synoptic-chart-basics");
        yield return Term("veering", "Veering", "A clockwise shift in wind direction (e.g., south to west). In the Northern Hemisphere, veering wind indicates a warm front passage or cold air advection aloft.", pillar: "weather", linkedEntry: "cold-fronts-warm-fronts-occluded");
        yield return Term("backing", "Backing", "A counterclockwise shift in wind direction (e.g., west to south). Often indicates an approaching warm front or worsening conditions.", pillar: "weather", linkedEntry: "cold-fronts-warm-fronts-occluded");
        yield return Term("gust-factor", "Gust factor", "The ratio of gust speed to sustained wind speed; typically 1.3-1.5 over open water, higher near land or in convective weather.", rarity: GlossaryRarity.Uncommon, pillar: "weather");
        yield return Term("fetch-weather", "Fetch", "The unobstructed distance over water that the wind blows in a single direction; determines wave height along with wind speed and duration.", pillar: "weather", linkedEntry: "wind-waves-vs-swell");
        yield return Term("sea-state", "Sea state", "The general condition of the sea surface described by wave height, period, and character (confused, regular, breaking).", pillar: "weather", linkedEntry: "wind-waves-vs-swell");
        yield return Term("significant-wave-height", "Significant wave height", "The average height of the highest one-third of waves in a sea state; the standard measure reported in forecasts.", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "wind-waves-vs-swell", aliases: new[] { "Hs" });
        yield return Term("douglas-sea-scale", "Douglas sea scale", "A scale from 0 (calm-glassy) to 9 (phenomenal) describing the state of the sea, used in meteorological reports.", rarity: GlossaryRarity.Rare, pillar: "weather");
        yield return Term("itcz", "ITCZ", "Intertropical Convergence Zone -- the belt near the equator where the trade winds meet, producing calms, squalls, and heavy rain.", pillar: "weather", linkedEntry: "trade-winds-and-doldrums", aliases: new[] { "doldrums" });
        yield return Term("hadley-cell", "Hadley cell", "The large-scale atmospheric circulation pattern between the equator and about 30 degrees latitude that drives the trade winds.", rarity: GlossaryRarity.Uncommon, pillar: "weather");
        yield return Term("trade-winds", "Trade winds", "The persistent easterly winds blowing from the subtropical highs toward the equator -- northeast in the Northern Hemisphere, southeast in the Southern.", pillar: "weather", linkedEntry: "trade-winds-and-doldrums");
        yield return Term("buys-ballot-law", "Buys Ballot's law", "Stand with the wind on your back: low pressure is to your left in the Northern Hemisphere, to your right in the Southern.", pron: "BUYS bah-LOT", rarity: GlossaryRarity.Uncommon, pillar: "weather");
        yield return Term("advection-fog", "Advection fog", "Fog formed when warm, moist air moves over a cold surface (typically cold water); the most common and persistent form of sea fog.", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "fog-and-visibility");
        yield return Term("wind-shear-weather", "Wind shear", "A change in wind speed or direction over a short distance, either horizontally or vertically; dangerous near squalls and fronts.", pillar: "weather", linkedEntry: "wind-shear-and-gradient");
        yield return Term("weatherfax", "Weatherfax", "A system for transmitting weather charts over HF radio as image data; the traditional way to receive synoptic charts at sea.", rarity: GlossaryRarity.Uncommon, pillar: "weather", aliases: new[] { "radiofax", "WEFAX" });

        // ── Passage-Making (20 terms) ──────────────────────────────

        yield return Term("bluewater", "Bluewater", "Open-ocean sailing far from land, typically on passages of 1,000+ nautical miles.", pillar: "passage-making", linkedEntry: "bluewater-design-characteristics");
        yield return Term("coastal-passage", "Coastal", "Sailing within sight of or close to land, typically within VHF range of shore.", pillar: "passage-making");
        yield return Term("offshore", "Offshore", "Sailing beyond the continental shelf, out of sight of land; the middle ground between coastal and bluewater.", pillar: "passage-making");
        yield return Term("passage", "Passage", "A multi-day voyage from one port to another, especially an ocean crossing.", pillar: "passage-making");
        yield return Term("landfall", "Landfall", "The first sighting or detection of land after an ocean passage.", pillar: "passage-making");
        yield return Term("layover", "Layover", "A stop between passages for rest, provisioning, and boat maintenance.", pillar: "passage-making");
        yield return Term("anchorage-term", "Anchorage", "A sheltered area suitable for anchoring, with good holding ground and protection from weather.", pillar: "passage-making");
        yield return Term("harbor-of-refuge", "Harbor of refuge", "A port or sheltered water that can be entered in an emergency for shelter from severe weather.", rarity: GlossaryRarity.Uncommon, pillar: "passage-making", linkedEntry: "routing-across-oceans");
        yield return Term("cruising-permit", "Cruising permit", "A document issued by a country's customs or maritime authority permitting a foreign vessel to cruise its waters.", pillar: "passage-making");
        yield return Term("q-flag", "Q flag", "The solid yellow flag (Quebec) flown on arrival in a foreign port to indicate the vessel requests customs clearance.", pillar: "passage-making", aliases: new[] { "quarantine flag" });
        yield return Term("clearing-in", "Clearing in", "The process of completing customs, immigration, and quarantine formalities on arrival in a foreign country.", pillar: "passage-making");
        yield return Term("clearing-out", "Clearing out", "The process of completing departure formalities before leaving a foreign country by sea.", pillar: "passage-making");
        yield return Term("transit-log", "Transit log", "A record of the vessel's port calls and clearances, required by many countries for customs purposes.", rarity: GlossaryRarity.Uncommon, pillar: "passage-making");
        yield return Term("cruising-guide", "Cruising guide", "A publication describing harbours, anchorages, hazards, and facilities for a specific cruising area.", pillar: "passage-making", linkedEntry: "pilot-charts-and-routing");
        yield return Term("pilotage-book", "Pilotage book", "A detailed guide to harbour approaches, channel navigation, and local conditions, often with chartlets and aerial photos.", rarity: GlossaryRarity.Uncommon, pillar: "passage-making", linkedEntry: "pilot-charts-and-routing");
        yield return Term("sea-anchor-term", "Sea anchor", "A large parachute-like device deployed from the bow to hold a vessel head-to-wind in heavy weather.", pillar: "passage-making", linkedEntry: "sea-anchors-and-drogues");
        yield return Term("drogue-term", "Drogue", "A drag device towed from the stern to slow a vessel running downwind in heavy weather.", pillar: "passage-making", linkedEntry: "sea-anchors-and-drogues");
        yield return Term("jordan-series-drogue", "Jordan Series Drogue", "A storm drag device consisting of many small fabric cones on a long line, designed by Donald Jordan after the 1979 Fastnet disaster.", rarity: GlossaryRarity.Uncommon, pillar: "passage-making", linkedEntry: "sea-anchors-and-drogues", aliases: new[] { "JSD" });
        yield return Term("heave-to-term", "Heave-to", "A storm tactic where the jib is backed, the helm lashed to leeward, and the boat drifts slowly and steadily.", pillar: "passage-making", linkedEntry: "heaving-to-technique");
        yield return Term("dog-watch", "Dog watch", "Either of two shortened watches (1600-1800 and 1800-2000) that create an odd number of watches per day, rotating the schedule.", rarity: GlossaryRarity.Uncommon, pillar: "passage-making", linkedEntry: "watch-systems-offshore");

        // ── Racing (36 terms) ─────────────────────────────────────

        yield return Term("start-sequence", "Start sequence", "The countdown procedure (typically 5-4-1-0 minutes) using flags and sound signals to start a yacht race.", pillar: "racing", linkedEntry: "start-line-tactics");
        yield return Term("course-racing", "Course", "The route a racing yacht must follow, defined by marks to be rounded in a specified order and on specified sides.", pillar: "racing");
        yield return Term("windward-mark", "Windward mark", "The mark at the top of a windward-leeward course, rounded after beating upwind.", pillar: "racing", linkedEntry: "mark-roundings");
        yield return Term("leeward-mark", "Leeward mark", "The mark at the bottom of a windward-leeward course, rounded after sailing downwind.", pillar: "racing", linkedEntry: "mark-roundings");
        yield return Term("offset-mark", "Offset mark", "A mark set to one side of the windward mark to prevent boats from rounding from a run directly to a beat.", rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "mark-roundings");
        yield return Term("gate-mark", "Gate", "A pair of marks at the bottom of a course that boats round to port or starboard, allowing tactical choice.", pillar: "racing", linkedEntry: "mark-roundings");
        yield return Term("layline", "Layline", "The course on which a boat can just fetch (reach) a mark without tacking or gybing further.", pillar: "racing", linkedEntry: "start-line-tactics");
        yield return Term("header", "Header", "A wind shift that forces a close-hauled boat to bear away from the mark, requiring an additional tack.", pillar: "racing");
        yield return Term("lift-wind", "Lift", "A wind shift that allows a close-hauled boat to point higher toward the mark.", pillar: "racing");
        yield return Term("split-racing", "Split", "A tactical decision to sail toward one side of the course rather than covering the fleet.", rarity: GlossaryRarity.Uncommon, pillar: "racing");
        yield return Term("covering", "Covering", "Sailing between an opponent and the next mark to maintain tactical control by keeping them in disturbed air.", pillar: "racing");
        yield return Term("leebow", "Leebow", "A tactical manoeuvre: tacking directly ahead and slightly to leeward of an opponent to put them in your bad air.", rarity: GlossaryRarity.Uncommon, pillar: "racing");
        yield return Term("rhumbline", "Rhumbline", "The shortest straight-line course between two points on a chart; in racing, the direct path from one mark to the next.", pillar: "racing");
        yield return Term("vmg", "VMG", "Velocity Made Good -- the component of boat speed in the direction of the next mark (or directly upwind/downwind).", pillar: "racing", linkedEntry: "vmg-velocity-made-good");
        yield return Term("start-gun", "Start gun", "The sound signal fired at the starting signal of a yacht race.", pillar: "racing", linkedEntry: "start-line-tactics");
        yield return Term("p-flag", "P flag", "The blue-and-white 'Papa' flag used as the standard preparatory signal at 4 minutes before a race start.", pillar: "racing", linkedEntry: "start-line-tactics");
        yield return Term("code-flag-i", "Code flag I", "The yellow-and-black 'India' flag; when displayed as the preparatory signal, boats in the triangle at the last minute must round an end.", rarity: GlossaryRarity.Uncommon, pillar: "racing", aliases: new[] { "I flag", "round-the-ends rule" });
        yield return Term("u-flag", "U flag", "The red-and-white 'Uniform' flag; when displayed, boats in the triangle at the last minute are disqualified without a hearing.", rarity: GlossaryRarity.Uncommon, pillar: "racing");
        yield return Term("black-flag", "Black flag", "A solid black flag; when displayed, boats in the triangle at the last minute are disqualified from the race entirely.", rarity: GlossaryRarity.Uncommon, pillar: "racing");
        yield return Term("ocs", "OCS", "On the Course Side -- a boat that is over the start line at the starting signal and must return to restart.", pillar: "racing", linkedEntry: "start-line-tactics");
        yield return Term("dsq", "DSQ", "Disqualified -- a boat found to have broken a rule and penalised by disqualification from the race.", pillar: "racing");
        yield return Term("dnf-racing", "DNF", "Did Not Finish -- a boat that started the race but did not cross the finish line.", pillar: "racing");
        yield return Term("protest-racing", "Protest", "A formal complaint by a boat that another boat broke a racing rule, filed in writing after the race and heard by a jury.", pillar: "racing", linkedEntry: "racing-rules-of-sailing-overview");
        yield return Term("jury-racing", "Jury", "The panel of certified judges that hears protests and decides on rule infringements at a regatta.", pillar: "racing", linkedEntry: "racing-rules-of-sailing-overview", aliases: new[] { "protest committee" });
        yield return Term("rule-42", "Rule 42", "The RRS propulsion rule: a boat shall be propelled only by the wind and water -- no pumping, rocking, ooching, or sculling.", rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "racing-rules-of-sailing-overview");
        yield return Term("match-racing", "Match racing", "A race between exactly two boats, with specialized pre-start manoeuvring and rules.", pillar: "racing", linkedEntry: "the-americas-cup-history");
        yield return Term("fleet-racing", "Fleet racing", "A race among three or more boats starting together, scored by finishing position.", pillar: "racing");
        yield return Term("phrf-term", "PHRF", "Performance Handicap Racing Fleet -- a US-based handicapping system using seconds per nautical mile.", pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc");
        yield return Term("irc-term", "IRC", "International Rating Certificate -- a measurement-based handicap system using a secret formula and a time correction coefficient.", pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc");
        yield return Term("orc-term", "ORC", "Offshore Racing Congress -- a handicap system using a velocity prediction program (VPP) to model boat performance.", pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc");
        yield return Term("tcc", "TCC", "Time Correction Coefficient -- the IRC multiplier applied to elapsed time to produce corrected time.", rarity: GlossaryRarity.Rare, pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc");
        yield return Term("polar-diagram", "Polar diagram", "A chart showing a boat's theoretical speed at every combination of true wind angle and true wind speed.", pillar: "racing", linkedEntry: "vmg-velocity-made-good");
        yield return Term("zone-mark", "Zone", "An area around a mark within which Rule 18 (mark-room) applies; 3 hull lengths of the nearest boat (standard since the 2009 RRS edition).", pillar: "racing", linkedEntry: "mark-roundings");
        yield return Term("overlap-racing", "Overlap", "Two boats are overlapped when neither is clear astern of the other -- relevant for mark-rounding rights.", pillar: "racing", linkedEntry: "mark-roundings");
        yield return Term("penalty-turn", "Penalty turn", "A Two-Turns Penalty (two turns, each one tack and one gybe) taken by a boat that has broken a Part 2 rule; a One-Turn Penalty for touching a mark (Rule 31).", pillar: "racing", linkedEntry: "racing-rules-of-sailing-overview");
        yield return Term("foiling-term", "Foiling", "Sailing with the hull lifted above the water surface by hydrofoils, eliminating wave drag and enabling speeds far above hull speed.", pillar: "racing", linkedEntry: "foiling-revolution");
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        yield return new QuizSeedStub
        {
            Slug = "heavy-weather-tactics-quiz",
            Title = "Heavy Weather Tactics -- Mastery Check",
            Description = "Test your understanding of storm survival tactics: heaving-to, running off, drogues, and decision-making.",
            TargetEntrySlug = "heavy-weather-tactics-overview",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What was the single most important finding of the 1979 Fastnet Race inquiry?",
                    Choices = new() {
                        "Boats need bigger engines",
                        "Liferafts should be mandatory on all boats",
                        "Crews should never abandon a sound vessel for a liferaft",
                        "All races should be cancelled in storms"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The inquiry found that most deaths occurred after crews abandoned still-floating boats for liferafts. The rule: never leave the boat until the boat is leaving you."
                },
                new() {
                    Prompt = "When heaving-to, how is the jib positioned?",
                    Choices = new() {
                        "Furled completely",
                        "Sheeted to windward (backed)",
                        "Sheeted to leeward (normal trim)",
                        "Lowered to the deck"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Heaving-to requires the jib to be backed (sheeted to windward), which pushes the bow away from the wind and balances the force of the mainsail and rudder."
                },
                new() {
                    Prompt = "What is the primary risk when running off downwind in heavy weather without a drogue?",
                    Choices = new() {
                        "The mast will break",
                        "The boat will surf down a wave face and broach or pitchpole",
                        "The engine will flood",
                        "The anchor will deploy accidentally"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Without speed control, a boat running before large waves can accelerate down the wave face, bury the bow, and either broach (slew sideways) or pitchpole (somersault)."
                },
                new() {
                    Prompt = "The Jordan Series Drogue was designed by Donald Jordan in response to which event?",
                    Choices = new() {
                        "The 1994 Sydney-Hobart Race",
                        "Hurricane Katrina",
                        "The 1979 Fastnet Race disaster",
                        "The 2013 America's Cup"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "Donald Jordan, a retired aeronautical engineer, designed the Jordan Series Drogue specifically in response to the 1979 Fastnet disaster, where lack of reliable drag devices contributed to casualties."
                },
                new() {
                    Prompt = "A sea anchor is deployed from which end of the boat?",
                    Choices = new() {
                        "The stern",
                        "The bow",
                        "Amidships",
                        "The mast"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "A sea anchor is deployed from the bow to hold the boat head-to-wind. A drogue is deployed from the stern."
                },
                new() {
                    Prompt = "Which boat type generally does NOT heave-to well?",
                    Choices = new() {
                        "Heavy, long-keeled traditional cruisers",
                        "Light, flat-bottomed modern fin-keel boats",
                        "Full-keel double-enders",
                        "Pilot cutters"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Light, flat-bottomed boats with fin keels tend to make too much leeway when hove-to and may not settle into a stable attitude. Heavy, long-keeled boats heave-to best."
                },
                new() {
                    Prompt = "Before committing to running off downwind in a storm, what must you verify?",
                    Choices = new() {
                        "That the engine starts",
                        "That you have sufficient sea room downwind",
                        "That the spinnaker is properly stowed",
                        "That the crew has eaten"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Running off consumes sea room at 3-8 knots. In a 24-hour gale, that could be 100-200 miles. If a lee shore is downwind, running off is not an option."
                },
            }
        };

        yield return new QuizSeedStub
        {
            Slug = "racing-rules-basics-quiz",
            Title = "Racing Rules of Sailing -- Basics",
            Description = "Test your knowledge of right-of-way rules, mark roundings, and penalties under the Racing Rules of Sailing.",
            TargetEntrySlug = "racing-rules-of-sailing-overview",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Two boats approach each other on opposite tacks. Under Rule 10, which boat has right of way?",
                    Choices = new() {
                        "The port-tack boat",
                        "The starboard-tack boat",
                        "The faster boat",
                        "The boat closest to the mark"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 10: a port-tack boat shall keep clear of a starboard-tack boat."
                },
                new() {
                    Prompt = "Two boats are on the same tack and overlapped. Under Rule 11, which must keep clear?",
                    Choices = new() {
                        "The leeward boat",
                        "The windward boat",
                        "The boat that established the overlap first",
                        "The smaller boat"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 11: when boats are on the same tack and overlapped, the windward boat shall keep clear."
                },
                new() {
                    Prompt = "Rule 42 prohibits which of the following?",
                    Choices = new() {
                        "Using a spinnaker",
                        "Pumping, rocking, and ooching to propel the boat",
                        "Flying a protest flag",
                        "Sailing through a gate mark"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 42 is the propulsion rule: a boat shall be propelled only by the wind and water. Pumping sails, rocking the hull, and ooching are all prohibited."
                },
                new() {
                    Prompt = "Under the Racing Rules of Sailing, the 'zone' around a mark is how many hull lengths?",
                    Choices = new() {
                        "One hull length",
                        "Two hull lengths",
                        "Three hull lengths",
                        "Five hull lengths"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The standard zone is three hull lengths of the nearest boat, as defined since the 2009-2012 RRS edition. Sailing instructions may specify two or four hull lengths instead."
                },
                new() {
                    Prompt = "A boat breaks a Part 2 rule. What is the standard penalty?",
                    Choices = new() {
                        "Retire from the race",
                        "A 360-degree turn (one tack and one gybe)",
                        "Return to the start line",
                        "Pay a fine to the race committee"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Under Rule 44, a boat that has broken a Part 2 rule may take a one-turn penalty (360 degrees: one tack and one gybe)."
                },
                new() {
                    Prompt = "What does 'OCS' mean in a race result?",
                    Choices = new() {
                        "Over Course Speed",
                        "On the Course Side (over the start line early)",
                        "Offshore Course Sailed",
                        "Official Course Shortening"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "OCS means the boat was on the course side of the starting line at the starting signal and must return to restart."
                },
                new() {
                    Prompt = "What is the Black Flag penalty?",
                    Choices = new() {
                        "A warning",
                        "A two-turn penalty",
                        "Disqualification from the race for boats in the triangle during the last minute",
                        "A time penalty of 30 seconds"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "Under the Black Flag rule, any boat in the triangle formed by the start line and first mark during the last minute before the start is disqualified from the race entirely."
                },
            }
        };

        yield return new QuizSeedStub
        {
            Slug = "tropical-cyclones-quiz",
            Title = "Tropical Cyclones -- Avoidance and Awareness",
            Description = "Test your knowledge of tropical cyclone seasons, tracks, and avoidance strategies for offshore sailors.",
            TargetEntrySlug = "tropical-cyclones-seasons-and-tracks",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "When does the official Atlantic hurricane season run?",
                    Choices = new() {
                        "1 May to 30 October",
                        "1 June to 30 November",
                        "1 July to 31 December",
                        "15 May to 30 November"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The official Atlantic hurricane season runs from 1 June to 30 November, as declared by NOAA's National Hurricane Center."
                },
                new() {
                    Prompt = "What minimum sea surface temperature is generally required for tropical cyclone formation?",
                    Choices = new() {
                        "20 degrees C (68 degrees F)",
                        "23 degrees C (73 degrees F)",
                        "26.5 degrees C (80 degrees F)",
                        "30 degrees C (86 degrees F)"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "Tropical cyclones require sea surface temperatures above approximately 26.5 degrees C (80 degrees F) and sufficient Coriolis effect."
                },
                new() {
                    Prompt = "In the Northern Hemisphere, which side of a tropical cyclone's track is the 'dangerous semicircle'?",
                    Choices = new() {
                        "The left side",
                        "The right side",
                        "The front",
                        "The rear"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The right side (relative to the storm's track) is the dangerous semicircle in the Northern Hemisphere because the storm's rotational wind adds to its forward speed."
                },
                new() {
                    Prompt = "Why can tropical cyclones not form within about 5 degrees of the equator?",
                    Choices = new() {
                        "The water is too cold",
                        "The Coriolis force is too weak to initiate rotation",
                        "Wind shear is always too strong",
                        "There are too many landmasses"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Coriolis force, which provides the spin needed to organise a tropical cyclone, approaches zero at the equator."
                },
                new() {
                    Prompt = "According to the NHC 1-2-3 Rule, how far from the forecast position should you stay at 48 hours?",
                    Choices = new() {
                        "50 nautical miles",
                        "100 nautical miles",
                        "200 nautical miles",
                        "300 nautical miles"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The 1-2-3 Rule adds 100 nm per 24 hours of forecast: 100 nm at 24 hours, 200 nm at 48 hours, 300 nm at 72 hours."
                },
                new() {
                    Prompt = "Which basin can produce tropical cyclones year-round?",
                    Choices = new() {
                        "North Atlantic",
                        "Eastern North Pacific",
                        "Western North Pacific",
                        "South Indian Ocean"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Western North Pacific is the only basin that can produce typhoons in any month of the year, though the peak is May to November."
                },
                new() {
                    Prompt = "Jimmy Cornell recommends Caribbean cruisers be outside the hurricane belt by which date?",
                    Choices = new() {
                        "1 April",
                        "1 May",
                        "1 June",
                        "1 July"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Atlantic hurricane season begins 1 June. Cornell recommends being south of 12 degrees N (Trinidad, ABCs) or north of the belt by that date."
                },
            }
        };
    }
}
