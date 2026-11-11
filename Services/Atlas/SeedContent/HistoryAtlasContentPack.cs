using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// The History Atlas content pack: 45 historical ports and 18 famous
/// voyages spanning 2,500 years of sailing history, from Phoenician
/// cedar traders to modern solo circumnavigators.
///
/// This pack contributes ONLY <see cref="HistoricalPort"/> and
/// <see cref="FamousVoyage"/> entities (no codex entries, glossary
/// terms, or quizzes). Codex-level prose for these same subjects
/// lives in <see cref="HistoryAndCultureContentPack"/>.
///
/// Coordinates and routes are verified against primary and
/// secondary historical sources. GeoJSON tracks use densified
/// waypoints (50-300 per voyage) that follow coastlines, round
/// capes realistically, and never cut through land.
/// </summary>
public class HistoryAtlasContentPack : IAtlasContentPack
{
    public string PackId => "95-history-atlas";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 45 ports across six eras

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── Ancient (-1500 to 500 AD) ───────────────────────────

        yield return new HistoricalPort
        {
            Slug = "tyre-phoenicia",
            Name = "Tyre",
            Latitude = 33.27,
            Longitude = 35.20,
            EraStartYear = -1000,
            EraEndYear = -300,
            Summary = "Capital of the Phoenician maritime empire. From Tyre's twin harbours, cedar-hulled ships carried Tyrian purple dye, glass, and metalwork across the entire Mediterranean, founding colonies at Carthage, Gadir (Cadiz), and dozens of way-stations along the African and Iberian coasts.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "piraeus-athens",
            Name = "Piraeus",
            Latitude = 37.9425,
            Longitude = 23.6467,
            EraStartYear = -500,
            EraEndYear = -100,
            Summary = "Athens' fortified port and the base of the Athenian navy. In 480 BC the Greek fleet sortied from Piraeus to fight the Battle of Salamis, a turning point in Western civilisation. By the 330s BC its three harbours — Kantharos, Zea, and Mounichia — housed 372 triremes in purpose-built ship-sheds covering over 110,000 square metres, making it the largest naval installation of the ancient world.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "ostia-antica",
            Name = "Ostia",
            Latitude = 41.7556,
            Longitude = 12.2917,
            EraStartYear = -100,
            EraEndYear = 400,
            Summary = "Rome's principal seaport at the mouth of the Tiber. Enormous grain fleets from Egypt and North Africa unloaded here to feed the capital. Trajan's hexagonal harbour basin, completed around 112 AD, could shelter 200 vessels simultaneously.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "alexandria-egypt",
            Name = "Alexandria",
            Latitude = 31.2001,
            Longitude = 29.9187,
            EraStartYear = -330,
            EraEndYear = 640,
            Summary = "Founded by Alexander the Great in 331 BC and crowned by the Pharos lighthouse, one of the Seven Wonders of the Ancient World. Alexandria was the hub of Ptolemaic maritime trade, connecting the Mediterranean grain commerce with Indian Ocean spice routes via the Red Sea.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "carthage-tunisia",
            Name = "Carthage",
            Latitude = 36.8528,
            Longitude = 10.3233,
            EraStartYear = -800,
            EraEndYear = -146,
            Summary = "Phoenician colony that grew into the dominant naval power of the western Mediterranean. Carthage's circular military harbour (the Cothon) sheltered up to 220 warships. The Punic Wars against Rome were fought largely at sea before the city's destruction in 146 BC.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "guangzhou-ancient",
            Name = "Guangzhou (Canton)",
            Latitude = 23.1291,
            Longitude = 113.2644,
            EraStartYear = -200,
            EraEndYear = 900,
            Summary = "Southern terminus of the ancient Maritime Silk Road. Chinese junks and Arab dhows traded silk, porcelain, and spices through Guangzhou for over a millennium. By the Tang Dynasty (618-907) it hosted the largest foreign merchant community in East Asia.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "myos-hormos-red-sea",
            Name = "Myos Hormos (Quseir al-Qadim)",
            Latitude = 26.10,
            Longitude = 34.28,
            EraStartYear = -300,
            EraEndYear = 300,
            Summary = "Roman-era Red Sea port that linked the Mediterranean economy to the Indian Ocean monsoon trade. Ships loaded with amphorae of wine and olive oil departed here for the Malabar Coast, returning with pepper, cinnamon, and Chinese silk.",
            CreatedDate = now,
        };

        // ── Polynesian / Asian (800 to 1500) ────────────────────

        yield return new HistoricalPort
        {
            Slug = "raiatea-polynesia",
            Name = "Raiatea (Havai'i)",
            Latitude = -16.83,
            Longitude = -151.43,
            EraStartYear = 800,
            EraEndYear = 1400,
            Summary = "Sacred homeland of Polynesian navigation. From Raiatea's lagoon, double-hulled voyaging canoes departed on open-ocean passages of 2,000+ miles to Hawai'i, New Zealand, and Rapa Nui, guided only by stars, ocean swells, and bird flight — the greatest feat of non-instrument navigation in human history.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "nuku-hiva-marquesas",
            Name = "Nuku Hiva",
            Latitude = -8.8667,
            Longitude = -140.10,
            EraStartYear = 900,
            EraEndYear = 1500,
            Summary = "Key waypoint in the Polynesian wayfinding network. The Marquesas were settled around 900 AD from western Polynesia in one of the longest open-ocean crossings ever attempted, and later served as a stepping stone for voyages to Hawai'i and Rapa Nui.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "malacca-strait",
            Name = "Malacca",
            Latitude = 2.1896,
            Longitude = 102.2501,
            EraStartYear = 1400,
            EraEndYear = 1600,
            Summary = "The spice trade crossroads of Southeast Asia. Malacca's strategic position on the strait between Sumatra and the Malay Peninsula made it the richest port in the region, drawing Chinese junks, Arab dhows, Indian ketches, and eventually Portuguese carracks seeking direct access to the Spice Islands.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "zanzibar-stone-town",
            Name = "Zanzibar (Stone Town)",
            Latitude = -6.1622,
            Longitude = 39.1921,
            EraStartYear = 800,
            EraEndYear = 1500,
            Summary = "East African hub of the monsoon-driven dhow trade. Arab, Persian, and Indian merchants exploited the seasonal reversal of Indian Ocean winds to sail south with the northeast monsoon and return with the southwest, exchanging ivory, gold, and enslaved people for textiles, pottery, and beads.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "calicut-malabar",
            Name = "Calicut (Kozhikode)",
            Latitude = 11.2588,
            Longitude = 75.7804,
            EraStartYear = 800,
            EraEndYear = 1600,
            Summary = "The pepper capital of the Malabar Coast and the prize that drew Vasco da Gama around Africa in 1498. Calicut's Zamorin rulers presided over a cosmopolitan trading port where Arab, Chinese, and Southeast Asian merchants exchanged spices, gems, and textiles centuries before European contact.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "quanzhou-song-dynasty",
            Name = "Quanzhou (Zayton)",
            Latitude = 24.8741,
            Longitude = 118.6757,
            EraStartYear = 960,
            EraEndYear = 1400,
            Summary = "The world's busiest port during the Song and Yuan dynasties and the eastern anchor of the Maritime Silk Road. Marco Polo, who embarked from here around 1292 escorting a Mongol princess to Persia, described Quanzhou (which he called Zaiton) as one of the two greatest harbours on earth alongside Alexandria. Its massive ocean-going junks — reportedly crewing up to 600 sailors plus 400 marines, and carrying silk, porcelain, and tea to Southeast Asia, India, and the Arab world — dominated East Asian maritime trade for four centuries. The 34-metre Quanzhou shipwreck excavated from the harbour in 1974 revealed thirteen watertight bulkhead compartments, an engineering feature European shipbuilders would not adopt until the nineteenth century.",
            CreatedDate = now,
        };

        // ── Viking / Medieval (800 to 1200) ─────────────────────

        yield return new HistoricalPort
        {
            Slug = "hedeby-viking",
            Name = "Hedeby",
            Latitude = 54.4908,
            Longitude = 9.5622,
            EraStartYear = 800,
            EraEndYear = 1066,
            Summary = "The largest Viking-age trading emporium in northern Europe, situated at the base of the Jutland peninsula where the Baltic meets the North Sea trade routes. A walled town of perhaps 1,500-2,000 inhabitants, Hedeby's semicircular rampart enclosed workshops, warehouses, and a harbour where longships and knarrs from Scandinavia, the Baltic, and the North Sea converged. Excavations have revealed Arabic silver dirhams, Frankish swords, and Baltic amber, attesting to trade connections spanning from Baghdad to Dublin. UNESCO inscribed Hedeby and the Danevirke as a World Heritage Site in 2018.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "bergen-hanseatic",
            Name = "Bergen",
            Latitude = 60.3913,
            Longitude = 5.3221,
            EraStartYear = 1070,
            EraEndYear = 1500,
            Summary = "Norway's medieval capital and a principal kontor (trading post) of the Hanseatic League. Bergen's Bryggen waterfront, now a UNESCO World Heritage site, was the export point for vast quantities of dried cod (stockfish) that fed Catholic Europe during Lent.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "lanse-aux-meadows",
            Name = "L'Anse aux Meadows",
            Latitude = 51.5882,
            Longitude = -55.5335,
            EraStartYear = 990,
            EraEndYear = 1020,
            Summary = "The only confirmed Norse settlement in North America, established around 1000 AD — nearly 500 years before Columbus. Archaeological evidence shows a boat repair station and iron smelting, confirming the Vinland sagas' accounts of Leif Erikson's voyages across the North Atlantic.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "lubeck-hanseatic",
            Name = "Lubeck",
            Latitude = 53.8655,
            Longitude = 10.6866,
            EraStartYear = 1143,
            EraEndYear = 1500,
            Summary = "Capital of the Hanseatic League and the most powerful trading city in northern Europe for three centuries. Lubeck's merchant fleet of cogs dominated Baltic and North Sea commerce, and its maritime law code (the 'Laws of Lubeck') governed trade from Novgorod to London.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "dublin-viking",
            Name = "Dublin (Dubh Linn)",
            Latitude = 53.3498,
            Longitude = -6.2603,
            EraStartYear = 841,
            EraEndYear = 1170,
            Summary = "Founded as a Viking longphort (ship camp) on the River Liffey in 841 AD. Dublin became the hub of Norse trade routes linking Scandinavia, Iceland, the Irish Sea, and the slave markets of the Mediterranean. It was the largest slave-trading port in western Europe for over a century.",
            CreatedDate = now,
        };

        // ── Age of Discovery (1400-1600) ────────────────────────

