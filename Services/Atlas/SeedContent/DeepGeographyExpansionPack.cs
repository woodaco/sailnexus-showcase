using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep geography expansion — trade wind circuits, cruising ground deep
/// dives, great capes, and high-latitude sailing. Eight entries covering
/// the world's major cruising regions and ocean passages with the depth
/// and sourcing expected of a cruising reference library.
///
/// Pillar coverage:
///   geography (cruising-grounds)  — 5 entries
///   geography (famous-passages)   — 3 entries
///
/// Total: 8 entries + ~32 glossary terms + 8 quizzes.
///
/// Sources include Jimmy Cornell (World Cruising Routes, World Cruising
/// Destinations), Rod Heikell (Mediterranean, Indian Ocean guides),
/// Chris Doyle (Caribbean guides), Nigel Calder (Pacific Crossing Guide),
/// RCC Pilotage Foundation, Hal Roth, Robin Knox-Johnston, and Adlard Coles.
/// </summary>
public class DeepGeographyExpansionPack : IAtlasContentPack
{
    public string PackId => "87-deep-geography-expansion";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder G(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "geography", topic);

        //  1. TRADE WIND CIRCUIT

        yield return G("famous-passages")
            .Slug("trade-wind-circuit")
            .Title("The Trade Wind Circuit")
            .Subtitle("Following the wind around the world: Atlantic, Pacific, and Indian Ocean circuits")
            .Summary("The trade wind circuits are the great highways of ocean cruising. By following the atmospheric circulation patterns -- northeast trades south, southeast trades west, westerlies east -- sailors can circumnavigate each ocean basin with the wind predominantly aft. The Atlantic circuit is the most popular, but the Pacific and Indian Ocean circuits offer equally compelling routes governed by the same meteorological logic.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("geography", "famous-passages", "trade-winds", "circumnavigation", "ocean-passages", "routing")
            .Prereqs("the-atlantic-circle")
            .Related("routing-across-oceans", "tropical-weather-patterns-deep", "ocean-currents-for-sailors-deep")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("World Cruising Destinations", "Jimmy Cornell", 2020)
            .Citation("Ocean Passages for the World", "UK Hydrographic Office", 2004)
            .Body(
@"## The principle

<figure-GlobalWindDiagram />

Every ocean has a circulation pattern driven by the same atmospheric engine. The subtropical high-pressure cells -- the Azores High in the North Atlantic, the Pacific High in the North Pacific, the Indian Ocean High in the Southern Hemisphere -- generate clockwise (Northern) or counter-clockwise (Southern) wind patterns around their perimeters. Sailors who follow these patterns sail with the wind; sailors who fight them sail against it. The trade wind circuit is the practical expression of this principle: a loop around an ocean basin that keeps the wind aft of the beam for the entire voyage.

## The Atlantic circuit

The Atlantic circuit is the most traveled ocean cruising route in the world, completed by thousands of yachts each year. It begins in northern Europe or the Mediterranean and follows a well-established sequence:

**Leg 1: South to the Canaries (800-1,200 nm).** From the English Channel, Bay of Biscay, or Gibraltar, yachts sail south along the Portuguese and Moroccan coasts, riding the Portuguese trades -- a northerly wind that blows reliably from June through October. The Canary Islands (Las Palmas de Gran Canaria is the traditional staging port) offer a final opportunity to provision, complete repairs, and wait for the departure window.

**Leg 2: Canaries to Cape Verdes (850 nm).** An optional stop at the Cape Verde Islands, roughly 850 nm south-southwest of the Canaries. The Cape Verdes shorten the subsequent Atlantic crossing and offer a taste of West African culture, but the anchorages are rolly, provisioning is limited, and petty theft is a persistent concern.

**Leg 3: The Atlantic crossing (2,100-2,800 nm).** The trade wind passage from the Canaries or Cape Verdes to the Caribbean. The ARC (Atlantic Rally for Cruisers) departs Las Palmas each November with 200-300 boats. The northeast trades blow at 15-25 knots, producing broad reaches and runs. Most boats average 120-150 nm per day, completing the crossing in 14-21 days. The critical routing decision is how far south to dip before turning west: too far north risks the light airs of the Azores High; too far south extends the distance and risks the ITCZ squalls.

**Leg 4: Caribbean cruising (variable).** Most boats spend one to three seasons in the Caribbean -- November through June each year -- exploring the Leewards, Windwards, Virgins, and Greater Antilles.

**Leg 5: North to Bermuda (850-1,000 nm).** In May or early June, before hurricane season intensifies, boats depart the Caribbean northward. The passage to Bermuda crosses the Gulf Stream and can produce rough conditions where the north-flowing current meets a norther.

**Leg 6: Bermuda to the Azores (1,800 nm).** The return crossing of the Atlantic, now on the westerly wind belt. The passage is typically harder than the outbound trade wind crossing: the westerlies are less consistent, frontal systems bring weather changes every few days, and the seas are shorter and steeper.

**Leg 7: Azores to home (800-1,200 nm).** The final leg from the Azores back to northern Europe or the Mediterranean, typically completed in June or July.

## The Pacific circuit

The Pacific circuit follows the southeast trades westward from the Americas to Oceania:

**Outbound (west).** Mexico or Panama to the Marquesas (2,800-3,200 nm), then through the Tuamotus to Tahiti, onward through the Cook Islands, Tonga, Fiji, and either New Zealand or Australia before cyclone season (November). This is the famed Coconut Milk Run.

**Return (east).** The return is the challenge. The direct route east against the trades is impractical. Most circumnavigators continue west through Indonesia, across the Indian Ocean, and around the Cape of Good Hope. Those returning to the Pacific coast of the Americas must either sail north to the latitude of the westerlies (35-40S or 35-40N) and work east, or ship the yacht home. A common return route runs from New Zealand south to 40-45S, east across the Southern Ocean to Cape Horn, then north along the South American coast.

**Timing.** The entire Pacific circuit is governed by the South Pacific cyclone season (November-April). Boats leaving Mexico in March must reach New Zealand by November -- a distance of roughly 7,000 nm with multiple island stops.

## The Indian Ocean circuit

The Indian Ocean circuit is the least traveled of the three, complicated by monsoon timing and piracy concerns:

**East to west.** Depart Southeast Asia (Thailand, Malaysia) in December-January on the northeast monsoon. Cross to Sri Lanka, the Maldives, and the Seychelles. Continue to Madagascar, the Mozambique Channel, and South Africa -- or north through the Red Sea to the Mediterranean.

**West to east.** Rarely attempted by cruising yachts because the southwest monsoon makes the westbound passages difficult and the Red Sea is a headwind slog in both directions.

**The Red Sea factor.** Boats heading from the Indian Ocean to the Mediterranean must transit the Red Sea -- 1,200 nm of headwinds from Bab-el-Mandeb to Suez. Most attempt this northbound passage in March-April. The alternative is to route south around the Cape of Good Hope, adding 3,000 nm but avoiding the Red Sea entirely.

## Distances and durations

| Circuit | Total distance | Typical duration |
|---------|---------------|-----------------|
| Atlantic | 10,000-12,000 nm | 1-3 years |
| Pacific | 12,000-15,000 nm | 2-4 years |
| Indian Ocean | 8,000-10,000 nm | 1-2 years |
| Full circumnavigation | 26,000-30,000 nm | 3-5 years |

## The weather window imperative

Every leg of every circuit has a departure window -- a period when the prevailing wind is favorable and the cyclone/hurricane risk is acceptable. Missing a window can mean waiting months for the next one. Cornell's World Cruising Routes lists over 500 routes with optimal departure dates, and experienced circumnavigators plan their entire voyage around these windows years in advance. The single most common mistake of novice ocean cruisers is leaving too late and arriving in a cyclone zone during the danger season.")
            .Build();

        //  2. MEDITERRANEAN SAILING GUIDE

        yield return G("cruising-grounds")
            .Slug("deep-mediterranean-sailing")
            .Title("Mediterranean Sailing: Winds, Seasons, and Seamanship")
            .Subtitle("Meltemi, Mistral, Bora, Sirocco -- mastering the Med's signature wind systems and cruising culture")
            .Summary("The Mediterranean is a nearly enclosed sea with some of the most complex and powerful regional wind systems in the world. Understanding the Meltemi, Mistral, Bora, and Sirocco is essential for safe passage planning. Combined with the unique demands of Med mooring, island-hopping logistics, and a cruising season compressed into May through October, the Med rewards preparation and punishes complacency.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("geography", "cruising-grounds", "mediterranean", "wind-systems", "med-mooring", "europe")
            .Prereqs("mediterranean-cruising-grounds")
            .Related("trade-wind-circuit", "northern-europe-sailing", "caribbean-deep-cruising")
            .Citation("The Adlard Coles Book of Mediterranean Cruising", "Rod Heikell", 2017)
            .Citation("Mediterranean Cruising Handbook", "Rod Heikell", 2012)
            .Citation("World Cruising Destinations", "Jimmy Cornell", 2020)
            .Citation("Imray Mediterranean Almanac", "Rod Heikell & Lucinda Heikell", 2022)
            .Body(
@"## The four great winds

The Mediterranean has four signature wind systems, each capable of producing dangerous conditions:

### The Meltemi (Aegean)

The Meltemi (also called the Etesian wind) is the dominant summer wind of the Aegean Sea. It blows from the north or north-northwest, typically from mid-June through mid-September, with peak intensity in July and August. The Meltemi is driven by a pressure gradient between a high over the Balkans and a thermal low over Turkey. At its peak, it sustains 25-35 knots for days at a time, with gusts to 45 knots in the acceleration zones between islands.

The Meltemi is a predictable wind -- it builds through the morning, peaks in the afternoon, and eases somewhat after sunset, though it may blow through the night in peak season. It channels between the Cycladic islands, creating venturi effects that amplify velocity in passages like the Kafireas Strait (between Euboea and Andros) where 40-knot gusts are routine.

For cruising sailors, the Meltemi means exhilarating downwind sailing southbound and exhausting upwind work northbound. Experienced Aegean sailors plan their itineraries to work north in the early season (May-June) when the Meltemi is light, then hop south through the Cyclades in July-August with the wind behind them.

### The Mistral (Gulf of Lion)

The Mistral is a cold, dry northwesterly that funnels down the Rhone valley and blasts into the Gulf of Lion and the Ligurian Sea. It is the most powerful wind in the western Mediterranean, regularly sustaining 40-50 knots with gusts above 60. The Mistral typically lasts 3-6 days and is associated with a high-pressure system over the Bay of Biscay and a low over the Gulf of Genoa.

The Mistral creates the worst seas in the western Med. The relatively shallow Gulf of Lion produces short, steep waves that are dangerous for small vessels. The passage from the Balearics to the French coast -- or from Sardinia to the mainland -- requires careful weather routing to avoid Mistral events. Modern forecasting has made the Mistral predictable 48-72 hours in advance, but boats caught out in a full Mistral face survival conditions.

### The Bora (Adriatic)

The Bora is a cold katabatic northeast wind that pours down from the Dinaric Alps onto the Adriatic coast. It is most severe in the northern Adriatic -- from Trieste to Senj in Croatia -- where it can reach hurricane force (above 64 knots) in winter. Summer Bora events are less intense but still dangerous, arriving with little warning as the cold air mass accelerates through mountain passes.

The Bora is notorious for its gusty, unpredictable nature. The wind can be calm at anchor and 50 knots a mile offshore. Croatian sailors know the local signs: a cap of cloud on the Velebit mountains, a sudden temperature drop, and a glassy calm that precedes the first violent gusts. Boats caught at anchor in a Bora must have the best possible ground tackle and scope -- the wind can build from zero to 40 knots in minutes.

### The Sirocco (Scirocco)

The Sirocco is a warm, humid southerly wind that originates over the Sahara Desert and picks up moisture as it crosses the Mediterranean. It brings haze, rain, and poor visibility, and can produce uncomfortable swells along south-facing coasts. In the Adriatic, the Sirocco (called Jugo in Croatian) builds gradually over 24-48 hours and can sustain 25-35 knots. Unlike the Bora, the Sirocco gives plenty of warning.

## Island hopping: the art and logistics

Mediterranean cruising is fundamentally about island hopping -- short passages of 20-60 nm between islands or harbors, each with its own character.

**Greece.** The Cyclades, Dodecanese, Sporades, and Ionian Islands offer hundreds of anchorages and small harbors. Most are open to one quadrant or another, so wind direction determines where you can anchor safely. The Greek island-hopping cruiser learns to read the afternoon wind forecast and choose the evening's anchorage accordingly.

**Croatia.** Over a thousand islands along the Dalmatian coast. The ACI marina network provides excellent infrastructure, but in high season (July-August), berths fill by early afternoon. The alternative is anchoring or taking a lazy line in a konoba (restaurant) bay, where the establishment provides mooring in exchange for your dinner patronage.

**Turkey.** The Turkish Aegean and Mediterranean coasts offer the best value in the Med. Marinas are modern and affordable, the cuisine is extraordinary, and the coastline is peppered with ancient ruins accessible only by boat. The koy (bay) system of anchoring -- stern-to with a line ashore to a rock or tree -- is a Turkish specialty.

## Med mooring: the essential skill

Med mooring is the signature seamanship challenge of the Mediterranean. The technique requires backing the boat stern-first into a berth between two neighbors, dropping the anchor 50-80 meters out, and paying out chain while a crew member on the bow controls the rate. The stern is secured to the quay with mooring lines, and the chain is tensioned to hold the bow off.

The difficulties are compounding: wind blowing you sideways, prop walk pulling the stern to one side, chain from neighboring boats fouling your anchor, and an audience of experienced sailors evaluating your technique from the quayside cafes. Mastery comes only with practice -- many Mediterranean harbormasters estimate that 30-40 attempts are needed before a crew can Med moor confidently in challenging conditions.

**Key techniques:**
- Approach slowly -- 1 knot maximum final approach speed
- Drop the anchor early and let the chain run; trying to drop too late leaves insufficient scope
- Use short bursts of reverse thrust to control the stern, with the rudder to counteract prop walk
- Have fenders rigged on both sides -- your stern may swing before it settles
- Never fight the wind: if a crosswind is pushing you sideways, abort and try again or request a different berth

## The cruising season

The Mediterranean season compresses into six months: May through October. Within that window, the shoulders (May-June, September-October) offer the best sailing -- moderate winds, fewer crowds, and cooler but still pleasant temperatures. July and August bring peak tourism, extreme heat in the eastern Med (40C+ in Greece and Turkey), and the most intense Meltemi. Many experienced cruisers avoid the Aegean in August entirely.

**Winter.** The Med in winter is cold, wet, and storm-battered. Most cruisers haul out by November. Turkey (Marmaris, Finike) and Greece (Preveza, Lefkada) offer the cheapest haul-out rates. Spain and the Balearics are more expensive but offer better year-round infrastructure.

**Schengen.** Non-EU citizens are limited to 90 days in the Schengen Zone in any 180-day period. This shapes itineraries: cruisers often alternate between Schengen (Greece, Croatia, Spain) and non-Schengen (Turkey, Montenegro, Albania) countries to reset their clock.")
            .Build();

        //  3. CARIBBEAN CRUISING

        yield return G("cruising-grounds")
            .Slug("caribbean-deep-cruising")
            .Title("Caribbean Cruising: The Complete Guide")
            .Subtitle("Hurricane season, island chains, customs procedures, trade wind tactics, and security")
            .Summary("The Caribbean is the world's most popular cruising destination, drawing thousands of boats each winter to its steady trade winds and warm water. But the Caribbean demands respect: hurricane season shapes every plan, customs procedures vary wildly between island nations, and security concerns in some areas require vigilance. This guide covers the practical realities of Caribbean cruising beyond the postcard images.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("geography", "cruising-grounds", "caribbean", "hurricanes", "trade-winds", "provisioning", "customs")
            .Prereqs("caribbean-cruising-grounds")
            .Related("trade-wind-circuit", "deep-mediterranean-sailing", "pacific-islands-cruising")
            .Citation("Cruising Guide to the Leeward Islands", "Chris Doyle", 2021)
            .Citation("Cruising Guide to the Windward Islands", "Chris Doyle", 2020)
            .Citation("Cruising Guide to the Virgin Islands", "Nancy & Simon Scott", 2022)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## Hurricane season: the defining constraint

The Atlantic hurricane season runs officially from June 1 through November 30, with peak activity from August through October. This six-month window dictates the rhythm of Caribbean cruising more than any other factor.

**The insurance line.** Most marine insurance policies require vessels to be south of latitude 12 degrees 40 minutes north (roughly the latitude of Grenada) or in a designated hurricane hole during hurricane season. Boats north of this line without a named-storm endorsement may find their coverage voided.

**Cyclone climatology.** Hurricanes form from tropical waves that roll off the West African coast and cross the Atlantic. The Cape Verde-type hurricanes -- the most powerful -- develop in the central Atlantic and curve north and west through the island chains. Historical data shows that the southern Caribbean (Trinidad, Grenada, Bonaire) is hit far less frequently than the northern islands (BVI, USVI, St. Martin).

**Decision point: stay or go?** In June, every Caribbean cruiser faces the same question. The options: (1) sail south to Trinidad or Grenada and haul out in a boatyard inside the insurance zone; (2) sail north to the US East Coast, Bermuda, or the Azores to exit the hurricane belt; (3) stay aboard and monitor weather, ready to run for a hurricane hole if a storm threatens.

## The island chains

### The Leeward Islands

The Leewards stretch from Anguilla south to Dominica. Each island has a distinct character:

**St. Martin/Sint Maarten** -- the duty-free capital of the Caribbean. Bridge opening schedules control access to Simpson Bay Lagoon, the main anchorage. Marine services are excellent. The island straddles the Dutch-French border, offering two cultures, two cuisines, and two customs regimes on one island.

**Antigua** -- English Harbour and Falmouth Harbour form the sailing capital of the Caribbean. Nelson's Dockyard, Antigua Sailing Week (late April), and the Antigua Classic Yacht Regatta draw sailors from around the world. The holding in English Harbour is famously poor -- coral and weed over rock -- and experienced cruisers use a Bahamian moor or take a mooring ball.

**Guadeloupe** -- French sophistication with Caribbean warmth. The Saintes (Iles des Saintes) are a micro-archipelago south of the main island, offering protected anchorages, excellent restaurants, and a manageable scale.

**Dominica** -- the 'Nature Island,' mountainous and lush, with hot springs, waterfalls, and a vibrant Creole culture. The anchorages are deep and exposed -- boats typically pick up PAYS (Portsmouth Association of Yacht Services) mooring buoys off Portsmouth and arrange guided tours through the association.

### The Windward Islands

**Martinique** -- another French department, with the best provisioning in the Eastern Caribbean. Le Marin in the south is a major haul-out center. Fort-de-France offers French supermarkets, hardware stores, and medical facilities.

**St. Lucia** -- Rodney Bay is the traditional ARC finish, with a full-service marina. The Pitons (Gros and Petit) on the southwest coast are a UNESCO World Heritage Site and one of the most photographed anchorages in the Caribbean.

**The Grenadines** -- Bequia, Mustique, Canouan, Mayreau, Tobago Cays, Union Island, Carriacou. The finest island-hopping cruising in the Caribbean: short hops between islands, reef-protected anchorages, and water so clear the bottom is visible in 40 feet. The Tobago Cays Marine Park is the crown jewel -- five uninhabited islands surrounded by a horseshoe reef, with green turtles grazing on the grass beds.

**Grenada** -- the southernmost Windward Island and the traditional hurricane-season refuge. Prickly Bay, Mount Hartman Bay, and Clarkes Court Bay offer secure anchorages. Grenada's boatyards are busy from June through November with boats hauled out for storm season.

### The Virgin Islands

The BVI (Tortola, Virgin Gorda, Jost Van Dyke, Anegada) and USVI (St. Thomas, St. John, St. Croix) form a compact cruising ground with short passages in protected water. Sir Francis Drake Channel is the center of the largest charter fleet in the world. The BVI was devastated by Hurricanes Irma and Maria in 2017 and has rebuilt substantially but not completely.

### The ABCs

Aruba, Bonaire, and Curacao -- the 'ABC islands' -- sit just north of Venezuela, below the hurricane belt. Bonaire is a world-class diving destination. Curacao has excellent marinas and a cosmopolitan Dutch-Caribbean culture. All three are outside the main trade wind sailing routes and are typically visited by boats heading to or from the Panama Canal.

## Clearing in and out

Caribbean customs procedures are the bane of every cruiser's existence. Each island nation has its own requirements, hours, fees, and forms:

**The basics.** On arrival at a port of entry, fly the Q (quarantine) flag and visit customs, immigration, and sometimes the port authority before anyone goes ashore. Present the vessel's registration, crew passports, a crew list, the clearance from the previous port, and sometimes proof of insurance.

**eSeaClear.** Several Eastern Caribbean nations use the eSeaClear electronic system for pre-arrival notification and clearance. It works well when the system is up, but paper forms remain the backup.

**Fees.** Clearance fees vary from zero (some French islands) to significant (BVI charges cruising permits by the day per person). Some islands levy a departure tax per person. Failure to clear in can result in fines, vessel seizure, or deportation.

**Overtime charges.** Clearing in outside business hours incurs overtime fees in most jurisdictions -- sometimes $50-100 USD for a customs officer to process paperwork on a weekend.

## Trade wind sailing tactics

The Caribbean trades blow from the east-northeast at 15-20 knots in the winter season, building to 20-25 knots in the spring trades (March-May). Passages between islands are typically beam reaches or broad reaches -- comfortable and fast.

**Channel acceleration.** Wind accelerates through the channels between high islands (Martinique, Dominica, Guadeloupe). In the Martinique Channel, 30-knot gusts are common even on 15-knot days. The wind shadow in the lee of high islands can extend 20-30 nm downwind, creating a sudden calm followed by violent bullet-like gusts as the wind wraps around the island edges.

**Night passages.** Many experienced Caribbean cruisers make inter-island passages at night, departing in the evening and arriving at dawn. The trades are steadier at night, the shipping traffic is lighter, and the GPS approach to an anchorage at first light is straightforward.

## Provisioning

Provisioning in the Caribbean ranges from excellent (Martinique, St. Martin, Trinidad) to limited (the Grenadines, outer BVI anchorages). French islands have supermarkets that would not be out of place in Paris. British and independent islands rely on smaller shops with less variety and higher prices. Fresh produce is available from local markets on most inhabited islands, but imported goods -- canned foods, cleaning supplies, boat parts -- can be two to three times US prices.

## Security

The Caribbean is generally safe, but theft -- particularly dinghy and outboard theft -- is a persistent problem in some anchorages. Sailors should lock dinghies, use a cable lock on the outboard, and avoid displaying valuables. Specific areas with elevated crime (certain Venezuelan islands, parts of Trinidad's west coast) are well-known in the cruising community and documented in current guidebooks.")
            .Build();

        //  4. PACIFIC ISLANDS CRUISING

        yield return G("cruising-grounds")
            .Slug("pacific-islands-cruising")
            .Title("Pacific Islands Cruising")
            .Subtitle("The Coconut Milk Run in depth: Marquesas to Fiji, cyclone strategy, coral navigation, and atoll pass timing")
            .Summary("Cruising the Pacific Islands is the ultimate blue-water voyage. From the Marquesas through the Tuamotus, Tahiti, Tonga, and Fiji, the route traverses 4,000 nautical miles of the most beautiful and remote sailing water on Earth. Success requires understanding cyclone seasons, coral navigation, atoll pass timing, and provisioning for extended self-sufficiency far from any chandlery.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Tags("geography", "cruising-grounds", "pacific", "polynesia", "coral", "cyclone", "atolls")
            .Prereqs("coconut-milk-run")
            .Related("trade-wind-circuit", "caribbean-deep-cruising", "southeast-asia-cruising")
            .Citation("Charlie's Charts of Polynesia", "Charles & Margo Wood", 2011)
            .Citation("Landfalls of Paradise", "Earl Hinz", 2006)
            .Citation("Pacific Crossing Guide", "Nigel Calder (contributor)", 2018, "https://www.rccpf.org.uk")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## The Coconut Milk Run in detail

The standard westbound Pacific cruising route from the Americas to the western Pacific follows the southeast trade winds. The timing is governed by two immovable constraints: the departure window from the Americas (March-May, after the Pacific hurricane season ends and before the ITCZ moves north) and the arrival deadline in New Zealand or a cyclone-safe port (by early November, before the South Pacific cyclone season begins).

**The passage plan:**

| Leg | Distance | Typical timing |
|-----|----------|---------------|
| Galapagos → Marquesas | 3,000 nm | March-April |
| Marquesas → Tuamotus | 500 nm | May |
| Tuamotus → Tahiti | 200 nm | May-June |
| Tahiti → Tonga (via Cooks) | 1,200 nm | June-July |
| Tonga → Fiji | 400 nm | August-September |
| Fiji → New Zealand | 1,100 nm | October-November |

## The Marquesas: first Pacific landfall

The Marquesas are volcanic islands without barrier reefs -- steep-sided, deeply carved by erosion, and surrounded by deep water. After three weeks at sea, the arrival at Nuku Hiva or Hiva Oa is one of the defining moments of any cruising life. The smell of vegetation after weeks of salt air, the first fresh fruit (pamplemousse, bananas, breadfruit), the thundering waterfalls visible from anchor -- these are the rewards for 3,000 miles of open ocean.

**Anchoring.** Marquesas anchorages are deep (15-25 meters), often with poor holding in volcanic sand and rock. The swell wraps around the islands and enters bays from unexpected angles. Most boats use an anchor snubber and set a stern anchor or tie a line ashore to reduce rolling.

**Provisioning.** Limited and expensive. Small shops in Taiohae (Nuku Hiva) and Atuona (Hiva Oa) stock basic staples. Fresh baguettes are available daily from local bakeries. Fuel is available by jerry can from the quay.

## The Tuamotus: coral navigation

The Tuamotu Archipelago is a chain of 78 coral atolls stretching across 1,500 km of ocean. The French called them the Dangerous Archipelago, and the name remains apt. The atolls are low -- rarely more than 3 meters above sea level -- and invisible on radar until you are dangerously close. GPS has made finding them straightforward, but navigating within them remains a test of skill and nerve.

**Coral piloting.** Inside a Tuamotu atoll lagoon, the water is shallow (2-15 meters), studded with coral heads (bommies) that can rise from a 10-meter bottom to within half a meter of the surface. The only reliable way to see them is by eye from an elevated position -- the mast spreaders or the bow pulpit -- with the sun behind you and high enough to illuminate the bottom. This means coral navigation is a morning activity: with the sun low in the east, you motor westward into the lagoon, reading the water color. Dark blue is deep; turquoise is shallow sand; brown is coral.

**The rules of coral piloting:**
- Never enter an atoll lagoon after 1400 local time (sun too low)
- Always have a lookout aloft or on the bow
- Keep speed below 4 knots so you can stop before hitting a head
- Use polarized sunglasses -- they cut the surface glare dramatically
- Never trust the chartplotter inside an atoll; chart datum can be off by hundreds of meters

## Atoll pass timing

Each atoll has one or more passes (channels through the reef) connecting the lagoon to the open ocean. The tidal exchange through these passes creates currents of 3-8 knots -- more than enough to make a pass dangerous or impassable for a sailing yacht.

**Slack water.** The standard practice is to transit the pass at slack water, the brief period between the flood and ebb when the current is near zero. Slack water in the Tuamotus does not follow a simple tidal cycle -- it is influenced by wind, swell, and the volume of water inside the lagoon. The best local intelligence comes from other cruisers who have recently transited.

**Outgoing current hazard.** An outgoing (ebb) current meeting incoming ocean swell at a pass entrance creates standing waves and breakers that can be lethal. The most dangerous passes -- Fakarava South Pass, Rangiroa's Tiputa Pass -- can produce 2-3 meter standing waves in the pass entrance when the ebb is running against the swell. The rule is absolute: never enter a pass against the ebb with an ocean swell running.

## Cyclone season and cyclone holes

The South Pacific cyclone season runs from November through April, with peak activity from January through March. Cyclones form in the warm waters near the equator and track south-southwest, threatening everything from the Cook Islands to New Zealand.

**Cyclone holes.** Cruisers who stay in the tropics through cyclone season head for established cyclone holes: deeply indented harbors or mangrove-lined lagoons with excellent holding and all-around protection. The most famous Pacific cyclone holes include:
- **Fiji:** Musket Cove (Malolo Lailai), Vuda Point Marina, Savusavu
- **Tonga:** Neiafu (Vava'u) -- partially protected, not ideal
- **New Caledonia:** Noumea has hurricane pits and good haul-out facilities

**New Zealand.** The most common cyclone-season strategy is to sail south to New Zealand (Opua or Whangarei in the North Island), haul out, and return to the tropics the following May. The passage from Fiji to New Zealand (1,100 nm) crosses the weather systems of the Tasman Sea and can be rough. Weather windows are critical -- boats that leave too late (after November 10) risk encountering early-season cyclones or persistent gales.

## Provisioning for the Pacific

Provisioning in the Pacific is an exercise in self-sufficiency. Outside of Tahiti, Suva (Fiji), and Auckland (New Zealand), marine chandleries are nonexistent and grocery selection is limited. Experienced Pacific cruisers:

- Stock 3-4 months of dry goods (rice, pasta, flour, canned goods) before leaving the Americas
- Carry a comprehensive spares inventory: impellers, belts, filters, zincs, hose clamps, electrical connectors
- Fish aggressively -- tuna, mahi-mahi, and wahoo are abundant along the trade wind routes
- Barter where it is culturally appropriate (sevusevu ceremony in Fiji, gifts of fishing gear or tools in the Marquesas and Tuamotus)
- Carry cash in local currencies (Pacific Franc for French Polynesia, Tongan pa'anga, Fijian dollars)

## The reality

The Pacific is not the easy downwind milk run that its nickname suggests. The distances are enormous, the passages are long (3-4 weeks for the first crossing), the coral is unforgiving, and the nearest rescue services are often a thousand miles away. But for sailors who prepare properly, the Pacific rewards with the most extraordinary cruising on Earth: empty anchorages, pristine reefs, welcoming island cultures, and sailing in water so clear and warm that the distinction between swimming and living dissolves.")
            .Build();

        //  5. NORTHERN EUROPE SAILING

        yield return G("cruising-grounds")
            .Slug("northern-europe-sailing")
            .Title("Northern Europe Sailing")
            .Subtitle("Tidal ranges, weather windows, the Baltic, Norwegian fjords, and Scottish islands")
            .Summary("Northern Europe offers some of the most rewarding and challenging sailing on the planet. The English Channel's extreme tides, the North Sea's unpredictable weather, the almost tideless Baltic's short season, Norway's infinite fjords, and Scotland's wild islands demand seamanship skills rarely tested in the tropics. The season is short -- June through September -- but the long summer days and dramatic landscapes make every passage memorable.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("geography", "cruising-grounds", "northern-europe", "tides", "english-channel", "baltic", "norway", "scotland")
            .Related("deep-mediterranean-sailing", "trade-wind-circuit", "patagonia-high-latitudes")
            .Citation("Cruising Association Handbook", "Cruising Association", 2021)
            .Citation("RCC Pilotage Foundation: North Sea Passage Pilot", "RCC Pilotage Foundation", 2019)
            .Citation("RCC Pilotage Foundation: The Baltic Sea", "RCC Pilotage Foundation", 2018)
            .Citation("Clyde Cruising Club: Sailing Directions and Anchorages", "Clyde Cruising Club", 2020)
            .Body(
@"## The English Channel: tides rule everything

The English Channel has some of the largest tidal ranges in the world. At St. Malo on the Brittany coast, spring tides can exceed 12 meters -- the difference between high and low water is a four-story building. At Portland Bill, the tidal race runs at 7 knots on springs. At the Alderney Race (between Alderney and Cap de la Hague), the current exceeds 10 knots.

**Tidal planning.** Channel sailors live by the tidal atlas -- a set of 13 charts (one for each hour of the tidal cycle relative to high water at a standard port) showing the direction and rate of the tidal streams across the Channel. Passage planning without consulting the tidal atlas is not seamanship -- it is gambling. A 5-knot boat sailing against a 3-knot current makes only 2 knots over the ground; the same boat with the current makes 8 knots. The difference between a well-timed and a poorly timed Channel passage can be 6-8 hours.

**The Dover Strait.** The narrowest point of the Channel (21 nm between Dover and Cap Gris-Nez) carries the heaviest commercial shipping traffic in the world. The Traffic Separation Scheme (TSS) funnels ships into northeast and southwest lanes, and yachts must cross these lanes at right angles. In poor visibility, the Dover Strait is one of the most dangerous waters for small craft anywhere in the world.

## Crossing the Bay of Biscay

The Bay of Biscay -- the body of water between the French Atlantic coast and the north coast of Spain -- has a fearsome reputation. Atlantic depressions track across it from west to east, producing sustained gales and a heavy swell that is amplified by the continental shelf. The Bay is 300 nm wide, and there is no shelter between Ushant (northwest France) and Cape Finisterre (northwest Spain).

**The strategy.** Most yachts cross Biscay on a weather window -- a gap of 3-4 days between Atlantic low-pressure systems when the wind is light and the swell has time to subside. The passage takes 2-3 days for a cruising yacht. The French coast offers ports of refuge at Brest, Camaret, and Audierne; the Spanish north coast has Gijon, Santander, and La Coruna. Boats heading south to Portugal often make the passage in two legs: Ushant to La Coruna (450 nm), then La Coruna to Lisbon or the Algarve (350 nm).

## The North Sea

The North Sea is shallow (average depth 95 meters, with extensive areas under 30 meters), tidally active, and subject to rapid weather changes as Atlantic fronts cross northern Europe. Visibility is frequently poor -- sea fog in summer, rain and spray in autumn. The coastline from Belgium through the Netherlands, Germany, and Denmark is low-lying, often marked by offshore sandbanks that shift with the seasons.

**The Frisian Islands.** The Dutch and German Frisian Islands (Texel, Terschelling, Ameland, Borkum, Norderney) offer remarkable small-boat cruising in a landscape shaped entirely by tides. The channels between the islands dry at low water, and passage timing is critical. The reward is a unique cruising experience: anchoring on sandbanks exposed by the falling tide, walking across the seabed between islands, and watching the water return to float the boat off at the next flood.

## The Baltic

The Baltic Sea is a cruiser's paradise for those who can tolerate the short season. From the Danish straits to the Gulf of Finland, the Baltic stretches 1,500 km, taking in the Swedish archipelago, the Aland Islands, the Finnish skerries, the Estonian coast, and the historic ports of the Hanseatic League.

**Almost tideless.** The Baltic has negligible tidal range -- typically less than 30 cm. Water levels are driven by wind and barometric pressure rather than tidal forces. This simplifies pilotage enormously compared to the Channel or the North Sea.

**The Swedish archipelago.** The Stockholm archipelago alone has 30,000 islands. Most are granite rocks with pine trees, connected by marked fairways (channels). Swedish rights of access (allemansratten) allow anchoring and going ashore on uninhabited islands, making the archipelago one of the finest small-boat cruising grounds in Europe.

**Season.** The Baltic season is brutally short: June through August for comfortable cruising, with shoulder season extending to May and September for the hardy. Water temperatures are cold -- 15-18C in summer -- and the weather can change rapidly. Fog is common in early summer. Ice covers the northern Baltic from December through April.

## Norwegian fjords

Norway's coastline, including fjords and islands, stretches over 25,000 km. The fjords -- deep, narrow inlets carved by glaciers -- extend inland for up to 200 km, offering sheltered cruising through some of the most dramatic landscapes in Europe.

**The coast.** The Norwegian coast from Stavanger north to the Lofoten Islands and beyond to Tromsoe and the North Cape is protected by an almost continuous chain of islands and skerries. The Intracoastal Route (Hurtigruten route) allows boats to travel hundreds of miles in sheltered waters. The scenery -- snow-capped mountains, waterfalls dropping directly into the sea, fishing villages clinging to rocky shores -- is among the finest in the world.

**Challenges.** Norwegian fjords are deep -- anchorages of 30-50 meters are common, and some areas offer no anchoring at all. Many cruisers use stern lines to rocks or trees to limit swing room. The weather is cool and changeable even in summer, and the wind can funnel through fjords with surprising force.

**Midnight sun.** North of the Arctic Circle (66 degrees 33 minutes N), the sun does not set in midsummer. The extended daylight allows sailing at any hour and makes for extraordinarily beautiful passages.

## Scottish islands

Scotland's west coast and islands -- the Inner and Outer Hebrides, Orkney, and Shetland -- offer wild, remote cruising with dramatic scenery and rich maritime heritage.

**The Hebrides.** The Inner Hebrides (Mull, Skye, Islay, Jura) and Outer Hebrides (Lewis, Harris, the Uists, Barra) offer anchorages in white-sand bays backed by mountains and moorland. The tidal streams around the islands are strong -- the Gulf of Corryvreckan between Jura and Scarba produces one of the largest whirlpools in the world. Weather is the challenge: Atlantic fronts arrive with regularity, bringing rain, wind, and poor visibility.

**Orkney and Shetland.** These northern archipelagos offer remarkable history (Skara Brae, the Ring of Brodgar, Jarlshof) and extraordinary wildlife (puffins, seals, orcas). The passages from the Scottish mainland to Orkney (Pentland Firth, with tidal streams of 10+ knots) and from Orkney to Shetland (60 nm of open North Sea) are serious undertakings that demand careful tidal planning and weather windows.")
            .Build();

        //  6. PATAGONIA AND HIGH LATITUDES

        yield return G("famous-passages")
            .Slug("patagonia-high-latitudes")
            .Title("Patagonia and High-Latitude Sailing")
            .Subtitle("Williwaws, the Beagle Channel, Cape Horn approaches, glacier navigation, and anchoring in kelp")
            .Summary("Patagonia and Tierra del Fuego represent the extreme edge of cruising under sail. The Chilean channels, the Beagle Channel, and the approach to Cape Horn offer scenery of staggering beauty -- glaciers, volcanic peaks, pristine forests -- but demand seamanship equal to the environment. Williwaws, the violent katabatic squalls that pour off the glaciers, can strike with zero warning and reach hurricane force in seconds.")
            .Tier(CodexDifficultyTier.Mate)
            .Minutes(12)
            .Tags("geography", "famous-passages", "patagonia", "cape-horn", "high-latitude", "williwaws", "glaciers")
            .Prereqs("high-latitude-sailing")
            .Related("great-capes-sailing", "trade-wind-circuit", "northern-europe-sailing")
            .Citation("Patagonia and Tierra del Fuego Nautical Guide", "Mariolina Rolfo & Giorgio Ardrizzi", 2019)
            .Citation("Chile -- the Carretera Austral: A Guide to Sailing the Chilean Channels", "Royal Cruising Club Pilotage Foundation", 2017)
            .Citation("Two Against Cape Horn", "Hal Roth", 1978)
            .Citation("Chilean Navy Derrotero (Sailing Directions)", "Servicio Hidrografico y Oceanografico de la Armada de Chile (SHOA)", 2020)
            .Body(
@"## The Chilean channels

The Chilean channels (canales) form a thousand-mile labyrinth of fjords, islands, and passages between Puerto Montt (41S) and Cape Horn (56S). The channels are the flooded remnants of glacial valleys, protected from the open Pacific by an outer chain of islands. For the cruising sailor, they offer the most dramatic coastline in the world -- but at a price measured in williwaws, rain, and isolation.

**The geography.** The channels run roughly north-south through a landscape of temperate rainforest, active volcanoes, and retreating glaciers. The Gulf of Penas (about 47S) marks the transition from relatively sheltered northern channels to the more exposed and wild southern channels. South of the Gulf of Penas, the weather deteriorates markedly, the population drops to near zero, and the landscape becomes increasingly glaciated.

**Weather.** The prevailing winds are westerly, driven by the endless parade of Southern Ocean depressions that cross southern Chile. Rainfall is extreme: 4,000-6,000 mm per year in the channels (compared to London's 600 mm). The rain is not occasional -- it is nearly continuous, and any day without rain is a gift. Temperatures range from 5-15C in the austral summer (December-March), with snow possible at any time south of 50S.

## Williwaws

The williwaw is the signature hazard of Patagonian sailing. It is a violent katabatic wind -- cold air pouring off a glacier or mountain top, accelerating as it descends through steep valleys, and hitting the water surface at speeds that can exceed 100 knots in extreme cases. More typically, a williwaw arrives as a blast of 50-70 knots, lasting 30 seconds to 5 minutes, followed by a brief calm before the next blast.

**Characteristics:**
- Arrives with almost no warning -- a dark patch on the water, a sudden line of spray, then the blast
- Direction is determined by the local topography, not the synoptic wind
- Can strike from any direction, including directly opposite to the prevailing wind
- Most violent near glaciers and steep mountain walls
- Frequency increases with barometric pressure drops and frontal passages

**Anchoring for williwaws.** The standard Patagonian anchoring technique uses multiple lines ashore in addition to the anchor. The crew runs warps (heavy lines) to trees, rocks, or bollards on shore, creating a web of restraints that keeps the boat in position regardless of wind direction. In a severe williwaw, even a well-anchored boat can be laid on her beam ends by the force of the gusts. The anchor alone is rarely sufficient -- the wind shifts too rapidly and the blasts are too violent for a single-point mooring.

**Kelp as a friend.** Patagonian kelp (Macrocystis pyrifera) forms dense beds around many anchorages. Experienced Patagonian sailors anchor in or near kelp beds because the kelp dampens the chop and indicates where the bottom is shallow enough for good anchoring. Threading an anchor chain through kelp requires patience, but the protection is real.

## The Beagle Channel

The Beagle Channel is a 150-mile-long natural waterway separating Tierra del Fuego from the islands south of it. Named after HMS Beagle (Darwin's ship), the channel runs east-west from the Atlantic to the Pacific, passing through some of the most beautiful scenery in southern South America.

**Ushuaia.** The Argentine city of Ushuaia, on the north shore of the Beagle Channel, is the southernmost city in the world and the traditional staging point for Cape Horn and Antarctic expeditions. The harbor offers fuel, provisions, and repairs, though marine supplies are limited and expensive. Customs formalities for yachts entering Argentina can be Byzantine.

**The western Beagle Channel.** West of Ushuaia, the channel enters Chilean waters and becomes increasingly wild. The anchorages are remote, the glaciers descend to the waterline, and the williwaws intensify as the mountains steepen. Caleta Olla, Seno Pia, and the Darwin Range offer glacier-front anchorages of extraordinary beauty -- but the holding is often poor (glacial silt over rock) and the katabatics can be ferocious.

## Cape Horn approaches

Cape Horn itself is a near-vertical cliff at the southern tip of Isla Hornos, at 55 degrees 59 minutes south. The island is part of the Cape Horn Biosphere Reserve, and the Chilean Navy maintains a small station and the albatross memorial on the clifftop.

**The approach.** Most cruising yachts approach Cape Horn from the Beagle Channel via the Murray Channel and Nassau Bay. The passage from the eastern Beagle Channel to Cape Horn is about 80 nm and requires crossing open water exposed to the full fetch of the Drake Passage. The approach should only be attempted in a weather window -- a period of 24-48 hours when the forecast shows moderate winds (under 25 knots) and manageable swell.

**Rounding.** A Cape Horn rounding for a cruising yacht typically involves sailing south past the Horn, close enough to see the lighthouse and memorial (1-3 nm off), then turning east or west depending on the route. The Chilean Navy may allow a landing on Isla Hornos in settled weather, but the window for landing a dinghy on the rocky beach is narrow. The sensation of passing the Horn under sail -- knowing that every famous sailor in history has seen the same cliff face -- is among the most powerful in all of sailing.

## Glacier safety

The glaciers of southern Chile are retreating rapidly, calving ice into the channels and fjords. Approaching a glacier face by boat requires caution:

**Calving.** Pieces of glacier face can break off without warning, producing waves 1-3 meters high that radiate outward from the face. A cruising yacht anchored or motoring within 500 meters of a calving glacier can be capsized by the resulting wave.

**Icebergs and bergy bits.** Small icebergs (bergy bits) and growlers drift away from glacier faces and populate the approaches. They are hard to see in rain or poor light, and a collision with even a small piece of glacier ice can hole a fiberglass or aluminum hull.

**The safe distance.** Most Chilean Navy guidelines recommend keeping at least 500 meters from an active glacier face. Experienced Patagonian sailors use a longer margin -- 800 meters to 1 km -- and approach only in calm conditions with good visibility.

## The sailing season

The Patagonian season runs from December through March -- austral summer. January and February are the warmest months, with the longest daylight (16-18 hours at 55S). Outside this window, the weather is too severe, the days too short, and the ice too extensive for most cruising yachts. Some expedition yachts extend into November and April, but they accept significantly worse conditions.

**Chilean Navy reporting.** All yachts transiting the Chilean channels must file a zarpe (departure clearance) with the Chilean Navy at each major port and report their position regularly by radio. This system exists because rescue in the channels is extremely difficult -- the nearest Coast Guard vessel may be days away -- and the Navy needs to know where boats are when things go wrong.")
            .Build();

        //  7. SOUTHEAST ASIA SAILING

        yield return G("cruising-grounds")
            .Slug("southeast-asia-cruising")
            .Title("Southeast Asia Sailing")
            .Subtitle("Monsoon timing, piracy awareness, coral navigation, and the bureaucratic labyrinth")
            .Summary("Southeast Asia offers extraordinary cruising -- limestone karst towers, world-class diving, tropical warmth, low costs, and ancient cultures accessible only by boat. The monsoon cycle governs timing, piracy remains a concern in certain waters, coral navigation demands constant vigilance, and customs procedures can be spectacularly complex. This guide covers the practical realities of sailing from Thailand through Malaysia, Indonesia, and the Philippines.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Tags("geography", "cruising-grounds", "southeast-asia", "monsoon", "piracy", "coral", "indonesia", "thailand")
            .Prereqs("indian-ocean-cruising")
            .Related("pacific-islands-cruising", "trade-wind-circuit", "deep-mediterranean-sailing")
            .Citation("Southeast Asia Cruising Guide", "Stephen Davies & Elaine Morgan", 2011)
            .Citation("Cruising Guide to Southeast Asia, Vol. I: South China Sea", "Stephen Davies & Elaine Morgan", 2008)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Noonsite.com Country Guides: Southeast Asia", "World Cruising Club / Cornell Sailing", 2023, "https://www.noonsite.com")
            .Body(
@"## The monsoon engine

Southeast Asia's sailing seasons are dictated by two opposing monsoons:

**Northeast monsoon (November-March).** Dry, settled weather with moderate winds from the northeast. This is the prime sailing season for the Andaman Sea (Thailand's west coast, Langkawi, the Similan and Surin Islands) and the west coast of Peninsular Malaysia. Conditions are ideal: 10-20 knots, clear skies, calm seas.

**Southwest monsoon (May-September).** Wet, unsettled weather with strong winds from the southwest. The Andaman Sea becomes rough and many anchorages are exposed. This is the season for the east coast of Peninsular Malaysia, the Gulf of Thailand, and the Philippines.

**Transition periods (April, October).** These months are unsettled, with thunderstorms, variable winds, and occasional tropical depressions. Most cruisers use the transitions to reposition between the two monsoon cruising grounds.

**The monsoon and the Indian Ocean.** Westbound cruisers heading from Southeast Asia toward Sri Lanka and the Red Sea must depart in January-February to ride the northeast monsoon across the Bay of Bengal. Those arriving from the Indian Ocean typically reach Southeast Asia in November, at the start of the northeast monsoon season.

## Thailand

Thailand's Andaman coast is the most popular cruising ground in Southeast Asia. The limestone karst towers of Phang Nga Bay (the James Bond Island landscape), the Similan and Surin Islands (world-class diving), and the island anchorages of Langkawi and the Butang group offer cruising that combines natural beauty with excellent infrastructure.

**Phuket.** The de facto sailing capital of Southeast Asia. Multiple marinas, boatyards, chandleries, and marine service providers. Phuket is the best place in the region for provisioning, repairs, and cyclone-season haul-out.

**Costs.** Thailand is affordable by global cruising standards. Marina berths, haul-out, and marine labor are a fraction of Mediterranean or Caribbean prices. Fresh food from local markets is excellent and inexpensive.

**Regulations.** Thai customs and immigration procedures have been streamlined in recent years, but regulations change frequently. Boats must clear in at a designated port of entry (Phuket, Langkawi border, Krabi). Visas are typically 30-60 days; extensions are available but require visits to immigration offices.

## Malaysia

Peninsular Malaysia offers two coasts with different characters:

**West coast (Langkawi, Penang, Pangkor).** Langkawi is a duty-free island with excellent marina facilities (Royal Langkawi Yacht Club, Telaga Harbour) and easy access to Thailand. The cruising season aligns with the northeast monsoon (November-March).

**East coast (Tioman, Perhentian, Redang).** Beautiful islands with clear water and coral reefs, accessible during the southwest monsoon (May-September) when the west coast is less hospitable.

**Malaysian Borneo (Sabah, Sarawak).** Remote and rewarding, but with serious security concerns in the eastern Sabah area near the Sulu Sea due to cross-border piracy from the southern Philippines.

## Indonesia

Indonesia is the largest archipelago nation on Earth -- over 17,000 islands spanning 5,000 km from Aceh to Papua. For cruising sailors, it offers unmatched diversity: volcanic landscapes, traditional cultures, world-class diving, and remote anchorages that see a handful of yachts per year.

**The CAIT (Clearance Approval for Indonesian Territory).** Until recently, cruising Indonesia required a CAIT -- a complex permit specifying every port the yacht would visit, applied for months in advance. Requirements have changed repeatedly; as of the latest available information, the system uses an electronic notification through the INAPORTNET system. Regulations change frequently, and current information from Noonsite or the Indonesian Cruising Rally is essential.

**Raja Ampat.** The northwestern tip of Papua (formerly Irian Jaya) is arguably the world's finest cruising-and-diving destination: thousands of karst islands surrounded by coral reefs of extraordinary biodiversity. Access is remote, provisioning is minimal, and the diving is incomparable.

**The Komodo route.** Bali → Lombok → Sumbawa → Komodo → Flores is a popular east-west route through the Lesser Sunda Islands. The currents between islands can exceed 6 knots, and timing passages through the straits is critical. Komodo dragons are the main attraction, but the diving at Komodo is world-class.

## Piracy awareness

Piracy in Southeast Asian waters is a real but manageable risk. The threat level varies dramatically by area:

**High risk.** The Sulu Sea (between the Philippines and Malaysian Borneo), the waters off eastern Sabah, and parts of the southern Philippines have experienced armed attacks on yachts. The threat is from armed groups with political and criminal motivations. Cruisers are strongly advised to avoid these areas entirely or transit with organized rallies that have military escorts.

**Moderate risk.** The Malacca Strait, historically one of the world's most pirated waterways, has seen a significant reduction in attacks due to coordinated naval patrols by Malaysia, Singapore, and Indonesia. However, petty theft from boats at anchor remains common in some areas.

**Low risk.** Thailand, the west coast of Peninsular Malaysia, and most of Indonesia's popular cruising routes are generally safe, with normal precautions (lock the boat, secure the dinghy, avoid displaying wealth).

**Information sources.** The ICC International Maritime Bureau Piracy Reporting Centre publishes weekly reports. Noonsite maintains country-by-country security advisories. The Southeast Asia cruising community shares real-time intelligence on VHF nets and social media groups.

## Coral navigation

Southeast Asian waters are peppered with coral reefs, many of which are uncharted or incorrectly charted. The same principles apply as in the Pacific:

- Navigate by eye with the sun behind you, from an elevated position
- Never trust the chartplotter in coral waters -- charts may be based on 19th-century surveys
- Keep a dedicated lookout on the bow
- Use polarized sunglasses
- Reduce speed to allow reaction time
- Carry comprehensive coral-impact repair materials (underwater epoxy, fiberglass tape)

## The check-in complexity

Southeast Asian customs procedures range from straightforward (Thailand, Malaysia) to extraordinarily complex (Indonesia, Philippines). Each country has its own requirements for crew visas, vessel permits, cruising permits, and port-by-port clearance. Some general principles:

**Agent or no agent?** In Indonesia and the Philippines, many cruisers use a local agent to handle the paperwork. The cost is typically $100-300 per port and saves hours of navigating bureaucratic offices. In Thailand and Malaysia, the process is straightforward enough to handle independently.

**Document preparation.** Carry multiple copies of: vessel registration, insurance certificate, crew passports (with 6+ months validity), crew list, previous port clearance, vessel specifications (LOA, beam, draft, tonnage). Some ports also require proof of financial solvency and an onward itinerary.

**Cruising permits.** Indonesia and the Philippines require advance cruising permits that specify the yacht's intended route. Deviating from the approved route can result in fines or vessel detention. Plan the route carefully and apply well in advance.")
            .Build();

        //  8. GREAT CAPES SAILING

        yield return G("famous-passages")
            .Slug("great-capes-sailing")
            .Title("The Great Capes")
            .Subtitle("Cape of Good Hope, Cape Horn, Cape Leeuwin -- the history, the weather, and the modern rounding")
            .Summary("The three great capes -- Good Hope, Horn, and Leeuwin -- guard the southern approaches to the Atlantic, Pacific, and Indian Oceans. Each is defined by the collision of ocean currents, Southern Ocean swell, and the unobstructed fetch of the Roaring Forties and Furious Fifties. Rounding them under sail is the supreme test of offshore seamanship. The history of cape passages is the history of ocean sailing itself, from the Age of Sail to the Vendee Globe.")
            .Tier(CodexDifficultyTier.Master)
            .Minutes(14)
            .Tags("geography", "famous-passages", "great-capes", "southern-ocean", "heavy-weather", "circumnavigation")
            .Prereqs("cape-horn-rounding", "high-latitude-sailing")
            .Related("trade-wind-circuit", "patagonia-high-latitudes", "coconut-milk-run")
            .Citation("Heavy Weather Sailing", "Adlard Coles (Peter Bruce, ed.)", 2020)
            .Citation("A World of My Own", "Robin Knox-Johnston", 1969)
            .Citation("Cape Horn to Starboard", "John Kretschmer", 2009)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## The Southern Ocean context

The three great capes share a common geography: they are the southern tips of the three major southern-hemisphere continents, jutting into the Southern Ocean -- the only ocean that circles the globe without interruption by land. The westerly winds at these latitudes (the Roaring Forties between 40S and 50S, the Furious Fifties between 50S and 60S) blow with extraordinary persistence because there is nothing to slow them down. The Antarctic Circumpolar Current, the world's most powerful ocean current, drives eastward beneath these winds, generating the longest and most powerful swells on Earth.

At each cape, the deep-ocean swell encounters shallow continental shelves, opposing currents, or land masses that steepen and compress the seas. This is why the capes are dangerous: they are the points where the Southern Ocean's energy concentrates.

## Cape of Good Hope

### Geography

The Cape of Good Hope is not the southernmost point of Africa -- that is Cape Agulhas, 150 km to the southeast. But the Cape of Good Hope is the dramatic headland that Portuguese navigators named Cabo das Tormentas (Cape of Storms) in the 15th century, and it remains the psychological landmark of any passage between the Atlantic and Indian Oceans.

### The Agulhas Current

The defining hazard of the Cape of Good Hope is the Agulhas Current -- a warm, fast-flowing current that sweeps southwestward along the east coast of Africa at 3-5 knots. When this southwest-flowing current meets opposing westerly swells from the Southern Ocean and interacts with the cold northward-flowing Benguela Current, the result is some of the most dangerous seas on Earth.

**Abnormal waves.** The Agulhas Current is notorious for producing rogue or freak waves -- single waves of exceptional height (20+ meters) that rise without warning when the swell opposes the current. These waves have sunk or damaged multiple large vessels, including bulk carriers and tankers. For sailing yachts, the rule is absolute: never sail into the Agulhas Current when a strong southwest swell is running.

### Routing

**Eastbound (Atlantic to Indian Ocean).** The classic eastbound rounding stays close to the coast, using the counter-current inside the 200-meter depth contour to avoid the full force of the Agulhas. Timing is critical: wait for a period of northeast winds (which calm the current interface) and cross the Agulhas south of Cape Agulhas before the next cold front arrives.

**Westbound (Indian Ocean to Atlantic).** Westbound passages ride the Agulhas Current, making 3-5 knots of free speed. The risk is a cold front approaching from the west: the southwest wind against the current produces breaking seas within hours.

### History

Bartholomeu Dias rounded the Cape in 1488. Vasco da Gama followed in 1497 on his way to India, establishing the sea route that would dominate European trade with Asia for three centuries. The clipper ships of the 19th century made the Cape passage routine -- but never safe. The graveyard of ships around the Cape coast testifies to the price of miscalculation.

## Cape Horn

### Geography

Cape Horn stands at 55 degrees 59 minutes south, the southernmost headland of the Tierra del Fuego archipelago. It is a near-vertical cliff of dark rock on Isla Hornos, battered continuously by wind and sea. The Drake Passage -- 500 nm of open water between the Horn and the South Shetland Islands -- is the gap through which the entire Southern Ocean must squeeze between South America and Antarctica.

### Why it is the worst

Three forces converge at the Horn:

1. **The westerlies.** Sustained winds of 30-50 knots are routine; 60+ knots is common in storm conditions. The wind blows with a persistence unmatched anywhere else on Earth because the latitude band between 50S and 60S has no land to slow it.

2. **The Antarctic Circumpolar Current.** The current drives eastward at 0.5-1.5 knots, building enormous seas. The sea state in the Drake Passage is the cumulative product of winds and currents acting over a fetch that stretches around the entire planet.

3. **The continental shelf.** The shallow water around Tierra del Fuego and the Horn forces the deep-ocean swell upward, steepening the waves. Combined with tidal currents in the Le Maire Strait and the channels of Tierra del Fuego, this produces short, steep, breaking seas that are the Horn's trademark.

### The clipper era

From the 1840s through the 1920s, thousands of square-rigged ships rounded Cape Horn carrying grain, coal, guano, nitrate, and wool. The westbound rounding (against the prevailing wind and current) was the harder passage, sometimes taking 30-60 days of continuous beating in freezing conditions. The crews endured frostbite, broken bones, and drowning as routine occupational hazards. The casualty rate was staggering: Lloyd's of London recorded an average of 53 vessels lost per year at the Horn during the peak decades.

### Modern rounding

Today, Cape Horn is rounded by solo ocean racers (Vendee Globe, Golden Globe Race), circumnavigating cruisers, and a small number of expedition yachts. The standard advice for cruising yachts: round from west to east (with the wind), wait for a weather window (a ridge of high pressure between two Southern Ocean depressions), and maintain a margin of at least 30-40 nm south of the offshore islands to avoid the worst of the tidal effects.

The Chilean lighthouse keepers on Isla Hornos keep a log of all vessels that pass. The tradition of the gold earring (left ear for the westbound rounding, right for eastbound) and the right to dine with one foot on the table persists among sailors who have earned them.

## Cape Leeuwin

### Geography

Cape Leeuwin is the southwestern tip of Australia, at 34 degrees 22 minutes south. It marks the boundary between the Indian Ocean and the Southern Ocean. Less famous than the other two capes, Leeuwin is no less formidable: it stands at the entrance to the Roaring Forties, where the full fetch of the Indian Ocean meets the Australian continental shelf.

### The Roaring Forties entrance

For eastbound circumnavigators, Cape Leeuwin is the gateway from the Indian Ocean into the Southern Ocean proper. The passage from South Africa to Australia (roughly 5,000 nm) crosses the southern Indian Ocean in the Roaring Forties, and Cape Leeuwin is where the seas build to their Southern Ocean intensity. The Leeuwin Current (a warm, south-flowing current along the western Australian coast) creates an interface zone where warm and cold water meet, producing fog, squalls, and unpredictable wind shifts.

### History

Dutch navigators discovered Cape Leeuwin in 1622 -- the name comes from the Dutch ship Leeuwin (Lioness). For the Dutch East India Company, the cape was a navigational landmark on the Brouwer Route, which used the Roaring Forties to speed the passage from the Cape of Good Hope to Java. Ships sailing east in the Roaring Forties had to judge their longitude carefully (before chronometers, this was guesswork) to turn north at the right moment. Those who overshot wrecked on the Australian coast; several Dutch wrecks have been found along the Western Australian shore.

## The three capes rounding

A 'three capes rounding' -- passing south of all three capes under sail -- is the essential qualification of a true circumnavigation. The rules were originally codified by the International Sailing Federation (now World Sailing) for the purpose of record-keeping.

**Record history:**

| Record | Sailor(s) | Year | Time |
|--------|-----------|------|------|
| First solo circumnavigation (via three capes) | Sir Robin Knox-Johnston (Suhaili) | 1968-69 | 312 days |
| First solo non-stop circumnavigation by a woman | Kay Cottee | 1988 | 189 days |
| Current solo non-stop record | Francois Gabart (MACIF) | 2017 | 42 days 16 hours |
| Current crewed record | Thomas Coville (Sodebo Ultim 3) | 2026 | 40 days 10 hours |

## Modern routing strategies

Modern weather routing has transformed cape passages from endurance tests into exercises in meteorological analysis. The tools:

**GRIB files.** Gridded weather data downloaded via satellite or SSB radio, showing wind speed, direction, wave height, and pressure. Modern racing and cruising yachts receive GRIB updates every 6-12 hours.

**Routing software.** Programs like Expedition, Adrena, and PredictWind compute optimal routes through weather systems, balancing boat speed (from a polar diagram) against forecast wind and sea conditions.

**The strategy.** At all three capes, the routing strategy is the same: identify the gaps between Southern Ocean depressions (which move from west to east every 4-7 days) and plan the rounding to coincide with a ridge of high pressure. The window is typically 24-48 hours -- long enough to round the cape before the next depression arrives.

**The stakes.** For solo ocean racers in the Vendee Globe, routing around the three capes is a continuous 20,000 nm chess game against the weather. The boats reach speeds of 25-35 knots in the Southern Ocean, and a routing error that puts them on the wrong side of a depression can mean 48 hours of survival conditions in 50-knot winds and 12-meter seas.

## What the capes teach

Every sailor who has rounded a great cape reports the same lessons: the ocean is more powerful than any vessel; preparation is the margin between survival and catastrophe; and the experience of sailing in the Southern Ocean -- the endless grey seas, the albatrosses, the isolation, the raw power of wind and water -- changes your understanding of what sailing is. The great capes are not waypoints. They are examinations.")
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
                .Pillar("geography");
            if (pron is not null) b.Pronunciation(pron);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // ═══════════════════════════════════════════════════════════════
        //  1. TRADE WIND CIRCUIT
        // ═══════════════════════════════════════════════════════════════

        yield return Term("azores-high", "Azores High", "A semi-permanent subtropical high-pressure cell in the North Atlantic that drives the trade wind circulation and the Atlantic circuit routing.",
            linkedEntry: "trade-wind-circuit");
        yield return Term("arc-rally", "ARC", "Atlantic Rally for Cruisers -- an annual November crossing from Las Palmas to St. Lucia organized by the World Cruising Club, carrying 200-300 boats.",
            linkedEntry: "trade-wind-circuit", aliases: new[] { "Atlantic Rally for Cruisers" });
        yield return Term("weather-window", "Weather window", "A period of favorable weather between storm systems, used for timing ocean passages and cape roundings.",
            linkedEntry: "trade-wind-circuit");
        yield return Term("departure-window", "Departure window", "The optimal period for beginning a specific ocean passage, determined by seasonal wind patterns, cyclone risks, and destination requirements.",
            linkedEntry: "trade-wind-circuit");

        // ═══════════════════════════════════════════════════════════════
        //  2. MEDITERRANEAN SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return Term("etesian-wind", "Etesian wind", "The classical Greek name for the Meltemi -- the persistent summer northerly in the Aegean driven by pressure gradients between the Balkans and Turkey.",
            pron: "eh-TEE-zhun", linkedEntry: "deep-mediterranean-sailing", aliases: new[] { "meltemi" });
        yield return Term("schengen-zone", "Schengen Zone", "The 27-country European area with no internal border controls; non-EU citizens are limited to 90 days in any 180-day period, shaping cruising itineraries.",
            linkedEntry: "deep-mediterranean-sailing");
        yield return Term("sirocco-wind", "Sirocco", "A warm, humid southerly wind originating over the Sahara, bringing haze, rain, and poor visibility to the central and eastern Mediterranean.",
            pron: "sih-ROK-oh", rarity: GlossaryRarity.Uncommon, linkedEntry: "deep-mediterranean-sailing", aliases: new[] { "scirocco", "jugo" });
        yield return Term("venturi-channel", "Venturi acceleration", "The increase in wind speed as airflow is funneled through a narrow gap between islands or between mountains, common in the Cyclades and other island chains.",
            linkedEntry: "deep-mediterranean-sailing");

        // ═══════════════════════════════════════════════════════════════
        //  3. CARIBBEAN CRUISING
        // ═══════════════════════════════════════════════════════════════

        yield return Term("named-storm-endorsement", "Named-storm endorsement", "An insurance policy rider that extends hull coverage to include damage from named tropical storms during hurricane season, often at significant additional premium.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "caribbean-deep-cruising");
        yield return Term("eseaclear", "eSeaClear", "An electronic customs pre-clearance system used by several Eastern Caribbean nations to streamline yacht check-in procedures.",
            pron: "ee-SEE-clear", linkedEntry: "caribbean-deep-cruising");
        yield return Term("pays-mooring", "PAYS", "Portsmouth Association of Yacht Services -- a community organization in Dominica that provides mooring buoys and guide services to visiting yachts.",
            linkedEntry: "caribbean-deep-cruising");
        yield return Term("bullet-gust", "Bullet", "A sudden, intense gust of wind wrapping around the edge of a high island's wind shadow, common in the Caribbean and Greek islands.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "caribbean-deep-cruising");

        // ═══════════════════════════════════════════════════════════════
        //  4. PACIFIC ISLANDS CRUISING
        // ═══════════════════════════════════════════════════════════════

        yield return Term("bommie", "Bommie", "A coral head or pinnacle rising from the lagoon floor, often to within a meter of the surface, invisible except by eyeball navigation from an elevated position.",
            linkedEntry: "pacific-islands-cruising", aliases: new[] { "coral head", "bombora" });
        yield return Term("pass-transit", "Pass", "A navigable channel through a coral reef connecting the open ocean to an atoll lagoon; must be transited at or near slack water due to strong tidal currents.",
            linkedEntry: "pacific-islands-cruising");
        yield return Term("sevusevu", "Sevusevu", "A traditional Fijian kava-root presentation ceremony performed by visiting yachts to the chief of a village as a sign of respect and a request for permission to anchor.",
            pron: "seh-voo-SEH-voo", rarity: GlossaryRarity.Uncommon, linkedEntry: "pacific-islands-cruising");
        yield return Term("cyclone-hole", "Cyclone hole", "A deeply protected harbor or mangrove-lined inlet where boats shelter during the South Pacific cyclone season (November-April).",
            linkedEntry: "pacific-islands-cruising");

        // ═══════════════════════════════════════════════════════════════
        //  5. NORTHERN EUROPE SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return Term("tidal-atlas", "Tidal atlas", "A set of charts showing the direction and rate of tidal streams for each hour of the tidal cycle, essential for passage planning in strongly tidal waters like the English Channel.",
            linkedEntry: "northern-europe-sailing");
        yield return Term("tss", "TSS", "Traffic Separation Scheme -- a designated shipping lane system that separates opposing flows of traffic in busy waterways like the Dover Strait.",
            linkedEntry: "northern-europe-sailing", aliases: new[] { "Traffic Separation Scheme" });
        yield return Term("allemansratten", "Allemansratten", "The Swedish 'right of public access,' allowing anyone to anchor near and go ashore on uninhabited islands, a foundation of Scandinavian cruising culture.",
            pron: "AHL-eh-mans-RET-en", rarity: GlossaryRarity.Uncommon, linkedEntry: "northern-europe-sailing");
        yield return Term("corryvreckan", "Gulf of Corryvreckan", "A narrow strait between the Scottish islands of Jura and Scarba, producing one of the world's largest whirlpools and tidal currents exceeding 8 knots.",
            rarity: GlossaryRarity.Rare, linkedEntry: "northern-europe-sailing");

        // ═══════════════════════════════════════════════════════════════
        //  6. PATAGONIA AND HIGH LATITUDES
        // ═══════════════════════════════════════════════════════════════

        yield return Term("williwaw-deep", "Williwaw", "A sudden, violent katabatic wind descending from glaciers and mountain valleys in Patagonia, capable of exceeding 100 knots with virtually no warning.",
            linkedEntry: "patagonia-high-latitudes");
        yield return Term("zarpe", "Zarpe", "A Chilean Navy departure clearance document required for all vessels transiting the Chilean channels, specifying the vessel's next port and route.",
            pron: "TSAR-peh", rarity: GlossaryRarity.Uncommon, linkedEntry: "patagonia-high-latitudes");
        yield return Term("macrocystis-kelp", "Macrocystis", "Giant kelp (Macrocystis pyrifera) forming dense beds in Patagonian waters; used by cruisers as an anchoring aid because the kelp dampens chop and indicates shallow bottom.",
            pron: "macro-SIS-tis", rarity: GlossaryRarity.Uncommon, linkedEntry: "patagonia-high-latitudes");
        yield return Term("caleta", "Caleta", "A small, sheltered cove or inlet in the Chilean channels, used as an anchorage; many Patagonian anchorages are named Caleta followed by a descriptor.",
            pron: "kah-LEH-tah", linkedEntry: "patagonia-high-latitudes");

        // ═══════════════════════════════════════════════════════════════
        //  7. SOUTHEAST ASIA SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return Term("northeast-monsoon", "Northeast monsoon", "The dry-season wind pattern in Southeast Asia (November-March), blowing from the northeast and providing favorable conditions for Andaman Sea cruising.",
            linkedEntry: "southeast-asia-cruising");
        yield return Term("southwest-monsoon-sea", "Southwest monsoon", "The wet-season wind pattern in Southeast Asia (May-September), bringing rain and rough seas to the Andaman coast while opening the east coast and Gulf of Thailand.",
            linkedEntry: "southeast-asia-cruising");
        yield return Term("cait-permit", "CAIT", "Clearance Approval for Indonesian Territory -- a cruising permit required for foreign yachts sailing in Indonesian waters, specifying approved ports and routes.",
            rarity: GlossaryRarity.Uncommon, linkedEntry: "southeast-asia-cruising");
        yield return Term("raja-ampat", "Raja Ampat", "An archipelago of over 1,500 islands at the northwestern tip of Papua, Indonesia, renowned for the highest marine biodiversity on Earth and extraordinary cruising.",
            linkedEntry: "southeast-asia-cruising");

        // ═══════════════════════════════════════════════════════════════
        //  8. GREAT CAPES SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return Term("agulhas-current", "Agulhas Current", "A warm, powerful western boundary current flowing south along the east coast of South Africa at 3-5 knots; when it meets opposing swell, it produces rogue waves.",
            pron: "ah-GOOL-hahs", linkedEntry: "great-capes-sailing");
        yield return Term("cape-leeuwin", "Cape Leeuwin", "The southwestern tip of Australia at 34S, marking the boundary between the Indian Ocean and the Southern Ocean; the third of the great capes.",
            pron: "LAY-win", linkedEntry: "great-capes-sailing");
        yield return Term("brouwer-route", "Brouwer Route", "The 17th-century Dutch East India Company sailing route that used the Roaring Forties to speed the passage from the Cape of Good Hope to Java via Cape Leeuwin.",
            rarity: GlossaryRarity.Rare, linkedEntry: "great-capes-sailing");
        yield return Term("vendee-globe", "Vendee Globe", "A solo, non-stop, around-the-world yacht race via the three great capes, held every four years from Les Sables-d'Olonne, France; considered the 'Everest of sailing.'",
            pron: "von-DAY globe", linkedEntry: "great-capes-sailing", aliases: new[] { "Vendee" });
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // ═══════════════════════════════════════════════════════════════
        //  1. TRADE WIND CIRCUIT
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "trade-wind-circuit-quiz",
            Title = "Trade Wind Circuit -- Mastery Check",
            TargetEntrySlug = "trade-wind-circuit",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "In the classic Atlantic circuit, what is the typical distance of the trade wind passage from the Canary Islands to the Caribbean?",
                    Choices = new() { "1,200 nm", "2,700 nm", "4,500 nm", "800 nm" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The trade wind passage from the Canaries to the Caribbean is roughly 2,700 nm. From the Cape Verdes, the distance is shorter at about 2,100 nm."
                },
                new() {
                    Prompt = "What is the primary reason the trade wind circuits follow a loop rather than a direct out-and-back route?",
                    Choices = new() { "To visit more countries for tourism", "To follow the atmospheric circulation and sail with the wind", "To avoid shipping lanes", "International law requires it" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The circuits follow the atmospheric circulation: trade winds push you west in the tropics, and westerlies push you east in higher latitudes. Fighting the wind across an ocean is slow and dangerous."
                },
                new() {
                    Prompt = "When do most boats depart the Caribbean northward for Bermuda to avoid hurricane season?",
                    Choices = new() { "January", "March", "May or early June", "August" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Most boats depart for Bermuda in May or early June, before the Atlantic hurricane season intensifies. The official season runs June 1 through November 30."
                },
                new() {
                    Prompt = "Which ocean circuit is typically the longest in total distance for a circumnavigation?",
                    Choices = new() { "Atlantic (10,000-12,000 nm)", "Pacific (12,000-15,000 nm)", "Indian Ocean (8,000-10,000 nm)", "They are all approximately equal" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Pacific circuit is the longest at 12,000-15,000 nm, reflecting the sheer scale of the Pacific Ocean -- the largest body of water on Earth."
                },
                new() {
                    Prompt = "What does Cornell's World Cruising Routes identify as the most common mistake of novice ocean cruisers?",
                    Choices = new() { "Carrying too many spare parts", "Leaving too late and arriving in a cyclone zone during the danger season", "Using too large a vessel", "Not learning celestial navigation" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The single most common mistake is leaving too late and arriving in a cyclone/hurricane zone during the danger season. Every leg of every circuit has a departure window, and missing it can be dangerous."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  2. MEDITERRANEAN SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "deep-mediterranean-sailing-quiz",
            Title = "Mediterranean Sailing: Winds, Seasons, and Seamanship -- Mastery Check",
            TargetEntrySlug = "deep-mediterranean-sailing",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The Meltemi wind in the Aegean blows from which direction?",
                    Choices = new() { "South or southeast", "East or northeast", "North or north-northwest", "West or southwest" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Meltemi blows from the north or north-northwest, driven by a pressure gradient between a high over the Balkans and a thermal low over Turkey. It peaks in July-August."
                },
                new() {
                    Prompt = "The Bora wind in the Adriatic is classified as what type of wind?",
                    Choices = new() { "Trade wind", "Thermal sea breeze", "Katabatic wind", "Monsoon" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Bora is a cold katabatic northeast wind that pours down from the Dinaric Alps onto the Adriatic coast. It can reach hurricane force in winter and arrives with little warning."
                },
                new() {
                    Prompt = "In Med mooring, what is the recommended maximum approach speed for the final approach?",
                    Choices = new() { "3 knots", "1 knot", "5 knots", "Half a knot" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The recommended maximum final approach speed for Med mooring is 1 knot. Approaching faster makes it difficult to control the stern and risks damaging neighboring boats."
                },
                new() {
                    Prompt = "Non-EU citizens are limited to how many days in the Schengen Zone within a 180-day period?",
                    Choices = new() { "30 days", "60 days", "90 days", "180 days" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Schengen 90/180 rule limits non-EU citizens to 90 days in any 180-day period. Cruisers alternate between Schengen and non-Schengen countries (Turkey, Montenegro) to manage this."
                },
                new() {
                    Prompt = "Which Mediterranean wind originates over the Sahara Desert and brings haze and poor visibility?",
                    Choices = new() { "Meltemi", "Mistral", "Bora", "Sirocco" },
                    CorrectChoiceIndex = 3,
                    Explanation = "The Sirocco (Scirocco) originates over the Sahara and picks up moisture crossing the Mediterranean, bringing warm, humid air, haze, rain, and reduced visibility."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  3. CARIBBEAN CRUISING
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "caribbean-deep-cruising-quiz",
            Title = "Caribbean Cruising -- Mastery Check",
            TargetEntrySlug = "caribbean-deep-cruising",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Most marine insurance policies require yachts to be south of what latitude during hurricane season?",
                    Choices = new() { "15 degrees N", "12 degrees 40 minutes N", "10 degrees N", "18 degrees N" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The standard insurance line is 12 degrees 40 minutes north -- roughly the latitude of Grenada. Boats north of this line without a named-storm endorsement risk voided coverage."
                },
                new() {
                    Prompt = "Which Caribbean island chain is widely considered to offer the finest small-boat cruising in the region?",
                    Choices = new() { "The Greater Antilles", "The Virgin Islands", "The Grenadines", "The ABCs" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Grenadines (Bequia, Mustique, Tobago Cays, Mayreau, Union Island) are widely considered the finest small-boat cruising waters in the Caribbean -- short hops, reef-protected anchorages, and crystal-clear water."
                },
                new() {
                    Prompt = "What flag should a yacht fly on arrival at a foreign port before clearing customs?",
                    Choices = new() { "The national flag of the destination country", "The Q (quarantine) flag", "A red pennant", "The vessel's national ensign only" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Q flag (solid yellow) is flown on arrival to indicate the vessel has not yet cleared customs and immigration and is requesting pratique."
                },
                new() {
                    Prompt = "Peak Atlantic hurricane activity occurs during which months?",
                    Choices = new() { "June-July", "August-October", "November-December", "March-May" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Peak hurricane activity is August through October, with the most powerful Cape Verde-type hurricanes forming in September. The official season runs June 1 through November 30."
                },
                new() {
                    Prompt = "What causes the wind to accelerate through channels between high Caribbean islands?",
                    Choices = new() { "The Coriolis effect", "Cold fronts", "The venturi effect", "Thermohaline circulation" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The venturi effect accelerates wind as it funnels through the narrow channels between high islands. In the Caribbean, this can produce gusts of 25-30 knots even on moderate 15-knot days."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  4. PACIFIC ISLANDS CRUISING
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "pacific-islands-cruising-quiz",
            Title = "Pacific Islands Cruising -- Mastery Check",
            TargetEntrySlug = "pacific-islands-cruising",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Why should you never enter a Tuamotu atoll lagoon after 1400 local time?",
                    Choices = new() { "The pass current is always ebbing after 1400", "The sun is too low for coral piloting -- you cannot see coral heads", "Customs offices close at 1400", "Strong afternoon thermal winds make it dangerous" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Coral piloting requires the sun behind you and high enough to illuminate the bottom. After 1400, the sun angle is too low for reliable visual identification of coral heads."
                },
                new() {
                    Prompt = "What is the most dangerous condition at a Tuamotu atoll pass?",
                    Choices = new() { "Incoming flood current", "Slack water", "Outgoing ebb current meeting incoming ocean swell", "Wind against current inside the lagoon" },
                    CorrectChoiceIndex = 2,
                    Explanation = "An outgoing ebb current meeting incoming ocean swell at a pass entrance creates standing waves and breakers that can be lethal. The rule is absolute: never enter a pass against the ebb with swell running."
                },
                new() {
                    Prompt = "By what date must westbound Pacific cruisers typically reach New Zealand to avoid cyclone season?",
                    Choices = new() { "September 1", "Early November", "January 1", "March 15" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Most cruisers aim to reach New Zealand by early November, before the South Pacific cyclone season begins. 'You cannot be late for New Zealand' is a Pacific cruisers' mantra."
                },
                new() {
                    Prompt = "What is a 'sevusevu' in the context of Pacific cruising?",
                    Choices = new() { "A type of anchor used in coral", "A traditional Fijian kava presentation ceremony to request anchoring permission", "A cyclone warning system", "A fish commonly caught by cruisers" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The sevusevu is a traditional Fijian ceremony in which visiting yachts present kava root to the village chief as a sign of respect and a request for permission to anchor."
                },
                new() {
                    Prompt = "The approximate distance from the Galapagos to the Marquesas is:",
                    Choices = new() { "1,200 nm", "3,000 nm", "5,500 nm", "800 nm" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The passage from the Galapagos to the Marquesas is roughly 3,000 nm, typically taking 18-25 days. It is one of the longest open-ocean passages on the Coconut Milk Run."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  5. NORTHERN EUROPE SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "northern-europe-sailing-quiz",
            Title = "Northern Europe Sailing -- Mastery Check",
            TargetEntrySlug = "northern-europe-sailing",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the approximate maximum spring tidal range at St. Malo on the Brittany coast?",
                    Choices = new() { "3 meters", "6 meters", "Over 12 meters", "1 meter" },
                    CorrectChoiceIndex = 2,
                    Explanation = "St. Malo has spring tidal ranges exceeding 12 meters -- among the largest in the world. The difference between high and low water is equivalent to a four-story building."
                },
                new() {
                    Prompt = "What makes the Baltic Sea distinctive compared to other Northern European sailing waters?",
                    Choices = new() { "It has the strongest tides in Europe", "It is almost tideless, with levels driven by wind and barometric pressure", "It is ice-free year-round", "It is too deep for anchoring" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Baltic has negligible tidal range -- typically less than 30 cm. Water levels are driven by wind and barometric pressure rather than tidal forces, simplifying pilotage compared to the Channel."
                },
                new() {
                    Prompt = "How must yachts cross the Traffic Separation Scheme in the Dover Strait?",
                    Choices = new() { "Parallel to the traffic flow", "At right angles to the traffic lanes", "Only during daylight hours", "Only under power, never sail" },
                    CorrectChoiceIndex = 1,
                    Explanation = "COLREGS Rule 10 requires vessels crossing a TSS to do so at right angles to the general direction of traffic flow, minimizing time spent in the shipping lanes."
                },
                new() {
                    Prompt = "What is 'allemansratten' and why is it significant for cruisers in Sweden?",
                    Choices = new() { "A type of mooring technique", "The right of public access, allowing anchoring and going ashore on uninhabited islands", "A Swedish sailing qualification", "A navigation hazard in the archipelago" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Allemansratten (the right of public access) allows anyone to anchor near and go ashore on uninhabited islands in Sweden, making the archipelago one of Europe's finest cruising grounds."
                },
                new() {
                    Prompt = "The Gulf of Corryvreckan between Jura and Scarba in Scotland is known for:",
                    Choices = new() { "Calm, sheltered waters ideal for beginners", "One of the world's largest whirlpools and tidal currents exceeding 8 knots", "Being the deepest point in the North Sea", "Year-round tropical temperatures from the Gulf Stream" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Gulf of Corryvreckan produces one of the world's largest whirlpools and tidal currents exceeding 8 knots, making it a serious hazard requiring careful tidal planning."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  6. PATAGONIA AND HIGH LATITUDES
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "patagonia-high-latitudes-quiz",
            Title = "Patagonia and High-Latitude Sailing -- Mastery Check",
            TargetEntrySlug = "patagonia-high-latitudes",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is a williwaw?",
                    Choices = new() { "A type of Patagonian kelp", "A violent katabatic wind descending from glaciers and mountain valleys", "A Chilean customs document", "A tidal race in the Beagle Channel" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A williwaw is a sudden, violent katabatic wind that descends from glaciers and mountain valleys, capable of reaching 100+ knots in extreme cases with virtually no warning."
                },
                new() {
                    Prompt = "Why do Patagonian cruisers anchor in or near kelp beds?",
                    Choices = new() { "The kelp is edible and provides food", "The kelp dampens chop and indicates shallow bottom suitable for anchoring", "Kelp prevents the anchor from dragging", "It is required by Chilean maritime law" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Macrocystis kelp beds dampen the chop from williwaws and indicate where the bottom is shallow enough for anchoring. The kelp is a friend, not an obstacle."
                },
                new() {
                    Prompt = "What is the recommended minimum safe distance from an active glacier face?",
                    Choices = new() { "50 meters", "200 meters", "500 meters (with experienced sailors preferring 800m-1km)", "5 kilometers" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Chilean Navy guidelines recommend at least 500 meters from an active glacier face. Experienced sailors use 800m-1km. Calving events produce waves of 1-3 meters that can capsize a yacht at close range."
                },
                new() {
                    Prompt = "What is a 'zarpe' in the context of Chilean channel navigation?",
                    Choices = new() { "A type of anchor", "A Chilean Navy departure clearance document", "A navigation chart", "A Patagonian wind pattern" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A zarpe is a Chilean Navy departure clearance required for all vessels transiting the Chilean channels, specifying the vessel's next port and route."
                },
                new() {
                    Prompt = "The standard Patagonian anchoring technique uses what in addition to the anchor?",
                    Choices = new() { "A second anchor in tandem", "Multiple lines (warps) ashore to trees, rocks, or bollards", "A sea anchor deployed from the stern", "Mooring buoys placed by the Chilean Navy" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Patagonian anchoring uses multiple warps ashore to trees, rocks, or bollards, creating a web of restraints. The anchor alone is insufficient because williwaws shift direction rapidly and blast with extreme force."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  7. SOUTHEAST ASIA SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "southeast-asia-cruising-quiz",
            Title = "Southeast Asia Sailing -- Mastery Check",
            TargetEntrySlug = "southeast-asia-cruising",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "During the northeast monsoon (November-March), which Southeast Asian cruising ground offers the best conditions?",
                    Choices = new() { "Gulf of Thailand", "East coast of Peninsular Malaysia", "Andaman Sea (Thailand's west coast)", "Southern Philippines" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The northeast monsoon brings dry, settled weather with moderate winds to the Andaman Sea, making Thailand's west coast, Langkawi, and the Similan Islands the prime cruising ground from November through March."
                },
                new() {
                    Prompt = "Which area in Southeast Asia is considered highest risk for piracy?",
                    Choices = new() { "The Andaman Sea", "The Strait of Malacca", "The Sulu Sea and eastern Sabah", "The Gulf of Thailand" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Sulu Sea (between the Philippines and Malaysian Borneo) and eastern Sabah have experienced armed attacks on yachts from armed groups. Cruisers are strongly advised to avoid these areas or transit with military-escorted rallies."
                },
                new() {
                    Prompt = "What is a CAIT in the context of Indonesian cruising?",
                    Choices = new() { "A type of traditional boat", "A Clearance Approval for Indonesian Territory -- a cruising permit", "A coral navigation technique", "A customs tax on foreign yachts" },
                    CorrectChoiceIndex = 1,
                    Explanation = "CAIT (Clearance Approval for Indonesian Territory) is a cruising permit required for foreign yachts, specifying approved ports and routes. Regulations have evolved toward electronic systems."
                },
                new() {
                    Prompt = "Why is the primary rule of coral navigation 'never trust the chartplotter'?",
                    Choices = new() { "Chartplotters do not work in the tropics", "Charts in Southeast Asian waters may be based on 19th-century surveys with datum errors", "Coral reefs block GPS signals", "Saltwater corrodes chartplotter screens" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Many charts in Southeast Asian coral waters are based on 19th-century surveys. Chart datum can be off by hundreds of meters, making chartplotter positions unreliable among reef hazards."
                },
                new() {
                    Prompt = "What is the Raja Ampat archipelago renowned for?",
                    Choices = new() { "The largest marina in Indonesia", "The highest marine biodiversity on Earth", "Being the capital of Indonesian sailing", "Year-round cyclone protection" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Raja Ampat, at the northwestern tip of Papua, is home to the highest marine biodiversity on Earth -- an extraordinary cruising and diving destination, though remote with minimal provisioning."
                },
            }
        };

        // ═══════════════════════════════════════════════════════════════
        //  8. GREAT CAPES SAILING
        // ═══════════════════════════════════════════════════════════════

        yield return new QuizSeedStub
        {
            Slug = "great-capes-sailing-quiz",
            Title = "The Great Capes -- Mastery Check",
            TargetEntrySlug = "great-capes-sailing",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "The Agulhas Current at the Cape of Good Hope is dangerous because:",
                    Choices = new() { "It is extremely cold", "When opposing southwest swell, it produces rogue waves exceeding 20 meters", "It flows north, pushing boats toward shore", "It carries icebergs" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Agulhas Current flowing southwest meets opposing swell and wind, producing abnormal/rogue waves of 20+ meters. These have sunk or damaged ships of all sizes."
                },
                new() {
                    Prompt = "Which of the three great capes is NOT the southernmost point of its continent?",
                    Choices = new() { "Cape Horn", "Cape of Good Hope", "Cape Leeuwin" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Cape of Good Hope is not the southernmost point of Africa -- that distinction belongs to Cape Agulhas, 150 km to the southeast. The Cape of Good Hope remains the more famous landmark."
                },
                new() {
                    Prompt = "Who completed the first solo non-stop circumnavigation via the three great capes?",
                    Choices = new() { "Francis Chichester", "Robin Knox-Johnston", "Bernard Moitessier", "Joshua Slocum" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Sir Robin Knox-Johnston completed the first solo non-stop circumnavigation in 1968-69 aboard Suhaili, taking 312 days. He was the only finisher in the Sunday Times Golden Globe Race."
                },
                new() {
                    Prompt = "Cape Leeuwin was historically significant to the Dutch East India Company because:",
                    Choices = new() { "It was a refueling station", "It was the turning point on the Brouwer Route from the Cape of Good Hope to Java", "It was a shipbuilding center", "It guarded the entrance to the Suez Canal" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Cape Leeuwin was the navigational landmark on the Brouwer Route, which used the Roaring Forties to speed the passage from the Cape of Good Hope to Java. Ships had to judge their longitude to turn north at the right moment."
                },
                new() {
                    Prompt = "The modern routing strategy at all three great capes is to:",
                    Choices = new() { "Sail as close to shore as possible for current advantages", "Time the rounding to coincide with a ridge of high pressure between Southern Ocean depressions", "Wait for a sustained easterly wind", "Always round from east to west" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The strategy is to identify gaps between Southern Ocean depressions (which pass every 4-7 days) and time the rounding to coincide with a ridge of high pressure. The weather window is typically 24-48 hours."
                },
            }
        };
    }
}
