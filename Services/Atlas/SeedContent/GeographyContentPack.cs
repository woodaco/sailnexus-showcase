using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Geography of Sailing content pack — cruising grounds, ocean passages,
/// and trade wind routes that define the world's sailing regions.
///
/// Pillar coverage:
///   geography (cruising-grounds, famous-passages) — 9 entries
///
/// Total: 9 entries + 35 glossary terms.
///
/// Sources include Jimmy Cornell's World Cruising Routes, the
/// Ocean Cruising Club, Noonsite, and the UK Hydrographic Office.
/// </summary>
public class GeographyContentPack : IAtlasContentPack
{
    public string PackId => "60-geography";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder G(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "geography", topic);

        //  CRUISING GROUNDS

        yield return G("cruising-grounds")
            .Slug("caribbean-cruising-grounds")
            .Title("Caribbean Cruising Grounds")
            .Subtitle("Leeward, Windward, Virgin Islands, and the hurricane calendar")
            .Summary("The Caribbean is the world's most popular cruising destination: steady trade winds, warm water, short island hops, and a culture built around sailing. The season runs from November through June, bookended by the Atlantic hurricane season.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("geography", "caribbean", "cruising-grounds", "trade-winds", "tropics")
            .Related("mediterranean-cruising-grounds", "the-atlantic-circle", "coconut-milk-run")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("A Cruising Guide to the Caribbean", "William T. Stone & Anne M. Hays", 2011)
            .Body(
@"## The sailing season

The Caribbean cruising season runs from November through June. From July 1 through November 30, the basin is exposed to Atlantic hurricanes, and insurance policies for most yachts require the vessel to be south of 12-40N or inside a designated hurricane hole. The prime months are December through April: the Christmas trades blow a steady 15-20 knots from the east-northeast, the air is dry, and the anchorages are full of boats from every flag state on Earth.

## The island chains

The Caribbean is not one cruising ground but several:

**The Leeward Islands** — from Anguilla south through St. Martin, St. Barts, Antigua, Guadeloupe, and Dominica. This is the beating heart of Caribbean chartering. Antigua's English Harbour is one of the most storied anchorages in the sailing world, home to Antigua Sailing Week every April.

**The Windward Islands** — Martinique, St. Lucia, St. Vincent, the Grenadines, and Grenada. The Grenadines — Bequia, Mustique, Tobago Cays, Mayreau, Union Island — are arguably the finest small-boat cruising waters on the planet: short hops between islands, sheltered anchorages behind reefs, and water so clear you can read the anchor chain from the cockpit.

**The Virgin Islands** — the BVI and USVI form a compact, sheltered cruising ground ideal for beginners. Sir Francis Drake Channel provides flat-water sailing between a dozen islands, and the charter industry here is the largest in the world.

**The Greater Antilles** — Cuba, Jamaica, Hispaniola, and Puerto Rico. Less visited by cruising yachts but with extraordinary coastlines. Cuba's Jardines de la Reina is one of the last untouched reef systems in the Caribbean.

**The Southern Caribbean** — Trinidad, the ABCs (Aruba, Bonaire, Curacao), and the Venezuelan coast. Trinidad is the traditional hurricane-season haul-out destination, with excellent boatyards and an annual carnival culture that makes the yard time almost enjoyable.

## Trade wind sailing

The defining feature of Caribbean sailing is the trade wind — the persistent easterly flow that has driven vessels across these waters since Columbus. Passages between islands are typically beam reaches or broad reaches, the most comfortable points of sail. The wind accelerates through the channels between high islands (the venturi effect), producing gusts of 25-30 knots even on moderate days.

## Clearing in and out

Every island nation in the Caribbean requires visiting yachts to clear in on arrival and clear out on departure. This involves presenting the vessel's documentation, crew passports, and a customs declaration at the port of entry. Some nations — notably the Eastern Caribbean — participate in the eSeaClear electronic clearance system, which simplifies the process. Others still require a visit to the customs office, the immigration office, and sometimes the port authority, each in a different building with different hours.

## Hurricane holes

When a tropical system threatens, cruisers head for established hurricane holes: deeply indented harbors with good holding and protection from all quadrants. The most famous include Clarkes Court Bay and Hog Island in Grenada, Chaguaramas in Trinidad, Luperon in the Dominican Republic, and the mangrove-lined lagoon at Jolly Harbour, Antigua. Boats that stay for hurricane season typically strip their sails, remove the dodger, and double their ground tackle.")
            .Build();

        yield return G("cruising-grounds")
            .Slug("mediterranean-cruising-grounds")
            .Title("Mediterranean Cruising Grounds")
            .Subtitle("The Aegean, Ionian, Adriatic, and Western Med")
            .Summary("The Mediterranean offers more cultural variety per mile than any other cruising region on Earth: Greek islands, Turkish coast, Croatian archipelago, Balearics, Sardinia, and the French Riviera, all connected by predictable summer winds and a season that runs from May through October.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("geography", "mediterranean", "cruising-grounds", "europe")
            .Related("caribbean-cruising-grounds", "indian-ocean-cruising", "pacific-northwest-cruising")
            .Citation("The Adlard Coles Book of Mediterranean Cruising", "Rod Heikell", 2017)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## The basin

The Mediterranean is a nearly enclosed sea stretching 2,500 nautical miles from Gibraltar to the Levant. For cruising sailors, it divides into four broad regions, each with its own wind regime, culture, and character.

## The Aegean and Turkish coast

Greece's eastern seaboard and the Turkish coast from Bodrum to Kekova form one of the world's great cruising grounds. The Cyclades offer dramatic volcanic landscapes and the meltemi — a strong northerly that blows from June through September, sometimes reaching 30-40 knots. It makes for exhilarating downwind sailing southbound and hard upwind work going north. The Dodecanese and Turkish coast are more sheltered, with long, fjord-like inlets (the Turkish 'koy') where you can anchor stern-to with a line ashore to a pine tree.

## The Ionian

The western Greek islands — Corfu, Lefkada, Ithaca, Kefalonia, Zakynthos — are the gentler alternative to the Aegean. Winds are lighter and more predictable, the water is turquoise over white sand, and the distances between anchorages are short. The Ionian is widely considered the best Mediterranean cruising ground for families and beginners.

## The Adriatic

Croatia's Dalmatian coast has over a thousand islands. The sailing is sheltered, the harbors are medieval stone towns, and the bora — a fierce katabatic northeasterly — is the only serious wind hazard. The bora typically blows in winter but can appear without warning in shoulder season, funneling down the mountain passes at 40-60 knots.

## The Western Mediterranean

The Balearics (Mallorca, Menorca, Ibiza, Formentera), Sardinia, Corsica, and the French Riviera offer sophisticated cruising with excellent marina infrastructure. The mistral dominates the Gulf of Lion — a strong, cold northwesterly that can blow for days and make the passage from the Balearics to mainland France a serious undertaking.

## Med mooring

The signature Mediterranean seamanship skill is med mooring: backing into a quay with your anchor out ahead and your stern tied to the wall. It puts you close to the town, but it demands precise boat handling in tight quarters, often with an audience. Most Mediterranean marinas expect it, and mastering it is a rite of passage for any cruising sailor entering the Med.

## Season and logistics

The Mediterranean sailing season runs from May through October. Winter brings storms, cold, and many closed marinas. Most long-term cruisers haul out in October — Turkey and Greece offer the cheapest haul-out rates — and return in April. Schengen visa rules limit non-EU citizens to 90 days in any 180-day period, which shapes many cruisers' itineraries.")
            .Build();

        yield return G("cruising-grounds")
            .Slug("pacific-northwest-cruising")
            .Title("Pacific Northwest Cruising")
            .Subtitle("San Juans, Gulf Islands, and the Inside Passage to Alaska")
            .Summary("The Pacific Northwest — from Puget Sound through the San Juan Islands, British Columbia's Gulf Islands, Desolation Sound, and the Inside Passage to Alaska — is a cold-water cruising paradise: dramatic mountain scenery, abundant wildlife, strong tidal currents, and summer days that last until ten o'clock.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("geography", "pacific-northwest", "cruising-grounds", "tides", "alaska")
            .Related("high-latitude-sailing", "caribbean-cruising-grounds")
            .Citation("Exploring the San Juan and Gulf Islands", "Don Douglass & Reanne Hemingway-Douglass", 2018)
            .Citation("Charlie's Charts: North to Alaska", "Charles Wood", 2014)
            .Body(
@"## The region

The Pacific Northwest cruising ground stretches from Puget Sound in Washington State through the San Juan Islands, across the Canadian border into the Gulf Islands of British Columbia, north through the Strait of Georgia to Desolation Sound, and then along the Inside Passage — a 1,000-nautical-mile protected waterway that runs all the way to Glacier Bay, Alaska.

## San Juan and Gulf Islands

The San Juan Islands (US) and Gulf Islands (Canada) form a compact archipelago in the protected waters between Vancouver Island and the mainland. Distances between anchorages are short — rarely more than ten miles — and the scenery is Pacific Rim spectacular: forested islands, snow-capped mountains, orcas breaching in channels flanked by bald eagles. The sailing season runs from June through September; outside those months, the weather is reliably grey, wet, and cold.

## Tidal currents

Tidal currents are the defining navigational challenge of the PNW. Passes like Deception Pass, Dodd Narrows, and Seymour Narrows can run 8-10 knots on spring tides, creating standing waves, whirlpools, and overfalls that can overwhelm small vessels. Timing passages through these narrows is not optional — it is essential.

## Desolation Sound

Desolation Sound, about 90 miles north of Vancouver, is widely considered the crown jewel of PNW cruising. It is a labyrinth of deep inlets, warm lakes connected to the sea by short portages, and anchorages so protected that you can leave the boat for a week and find it undisturbed. The water in summer is warm enough for swimming — unusual this far north — because the surrounding mountains trap solar heat.

## The Inside Passage to Alaska

The Inside Passage is the sheltered route from the northern tip of Vancouver Island to southeastern Alaska. It passes through some of the most remote and dramatic coastline in North America: fjords, glaciers, grizzly-filled river mouths, and First Nations villages. The passage is feasible in a well-found 30-footer, but most who attempt it carry an anchor inventory that would make a Caribbean sailor weep — the depths are extreme (100-foot anchorages are common) and the holding is often poor.

## Weather and preparation

Pacific Northwest weather is cool and changeable. Even in July, nighttime temperatures drop to 10C (50F), and fog is common in the early morning. Diesel heating, a good dodger, and a full suite of foul-weather gear are not luxuries but necessities. The reward is cruising grounds that are almost empty compared to the tropics — you may anchor alone for days in scenery that rivals the Norwegian fjords.")
            .Build();

        yield return G("cruising-grounds")
            .Slug("indian-ocean-cruising")
            .Title("Indian Ocean Cruising")
            .Subtitle("Thailand, the Maldives, Seychelles, and the monsoon calendar")
            .Summary("The Indian Ocean offers extraordinary cruising from Thailand and Malaysia through the Andaman Sea, across to Sri Lanka, the Maldives, the Seychelles, and down to Madagascar and the Mozambique Channel. The monsoon cycle dictates timing, and piracy concerns off the Horn of Africa have shaped modern routing.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("geography", "indian-ocean", "cruising-grounds", "monsoon", "tropics")
            .Related("coconut-milk-run", "caribbean-cruising-grounds", "cape-horn-rounding")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Indian Ocean Cruising Guide", "Rod Heikell", 2020)
            .Body(
@"## The monsoon engine

The Indian Ocean is governed by the monsoon — a seasonal reversal of wind direction that has driven trade and navigation for millennia. The northeast monsoon (November through March) brings settled weather and favorable winds for westbound passages from Southeast Asia toward the Red Sea. The southwest monsoon (May through September) reverses the pattern and brings the Indian summer rains. The transition periods — April and October — are unsettled and can produce cyclones.

## Southeast Asia

Thailand's Andaman coast (Phuket, Langkawi, the Similan Islands) is the most popular Southeast Asian cruising ground. The season runs from November through April. Infrastructure is excellent, costs are low, and the scenery — limestone karst towers rising from turquoise water — is extraordinary. Malaysia and Indonesia offer more remote cruising with fewer facilities.

## The Maldives

The Maldives are a 500-mile chain of atolls stretching across the equator southwest of Sri Lanka. For cruising sailors, they are both a destination and a waypoint on the passage from Southeast Asia to the Red Sea. Entry permits are required and must be arranged in advance. The atolls offer flat-water sailing, spectacular diving, and anchorages over coral that demand careful piloting and a reliable depth sounder.

## East Africa and the Seychelles

The Seychelles, Mauritius, Reunion, and Madagascar form the western Indian Ocean cruising circuit. The Seychelles are granite islands with dramatic peaks and white sand beaches — a complete contrast to the low coral atolls of the Maldives. Madagascar's northwest coast offers adventurous cruising with minimal infrastructure and extraordinary wildlife.

## Piracy and the Gulf of Aden

The elephant in the Indian Ocean routing room is piracy off Somalia and in the Gulf of Aden. While the peak piracy years of 2008-2012 have passed and international naval patrols have reduced the threat substantially, most cruisers still avoid the direct route from the Arabian Sea to the Red Sea. The alternatives are to transit the Gulf of Aden with a naval convoy escort (organized by UKMTO and EU NAVFOR), to ship the yacht overland through Egypt, or to route south around the Cape of Good Hope.

## The Red Sea

The Red Sea is the gateway between the Indian Ocean and the Mediterranean. It is 1,200 nautical miles of headwinds: the prevailing wind blows from the north-northwest year-round, and the passage northward from Bab-el-Mandeb to the Suez Canal is one of the most grueling in world cruising. Coral reefs line both shores, sandstorms reduce visibility, and the heat in summer is extreme. Most northbound cruisers make the passage in March or April, hopping between reef anchorages and waiting for the rare southerly breaks.")
            .Build();

        //  FAMOUS PASSAGES

        yield return G("famous-passages")
            .Slug("the-atlantic-circle")
            .Title("The Atlantic Circle")
            .Subtitle("Canaries, Cape Verdes, Caribbean, Bermuda, Azores — the classic trade wind circuit")
            .Summary("The Atlantic Circle is the most popular ocean cruising route in the world: south from Europe to the Canary Islands, across the Atlantic via the Cape Verdes to the Caribbean, north to Bermuda, and home via the Azores. The ARC (Atlantic Rally for Cruisers) and other rallies carry hundreds of boats across each November.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("geography", "atlantic", "passage", "trade-winds", "arc")
            .Prereqs("caribbean-cruising-grounds")
            .Related("coconut-milk-run", "cape-horn-rounding")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Atlantic Crossing Guide", "Jane Russell", 2017)
            .Body(
@"## The route

The Atlantic Circle follows the wind. Sailors leave Europe in autumn — typically October or November — and sail south to the Canary Islands (about 800 nm from Gibraltar). From the Canaries, they continue south to the Cape Verde Islands (about 850 nm) or sail directly west, picking up the northeast trade winds that curve across the Atlantic toward the Caribbean. The trade wind passage from the Canaries to the Caribbean is roughly 2,700 nautical miles; from the Cape Verdes, about 2,100.

## The ARC

The Atlantic Rally for Cruisers, organized by the World Cruising Club, departs Las Palmas de Gran Canaria each November with 200-300 boats bound for St. Lucia. Founded in 1986, the ARC provides a structured framework for the crossing: pre-departure safety inspections, daily position reports via SSB radio or satellite, and a welcoming party at Rodney Bay. It is not a race (though there is a racing division), but a rally — a social crossing with safety in numbers.

## The trade wind passage

The eastbound trade winds blow at 15-25 knots from the northeast, curving to the east as you approach the Caribbean. Most boats average 120-150 nautical miles per day, making the crossing in 14-21 days. The typical route curves south to about 20N latitude before turning west, staying in the trade wind belt and avoiding the light-air zone near the Azores High.

The passage is straightforward in good conditions: set the sails, engage the autopilot, and watch the miles tick down. But the Atlantic is an ocean, not a lake. Squalls can be violent, the swell can build to 3-4 meters, and chafe — the slow destruction of lines and sails by constant motion — is the enemy on any long downwind passage.

## The return

The return route exploits the westerlies. From the Caribbean, boats sail north to Bermuda (about 850 nm from the USVI), often in May to avoid hurricane season. From Bermuda, the route angles northeast to the Azores (about 1,800 nm), where the Portuguese islands of Faial, Sao Miguel, and Flores provide a mid-ocean rest stop. The final leg from the Azores to the UK, France, or Iberia is about 1,200 nm, typically sailed in June or July.

## Why it works

The Atlantic Circle works because it follows the atmospheric circulation: south with the Portuguese trades, west with the northeast trades, north with the Gulf Stream and westerlies, and east with the mid-latitude flow. Fighting the wind across an ocean is slow, dangerous, and exhausting. The circle lets you sail with the wind the entire way.")
            .Build();

        yield return G("famous-passages")
            .Slug("coconut-milk-run")
            .Title("The Coconut Milk Run")
            .Subtitle("Panama to the Marquesas to Fiji to New Zealand — the Pacific trade wind circuit")
            .Summary("The Coconut Milk Run is the cruiser's name for the Pacific crossing: through the Panama Canal, across to the Marquesas, then west through French Polynesia, Tonga, and Fiji, arriving in New Zealand before cyclone season. It is the longest sustained passage in world cruising and one of the most beautiful.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("geography", "pacific", "passage", "trade-winds", "polynesia")
            .Prereqs("the-atlantic-circle")
            .Related("caribbean-cruising-grounds", "cape-horn-rounding", "high-latitude-sailing")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Landfalls of Paradise", "Earl Hinz", 2006)
            .Body(
@"## The route

The Coconut Milk Run follows the southeast trade winds westward across the Pacific. Most boats depart from Panama or the Galapagos between March and May. The first ocean passage — Panama to the Marquesas — is roughly 3,000 nautical miles from the Galapagos, typically taking 18-25 days. From the Marquesas, the route continues west through the Tuamotu Archipelago (the 'Dangerous Archipelago' — low coral atolls with strong currents and poor charts) to Tahiti, then on to the Cook Islands, Tonga, Fiji, and finally New Zealand or Australia before the South Pacific cyclone season begins in November.

## Why 'Milk Run'

The name is ironic and affectionate. The Pacific trade winds are among the most reliable on Earth, blowing from the southeast at 15-20 knots for weeks on end. The sailing is predominantly broad reaching or running — comfortable and fast. The seas are long and regular. The water is warm. The coconuts are real. But the distances are vast, the atolls are low and hard to see, and the nearest rescue services are often thousands of miles away.

## The Marquesas

The Marquesas are the first Pacific landfall for most westbound cruisers. These volcanic islands — Nuku Hiva, Hiva Oa, Fatu Hiva — rise dramatically from the ocean, with no barrier reef and deep anchorages close to shore. The arrival at Nuku Hiva's Taiohae Bay after three weeks at sea is one of the great moments in cruising: the smell of flowers and earth after weeks of salt, the first fresh fruit, the first walk on land.

## French Polynesia

French Polynesia spans an area the size of Western Europe but contains only 4,000 square kilometers of land. The Tuamotus are low coral atolls with pass entrances that must be transited at slack water to avoid the powerful tidal currents. The Society Islands (Tahiti, Moorea, Bora Bora, Raiatea) are high volcanic islands with barrier reefs, lagoons, and the best provisioning between Panama and New Zealand.

## The cyclone clock

The entire Coconut Milk Run is governed by the South Pacific cyclone season, which runs from November through April. Most cruisers aim to reach New Zealand or haul out in Fiji by early November. Those who linger too long face the choice of staying in the cyclone belt (risky) or making a late-season passage to New Zealand through unsettled weather. The phrase 'you cannot be late for New Zealand' is repeated like a mantra across every Pacific cruisers' net.

## What it takes

The Coconut Milk Run is not technically difficult, but it is logistically demanding. You must carry enough food and water for three-week passages, enough spare parts for a boat that will be far from any chandlery, and enough patience for the bureaucratic clearing-in procedures of half a dozen island nations. The reward is the Pacific itself: the most beautiful sailing water on Earth, visited by a community of cruisers who have chosen the same extraordinary path.")
            .Build();

        yield return G("famous-passages")
            .Slug("cape-horn-rounding")
            .Title("Cape Horn")
            .Subtitle("The legend, the weather, and the Horn sailors' club")
            .Summary("Cape Horn — the rocky headland at the southern tip of South America, at 55-58S — is the most feared and revered point of land in the sailing world. The convergence of the Pacific and Atlantic oceans, the unobstructed fetch of the Southern Ocean, and the compression of wind and current through the Drake Passage create conditions that have sunk more ships than any other cape.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("geography", "cape-horn", "passage", "southern-ocean", "heavy-weather")
            .Related("the-atlantic-circle", "high-latitude-sailing", "northwest-passage")
            .Citation("Cape Horn: The Story of the Cape Horn Sailors", "Alan Villiers", 1971)
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Body(
@"## The geography

Cape Horn is the southernmost headland of the Tierra del Fuego archipelago, Chile. The island of Isla Hornos ends in a near-vertical cliff face at 55 degrees 59 minutes south. To the west lies the Pacific; to the east, the Atlantic. To the south, across the 500-mile Drake Passage, lies Antarctica. There is no land between Cape Horn and the South Shetland Islands to break the fetch of the Southern Ocean — the waves, driven by the westerlies that circle the globe at these latitudes, build without interruption.

## Why it is dangerous

Three forces converge at the Horn. First, the prevailing westerlies — the 'roaring forties' and 'furious fifties' — blow with extraordinary consistency and force, regularly producing sustained winds of 40-60 knots. Second, the Antarctic Circumpolar Current, the most powerful ocean current on Earth, drives eastward at 0.5-1 knot, building enormous seas. Third, the shallow continental shelf around Tierra del Fuego forces this deep-ocean swell upward, steepening the waves and creating the characteristic Horn seas: short, steep, and breaking.

## The clipper era

In the age of commercial sail, rounding the Horn was a routine necessity. The fastest route from the east coast of America to California, from Europe to the west coast of South America, or from Australia to England ran south through the Drake Passage. Clipper ships, loaded with grain or wool or gold, would beat westward around the Horn in passages that could last weeks, with the crew working the yards in freezing spray and near-continuous gales. The casualty rate was appalling: the British Board of Trade recorded that one in five sailors who attempted the Horn passage in the 19th century did not survive their career.

## Modern rounding

Today, Cape Horn is rounded by three kinds of sailors: solo ocean racers (Vendee Globe, Golden Globe), circumnavigating cruisers, and expedition yachts. The standard cruising advice is to round from west to east (with the prevailing wind and current) and to wait for a weather window — a brief lull between Southern Ocean depressions. Even so, 50-knot squalls and 8-meter seas are common.

## The Albatross Foundation

On Isla Hornos, the Chilean Navy maintains a small station and a memorial to the sailors who have died rounding the Horn. A sculpture of an albatross, designed by Jose Balcells, stands on the cliff face. Sailors who have rounded the Horn under sail are entitled to wear a gold earring in the left ear — the ear that faced the Horn on the westbound rounding — and to dine with one foot on the table. The tradition is apocryphal but persistent, and no one who has rounded the Horn objects to it.")
            .Build();

        yield return G("famous-passages")
            .Slug("northwest-passage")
            .Title("The Northwest Passage")
            .Subtitle("Historical attempts, modern voyages, and the retreating ice")
            .Summary("The Northwest Passage — the sea route through the Canadian Arctic Archipelago connecting the Atlantic and Pacific oceans — was sought for centuries as a shortcut to Asia. First navigated by Roald Amundsen in 1903-06, it has become increasingly accessible to sailing yachts as Arctic ice retreats, though it remains one of the most challenging voyages on Earth.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("geography", "arctic", "passage", "ice", "northwest-passage")
            .Related("cape-horn-rounding", "high-latitude-sailing")
            .Citation("The Last Voyage of the Karluk", "Jennifer Niven", 2000)
            .Citation("The Northwest Passage: From the Mathew to the Manhattan", "Royal Canadian Geographical Society", 2019)
            .Body(
@"## The search

For 400 years, European explorers sought a navigable sea route through the islands and straits north of Canada. Martin Frobisher (1576), Henry Hudson (1610), and John Franklin (1845) all failed — Franklin's expedition, with 129 men in two Royal Navy ships, vanished entirely and became the greatest mystery in the history of polar exploration. The passage was not conquered until 1903-06, when Roald Amundsen and a crew of six navigated the route in the 47-ton sloop Gjoa, wintering twice in the Arctic.

## The route

There is no single Northwest Passage. The Canadian Arctic Archipelago offers several routes through its maze of islands, channels, and straits. The most commonly attempted sailing route runs from Baffin Bay through Lancaster Sound, south through Peel Sound and Franklin Strait, through the narrow and shallow Bellot Strait, and then west through Queen Maud Gulf and the Beaufort Sea to the Pacific. The total distance from Atlantic to Pacific is roughly 900 nautical miles through the archipelago, but the ice and weather can make it feel like 9,000.

## Modern sailing transits

The first sailing yacht to transit the Northwest Passage was the Belgian vessel Williwaw, sailed solo by Willy de Roos in 1977. Since then, a small but growing number of yachts have completed the passage — typically steel or aluminum hulls with ice-strengthened bows, powerful engines, and crews experienced in polar navigation. The window is narrow: late July through September, when the ice is at its minimum extent. Even in this window, multi-year ice, fog, shallow water, and uncharted rocks make the passage dangerous.

## Climate change

The retreat of Arctic sea ice has made the Northwest Passage more accessible than at any time in recorded history. The summer of 2007 saw the passage ice-free for the first time in satellite observation history. By the 2020s, some summers see nearly open water for weeks at a time. This has increased yacht traffic, but the passage remains unpredictable: a shift in wind can pack ice into a channel overnight, trapping a vessel for days or weeks.

## Permits and sovereignty

Canada claims the Northwest Passage as internal waters; the United States and the European Union consider it an international strait. For yacht crews, the practical implication is that a Canadian Arctic transit requires a permit from the Canadian Coast Guard, mandatory ice reporting, a vessel capable of independent operation in ice, and sufficient provisions for an extended delay. There is no rescue service in most of the passage — the nearest Coast Guard base may be 500 miles away, and helicopter range is limited.")
            .Build();

        yield return G("famous-passages")
            .Slug("high-latitude-sailing")
            .Title("High-Latitude Sailing")
            .Subtitle("Patagonia, Greenland, Svalbard, South Georgia, and Antarctica approaches")
            .Summary("High-latitude sailing — above 60N or below 50S — is the frontier of cruising under sail. Patagonian channels, Greenland fjords, Svalbard glaciers, and the approach to Antarctica via South Georgia offer scenery and wildlife found nowhere else, but demand boats and crews prepared for ice, cold, isolation, and extreme weather.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("geography", "high-latitude", "passage", "ice", "patagonia", "antarctica")
            .Related("cape-horn-rounding", "northwest-passage", "pacific-northwest-cruising")
            .Citation("High Latitude Sailing", "Jon Sanders", 2010)
            .Citation("Patagonia and Tierra del Fuego Nautical Guide", "Mariolina Rolfo & Giorgio Ardrizzi", 2019)
            .Body(
@"## The appeal

High-latitude sailing offers what no other cruising ground can match: landscapes shaped by ice on a geological scale, wildlife in quantities that belong to another era, and solitude so complete that a week can pass without seeing another vessel. The cost is cold, wet, and dangerous conditions that test every system on the boat and every skill of the crew.

## Patagonian channels

The Chilean channels from Puerto Montt to Cape Horn — a thousand-mile labyrinth of fjords, glaciers, and williwaw-swept anchorages — are among the most dramatic cruising waters on Earth. The williwaw, a violent katabatic wind that screams down the glacier valleys at 60+ knots with little warning, is the signature hazard. Cruisers anchor with multiple lines ashore to trees and rocks, knowing that a dragging anchor in a williwaw can put a boat on the rocks in seconds. The reward is Patagonian scenery: ice-blue glaciers calving into the sea, condors circling overhead, Magellanic penguins on every shore.

## Greenland

Greenland's west coast offers ice-fjord sailing from June through August. The Disko Bay area around Ilulissat is home to one of the most productive glaciers in the Northern Hemisphere; icebergs the size of apartment buildings drift past at anchor. Navigation requires constant ice watch, and the Greenland current brings pack ice south along the coast in unpredictable patterns. Most cruising yachts approach from Iceland (about 300 nm) or Newfoundland.

## Svalbard

Svalbard, the Norwegian archipelago at 78N, is the northernmost territory reachable by sailing yacht without entering permanent ice. The sailing season runs from mid-June through August. Polar bears are a genuine hazard ashore — Norwegian law requires all parties to carry a rifle outside settlements. The scenery is stark, beautiful, and utterly alien: glaciers, tundra, and 24-hour daylight reflecting off ice in every direction.

## South Georgia and Antarctica approaches

South Georgia — the mountainous island 800 nautical miles east-southeast of the Falklands — is the ultimate destination for high-latitude cruisers in the Southern Hemisphere. Ernest Shackleton's rescue voyage from Elephant Island to South Georgia in 1916 is one of the greatest feats of seamanship in history. Today, a small number of expedition yachts visit each austral summer, anchoring in Cumberland Bay near the abandoned whaling station of Grytviken. The passage from the Falklands to South Georgia crosses the Antarctic Convergence and the Southern Ocean — 50-knot winds and 6-meter seas are routine.

## Boat requirements

High-latitude sailing demands a boat built for the purpose: steel or aluminum hull (for ice contact), powerful engine and large fuel tanks (for motoring in calms and through ice), independent heating, watermaker, comprehensive spares inventory, and communication equipment that works above 70N or below 50S (Iridium satellite, not coastal VHF). The crew must be self-sufficient — there is no chandlery, no boatyard, and often no rescue service within range.")
            .Build();

    }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm T(
            string slug, string term, string def,
            string? pron = null,
            GlossaryRarity rarity = GlossaryRarity.Common,
            string? pillar = null,
            string[]? aliases = null)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug)
                .Term(term)
                .ShortDef(def)
                .Rarity(rarity);
            if (pron != null) b.Pronunciation(pron);
            if (pillar != null) b.Pillar(pillar);
            if (aliases != null) b.Aliases(aliases);
            return b.Build();
        }

        //  CRUISING & PASSAGE TERMS

        yield return T("cruising-permit", "Cruising permit", "Government authorization allowing a foreign yacht to sail in a country's waters and visit multiple ports.",
            pillar: "geography");

        yield return T("q-flag", "Q flag", "The solid yellow flag flown on arrival in a foreign port to request pratique (clearance by health and customs authorities).",
            pillar: "geography", aliases: new[] { "quarantine flag", "yellow jack" });

        yield return T("clearing-in", "Clearing in", "The formal customs and immigration process completed on arrival at a foreign port of entry.",
            pillar: "geography");

        yield return T("clearing-out", "Clearing out", "The formal customs process completed before departing a foreign port, providing documentation for the next destination.",
            pillar: "geography");

        yield return T("anchorage", "Anchorage", "A place suitable for anchoring, offering adequate depth, good holding, and protection from prevailing winds and swell.",
            pillar: "geography");

        yield return T("harbor-of-refuge", "Harbor of refuge", "A port or anchorage where vessels can shelter from heavy weather; also a legal concept in maritime law.",
            pillar: "geography");

        yield return T("passage", "Passage", "A voyage between two ports, especially one involving open ocean; also a navigable channel between islands or hazards.",
            pillar: "geography");

        yield return T("landfall", "Landfall", "The first sight of land after an ocean passage.",
            pillar: "geography");

        yield return T("trade-winds", "Trade winds", "The persistent easterly winds blowing from the subtropical high-pressure belts toward the equator — northeast in the Northern Hemisphere, southeast in the Southern.",
            pillar: "geography", aliases: new[] { "trades" });

        yield return T("doldrums", "Doldrums", "The belt of calm or light and variable winds near the equator, between the northeast and southeast trade winds.",
            pillar: "geography", aliases: new[] { "ITCZ" });

        yield return T("itcz", "ITCZ", "Intertropical Convergence Zone — the low-pressure belt near the equator where the northeast and southeast trade winds meet, producing calms, squalls, and thunderstorms.",
            pron: "itch", pillar: "geography", aliases: new[] { "doldrums", "intertropical convergence zone" });

        yield return T("roaring-forties", "Roaring forties", "The belt of strong westerly winds between 40S and 50S, unimpeded by land masses in the Southern Hemisphere.",
            pillar: "geography");

        yield return T("furious-fifties", "Furious fifties", "The westerly wind belt between 50S and 60S, even stronger and more persistent than the roaring forties.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("screaming-sixties", "Screaming sixties", "The extreme wind belt south of 60S, approaching Antarctic waters.",
            rarity: GlossaryRarity.Rare, pillar: "geography");

        yield return T("great-circle", "Great circle", "The shortest distance between two points on the surface of the Earth, forming an arc of a circle whose center is at the Earth's center.",
            pillar: "geography");

        yield return T("rhumb-line", "Rhumb line", "A line of constant compass bearing, appearing as a straight line on a Mercator chart but not the shortest distance between two points.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography", aliases: new[] { "loxodrome" });

        yield return T("lee-shore", "Lee shore", "A shoreline toward which the wind is blowing — dangerous because the wind drives a vessel toward it.",
            pillar: "geography");

        yield return T("windward-shore", "Windward shore", "A shoreline from which the wind blows — generally safe because the wind pushes vessels away from it.",
            pillar: "geography");

        yield return T("fetch", "Fetch", "The unobstructed distance over water that wind can blow to build waves; longer fetch produces larger seas.",
            pillar: "geography");

        yield return T("venturi-effect", "Venturi effect", "The acceleration of wind as it funnels through a narrow gap between islands or between mountains.",
            pillar: "geography");

        yield return T("katabatic-wind", "Katabatic wind", "A cold wind that flows downhill under the force of gravity, often off glaciers or ice caps, and can reach extreme velocities with little warning.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography", aliases: new[] { "williwaw" });

        yield return T("williwaw", "Williwaw", "A sudden, violent katabatic wind in mountainous coastal regions, especially Patagonia and Alaska.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("bora-geo", "Bora", "A strong, cold northeasterly katabatic wind in the Adriatic, funneling down through mountain passes from the Balkan interior.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("meltemi-geo", "Meltemi", "The strong dry northerly wind of the Aegean Sea in summer, blowing steadily from June through September.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography", aliases: new[] { "etesian" });

        yield return T("mistral-geo", "Mistral", "A strong, cold northwesterly wind in the Gulf of Lion and western Mediterranean, channeled down the Rhone valley.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("med-mooring", "Med mooring", "Backing a vessel stern-to against a quay with an anchor set ahead, the standard mooring technique in Mediterranean harbors.",
            pillar: "geography", aliases: new[] { "stern-to" });

        yield return T("hurricane-hole", "Hurricane hole", "A deeply protected harbor or mangrove-lined inlet where boats shelter during tropical cyclone season.",
            pillar: "geography");

        yield return T("ice-report", "Ice report", "A navigation advisory issued by coast guards or meteorological agencies showing the location and concentration of sea ice.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("pack-ice", "Pack ice", "Sea ice that is not attached to the shore, floating in large masses driven by wind and current.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("growler", "Growler", "A small piece of floating glacier ice, barely visible above the waterline and extremely dangerous to navigation.",
            rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("bergy-bit", "Bergy bit", "A piece of floating glacier ice larger than a growler but smaller than an iceberg, typically 1-5 meters above the waterline.",
            rarity: GlossaryRarity.Rare, pillar: "geography");

        yield return T("drake-passage", "Drake Passage", "The body of water between the southern tip of South America and the South Shetland Islands of Antarctica, about 500 nm wide and notorious for extreme seas.",
            pillar: "geography");

        yield return T("port-of-entry", "Port of entry", "A designated port where foreign vessels must clear customs and immigration before proceeding to other ports in a country.",
            pillar: "geography");

        yield return T("pratique", "Pratique", "Official permission granted to a vessel to conduct business in port after clearance by health authorities.",
            pron: "PRAT-eek", rarity: GlossaryRarity.Uncommon, pillar: "geography");

        yield return T("waypoint", "Waypoint", "A defined geographic position used for navigation, typically entered into a GPS or chartplotter as part of a route.",
            pillar: "geography");
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // No quizzes in this pack — the geography entries are reference
        // material rather than testable skills. Quizzes may be added
        // in a future pack.
        yield break;
    }
}