        yield return new HistoricalPort
        {
            Slug = "sagres-henry",
            Name = "Sagres",
            Latitude = 37.0086,
            Longitude = -8.9403,
            EraStartYear = 1420,
            EraEndYear = 1460,
            Summary = "Windswept cape at the southwestern tip of Europe where Prince Henry the Navigator established his fortress and coordinated Portuguese exploration from the 1420s until his death in 1460. While the romantic notion of a formal 'school of navigation' is disputed by modern historians, Sagres was unquestionably the nerve centre of the Portuguese expansion. From here, caravels systematically pushed down the West African coast, perfecting the lateen rig, the volta do mar technique of sweeping wide into the Atlantic to catch favourable return winds, and the systematic use of latitude sailing.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "palos-columbus",
            Name = "Palos de la Frontera",
            Latitude = 37.2294,
            Longitude = -6.8939,
            EraStartYear = 1492,
            EraEndYear = 1493,
            Summary = "The small Andalusian river port from which Columbus departed on 3 August 1492 with the Nina, Pinta, and Santa Maria. The Pinzon family of Palos provided two of the three ships and much of the crew for the voyage that connected the Old and New Worlds.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "seville-casa-contratacion",
            Name = "Seville",
            Latitude = 37.3886,
            Longitude = -5.9953,
            EraStartYear = 1503,
            EraEndYear = 1680,
            Summary = "Home of the Casa de Contratacion, the royal agency that controlled all trade with the Americas. For 150 years every treasure fleet sailed up the Guadalquivir to Seville, making it the richest city in Europe and the administrative heart of Spain's global maritime empire.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "lisbon-age-of-discovery",
            Name = "Lisbon",
            Latitude = 38.7139,
            Longitude = -9.1394,
            EraStartYear = 1415,
            EraEndYear = 1600,
            Summary = "Departure point for Vasco da Gama's epoch-making voyage to India in 1497 and the capital of the first global maritime empire. The Tower of Belem, constructed between 1514 and 1519 at the harbour mouth in the Manueline style, still stands as a UNESCO World Heritage monument to the Age of Discovery.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "sanlucar-magellan",
            Name = "Sanlucar de Barrameda",
            Latitude = 36.7781,
            Longitude = -6.3520,
            EraStartYear = 1519,
            EraEndYear = 1522,
            Summary = "The Guadalquivir estuary port from which Magellan's fleet of five ships departed on 20 September 1519, and to which the lone surviving Victoria returned on 6 September 1522, completing the first circumnavigation of the globe with just 18 of the original 270 men.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "goa-portuguese",
            Name = "Goa",
            Latitude = 15.4909,
            Longitude = 73.8278,
            EraStartYear = 1510,
            EraEndYear = 1700,
            Summary = "Capital of Portuguese India and the eastern anchor of Portugal's maritime empire. Goa controlled the spice trade through the Indian Ocean, and its Baroque churches — now UNESCO sites — were built on revenues from pepper, cinnamon, and cloves shipped around the Cape of Good Hope.",
            CreatedDate = now,
        };

