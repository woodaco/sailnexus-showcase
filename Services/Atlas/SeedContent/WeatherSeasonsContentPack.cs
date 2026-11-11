using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Weather Seasons, Cruising Calendars, and Practical Weather Skills content
/// pack. Covers the "when to go where" knowledge every cruiser and
/// passage-maker needs: hurricane/typhoon/cyclone seasons, monsoon
/// patterns, regional wind regimes, month-by-month cruising calendars,
/// and the hands-on skills (cloud reading, GRIB interpretation,
/// barometer trends, storm tracking) required to make sound decisions
/// at sea.
///
/// Pillar coverage:
///   weather  (synoptic, tropical-systems, routing) — 14 entries
///   geography (cruising-grounds, famous-passages)  —  6 entries
///
/// Total: 20 entries + 60 glossary terms + 3 quizzes.
///
/// Sources include NOAA NHC, JTWC, UK Met Office, Jimmy Cornell's
/// World Cruising Routes, Chris Tibbs, the Ocean Cruising Club,
/// Rod Heikell, and Bureau of Meteorology (Australia).
/// </summary>
public class WeatherSeasonsContentPack : IAtlasContentPack
{
    public string PackId => "35-weather-seasons";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder W(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "weather", topic);

        CodexEntryBuilder G(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "geography", topic);

        //  GLOBAL WEATHER SYSTEMS & SEASONS (8 entries, pillar: weather)

