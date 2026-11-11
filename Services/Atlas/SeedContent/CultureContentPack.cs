using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Culture and Literature content pack — the essential canon of sailing
/// books, reference works, and the modern media revolution that brought
/// cruising to a new generation.
///
/// Pillar coverage:
///   culture (sailing-literature, modern-media) — 7 entries
///
/// Total: 7 entries + 25 glossary terms.
///
/// Sources include the works themselves, publisher histories, and
/// contemporary reviews from Cruising World, Practical Sailor, and
/// Latitude 38.
/// </summary>
public class CultureContentPack : IAtlasContentPack
{
    public string PackId => "70-culture";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder C(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "culture", topic);

        //  SAILING LITERATURE

        yield return C("sailing-literature")
            .Slug("bowditch-american-practical-navigator")
            .Title("Bowditch: The American Practical Navigator")
            .Subtitle("1802 to the present — the navigator's bible")
            .Summary("The American Practical Navigator, universally known as Bowditch after its original author Nathaniel Bowditch, has been in continuous publication since 1802. Originally a corrections manual for an existing navigation text, it became the standard reference for celestial navigation, piloting, and marine meteorology, issued by the US government and carried aboard every US Navy and merchant vessel.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("culture", "literature", "navigation", "bowditch", "reference")
            .Related("chapmans-piloting-seamanship", "heavy-weather-sailing-adlard-coles")
            .Citation("The American Practical Navigator", "Nathaniel Bowditch (NGA Publication 9)", 2019)
            .Citation("Nathaniel Bowditch", "Wikipedia", null, "https://en.wikipedia.org/wiki/Nathaniel_Bowditch")
            .Body(
@"## The man

Nathaniel Bowditch (1773-1838) was a self-taught mathematician from Salem, Massachusetts. He went to sea at 21 as a ship's clerk and discovered that the standard navigation text of the era — John Hamilton Moore's 'The New Practical Navigator' — was riddled with errors. By his fifth voyage, he had found over 8,000 mistakes in Moore's tables. Rather than simply correct them, he wrote an entirely new work.

## The book

The first edition of 'The New American Practical Navigator' appeared in 1802. It covered the full range of practical navigation: coastal piloting, dead reckoning, celestial observation, compass correction, tide and current calculation, and marine meteorology. What set Bowditch apart from every competitor was the accuracy of his mathematical tables. Bowditch personally computed and verified every number — a labor of years — and the result was a book that navigators could trust with their lives.

## Government publication

In 1868, the US government purchased the copyright, and the book has been published by federal agencies ever since — first the Navy Hydrographic Office, then the Defense Mapping Agency, and now the National Geospatial-Intelligence Agency (NGA) as Publication No. 9. Each edition has been expanded and updated, and the current edition runs to over 900 pages covering celestial navigation, electronic navigation, radar, meteorology, oceanography, and mathematics.

## Why it endures

Bowditch endures because it is not a textbook — it is a reference manual designed to be used at sea, in the dark, in bad weather, by a navigator who needs a correct answer immediately. The sight reduction tables, the compass correction formulas, the weather interpretation guides, and the emergency navigation methods are all presented with the same uncompromising precision that Bowditch himself demanded in 1802.

## The nickname

Every navigator knows the book simply as 'Bowditch.' The US Navy requires it aboard every commissioned vessel. Merchant marine officers carry it for license examinations. Celestial navigators use its tables for sight reduction. Two centuries after publication, it remains the single most important navigation reference in the English language — and it is available free as a PDF from the NGA website.")
            .Build();

        yield return C("sailing-literature")
            .Slug("chapmans-piloting-seamanship")
            .Title("Chapman Piloting & Seamanship")
            .Subtitle("The American recreational boater's reference, from 1917 to the present")
            .Summary("Chapman Piloting, Seamanship and Small Boat Handling, first published by Charles F. Chapman in 1917, is the most widely sold boating reference book in America. Now past its 69th edition, it covers everything from basic boat handling and navigation to weather, safety, regulations, and electronic systems.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(6)
            .Tags("culture", "literature", "seamanship", "reference", "chapman")
            .Related("bowditch-american-practical-navigator", "nigel-calder-boatowners-manual")
            .Citation("Chapman Piloting & Seamanship", "Jonathan Eaton (ed.)", 2013, "https://www.hearst.com/publishing/hearst-home")
            .Body(
@"## Origin

Charles Frederic Chapman was a naval architect and the editor of Motor Boating magazine. In 1917, he compiled 'Piloting, Seamanship, and Small Boat Handling' — a comprehensive manual aimed at the recreational boater, not the professional mariner. The book was a departure from existing references like Bowditch, which assumed a professional audience. Chapman wrote for the weekend sailor, the powerboat enthusiast, and the coastal cruiser who needed practical knowledge presented in accessible language.

## The scope

Chapman's covers the waterfront — literally. A typical edition includes: boat types and construction, marlinspike seamanship, boat handling under power and sail, rules of the road (COLREGS and Inland), piloting and navigation, weather, tides and currents, communications, safety and emergency procedures, legal requirements, and trailering. The breadth is its strength: it is the one book that answers almost any question a recreational boater might have.

## Editions and evolution

Chapman's has been revised continuously for over a century. The early editions focused on small powerboats and basic coastal sailing. Later editions added electronics, GPS navigation, radar, AIS, and satellite communications. The 69th edition, published in 2013, runs to over 900 pages with full-color illustrations and photographs. Each edition reflects the technology and regulations of its era, making the series a chronicle of American recreational boating.

## Cultural impact

In America, 'Chapman's' occupies the same cultural niche that the RYA manuals occupy in Britain — it is the book that new boaters buy first, the book that experienced boaters keep aboard for reference, and the book that boating courses use as a text. The US Power Squadrons and the US Coast Guard Auxiliary both recommend it as core reading for their educational programs.

## Limitations

Chapman's is a generalist reference. It covers sailing but is not a sailing manual; it covers navigation but is not Bowditch; it covers weather but is not a meteorology text. For deep expertise in any single domain, sailors eventually graduate to specialized works — Bowditch for navigation, Marchaj for sail theory, Calder for boat systems. But as the one book that ties everything together for the recreational mariner, Chapman's has no equal.")
            .Build();

        yield return C("sailing-literature")
            .Slug("heavy-weather-sailing-adlard-coles")
            .Title("Heavy Weather Sailing")
            .Subtitle("The canonical reference for storm tactics at sea")
            .Summary("Heavy Weather Sailing, originally written by Adlard Coles and first published in 1967, is the definitive work on handling yachts in storms. Revised and expanded by Peter Bruce in later editions, it combines firsthand accounts of survival storms with systematic analysis of tactics: heaving-to, lying a-hull, running off, drogues, sea anchors, and the behavior of breaking waves.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("culture", "literature", "heavy-weather", "seamanship", "safety")
            .Prereqs("points-of-sail")
            .Related("bowditch-american-practical-navigator", "world-cruising-routes-jimmy-cornell", "nigel-calder-boatowners-manual")
            .Citation("Heavy Weather Sailing", "Martin Thomas & Peter Bruce (eds.)", 2022)
            .Citation("Adlard Coles", "Wikipedia", null, "https://en.wikipedia.org/wiki/Adlard_Coles")
            .Body(
@"## The origin

K. Adlard Coles was a British solicitor and offshore racing sailor who competed in the early Fastnet Races and Channel Races of the 1920s through 1960s. His book grew from a simple question: what actually works when a small yacht is caught in a storm at sea? The first edition (1967) drew on Coles's own experience in the English Channel and Bay of Biscay, supplemented by firsthand accounts from other sailors who had survived severe weather.

## The method

What set Heavy Weather Sailing apart from earlier seamanship manuals was its empirical approach. Rather than prescribing a single 'correct' technique, Coles collected dozens of storm accounts and analyzed what worked in each case. He found that the right tactic depended on the boat, the sea state, the wind strength, and the available sea room. The book presents each major technique — heaving-to, lying a-hull, running before the storm under bare poles, streaming warps or a drogue, deploying a sea anchor — with its advantages, risks, and appropriate conditions.

## The 1979 Fastnet

The 1979 Fastnet Race storm — in which 15 sailors died and 24 boats were abandoned (five of which sank) — transformed Heavy Weather Sailing from an enthusiasts' reference into essential reading for every offshore sailor. Peter Bruce, who took over editorship after Coles's death, added extensive analysis of the Fastnet disaster and its lessons: that many boats were abandoned prematurely, that crew were often killed by the act of taking to liferafts rather than by staying with the yacht, and that certain hull forms and keel types were more vulnerable to knockdown and capsize than others.

## Later editions

Peter Bruce expanded the book over six editions, adding accounts from the 1994 Queen's Birthday Storm, the 1998 Sydney-Hobart Race (six dead, 55 rescued, five boats sunk), and the growing body of research on wave dynamics, drogue and sea anchor design, and yacht stability. The 8th edition (2022), revised by Martin Thomas and Peter Bruce, includes satellite weather analysis, AIS tracking of storm encounters, and guidance on modern safety equipment.

## Core lessons

The recurring themes across every edition are:
- **No single tactic works in all conditions.** The right response depends on the boat, the crew, and the nature of the sea.
- **The most dangerous sea state is breaking waves in shallow water or against an opposing current.** Open-ocean gales, however violent, are survivable if the waves are not breaking.
- **Most yacht losses in storms result from knockdown or capsize caused by beam-on breaking waves.** Keeping the yacht's stern or quarter to the seas — by running off or using a drogue — reduces this risk.
- **Staying with the boat is almost always safer than abandoning to a liferaft.** The 1979 Fastnet proved this conclusively.

## Why it matters

Heavy Weather Sailing is the book sailors hope they never need and cannot afford not to have read. It is required reading for every RYA Yachtmaster candidate, recommended by the US Sailing Safety at Sea program, and cited in every serious discussion of offshore seamanship.")
            .Build();

        yield return C("sailing-literature")
            .Slug("world-cruising-routes-jimmy-cornell")
            .Title("World Cruising Routes")
            .Subtitle("Jimmy Cornell's ocean routing bible")
            .Summary("World Cruising Routes, first published by Jimmy Cornell in 1987, is the standard reference for planning ocean passages. It covers every major sailing route on Earth — more than 1,000 routes across all oceans — with seasonal timing, weather patterns, currents, waypoints, and port information. No serious bluewater cruiser departs without it.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Tags("culture", "literature", "routing", "passage-planning", "cornell")
            .Related("heavy-weather-sailing-adlard-coles", "bowditch-american-practical-navigator")
            .Prereqs("the-atlantic-circle")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2018)
            .Citation("Noonsite", "Cornell Sailing", null, "https://www.noonsite.com")
            .Body(
@"## The author

Jimmy Cornell is a Romanian-born British sailor who has completed three circumnavigations and organized the ARC (Atlantic Rally for Cruisers) and other ocean rallies. His first circumnavigation (1975-81) in the 36-foot sloop Doina convinced him that most cruising guides focused on harbors and anchorages but said almost nothing about the passages between them — the ocean routing, weather windows, and seasonal timing that determine whether a voyage is pleasant or perilous.

## The book

World Cruising Routes fills that gap. It is organized by ocean basin — Atlantic, Pacific, Indian, Red Sea, Mediterranean — and within each basin by route. For each route, Cornell provides: the recommended season, the typical weather and wind patterns, the expected duration, the waypoints, the hazards, the port options, and the historical context. The 8th edition (2018) covers over 1,000 routes.

## Why it matters

Before Cornell, ocean routing knowledge was scattered across pilot charts, sailing directions published by hydrographic offices, and the oral tradition of the cruising community. Cornell consolidated it into a single reference that a cruiser could open to any ocean and answer the question: when should I leave, and which way should I go?

## The companion volumes

Cornell also wrote World Cruising Handbook (port-by-port clearance procedures and regulations for every country open to visiting yachts) and World Voyage Planner (a narrative guide to planning a circumnavigation). Together with World Cruising Routes, these three books form a complete reference library for the bluewater cruiser.

## Noonsite

Cornell founded Noonsite.com, a free online resource that provides up-to-date clearance procedures, regulations, and cruising reports for every country. It is updated by cruisers in real time and has become the first port of call for any sailor planning a foreign landfall. The combination of World Cruising Routes for passage planning and Noonsite for port information is the modern standard for bluewater voyage preparation.")
            .Build();

        yield return C("sailing-literature")
            .Slug("nigel-calder-boatowners-manual")
            .Title("Nigel Calder's Boatowner's Mechanical and Electrical Manual")
            .Subtitle("The mechanical and electrical bible for cruising sailors")
            .Summary("First published in 1990, Nigel Calder's Boatowner's Mechanical and Electrical Manual is the standard reference for understanding, maintaining, and repairing the systems aboard a cruising sailboat: diesel engines, 12V and 24V electrical systems, refrigeration, watermakers, autopilots, rigging, plumbing, and steering systems.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Tags("culture", "literature", "boat-systems", "maintenance", "calder")
            .Related("chapmans-piloting-seamanship", "heavy-weather-sailing-adlard-coles")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## The problem Calder solved

A modern cruising sailboat is a floating house with a diesel engine, a 12V or 24V DC electrical system, an AC inverter, a refrigeration compressor, a watermaker, an autopilot, a wind generator, solar panels, and sometimes a generator set. When any of these systems fails offshore — and they all fail eventually — the crew must diagnose and repair the problem themselves. Before Calder, there was no single reference that covered all of these systems at the level of detail a non-engineer cruiser needed.

## The approach

Calder is an engineer and lifelong cruiser. His approach is to explain how each system works from first principles, then show how it fails, then show how to diagnose and repair the failure. He does not assume the reader has an engineering background, but he does not simplify to the point of uselessness. The result is a book that a liberal arts graduate can read from cover to cover and emerge able to bleed a diesel injector, trace a voltage drop with a multimeter, or rebuild a marine toilet.

## Scope

The 4th edition (2015) covers:
- **Diesel engines**: fuel systems, cooling, electrical, troubleshooting
- **Electrical systems**: batteries, charging, wiring, AC and DC distribution, inverters, solar, wind
- **Refrigeration**: how marine refrigeration works, maintenance, and troubleshooting
- **Watermakers**: reverse osmosis systems, maintenance, and preservation
- **Steering systems**: hydraulic, cable, and mechanical
- **Rigging**: standing and running rigging inspection and replacement
- **Plumbing**: heads, through-hulls, pumps
- **Autopilots and windvanes**: mechanical and electronic self-steering

## Cultural impact

Calder's manual is the second book most cruisers buy (the first is a cruising guide to their destination). It is the book that gets pulled out in the engine room at midnight when the alternator stops charging, at sea when the autopilot fails, or at anchor when the watermaker produces brackish water. It is stained with diesel, dog-eared at the electrical chapters, and carried aboard virtually every English-speaking cruising yacht in the world.

## The author's credibility

Calder has cruised extensively with his family aboard a series of boats, including a long-term circumnavigation. His writing reflects the practical reality of maintaining a boat far from professional help. He knows which problems are common, which repairs can be done at sea, and which failures are catastrophic. That lived experience — combined with genuine engineering competence — is why cruisers trust him with their boats.")
            .Build();

        //  MODERN MEDIA

        yield return C("modern-media")
            .Slug("sailing-youtube-generation")
            .Title("The Sailing YouTube Generation")
            .Subtitle("How video changed cruising from dream to accessible reality")
            .Summary("Beginning around 2014-2016, a wave of YouTube channels — SV Delos, Sailing La Vagabonde, Sailing Uma, Gone with the Wynns, and dozens of others — brought the cruising life to millions of viewers. For the first time, the daily reality of living aboard and crossing oceans was visible, unedited, and free. The impact on the sailing industry has been transformative.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(7)
            .Tags("culture", "modern-media", "youtube", "social-media", "cruising")
            .Related("moitessier-long-way-literature")
            .Citation("Latitude 38, 'How YouTube Changed Sailing'", "Latitude 38 Magazine", 2022)
            .Body(
@"## Before video

For most of its history, the cruising dream was transmitted through books. Slocum, Moitessier, the Pardeys, the Hiscocks, and Beth Leonard wrote about their voyages, and readers had to imagine the rest. The barrier to entry was high: you had to believe, sight unseen, that an ordinary person could buy a boat, learn to sail it, and cross an ocean. The books inspired, but they were written by exceptional people and published years after the fact.

## The YouTube revolution

Between 2014 and 2018, a handful of YouTube channels changed the equation. Brian Trautman (SV Delos) documented his decade-long circumnavigation with a rotating crew of friends, filming everything from ocean crossings to engine repairs to provisioning in remote Pacific islands. Riley Whitelum and Elayna Carausu (Sailing La Vagabonde) documented their passage from the Mediterranean to the Pacific, building an audience of over a million subscribers. Dan and Kika (Sailing Uma) showed the reality of restoring and cruising a small boat on a small budget.

## What video showed

What these channels revealed was not the polished narrative of a sailing memoir but the unedited daily reality: the engine that won't start, the anchor that drags at 3 AM, the grocery store where nothing is in English, the watermaker that breaks, the sunset that stops you mid-sentence. Viewers could see that the cruising life was not a fantasy reserved for the wealthy or the fearless — it was a real, achievable life being lived by real, ordinary people who had simply decided to go.

## The Patreon model

Many sailing YouTubers monetized through Patreon, creating a direct relationship between creator and audience. SV Delos and La Vagabonde both generated enough income from Patreon and YouTube ad revenue to fund their cruising full-time. This created a new career path — the professional sailing content creator — and attracted a wave of young sailors who saw cruising not as retirement but as a vocation.

## Impact on the industry

The sailing YouTube generation had measurable effects on the industry:
- **Charter bookings increased** as viewers wanted to experience the life themselves
- **Boat sales shifted younger** — brokers reported increased interest from buyers in their 20s and 30s
- **Sailing schools reported higher enrollment** directly attributable to YouTube discovery
- **Boat shows** began featuring YouTube creators as speakers and panelists
- **Chandleries and marine suppliers** pivoted to direct-to-consumer marketing through YouTube sponsorships

## The critics

Not everyone welcomed the change. Traditional cruisers complained that YouTube glamorized a life that was fundamentally about self-reliance and solitude. Safety advocates worried that viewers would attempt ocean passages without adequate preparation. Harbor masters in popular anchorages reported overcrowding. But the net effect was overwhelmingly positive: a new generation discovered sailing, and the cruising community grew younger, more diverse, and more connected than at any time in its history.

## The podcast ecosystem

Alongside YouTube, sailing podcasts emerged as a complementary medium: On the Wind (with Andy Schell of 59 North Sailing), Out the Gate Sailing, The Sailing Podcast, and others. Podcasts offered long-form conversation — interviews with circumnavigators, boat designers, marine surveyors, and weather routers — that YouTube's visual format could not easily replicate. Together, YouTube and podcasts created a media ecosystem that made sailing knowledge more accessible than it had ever been.")
            .Build();

        yield return C("modern-media")
            .Slug("moitessier-long-way-literature")
            .Title("The Long Way as Literature")
            .Subtitle("Why Moitessier's voyage transcends sailing writing")
            .Summary("Bernard Moitessier's The Long Way (La Longue Route, 1971) is not just the greatest sailing book ever written — it is a work of literature that stands beside Thoreau's Walden and Saint-Exupery's Wind, Sand and Stars as a meditation on the relationship between a human being and the natural world.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("culture", "literature", "moitessier", "philosophy", "golden-globe")
            .Prereqs("bernard-moitessier-the-long-way")
            .Related("bowditch-american-practical-navigator", "heavy-weather-sailing-adlard-coles")
            .Citation("The Long Way", "Bernard Moitessier", 1971)
            .Citation("A Sea Vagabond's World", "Bernard Moitessier", 1995)
            .Body(
@"## More than a sailing book

Most sailing books are structured as voyage narratives: the boat, the departure, the storms, the landfalls, the arrival. Moitessier wrote all of this — the descriptions of Joshua running before Southern Ocean gales are among the most vivid passages in maritime literature — but The Long Way is fundamentally about something else. It is about what happens to a human mind when it is alone on the ocean for months, with no schedule, no destination, and no obligations except to the boat and the sea.

## The structure

The book follows Moitessier's solo circumnavigation in the 1968-69 Golden Globe Race. The early chapters are conventional sailing narrative: departure from Plymouth, the passage south, the rounding of the Cape of Good Hope. But as the months at sea accumulate, the writing shifts. Moitessier begins to describe a state of consciousness that is part meditation, part communion with the natural world. He watches albatrosses for hours. He feels the moods of the ocean as physical sensations. He begins to lose track of the distinction between himself and the sea.

## The decision

The heart of the book is Moitessier's decision not to finish the race. As Joshua approaches the finish in England after rounding all three capes, Moitessier faces a choice: return to fame, press attention, and the chaos of civilization, or keep sailing east into the Pacific. He chooses the Pacific. The passage in which he describes this decision — 'I am continuing non-stop towards the Pacific Islands because I am happy at sea, and perhaps also to save my soul' — is one of the most famous sentences in sailing literature.

## The writing

Moitessier writes in a style that is simultaneously precise and poetic. His descriptions of yacht handling in heavy weather are as technically detailed as anything in Heavy Weather Sailing. His descriptions of the Southern Ocean landscape — the light, the clouds, the color of the water, the movement of the waves — are as lyrical as anything in Conrad or Melville. The combination is unique: no other writer has brought both technical mastery and literary sensitivity to the experience of solo ocean sailing.

## Influence

The Long Way influenced a generation of sailors to think of ocean voyaging not as an athletic achievement or a geographical conquest but as an inner journey. The book is quoted in cruising culture the way scripture is quoted in religion — not for its practical advice but for its vision of what the sailing life can mean. When modern cruisers talk about 'sailing to save my soul,' they are quoting Moitessier, whether they know it or not.

## In the canon

If a sailing library could hold only five books, most serious sailors would include: Slocum's Sailing Alone Around the World for the original solo narrative, Bowditch for navigation, Adlard Coles for heavy weather, Calder for mechanical self-sufficiency, and Moitessier for the philosophy. The Long Way is the book that answers the question that the others do not address: why do we sail?")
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

        //  LITERATURE & REFERENCE TERMS

        yield return T("log-book", "Log book", "The official record of a vessel's position, course, speed, weather, and events kept by the watch officer or skipper.",
            pillar: "culture", aliases: new[] { "ship's log", "deck log" });

        yield return T("chart-table", "Chart table", "The flat working surface below deck where the navigator plots positions and keeps charts, instruments, and references.",
            pillar: "culture");

        yield return T("pilot-book", "Pilot book", "A detailed navigational guide to a specific coast or region, with harbor plans, approach information, and local knowledge.",
            pillar: "culture", aliases: new[] { "sailing directions", "pilot" });

        yield return T("cruising-guide", "Cruising guide", "A practical handbook for a cruising region, covering anchorages, marinas, provisioning, customs, and local information.",
            pillar: "culture");

        yield return T("almanac", "Almanac", "An annual publication containing astronomical data (sun and star positions), tide tables, and navigational reference tables.",
            pillar: "culture", aliases: new[] { "nautical almanac" });

        yield return T("sight-reduction-tables", "Sight reduction tables", "Pre-computed tables used to convert celestial observations into lines of position; examples include HO 229, HO 249, and the Bowditch tables.",
            rarity: GlossaryRarity.Uncommon, pillar: "culture");

        yield return T("pilot-chart", "Pilot chart", "A monthly chart showing prevailing winds, currents, wave heights, and shipping lanes for an ocean basin; originally produced by Matthew Fontaine Maury.",
            rarity: GlossaryRarity.Uncommon, pillar: "culture");

        yield return T("notice-to-mariners", "Notice to Mariners", "A weekly publication by a national hydrographic office listing corrections to charts and other navigational publications.",
            rarity: GlossaryRarity.Uncommon, pillar: "culture", aliases: new[] { "NtM" });

        yield return T("coast-pilot", "Coast Pilot", "A publication of the US NOAA providing detailed descriptions of the coastline, harbors, and navigational hazards of US waters.",
            rarity: GlossaryRarity.Uncommon, pillar: "culture");

        yield return T("sailing-instructions", "Sailing instructions", "A document issued by a race committee detailing the courses, marks, schedule, and special rules for a particular regatta.",
            pillar: "culture", aliases: new[] { "SIs" });

        yield return T("canon-of-sailing", "Canon of sailing", "The informal list of essential sailing books that every serious sailor should read: Slocum, Moitessier, Bowditch, Adlard Coles, Calder.",
            rarity: GlossaryRarity.Uncommon, pillar: "culture");

        yield return T("cruising-narrative", "Cruising narrative", "A book-length account of a sailing voyage, combining seamanship, travel writing, and personal reflection.",
            pillar: "culture");

        yield return T("passage-notes", "Passage notes", "The navigator's written record of weather, sea state, sail changes, and events during an ocean crossing.",
            pillar: "culture");

        yield return T("vlog", "Vlog", "A video blog documenting life aboard a cruising vessel, typically published on YouTube.",
            pillar: "culture");

        yield return T("cruisers-net", "Cruisers' net", "A scheduled VHF or SSB radio broadcast in a cruising anchorage where boats share weather, safety, and social information.",
            pillar: "culture", aliases: new[] { "morning net", "radio net" });

        yield return T("sailing-podcast", "Sailing podcast", "An audio program discussing sailing topics: cruising stories, technical advice, interviews with sailors and industry figures.",
            pillar: "culture");

        yield return T("chandlery", "Chandlery", "A shop selling nautical supplies, hardware, and equipment for boats.",
            pillar: "culture", aliases: new[] { "ship chandler", "marine store" });

        yield return T("haul-out", "Haul-out", "The process of lifting a boat out of the water for maintenance, inspection, or storage.",
            pillar: "culture");

        yield return T("boatyard", "Boatyard", "A facility where boats are hauled out, stored, repaired, and maintained on land.",
            pillar: "culture");

        yield return T("anti-fouling", "Anti-fouling", "Paint applied to the hull below the waterline to prevent the growth of barnacles, algae, and other marine organisms.",
            pillar: "culture", aliases: new[] { "bottom paint" });

        yield return T("survey-culture", "Survey", "A professional inspection of a boat's condition, typically performed before purchase or for insurance purposes.",
            pillar: "culture", aliases: new[] { "marine survey" });

        yield return T("sea-trial", "Sea trial", "A test sail conducted before purchasing a boat to evaluate her performance, handling, and systems under way.",
            pillar: "culture");

        yield return T("commissioning", "Commissioning", "The process of preparing a new or newly purchased boat for service: stepping the mast, launching, tuning the rig, testing systems.",
            rarity: GlossaryRarity.Uncommon, pillar: "culture");

        yield return T("decommissioning", "Decommissioning", "The process of preparing a boat for extended storage: winterizing the engine, removing sails, draining water systems.",
            rarity: GlossaryRarity.Uncommon, pillar: "culture");

        yield return T("shake-down-cruise", "Shakedown cruise", "A short initial voyage in a new or unfamiliar boat to test systems, identify problems, and build crew familiarity.",
            pillar: "culture", aliases: new[] { "shakedown" });
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // No quizzes in this pack — the entries are cultural and literary
        // rather than skill-based. Quizzes may be added in a future pack.
        yield break;
    }
}