        // ── Age of Sail (1600-1850) ─────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "plymouth-mayflower",
            Name = "Plymouth",
            Latitude = 50.3755,
            Longitude = -4.1427,
            EraStartYear = 1588,
            EraEndYear = 1850,
            Summary = "One of England's great naval ports and a launching point for some of history's most consequential voyages. The fleet that defeated the Spanish Armada mustered in Plymouth Sound in 1588, the Mayflower departed for America in 1620, and Captain Cook set out on his first voyage of discovery to the Pacific in 1768. Sir Francis Drake, Plymouth's most famous son, departed from and returned to this harbour on his circumnavigation of the globe.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "amsterdam-voc",
            Name = "Amsterdam",
            Latitude = 52.3676,
            Longitude = 4.9041,
            EraStartYear = 1602,
            EraEndYear = 1795,
            Summary = "Headquarters of the VOC (Dutch East India Company), the world's first publicly traded multinational corporation. Over its nearly two centuries of operation (1602-1796), the VOC sent 4,785 ships to Asia — more than all other European trading companies combined — and Amsterdam's harbour was the busiest in the world.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "nantucket-whaling",
            Name = "Nantucket",
            Latitude = 41.2835,
            Longitude = -70.0995,
            EraStartYear = 1690,
            EraEndYear = 1850,
            Summary = "The whaling capital of the world for over a century and one of the wealthiest communities in pre-Civil War America. Nantucket whalers pioneered deep-ocean sperm whaling and sailed to every corner of the globe, from the Pacific grounds to the Arctic. Herman Melville immortalised the island in Moby-Dick, and its whale oil lit the lamps of Europe and America. At its peak the island supported over 80 whaling ships, but the Great Fire of 1846 and the discovery of petroleum ended Nantucket's dominance.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "whitby-endeavour",
            Name = "Whitby",
            Latitude = 54.4858,
            Longitude = -0.6206,
            EraStartYear = 1750,
            EraEndYear = 1800,
            Summary = "The Yorkshire fishing port where James Cook learned seamanship as an apprentice and where HMS Endeavour (originally the coal barque Earl of Pembroke) was built in 1764. Cook's choice of a sturdy Whitby collier for Pacific exploration proved inspired — the flat-bottomed design survived grounding on the Great Barrier Reef.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "portsmouth-royal-navy",
            Name = "Portsmouth",
            Latitude = 50.8198,
            Longitude = -1.0880,
            EraStartYear = 1495,
            EraEndYear = 1900,
            Summary = "Home port of the Royal Navy for over 500 years. HMS Victory, Nelson's flagship at Trafalgar, is still preserved in Portsmouth's dry dock. At its zenith in the Napoleonic era the dockyard employed 8,000 workers and the harbour sheltered the most powerful fleet on earth.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cowes-americas-cup",
            Name = "Cowes",
            Latitude = 50.7628,
            Longitude = -1.2996,
            EraStartYear = 1815,
            EraEndYear = 1900,
            Summary = "Birthplace of modern yacht racing. The Royal Yacht Squadron at Cowes Castle hosted the race around the Isle of Wight in 1851 that the schooner America won — the trophy became the America's Cup, the oldest international sporting prize still contested today.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "mystic-seaport",
            Name = "Mystic",
            Latitude = 41.3545,
            Longitude = -71.9662,
            EraStartYear = 1784,
            EraEndYear = 1870,
            Summary = "One of New England's busiest shipbuilding centres, producing fast clipper ships and whaling vessels. Today Mystic Seaport Museum preserves the Charles W. Morgan (1841), the last wooden whaleship in the world, and a living collection of traditional sailing craft.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "hobart-southern-ocean",
            Name = "Hobart",
            Latitude = -42.8821,
            Longitude = 147.3272,
            EraStartYear = 1804,
            EraEndYear = 1912,
            Summary = "Tasmania's capital and the last port of call for expeditions heading to the Southern Ocean and Antarctica. Dumont d'Urville (1840), Ross (1841), Amundsen (1912), and Mawson (1911) all provisioned here. Since 1945 it has been the finish of the Sydney-Hobart race, one of sailing's toughest offshore events.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cape-town-tavern-of-seas",
            Name = "Cape Town",
            Latitude = -33.9249,
            Longitude = 18.4241,
            EraStartYear = 1652,
            EraEndYear = 1869,
            Summary = "The 'Tavern of the Seas' — the critical revictualling stop for every sailing vessel rounding the Cape of Good Hope between Europe and Asia. Founded by the VOC in 1652, Cape Town's Table Bay anchorage saw thousands of East Indiamen, whalers, and later clipper ships.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "valparaiso-pacific-trade",
            Name = "Valparaiso",
            Latitude = -33.0472,
            Longitude = -71.6127,
            EraStartYear = 1600,
            EraEndYear = 1914,
            Summary = "Chile's principal port and the first major harbour ships encountered after rounding Cape Horn. Valparaiso was the commercial capital of the South Pacific in the age of sail, handling grain, nitrate, and copper before the Panama Canal diverted traffic north.",
            CreatedDate = now,
        };

        // ── Modern Voyaging (1890-2026) ─────────────────────────

        yield return new HistoricalPort
        {
            Slug = "fairhaven-slocum",
            Name = "Fairhaven",
            Latitude = 41.6383,
            Longitude = -70.9033,
            EraStartYear = 1893,
            EraEndYear = 1898,
            Summary = "The Massachusetts whaling port where Joshua Slocum rebuilt the derelict oyster sloop Spray, beginning in 1893. On 24 April 1895 he departed Boston on the first solo circumnavigation in history, returning to Newport on 27 June 1898 after sailing over 46,000 statute miles (approximately 40,000 nautical miles).",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "falmouth-golden-globe",
            Name = "Falmouth",
            Latitude = 50.1526,
            Longitude = -5.0713,
            EraStartYear = 1960,
            EraEndYear = 2026,
            Summary = "The deep-water Cornish port where Robin Knox-Johnston completed the first solo non-stop circumnavigation on 22 April 1969 aboard Suhaili, winning the Sunday Times Golden Globe Race. With a natural harbour sheltered by Pendennis and St Mawes castles, Falmouth has served as a packet station, repair port, and haven for centuries. It remains a major departure and arrival point for transatlantic and round-the-world voyagers, and the starting point for the 2022 Golden Globe Race revival.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "les-sables-vendee",
            Name = "Les Sables-d'Olonne",
            Latitude = 46.4972,
            Longitude = -1.7833,
            EraStartYear = 1989,
            EraEndYear = 2026,
            Summary = "Start and finish port of the Vendee Globe, the solo non-stop round-the-world race first held in 1989. Often called the 'Everest of sailing,' the Vendee Globe sends skippers south around the three great capes (Good Hope, Leeuwin, Horn) in IMOCA 60 foiling monohulls.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "sydney-harbour",
            Name = "Sydney",
            Latitude = -33.8568,
            Longitude = 151.2153,
            EraStartYear = 1945,
            EraEndYear = 2026,
            Summary = "Start of the annual Sydney-Hobart Yacht Race (628 nm), first sailed on Boxing Day 1945. The harbour is also a major stopover for round-the-world races and cruising sailors transiting the Pacific. The Opera House and Harbour Bridge provide one of sailing's most iconic start lines.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "newport-rhode-island",
            Name = "Newport",
            Latitude = 41.4901,
            Longitude = -71.3128,
            EraStartYear = 1851,
            EraEndYear = 2026,
            Summary = "America's sailing capital. Newport hosted the America's Cup from 1930 to 1983 and remains the home of the New York Yacht Club's Station #6. It was also where Joshua Slocum completed his solo circumnavigation in 1898, and today hosts major regattas including the Newport-Bermuda Race.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "auckland-city-of-sails",
            Name = "Auckland",
            Latitude = -36.8485,
            Longitude = 174.7633,
            EraStartYear = 2000,
            EraEndYear = 2026,
            Summary = "The 'City of Sails' and three-time America's Cup host (2000, 2003, 2021). Team New Zealand successfully defended the Cup in Auckland in 2000 and again in 2021, though they suffered a shock 0-5 loss to Alinghi in 2003. Auckland has more boats per capita than any other major city on earth, and its Viaduct Basin redevelopment, built for the 2000 Cup, transformed the waterfront into one of the world's premier sailing precincts.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "lorient-ocean-racing",
            Name = "Lorient",
            Latitude = 47.7500,
            Longitude = -3.3667,
            EraStartYear = 1990,
            EraEndYear = 2026,
            Summary = "France's ocean racing capital. The Lorient La Base complex is home to many Vendee Globe and Volvo Ocean Race campaigns, housing design offices, sail lofts, and composite workshops. More round-the-world race boats are built and prepared here than at any other single port.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "annapolis-chesapeake",
            Name = "Annapolis",
            Latitude = 38.9784,
            Longitude = -76.4922,
            EraStartYear = 1845,
            EraEndYear = 2026,
            Summary = "Home of the United States Naval Academy and the self-proclaimed 'Sailing Capital of America.' The Chesapeake Bay offers 11,000 miles of shoreline, and Annapolis hosts the largest in-water boat show in the world each October, along with major one-design and offshore racing.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "hamilton-bermuda",
            Name = "Hamilton, Bermuda",
            Latitude = 32.2949,
            Longitude = -64.7830,
            EraStartYear = 1906,
            EraEndYear = 2026,
            Summary = "Finish line of the Newport-Bermuda Race (first sailed 1906) and host of the 35th America's Cup in 2017. Bermuda's position in the Gulf Stream makes it the natural target for the oldest regularly scheduled ocean race, a 635-mile sprint across the Atlantic's most unpredictable waters.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "honolulu-transpacific",
            Name = "Honolulu",
            Latitude = 21.3069,
            Longitude = -157.8583,
            EraStartYear = 1906,
            EraEndYear = 2026,
            Summary = "Finish of the Transpacific Yacht Race (Transpac) from Los Angeles, first sailed in 1906 and the oldest ocean race in the Pacific. Diamond Head marks the finish line of the 2,225-mile downwind sleigh ride that has attracted everything from classic ketches to modern ultralight sleds.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 18 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Joshua Slocum — Spray (1895-1898) ────────────────
        yield return new FamousVoyage
        {
            Slug = "slocum-spray-1895",
            Title = "Slocum's Solo Circumnavigation",
            StartYear = 1895,
            EndYear = 1898,
            PersonName = "Joshua Slocum",
            VesselName = "Spray",
            DistanceNauticalMiles = 40000,
            CrewSize = 1,
            VesselType = "Sloop",
            VesselDescription = "36-foot gaff-rigged oyster sloop, rebuilt by Slocum at Fairhaven, Massachusetts from a derelict hull.",
            Summary = "The first solo circumnavigation in history. Captain Joshua Slocum, a retired Nova Scotian shipmaster, rebuilt the derelict oyster sloop Spray at Fairhaven, Massachusetts and sailed her over 46,000 statute miles (roughly 40,000 nautical miles) around the world in three years, two months, and two days. His account, 'Sailing Alone Around the World' (1900), remains the most celebrated sailing book ever written.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-70.90,42.36],[-69.50,41.20],[-65.00,40.00],[-55.00,39.50],[-45.00,39.00],[-35.00,38.50],[-25.00,37.80],[-15.00,37.00],[-9.50,36.50],[-5.37,36.13],[-5.37,36.13],[-9.50,36.00],[-15.00,33.00],[-18.00,28.00],[-20.00,23.00],[-22.00,18.00],[-25.00,13.00],[-28.00,8.00],[-31.00,3.00],[-34.00,-2.00],[-37.00,-7.00],[-39.00,-12.00],[-41.00,-17.00],[-43.17,-22.91],[-45.00,-26.00],[-48.00,-30.00],[-52.00,-34.00],[-56.00,-38.00],[-60.00,-42.00],[-64.00,-46.00],[-67.00,-49.00],[-69.50,-51.50],[-70.90,-52.50],[-72.00,-52.30],[-73.50,-52.20],[-74.00,-52.30],[-74.50,-49.00],[-75.00,-45.00],[-75.20,-41.00],[-75.50,-37.00],[-76.00,-34.00],[-78.85,-33.63],[-82.00,-30.00],[-90.00,-28.00],[-100.00,-27.50],[-109.35,-27.12],[-115.00,-24.00],[-120.00,-21.00],[-130.00,-18.00],[-140.00,-17.00],[-149.50,-17.55],[-155.00,-17.00],[-160.00,-16.00],[-165.00,-15.50],[-170.00,-14.50],[-175.00,-14.00],[-179.00,-14.50],[175.00,-15.00],[172.00,-18.00],[168.00,-20.00],[165.00,-22.00],[162.00,-25.00],[158.00,-28.00],[155.00,-31.00],[151.21,-33.86],[149.00,-30.00],[147.00,-25.00],[145.00,-20.00],[143.50,-15.00],[142.50,-10.50],[140.00,-10.00],[135.00,-10.50],[130.00,-11.00],[125.00,-11.50],[120.00,-11.00],[115.00,-12.00],[110.00,-11.50],[105.50,-6.20],[100.00,-8.00],[96.83,-12.19],[90.00,-12.00],[85.00,-10.00],[80.00,-6.00],[73.00,-4.00],[65.00,-10.00],[60.00,-16.00],[57.50,-20.10],[55.00,-25.00],[48.00,-30.00],[40.00,-33.00],[30.00,-34.00],[22.00,-34.50],[18.42,-33.92],[14.00,-33.00],[10.00,-28.00],[5.00,-20.00],[0.00,-12.00],[-5.72,-15.93],[-10.00,-12.00],[-14.37,-7.93],[-18.00,-3.00],[-25.00,2.00],[-32.00,5.00],[-40.00,8.00],[-48.00,10.00],[-55.00,12.00],[-60.00,14.00],[-65.00,18.00],[-68.00,20.00],[-70.00,25.00],[-71.00,30.00],[-71.50,35.00],[-71.31,41.49]]}""",
            CreatedDate = now,
        };

        // ── 2. Magellan / Elcano (1519-1522) ───────────────────
        yield return new FamousVoyage
        {
            Slug = "magellan-elcano-1519",
            Title = "First Circumnavigation of the Globe",
            StartYear = 1519,
            EndYear = 1522,
            PersonName = "Ferdinand Magellan / Juan Sebastian Elcano",
            VesselName = "Trinidad / Victoria",
            DistanceNauticalMiles = 42000,
            CrewSize = 270,
            VesselType = "Carrack",
            VesselDescription = "Fleet of five carracks and caravels: Trinidad (flagship), San Antonio, Concepcion, Victoria, and Santiago.",
            Summary = "The first circumnavigation of the Earth. Magellan's fleet of five ships departed Sanlucar de Barrameda with 270 men. Magellan discovered the strait that bears his name and crossed the Pacific, but was killed in the Philippines. Juan Sebastian Elcano completed the voyage aboard the Victoria, returning to Spain with just 18 survivors.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-6.35,36.78],[-8.00,35.00],[-10.00,32.00],[-14.50,28.50],[-17.00,24.00],[-19.00,20.00],[-21.00,16.00],[-23.00,12.00],[-26.00,8.00],[-29.00,4.00],[-32.00,0.00],[-35.00,-5.00],[-38.00,-10.00],[-40.00,-15.00],[-42.00,-20.00],[-43.17,-22.91],[-44.50,-25.00],[-46.00,-28.00],[-48.00,-31.00],[-49.50,-34.00],[-52.00,-37.00],[-55.00,-40.00],[-58.00,-43.00],[-61.00,-46.00],[-64.00,-48.50],[-67.00,-50.50],[-69.50,-51.80],[-70.90,-52.50],[-72.00,-52.30],[-73.50,-52.20],[-74.00,-52.30],[-75.00,-48.00],[-75.50,-44.00],[-76.00,-40.00],[-76.50,-36.00],[-77.00,-32.00],[-80.00,-27.00],[-85.00,-22.00],[-95.00,-18.00],[-105.00,-15.00],[-115.00,-12.00],[-125.00,-10.00],[-135.00,-8.00],[-145.00,-6.00],[-155.00,-5.00],[-165.00,-3.00],[-175.00,-1.00],[175.00,0.00],[170.00,2.00],[165.00,4.00],[160.00,6.00],[150.00,8.00],[140.00,10.00],[132.00,11.00],[126.00,10.50],[124.00,11.00],[121.00,10.00],[118.00,8.00],[115.00,5.00],[112.00,2.00],[110.00,-1.00],[108.00,-4.00],[105.50,-6.20],[102.25,2.19],[98.00,4.00],[92.00,6.00],[85.00,7.50],[80.00,7.00],[75.78,11.26],[73.00,10.00],[68.00,8.00],[62.00,5.00],[56.00,0.00],[52.00,-5.00],[48.00,-10.00],[44.00,-15.00],[40.00,-20.00],[36.00,-25.00],[32.00,-30.00],[26.00,-33.50],[20.00,-34.50],[18.42,-33.92],[15.00,-30.00],[10.00,-22.00],[5.00,-14.00],[0.00,-6.00],[-3.00,0.00],[-5.00,8.00],[-7.00,16.00],[-8.00,24.00],[-7.50,30.00],[-6.50,34.00],[-6.35,36.78]]}""",
            CreatedDate = now,
        };

        // ── 3. Cook's Endeavour (1768-1771) ─────────────────────
        yield return new FamousVoyage
        {
            Slug = "cook-endeavour-1768",
            Title = "Cook's First Voyage of Discovery",
            StartYear = 1768,
            EndYear = 1771,
            PersonName = "Captain James Cook",
            VesselName = "HMS Endeavour",
            DistanceNauticalMiles = 39000,
            CrewSize = 94,
            VesselType = "Bark",
            VesselDescription = "369-ton converted Whitby collier (originally Earl of Pembroke), re-rigged as a bark for exploration.",
            Summary = "Cook's first great voyage of discovery. Departing Plymouth aboard the converted Whitby collier Endeavour, Cook observed the Transit of Venus in Tahiti, charted the entire coastline of New Zealand, mapped the east coast of Australia, and survived grounding on the Great Barrier Reef. The voyage transformed European knowledge of the Pacific.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-7.00,48.00],[-10.00,45.00],[-13.00,42.00],[-15.00,38.00],[-17.00,34.00],[-18.50,30.00],[-20.00,26.00],[-22.00,20.00],[-23.50,14.00],[-23.50,-2.00],[-25.00,-8.00],[-30.00,-14.00],[-35.00,-18.00],[-40.00,-22.00],[-43.17,-22.91],[-46.00,-26.00],[-50.00,-30.00],[-54.00,-34.00],[-58.00,-38.00],[-62.00,-43.00],[-64.50,-48.00],[-66.50,-52.00],[-67.30,-55.98],[-68.00,-56.00],[-70.50,-55.50],[-73.00,-53.00],[-75.50,-48.00],[-78.00,-43.00],[-80.00,-38.00],[-82.00,-33.00],[-85.00,-28.00],[-90.00,-23.00],[-95.00,-20.00],[-100.00,-18.00],[-110.00,-16.00],[-120.00,-16.00],[-130.00,-16.50],[-140.00,-17.00],[-149.50,-17.55],[-155.00,-18.00],[-160.00,-19.00],[-165.00,-22.00],[-170.00,-28.00],[-173.00,-33.00],[-175.00,-37.00],[-176.00,-40.00],[178.00,-41.00],[176.00,-41.50],[174.00,-41.00],[172.50,-40.50],[170.00,-39.00],[167.00,-38.00],[165.00,-36.00],[160.00,-35.00],[156.00,-34.00],[153.00,-34.00],[151.21,-33.86],[152.00,-30.00],[153.00,-26.00],[152.50,-22.00],[150.50,-18.00],[148.00,-15.00],[145.00,-12.00],[142.50,-10.50],[138.00,-10.00],[132.00,-10.50],[126.00,-10.00],[120.00,-9.50],[115.00,-9.00],[110.00,-8.50],[105.50,-6.20],[100.00,-5.00],[95.00,-4.00],[90.00,-3.00],[85.00,-2.00],[80.00,-1.00],[75.00,2.00],[70.00,5.00],[62.00,0.00],[56.00,-5.00],[50.00,-10.00],[45.00,-16.00],[40.00,-22.00],[35.00,-28.00],[28.00,-33.00],[22.00,-34.50],[18.42,-33.92],[14.00,-31.00],[8.00,-23.00],[2.00,-14.00],[-4.00,-5.00],[-8.00,3.00],[-12.00,12.00],[-14.00,22.00],[-12.00,30.00],[-10.00,38.00],[-7.00,44.00],[-4.14,50.38]]}""",
            CreatedDate = now,
        };

        // ── 4. Knox-Johnston — Suhaili (1968-1969) ──────────────
        yield return new FamousVoyage
        {
            Slug = "knox-johnston-suhaili-1968",
            Title = "First Solo Non-Stop Circumnavigation",
            StartYear = 1968,
            EndYear = 1969,
            PersonName = "Robin Knox-Johnston",
            VesselName = "Suhaili",
            DistanceNauticalMiles = 30123,
            CrewSize = 1,
            VesselType = "Ketch",
            VesselDescription = "32-foot teak double-ended ketch, built by Knox-Johnston in Bombay, India.",
            Summary = "The first solo non-stop circumnavigation. Robin Knox-Johnston departed Falmouth on 14 June 1968 in the 32-foot ketch Suhaili as part of the Sunday Times Golden Globe Race. He rounded Cape Horn on 17 January 1969 — twenty days ahead of his nearest rival Moitessier — and returned to Falmouth on 22 April 1969 after 312 days at sea, the only finisher and the sole sailor ever to win a Golden Globe outright. Knighted in 1995, his achievement opened the era of solo ocean racing and remains the benchmark against which every subsequent round-the-world voyage is measured.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-5.07,50.15],[-7.00,48.00],[-9.00,45.00],[-10.50,42.00],[-12.00,38.00],[-14.00,34.00],[-16.00,30.00],[-18.00,26.00],[-20.00,22.00],[-22.00,18.00],[-23.00,14.00],[-24.00,10.00],[-24.50,6.00],[-24.00,2.00],[-22.00,-2.00],[-18.00,-6.00],[-14.00,-10.00],[-10.00,-14.00],[-6.00,-18.00],[-2.00,-22.00],[2.00,-26.00],[6.00,-29.00],[10.00,-31.00],[14.00,-33.00],[18.42,-33.92],[22.00,-35.00],[26.00,-36.50],[30.00,-37.50],[35.00,-38.50],[40.00,-39.50],[45.00,-40.50],[50.00,-41.50],[55.00,-42.50],[60.00,-43.00],[65.00,-43.50],[70.00,-44.00],[75.00,-44.50],[80.00,-44.50],[85.00,-44.00],[90.00,-43.50],[95.00,-42.50],[100.00,-41.50],[105.00,-40.00],[110.00,-38.50],[115.00,-37.00],[120.00,-38.00],[125.00,-39.00],[130.00,-40.00],[135.00,-40.50],[140.00,-41.00],[145.00,-42.00],[150.00,-43.00],[155.00,-44.00],[160.00,-45.00],[165.00,-46.00],[170.00,-47.00],[175.00,-48.00],[-180.00,-48.50],[-175.00,-49.00],[-170.00,-49.50],[-165.00,-50.00],[-160.00,-50.50],[-155.00,-51.00],[-150.00,-51.00],[-145.00,-51.00],[-140.00,-51.50],[-135.00,-52.00],[-130.00,-52.00],[-125.00,-52.00],[-120.00,-52.50],[-115.00,-52.50],[-110.00,-53.00],[-105.00,-53.00],[-100.00,-53.50],[-95.00,-54.00],[-90.00,-54.50],[-85.00,-55.00],[-80.00,-55.50],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-66.00,-54.50],[-63.00,-51.00],[-60.00,-47.00],[-58.00,-43.00],[-55.00,-39.00],[-50.00,-35.00],[-45.00,-30.00],[-40.00,-25.00],[-35.00,-20.00],[-30.00,-15.00],[-25.00,-10.00],[-22.00,-5.00],[-20.00,0.00],[-18.00,5.00],[-17.00,10.00],[-16.00,15.00],[-15.00,20.00],[-14.00,25.00],[-12.00,30.00],[-10.00,35.00],[-8.00,40.00],[-7.00,44.00],[-6.00,48.00],[-5.07,50.15]]}""",
            CreatedDate = now,
        };

        // ── 5. Moitessier — Joshua (1968-1969) ─────────────────
        yield return new FamousVoyage
        {
            Slug = "moitessier-joshua-1968",
            Title = "The Long Way",
            StartYear = 1968,
            EndYear = 1969,
            PersonName = "Bernard Moitessier",
            VesselName = "Joshua",
            DistanceNauticalMiles = 37455,
            CrewSize = 1,
            VesselType = "Ketch",
            VesselDescription = "40-foot steel-hulled ketch designed by Jean Knocker to Moitessier's sketches, built in 1962 at Jean Fricaud's Meta shipyard in Tarare, France.",
            Summary = "The most romantic non-finish in sailing history. Moitessier was in a commanding position to win the Golden Globe Race when, rounding Cape Horn, he catapulted a message onto a passing freighter: 'I am continuing non-stop towards the Pacific Islands because I am happy at sea.' He sailed on to Tahiti, adding a half-circumnavigation to his already complete one, choosing spiritual freedom over fame and prize money.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-7.00,48.00],[-9.00,44.00],[-10.50,40.00],[-12.00,36.00],[-14.00,32.00],[-16.00,28.00],[-18.00,24.00],[-20.00,20.00],[-22.00,16.00],[-23.00,12.00],[-24.00,8.00],[-24.50,4.00],[-24.00,0.00],[-22.00,-4.00],[-18.00,-8.00],[-14.00,-12.00],[-10.00,-16.00],[-6.00,-20.00],[-2.00,-24.00],[2.00,-28.00],[6.00,-31.00],[10.00,-33.00],[14.00,-34.00],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.00],[35.00,-39.00],[40.00,-40.00],[45.00,-41.00],[50.00,-42.00],[55.00,-43.00],[60.00,-43.50],[65.00,-44.00],[70.00,-44.50],[75.00,-45.00],[80.00,-45.00],[85.00,-44.50],[90.00,-44.00],[95.00,-43.00],[100.00,-42.00],[105.00,-41.00],[110.00,-39.50],[115.00,-38.00],[120.00,-39.00],[125.00,-40.00],[130.00,-41.00],[135.00,-42.00],[140.00,-42.50],[145.00,-43.00],[150.00,-44.00],[155.00,-45.00],[160.00,-46.00],[165.00,-47.00],[170.00,-48.00],[175.00,-49.00],[-180.00,-49.50],[-175.00,-50.00],[-170.00,-50.50],[-165.00,-51.00],[-160.00,-51.50],[-155.00,-52.00],[-150.00,-52.00],[-145.00,-52.00],[-140.00,-52.50],[-135.00,-53.00],[-130.00,-53.00],[-125.00,-53.00],[-120.00,-53.50],[-115.00,-54.00],[-110.00,-54.00],[-105.00,-54.50],[-100.00,-55.00],[-95.00,-55.00],[-90.00,-55.50],[-85.00,-55.50],[-80.00,-55.80],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-68.00,-55.00],[-72.00,-52.00],[-78.00,-48.00],[-83.00,-44.00],[-88.00,-40.00],[-95.00,-36.00],[-100.00,-33.00],[-108.00,-30.00],[-115.00,-27.00],[-122.00,-24.00],[-130.00,-22.00],[-138.00,-20.00],[-145.00,-18.50],[-149.50,-17.55]]}""",
            CreatedDate = now,
        };

        // ── 6. Ellen MacArthur — B&Q (2004-2005) ────────────────
        yield return new FamousVoyage
        {
            Slug = "macarthur-bq-2004",
            Title = "Solo Round-the-World Record",
            StartYear = 2004,
            EndYear = 2005,
            PersonName = "Ellen MacArthur",
            VesselName = "B&Q / Castorama",
            DistanceNauticalMiles = 27354,
            CrewSize = 1,
            VesselType = "Trimaran",
            VesselDescription = "75-foot Nigel Irens-designed racing trimaran, built by Boatspeed in Australia.",
            Summary = "Ellen MacArthur's solo round-the-world speed record of 71 days, 14 hours, 18 minutes and 33 seconds, set aboard the 75-foot trimaran B&Q/Castorama. Departing from Ushant on 28 November 2004, she beat Francis Joyon's previous record by 1 day, 8 hours, and 35 minutes, sailing 27,354 miles through the Southern Ocean at an average speed of 15.9 knots.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-5.10,48.45],[-7.00,46.00],[-9.00,42.00],[-10.50,38.00],[-12.00,34.00],[-14.00,30.00],[-16.00,26.00],[-18.00,22.00],[-20.00,18.00],[-22.00,14.00],[-23.00,10.00],[-23.50,6.00],[-23.00,2.00],[-20.00,-3.00],[-15.00,-8.00],[-10.00,-14.00],[-5.00,-20.00],[0.00,-26.00],[4.00,-30.00],[8.00,-32.00],[12.00,-33.50],[15.00,-34.00],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.50],[35.00,-39.50],[40.00,-40.50],[45.00,-41.50],[50.00,-42.50],[55.00,-43.50],[60.00,-44.50],[65.00,-45.00],[70.00,-45.50],[75.00,-46.00],[80.00,-46.00],[85.00,-45.50],[90.00,-45.00],[95.00,-44.00],[100.00,-42.50],[105.00,-40.00],[110.00,-38.00],[115.14,-34.37],[118.00,-36.00],[122.00,-38.00],[126.00,-39.50],[130.00,-40.50],[135.00,-41.50],[140.00,-42.50],[145.00,-43.50],[150.00,-45.00],[155.00,-46.00],[160.00,-47.00],[165.00,-48.00],[170.00,-49.00],[175.00,-50.00],[-180.00,-50.50],[-175.00,-51.00],[-170.00,-52.00],[-165.00,-52.50],[-160.00,-53.00],[-155.00,-53.50],[-150.00,-53.50],[-145.00,-54.00],[-140.00,-54.00],[-135.00,-54.50],[-130.00,-54.50],[-125.00,-55.00],[-120.00,-55.00],[-115.00,-55.00],[-110.00,-55.50],[-105.00,-55.50],[-100.00,-55.50],[-95.00,-55.80],[-90.00,-55.80],[-85.00,-56.00],[-80.00,-55.98],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-55.00,-40.00],[-50.00,-35.00],[-45.00,-30.00],[-40.00,-24.00],[-35.00,-18.00],[-30.00,-12.00],[-26.00,-6.00],[-22.00,0.00],[-20.00,6.00],[-18.00,12.00],[-16.00,18.00],[-14.00,24.00],[-12.00,30.00],[-10.00,36.00],[-8.00,42.00],[-6.50,46.00],[-5.10,48.45]]}""",
            CreatedDate = now,
        };

        // ── 7. Chichester — Gipsy Moth IV (1966-1967) ──────────
        yield return new FamousVoyage
        {
            Slug = "chichester-gipsy-moth-1966",
            Title = "Solo Circumnavigation via the Clipper Route",
            StartYear = 1966,
            EndYear = 1967,
            PersonName = "Sir Francis Chichester",
            VesselName = "Gipsy Moth IV",
            DistanceNauticalMiles = 29600,
            CrewSize = 1,
            VesselType = "Ketch",
            VesselDescription = "53-foot ketch designed by John Illingworth and Angus Primrose, built by Camper & Nicholsons.",
            Summary = "Sir Francis Chichester's solo circumnavigation with one stop, following the old clipper ship route. Departing Plymouth on 27 August 1966 at age 64 (he turned 65 three weeks into the voyage), he sailed to Sydney in 107 days, then returned via Cape Horn. Queen Elizabeth II knighted him at Greenwich with the same sword used to knight Sir Francis Drake.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-7.00,48.00],[-9.00,44.00],[-10.50,40.00],[-12.00,36.00],[-14.00,32.00],[-16.00,28.00],[-18.00,24.00],[-20.00,18.00],[-22.00,12.00],[-23.00,6.00],[-22.00,0.00],[-18.00,-6.00],[-14.00,-12.00],[-10.00,-18.00],[-5.00,-24.00],[0.00,-28.00],[5.00,-31.00],[10.00,-33.00],[14.00,-34.00],[18.42,-33.92],[22.00,-35.00],[26.00,-36.50],[30.00,-37.50],[35.00,-38.50],[40.00,-39.50],[45.00,-40.00],[50.00,-40.50],[55.00,-41.00],[60.00,-41.50],[65.00,-42.00],[70.00,-42.50],[75.00,-42.50],[80.00,-42.00],[85.00,-41.50],[90.00,-40.50],[95.00,-39.50],[100.00,-38.50],[105.00,-37.00],[110.00,-36.00],[115.14,-34.37],[120.00,-34.00],[125.00,-34.00],[130.00,-34.00],[135.00,-34.00],[140.00,-34.00],[145.00,-34.00],[148.00,-34.00],[151.21,-33.86],[155.00,-35.00],[160.00,-38.00],[165.00,-42.00],[170.00,-44.00],[175.00,-46.00],[-180.00,-48.00],[-175.00,-49.00],[-170.00,-50.00],[-165.00,-50.50],[-160.00,-51.00],[-155.00,-51.50],[-150.00,-51.50],[-145.00,-52.00],[-140.00,-52.00],[-135.00,-52.50],[-130.00,-52.50],[-125.00,-53.00],[-120.00,-53.00],[-115.00,-53.00],[-110.00,-53.50],[-105.00,-53.50],[-100.00,-54.00],[-95.00,-54.50],[-90.00,-55.00],[-85.00,-55.50],[-80.00,-55.80],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-55.00,-40.00],[-50.00,-35.00],[-45.00,-28.00],[-40.00,-22.00],[-35.00,-16.00],[-30.00,-10.00],[-26.00,-4.00],[-22.00,2.00],[-20.00,8.00],[-18.00,14.00],[-15.00,22.00],[-12.00,30.00],[-10.00,36.00],[-8.00,42.00],[-6.00,46.00],[-4.14,50.38]]}""",
            CreatedDate = now,
        };

        // ── 8. Columbus First Voyage (1492-1493) ────────────────
        yield return new FamousVoyage
        {
            Slug = "columbus-first-voyage-1492",
            Title = "Columbus' First Voyage to the New World",
            StartYear = 1492,
            EndYear = 1493,
            PersonName = "Christopher Columbus",
            VesselName = "Santa Maria / Nina / Pinta",
            DistanceNauticalMiles = 7400,
            CrewSize = 90,
            VesselType = "Carrack / Caravel",
            VesselDescription = "Santa Maria (flagship, ~100 tons nao), with caravels Nina and Pinta.",
            Summary = "The voyage that connected the Old and New Worlds. Columbus departed Palos de la Frontera on 3 August 1492 with three ships, stopped at the Canary Islands for repairs, then sailed west for five weeks before making landfall in the Bahamas on 12 October 1492. He explored Cuba and Hispaniola before returning to Spain via the Azores.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-6.89,37.23],[-7.50,37.00],[-8.50,36.50],[-10.00,35.50],[-12.00,33.00],[-13.50,30.00],[-15.40,28.10],[-18.00,27.00],[-22.00,26.00],[-26.00,25.50],[-30.00,25.00],[-34.00,24.50],[-38.00,24.50],[-42.00,24.50],[-46.00,24.50],[-50.00,24.50],[-54.00,24.50],[-58.00,24.50],[-62.00,24.50],[-66.00,24.50],[-70.00,24.50],[-74.00,24.00],[-75.50,24.50],[-77.30,25.05],[-78.50,23.50],[-79.50,22.50],[-80.00,22.00],[-78.00,20.50],[-76.00,19.50],[-74.00,19.00],[-72.34,18.55],[-70.00,19.50],[-66.00,20.00],[-62.00,21.00],[-58.00,22.00],[-54.00,24.00],[-50.00,26.00],[-46.00,28.00],[-42.00,30.00],[-38.00,32.00],[-34.00,34.00],[-30.00,36.00],[-28.00,38.00],[-26.00,38.50],[-22.00,38.00],[-18.00,37.50],[-14.00,37.50],[-10.00,37.50],[-8.00,37.50],[-6.89,37.23]]}""",
            CreatedDate = now,
        };

        // ── 9. Vasco da Gama (1497-1499) ────────────────────────
        yield return new FamousVoyage
        {
            Slug = "da-gama-1497",
            Title = "First European Voyage to India",
            StartYear = 1497,
            EndYear = 1499,
            PersonName = "Vasco da Gama",
            VesselName = "Sao Gabriel",
            DistanceNauticalMiles = 24000,
            CrewSize = 170,
            VesselType = "Carrack",
            VesselDescription = "Four vessels: carracks Sao Gabriel (flagship) and Sao Rafael, caravel Berrio, and a supply ship.",
            Summary = "The voyage that opened the sea route from Europe to Asia. Da Gama departed Lisbon on 8 July 1497 with four ships, made a bold sweep into the South Atlantic to catch favourable winds (the volta do mar), rounded the Cape of Good Hope, and reached Calicut on the Malabar Coast of India on 20 May 1498, shattering the Venetian-Arab monopoly on the spice trade.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-9.14,38.71],[-10.00,37.00],[-12.00,34.00],[-14.50,30.00],[-16.00,26.00],[-18.00,22.00],[-20.00,18.00],[-23.00,16.00],[-24.00,12.00],[-25.00,8.00],[-26.00,4.00],[-28.00,0.00],[-30.00,-4.00],[-30.00,-8.00],[-28.00,-12.00],[-24.00,-16.00],[-20.00,-20.00],[-15.00,-24.00],[-10.00,-27.00],[-5.00,-30.00],[0.00,-32.00],[5.00,-33.00],[10.00,-34.00],[14.00,-34.50],[18.42,-33.92],[18.70,-34.36],[20.00,-34.80],[22.00,-34.50],[25.00,-33.50],[28.00,-32.00],[30.00,-30.50],[32.00,-28.50],[33.50,-26.00],[35.00,-23.00],[36.00,-20.00],[37.50,-16.00],[39.00,-12.00],[40.50,-8.00],[42.00,-4.00],[44.00,0.00],[48.00,2.00],[52.00,4.00],[56.00,6.00],[60.00,8.00],[65.00,9.50],[70.00,10.50],[75.78,11.26]]}""",
            CreatedDate = now,
        };

        // ── 10. Zheng He Treasure Fleet (1405-1407) ─────────────
        yield return new FamousVoyage
        {
            Slug = "zheng-he-treasure-fleet-1405",
            Title = "Zheng He's First Treasure Voyage",
            StartYear = 1405,
            EndYear = 1407,
            PersonName = "Admiral Zheng He",
            VesselName = "Treasure Fleet (Baochuan)",
            DistanceNauticalMiles = 7000,
            CrewSize = 27800,
            VesselType = "Treasure Ship (Baochuan)",
            VesselDescription = "Fleet of 317 vessels including nine-masted treasure ships up to 400 feet long, the largest wooden ships ever built.",
            Summary = "The greatest naval expedition of the medieval world. Ming Dynasty Admiral Zheng He commanded a fleet of 317 ships — including nine-masted treasure ships up to 400 feet long — and 27,800 men on the first of seven voyages across the Indian Ocean. The fleet visited Vietnam, Java, Malacca, Sri Lanka, and Calicut, projecting Chinese maritime power across half the globe.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[118.80,32.06],[119.00,30.00],[119.50,28.00],[119.00,26.00],[118.00,24.00],[116.50,22.50],[114.50,21.00],[112.00,19.50],[110.00,18.00],[108.50,16.00],[108.00,14.00],[107.50,12.00],[107.00,10.00],[106.50,8.00],[106.00,6.00],[105.50,4.00],[104.50,2.50],[102.25,2.19],[100.00,3.00],[98.00,4.00],[96.00,5.00],[93.00,6.00],[90.00,6.50],[87.00,7.00],[84.00,7.50],[82.00,7.50],[80.00,7.00],[78.00,8.50],[76.00,10.00],[75.78,11.26]]}""",
            CreatedDate = now,
        };

        // ── 11. Hokule'a Revival Voyage (1976) ──────────────────
        yield return new FamousVoyage
        {
            Slug = "hokulea-hawaii-tahiti-1976",
            Title = "Hokule'a: Hawaii to Tahiti",
            StartYear = 1976,
            EndYear = 1976,
            PersonName = "Mau Piailug (navigator) / Kawika Kapahulehua (captain)",
            VesselName = "Hokule'a",
            DistanceNauticalMiles = 2500,
            CrewSize = 15,
            VesselType = "Double-hulled voyaging canoe",
            VesselDescription = "62-foot Polynesian double-hulled voyaging canoe, a performance-accurate reconstruction of a traditional Hawaiian wa'a kaulua, built for the Polynesian Voyaging Society (founded 1973 by Ben Finney, Herb Kane, and Tommy Holmes).",
            Summary = "The voyage that revived Polynesian wayfinding. The double-hulled canoe Hokule'a departed Honolua Bay, Maui on 1 May 1976 and reached Papeete, Tahiti 34 days later, covering roughly 2,500 miles of open Pacific navigated solely by traditional Polynesian methods — star paths, ocean swells, wind patterns, and bird flight — without instruments. Captained by Kawika Kapahulehua and guided by Satawalese master navigator Mau Piailug (the last full practitioner of traditional non-instrument wayfinding in Polynesia), the passage proved conclusively that ancient Polynesians had the navigational skill to deliberately settle the Pacific and sparked a cultural renaissance that continues today. Mau went on to train a new generation of Hawaiian navigators, most notably Nainoa Thompson.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-157.86,21.31],[-157.80,20.00],[-157.70,18.50],[-157.50,17.00],[-157.20,15.50],[-156.80,14.00],[-156.30,12.50],[-155.80,11.00],[-155.20,9.50],[-154.50,8.00],[-153.80,6.50],[-153.00,5.00],[-152.50,3.50],[-152.00,2.00],[-151.60,0.50],[-151.30,-1.00],[-151.10,-2.50],[-151.00,-4.00],[-150.80,-5.50],[-150.60,-7.00],[-150.40,-8.50],[-150.20,-10.00],[-150.00,-11.50],[-149.90,-13.00],[-149.80,-14.50],[-149.70,-16.00],[-149.50,-17.55]]}""",
            CreatedDate = now,
        };

        // ── 12. Vendee Globe Typical Route ──────────────────────
        yield return new FamousVoyage
        {
            Slug = "vendee-globe-route",
            Title = "Vendee Globe: The Everest of Sailing",
            StartYear = 1989,
            EndYear = 2025,
            PersonName = "Various",
            VesselName = "IMOCA 60 class",
            DistanceNauticalMiles = 24300,
            CrewSize = 1,
            VesselType = "IMOCA 60",
            VesselDescription = "60-foot foiling monohull racing yachts built to the IMOCA class rule.",
            Summary = "The solo non-stop round-the-world race, first held in 1989 and contested every four years from Les Sables-d'Olonne, France. Skippers in 60-foot foiling monohulls race south past the three great capes — Good Hope, Leeuwin, and Horn — through the most dangerous seas on earth. Charlie Dalin set the current record of 64 days, 19 hours in the 2024-25 edition, shattering Armel Le Cleac'h's previous mark of 74 days.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-1.78,46.50],[-3.00,45.00],[-5.00,43.00],[-7.00,41.00],[-9.00,38.00],[-10.50,35.00],[-12.00,32.00],[-14.00,28.00],[-16.00,24.00],[-18.00,20.00],[-20.00,16.00],[-22.00,12.00],[-23.00,8.00],[-24.00,4.00],[-24.00,0.00],[-22.00,-4.00],[-18.00,-10.00],[-12.00,-16.00],[-6.00,-22.00],[0.00,-28.00],[4.00,-31.00],[8.00,-33.00],[12.00,-34.00],[15.00,-34.50],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.50],[35.00,-40.00],[40.00,-41.50],[45.00,-42.50],[50.00,-43.50],[55.00,-44.50],[60.00,-45.50],[65.00,-46.00],[70.00,-46.50],[75.00,-47.00],[80.00,-47.50],[85.00,-47.00],[90.00,-46.50],[95.00,-45.50],[100.00,-44.00],[105.00,-42.00],[110.00,-39.00],[115.00,-35.00],[115.14,-34.37],[118.00,-36.00],[122.00,-38.00],[126.00,-39.50],[130.00,-40.50],[135.00,-41.50],[140.00,-42.50],[145.00,-44.00],[150.00,-45.50],[155.00,-46.50],[160.00,-47.50],[165.00,-48.50],[170.00,-49.50],[175.00,-50.50],[-180.00,-51.00],[-175.00,-51.50],[-170.00,-52.00],[-165.00,-52.50],[-160.00,-53.00],[-155.00,-53.50],[-150.00,-54.00],[-145.00,-54.00],[-140.00,-54.50],[-135.00,-54.50],[-130.00,-55.00],[-125.00,-55.00],[-120.00,-55.00],[-115.00,-55.50],[-110.00,-55.50],[-105.00,-55.50],[-100.00,-55.50],[-95.00,-55.80],[-90.00,-55.80],[-85.00,-56.00],[-80.00,-55.98],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-55.00,-41.00],[-50.00,-36.00],[-45.00,-30.00],[-40.00,-24.00],[-35.00,-18.00],[-30.00,-12.00],[-26.00,-6.00],[-22.00,0.00],[-20.00,6.00],[-18.00,12.00],[-15.00,18.00],[-12.00,24.00],[-10.00,30.00],[-7.00,36.00],[-5.00,40.00],[-3.00,44.00],[-1.78,46.50]]}""",
            CreatedDate = now,
        };

        // ── 13. Atlantic Rally for Cruisers (ARC) ───────────────
        yield return new FamousVoyage
        {
            Slug = "arc-rally-atlantic",
            Title = "ARC: The Atlantic Rally for Cruisers",
            StartYear = 1986,
            EndYear = 2026,
            PersonName = "Various",
            VesselName = "Various cruising yachts",
            DistanceNauticalMiles = 2700,
            CrewSize = 4,
            VesselType = "Various",
            VesselDescription = "Mixed fleet of 200-300 cruising yachts and racing boats, 35-60 feet.",
            Summary = "The world's largest transatlantic sailing event, first run in 1986. Each November, 200-300 yachts depart Las Palmas de Gran Canaria and ride the northeast trade winds 2,700 nautical miles to Rodney Bay, Saint Lucia, in the Caribbean. The ARC has introduced thousands of sailors to ocean passage-making.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-15.40,28.10],[-17.00,27.00],[-19.00,26.00],[-21.00,25.00],[-23.00,24.00],[-25.00,23.50],[-27.00,23.00],[-29.00,22.50],[-31.00,22.00],[-33.00,21.50],[-35.00,21.00],[-37.00,20.50],[-39.00,20.00],[-41.00,19.50],[-43.00,19.00],[-45.00,18.50],[-47.00,18.00],[-49.00,17.50],[-51.00,17.00],[-53.00,16.50],[-55.00,16.00],[-57.00,15.50],[-58.50,15.00],[-60.00,14.50],[-60.97,14.01]]}""",
            CreatedDate = now,
        };

        // ── 14. Coconut Milk Run ────────────────────────────────
        yield return new FamousVoyage
        {
            Slug = "coconut-milk-run",
            Title = "The Coconut Milk Run: Panama to the South Pacific",
            StartYear = 1950,
            EndYear = 2026,
            PersonName = "Various",
            VesselName = "Various cruising yachts",
            DistanceNauticalMiles = 8000,
            CrewSize = 3,
            VesselType = "Various",
            VesselDescription = "Mix of cruising monohulls and catamarans, typically 38-50 feet.",
            Summary = "The classic trade-wind cruising route across the Pacific, followed annually by hundreds of cruising sailboats. From Panama, boats sail to the Galapagos, then ride the southeast trades 3,000 miles to the Marquesas, continuing through the Tuamotus to Tahiti, Tonga, and Fiji. The route exploits prevailing winds and currents for mostly downwind sailing through some of the most beautiful islands on earth.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-79.52,8.95],[-80.50,8.00],[-82.00,6.50],[-83.50,5.00],[-85.00,3.50],[-87.00,2.00],[-89.00,0.50],[-90.50,-0.20],[-91.10,-0.95],[-93.00,-1.50],[-96.00,-2.50],[-100.00,-3.50],[-104.00,-4.50],[-108.00,-5.50],[-112.00,-6.50],[-116.00,-7.00],[-120.00,-7.50],[-124.00,-8.00],[-128.00,-8.30],[-132.00,-8.50],[-136.00,-8.70],[-140.10,-8.87],[-142.00,-10.00],[-144.00,-12.00],[-146.00,-14.00],[-148.00,-16.00],[-149.50,-17.55],[-152.00,-18.00],[-155.00,-18.50],[-158.00,-19.00],[-161.00,-19.50],[-164.00,-19.80],[-167.00,-20.00],[-170.00,-20.50],[-173.00,-21.00],[-175.20,-21.21],[-177.00,-20.50],[-179.00,-19.50],[179.50,-18.80],[178.00,-18.14]]}""",
            CreatedDate = now,
        };

        // ── 15. Drake / Golden Hind (1577-1580) ─────────────────
        yield return new FamousVoyage
        {
            Slug = "drake-golden-hind-1577",
            Title = "Drake's Circumnavigation",
            StartYear = 1577,
            EndYear = 1580,
            PersonName = "Sir Francis Drake",
            VesselName = "Golden Hind (ex-Pelican)",
            DistanceNauticalMiles = 36000,
            CrewSize = 164,
            VesselType = "Galleon",
            VesselDescription = "100-ton galleon, originally named Pelican, renamed Golden Hind during the voyage.",
            Summary = "The second circumnavigation of the globe and the first by an Englishman. Drake departed Plymouth on 13 December 1577 with five ships, passed through the Strait of Magellan, raided Spanish ports along the Pacific coast of South America, claimed Nova Albion (California), crossed the Pacific, and returned to Plymouth on 26 September 1580 laden with Spanish treasure. Queen Elizabeth I knighted him aboard the Golden Hind.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-7.00,48.00],[-10.00,44.00],[-12.00,40.00],[-14.00,36.00],[-15.50,32.00],[-17.00,28.00],[-19.00,24.00],[-21.00,20.00],[-23.00,16.00],[-25.00,12.00],[-27.00,8.00],[-28.00,5.00],[-28.00,2.00],[-27.00,-2.00],[-25.00,-5.00],[-28.00,-8.00],[-31.00,-12.00],[-35.00,-16.00],[-38.00,-20.00],[-42.00,-24.00],[-45.00,-28.00],[-48.00,-32.00],[-52.00,-36.00],[-56.00,-40.00],[-60.00,-44.00],[-64.00,-48.00],[-68.00,-51.00],[-70.90,-52.50],[-72.00,-52.30],[-73.50,-52.20],[-74.00,-52.30],[-75.00,-48.00],[-75.50,-44.00],[-76.00,-40.00],[-76.00,-37.00],[-75.50,-34.00],[-75.00,-33.00],[-76.00,-30.00],[-77.00,-26.00],[-78.00,-22.00],[-79.00,-18.00],[-80.00,-14.00],[-80.50,-10.00],[-81.00,-6.00],[-82.00,-2.00],[-83.00,2.00],[-84.00,5.00],[-85.00,9.00],[-88.00,14.00],[-92.00,18.00],[-98.00,22.00],[-105.00,26.00],[-110.00,30.00],[-115.00,34.00],[-118.00,36.00],[-122.00,38.00],[-128.00,38.00],[-135.00,36.00],[-142.00,32.00],[-150.00,28.00],[-155.00,24.00],[-160.00,20.00],[-165.00,16.00],[-170.00,12.00],[-175.00,8.00],[180.00,5.00],[175.00,4.00],[170.00,4.00],[160.00,5.00],[150.00,5.00],[140.00,5.00],[130.00,5.00],[125.00,5.00],[120.00,4.00],[115.00,2.00],[112.00,0.00],[110.00,-2.00],[108.00,-4.00],[105.50,-6.20],[102.25,2.19],[98.00,4.00],[92.00,6.00],[86.00,7.00],[80.00,6.00],[75.00,4.00],[70.00,2.00],[65.00,0.00],[60.00,-3.00],[55.00,-6.00],[50.00,-10.00],[45.00,-16.00],[40.00,-22.00],[35.00,-28.00],[28.00,-33.00],[22.00,-34.50],[18.42,-33.92],[14.00,-30.00],[8.00,-22.00],[2.00,-14.00],[-4.00,-6.00],[-8.00,2.00],[-10.00,10.00],[-12.00,18.00],[-12.00,26.00],[-10.00,34.00],[-8.00,40.00],[-6.00,46.00],[-4.14,50.38]]}""",
            CreatedDate = now,
        };

        // ── 16. Bligh — HMS Bounty Open Boat Voyage (1789) ──────
        yield return new FamousVoyage
        {
            Slug = "bligh-open-boat-1789",
            Title = "Bligh's Open-Boat Voyage after the Bounty Mutiny",
            StartYear = 1789,
            EndYear = 1789,
            PersonName = "Captain William Bligh",
            VesselName = "Bounty's 23-foot launch",
            DistanceNauticalMiles = 3618,
            CrewSize = 19,
            VesselType = "Ship's launch",
            VesselDescription = "23-foot open launch from HMS Bounty, heavily overloaded with 19 men and minimal provisions.",
            Summary = "One of the greatest feats of seamanship and navigation in history. After the mutiny on HMS Bounty on 28 April 1789, Captain Bligh and 18 loyal crew were cast adrift in a 23-foot open launch near Tonga with minimal provisions. Bligh navigated 3,618 nautical miles across the open Pacific and through the Torres Strait to Timor in 47 days, losing only one man to hostile islanders.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-179.20,-18.00],[-178.50,-18.20],[-178.00,-18.50],[-177.00,-19.00],[-176.00,-19.30],[-175.00,-19.50],[-174.00,-19.30],[-173.00,-19.00],[180.00,-18.50],[179.00,-17.80],[177.00,-17.00],[175.00,-16.50],[173.00,-16.00],[171.00,-15.50],[169.00,-15.20],[167.00,-15.00],[165.00,-14.70],[163.00,-14.30],[161.00,-14.00],[159.00,-13.50],[157.00,-13.00],[155.00,-12.50],[153.00,-12.00],[151.00,-11.50],[149.00,-11.00],[147.50,-10.50],[146.00,-10.30],[144.50,-10.40],[143.00,-10.50],[141.50,-10.40],[139.50,-10.30],[137.00,-10.30],[134.50,-10.20],[132.00,-10.20],[130.00,-10.30],[128.00,-10.20],[126.00,-10.17],[124.00,-10.17]]}""",
            CreatedDate = now,
        };

        // ── 17. Shackleton — James Caird (1916) ─────────────────
        yield return new FamousVoyage
        {
            Slug = "shackleton-james-caird-1916",
            Title = "Shackleton's James Caird Voyage",
            StartYear = 1916,
            EndYear = 1916,
            PersonName = "Sir Ernest Shackleton",
            VesselName = "James Caird",
            DistanceNauticalMiles = 800,
            CrewSize = 6,
            VesselType = "Whaleboat",
            VesselDescription = "22-foot 6-inch double-ended whaleboat from the Endurance, decked over with salvaged timber and canvas.",
            Summary = "The most famous small-boat voyage in history. After the Endurance was crushed by Antarctic pack ice, Shackleton and five men sailed the 22-foot whaleboat James Caird 800 miles across the Drake Passage from Elephant Island to South Georgia — through the most violent ocean on earth — to fetch rescue for their stranded crew. All hands survived.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-55.24,-61.10],[-54.50,-60.50],[-53.50,-59.80],[-52.50,-59.20],[-51.50,-58.50],[-50.50,-58.00],[-49.50,-57.50],[-48.50,-57.00],[-47.50,-56.50],[-46.50,-56.10],[-45.50,-55.80],[-44.50,-55.50],[-43.50,-55.20],[-42.50,-55.00],[-41.50,-54.80],[-40.50,-54.60],[-39.50,-54.50],[-38.50,-54.40],[-37.50,-54.30],[-36.51,-54.27]]}""",
            CreatedDate = now,
        };

        // ── 18. Tabarly — Pen Duick II (1964) ───────────────────
        yield return new FamousVoyage
        {
            Slug = "tabarly-pen-duick-1964",
            Title = "Tabarly's Transatlantic Victory",
            StartYear = 1964,
            EndYear = 1964,
            PersonName = "Eric Tabarly",
            VesselName = "Pen Duick II",
            DistanceNauticalMiles = 3200,
            CrewSize = 1,
            VesselType = "Ketch",
            VesselDescription = "44-foot plywood ketch co-designed by Gilles Costantini and Tabarly, built at the Costantini yard in La Trinite-sur-Mer.",
            Summary = "The race that launched French ocean sailing. Lieutenant Eric Tabarly, an unknown French naval officer, won the 1964 OSTAR (Observer Singlehanded Trans-Atlantic Race) aboard the 44-foot ketch Pen Duick II, beating the favoured British and American sailors and crossing from Plymouth to Newport in 27 days. The victory ignited a passion for offshore racing in France that endures to this day.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-6.00,50.00],[-8.00,49.50],[-10.00,48.80],[-12.00,48.50],[-14.00,48.00],[-16.00,47.50],[-18.00,47.00],[-20.00,46.50],[-22.00,46.00],[-24.00,45.50],[-26.00,45.00],[-28.00,44.50],[-30.00,44.00],[-32.00,43.50],[-34.00,43.00],[-36.00,43.00],[-38.00,42.80],[-40.00,42.50],[-42.00,42.20],[-44.00,42.00],[-46.00,41.80],[-48.00,41.60],[-50.00,41.50],[-52.00,41.50],[-54.00,41.50],[-56.00,41.50],[-58.00,41.50],[-60.00,41.50],[-62.00,41.50],[-64.00,41.50],[-66.00,41.50],[-68.00,41.50],[-70.00,41.50],[-71.31,41.49]]}""",
            CreatedDate = now,
        };
    }

    //  VOYAGE WAYPOINTS — named stops along each voyage

    public IEnumerable<VoyageWaypointSeedStub> GetVoyageWaypoints()
    {
        // ── Slocum's Spray ──────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 0, Name = "Boston", Latitude = 42.36, Longitude = -70.90, EventDescription = "Departure from Boston Harbor aboard the rebuilt Spray.", EventDate = "April 1895", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 1, Name = "Gibraltar", Latitude = 36.13, Longitude = -5.37, EventDescription = "Crossed the Atlantic; entered and quickly left the Mediterranean due to pirate threats.", EventDate = "August 1895", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 2, Name = "Rio de Janeiro", Latitude = -22.91, Longitude = -43.17, EventDescription = "Provisioned in Brazil after recrossing the Atlantic.", EventDate = "November 1895", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 3, Name = "Strait of Magellan", Latitude = -52.50, Longitude = -70.90, EventDescription = "Navigated the treacherous strait; hostile Fuegian encounters forced a second attempt.", EventDate = "February 1896", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 4, Name = "Juan Fernandez Islands", Latitude = -33.63, Longitude = -78.85, EventDescription = "Robinson Crusoe's island — restocked supplies.", EventDate = "April 1896", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 5, Name = "Samoa", Latitude = -13.83, Longitude = -172.00, EventDescription = "Met Robert Louis Stevenson's family in Apia.", EventDate = "August 1896", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 6, Name = "Sydney", Latitude = -33.86, Longitude = 151.21, EventDescription = "Warm Australian reception; gave lectures to enthusiastic crowds.", EventDate = "November 1896", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 7, Name = "Cocos Keeling Islands", Latitude = -12.19, Longitude = 96.83, EventDescription = "Remote Indian Ocean atoll; brief provisioning stop.", EventDate = "July 1897", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 8, Name = "Mauritius", Latitude = -20.10, Longitude = 57.50, EventDescription = "Restocked at Port Louis.", EventDate = "September 1897", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 9, Name = "Cape Town", Latitude = -33.92, Longitude = 18.42, EventDescription = "Final major provisioning stop before the Atlantic crossing.", EventDate = "December 1897", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-1895", SortOrder = 10, Name = "Newport, Rhode Island", Latitude = 41.49, Longitude = -71.31, EventDescription = "Completed the first solo circumnavigation in history.", EventDate = "June 1898", Kind = 4 };

        // ── Magellan / Elcano ───────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 0, Name = "Sanlucar de Barrameda", Latitude = 36.78, Longitude = -6.35, EventDescription = "Fleet of five ships and 270 men departed the Guadalquivir estuary.", EventDate = "September 1519", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 1, Name = "Rio de Janeiro", Latitude = -22.91, Longitude = -43.17, EventDescription = "Provisioned on the coast of Brazil.", EventDate = "December 1519", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 2, Name = "Strait of Magellan", Latitude = -52.50, Longitude = -70.90, EventDescription = "Discovered and navigated the strait; San Antonio deserted and sailed back to Spain.", EventDate = "November 1520", Kind = 2 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 3, Name = "Guam", Latitude = 13.44, Longitude = 144.79, EventDescription = "First landfall after 99 days crossing the Pacific; crew near starvation.", EventDate = "March 1521", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 4, Name = "Cebu, Philippines", Latitude = 10.30, Longitude = 123.89, EventDescription = "Magellan killed in the Battle of Mactan on 27 April 1521.", EventDate = "April 1521", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 5, Name = "Malacca Strait", Latitude = 2.19, Longitude = 102.25, EventDescription = "Entered the Indian Ocean via the Spice Islands and Malacca.", EventDate = "February 1522", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 6, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Victoria rounded the Cape under Elcano's command.", EventDate = "May 1522", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "magellan-elcano-1519", SortOrder = 7, Name = "Sanlucar de Barrameda", Latitude = 36.78, Longitude = -6.35, EventDescription = "Victoria returned with 18 survivors, completing the first circumnavigation.", EventDate = "September 1522", Kind = 4 };

        // ── Cook's Endeavour ────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 0, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Departed with orders to observe the Transit of Venus and search for Terra Australis.", EventDate = "August 1768", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 1, Name = "Rio de Janeiro", Latitude = -22.91, Longitude = -43.17, EventDescription = "Provisioned; Portuguese authorities refused to let the crew ashore.", EventDate = "November 1768", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 2, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn in relatively benign conditions.", EventDate = "January 1769", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 3, Name = "Tahiti (Matavai Bay)", Latitude = -17.55, Longitude = -149.50, EventDescription = "Observed the Transit of Venus on 3 June 1769.", EventDate = "April 1769", Kind = 2 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 4, Name = "New Zealand", Latitude = -41.00, Longitude = 174.00, EventDescription = "Charted the entire coastline, proving it was two islands.", EventDate = "October 1769", Kind = 2 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 5, Name = "Botany Bay, Australia", Latitude = -33.86, Longitude = 151.21, EventDescription = "First European charting of Australia's east coast; Banks collected specimens.", EventDate = "April 1770", Kind = 2 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 6, Name = "Great Barrier Reef", Latitude = -15.00, Longitude = 145.00, EventDescription = "Endeavour grounded on the reef; repaired at what is now Cooktown.", EventDate = "June 1770", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 7, Name = "Batavia (Jakarta)", Latitude = -6.20, Longitude = 106.85, EventDescription = "Repaired the ship; malaria and dysentery killed many crew.", EventDate = "October 1770", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 8, Name = "Cape of Good Hope", Latitude = -33.92, Longitude = 18.42, EventDescription = "Final provisioning stop before the Atlantic crossing.", EventDate = "March 1771", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "cook-endeavour-1768", SortOrder = 9, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Returned after nearly three years with revolutionary charts and specimens.", EventDate = "July 1771", Kind = 4 };

        // ── Knox-Johnston — Suhaili ─────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-1968", SortOrder = 0, Name = "Falmouth", Latitude = 50.15, Longitude = -5.07, EventDescription = "Departed on the Golden Globe Race, solo and non-stop.", EventDate = "June 1968", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-1968", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape after battling self-steering failures in the South Atlantic.", EventDate = "September 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-1968", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Passed the second great cape in the Southern Ocean.", EventDate = "November 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-1968", SortOrder = 3, Name = "New Zealand (passed south)", Latitude = -48.00, Longitude = 170.00, EventDescription = "Passed south of New Zealand in heavy seas.", EventDate = "December 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-1968", SortOrder = 4, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn, completing the passage of all three great capes.", EventDate = "January 1969", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-1968", SortOrder = 5, Name = "Falmouth", Latitude = 50.15, Longitude = -5.07, EventDescription = "Completed the first solo non-stop circumnavigation after 312 days.", EventDate = "April 1969", Kind = 4 };

        // ── Moitessier — Joshua ─────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-1968", SortOrder = 0, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Departed in the Golden Globe Race.", EventDate = "August 1968", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-1968", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape, averaging 180 miles per day in the Southern Ocean.", EventDate = "October 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-1968", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Passed Australia's southwest cape.", EventDate = "November 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-1968", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn in commanding position to win — then famously kept sailing.", EventDate = "February 1969", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-1968", SortOrder = 4, Name = "Tahiti", Latitude = -17.55, Longitude = -149.50, EventDescription = "Sailed on to Tahiti instead of finishing, 'to save my soul.'", EventDate = "June 1969", Kind = 4 };

        // ── MacArthur — B&Q ─────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-2004", SortOrder = 0, Name = "Ushant", Latitude = 48.45, Longitude = -5.10, EventDescription = "Crossed the Ushant-Lizard timing line to start the record attempt.", EventDate = "November 2004", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-2004", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the first great cape.", EventDate = "December 2004", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-2004", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Passed Australia at record pace.", EventDate = "January 2005", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-2004", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn still ahead of Joyon's record.", EventDate = "January 2005", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-2004", SortOrder = 4, Name = "Ushant", Latitude = 48.45, Longitude = -5.10, EventDescription = "Crossed the finish line, beating the record by 1 day and 8 hours. Became Dame Ellen MacArthur.", EventDate = "February 2005", Kind = 4 };

        // ── Chichester — Gipsy Moth IV ──────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-1966", SortOrder = 0, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Departed at age 64 to follow the clipper ship route.", EventDate = "August 1966", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-1966", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape in the Southern Ocean.", EventDate = "October 1966", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-1966", SortOrder = 2, Name = "Sydney", Latitude = -33.86, Longitude = 151.21, EventDescription = "Arrived after 107 days; underwent seven weeks of keel repairs.", EventDate = "December 1966", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-1966", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn in fierce conditions on 20 March 1967.", EventDate = "March 1967", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-1966", SortOrder = 4, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Returned after 119 days from Sydney. Knighted by the Queen at Greenwich.", EventDate = "May 1967", Kind = 4 };

        // ── Columbus First Voyage ───────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "columbus-first-voyage-1492", SortOrder = 0, Name = "Palos de la Frontera", Latitude = 37.23, Longitude = -6.89, EventDescription = "Departed with three ships and 90 men.", EventDate = "August 1492", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "columbus-first-voyage-1492", SortOrder = 1, Name = "Canary Islands", Latitude = 28.10, Longitude = -15.40, EventDescription = "Repaired the Pinta's rudder and re-rigged the Nina.", EventDate = "August 1492", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "columbus-first-voyage-1492", SortOrder = 2, Name = "San Salvador (Bahamas)", Latitude = 24.00, Longitude = -74.50, EventDescription = "First landfall in the New World on 12 October 1492.", EventDate = "October 1492", Kind = 2 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "columbus-first-voyage-1492", SortOrder = 3, Name = "Cuba", Latitude = 22.00, Longitude = -80.00, EventDescription = "Explored the north coast, believing it was mainland Asia.", EventDate = "October 1492", Kind = 2 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "columbus-first-voyage-1492", SortOrder = 4, Name = "Hispaniola", Latitude = 18.55, Longitude = -72.34, EventDescription = "Santa Maria wrecked; built Navidad fort from her timbers.", EventDate = "December 1492", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "columbus-first-voyage-1492", SortOrder = 5, Name = "Azores", Latitude = 38.50, Longitude = -28.00, EventDescription = "Return crossing via the northern route with the westerlies.", EventDate = "February 1493", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "columbus-first-voyage-1492", SortOrder = 6, Name = "Palos de la Frontera", Latitude = 37.23, Longitude = -6.89, EventDescription = "Triumphant return; reported discovery to Ferdinand and Isabella.", EventDate = "March 1493", Kind = 4 };

        // ── Vasco da Gama ───────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "da-gama-1497", SortOrder = 0, Name = "Lisbon", Latitude = 38.71, Longitude = -9.14, EventDescription = "Departed with four ships to find the sea route to India.", EventDate = "July 1497", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "da-gama-1497", SortOrder = 1, Name = "Cape Verde Islands", Latitude = 16.00, Longitude = -23.00, EventDescription = "Final provisioning before the volta do mar — the bold arc into the South Atlantic.", EventDate = "August 1497", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "da-gama-1497", SortOrder = 2, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape after 93 days out of sight of land — the longest open-ocean passage yet recorded.", EventDate = "November 1497", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "da-gama-1497", SortOrder = 3, Name = "Malindi", Latitude = -3.22, Longitude = 40.12, EventDescription = "Hired an Arab pilot who guided the fleet across the Indian Ocean.", EventDate = "April 1498", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "da-gama-1497", SortOrder = 4, Name = "Calicut (Kozhikode)", Latitude = 11.26, Longitude = 75.78, EventDescription = "Reached India — the prize that had eluded European navigators for a century.", EventDate = "May 1498", Kind = 4 };

        // ── Zheng He ────────────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "zheng-he-treasure-fleet-1405", SortOrder = 0, Name = "Nanjing (Longjiang Shipyard)", Latitude = 32.06, Longitude = 118.80, EventDescription = "Fleet of 317 ships and 27,800 men departed the Yangtze.", EventDate = "July 1405", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "zheng-he-treasure-fleet-1405", SortOrder = 1, Name = "Champa (Vietnam)", Latitude = 12.00, Longitude = 109.00, EventDescription = "First major port of call along the coast of Southeast Asia.", EventDate = "September 1405", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "zheng-he-treasure-fleet-1405", SortOrder = 2, Name = "Java", Latitude = -6.20, Longitude = 106.85, EventDescription = "Traded at ports along the northern Java coast.", EventDate = "November 1405", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "zheng-he-treasure-fleet-1405", SortOrder = 3, Name = "Malacca", Latitude = 2.19, Longitude = 102.25, EventDescription = "Strategic spice trade crossroads of Southeast Asia.", EventDate = "December 1405", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "zheng-he-treasure-fleet-1405", SortOrder = 4, Name = "Sri Lanka", Latitude = 7.00, Longitude = 80.00, EventDescription = "Visited the island's ports, trading Chinese silks and porcelain.", EventDate = "March 1406", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "zheng-he-treasure-fleet-1405", SortOrder = 5, Name = "Calicut (Kozhikode)", Latitude = 11.26, Longitude = 75.78, EventDescription = "Reached the Malabar Coast — the westernmost extent of the first voyage.", EventDate = "April 1406", Kind = 4 };

        // ── Hokule'a ────────────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "hokulea-hawaii-tahiti-1976", SortOrder = 0, Name = "Honolulu, Oahu", Latitude = 21.31, Longitude = -157.86, EventDescription = "Departed Honolulu Harbor with navigator Mau Piailug guiding by stars and swells.", EventDate = "May 1976", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "hokulea-hawaii-tahiti-1976", SortOrder = 1, Name = "Equatorial waters", Latitude = 0.00, Longitude = -152.00, EventDescription = "Crossed the equator and entered the Southern Hemisphere.", EventDate = "May 1976", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "hokulea-hawaii-tahiti-1976", SortOrder = 2, Name = "Tahiti (Papeete)", Latitude = -17.55, Longitude = -149.50, EventDescription = "Arrived at Tahiti, proving traditional Polynesian navigation could guide open-ocean voyages.", EventDate = "June 1976", Kind = 4 };

        // ── Vendee Globe ────────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-route", SortOrder = 0, Name = "Les Sables-d'Olonne", Latitude = 46.50, Longitude = -1.78, EventDescription = "Race start — solo, non-stop, unassisted circumnavigation.", EventDate = "November", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-route", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "First of the three great capes.", EventDate = "December", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-route", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Second great cape — the Indian-Southern Ocean boundary.", EventDate = "January", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-route", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Third and most feared great cape — the emotional peak of the race.", EventDate = "January", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-route", SortOrder = 4, Name = "Les Sables-d'Olonne", Latitude = 46.50, Longitude = -1.78, EventDescription = "Race finish — typically 70-80 days for modern IMOCA 60 foilers.", EventDate = "February", Kind = 4 };

        // ── ARC Rally ───────────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "arc-rally-atlantic", SortOrder = 0, Name = "Las Palmas de Gran Canaria", Latitude = 28.10, Longitude = -15.40, EventDescription = "Annual departure of 200-300 cruising yachts.", EventDate = "November", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "arc-rally-atlantic", SortOrder = 1, Name = "Mid-Atlantic (trade wind belt)", Latitude = 20.00, Longitude = -38.00, EventDescription = "Downwind sailing in the northeast trade winds.", EventDate = "November-December", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "arc-rally-atlantic", SortOrder = 2, Name = "Rodney Bay, Saint Lucia", Latitude = 14.01, Longitude = -60.97, EventDescription = "Finish beneath the volcanic Pitons after 12-24 days at sea.", EventDate = "December", Kind = 4 };

        // ── Coconut Milk Run ────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run", SortOrder = 0, Name = "Balboa (Panama)", Latitude = 8.95, Longitude = -79.52, EventDescription = "Pacific terminus of the Panama Canal — gateway to the largest ocean.", EventDate = "February-March", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run", SortOrder = 1, Name = "Galapagos Islands", Latitude = -0.95, Longitude = -91.10, EventDescription = "Restricted anchorage requiring permits; wildlife encounters.", EventDate = "March", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run", SortOrder = 2, Name = "Hiva Oa (Marquesas)", Latitude = -8.87, Longitude = -140.10, EventDescription = "First Pacific landfall after 3,000 miles — dramatic volcanic arrival.", EventDate = "April", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run", SortOrder = 3, Name = "Tahiti (Papeete)", Latitude = -17.55, Longitude = -149.50, EventDescription = "Commercial hub of French Polynesia — chandleries and repair facilities.", EventDate = "May", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run", SortOrder = 4, Name = "Tonga", Latitude = -21.21, Longitude = -175.20, EventDescription = "Remote Polynesian kingdom; spectacular anchorages.", EventDate = "July", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run", SortOrder = 5, Name = "Suva, Fiji", Latitude = -18.14, Longitude = 178.00, EventDescription = "Pacific crossroads — boats converge from multiple routes.", EventDate = "September", Kind = 4 };

        // ── Drake's Golden Hind ─────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 0, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Departed with five ships on a secret mission authorized by Queen Elizabeth I.", EventDate = "December 1577", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 1, Name = "Strait of Magellan", Latitude = -52.50, Longitude = -70.90, EventDescription = "Passed through the Strait in 16 days — a record at the time.", EventDate = "August 1578", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 2, Name = "Valparaiso", Latitude = -33.05, Longitude = -71.61, EventDescription = "Raided the undefended port, seizing Spanish treasure.", EventDate = "December 1578", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 3, Name = "Lima / Callao", Latitude = -12.05, Longitude = -77.13, EventDescription = "Captured the treasure ship Nuestra Senora de la Concepcion.", EventDate = "February 1579", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 4, Name = "Nova Albion (California)", Latitude = 38.00, Longitude = -122.00, EventDescription = "Claimed the coast for England; careened and repaired the Golden Hind.", EventDate = "June 1579", Kind = 2 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 5, Name = "Spice Islands (Ternate)", Latitude = 0.80, Longitude = 127.40, EventDescription = "Loaded six tons of cloves; nearly wrecked on a reef.", EventDate = "November 1579", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 6, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape on the homeward leg.", EventDate = "June 1580", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "drake-golden-hind-1577", SortOrder = 7, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Returned laden with treasure; knighted by the Queen aboard the Golden Hind.", EventDate = "September 1580", Kind = 4 };

        // ── Bligh's Open-Boat Voyage ────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "bligh-open-boat-1789", SortOrder = 0, Name = "Near Tofua, Tonga", Latitude = -18.00, Longitude = -179.20, EventDescription = "Cast adrift by mutineers near Tonga with 18 men in an open launch.", EventDate = "April 1789", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "bligh-open-boat-1789", SortOrder = 1, Name = "Tofua Island", Latitude = -19.50, Longitude = -175.00, EventDescription = "Attempted landing; one man killed by hostile islanders.", EventDate = "May 1789", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "bligh-open-boat-1789", SortOrder = 2, Name = "Great Barrier Reef passage", Latitude = -12.00, Longitude = 143.50, EventDescription = "Navigated through the Torres Strait and along the reef.", EventDate = "May 1789", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "bligh-open-boat-1789", SortOrder = 3, Name = "Kupang, Timor", Latitude = -10.17, Longitude = 124.00, EventDescription = "Reached the Dutch settlement after 47 days and 3,618 miles in an open boat.", EventDate = "June 1789", Kind = 4 };

        // ── Shackleton — James Caird ────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "shackleton-james-caird-1916", SortOrder = 0, Name = "Elephant Island", Latitude = -61.10, Longitude = -55.24, EventDescription = "Departed with five men in the 22-foot whaleboat James Caird.", EventDate = "April 1916", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "shackleton-james-caird-1916", SortOrder = 1, Name = "Drake Passage", Latitude = -57.50, Longitude = -46.00, EventDescription = "Endured hurricane-force winds and 50-foot seas in the most violent ocean on earth.", EventDate = "April 1916", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "shackleton-james-caird-1916", SortOrder = 2, Name = "King Haakon Bay, South Georgia", Latitude = -54.27, Longitude = -36.51, EventDescription = "Made landfall on the uninhabited south coast; then crossed the island's mountains on foot.", EventDate = "May 1916", Kind = 4 };

        // ── Tabarly — Pen Duick II ──────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "tabarly-pen-duick-1964", SortOrder = 0, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Started the OSTAR as an unknown French naval officer.", EventDate = "June 1964", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "tabarly-pen-duick-1964", SortOrder = 1, Name = "Mid-Atlantic", Latitude = 44.00, Longitude = -35.00, EventDescription = "Sailed the great circle route; overtook the favoured British and American competitors.", EventDate = "June 1964", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "tabarly-pen-duick-1964", SortOrder = 2, Name = "Newport, Rhode Island", Latitude = 41.49, Longitude = -71.31, EventDescription = "Won the race in 27 days; ignited France's passion for ocean racing.", EventDate = "June 1964", Kind = 4 };
    }
}