        yield return W("tropical-systems")
            .Slug("hurricane-season-atlantic-complete")
            .Title("Atlantic Hurricane Season: The Complete Guide")
            .Subtitle("June 1 to November 30 -- peak months, storm categories, tracking tools, and what it means for your boat and your insurance")
            .Summary("The Atlantic hurricane season officially runs from June 1 through November 30, with peak activity from August through October. Every cruiser in the Caribbean, Gulf of Mexico, or US East Coast must understand the season's rhythm, the Saffir-Simpson scale, how to track storms, and the insurance implications of being in the wrong place at the wrong time.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "hurricane", "atlantic", "tropical", "insurance", "nhc", "season")
            .Prereqs("tropical-cyclones-seasons-and-tracks")
            .Related("typhoon-and-cyclone-seasons-worldwide", "caribbean-cruising-calendar", "storm-avoidance-and-tracking")
            .Citation("National Hurricane Center Tropical Cyclone Climatology", "NOAA NHC", 2024)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Body(
@"## The official season

The National Hurricane Center (NHC) defines the Atlantic hurricane season as June 1 through November 30 each year. NOAA begins issuing regular Tropical Weather Outlooks on May 15, roughly two weeks before the official start. While tropical systems can form outside these dates -- pre-season storms in May and post-season activity into December do occur -- the vast majority of named storms fall within the official window.

## Monthly rhythm

Not all months carry equal risk:

- **June**: Season opens. Activity is typically limited to the Gulf of Mexico and western Caribbean. The main development region (MDR) in the deep tropics is still too cool for vigorous storm formation.
- **July**: Moderate increase. Cape Verde-type storms begin to appear but are often weak or short-lived.
- **August**: The season accelerates sharply. Sea surface temperatures in the MDR climb above 26.5C (80F), and the African easterly jet begins launching tropical waves off the coast of West Africa. August produces roughly 25% of all named storms.
- **September**: Peak month. Historically, September accounts for more major hurricanes than any other month. The 'Cape Verde season' is in full swing -- storms form near the Cape Verde Islands and have thousands of miles of warm water to intensify over before reaching the Caribbean.
- **October**: Still dangerous. The MDR contracts, but Gulf and Caribbean storms remain common. Many of the most destructive landfalls in US history have occurred in October.
- **November**: Wind-down. Wind shear increases, sea temperatures begin to fall, and activity retreats to the southwestern Caribbean and western Gulf.

## The Saffir-Simpson Hurricane Wind Scale

The Saffir-Simpson scale classifies hurricanes by maximum sustained wind speed:

| Category | Winds (kt) | Winds (mph) | Damage potential |
|----------|-----------|-------------|------------------|
| TD | < 34 | < 39 | Tropical depression |
| TS | 34-63 | 39-73 | Tropical storm (named) |
| 1 | 64-82 | 74-95 | Some damage |
| 2 | 83-95 | 96-110 | Extensive damage |
| 3 | 96-112 | 111-129 | Devastating (major) |
| 4 | 113-136 | 130-156 | Catastrophic (major) |
| 5 | >= 137 | >= 157 | Catastrophic (major) |

Categories 3-5 are classified as **major hurricanes**. The scale addresses only wind speed -- it does not account for storm surge, rainfall flooding, or tornadoes, which often cause more casualties than the wind itself.

## Cape Verde vs Gulf storms

Atlantic hurricanes form via two primary mechanisms. **Cape Verde storms** develop from African easterly waves that roll off the west coast of Africa near the Cape Verde Islands, typically between August and October. These are the classic long-track hurricanes that cross the open Atlantic and can intensify into major storms. **Gulf and Caribbean storms** develop over warm water closer to land, with less lead time for preparation but often shorter duration.

## Tracking resources

- **NHC (nhc.noaa.gov)**: official advisories, track forecasts, and cone graphics every 6 hours during an active storm
- **Tropical Tidbits**: model comparison graphics, ensemble tracks, and intensity guidance used by professional forecasters
- **Windy / PredictWind**: animated GRIB overlays showing storm tracks relative to your position
- **Chris Parker's Marine Weather Center**: the offshore cruiser's go-to SSB/HF forecast for the Caribbean
- **VHF WX channels (US)**: NOAA Weather Radio broadcasts updated every 3-6 hours

## Insurance implications

Most bluewater hull insurance policies contain a **named-storm exclusion zone** during hurricane season, typically defined as the area between 12-40N latitude and 100-55W longitude from June 1 to November 30. If your vessel is within that zone during a named storm and sustains damage, coverage is void. Some policies allow you to remain in a designated hurricane hole south of 12N (Trinidad, Bonaire, Curacao, Grenada) with specific haul-out or tie-down requirements. Always read the exact wording of your policy -- the boundaries and conditions vary by insurer.

## The cruiser's calendar

The practical consequence of hurricane season is straightforward: most cruisers are **out of the Caribbean by late May** and do not return until November or December. The options during the off-season include heading south to Trinidad or the ABCs (below the traditional 12N insurance line), hauling out ashore in a hurricane-resistant facility, or sailing to Bermuda or the US East Coast and then north. The ARC fleet departs Las Palmas for St. Lucia in late November each year, perfectly timed for the post-season return.")
            .Build();

        yield return W("tropical-systems")
            .Slug("typhoon-and-cyclone-seasons-worldwide")
            .Title("Typhoon and Cyclone Seasons Worldwide")
            .Subtitle("Every major basin, its season dates, peak months, and what cruisers need to know")
            .Summary("Tropical cyclones occur in seven ocean basins, each with its own season, naming conventions, and warning agencies. The Western North Pacific produces typhoons year-round; the South Pacific and South Indian Ocean share a November-to-April cyclone season; and the North Indian Ocean has two distinct cyclone peaks. Understanding every basin is essential for circumnavigators and anyone cruising outside the Atlantic.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "typhoon", "cyclone", "basin", "jtwc", "dvorak", "season")
            .Prereqs("tropical-cyclones-seasons-and-tracks")
            .Related("hurricane-season-atlantic-complete", "monsoon-patterns-indian-ocean", "el-nino-la-nina-sailing-impact")
            .Citation("Joint Typhoon Warning Center Annual Tropical Cyclone Report", "JTWC", 2024)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Bureau of Meteorology Tropical Cyclone Outlook", "BoM Australia", 2024)
            .Body(
@"## The seven basins

Tropical cyclones form wherever sea surface temperatures exceed roughly 26.5C and the Coriolis force provides enough spin -- which means everywhere between about 5 and 30 degrees latitude over warm oceans. The world's forecasting agencies divide this into seven basins:

| Basin | Local name | Season | Peak | Warning agency |
|---|---|---|---|---|
| North Atlantic | Hurricane | 1 Jun - 30 Nov | Aug - Oct | NHC (NOAA) |
| Eastern North Pacific | Hurricane | 15 May - 30 Nov | Jul - Sep | NHC (NOAA) |
| Western North Pacific | Typhoon | Year-round | Jul - Nov | JMA / JTWC |
| North Indian Ocean | Cyclone | Apr - Jun, Oct - Dec | May, Nov | IMD / JTWC |
| South-West Indian Ocean | Cyclone | Nov - Apr | Jan - Mar | Meteo-France La Reunion |
| Australian region | Cyclone | Nov - Apr | Jan - Mar | BoM |
| South Pacific | Cyclone | 1 Nov - 30 Apr | Jan - Mar | Fiji Met / MetService NZ |

## Western North Pacific: the busiest basin on Earth

The Western North Pacific produces more tropical cyclones than any other basin -- an average of 26 named storms per year, about one-third of the global total. Unlike the Atlantic, it has **no defined off-season**. Typhoons can form in any month, though the vast majority occur between May and November, peaking in August and September. The Japan Meteorological Agency (JMA) is the designated Regional Specialized Meteorological Centre; the Joint Typhoon Warning Center (JTWC), operated by the US Navy, provides parallel forecasts.

Typhoon intensity classifications differ from the Atlantic. JMA uses 10-minute sustained winds, while JTWC uses 1-minute sustained winds (like the NHC). A system classified as a Category 4 equivalent by JTWC may be classified differently by JMA. The highest JMA classification is 'violent typhoon' (10-minute winds >= 105 kt).

## South Pacific and Australian cyclone seasons

The cyclone season for both basins runs from November 1 through April 30, with peak activity in January through March. For cruisers on the Coconut Milk Run, this creates the hard deadline: **arrive in New Zealand or haul out in Fiji by early November**. The insurance exclusion zones for the South Pacific typically require vessels to be south of about 20S or in an approved cyclone-rated marina.

The Australian region produces 10-13 cyclones per year on average. The most common tracks cross the coast of Western Australia (Pilbara and Kimberley regions) and Queensland's north coast. Cyclone Tracy, which destroyed Darwin on Christmas Day 1974, remains the defining event in Australian cyclone awareness.

## North Indian Ocean: the double season

The North Indian Ocean is unique in having **two cyclone peaks** -- one in April-June (pre-monsoon) and one in October-December (post-monsoon). The southwest monsoon itself (June-September) suppresses cyclone formation through strong vertical wind shear. The Bay of Bengal is far more active than the Arabian Sea, producing roughly four times as many cyclones.

For cruisers transiting the Indian Ocean, the passage timing through the Arabian Sea and Bay of Bengal must thread between monsoon seasons and cyclone windows -- a narrow corridor that demands careful planning.

## The Dvorak technique

Tropical cyclone intensity at sea is primarily estimated using the **Dvorak technique**, developed by Vernon Dvorak between 1969 and 1984. The method uses satellite imagery to assign a 'T-number' from T1.0 (minimal tropical depression) to T8.0 (the most intense cyclones possible). The T-number correlates to estimated maximum sustained winds and central pressure. The modern **Advanced Dvorak Technique (ADT)** automates much of the process but still relies on the core pattern recognition: eye shape, central dense overcast, banding features, and cloud-top temperatures.

## Implications for circumnavigators

A westabout circumnavigation must negotiate every major basin. The standard route -- Caribbean to Panama, Pacific to New Zealand, Indian Ocean to Red Sea, Mediterranean home -- is designed to stay ahead of each basin's cyclone season. The timing is tight: leave Panama in March-April, cross the Pacific May-October, transit the Indian Ocean December-March (northeast monsoon), enter the Red Sea by April, and be in the Mediterranean by May. There is almost no slack in this schedule, which is why Jimmy Cornell calls the timing of a circumnavigation 'a chess game played against the weather.'")
            .Build();

        yield return W("synoptic")
            .Slug("monsoon-patterns-indian-ocean")
            .Title("Monsoon Patterns and the Indian Ocean")
            .Subtitle("The SW and NE monsoons, transition periods, 2,000 years of dhow navigation, and modern cruising routes")
            .Summary("The Indian Ocean monsoon is the largest seasonal wind reversal on Earth, swinging from northeast in winter to southwest in summer. For two millennia, sailors from Arabia, India, and East Africa used this predictable cycle to drive commerce. Modern cruisers follow the same ancient rhythm: northeast monsoon for westbound passages, southwest monsoon for the return.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "monsoon", "indian-ocean", "dhow", "seasonal", "routing")
            .Prereqs("trade-winds-and-doldrums")
            .Related("indian-ocean-cruising", "southeast-asia-cruising-calendar", "typhoon-and-cyclone-seasons-worldwide")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Indian Ocean Cruising Guide", "Rod Heikell", 2020)
            .Citation("The Periplus of the Erythraean Sea", "Anonymous", 70)
            .Body(
@"## The mechanics of the monsoon

The monsoon is driven by differential heating between the Asian landmass and the Indian Ocean. In summer, the vast interior of India and Central Asia heats intensely, creating a deep thermal low. Moist oceanic air rushes in to fill the void -- the **southwest (SW) monsoon**, blowing from roughly May/June through September. In winter, the land cools rapidly, a high-pressure cell builds over Central Asia, and the flow reverses -- the **northeast (NE) monsoon**, blowing from November through March.

The result is a near-complete reversal of wind direction across the entire northern Indian Ocean, a phenomenon found nowhere else on Earth at this scale.

## The southwest monsoon (May/June - September)

The SW monsoon brings the Indian summer rains. For sailors, it means:

- **Strong, wet, and frequently stormy conditions** across the Arabian Sea and Bay of Bengal
- Sustained winds of 25-40 knots are common, with higher gusts in squalls
- The seas can be extremely rough, particularly in the western Arabian Sea (the Somali jet can exceed 40 knots)
- The Maldives, Sri Lanka, and India's west coast experience continuous heavy rain

Offshore sailing during the peak SW monsoon (June-August) is generally inadvisable for cruising yachts. Some experienced sailors use the monsoon's edges -- departing the Seychelles in August or September as the monsoon weakens, riding the still-favorable southwesterlies back toward Southeast Asia.

## The northeast monsoon (November - March)

The NE monsoon is the cruiser's friend. It brings:

- **Steady, dry, moderate winds** of 10-20 knots from the northeast
- Settled weather with good visibility
- Favorable conditions for westbound passages from Southeast Asia toward Sri Lanka, the Maldives, and East Africa

This is the traditional cruising window for the Indian Ocean. Boats departing Thailand or Malaysia in December ride the NE monsoon to Sri Lanka and the Maldives in January-February, then continue to the Seychelles, Madagascar, or the Red Sea before the SW monsoon sets in.

## The transitions: April-May and October-November

The transition periods between monsoons are characterized by light and variable winds, oppressive heat, and the risk of **tropical cyclones** -- particularly in the Bay of Bengal and the North Indian Ocean. The pre-monsoon transition (April-May) and the post-monsoon transition (October-November) are when most North Indian Ocean cyclones form. Cruisers generally try to be well-established on their route or in port during these unsettled windows.

## 2,000 years of monsoon navigation

Arab and Indian sailors were exploiting the monsoon cycle at least as early as the 1st century CE. The *Periplus of the Erythraean Sea*, a Greek merchant's guide from around 70 CE, describes the monsoon-driven trade routes between the Red Sea, East Africa, India, and Southeast Asia. Dhow traders would depart Arabia in November on the NE monsoon, trade along the Indian coast and East Africa, and return the following year on the SW monsoon. This was the original two-way ocean highway -- reliable, predictable, and requiring no technology beyond a hull, a lateen sail, and knowledge of the seasons.

## Modern cruising routes

The standard Indian Ocean cruising circuit follows the dhow traders' pattern:

1. **December-January**: Depart Thailand/Malaysia on the NE monsoon
2. **January-February**: Cross to Sri Lanka and the Maldives
3. **February-March**: Continue to the Seychelles or Chagos Archipelago
4. **March-April**: Transit to the Red Sea before the SW monsoon arrives
5. **Alternative**: Some boats continue south to Madagascar and the Mozambique Channel, then around the Cape of Good Hope to the Atlantic

The key constraint is the SW monsoon. You must be out of the Arabian Sea and into the Red Sea (or south of the cyclone belt) by May at the latest. Boats that miss this window face the choice of waiting six months in a tropical port or attempting a dangerous passage through the peak monsoon.")
            .Build();

        yield return W("synoptic")
            .Slug("mediterranean-seasonal-winds")
            .Title("Mediterranean Seasonal Winds")
            .Subtitle("Mistral, Meltemi, Bora, Sirocco, and the named winds that define Mediterranean sailing")
            .Summary("The Mediterranean has more named winds than any other sea on Earth. Each has its own character, season, and sailing implications. The Mistral funnels down the Rhone Valley at gale force; the Meltemi dominates the Aegean from June through September; the Bora drops off the Adriatic mountains without warning; and the Sirocco carries Saharan dust north across the entire basin.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "mediterranean", "mistral", "meltemi", "bora", "sirocco", "named-winds")
            .Related("mediterranean-cruising-grounds", "mediterranean-cruising-calendar", "microclimate-effects-coastal")
            .Citation("The Adlard Coles Book of Mediterranean Cruising", "Rod Heikell", 2017)
            .Citation("Mediterranean Pilot (Admiralty)", "UK Hydrographic Office", 2022)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## Why so many named winds?

The Mediterranean is nearly enclosed, flanked by mountain ranges on three sides, and influenced by both the Atlantic weather systems to the west and the Saharan heat engine to the south. This geometry creates a complex web of channeled, accelerated, and thermally driven wind patterns that sailors have named and feared for millennia. Homer knew the Boreas; Roman sailors cursed the Africus.

## The Mistral

- **Direction**: Northwest (NW)
- **Region**: Gulf of Lion, western Mediterranean, Rhone Valley
- **Season**: Year-round, strongest in winter and spring
- **Typical strength**: 25-40 knots sustained, gusts to 60+ knots
- **Character**: Cold, dry, clear-sky wind channeled down the Rhone Valley between the Alps and the Massif Central

The Mistral is the dominant wind of the western Mediterranean. It can blow for 3-6 days continuously, with brutal strength in the Gulf of Lion. It reaches the Balearics as a weakened but still significant northwesterly. Passage from the Balearics to mainland France during a Mistral event can produce 6-meter seas in the Gulf of Lion. The classic warning sign is a crystal-clear sky with a sharp drop in temperature.

## The Meltemi (Etesian)

- **Direction**: North to northeast (N-NE)
- **Region**: Aegean Sea, eastern Mediterranean
- **Season**: Mid-May through mid-September, peak July-August
- **Typical strength**: 15-25 knots, reaching 30-40 knots in peak season
- **Character**: Dry, strong, persistent -- the Aegean's summer signature

The Meltemi (the ancient Etesian winds, from the Greek 'etesios' meaning annual) is the defining feature of Aegean sailing. It accelerates through the channels between the Cycladic islands, creating localized venturi effects that can add 10-15 knots to the ambient wind. The Meltemi typically builds from late morning, peaks in the afternoon at Force 5-7, and can die at sunset or persist for days during strong episodes. Southbound sailing in the Cyclades during Meltemi season is exhilarating -- fast beam reaches between islands. Northbound is a hard slog to windward.

In June, the Meltemi is moderate (12-20 knots) and manageable. By late July and August, sustained 30-knot days are common, and some charter companies restrict novice sailors from certain Cycladic routes.

## The Bora

- **Direction**: Northeast (NE), katabatic
- **Region**: Northern Adriatic, Dalmatian coast, Trieste to Split
- **Season**: Primarily winter (October-March), but can occur year-round
- **Typical strength**: 30-50 knots, gusts over 60 knots
- **Character**: Violent katabatic wind descending from the Balkan mountains with almost no warning

The Bora is the Adriatic's most dangerous wind. Cold continental air masses build behind the Dinaric Alps, then spill over the mountain passes in a sudden cascade. The Bora can go from 5 knots to 45 knots in minutes. It is most severe at Trieste, Senj, and the Velebit Channel. In summer, Bora events are shorter and less intense but can still catch unprepared sailors. Reliable forecasting has improved, but the Bora's onset speed demands that Adriatic cruisers monitor forecasts daily and have contingency plans for shelter.

## The Sirocco (Scirocco)

- **Direction**: South to southeast (S-SE)
- **Region**: Entire Mediterranean, originating from the Sahara
- **Season**: Spring and autumn primarily
- **Typical strength**: 15-30 knots, occasionally 40+ knots
- **Character**: Warm, moist, dust-laden wind that can reduce visibility and coat every surface on the boat with fine red sand

The Sirocco originates as a hot, dry wind over the Sahara. As it crosses the Mediterranean, it picks up moisture and arrives in southern Europe as a warm, humid, and often oppressive wind. It can persist for 3-5 days and is associated with low visibility, rough seas, and a distinctive orange-brown haze. The Sirocco creates uncomfortable southerly swells in normally sheltered north-facing anchorages.

## Other named winds

- **Tramontane**: A northwesterly wind similar to the Mistral, affecting the coast from the Pyrenees to Corsica
- **Levante**: An easterly wind through the Strait of Gibraltar, bringing moisture and fog; it can blow 25-40 knots for days
- **Gregale**: A strong northeasterly affecting Malta, Sicily, and the central Mediterranean; most common in winter
- **Libeccio**: A southwesterly wind in the Tyrrhenian Sea, often bringing rain and rough seas to Corsica and Sardinia
- **Ponente**: A gentle westerly, the most pleasant of the Mediterranean winds, often the afternoon sea breeze in the western basin

## Practical implications

The Mediterranean sailor must think seasonally. In the Aegean, plan routes around the Meltemi -- sail the Cyclades in June or September when it moderates. In the Adriatic, respect the Bora -- never anchor in an exposed northeast-facing bay in winter without watching the forecast. In the western Med, check the Mistral forecast before any passage crossing the Gulf of Lion. And everywhere in the Med, know that the named winds are not abstract meteorological concepts -- they are the lived reality of sailing in this extraordinary sea.")
            .Build();

        yield return W("routing")
            .Slug("weather-windows-and-passage-timing")
            .Title("Weather Windows and Passage Timing")
            .Subtitle("How to identify a departure window, the 48-hour rule, and when NOT to leave port")
            .Summary("A weather window is a period of favorable or at least manageable conditions between weather systems -- the gap in which experienced offshore sailors choose to depart. Finding, evaluating, and committing to a weather window is the most important tactical skill in passage-making, and getting it wrong is the most common cause of miserable or dangerous voyages.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "routing", "passage-timing", "grib", "departure", "offshore")
            .Prereqs("grib-files-and-weather-routing", "synoptic-chart-basics")
            .Related("hurricane-season-atlantic-complete", "routing-across-oceans", "using-grib-files-practically")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Body(
@"## What a weather window is

A weather window is a period -- typically 3-7 days -- between weather systems when wind and sea conditions are manageable for your boat and crew. In mid-latitudes, weather systems march through at intervals, and the gap between the passage of one cold front and the approach of the next is your window. In the tropics, the window might be the days between tropical disturbances or a pause in the monsoon pattern.

## The 48-hour rule

A practical guideline used by many experienced offshore sailors: **you need at least 48 hours of reliable forecast data showing acceptable conditions before committing to a departure**. If the forecast shows a favorable first day but becomes uncertain by day two, you do not have a window -- you have a gamble.

This rule scales with passage length. For a 24-hour coastal hop, a solid 48-hour forecast may be plenty. For an Atlantic crossing, you want 5-7 days of confidence in the initial conditions and a clear sense of the large-scale pattern for the remainder.

## How to evaluate a window

1. **Download the latest GRIB data** -- GFS and ECMWF models, at least 0.25-degree resolution. Compare both models. If they agree, confidence is higher.
2. **Check the synoptic chart** -- where are the highs, lows, and fronts? What is moving toward you?
3. **Look at the barometer** -- is it rising (fair weather building) or falling (system approaching)?
4. **Assess the sea state** -- even after the wind drops, the swell takes 12-24 hours to subside. A window that opens with big leftover swell is not yet fully open.
5. **Consider the forecast confidence horizon** -- GRIB models are generally reliable to 3 days, useful to 5 days, and speculative beyond 7 days. Do not count on a 'window' that depends on a 7-day forecast holding.

## When NOT to leave

- **The barometer is falling and the forecast is deteriorating** -- the most obvious no-go
- **Two models disagree significantly** -- when GFS and ECMWF diverge on timing or track of a system, uncertainty is too high
- **The crew is not ready** -- fatigue, illness, or incomplete provisioning are legitimate reasons to wait. The ocean does not care about your schedule.
- **A system is forecast to cross your route** -- even if conditions at departure are perfect, sailing into a front or low is not using a window; it is using a trap
- **Leftover swell from a previous storm** -- large residual swell with a new wind from a different direction creates confused, uncomfortable, and potentially dangerous seas

## Real example: good vs bad departure timing

**Good timing**: A low passes through on Monday, the barometer rises Tuesday, GRIB shows 15-knot following winds Wednesday through Friday, and the next system is forecast for Saturday. You depart Wednesday morning with 72 hours of favorable sailing ahead.

**Bad timing**: The same low passes Monday, conditions improve briefly Tuesday afternoon, but GRIB shows another deep low arriving Wednesday evening. The 'window' is 24 hours at best, and if the forecast is off by half a day, you will be caught at sea in deteriorating conditions. You wait.

## The psychological trap

The greatest danger in weather window evaluation is **departure pressure** -- the urge to leave because you have been waiting, because others are leaving, because your visa is expiring, or because you are simply bored. More experienced sailors wait longer because they have been caught out before. The rule is simple: the weather does not know your schedule. You leave when the weather says you can, not when your calendar says you should.

## Seasonal windows

Some passages have inherent seasonal windows:
- **English Channel to Biscay**: Best in settled summer high pressure (June-August), avoid autumn gales
- **Caribbean departure for Bermuda**: Wait for northers to pass (April-May), leave in the gap
- **New Zealand to Fiji**: November departure window before cyclone season fully develops
- **Red Sea northbound**: March-April, between the NE monsoon weakening and the summer northerlies strengthening")
            .Build();

        yield return W("synoptic")
            .Slug("el-nino-la-nina-sailing-impact")
            .Title("El Nino and La Nina: Impact on Sailing Worldwide")
            .Subtitle("How the ENSO cycle shifts hurricane tracks, alters trade winds, and reshapes passage planning")
            .Summary("The El Nino-Southern Oscillation (ENSO) is the single largest driver of year-to-year variability in global weather. El Nino suppresses Atlantic hurricanes but energizes Pacific typhoons. La Nina does the reverse. For cruisers planning passages a year or more ahead, understanding where the ENSO cycle stands is fundamental to route and timing decisions.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "el-nino", "la-nina", "enso", "hurricane", "typhoon", "climate")
            .Prereqs("tropical-cyclones-seasons-and-tracks")
            .Related("hurricane-season-atlantic-complete", "typhoon-and-cyclone-seasons-worldwide", "trade-winds-and-doldrums")
            .Citation("NOAA Climate Prediction Center ENSO Diagnostics", "NOAA CPC", 2024)
            .Citation("Impacts of El Nino and La Nina on the Hurricane Season", "NOAA Climate.gov", 2024)
            .Body(
@"## What ENSO is

ENSO (El Nino-Southern Oscillation) is a coupled ocean-atmosphere phenomenon in the tropical Pacific. In its neutral state, the trade winds blow westward across the Pacific, piling warm water in the western Pacific (Indonesia, Australia) and allowing cold water to upwell along the coast of South America.

**El Nino**: The trade winds weaken or reverse. Warm water sloshes eastward across the Pacific, raising sea surface temperatures in the central and eastern tropical Pacific by 1-3C above normal. Atmospheric convection shifts eastward with the warm water.

**La Nina**: The trade winds strengthen. Cold water upwelling along South America intensifies, and the western Pacific warm pool contracts westward. Sea surface temperatures in the central and eastern Pacific drop below normal.

The cycle is irregular, occurring every 2-7 years, with each phase typically lasting 9-12 months.

## Atlantic hurricane season impact

**El Nino suppresses Atlantic hurricanes.** The mechanism is vertical wind shear: El Nino increases upper-level westerly winds over the Caribbean and tropical Atlantic, which shears the tops off developing tropical storms. El Nino years typically produce 30-40% fewer named storms and significantly fewer major hurricanes in the Atlantic.

**La Nina enhances Atlantic hurricanes.** Reduced wind shear allows storms to organize and intensify. The most destructive Atlantic hurricane seasons in recent decades -- 2005 (Katrina, Rita, Wilma), 2017 (Harvey, Irma, Maria), 2020 (record 30 named storms) -- have been La Nina or ENSO-neutral years.

## Pacific and Indian Ocean impacts

The effects reverse in the Pacific. **El Nino years** produce more typhoons in the central North Pacific (near Hawaii) and shift typhoon formation eastward in the western Pacific, potentially bringing storms closer to island cruising grounds. **La Nina years** suppress central Pacific activity but can enhance typhoon formation in the far western Pacific.

In the Australian region, El Nino typically reduces cyclone activity and drought conditions prevail over eastern Australia. La Nina increases cyclone risk and brings flooding rains.

The Indian Ocean has a more complex relationship with ENSO. El Nino tends to strengthen the Indian Ocean Dipole (IOD), which can independently affect cyclone tracks and monsoon intensity.

## What this means for cruisers

ENSO does not change the fundamentals of seasonal planning, but it shifts the probabilities:

- **Planning a Caribbean season during El Nino?** Statistically lower hurricane risk, but never zero. Do not become complacent.
- **Crossing the Pacific during La Nina?** Potentially stronger and more reliable southeast trades, which is favorable for the Coconut Milk Run.
- **Crossing the Pacific during El Nino?** Weaker trades, more calms, and potentially more squally weather in the ITCZ. Budget extra fuel and time.
- **Australian cyclone season during La Nina?** Higher risk. Consider hauling out earlier or choosing a more protected location.

## How to track ENSO

The NOAA Climate Prediction Center issues monthly ENSO diagnostics and forecasts. The key indicator is the **Nino 3.4 index** -- the sea surface temperature anomaly in a defined region of the central tropical Pacific. Values above +0.5C for at least 5 consecutive overlapping 3-month periods indicate El Nino; below -0.5C indicates La Nina. NOAA also issues probabilistic forecasts showing the likelihood of each phase for the coming 9 months, allowing cruisers to factor ENSO into passage planning well in advance.")
            .Build();

        yield return W("routing")
            .Slug("microclimate-effects-coastal")
            .Title("Microclimate Effects for Coastal Sailors")
            .Subtitle("Land and sea breezes, katabatic winds, funnel effects, fog formation, and thermal winds in enclosed bays")
            .Summary("The big-picture weather forecast tells you what the synoptic wind will do. But coastal sailing lives in the microclimates: the sea breeze that fills every afternoon, the katabatic blast that roars down a valley at dusk, the fog that forms where cold current meets warm air, and the venturi effect that doubles the wind in a narrow channel. Understanding these local effects is the difference between a good day and a frightening one.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "coastal", "sea-breeze", "katabatic", "fog", "venturi", "thermal")
            .Prereqs("sea-breezes-and-thermal-effects")
            .Related("mediterranean-seasonal-winds", "fog-and-visibility", "weather-windows-and-passage-timing")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Citation("Instant Weather Forecasting", "Alan Watts", 2016)
            .Body(
@"## The land/sea breeze cycle in detail

The diurnal land/sea breeze cycle is the most predictable microclimate effect in coastal sailing. On a clear, sunny day:

**Morning (0700-1000)**: The land begins to heat. A weak land breeze from overnight may still be blowing. The gradient (synoptic) wind dominates.

**Late morning (1000-1200)**: The sea breeze begins to fill, typically perpendicular to the coast. If the gradient wind opposes it, there may be a calm period -- the 'sea breeze front' -- before the thermal flow wins. If the gradient wind reinforces it, the sea breeze adds to the existing wind.

**Afternoon peak (1300-1600)**: The sea breeze reaches full strength -- typically 8-15 knots on most temperate coasts, up to 20 knots in hot climates with high terrain near shore. The breeze veers clockwise through the afternoon in the Northern Hemisphere due to Coriolis effect.

**Evening decay (1700-1900)**: As the land cools, the thermal gradient weakens and the sea breeze dies. Coastal sailors plan to be anchored by this time.

**Night (2100-0500)**: The land cools below the sea surface temperature, and a weak **land breeze** develops, flowing from shore to sea. Typically 3-8 knots. Sailors departing early can use the land breeze to carry them offshore before the sea breeze fills.

## Katabatic winds

A katabatic wind is cold, dense air that flows downhill under gravity -- literally 'going down' from the Greek. In coastal sailing, katabatic winds are encountered wherever mountains or high terrain abut the coast:

- **Patagonian channels**: Williwaws descend from glaciers at 60+ knots with minimal warning
- **Greek islands**: In winter, cold air spilling off mountainous islands can create localized 30-40 knot gusts in otherwise light conditions
- **Norwegian fjords**: Cold air drainage from snowfields and glaciers
- **Bora (Adriatic)**: The classic large-scale katabatic wind

The key characteristic of katabatic winds is their **suddenness and locality**. They can affect one anchorage violently while a bay one mile away remains calm. Anchor with this in mind -- choose bays that are not beneath steep terrain with cold air sources above.

## Funnel effects and venturi acceleration

When wind flows through a constriction -- a narrow channel between islands, a gap between mountains, or a river valley leading to the coast -- it accelerates. The venturi effect (named for the physicist Giovanni Venturi) can double the ambient wind speed in a tight gap.

Critical areas:
- **Strait of Gibraltar**: The Levante (easterly) accelerates to 25-40 knots through the 8-mile-wide strait
- **Cycladic channels**: The Meltemi accelerates between Greek islands, particularly in the narrow passages south of Mykonos, Paros, and Naxos
- **San Francisco Bay**: The gap in the Coast Range channels Pacific air inland at 25-30 knots on summer afternoons
- **Strait of Messina**: Wind funnels between Sicily and mainland Italy

## Fog formation in cold-current regions

Where cold ocean currents run close to warm land, fog is a persistent hazard:

- **California coast**: The cold California Current meets warm continental air, producing dense advection fog from May through September. San Francisco's summer fog is legendary.
- **English Channel and North Sea**: The cool North Atlantic Drift meets warm continental air, particularly in spring and early summer
- **Grand Banks (Newfoundland)**: Where the cold Labrador Current meets the warm Gulf Stream -- one of the foggiest places on Earth
- **Namibian coast**: The cold Benguela Current creates persistent coastal fog

For sailors, fog means reduced visibility, increased collision risk, reliance on radar and AIS, and the need for proper sound signals under COLREGS.

## Thermal winds in enclosed bays

Enclosed or semi-enclosed bays develop their own thermal wind systems. The surrounding terrain heats unevenly, creating micro-pressure gradients that generate local winds unrelated to the synoptic pattern. Lake sailing is dominated by these effects, but coastal harbors and large bays experience them too. The practical lesson: the wind at your anchorage may be completely different from the offshore forecast.")
            .Build();

        yield return W("routing")
            .Slug("winter-sailing-and-offshore-seasons")
            .Title("Winter Sailing and Off-Season Windows")
            .Subtitle("The snowbird fleet, winter Med options, Pacific Northwest storm watching, and Southern Ocean summer")
            .Summary("Most cruising guides focus on the peak season, but sailing does not stop when the calendar turns. The Caribbean winter is prime season. The Mediterranean winter is quiet but not impossible. The Pacific Northwest in November is dramatic. And the Southern Ocean's brief summer opens windows to the wildest waters on Earth. Understanding the off-season is what separates a summer sailor from a year-round voyager.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "winter", "off-season", "snowbird", "southern-ocean", "routing")
            .Related("caribbean-cruising-calendar", "mediterranean-cruising-calendar", "high-latitude-cruising-windows")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Body(
@"## The Caribbean in winter: peak season

The Caribbean's 'winter' (December through April) is its finest sailing season. The northeast trade winds blow at a steady 15-20 knots, the skies are clear, and the seas are moderate. This is when the snowbird fleet -- boats from the US East Coast, Europe, and beyond -- fills the anchorages. Air temperatures sit at 24-28C (75-82F), water temperatures at 26-28C (79-82F). The flip side: marinas are full, prices peak, and popular anchorages like the Tobago Cays or BVI can feel crowded.

By late April, the trades begin to weaken, humidity rises, and the transition toward hurricane season begins. May is the shoulder month -- cheaper, quieter, but with increasingly unsettled weather.

## The Mediterranean in winter

Most cruising boats in the Med haul out by October and do not splash until April. But a small, hardy community sails through the winter:

- **Southern Med (Greece, Turkey, Tunisia)**: Milder than the north, with some settled periods between fronts. Water temperatures drop to 15-18C (59-64F), air to 10-15C (50-59F). Gales are frequent but short.
- **Western Med (Balearics, Sardinia)**: Mistral events bring cold, violent weather, but between them, winter sailing can be beautiful -- empty anchorages, clear air, and dramatic light.
- **The Canary Islands**: Year-round sailing with winter temperatures of 18-22C (64-72F) and trade winds. Many boats stage here for the ARC in November.

Winter Med sailing requires a well-equipped boat (heating, storm sails, good foul-weather gear) and a willingness to be flexible with timing. The reward is the Mediterranean without the crowds and at a fraction of the summer cost.

## New England and the US East Coast in autumn

New England's fall sailing season (September-October) is one of the best-kept secrets in American cruising. The summer crowds have departed, the foliage is spectacular from the water, and the sailing can be superb -- warm air (15-22C / 59-72F), cool water, and reliable southwest breezes. The first nor'easters typically arrive in November, marking the end of the season.

Further south, the Chesapeake Bay extends into November, and the Intracoastal Waterway (ICW) sees a steady stream of southbound boats from October through December as the snowbird migration begins.

## Pacific Northwest in the off-season

The PNW sailing season officially runs June through September, but adventurous sailors extend it in both directions. October brings the first rain and the tail end of the good weather. November through March is storm season -- fierce Pacific systems bring sustained 40-50 knot winds and enormous swell to the outer coast. Storm watching from a protected anchorage in the San Juans or Gulf Islands is an experience, but offshore sailing in PNW winter requires serious preparation and a boat built for it.

## Southern Ocean summer windows

The Southern Ocean -- the band of water south of 40S -- has no 'good' season, only a 'less bad' one. The austral summer (December through March) brings:

- Longer daylight hours (critical at high latitudes)
- Slightly moderated storm frequency (but still plenty of gales)
- Reduced sea ice extent
- The window for Cape Horn roundings, South Georgia expeditions, and Antarctic approaches

Even in midsummer, 50-knot winds and 6-meter seas are routine at these latitudes. The window is not about comfort; it is about feasibility.

## The lesson

Off-season sailing is not inferior sailing. It is different sailing -- quieter, cheaper, more demanding, and often more rewarding. The key is matching your boat's capability and your crew's experience to the conditions, and being willing to wait when the weather demands it.")
            .Build();

        yield return W("synoptic")
            .Slug("reading-clouds-for-sailors")
            .Title("Reading Clouds for Sailors")
            .Subtitle("What the sky is telling you -- cloud types, what they predict, and what to do about it")
            .Summary("Before GRIB files and satellite phones, sailors read the sky. The skill remains essential: clouds tell you what the atmosphere is doing right now, not what a computer model predicted 6 hours ago. Cirrus means a front is approaching. Cumulonimbus means a squall is imminent. Altocumulus castellanus warns of afternoon thunderstorms. Each cloud type is a signal, and experienced sailors decode them automatically.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "clouds", "forecasting", "observation", "seamanship")
            .Related("cold-fronts-warm-fronts-occluded", "squalls-and-thunderstorm-cells", "barometer-trends-detailed")
            .Citation("Instant Weather Forecasting", "Alan Watts", 2016)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("The Cloud Spotter's Guide", "Gavin Pretor-Pinney", 2006)
            .Body(
@"## The three cloud families

Clouds are classified by altitude and form into three families, plus one special category:

**High clouds (above 20,000 ft / 6,000 m)**:
- **Cirrus (Ci)**: Thin, wispy, hair-like ice crystal clouds. High-altitude wind streaks them across the sky. Cirrus is the first sign of an approaching warm front, often appearing 24-36 hours before the front arrives. 'Mare's tails' -- hooked cirrus -- indicate strong upper-level winds and suggest the front is active.
- **Cirrostratus (Cs)**: A thin, milky veil that covers the sky and produces a halo around the sun or moon. If you see a halo, a front is 12-24 hours away. This is one of the most reliable visual weather indicators at sea.
- **Cirrocumulus (Cc)**: Small, high, rippled cloudlets ('mackerel sky'). Often appear ahead of a front. 'Mackerel sky, mackerel sky, not long wet and not long dry' is an old sailor's rhyme that holds true.

**Mid-level clouds (6,500-20,000 ft / 2,000-6,000 m)**:
- **Altostratus (As)**: A grey, featureless layer that gradually thickens until it obscures the sun. When altostratus follows cirrostratus, the warm front is now 6-12 hours away and rain is coming.
- **Altocumulus (Ac)**: Rounded grey and white puffs, often in rows or sheets. Generally benign. But **altocumulus castellanus** -- altocumulus with turret-like vertical development -- is a warning of atmospheric instability. If you see castellanus in the morning, expect thunderstorms by afternoon.

**Low clouds (below 6,500 ft / 2,000 m)**:
- **Stratus (St)**: A flat, grey, featureless layer. Associated with drizzle and poor visibility. Common in stable, moist air masses and coastal regions with cold currents.
- **Stratocumulus (Sc)**: Low, lumpy, grey clouds in patches or sheets. Common after a cold front passes, during the transition back to settled weather.
- **Nimbostratus (Ns)**: Thick, dark, rain-bearing cloud. When nimbostratus fills the sky, continuous rain or snow is falling and the warm front is at or near your position.

**Vertical development clouds**:
- **Cumulus (Cu)**: Fair-weather cumulus are small, white, fluffy clouds with flat bases -- the 'cotton ball' clouds of a pleasant sailing day. They indicate convection but not enough moisture for rain.
- **Towering cumulus (TCu)**: When cumulus grows tall, with cauliflower-like tops reaching into mid-levels, it signals growing instability. Showers are possible.
- **Cumulonimbus (Cb)**: The thunderstorm cloud. An anvil-topped tower reaching 40,000 feet or higher. Cumulonimbus produces squalls, lightning, hail, and violent wind shifts. If you see one developing or approaching, **reef now**.

## Special cloud indicators

- **Lenticular clouds**: Smooth, lens-shaped clouds that form over or downwind of mountains. They indicate strong mountain waves and turbulent wind flow. Common near mountainous islands (Canaries, Corsica, New Zealand).
- **Mammatus clouds**: Bulging, pouch-like formations hanging from the underside of cumulonimbus anvils. They indicate severe turbulence and powerful updrafts/downdrafts in the storm above. Dramatic to look at; keep your distance.
- **Wall cloud**: A lowered area of cloud base beneath a severe thunderstorm. In maritime contexts, a wall cloud approaching from the horizon is a clear signal to prepare for violent squalls.

## The practical sequence

A classic warm front approach, as seen from a boat:

1. Cirrus appears in the west (24-36 hours)
2. Cirrostratus follows -- look for the halo (12-24 hours)
3. Altostratus thickens, sun becomes dim (6-12 hours)
4. Nimbostratus arrives -- continuous rain begins (at the front)
5. Rain stops, wind veers, warm sector air mass arrives
6. Watch the western sky for the cold front's cumulonimbus line

## The sailor's rule

**When in doubt, look up.** The sky is the most immediate, most local, and most honest weather instrument you have. GRIB files show a model's best guess from 6 hours ago. The clouds above your mast show reality, right now.")
            .Build();

        yield return W("synoptic")
            .Slug("barometer-trends-detailed")
            .Title("Barometer Trends: The Sailor's Crystal Ball")
            .Subtitle("Normal pressure, rapid falls, the 'high before the storm' trap, and how to read your barometer like a professional")
            .Summary("The barometer is the single most important weather instrument on a boat. A steady barometer means stable conditions. A falling barometer warns of approaching weather. A rapid fall signals a deepening low or an approaching storm. But the barometer can also deceive: the calm before a tropical system can show a deceptively high reading. Understanding the nuances of barometric pressure is essential for every offshore sailor.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "barometer", "pressure", "forecasting", "instrument")
            .Prereqs("synoptic-chart-basics")
            .Related("reading-clouds-for-sailors", "cold-fronts-warm-fronts-occluded", "weather-windows-and-passage-timing")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("Instant Weather Forecasting", "Alan Watts", 2016)
            .Citation("Mariner's Weather Handbook", "Steve Dashew", 2009)
            .Body(
@"## The baseline: normal pressure

Standard sea-level atmospheric pressure is 1013.25 hPa (29.92 inHg). In practice, 'normal' varies by location and season:

- **Tropics**: 1010-1015 hPa year-round, with very little day-to-day variation. The diurnal cycle (pressure rises in the morning, dips in the afternoon, rises again in the evening) is more prominent than synoptic changes.
- **Mid-latitudes**: 995-1035 hPa, with large swings as weather systems pass. A high-pressure cell might bring 1030 hPa; a deep low, 980 hPa or less.
- **High latitudes**: Even wider variation. Southern Ocean lows routinely drop below 970 hPa.

The first step in using a barometer is to **know what is normal for your location and season**. A reading of 1005 hPa in the tropics is cause for concern; in the North Sea in winter, it is Tuesday.

## Rate of change matters more than absolute value

The most important number is not the current pressure but the **trend** -- how fast it is changing and in which direction.

| Trend (3-hour change) | Interpretation |
|---|---|
| Steady (< 1 hPa) | No significant change expected |
| Slowly falling (1-3 hPa / 3 hr) | Weather deteriorating, front or low approaching |
| Rapidly falling (3-6 hPa / 3 hr) | Storm approaching. Take action. |
| Very rapidly falling (> 6 hPa / 3 hr) | Dangerous storm imminent. Severe conditions likely. |
| Slowly rising (1-3 hPa / 3 hr) | Weather improving, system moving away |
| Rapidly rising (> 3 hPa / 3 hr) | Cold front has passed. Gusty conditions likely during the transition, improving conditions follow. |

A **fall of 5 hPa or more in 3 hours** is a red flag in any latitude. In the tropics, where pressure variations are normally minimal, a fall of just 3 hPa in 3 hours demands immediate attention -- it may indicate a tropical system.

## The 'high before the storm' trap

A dangerous pattern occurs ahead of tropical storms and some intense mid-latitude lows. The outer circulation of the approaching system creates a temporary ridge of high pressure ahead of it. The barometer may actually **rise** for 12-24 hours before the system arrives, creating a false sense of improving weather. When the pressure then begins to fall, it falls fast, and the sailor who was reassured by the earlier rise has less time to prepare.

The counter: **always cross-reference the barometer with forecasts and sky observations**. A rising barometer with deteriorating cloud patterns (increasing cirrus, thickening overcast) is not good news -- it is the high before the storm.

## The diurnal pressure cycle in the tropics

In tropical latitudes, the atmosphere has a regular daily pressure cycle with two peaks (around 1000 and 2200 local time) and two troughs (around 0400 and 1600 local time), with an amplitude of 1-3 hPa. This cycle is driven by atmospheric tides and solar heating.

The diurnal cycle is so reliable that any departure from it is a warning sign. If the expected evening rise does not occur, or if the morning peak is lower than the previous morning's, something is disrupting the normal pattern -- possibly a tropical disturbance.

## Recording and trending

Log the barometer reading every 3 hours. Better yet, use a barograph (recording barometer) or a digital barometer with a trend graph. The pattern over 24-48 hours tells you far more than any single reading. Modern marine barometers typically display a 24-hour or 48-hour graph that makes trends immediately visible.

## Historical barometer navigation

Before electronic forecasting, the barometer was the primary storm warning device at sea. Captains kept meticulous pressure logs and used rules of thumb:
- 'Long foretold, long last; short notice, soon past' -- a gradual pressure fall means prolonged bad weather; a sharp drop means a short, violent blow
- Buys Ballot's Law combined with the barometer: face the wind, low pressure is to your left (Northern Hemisphere), and a falling barometer tells you the low is approaching

These methods remain valid. The barometer does not need satellite data, internet access, or electricity. It works on every ocean, in every condition, always.")
            .Build();

        //  PRACTICAL WEATHER SKILLS (6 entries, pillar: weather)

        yield return W("routing")
            .Slug("using-grib-files-practically")
            .Title("Using GRIB Files Practically")
            .Subtitle("Where to download, how to read wind barbs, model reliability horizons, and why resolution matters")
            .Summary("GRIB files are the bread and butter of modern offshore weather planning. But downloading a file is only the first step -- you need to know how to read wind barbs, interpret pressure contours, compare ensemble models, and understand how far ahead the forecast is trustworthy. This is the practical guide to making GRIB data work for passage decisions.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "grib", "routing", "software", "models", "offshore")
            .Prereqs("grib-files-and-weather-routing")
            .Related("weather-windows-and-passage-timing", "routing-software-for-cruisers", "vhf-weather-forecasts-at-sea")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Body(
@"## Where to get GRIB files

**In port (full internet)**:
- **PredictWind Offshore**: multi-model access (GFS, ECMWF, UKMO), excellent interface, subscription required
- **LuckGrib** (Mac/iOS): direct download from multiple sources, outstanding GRIB viewer
- **Expedition**: professional-grade, favored by racing programs
- **OpenCPN with GRIB plugin**: free, open source, capable
- **Windy.com**: browser-based visualization of multiple models
- **XyGrib / QtVlm**: free desktop viewers with download capability

**Offshore (limited bandwidth)**:
- **SailDocs**: send an email request to query@saildocs.com specifying model, area, parameters, and resolution. Works via SailMail, Winlink, or any satellite email. Response is a compressed GRIB attachment.
- **PredictWind Offshore app**: optimized for satellite data connections, automatically manages file sizes
- **Iridium GO / Certus**: direct download possible with higher bandwidth
- **Starlink at sea**: full internet offshore (where available), making GRIB access trivial

## Reading wind barbs

GRIB viewers display wind data as colored arrows or traditional wind barbs:

- A **short barb** = 5 knots
- A **long barb** = 10 knots
- A **pennant** (filled triangle) = 50 knots
- Barbs point in the direction the wind is coming FROM

Example: a wind barb with one pennant, one long barb, and one short barb means 65 knots (50+10+5). The barb's orientation shows direction.

Most modern GRIB viewers also use color gradients: blues and greens for light wind, yellows and oranges for moderate, reds and purples for strong to storm force.

## Interpreting pressure contours

GRIB viewers can overlay isobars at 2 or 4 hPa intervals. Read them like a synoptic chart:
- Closely spaced isobars = steep pressure gradient = strong wind
- Circular contours = closed low or high
- Elongated contours = troughs (low-pressure extensions) or ridges

Step through the time animation to watch systems develop, move, and decay. The rate at which a low deepens (contours tighten) or a high builds tells you what conditions to expect.

## The reliability horizon

Not all forecast hours are equal:

| Forecast lead time | Reliability | Use case |
|---|---|---|
| 0-48 hours | High | Tactical decisions: departure timing, sail plan |
| 48-96 hours (2-4 days) | Moderate | Passage planning, route selection |
| 96-144 hours (4-6 days) | Low-moderate | Strategic planning, general trend |
| 144-240 hours (6-10 days) | Low | Broad pattern recognition only |
| 240+ hours | Very low | Do not plan around specifics |

Beyond 5 days, treat GRIB data as a general indication of pattern, not a specific forecast. A low shown at day 7 may arrive a day early, a day late, or not at all.

## Comparing models

Always compare at least two models:
- **GFS** (NOAA): free, global, updated every 6 hours, 0.25-degree resolution. Tends to be faster with frontal systems.
- **ECMWF** (European): widely considered the most accurate global model, particularly for medium-range (3-7 day) forecasts. Available through PredictWind and other commercial services.
- **ICON** (DWD/German): strong European regional performance
- **UKMO** (UK Met Office): often good for North Atlantic systems

When GFS and ECMWF agree, confidence is higher. When they diverge significantly, uncertainty is high and you should be conservative.

## Ensemble models

Rather than running one forecast, ensemble models run many slightly varied simulations (GFS Ensemble runs 31 members; ECMWF Ensemble runs 51 members). The spread among the ensemble members tells you about uncertainty. If all members agree on a storm track, confidence is high. If they scatter across a wide area, the forecast is uncertain. PredictWind and Expedition can display ensemble data.

## Why resolution matters

GFS at 0.25 degrees (~15 nm grid spacing) cannot resolve:
- Island venturi effects
- Coastal sea breezes
- Narrow channel wind acceleration
- Small-scale squall lines

For coastal passages, supplement GRIB data with local forecasts, pilot charts, and your own observations. For open-ocean passages, the global models are generally adequate.")
            .Build();

        yield return W("routing")
            .Slug("routing-software-for-cruisers")
            .Title("Weather Routing Software for Cruisers")
            .Subtitle("PredictWind, Expedition, LuckGrib, qtVlm, OpenCPN -- choosing and using the right tool")
            .Summary("Weather routing software combines forecast data with your boat's performance characteristics to calculate the fastest, safest, or most comfortable route. The tools range from free open-source programs to professional racing platforms. Understanding what routing software can and cannot do -- and when to trust it versus your own judgment -- is a critical skill for any passage-maker.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "routing", "software", "polar-diagram", "predictwind", "expedition")
            .Prereqs("grib-files-and-weather-routing")
            .Related("using-grib-files-practically", "weather-windows-and-passage-timing")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Body(
@"## How routing software works

Weather routing software uses an **isochrone algorithm**: starting from your departure point and time, it calculates how far your boat can travel in every direction during the first time step (typically 1-6 hours), based on the forecast wind at each point and your boat's **polar diagram**. It then repeats the process from each of those reachable points for the next time step, and so on, building up a fan of possible positions until it finds the route that reaches the destination first.

## The polar diagram

A polar diagram is a table (or graph) showing your boat's theoretical speed at every combination of true wind angle and true wind speed. It is the essential input for routing software. Without an accurate polar, the software's output is meaningless.

Sources for polars:
- **Designer or builder**: many production boats have published polars
- **ORC VPP data**: if your boat has an ORC certificate, the VPP polar is available
- **Generic polars**: software like PredictWind includes generic polars for common boat types
- **Measured data**: the most accurate approach is to measure your own boat's performance over time and build a custom polar

Key point: a **cruising boat with a dirty bottom, a full waterline, and a furling genoa** performs very differently from the same hull with a racing crew, clean bottom, and overlapping headsail. Always adjust the polar to reflect your actual sailing configuration.

## The major tools

**PredictWind Offshore**: the most popular choice among cruisers. Multi-model routing (GFS, ECMWF, UKMO, ICON), departure planning mode that compares multiple departure dates, and an excellent mobile interface. Subscription-based. The offshore app works over low-bandwidth satellite connections.

**Expedition**: the professional standard for ocean racing (Volvo/Ocean Race, IMOCA, Transpac). Extremely powerful, steep learning curve, expensive license. Supports custom routing objectives (fastest, minimum wind, minimum wave height), multi-model ensembles, and real-time performance optimization. Overkill for most cruisers but unmatched for serious offshore sailors.

**LuckGrib**: Mac and iOS. Beautiful GRIB viewer with integrated routing engine. Excellent for visual analysis. One-time purchase plus optional subscription for premium model data. A favorite among Mac-based cruisers.

**QtVlm**: free, open-source, cross-platform. Surprisingly capable routing engine with GRIB overlay. The interface is dated but functional. A good choice for budget-conscious cruisers who want serious routing capability.

**OpenCPN**: free, open-source chartplotter with GRIB and weather routing plugins. Not as refined as the commercial options but functional and extensible. The weather routing plugin supports isochrone routing with user-defined polars.

## What routing software gets wrong

Routing software is a tool, not an oracle. Common failure modes:

- **Garbage in, garbage out**: if the GRIB forecast is wrong, the route is wrong. The software cannot predict what the model does not show.
- **Polar inaccuracy**: a polar that assumes clean hull and full sail inventory will produce unrealistically fast routes.
- **No local knowledge**: software does not know about tidal gates, shipping lanes, lobster pots, or the lee of that headland where the wind always dies.
- **Current data limitations**: most routing uses ocean current data that is coarser than wind data. Coastal currents, tidal streams, and eddies are often missed.
- **Sailing too close to the edge**: software may suggest a route that skirts a weather system by 20 miles. A 6-hour timing error in the forecast could put you in the middle of it.

## When to ignore the routing

- When it routes you through the center of a developing system to save 6 hours
- When it suggests a course change at 0300 in heavy weather
- When it assumes you will maintain hull speed in 4-meter seas
- When your gut, your barometer, and your cloud reading all disagree with the model

The best routing strategy combines software analysis with experienced judgment. Use the software to identify options and quantify trade-offs. Make the final decision with your brain.")
            .Build();

        yield return W("routing")
            .Slug("vhf-weather-forecasts-at-sea")
            .Title("Weather Forecasts at Sea: VHF, HF, Navtex, and Satellite")
            .Subtitle("Every source of weather information available offshore, from NOAA Weather Radio to Chris Parker's SSB nets")
            .Summary("At sea, weather information comes from multiple sources: VHF Weather Radio, HF/SSB voice nets, Navtex text broadcasts, satellite services, and increasingly, broadband internet via Starlink or Iridium Certus. Each has different range, content, cost, and reliability. A well-prepared offshore sailor uses several sources in combination and never relies on just one.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("weather", "vhf", "ssb", "navtex", "satellite", "offshore", "forecasts")
            .Related("using-grib-files-practically", "routing-software-for-cruisers", "weather-windows-and-passage-timing")
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Citation("Mariner's Weather Handbook", "Steve Dashew", 2009)
            .Body(
@"## VHF Weather Radio (coastal)

**NOAA Weather Radio** (US): continuous broadcasts on VHF channels WX1-WX7 (162.400-162.550 MHz). Coverage extends roughly 20-40 nm offshore. Updated every 1-6 hours with local marine forecasts, current observations, and warnings. Most marine VHF radios have dedicated WX channels.

**Coastguard VHF broadcasts** (international): many nations broadcast weather forecasts on VHF Channel 16 or designated working channels at scheduled times. The UK Coastguard, for example, broadcasts Shipping Forecasts and Inshore Waters Forecasts at fixed times on VHF.

**Limitations**: VHF is line-of-sight, so range is limited to roughly 20-50 nm depending on antenna height. Not available offshore.

## HF/SSB voice forecasts

**Chris Parker's Marine Weather Center**: the most widely used SSB weather service for Caribbean and Atlantic cruisers. Daily voice forecasts on SSB covering the Caribbean, Bahamas, and transatlantic routes. Subscription-based, with custom routing advice available. Broadcast on multiple frequencies (4045 kHz, 8137 kHz, and others) and via Winlink email.

**Herb Hilgenberg (Southbound II)**: legendary Canadian weather router who provided free SSB voice forecasts and personal routing advice to transatlantic and Caribbean cruisers for decades. His successor services continue in a similar format.

**USCG High Seas Forecasts**: the US Coast Guard broadcasts offshore forecasts via HF radio on scheduled frequencies. These cover the North Atlantic, tropical Atlantic, and Caribbean.

**Limitations**: HF/SSB requires a receiver (or transceiver), good antenna, and a radio operator who can tune in to the correct frequency at the correct time. Signal quality varies with atmospheric conditions and time of day.

## Navtex

Navtex (Navigational Telex) is an automated broadcast system that transmits navigation warnings, weather forecasts, and meteorological data on 518 kHz (international, English) and 490 kHz (national language). A dedicated Navtex receiver picks up transmissions within roughly 250-400 nm of shore and prints them automatically.

Navtex is low-cost, reliable, and requires no operator intervention once the receiver is set up. It is particularly valuable in European waters, where Navtex coverage is comprehensive.

## Inmarsat C SafetyNET

For ocean passages well beyond Navtex or HF range, Inmarsat C SafetyNET provides automatic broadcasts of weather forecasts, storm warnings, and navigational warnings via satellite. Coverage is global (except polar regions). The system is part of the Global Maritime Distress and Safety System (GMDSS) and is standard equipment on commercial vessels. For yachts, an Inmarsat C terminal is an additional cost but provides a layer of safety that no other system matches for mid-ocean weather reception.

## Satellite broadband

**Starlink Maritime**: Elon Musk's LEO satellite constellation has transformed offshore weather access. Where available, Starlink provides high-speed internet at sea, enabling real-time GRIB downloads, video weather briefings, and access to every online forecast resource. Coverage is expanding but not yet universal, particularly in tropical regions.

**Iridium Certus**: medium-bandwidth satellite data (up to 700 kbps) with global coverage including polar regions. Expensive but reliable. Supports compressed GRIB downloads and email-based weather services.

**Iridium GO**: lower bandwidth but global coverage. Adequate for compressed GRIB files and SailDocs email requests.

## Combining sources

No single source is always right. The professional approach is layered:

1. **GRIB data** for the big picture and quantitative forecast
2. **Synoptic charts** (via weatherfax, internet, or Navtex) for the professional meteorologist's interpretation
3. **Voice forecasts** (VHF or SSB) for local expertise and nuance
4. **Your own observations** -- barometer, clouds, sea state -- for ground truth

When the sources agree, proceed with confidence. When they disagree, proceed with caution -- or do not proceed at all.")
            .Build();

        yield return W("tropical-systems")
            .Slug("storm-avoidance-and-tracking")
            .Title("Storm Avoidance and Tracking at Sea")
            .Subtitle("The 1-2-3 rule, dangerous vs navigable semicircle, recurvature, and case studies in storm avoidance")
            .Summary("When a tropical storm threatens, the sailor's first priority is avoidance -- staying far enough from the storm's track to remain safe. The NHC's 1-2-3 rule provides a systematic framework. Understanding the dangerous and navigable semicircles, how storms recurve, and when to run versus shelter can mean the difference between an uncomfortable passage and a survival situation.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Visual(CodexVisualKind.Map)
            .Tags("weather", "tropical", "hurricane", "avoidance", "semicircle", "1-2-3-rule")
            .Prereqs("tropical-cyclones-seasons-and-tracks", "hurricane-season-atlantic-complete")
            .Related("typhoon-and-cyclone-seasons-worldwide", "heavy-weather-tactics-overview", "weather-windows-and-passage-timing")
            .Citation("Mariner's Tropical Cyclone Guide", "NHC/NOAA", 2024)
            .Citation("Heavy Weather Sailing", "Peter Bruce (Adlard Coles)", 2022)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## The 1-2-3 rule

The Mariner's 1-2-3 Rule (also called the Danger Rule) is the standard framework for tropical cyclone avoidance at sea. It accounts for forecast uncertainty by adding a buffer to the predicted storm track:

1. Take the NHC (or relevant agency) forecast track at 24, 48, and 72 hours
2. At the 24-hour forecast position, add **100 nautical miles** to the maximum radius of 34-knot winds
3. At the 48-hour position, add **200 nm**
4. At the 72-hour position, add **300 nm**
5. Connect the circles with tangent lines. The enclosed area is the **danger zone** -- stay outside it.

The 100/200/300 nm buffers correspond roughly to the long-term average forecast track errors at each lead time. The 34-knot threshold is chosen because above this speed, sea conditions deteriorate rapidly and vessel maneuverability decreases significantly.

**Limitations**: The 1-2-3 rule does not account for rapid intensification (which can expand the wind field dramatically in hours) or the outward expansion of wind that occurs as tropical systems transition to extratropical storms.

## Dangerous vs navigable semicircle

A tropical cyclone is divided into two semicircles relative to its direction of motion:

**Dangerous semicircle** (right side in Northern Hemisphere, left in Southern):
- The storm's forward motion **adds** to the rotational wind speed
- Winds tend to push a vessel **into** the storm's path
- Seas are steepest and most confused
- If the storm recurves, a vessel on this side may find itself in the path of the turn

**Navigable semicircle** (left side in Northern Hemisphere, right in Southern):
- Forward motion **subtracts** from rotational wind speed
- Winds tend to push a vessel **away** from the storm's track
- Conditions, while still dangerous, are somewhat less severe

The distinction matters for evasive action. If you are in the dangerous semicircle, the classic advice is to put the wind on your starboard bow (Northern Hemisphere) and sail as close to the wind as possible, which takes you away from the storm's path. In the navigable semicircle, put the wind on your starboard quarter and run away from the track.

## How storms recurve

Most tropical cyclones in the Northern Hemisphere initially track west-northwest, steered by the subtropical high-pressure ridge. As they move poleward, they encounter the mid-latitude westerlies and **recurve** to the northeast. The recurvature point is a zone of slower forward speed and erratic track -- particularly dangerous because forecast uncertainty peaks during recurvature.

In the Southern Hemisphere, the mirror applies: initial track is west-southwest, recurvature is to the southeast.

For cruisers, the recurvature pattern means:
- A storm heading west-northwest across the Caribbean is likely to recurve to the north and northeast as it approaches the US East Coast or Bermuda
- A vessel running south ahead of the storm may cross the track if the storm recurves
- The best escape route is often perpendicular to the forecast track, away from the dangerous semicircle

## When to run vs when to shelter

**Run** (put to sea and maneuver away) when:
- You have sufficient warning (72+ hours)
- You have sea room to maneuver clear of the danger zone
- Your vessel is capable of sustained offshore sailing in deteriorating conditions
- The shore offers no suitable shelter

**Shelter** (stay in a hurricane hole or haul out) when:
- You are in a well-protected harbor with excellent holding or secure tie-down points
- Insufficient time or sea room to clear the area
- The vessel is on the hard with proper storm preparation (straps, cradle, no canvas)
- The shelter is outside the predicted storm surge area

The worst option is being caught at sea near the storm's core with no room to maneuver, or being in an exposed anchorage or poorly protected marina.

## Case study: the 72-hour decision

Imagine you are anchored in the British Virgin Islands and a tropical storm forms east of the Lesser Antilles, forecast to track west-northwest toward the northern Caribbean. You have roughly 72 hours before it arrives.

**Option 1**: Sail south immediately to Trinidad or the ABCs (below 12N), putting 300-400 nm between you and the forecast track. This requires 2-3 days of hard sailing but moves you outside the threat.

**Option 2**: Move to a designated hurricane hole (e.g., Paraquita Bay), strip the boat, set multiple anchors, and prepare to ride it out.

**Option 3**: Haul out at a hurricane-rated boatyard, strip all canvas, and let the boat sit on jack stands with hurricane straps.

The right answer depends on the storm's intensity, your boat's capability, your crew's experience, and the quality of the shelter available. But the decision must be made at the 72-hour mark. At 48 hours, your options narrow. At 24 hours, you are committed to whatever position you are in.")
            .Build();

        //  REGIONAL CRUISING CALENDARS (6 entries, pillar: geography)

        yield return G("cruising-grounds")
            .Slug("caribbean-cruising-calendar")
            .Title("Caribbean Cruising Calendar: Month by Month")
            .Subtitle("When to be where, from the Christmas trades to hurricane season and everything between")
            .Summary("The Caribbean cruising year divides neatly: December through April is peak trade-wind season, May is the shoulder month, and June through November is hurricane season. But within that framework, each month has its own character, pricing, crowd levels, and weather personality. This is the practical month-by-month guide to sailing the Caribbean.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Map)
            .Tags("geography", "caribbean", "calendar", "cruising", "trade-winds", "season")
            .Prereqs("caribbean-cruising-grounds")
            .Related("hurricane-season-atlantic-complete", "the-atlantic-circle", "mediterranean-cruising-calendar")
            .Citation("A Cruising Guide to the Caribbean", "William T. Stone & Anne M. Hays", 2011)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## December - February: The Christmas Trades

This is peak season. The northeast trade winds blow at 15-25 knots with remarkable consistency. Skies are clear, humidity is low, and air temperatures sit at 24-28C (75-82F). The seas can be boisterous -- 6-8 foot swells are common in the open channels between islands -- but the sailing is superb: fast beam reaches between the Leeward and Windward Islands, steady conditions that reward proper sail trim.

The downsides: anchorages are crowded, marina rates are at their highest, and the most popular spots (Tobago Cays, Jost Van Dyke, English Harbour) require arriving before noon to find a good spot. Charter traffic peaks in the BVI and Grenadines.

## March - April: Late Season, Still Excellent

The trades continue but moderate slightly to 12-20 knots. Air and water temperatures begin to rise. March is arguably the best all-around month: reliable wind, warm water, slightly fewer boats than the December-February rush.

April marks the beginning of the transition. Winds become more variable, and the first signs of the approaching rainy season appear -- isolated afternoon squalls, increasing humidity. Regattas fill the calendar: Antigua Sailing Week (late April) is the highlight.

By late April, many cruisers begin positioning for their summer plans -- south to Trinidad, north to the US, or across to the Azores and Europe.

## May: The Shoulder Month

May is the great value month. Marina rates drop 30-50%, anchorages empty, and the weather is often perfectly saileable -- warm, light to moderate trades, occasional squalls. The hurricane season has not yet begun in earnest.

The catch: the transition weather is less predictable. Rain becomes more frequent. Some services (restaurants, provisioning shops) on smaller islands begin to close for the season. Insurance policies begin to get nervous -- some policies require boats to be outside the hurricane zone by June 1.

## June - July: Early Hurricane Season

The official hurricane season begins June 1, but June and July are statistically the quietest hurricane months. Activity is typically limited to the Gulf of Mexico and western Caribbean. The eastern Caribbean is generally safe, though not guaranteed.

For sailors who remain, the reward is empty anchorages, cheap marina rates, and a different kind of Caribbean: greener, lusher, with spectacular tropical rain showers and dramatic sunsets. The trade winds weaken but do not disappear -- 10-15 knots from the east is typical.

The risk: this is the period when you must monitor forecasts daily and have a hurricane plan.

## August - October: Peak Hurricane Season

August through October is the danger zone. This is when the Cape Verde storms roam the Atlantic, and the historical record is full of catastrophic hurricanes. Most cruising boats are either:

- **South of 12N**: Trinidad, Grenada, Bonaire, Curacao -- below the traditional insurance exclusion line
- **On the hard**: hauled out in a hurricane-rated yard with storm preparations complete
- **Out of the basin entirely**: in Bermuda, the US East Coast (heading north), or across the Atlantic

Those who remain in the hurricane zone do so with constant vigilance: daily NHC checks, a fully provisioned hurricane plan, and boats stripped for storm preparation on short notice.

## November: The Return

By mid to late November, the hurricane risk drops sharply. The ARC fleet departs Las Palmas in late November, arriving in St. Lucia in December. Cruisers begin filtering back from Trinidad, from the US, and from Europe. The trade winds resume their winter pattern, the anchorages begin to fill, and the cycle starts again.

## Where to be each month

| Month | Best location | Notes |
|---|---|---|
| Dec-Feb | Leewards, Windwards, BVI | Peak season, steady trades |
| Mar-Apr | Anywhere, heading south or east | Regattas, transition begins |
| May | Southern islands | Value month, quiet anchorages |
| Jun-Jul | South of 12N or monitoring zone | Low but nonzero hurricane risk |
| Aug-Oct | Trinidad, ABCs, or out of basin | Peak hurricane season |
| Nov | Transitioning back north | Season winds down |")
            .Build();

        yield return G("cruising-grounds")
            .Slug("mediterranean-cruising-calendar")
            .Title("Mediterranean Cruising Calendar: Month by Month")
            .Subtitle("From spring launch to autumn haul-out, and why September is the best-kept secret in the Med")
            .Summary("The Mediterranean sailing season runs from April through October, peaking in July and August when the crowds descend and the Meltemi blows hardest. But the shoulder months -- May-June and September-October -- offer the best combination of weather, space, and value. This month-by-month guide covers wind, temperature, crowds, and the cruiser's seasonal rhythm.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("geography", "mediterranean", "calendar", "cruising", "meltemi", "season")
            .Prereqs("mediterranean-cruising-grounds")
            .Related("mediterranean-seasonal-winds", "caribbean-cruising-calendar", "winter-sailing-and-offshore-seasons")
            .Citation("The Adlard Coles Book of Mediterranean Cruising", "Rod Heikell", 2017)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## April: Launch and Commissioning

Most cruisers splash their boats in April. Water temperatures are still cool (15-17C / 59-63F), air temperatures are pleasant (16-22C / 61-72F), and winds are light and variable with occasional spring gales. This is commissioning time -- antifouling, engine service, rigging checks, and provisioning. Early-season sailing is rewarding for those willing to accept cooler conditions and the occasional blow.

## May: The Sweet Spot Begins

May is when the Med comes alive. Air temperatures reach 20-26C (68-79F), water warms to 18-21C (64-70F), and the summer wind patterns begin to establish. The Meltemi in the Aegean is light (10-15 knots) and manageable. Anchorages are uncrowded. Marina rates are still low. May is widely considered one of the two best months for Med cruising.

## June: Near Perfect

June offers the best sailing conditions of the year in much of the Med. Air temperatures are warm (24-30C / 75-86F), water is comfortable for swimming (21-24C / 70-75F), and the Meltemi increases to moderate strength (15-20 knots) -- enough for exciting sailing without being overpowering. The Cyclades in June are accessible to competent sailors. Crowds are building but have not reached peak levels.

In the western Med, the Mistral is less frequent than in winter, and passages across the Gulf of Lion become more feasible.

## July - August: Peak Season

The Med at its busiest. Marina berths sell out, popular anchorages are packed, and charter fleets clog the most beautiful islands. Air temperatures hit 30-38C (86-100F), water reaches 25-28C (77-82F).

In the Aegean, the **Meltemi is at full strength**: 20-30 knots sustained, sometimes 35-40 in the channels between the Cyclades. This is either exhilarating or terrifying depending on your experience level and boat. Some charter companies restrict novice sailors from booking Cycladic routes in July-August.

In the Adriatic, the Bora can still surprise, though it is weaker and shorter in summer. The Ionian and western Greek islands remain gentler alternatives.

## September: The Best Month

Ask any long-term Med cruiser for the best month and the answer is almost always September:

- Water temperatures peak at 25-28C (77-82F) -- warm enough for all-day swimming
- Air temperatures moderate to 25-32C (77-90F) -- hot but less brutal than August
- The Meltemi weakens to 10-20 knots -- still good sailing, less intimidating
- Crowds thin dramatically as charter season ends and school starts
- Marina rates begin to drop
- The light turns golden -- photographers call it the 'Med glow'

September is the month to sail the Cyclades if you have been putting it off, to anchor alone in bays that were packed in August, and to enjoy the Med at its most beautiful.

## October: Autumn Transition

October is the second shoulder month. Water remains warm (22-25C / 72-77F), but the weather becomes less predictable. The first autumn storms arrive -- fast-moving fronts from the west that bring rain, wind shifts, and occasionally serious gales. The Meltemi fades. Daylight hours shorten noticeably.

By late October, the haul-out season begins. Turkey and Greece offer the cheapest winter storage in the Med. Skilled cruisers pick up last-minute deals at boatyards.

## November - March: Winter

Most boats are on the hard. The Med in winter is cold (8-15C / 46-59F air), wet, and stormy. Mistral and Bora events can be severe. But the Canary Islands, which technically lie outside the Med, offer year-round sailing with winter temperatures of 18-22C (64-72F).

## Schengen visa considerations

Non-EU sailors face the 90/180-day Schengen visa rule, which limits time in Schengen-zone countries. This shapes itineraries: many cruisers spend spring in Greece (Schengen), summer in Turkey or Montenegro (non-Schengen), and autumn back in Greece, carefully counting their days.")
            .Build();

        yield return G("famous-passages")
            .Slug("pacific-cruising-calendar")
            .Title("Pacific Cruising Calendar: The Coconut Milk Run Timing")
            .Subtitle("Panama to New Zealand, month by month, with the cyclone clock always ticking")
            .Summary("The Pacific crossing follows the strictest calendar in world cruising. Leave Panama too early and the ITCZ is wide and violent. Leave too late and the cyclone season catches you in Fiji. The timing is dictated by the seasons, and the phrase 'you cannot be late for New Zealand' is the mantra of every Pacific cruiser.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("geography", "pacific", "calendar", "cruising", "cyclone", "coconut-milk-run")
            .Prereqs("coconut-milk-run")
            .Related("typhoon-and-cyclone-seasons-worldwide", "caribbean-cruising-calendar", "el-nino-la-nina-sailing-impact")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Landfalls of Paradise", "Earl Hinz", 2006)
            .Body(
@"## The calendar is not optional

The Pacific cruising calendar is governed by one hard constraint: the **South Pacific cyclone season runs from November 1 through April 30**. Every timing decision, from departure to arrival, works backward from the requirement to be in New Zealand (or hauled out in a cyclone-rated facility) by early November.

## January - February: Preparations

Most westbound Pacific cruisers spend the early part of the year in Panama or on the Pacific coast of Central America (Costa Rica, Mexico's Pacific coast, Galapagos). This is preparation time: provisioning for three-week passages, arranging visas, servicing the rig, and watching weather patterns.

The ITCZ (doldrums) is at its narrowest in the eastern Pacific during March-April, which sets the departure window.

## March - April: The Departure

The classic departure window from Panama or the Galapagos is **March through April**. Earlier departures risk a wider, more active ITCZ crossing. Later departures compress the downstream schedule and risk arriving in the cyclone belt too late.

From Panama, boats typically head to the Galapagos (800 nm) or directly to the Marquesas. From the Galapagos, the Marquesas are roughly 3,000 nm. The passage takes 18-25 days, mostly downwind in the southeast trades.

## May: Marquesas Arrival

Most boats arrive in the Marquesas (Nuku Hiva, Hiva Oa) in May. The emotional impact of landfall after three weeks at sea is profound: the smell of flowers, fresh fruit, volcanic peaks rising from the ocean. May is an excellent month in the Marquesas -- dry, warm, and before the tourist season.

## June - August: French Polynesia

The heart of the Pacific cruising season. Boats move through the Tuamotus (challenging coral-atoll navigation through passes that require slack-water timing), to the Society Islands (Tahiti, Moorea, Bora Bora, Raiatea), and on to the Cook Islands. The southeast trades blow steadily at 15-20 knots. Passages between island groups are typically 2-5 days.

This is the time to slow down, enjoy the islands, and resist the urge to rush westward. But the cyclone clock is always ticking.

## September - October: Fiji, Tonga, and the Push West

Boats that want to reach New Zealand must be through Fiji and Tonga by late October. September and October are the transition months in the western Pacific -- the tail end of the dry season, with increasing humidity and the first hints of the cyclone season.

Fiji and Tonga are stunning cruising grounds: warm water, coral reefs, gentle people, and sailing conditions that justify the thousands of miles to get here. But linger too long and you face the dilemma of a late-season passage to New Zealand.

## November: The New Zealand Passage

The passage from Fiji or Tonga to New Zealand (approximately 1,100-1,200 nm) is the most demanding segment of the Coconut Milk Run. The route crosses from the tropics into the mid-latitude westerly belt, where weather systems arrive from the Tasman Sea. The passage typically takes 7-10 days and should be timed for a weather window -- a gap between fronts that allows a safe crossing.

**Early November is the target**. Leave too late and the cyclone season is building in the tropics behind you while the New Zealand approach weather deteriorates ahead. The phrase among Pacific cruisers: 'You cannot be late for New Zealand.'

## The alternative: staying in the cyclone belt

Some cruisers choose to stay in Fiji, Tonga, or New Zealand's Bay of Islands rather than make the passage south. Options include hauling out in a cyclone-rated marina, anchoring in a designated cyclone hole, or staying in New Zealand for the Southern Hemisphere summer. Insurance policies for the South Pacific require specific cyclone preparations if the boat remains above approximately 20S during the November-April season.")
            .Build();

        yield return G("famous-passages")
            .Slug("atlantic-crossing-calendar")
            .Title("Atlantic Crossing Calendar")
            .Subtitle("ARC timing, trade wind belt position, return via the Azores, and the Bermuda High")
            .Summary("The Atlantic crossing has a well-established calendar: depart the Canaries in late November, ride the northeast trades to the Caribbean in 14-21 days, cruise the islands December through April, then return via Bermuda and the Azores in May-June. The timing is driven by the trade wind belt position, the hurricane season, and the Bermuda High.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("geography", "atlantic", "calendar", "arc", "trade-winds", "azores")
            .Prereqs("the-atlantic-circle")
            .Related("hurricane-season-atlantic-complete", "caribbean-cruising-calendar", "weather-windows-and-passage-timing")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Atlantic Crossing Guide", "Jane Russell", 2017)
            .Body(
@"## The westbound crossing: November-December

The classic departure window is **late November**, perfectly synchronized with the end of the Atlantic hurricane season and the southward shift of the northeast trade wind belt. The ARC (Atlantic Rally for Cruisers) departs Las Palmas de Gran Canaria in the last week of November each year, typically around November 23.

**Why late November?** The trade wind belt sits at its most southerly position in the Northern Hemisphere winter, extending from roughly 10N to 25N. The departure route from the Canaries (28N) sweeps south to around 20N to enter the trades, then turns west. In November, this belt is well-established and the risk of tropical systems is minimal.

Boats that depart earlier (October) risk encountering late-season tropical activity or lighter, less established trades. Boats that depart later (December-January) find reliable trades but lose time in the Caribbean season.

## The passage

From Las Palmas to the Caribbean (typically St. Lucia or Barbados) is approximately 2,700 nm. Some boats stop at the Cape Verde Islands (850 nm south of the Canaries) to break the passage and enter the trades at a more southerly latitude, shortening the transatlantic leg to approximately 2,100 nm.

The passage takes **14-21 days** for most cruising boats averaging 120-150 nm per day. The route curves south to about 20N before turning west, staying in the trade wind belt and avoiding the calms near the Azores High.

The key weather features to manage:
- **The ITCZ**: depending on the season, the doldrums may need to be crossed at the southern edge of the route. In a good year, the ITCZ is narrow and quickly transited.
- **Squalls**: tropical squalls are common in the trade wind belt, particularly at night. Reef before dark.
- **Chafe**: the constant downwind motion wears on running rigging. Inspect and protect all chafe points.

## The return: May-June via Bermuda and the Azores

The return route takes advantage of the westerlies that dominate the North Atlantic above 35N:

1. **Caribbean to Bermuda** (approximately 850 nm from the USVI): Depart in May, before the hurricane season peaks. Wait for a 'norther' to pass, then leave in the subsequent ridge. The passage takes 4-7 days.

2. **Bermuda to the Azores** (approximately 1,800 nm): The longest leg of the return. Depart Bermuda in late May or early June, sailing northeast into the mid-latitude westerlies. The route typically passes north of the Bermuda-Azores High and catches the westerly flow. Allow 12-18 days.

3. **Azores to Europe** (approximately 1,200 nm to the UK/France, 800 nm to Portugal): Depart in June or July. The Portuguese trades provide favorable northerly winds for the approach to Iberia.

## The Bermuda High

The Bermuda-Azores High is the semi-permanent high-pressure cell that dominates the North Atlantic subtropical zone. Its position shifts with the seasons:

- **Winter**: the High retreats south and west, centered near Bermuda. The trade winds blow strongly on its southern flank.
- **Summer**: the High expands and shifts northeast toward the Azores. Light winds prevail near its center; westerlies blow on its northern flank.

For the return crossing, the goal is to pass **north of the High** (above 35N), where the westerly flow provides favorable sailing. Boats that get trapped in the center of the High experience days of calm -- the historical 'horse latitudes' where sailing ships becalmed for weeks.

## Timing summary

| Leg | Departure | Duration |
|---|---|---|
| Canaries to Caribbean | Late November | 14-21 days |
| Caribbean cruising | December - April | 4-5 months |
| Caribbean to Bermuda | May | 4-7 days |
| Bermuda to Azores | Late May - early June | 12-18 days |
| Azores to Europe | June - July | 7-12 days |")
            .Build();

        yield return G("cruising-grounds")
            .Slug("southeast-asia-cruising-calendar")
            .Title("Southeast Asia Cruising Calendar")
            .Subtitle("Thailand, Malaysia, Indonesia, and the Philippines -- monsoon timing, piracy awareness, and the best months")
            .Summary("Southeast Asia offers world-class cruising at a fraction of the cost of the Caribbean or Mediterranean. But the monsoon cycle dictates everything: Thailand is a November-to-April destination, Indonesia is best May-to-October, and the Philippines has its own complex weather calendar. Getting the timing right is the difference between paradise and a soggy, windless ordeal.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("geography", "southeast-asia", "calendar", "cruising", "monsoon", "thailand", "indonesia")
            .Prereqs("indian-ocean-cruising")
            .Related("monsoon-patterns-indian-ocean", "typhoon-and-cyclone-seasons-worldwide", "pacific-cruising-calendar")
            .Citation("Southeast Asia Cruising Guide", "Stephen Davies & Elaine Morgan", 2019)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## Thailand and the Andaman Sea (November - April)

Thailand's Andaman coast -- Phuket, Langkawi, the Similan Islands, Phang Nga Bay -- is a November-to-April destination. The northeast monsoon brings dry, settled weather with light to moderate winds (10-20 knots from the NE). Temperatures are consistently warm (28-33C / 82-91F), seas are calm, and the dramatic limestone karst scenery is at its photogenic best.

From May through October, the southwest monsoon brings heavy rain, unsettled conditions, and rough seas to the Andaman coast. Many charter companies close for the season. Marinas offer discounted monsoon-season rates for liveaboards who remain, but sailing is limited.

**The cruiser's pattern**: sail Thailand and Malaysia November through March, then either transit to Indonesia for the alternate season or begin the Indian Ocean passage westward.

## Malaysia (year-round, with caution)

Malaysia spans both sides of the Malay Peninsula and has two distinct monsoon exposures:

- **West coast (Langkawi, Penang, Malacca Strait)**: follows the Andaman Sea pattern -- best November to April
- **East coast (Tioman, Redang, Perhentian Islands)**: best April to October, when the northeast monsoon is not pushing seas onto the exposed east-facing shores

The Malacca Strait, one of the world's busiest shipping lanes, is navigable year-round but demands constant vigilance. Fishing boats, commercial traffic, and strong cross-currents make it challenging regardless of season.

## Indonesia (May - October)

Indonesia's sailing season is the **opposite** of Thailand's. The southeast monsoon (May-October) brings dry weather, clear skies, and favorable winds for the classic sailing route from Bali east through Komodo, Flores, and the Lesser Sunda Islands.

Raja Ampat in West Papua, Indonesia's premier diving and sailing destination, has a more complex weather pattern but is generally best visited October through April. The Banda Sea and Spice Islands are best in the dry season (September-November).

Indonesia requires a CAIT (Clearance Approval for Indonesian Territory) permit for cruising yachts, which must be arranged in advance and specifies your approved ports of call.

## The Philippines (November - May)

The Philippines is best visited during the northeast monsoon season (November through May), which brings dry weather and manageable seas to the central and western islands (Palawan, the Visayas). The southwest monsoon (June-October) brings the rainy season and, critically, **typhoon risk** -- the Philippines lies directly in the primary typhoon track for the Western North Pacific.

The typhoon risk cannot be overstated. The Philippines experiences an average of 20 tropical cyclones per year, with the most powerful typhoons passing through between August and December. Boats remaining in the Philippines during typhoon season must be in a well-protected harbor or hauled out.

## Piracy awareness

While the golden age of Somali piracy has passed, Southeast Asian waters -- particularly the southern Philippines (Sulu Sea), parts of the Malacca Strait, and waters off eastern Sabah -- have experienced piracy and armed robbery against vessels. The situation has improved significantly, but cruisers should:

- Check current advisories from the IMB Piracy Reporting Centre
- Avoid the Sulu Sea and Sulu Archipelago
- Transit the Malacca Strait in company when possible
- Maintain AIS visibility and VHF watch in high-risk areas

## The annual loop

Many Southeast Asia cruisers follow an annual rhythm: Thailand/Malaysia November-March, transit to Indonesia in April, Indonesia May-October, return to Thailand for the next season. This loop provides year-round tropical sailing without ever being in the wrong place at the wrong time.")
            .Build();

        yield return G("cruising-grounds")
            .Slug("high-latitude-cruising-windows")
            .Title("High-Latitude Cruising Windows")
            .Subtitle("Alaska, Patagonia, Iceland, Norway, and the narrow windows when the ice retreats and the sun stays up")
            .Summary("High-latitude cruising is defined by brevity: the window is measured in weeks, not months. Alaska offers June through August. Patagonia opens December through March. Iceland and Greenland give you July and August. Norway extends from June through September. Each destination demands precise timing, serious preparation, and the acceptance that the weather will be challenging even in the 'good' season.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("geography", "high-latitude", "alaska", "patagonia", "iceland", "norway", "arctic", "cruising-window")
            .Prereqs("high-latitude-sailing")
            .Related("winter-sailing-and-offshore-seasons", "pacific-northwest-cruising", "cape-horn-rounding")
            .Citation("High Latitude Sailing", "Jon Sanders", 2010)
            .Citation("Patagonia and Tierra del Fuego Nautical Guide", "Mariolina Rolfo & Giorgio Ardrizzi", 2019)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## Alaska: June through August

The Inside Passage from the northern tip of Vancouver Island to Glacier Bay is accessible from late May through September, but the prime window is **June through August**:

- **June**: Longest daylight (18+ hours at 58N). Snow still caps the mountains. Whale migration peaks. Water is cold (8-12C / 46-54F). Weather is variable -- rain, fog, and sun can alternate hourly.
- **July**: Warmest month (air 15-20C / 59-68F). Best wildlife viewing. Most crowded, especially near cruise ship routes.
- **August**: Still warm. Rain increases toward month's end. Berry season. Bears fishing for salmon on every river mouth.
- **September**: Window closing. First storms arrive. Daylight shrinks rapidly. Most boats heading south by mid-month.

Tidal currents are the primary navigation challenge. Seymour Narrows, Wrangell Narrows, and dozens of other passes require precise timing. Depths are extreme -- anchorages of 30-50 meters are normal. Carry plenty of anchor rode and chain.

## Patagonia: December through March

The Chilean channels and Tierra del Fuego open during the Southern Hemisphere summer:

- **December**: Spring in the south. Long days (16+ hours). Unstable weather. Williwaws (violent katabatic gusts) are frequent.
- **January - February**: Peak season. The warmest months (air 10-18C / 50-64F, water 6-10C / 43-50F). Still cold, wet, and windy by any standard. Williwaw risk continues.
- **March**: Autumn approaching. Days shorten. First winter storms arrive. Most boats should be heading north by mid-March.

Cape Horn rounding attempts are best timed for **late December through February**, waiting for a weather window between Southern Ocean depressions. Even in midsummer, 40-knot winds and 4-6 meter seas are routine.

## Iceland and Greenland: July and August

Iceland offers a narrow but spectacular window:

- **Mid-June to mid-August**: Navigable waters. Near-continuous daylight above the Arctic Circle. Water temperature 6-10C (43-50F). Air temperature 8-15C (46-59F). Fog is common, especially on the south and east coasts.
- **July**: Best month. Warmest, calmest, longest days.

Greenland's west coast (Disko Bay, Ilulissat) is accessible **mid-July through late August** in most years. Pack ice from the East Greenland Current can block passages even in summer. Ice reports from the Danish Meteorological Institute are essential.

## Norway: June through September

Norway offers the longest high-latitude window in the Northern Hemisphere:

- **June**: Midnight sun above the Arctic Circle. Long, bright sailing days. Sheltered fjords are calm; outer coast can be exposed.
- **July**: Warmest month (12-18C / 54-64F air). Peak tourist season for the Lofoten Islands.
- **August**: Still excellent. Nights begin to darken. Fishing villages resume their quiet character.
- **September**: Early autumn. First gales arrive. Beautiful fall colors in the fjords. Most boats heading south.

The Norwegian coast is exceptionally well-sheltered by the offshore island chain (the 'skjaergaard'), which provides protected sailing even when the open North Sea is rough. Tidal currents in northern Norway can be strong, particularly in the Lofoten Maelstrom (Moskenstraumen) and Saltstraumen.

## Svalbard: mid-June through August

Svalbard (78N) pushes the boundary of accessible sailing:

- **Late June**: Ice begins to clear from the western fjords
- **July**: Best month. Continuous daylight. Access to most anchorages.
- **August**: Ice begins to reform in northern sounds. Window closing.

Polar bear protection is **mandatory** ashore. Norwegian law requires all shore parties to carry a rifle. The rewards -- glaciers, Arctic wildlife, and 24-hour daylight reflecting off ice -- are extraordinary.

## The common thread

Every high-latitude destination shares the same lesson: **the window is finite, the weather is unpredictable, and preparation is everything**. Self-sufficiency is paramount -- chandleries, boatyards, and rescue services are sparse or nonexistent. The boats that succeed in these waters are well-found, well-equipped, and crewed by sailors who accept that discomfort is the price of admission to some of the most stunning cruising grounds on Earth.")
            .Build();

        // End of entries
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

        // ── Weather Systems & Seasons (20 terms) ──────────────────────

        yield return Term("hurricane-season", "Hurricane season", "The official period (June 1 - November 30 in the Atlantic) during which tropical cyclones are most likely to form.",
            pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        yield return Term("cyclone-season", "Cyclone season", "The period when tropical cyclones are most active in a given basin; varies by hemisphere and ocean region.",
            pillar: "weather", linkedEntry: "typhoon-and-cyclone-seasons-worldwide");

        yield return Term("typhoon-season", "Typhoon season", "The period of peak tropical cyclone activity in the Western North Pacific; year-round but peaks July through November.",
            pillar: "weather", linkedEntry: "typhoon-and-cyclone-seasons-worldwide");

        yield return Term("monsoon-term", "Monsoon", "A seasonal reversal of wind direction, most pronounced in the Indian Ocean, driven by differential heating of land and sea.",
            pron: "mon-SOON", pillar: "weather", linkedEntry: "monsoon-patterns-indian-ocean");

        yield return Term("saffir-simpson-scale", "Saffir-Simpson scale", "A 1-to-5 rating of hurricane intensity based on maximum sustained wind speed; Categories 3-5 are major hurricanes.",
            pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        yield return Term("dvorak-scale", "Dvorak technique", "A satellite-based method for estimating tropical cyclone intensity using cloud pattern analysis; assigns T-numbers from 1.0 to 8.0.",
            pron: "DVOR-ak", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "typhoon-and-cyclone-seasons-worldwide");

        yield return Term("tropical-wave", "Tropical wave", "An easterly wave in the tropical atmosphere that can develop into a tropical depression; the seed of many Atlantic hurricanes.",
            pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete", aliases: new[] { "easterly wave" });

        yield return Term("tropical-depression-term", "Tropical depression", "An organized system of clouds and thunderstorms with a defined circulation and maximum sustained winds below 34 knots.",
            pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        yield return Term("tropical-storm-term", "Tropical storm", "A tropical cyclone with maximum sustained winds of 34-63 knots; assigned a name by the responsible meteorological agency.",
            pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        yield return Term("named-storm", "Named storm", "A tropical cyclone that has reached tropical storm strength (34 knots) and been assigned a name by the regional warning center.",
            pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        yield return Term("cape-verde-storm", "Cape Verde storm", "A hurricane that forms from a tropical wave near the Cape Verde Islands off West Africa and tracks across the open Atlantic.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        yield return Term("eye-storm", "Eye", "The calm center of a tropical cyclone, typically 10-40 nm in diameter, surrounded by the most violent winds in the eyewall.",
            pillar: "weather", linkedEntry: "storm-avoidance-and-tracking");

        yield return Term("eyewall", "Eyewall", "The ring of intense thunderstorms surrounding the eye of a tropical cyclone; contains the strongest winds and heaviest rain.",
            pillar: "weather", linkedEntry: "storm-avoidance-and-tracking");

        yield return Term("rain-bands", "Rain bands", "Spiral bands of thunderstorms extending outward from the center of a tropical cyclone, producing heavy rain and gusty winds.",
            pillar: "weather", linkedEntry: "storm-avoidance-and-tracking");

        yield return Term("storm-surge-term", "Storm surge", "An abnormal rise in sea level caused by wind and low pressure in a tropical cyclone; the primary killer in coastal hurricanes.",
            pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        yield return Term("dangerous-semicircle", "Dangerous semicircle", "The side of a tropical cyclone's track where the rotational wind adds to forward motion, producing the strongest winds and seas.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "storm-avoidance-and-tracking");

        yield return Term("navigable-semicircle", "Navigable semicircle", "The side of a tropical cyclone's track where rotational wind is partially offset by forward motion; less dangerous but still severe.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "storm-avoidance-and-tracking");

        yield return Term("one-two-three-rule", "1-2-3 rule", "NHC avoidance guideline adding 100/200/300 nm buffers at 24/48/72 hours to the forecast track to define a danger zone.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "storm-avoidance-and-tracking", aliases: new[] { "Mariner's 1-2-3 rule", "danger rule" });

        yield return Term("recurvature", "Recurvature", "The point at which a tropical cyclone's track curves poleward and then eastward, transitioning into the mid-latitude westerlies.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "storm-avoidance-and-tracking");

        yield return Term("insurance-exclusion-zone", "Insurance exclusion zone", "A geographic area defined in marine insurance policies where hull coverage is void during the named-storm season.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "hurricane-season-atlantic-complete");

        // ── Mediterranean Winds (8 terms, no duplicates of geo pack) ──

        yield return Term("tramontane", "Tramontane", "A cold northwesterly wind affecting the coast from the Pyrenees to Corsica, similar to the Mistral but from a more westerly quadrant.",
            pron: "trah-mon-TAHN", pillar: "weather", linkedEntry: "mediterranean-seasonal-winds");

        yield return Term("levante", "Levante", "A warm, moist easterly wind through the Strait of Gibraltar, bringing fog and rain; can blow 25-40 knots for days.",
            pron: "leh-VAHN-teh", pillar: "weather", linkedEntry: "mediterranean-seasonal-winds");

        yield return Term("gregale", "Gregale", "A strong northeasterly wind affecting Malta, Sicily, and the central Mediterranean, most common in winter.",
            pron: "greh-GAH-leh", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "mediterranean-seasonal-winds");

        yield return Term("libeccio", "Libeccio", "A southwesterly wind in the Tyrrhenian Sea, often bringing rain and rough seas to Corsica and Sardinia.",
            pron: "lee-BEH-choh", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "mediterranean-seasonal-winds");

        yield return Term("ponente", "Ponente", "A gentle westerly wind in the western Mediterranean, often the afternoon sea breeze; the most pleasant of the named Med winds.",
            pron: "poh-NEN-teh", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "mediterranean-seasonal-winds");

        yield return Term("sirocco-wind", "Sirocco", "A warm, dust-laden wind blowing from the Sahara northward across the Mediterranean, bringing haze, humidity, and red dust.",
            pron: "sih-ROK-oh", pillar: "weather", linkedEntry: "mediterranean-seasonal-winds", aliases: new[] { "Scirocco" });

        yield return Term("etesian-winds", "Etesian winds", "The ancient Greek name for the Meltemi -- seasonal northerly winds in the Aegean, from the Greek 'etesios' meaning annual.",
            pron: "eh-TEE-zhun", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "mediterranean-seasonal-winds");

        yield return Term("diurnal-wind-cycle", "Diurnal wind cycle", "The daily pattern of wind variation caused by solar heating -- typically lighter at night and in the early morning, strongest in the afternoon.",
            pillar: "weather", linkedEntry: "microclimate-effects-coastal");

        // ── ENSO & Climate (5 terms) ──────────────────────────────────

        yield return Term("el-nino", "El Nino", "The warm phase of ENSO, characterized by above-normal sea surface temperatures in the central and eastern tropical Pacific.",
            pron: "el NEEN-yoh", pillar: "weather", linkedEntry: "el-nino-la-nina-sailing-impact");

        yield return Term("la-nina", "La Nina", "The cool phase of ENSO, characterized by below-normal sea surface temperatures in the central and eastern tropical Pacific.",
            pron: "lah NEEN-yah", pillar: "weather", linkedEntry: "el-nino-la-nina-sailing-impact");

        yield return Term("enso", "ENSO", "El Nino-Southern Oscillation -- the coupled ocean-atmosphere cycle in the tropical Pacific that drives global weather variability.",
            pillar: "weather", linkedEntry: "el-nino-la-nina-sailing-impact");

        yield return Term("nino-three-four", "Nino 3.4 index", "The key ENSO indicator: the sea surface temperature anomaly in a defined region (5N-5S, 170W-120W) of the central tropical Pacific.",
            rarity: GlossaryRarity.Rare, pillar: "weather", linkedEntry: "el-nino-la-nina-sailing-impact");

        yield return Term("subtropical-high", "Subtropical high", "A semi-permanent high-pressure cell in the subtropics (around 30 degrees latitude) that steers trade winds and tropical cyclone tracks.",
            pillar: "weather", linkedEntry: "el-nino-la-nina-sailing-impact", aliases: new[] { "subtropical ridge" });

        // ── Weather Instruments & Sources (10 terms) ───────────────────

        yield return Term("grib-term", "GRIB", "GRIdded Binary -- the WMO standard data format for delivering numerical weather prediction data on a latitude/longitude grid.",
            pillar: "weather", linkedEntry: "using-grib-files-practically");

        yield return Term("navtex-term", "Navtex", "An automated system broadcasting navigation warnings and weather forecasts via radio on 518 kHz, received within 250-400 nm of shore.",
            pillar: "weather", linkedEntry: "vhf-weather-forecasts-at-sea", aliases: new[] { "NAVTEX" });

        yield return Term("safetynet", "SafetyNET", "An Inmarsat C satellite broadcast service delivering weather forecasts, storm warnings, and navigational warnings to vessels at sea.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "vhf-weather-forecasts-at-sea");

        yield return Term("inmarsat-c", "Inmarsat C", "A satellite communication system providing global text messaging, SafetyNET reception, and distress alerting for GMDSS compliance.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "vhf-weather-forecasts-at-sea");

        yield return Term("synoptic-chart-term", "Synoptic chart", "A weather map showing the state of the atmosphere at a specific time, with isobars, fronts, and pressure centers.",
            pillar: "weather", linkedEntry: "synoptic-chart-basics");

        yield return Term("pilot-chart-term", "Pilot chart", "A monthly chart showing average wind direction, strength, current, wave height, and storm frequency for an ocean region.",
            pillar: "weather", linkedEntry: "pilot-charts-and-routing");

        yield return Term("wind-rose-term", "Wind rose", "A circular diagram showing the frequency and strength of wind from each compass direction at a specific location.",
            pillar: "weather", linkedEntry: "using-grib-files-practically");

        yield return Term("wave-model", "Wave model", "A numerical model that forecasts wave height, period, and direction; examples include WaveWatch III and ECMWF WAM.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "using-grib-files-practically");

        yield return Term("ensemble-model-term", "Ensemble model", "A set of forecast model runs with slightly varied initial conditions, used to estimate forecast uncertainty.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "using-grib-files-practically");

        yield return Term("weather-window-term", "Weather window", "A period of favorable conditions between weather systems, used to time departures for offshore passages.",
            pillar: "weather", linkedEntry: "weather-windows-and-passage-timing");

        // ── Cloud Types (10 terms) ────────────────────────────────────

        yield return Term("cirrus-cloud", "Cirrus", "High, thin, wispy ice-crystal clouds; the first visual sign of an approaching warm front, often appearing 24-36 hours ahead.",
            pron: "SEER-us", pillar: "weather", linkedEntry: "reading-clouds-for-sailors");

        yield return Term("cirrostratus-cloud", "Cirrostratus", "A thin, milky cloud veil that produces a halo around the sun or moon; indicates a warm front 12-24 hours away.",
            pron: "seer-oh-STRAH-tus", pillar: "weather", linkedEntry: "reading-clouds-for-sailors");

        yield return Term("altostratus-cloud", "Altostratus", "A grey mid-level cloud layer that gradually thickens until it obscures the sun; warm front 6-12 hours away.",
            pron: "al-toh-STRAH-tus", pillar: "weather", linkedEntry: "reading-clouds-for-sailors");

        yield return Term("altocumulus-cloud", "Altocumulus", "Mid-level rounded grey-white cloud puffs; altocumulus castellanus (with turrets) warns of afternoon thunderstorms.",
            pron: "al-toh-KYOO-myuh-lus", pillar: "weather", linkedEntry: "reading-clouds-for-sailors");

        yield return Term("cumulonimbus-cloud", "Cumulonimbus", "The thunderstorm cloud: a massive vertical tower with an anvil top, producing squalls, lightning, hail, and violent wind shifts.",
            pron: "kyoo-myuh-loh-NIM-bus", pillar: "weather", linkedEntry: "reading-clouds-for-sailors", aliases: new[] { "Cb" });

        yield return Term("cumulus-cloud", "Cumulus", "Fair-weather cotton-ball clouds with flat bases; small cumulus indicates convection but no rain. Towering cumulus warns of showers.",
            pron: "KYOO-myuh-lus", pillar: "weather", linkedEntry: "reading-clouds-for-sailors", aliases: new[] { "Cu" });

        yield return Term("stratus-cloud", "Stratus", "A flat, grey, featureless low cloud layer associated with drizzle and poor visibility.",
            pron: "STRAH-tus", pillar: "weather", linkedEntry: "reading-clouds-for-sailors", aliases: new[] { "St" });

        yield return Term("nimbostratus-cloud", "Nimbostratus", "Thick, dark, rain-bearing cloud producing continuous rain or snow; indicates a warm front at your position.",
            pron: "nim-boh-STRAH-tus", pillar: "weather", linkedEntry: "reading-clouds-for-sailors", aliases: new[] { "Ns" });

        yield return Term("lenticular-cloud", "Lenticular cloud", "A smooth, lens-shaped cloud forming over or downwind of mountains, indicating strong mountain waves and turbulent flow.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "reading-clouds-for-sailors");

        yield return Term("mammatus-cloud", "Mammatus", "Pouch-like formations hanging from the underside of cumulonimbus anvils, indicating severe turbulence and powerful updrafts.",
            pron: "mah-MAH-tus", rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "reading-clouds-for-sailors");

        // ── Seasonal Cruising Terms (7 terms) ─────────────────────────

        yield return Term("winter-layup", "Winter layup", "The period when a boat is hauled out of the water and stored ashore for the off-season, with systems winterized.",
            pillar: "geography", linkedEntry: "mediterranean-cruising-calendar");

        yield return Term("spring-commissioning", "Spring commissioning", "The annual process of preparing a boat for launch after winter layup: antifouling, engine service, rigging inspection, and provisioning.",
            pillar: "geography", linkedEntry: "mediterranean-cruising-calendar");

        yield return Term("haul-out-season", "Haul-out season", "The period when boats are lifted from the water for storage, maintenance, or storm avoidance; varies by region.",
            pillar: "geography", linkedEntry: "mediterranean-cruising-calendar");

        yield return Term("snowbird-fleet", "Snowbird fleet", "Cruising boats that migrate south in autumn and north in spring, following the seasons between temperate and tropical waters.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography", linkedEntry: "winter-sailing-and-offshore-seasons");

        yield return Term("trade-wind-season", "Trade wind season", "The period when the trade winds blow most steadily in a given region; typically winter in the tropics.",
            pillar: "geography", linkedEntry: "caribbean-cruising-calendar");

        yield return Term("shoulder-season", "Shoulder season", "The transitional period between peak and off-season, offering a compromise of weather, crowds, and cost.",
            pillar: "geography", linkedEntry: "caribbean-cruising-calendar");

        yield return Term("monsoon-trough-term", "Monsoon trough", "The low-pressure zone along which the monsoon winds converge; its position shifts with the seasons and can spawn cyclones.",
            rarity: GlossaryRarity.Uncommon, pillar: "weather", linkedEntry: "monsoon-patterns-indian-ocean");
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // ── Quiz 1: Hurricane Season ──────────────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "hurricane-season-quiz",
            Title = "Atlantic Hurricane Season -- Mastery Check",
            Description = "Test your knowledge of hurricane season dates, storm categories, tracking, avoidance rules, and insurance implications.",
            TargetEntrySlug = "hurricane-season-atlantic-complete",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "When does the Atlantic hurricane season officially begin and end?",
                    Choices = new() {
                        "May 1 to October 31",
                        "June 1 to November 30",
                        "July 1 to December 31",
                        "May 15 to November 15"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The NHC defines the Atlantic hurricane season as June 1 through November 30. NOAA begins issuing Tropical Weather Outlooks on May 15."
                },
                new() {
                    Prompt = "Which months represent the peak of Atlantic hurricane activity?",
                    Choices = new() {
                        "June and July",
                        "July and August",
                        "August through October",
                        "October and November"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "August through October produces the majority of named storms and major hurricanes, with September historically being the single most active month."
                },
                new() {
                    Prompt = "On the Saffir-Simpson scale, at what wind speed does a tropical storm become a Category 1 hurricane?",
                    Choices = new() {
                        "34 knots (39 mph)",
                        "50 knots (58 mph)",
                        "64 knots (74 mph)",
                        "83 knots (96 mph)"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "A tropical cyclone becomes a hurricane at 64 knots (74 mph) sustained winds. Below that, it is classified as a tropical storm (34-63 kt) or tropical depression (<34 kt)."
                },
                new() {
                    Prompt = "Which tropical cyclone basin produces storms year-round with no defined off-season?",
                    Choices = new() {
                        "North Atlantic",
                        "South Pacific",
                        "Western North Pacific",
                        "North Indian Ocean"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Western North Pacific can produce typhoons in any month, though the vast majority form between May and November. It is the world's busiest tropical cyclone basin."
                },
                new() {
                    Prompt = "What does the Mariner's 1-2-3 Rule add to the forecast track at 48 hours?",
                    Choices = new() {
                        "50 nautical miles",
                        "100 nautical miles",
                        "200 nautical miles",
                        "300 nautical miles"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The 1-2-3 Rule adds 100 nm at 24 hours, 200 nm at 48 hours, and 300 nm at 72 hours to account for forecast track uncertainty."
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
                    Explanation = "The right side of the track (in the Northern Hemisphere) is the dangerous semicircle, where the storm's forward motion adds to the rotational wind speed."
                },
                new() {
                    Prompt = "What happens to most cruising yacht hull insurance if the boat is in the Caribbean hurricane zone during named-storm season?",
                    Choices = new() {
                        "Premiums double but coverage continues",
                        "Coverage is void within the exclusion zone",
                        "Coverage applies only if the boat is in a marina",
                        "No change -- standard coverage applies year-round"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Most bluewater hull policies contain a named-storm exclusion zone. If your vessel is within that zone during a named storm, coverage is void. Specific boundaries vary by insurer."
                },
            }
        };

        // ── Quiz 2: Mediterranean Winds ───────────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "mediterranean-winds-quiz",
            Title = "Mediterranean Winds -- Match the Wind",
            Description = "Test your knowledge of the named winds of the Mediterranean: direction, region, season, and sailing implications.",
            TargetEntrySlug = "mediterranean-seasonal-winds",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The Meltemi (Etesian) wind blows primarily in which region and season?",
                    Choices = new() {
                        "Adriatic Sea in winter",
                        "Aegean Sea in summer (June-September)",
                        "Gulf of Lion year-round",
                        "Strait of Gibraltar in spring"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Meltemi blows from the north-northeast in the Aegean Sea, primarily from mid-May through mid-September, peaking in July and August at 20-30+ knots."
                },
                new() {
                    Prompt = "The Mistral is channeled down which geographic feature?",
                    Choices = new() {
                        "The Strait of Messina",
                        "The Dinaric Alps",
                        "The Rhone Valley",
                        "The Strait of Gibraltar"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Mistral is a cold northwest wind channeled between the Alps and the Massif Central down the Rhone Valley, reaching its full strength in the Gulf of Lion."
                },
                new() {
                    Prompt = "What is the primary characteristic of the Bora wind?",
                    Choices = new() {
                        "Warm and dust-laden from the Sahara",
                        "A violent katabatic wind descending from the Balkan mountains",
                        "A gentle westerly afternoon sea breeze",
                        "A persistent easterly through Gibraltar"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Bora is a cold, violent katabatic wind that descends from the Dinaric Alps onto the Adriatic coast, going from calm to 45+ knots in minutes."
                },
                new() {
                    Prompt = "Which wind carries Saharan dust across the Mediterranean?",
                    Choices = new() {
                        "Tramontane",
                        "Gregale",
                        "Sirocco",
                        "Ponente"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Sirocco (Scirocco) originates over the Sahara and blows north across the Mediterranean, carrying dust that coats boats with fine red sand."
                },
                new() {
                    Prompt = "During which month is the Aegean Meltemi typically at its strongest?",
                    Choices = new() {
                        "April",
                        "June",
                        "July or August",
                        "October"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Meltemi peaks in July and August, when sustained winds of 25-35 knots are common in the Cycladic channels."
                },
                new() {
                    Prompt = "The Levante is an easterly wind most associated with which geographic feature?",
                    Choices = new() {
                        "The Gulf of Lion",
                        "The Strait of Gibraltar",
                        "The Adriatic Sea",
                        "The Aegean Sea"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Levante is a warm, moist easterly wind that blows through the Strait of Gibraltar, often bringing fog and reduced visibility."
                },
                new() {
                    Prompt = "What is the best overall month for Mediterranean cruising according to experienced sailors?",
                    Choices = new() {
                        "July",
                        "August",
                        "September",
                        "November"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "September offers the warmest water, moderating winds, thinning crowds, dropping prices, and golden autumn light -- widely considered the best month in the Med."
                },
            }
        };

        // ── Quiz 3: Cruising Calendars ────────────────────────────────

        yield return new QuizSeedStub
        {
            Slug = "cruising-calendars-quiz",
            Title = "Cruising Calendars -- When to Go Where",
            Description = "Test your knowledge of seasonal timing for the world's major cruising routes and destinations.",
            TargetEntrySlug = "caribbean-cruising-calendar",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "When does the ARC (Atlantic Rally for Cruisers) typically depart Las Palmas for the Caribbean?",
                    Choices = new() {
                        "Early October",
                        "Late November",
                        "Mid-January",
                        "Early March"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The ARC departs Las Palmas in the last week of November, timed for the end of hurricane season and the establishment of the northeast trade winds."
                },
                new() {
                    Prompt = "What is the departure window for the Coconut Milk Run (Panama/Galapagos to the Marquesas)?",
                    Choices = new() {
                        "November - December",
                        "March - April",
                        "June - July",
                        "August - September"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The classic departure window is March through April, when the ITCZ is at its narrowest in the eastern Pacific. This timing allows arrival in New Zealand before the November cyclone season."
                },
                new() {
                    Prompt = "Why must Pacific cruisers reach New Zealand by early November?",
                    Choices = new() {
                        "New Zealand closes its borders in winter",
                        "The South Pacific cyclone season runs November through April",
                        "The southeast trades reverse direction in November",
                        "New Zealand marina rates double after November"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The South Pacific cyclone season runs from November 1 through April 30. Boats must be south of the cyclone belt or in an approved facility before the season begins."
                },
                new() {
                    Prompt = "Thailand's Andaman coast sailing season runs during which months?",
                    Choices = new() {
                        "May to October",
                        "June to September",
                        "November to April",
                        "Year-round"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "Thailand's Andaman coast is a November-to-April destination. The southwest monsoon (May-October) brings heavy rain, unsettled conditions, and rough seas."
                },
                new() {
                    Prompt = "Which monsoon season is the 'cruiser's friend' for westbound Indian Ocean passages?",
                    Choices = new() {
                        "The southwest monsoon (May-September)",
                        "The northeast monsoon (November-March)",
                        "The pre-monsoon transition (April-May)",
                        "The post-monsoon transition (October-November)"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "The northeast monsoon (November-March) brings steady, dry, moderate winds ideal for westbound passages from Southeast Asia toward Sri Lanka, the Maldives, and East Africa."
                },
                new() {
                    Prompt = "For the Bermuda-to-Azores leg of the Atlantic return, which months are typically best?",
                    Choices = new() {
                        "January - February",
                        "Late May - early June",
                        "August - September",
                        "November - December"
                    },
                    CorrectChoiceIndex = 1,
                    Explanation = "Late May to early June is the standard window for the Bermuda-to-Azores passage, sailing northeast into the mid-latitude westerlies while avoiding the peak hurricane season."
                },
                new() {
                    Prompt = "What is the narrowest sailing window among these high-latitude destinations?",
                    Choices = new() {
                        "Norway (June-September)",
                        "Alaska (June-August)",
                        "Iceland/Greenland (July-August)",
                        "Patagonia (December-March)"
                    },
                    CorrectChoiceIndex = 2,
                    Explanation = "Iceland and Greenland offer the narrowest window -- effectively just July and August, with Greenland's west coast accessible for only about 6 weeks in most years."
                },
            }
        };
    }
}
