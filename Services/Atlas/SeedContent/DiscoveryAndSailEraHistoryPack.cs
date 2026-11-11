using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Adds 27 historical ports and 15 famous voyages covering the Age of
/// Discovery (1400-1600) and Age of Sail (1600-1850). These supplement
/// the broad-era coverage in <see cref="HistoryAtlasContentPack"/> with
/// deeper geographic detail for the two centuries that transformed
/// sailing from regional trade into global maritime empires.
///
/// No codex entries, glossary terms, or quizzes from this pack.
/// </summary>
public class DiscoveryAndSailEraHistoryPack : IAtlasContentPack
{
    public string PackId => "97-discovery-sail-era";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 27 ports across two eras

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── Age of Discovery (1400-1600) ────────────────────────

        yield return new HistoricalPort
        {
            Slug = "ceuta-portuguese-conquest",
            Name = "Ceuta",
            Latitude = 35.8893,
            Longitude = -5.3198,
            EraStartYear = 1415,
            EraEndYear = 1580,
            Summary = "The Portuguese conquest of Ceuta in 1415 is widely regarded as the opening act of the Age of Discovery. This fortified port on the North African coast gave Portugal a strategic foothold across the Strait of Gibraltar and whetted the appetite of Prince Henry the Navigator, who participated in the siege as a young man. Control of Ceuta's grain and gold trade routes motivated the systematic exploration of the West African coast that followed.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cape-bojador-point-of-no-return",
            Name = "Cape Bojador",
            Latitude = 26.1333,
            Longitude = -14.50,
            EraStartYear = 1434,
            EraEndYear = 1500,
            Summary = "For decades Cape Bojador on the West African coast was the psychological barrier of European exploration -- medieval sailors believed the Sea of Darkness beyond it was unnavigable. In 1434, Gil Eanes, sailing for Prince Henry the Navigator, finally rounded the cape in a small barcha and returned safely, proving the legends false. This single act of courage opened the entire African coastline to Portuguese exploration.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "elmina-gold-coast",
            Name = "Elmina",
            Latitude = 5.0830,
            Longitude = -1.3480,
            EraStartYear = 1482,
            EraEndYear = 1637,
            Summary = "Elmina on Ghana's Gold Coast was established by the Portuguese in 1482 as Sao Jorge da Mina -- the first European trading post in sub-Saharan Africa. Its massive whitewashed castle, still standing today, was the hub of the gold trade that financed Portugal's eastern expeditions. The Dutch captured it in 1637 and held it until 1872, by which time the fort had become a notorious waypoint in the transatlantic slave trade.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cape-good-hope-dias",
            Name = "Cape of Good Hope",
            Latitude = -34.3568,
            Longitude = 18.4735,
            EraStartYear = 1488,
            EraEndYear = 1600,
            Summary = "Bartolomeu Dias rounded this storm-battered headland in 1488, calling it the Cape of Storms before King Joao II optimistically renamed it the Cape of Good Hope. Its rounding proved that the Atlantic and Indian Oceans were connected, opening the sea route to Asia. For the next four centuries, every ship sailing between Europe and the East had to brave its treacherous currents, gale-force winds, and mountainous swells.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "calicut-da-gama-arrival",
            Name = "Calicut (Kozhikode)",
            Latitude = 11.2588,
            Longitude = 75.7804,
            EraStartYear = 1498,
            EraEndYear = 1600,
            Summary = "When Vasco da Gama's battered fleet anchored off Calicut on 20 May 1498, a local merchant reportedly asked what had brought the Portuguese so far. Da Gama's answer -- 'Christians and spices' -- summarized two centuries of European ambition. Calicut's Zamorin rulers had presided over the richest pepper market in the Indian Ocean for centuries; da Gama's arrival shattered the Arab-Venetian monopoly and redirected the entire spice trade around the Cape of Good Hope.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "malacca-portuguese-conquest",
            Name = "Malacca",
            Latitude = 2.1896,
            Longitude = 102.2501,
            EraStartYear = 1511,
            EraEndYear = 1641,
            Summary = "Afonso de Albuquerque's conquest of Malacca in 1511 gave Portugal control of the strait that funneled all spice trade between the Indian Ocean and the South China Sea. The fortified port became the linchpin of the Estado da India, connecting Goa to the west with the Moluccas and Macau to the east. The Dutch seized it in 1641 after a prolonged siege, redirecting trade to their own headquarters at Batavia.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "macau-portuguese-settlement",
            Name = "Macau",
            Latitude = 22.2006,
            Longitude = 113.5461,
            EraStartYear = 1557,
            EraEndYear = 1700,
            Summary = "Portugal established a permanent settlement at Macau around 1557, making it the first and longest-lasting European colonial outpost in China. Macau became the crucial middleman port in the triangular trade linking Goa's pepper, Japan's silver, and China's silk and porcelain. Portuguese carracks sailing the Macau-Nagasaki run generated profits of 100-200% per voyage, funding Jesuit missions and fortifications across maritime Asia.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "manila-galleon-terminus",
            Name = "Manila",
            Latitude = 14.5995,
            Longitude = 120.9842,
            EraStartYear = 1571,
            EraEndYear = 1815,
            Summary = "Founded by the Spanish in 1571, Manila became the Asian terminus of the Manila Galleon trade -- the first regular transpacific shipping route in history. For 244 years, one or two galleons per year carried Chinese silk, porcelain, and spices eastward to Acapulco, returning with Mexican silver that fueled the Chinese economy. The galleon route linked three continents and created the first truly global commercial network.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "acapulco-pacific-terminus",
            Name = "Acapulco",
            Latitude = 16.8634,
            Longitude = -99.8901,
            EraStartYear = 1565,
            EraEndYear = 1815,
            Summary = "Acapulco was the Pacific terminus of the Manila Galleon route, where Asian luxury goods were offloaded and carried overland to Veracruz for transshipment to Spain. The annual Feria de Acapulco, held when the galleon arrived, was the greatest trade fair in the Americas. The port's deep natural harbor and sheltered bay made it the only viable Pacific anchorage on the Mexican coast for the enormous 1,000-ton galleons.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "havana-treasure-fleet",
            Name = "Havana",
            Latitude = 23.1330,
            Longitude = -82.3830,
            EraStartYear = 1519,
            EraEndYear = 1790,
            Summary = "Havana's superb natural harbor made it the assembly point for the Spanish treasure fleets. Each year, convoys from Veracruz and Portobelo converged here before running the Straits of Florida and riding the Gulf Stream north to catch the westerlies home to Spain. The city's massive fortifications -- Morro Castle and La Cabana -- were built to protect the gathered wealth of an empire from English, French, and Dutch raiders.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "veracruz-treasure-port",
            Name = "Veracruz",
            Latitude = 19.1810,
            Longitude = -96.1429,
            EraStartYear = 1519,
            EraEndYear = 1790,
            Summary = "Founded by Hernan Cortes in 1519, Veracruz was the principal port connecting New Spain to the mother country. Silver from the mines of Zacatecas, Guanajuato, and Potosi was loaded here onto the flota for Havana and onward to Seville. The fortified island of San Juan de Ulua guarded the harbor entrance, but the port was notoriously unhealthy -- yellow fever earned it the nickname 'City of the Dead' among Spanish sailors.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "santo-domingo-first-european-city",
            Name = "Santo Domingo",
            Latitude = 18.4861,
            Longitude = -69.9312,
            EraStartYear = 1496,
            EraEndYear = 1600,
            Summary = "Founded in 1496 by Bartholomew Columbus, Santo Domingo is the oldest continuously inhabited European settlement in the Americas. It served as the administrative capital of the Spanish Caribbean, the launching point for the conquests of Cuba, Mexico, and Peru, and the seat of the first cathedral, university, and hospital in the New World. Its Alcazar de Colon, built by Columbus's son Diego, still overlooks the Ozama River.",
            CreatedDate = now,
        };

        // ── Age of Sail (1600-1850) ─────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "batavia-voc-headquarters",
            Name = "Batavia (Jakarta)",
            Latitude = -6.1343,
            Longitude = 106.8078,
            EraStartYear = 1619,
            EraEndYear = 1799,
            Summary = "Jan Pieterszoon Coen founded Batavia in 1619 as the operational headquarters of the VOC (Dutch East India Company), and it became the nerve center of Dutch commercial power in Asia. From here, the VOC coordinated a trading network stretching from Japan to Persia, dispatching hundreds of ships annually. The city's canals, warehouses, and pestilential climate earned it the grim nickname 'graveyard of the Europeans.'",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cape-town-dutch-resupply",
            Name = "Cape Town",
            Latitude = -33.9249,
            Longitude = 18.4241,
            EraStartYear = 1652,
            EraEndYear = 1806,
            Summary = "Jan van Riebeeck established a VOC resupply station at the Cape in 1652, providing fresh water, vegetables, and meat to the hundreds of Dutch East Indiamen rounding the Cape each year. The Company's Garden, planted to combat scurvy, still exists in central Cape Town. The settlement grew into a vital waypoint for every European nation trading with Asia, earning the enduring title 'Tavern of the Seas.'",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "boston-colonial-maritime",
            Name = "Boston",
            Latitude = 42.3611,
            Longitude = -71.0571,
            EraStartYear = 1630,
            EraEndYear = 1850,
            Summary = "Boston's deep harbor and central New England location made it the premier colonial maritime hub from the 1630s onward. Its shipyards built some of the finest vessels in the British Empire, and Boston merchants drove the triangle trade linking New England rum, African slaves, and Caribbean molasses. The port's revolutionary spirit -- from the Tea Party to the first American privateers -- shaped both a nation and a naval tradition.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "charleston-rice-indigo-trade",
            Name = "Charleston",
            Latitude = 32.7766,
            Longitude = -79.9309,
            EraStartYear = 1670,
            EraEndYear = 1860,
            Summary = "Charleston was the wealthiest city in colonial America, built on the export of rice, indigo, and later cotton through its magnificent natural harbor. More enslaved Africans entered North America through Charleston than through any other port. Its elegant waterfront and fortified harbor mouth -- guarded by Fort Sumter and Fort Moultrie -- made it both a commercial powerhouse and a strategic prize in the American Revolution and Civil War.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "salem-east-indies-trade",
            Name = "Salem",
            Latitude = 42.5195,
            Longitude = -70.8967,
            EraStartYear = 1780,
            EraEndYear = 1850,
            Summary = "Salem's merchant fleet opened American trade with the East Indies, China, and the pepper ports of Sumatra in the decades after the Revolution. Its captains pioneered new routes and returned with exotic cargoes that made Salem one of the richest towns per capita in the young republic. The Peabody Essex Museum, founded from Salem sea captains' collections in 1799, preserves the material legacy of this remarkable era.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "guangzhou-canton-tea-trade",
            Name = "Guangzhou (Canton)",
            Latitude = 23.1291,
            Longitude = 113.2644,
            EraStartYear = 1700,
            EraEndYear = 1842,
            Summary = "For over a century, Guangzhou's Thirteen Factories district was the only point of contact between Chinese and Western merchants, under the Canton System imposed by the Qing dynasty. The insatiable European demand for tea funneled through this single port, creating an enormous trade imbalance that Britain ultimately 'resolved' with opium, leading to the First Opium War. The clipper tea races of the 1860s began here.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "valparaiso-cape-horn-resupply",
            Name = "Valparaiso",
            Latitude = -33.0472,
            Longitude = -71.6127,
            EraStartYear = 1600,
            EraEndYear = 1860,
            Summary = "Valparaiso was the first major port of refuge for ships that had survived the harrowing passage around Cape Horn. Battered whalers, clippers, and naval vessels limped into its crescent-shaped harbor for repairs, provisions, and rest. By the mid-19th century it had become the commercial capital of the South Pacific, handling the copper and nitrate trade before the opening of the Panama Canal redirected shipping north.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "bombay-east-india-company",
            Name = "Bombay (Mumbai)",
            Latitude = 18.9388,
            Longitude = 72.8354,
            EraStartYear = 1668,
            EraEndYear = 1858,
            Summary = "Bombay passed from Portuguese to British control as part of Catherine of Braganza's dowry in 1661, and the East India Company made it their western Indian headquarters in 1668. The port's deep natural harbor and dockyard at Mazagon built some of the finest teak warships in the Royal Navy, including HMS Trincomalee (1817), still afloat today. Bombay cotton exports boomed during the American Civil War, transforming the city.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "calcutta-british-india-capital",
            Name = "Calcutta (Kolkata)",
            Latitude = 22.5726,
            Longitude = 88.3639,
            EraStartYear = 1690,
            EraEndYear = 1858,
            Summary = "Calcutta served as the capital of British India from 1772 to 1911 and the East India Company's primary eastern trading hub. Situated on the Hooghly River, it handled the enormous export trade in jute, opium, indigo, and tea that powered the British Empire's economy. The Black Hole of Calcutta incident in 1756 became a rallying point for British imperial expansion, leading to the Battle of Plassey and Company rule over Bengal.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "nagasaki-dejima-dutch-trade",
            Name = "Nagasaki",
            Latitude = 32.7503,
            Longitude = 129.8779,
            EraStartYear = 1641,
            EraEndYear = 1853,
            Summary = "During Japan's two centuries of Sakoku (closed country) isolation, the tiny fan-shaped artificial island of Dejima in Nagasaki harbor was the sole point of European contact. Only Dutch traders were permitted, confined to the island and allowed just one or two ships per year. Through this extraordinary bottleneck, Western science, medicine, and technology trickled into Japan via the 'Dutch Learning' (Rangaku) movement that quietly prepared the country for modernization.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "new-bedford-whaling-capital",
            Name = "New Bedford",
            Latitude = 41.6384,
            Longitude = -70.9412,
            EraStartYear = 1820,
            EraEndYear = 1860,
            Summary = "New Bedford supplanted nearby Nantucket as the whaling capital of the world in the 1820s, thanks to its deeper harbor and direct rail connections. At its peak in the 1850s, over 300 whaling vessels called New Bedford home, and the city was reputed to be the wealthiest per capita in America. Herman Melville shipped out from here aboard the whaler Acushnet in 1841, gathering material for Moby-Dick.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "norfolk-naval-shipyard",
            Name = "Norfolk",
            Latitude = 36.8508,
            Longitude = -76.2859,
            EraStartYear = 1767,
            EraEndYear = 1860,
            Summary = "Norfolk's Gosport Shipyard (later Norfolk Naval Shipyard) was established in 1767 and became one of America's most important naval facilities. The USS Chesapeake was built here, and during the Civil War the ironclad CSS Virginia (rebuilt from the captured USS Merrimack) emerged from its drydock to revolutionize naval warfare at the Battle of Hampton Roads in 1862.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "trincomalee-strategic-harbor",
            Name = "Trincomalee",
            Latitude = 8.5711,
            Longitude = 81.2335,
            EraStartYear = 1600,
            EraEndYear = 1850,
            Summary = "Trincomalee possesses one of the finest deep-water natural harbors in the world, a fact recognized by every maritime power that fought to control it. The Portuguese, Dutch, French, and British all held the port at various times, and it changed hands between the French and British no fewer than seven times during the wars of the 18th century. Admiral Nelson called it 'the finest harbour in the world.'",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 15 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Bartolomeu Dias (1487-1488) ──────────────────────
        yield return new FamousVoyage
        {
            Slug = "dias-cape-good-hope-1487",
            Title = "Dias Rounds the Cape of Good Hope",
            StartYear = 1487,
            EndYear = 1488,
            PersonName = "Bartolomeu Dias",
            VesselName = "Sao Cristovao (flagship), Sao Pantaleao, and a supply ship",
            DistanceNauticalMiles = 12000,
            CrewSize = 60,
            VesselType = "Caravel",
            VesselDescription = "Two caravels of about 50 tons each -- Sao Cristovao (Dias) and Sao Pantaleao (Joao Infante) -- accompanied by a square-rigged supply ship under Dias's brother Diogo. Lateen-rigged caravels were shallow-draught, highly maneuverable Portuguese vessels ideal for coastal exploration of unknown shores.",
            Summary = "Bartolomeu Dias departed Lisbon around July or August 1487 with three small ships, tasked by King Joao II with finding the sea route around Africa. After resupplying at Elmina and continuing south past Angola, where the supply ship was left at anchor, storms drove his two caravels offshore for thirteen days. When he turned east and found no land, he sailed north and struck the coast at Mossel Bay -- having unknowingly rounded the Cape. He pressed on to Algoa Bay before his exhausted crew forced a return. On the homeward leg, Dias finally sighted the great headland he named Cabo das Tormentas (Cape of Storms); King Joao II later renamed it Cabo da Boa Esperanca (Cape of Good Hope).",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-9.14,38.71],[-9.50,37.00],[-8.90,36.80],[-7.00,35.90],[-5.60,35.90],[-5.32,35.89],[-8.00,34.00],[-10.00,32.00],[-13.00,28.50],[-14.50,26.13],[-15.50,23.00],[-16.50,20.00],[-17.00,16.00],[-16.50,14.00],[-15.00,11.50],[-7.00,8.00],[-1.35,5.08],[3.00,3.50],[6.50,2.00],[9.00,4.00],[9.50,1.00],[9.30,-1.00],[8.80,-3.00],[9.00,-5.50],[11.00,-7.00],[12.00,-8.80],[12.50,-11.00],[13.00,-15.00],[12.50,-17.50],[12.00,-19.00],[13.00,-22.00],[14.00,-24.50],[14.50,-26.00],[15.00,-28.00],[15.50,-29.50],[16.00,-31.00],[16.50,-32.00],[17.00,-33.00],[17.80,-33.80],[18.47,-34.36],[19.00,-34.40],[20.00,-34.30],[21.00,-34.10],[22.15,-34.18],[24.00,-33.90],[26.00,-33.80],[24.00,-33.90],[22.15,-34.18],[20.00,-34.30],[18.47,-34.36],[17.00,-33.00],[16.00,-31.00],[15.00,-28.00],[14.00,-24.50],[13.00,-22.00],[12.00,-17.00],[12.00,-12.00],[11.00,-7.00],[9.00,-4.00],[9.00,1.00],[6.50,2.00],[3.00,3.50],[-1.35,5.08],[-7.00,8.00],[-15.00,11.50],[-16.50,14.90],[-17.00,20.00],[-14.50,26.13],[-10.00,32.00],[-9.14,38.71]]}""",
            CreatedDate = now,
        };

        // ── 2. Columbus Second Voyage (1493-1496) ───────────────
        yield return new FamousVoyage
        {
            Slug = "columbus-second-voyage-1493",
            Title = "Columbus' Second Voyage to the Caribbean",
            StartYear = 1493,
            EndYear = 1496,
            PersonName = "Christopher Columbus",
            VesselName = "Marigalante (flagship) and 16 others",
            DistanceNauticalMiles = 8200,
            CrewSize = 1200,
            VesselType = "Carrack / Caravel fleet",
            VesselDescription = "A grand fleet of 17 ships including heavier naos (carracks) and swift caravels, the largest European expedition to the New World up to that date. Columbus flew his flag aboard the 200-ton Marigalante.",
            Summary = "Columbus departed Cadiz on 25 September 1493 with a grand fleet of 17 ships and roughly 1,200 men -- soldiers, settlers, priests, farmers, and craftsmen -- tasked with establishing a permanent Spanish presence in the New World. After a fast Atlantic crossing via the Canaries, the fleet made landfall at Dominica on 3 November, then island-hopped north through Guadeloupe, the Virgin Islands, and Puerto Rico (which Columbus named San Juan Bautista) before reaching Hispaniola. Finding his earlier settlement at La Navidad destroyed and all 39 men dead, Columbus founded La Isabela and explored Jamaica and the southern coast of Cuba before returning to Spain in June 1496.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-6.30,36.53],[-7.00,36.00],[-8.90,36.80],[-9.50,35.50],[-10.50,34.00],[-12.00,32.00],[-13.50,30.00],[-15.40,28.10],[-18.00,26.00],[-20.00,24.00],[-23.00,22.00],[-27.00,20.50],[-31.00,19.50],[-35.00,19.00],[-39.00,18.50],[-43.00,18.00],[-47.00,17.50],[-51.00,17.00],[-55.00,16.50],[-58.00,16.00],[-61.37,15.42],[-61.70,16.25],[-62.50,17.00],[-64.00,17.80],[-66.50,18.20],[-67.50,18.30],[-69.89,18.47],[-71.50,19.50],[-72.34,19.80],[-74.00,19.50],[-76.00,18.50],[-77.00,18.11],[-78.50,18.00],[-80.00,19.00],[-82.00,22.00],[-80.00,19.50],[-77.00,18.11],[-74.00,19.00],[-69.89,18.47],[-65.00,19.50],[-60.00,20.00],[-55.00,22.00],[-50.00,25.00],[-45.00,28.00],[-40.00,30.00],[-35.00,32.00],[-30.00,33.50],[-25.00,34.50],[-20.00,35.50],[-15.00,36.00],[-10.00,36.50],[-6.30,36.53]]}""",
            CreatedDate = now,
        };

        // ── 3. Columbus Third Voyage (1498) ─────────────────────
        yield return new FamousVoyage
        {
            Slug = "columbus-third-voyage-1498",
            Title = "Columbus' Third Voyage: Discovery of South America",
            StartYear = 1498,
            EndYear = 1500,
            PersonName = "Christopher Columbus",
            VesselName = "Santa Maria de Guia (flagship)",
            DistanceNauticalMiles = 7500,
            CrewSize = 226,
            VesselType = "Carrack / Caravel",
            VesselDescription = "Six ships including carracks for cargo and caravels for exploration, provisioned for an extended southern-route crossing.",
            Summary = "Departing Sanlucar de Barrameda on 30 May 1498 with six ships, Columbus sailed a more southerly route via the Cape Verde Islands, crossing the Atlantic near the equator where his fleet was becalmed for eight sweltering days in the Doldrums. On 31 July he sighted three peaks on the southern horizon and named the island Trinidad. Sailing through the Gulf of Paria, he touched the coast of Venezuela on 5 August -- the first recorded European landing on the South American mainland. He then sailed north to Hispaniola, where political turmoil would ultimately lead to his arrest and return to Spain in chains.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-6.35,36.78],[-7.50,36.00],[-9.00,35.50],[-10.50,33.00],[-13.00,30.00],[-15.40,28.10],[-18.00,25.00],[-20.50,21.00],[-22.50,18.00],[-23.50,16.00],[-23.50,14.90],[-24.00,13.00],[-25.50,11.00],[-28.00,10.00],[-31.00,9.50],[-34.00,9.00],[-37.00,8.50],[-40.00,8.00],[-43.00,7.50],[-46.00,7.00],[-49.00,6.50],[-52.00,6.50],[-55.00,6.50],[-58.00,7.50],[-60.00,9.00],[-61.00,10.00],[-61.50,10.44],[-62.00,10.60],[-62.50,10.70],[-63.50,10.60],[-64.00,10.50],[-65.00,10.70],[-66.00,11.00],[-67.00,11.00],[-67.50,12.00],[-68.00,14.00],[-69.00,16.00],[-69.89,18.47]]}""",
            CreatedDate = now,
        };

        // ── 4. Columbus Fourth Voyage (1502-1504) ───────────────
        yield return new FamousVoyage
        {
            Slug = "columbus-fourth-voyage-1502",
            Title = "Columbus' Fourth Voyage: Central American Coast",
            StartYear = 1502,
            EndYear = 1504,
            PersonName = "Christopher Columbus",
            VesselName = "Capitana (flagship)",
            DistanceNauticalMiles = 9000,
            CrewSize = 140,
            VesselType = "Caravel",
            VesselDescription = "Four small caravels, light-draught vessels chosen for coastal exploration of unknown shores.",
            Summary = "Columbus' final voyage was his most desperate. Departing Cadiz on 9 May 1502 with four small caravels, he made a fast crossing to Martinique and was refused entry to Santo Domingo. He sailed on to the Bay Islands off Honduras, then spent months exploring the coast of Central America from Honduras to Panama, searching in vain for a strait to the Indian Ocean. Battered by storms and shipworm, his rotting vessels barely reached Jamaica, where Columbus and his crew were marooned for over a year before rescue arrived.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-6.30,36.53],[-8.90,36.80],[-10.50,34.00],[-13.00,30.00],[-15.40,28.10],[-18.00,25.00],[-22.00,22.00],[-27.00,20.00],[-32.00,18.50],[-37.00,17.50],[-42.00,17.00],[-47.00,16.50],[-52.00,15.50],[-56.00,15.00],[-59.00,15.00],[-61.00,14.67],[-63.00,15.50],[-65.00,16.50],[-67.00,17.50],[-69.89,18.47],[-72.00,18.50],[-74.50,18.00],[-77.00,18.11],[-79.50,17.50],[-82.00,16.50],[-84.00,16.00],[-85.97,16.00],[-85.50,15.00],[-84.50,14.70],[-83.50,14.70],[-83.00,13.00],[-82.50,11.50],[-82.00,10.00],[-81.00,9.50],[-80.00,9.50],[-79.50,9.40],[-80.00,9.50],[-81.00,9.80],[-82.00,10.50],[-83.00,12.00],[-84.00,14.00],[-83.50,14.70],[-82.00,16.00],[-79.50,17.50],[-77.95,18.43]]}""",
            CreatedDate = now,
        };

        // ── 5. Balboa — First European Sighting of the Pacific (1513) ──
        yield return new FamousVoyage
        {
            Slug = "balboa-pacific-1513",
            Title = "Balboa's Crossing of the Isthmus to the Pacific",
            StartYear = 1513,
            EndYear = 1513,
            PersonName = "Vasco Nunez de Balboa",
            VesselName = "Various (Caribbean approach by ship, isthmus by foot)",
            DistanceNauticalMiles = 1100,
            CrewSize = 190,
            VesselType = "Brigantine / Canoe",
            VesselDescription = "Small coastal brigantines and indigenous canoes for the Caribbean approach; the isthmus crossing was entirely on foot through dense jungle.",
            Summary = "On 1 September 1513, Balboa departed the Caribbean settlement of Santa Maria la Antigua del Darien with 190 Spaniards and hundreds of indigenous guides, marching south across the fever-ridden Isthmus of Panama. After nearly a month of hacking through jungle and fording rivers, he ascended a ridge on 25 September and became the first European to sight the Pacific Ocean from the Americas. Days later he waded into the Gulf of San Miguel in full armor, sword in hand, and claimed the entire 'South Sea' for Spain.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-69.89,18.47],[-70.50,17.50],[-71.50,16.50],[-73.00,14.50],[-74.50,12.50],[-75.50,10.40],[-76.50,9.50],[-77.00,9.00],[-77.50,8.70],[-77.75,8.50],[-77.80,8.45],[-77.73,8.40],[-78.00,8.20],[-78.50,8.00],[-79.00,8.00],[-79.30,7.95],[-79.50,7.90]]}""",
            CreatedDate = now,
        };

        // ── 6. Elcano completing Magellan's circumnavigation (1521-1522) ──
        yield return new FamousVoyage
        {
            Slug = "elcano-return-1521",
            Title = "Elcano Completes the First Circumnavigation",
            StartYear = 1521,
            EndYear = 1522,
            PersonName = "Juan Sebastian Elcano",
            VesselName = "Victoria",
            DistanceNauticalMiles = 14500,
            CrewSize = 47,
            VesselType = "Nao (carrack)",
            VesselDescription = "The Victoria, an 85-toneladas nao (the smallest carrack in Magellan's original five-ship armada) and the sole survivor of the expedition, leaking badly and barely seaworthy after three years at sea.",
            Summary = "After Magellan's death at Mactan on 27 April 1521, command of the expedition eventually fell to the Basque master Juan Sebastian Elcano. With only two of the five original ships still viable at the Spice Islands and the Trinidad needing major repairs, Elcano took command of the Victoria and sailed her alone from the Moluccas across the Indian Ocean and around Africa. Departing Tidore on 21 December 1521 with 47 Europeans and 13 Moluccans aboard, Elcano avoided Portuguese-patrolled waters by crossing the open Indian Ocean well south of any landfall, rounded the Cape of Good Hope on 19 May 1522, and limped into the Cape Verde Islands desperately short of food -- where 13 of his men were seized by the Portuguese. Of the approximately 270 men who had departed Spain aboard five ships three years earlier, just 18 emaciated European survivors reached Sanlucar de Barrameda aboard the Victoria on 6 September 1522, completing the first circumnavigation of the globe.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[127.38,0.77],[125.50,1.50],[124.00,2.00],[121.00,1.00],[118.00,0.00],[115.00,-1.00],[112.00,-3.00],[109.00,-5.00],[106.85,-6.12],[104.00,-6.50],[101.00,-7.00],[98.00,-7.50],[95.00,-8.00],[92.00,-8.00],[88.00,-7.50],[84.00,-7.00],[80.00,-6.50],[76.00,-6.50],[72.00,-7.00],[68.00,-8.00],[64.00,-9.50],[60.00,-11.00],[55.00,-13.00],[50.00,-15.00],[45.00,-17.00],[42.00,-18.00],[39.00,-19.00],[36.00,-21.00],[33.00,-24.00],[30.00,-27.00],[27.00,-30.00],[24.00,-32.00],[21.00,-33.50],[19.50,-34.20],[18.47,-34.36],[17.50,-33.50],[16.50,-31.00],[15.50,-28.00],[14.50,-24.00],[13.00,-20.00],[11.50,-15.00],[10.00,-10.00],[8.00,-5.00],[6.00,0.00],[3.00,4.00],[0.00,6.00],[-4.00,8.00],[-8.00,10.00],[-12.00,12.00],[-15.00,14.00],[-18.00,14.90],[-20.00,15.50],[-23.50,16.00],[-23.00,18.00],[-22.00,20.00],[-20.00,23.00],[-18.00,25.50],[-15.40,28.10],[-13.00,30.50],[-10.50,33.00],[-8.50,35.00],[-6.35,36.78]]}""",
            CreatedDate = now,
        };

        // ── 7. Drake's Circumnavigation (1577-1580) ─────────────
        // NOTE: drake-golden-hind-1577 exists in base pack; this is
        // a MORE DETAILED version with additional waypoints.
        yield return new FamousVoyage
        {
            Slug = "drake-circumnavigation-detailed-1577",
            Title = "Drake's Circumnavigation (Detailed Track)",
            StartYear = 1577,
            EndYear = 1580,
            PersonName = "Sir Francis Drake",
            VesselName = "Golden Hind (ex-Pelican)",
            DistanceNauticalMiles = 36000,
            CrewSize = 164,
            VesselType = "Galleon",
            VesselDescription = "The Golden Hind -- originally the Pelican, renamed in the Strait of Magellan on 20 August 1578 to honour Drake's patron Sir Christopher Hatton (whose crest was a golden hind) -- was a small English galleon of roughly 100-150 tons carrying 18 guns. She was small enough for coastal raids yet stout enough for an ocean circumnavigation.",
            Summary = "Francis Drake departed Plymouth on 13 December 1577 with five ships and about 164 men across the fleet, ostensibly to explore the South American coast but secretly commissioned by Elizabeth I to raid Spanish possessions in the Pacific. After wintering at Port San Julian, where he executed Thomas Doughty for mutiny at the same site Magellan had executed his mutineers 58 years earlier, Drake passed through the Strait of Magellan in just 16 days -- remarkably fast -- before storms blew him far south, proving Tierra del Fuego was an island and not part of Terra Australis. Raiding unsuspecting Spanish ports from Valparaiso to Callao (where he captured the treasure galleon Nuestra Senora de la Concepcion, nicknamed the Cacafuego), he claimed Nova Albion near San Francisco, then crossed the Pacific via the Moluccas and the Indian Ocean. He returned to Plymouth on 26 September 1580 with treasure valued at roughly half a million pounds sterling -- more than the Crown's annual revenue. Elizabeth knighted him aboard the Golden Hind at Deptford in April 1581.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-5.00,49.50],[-6.50,48.00],[-8.00,46.00],[-9.50,43.00],[-9.50,40.00],[-9.14,38.71],[-9.50,37.00],[-10.50,34.00],[-13.00,30.00],[-15.40,28.10],[-17.00,24.00],[-18.50,20.00],[-20.00,16.00],[-21.00,12.00],[-22.00,8.00],[-23.00,4.00],[-24.00,0.00],[-26.00,-4.00],[-29.00,-8.00],[-32.00,-12.00],[-35.00,-15.00],[-38.00,-18.00],[-40.00,-20.00],[-43.00,-23.00],[-45.00,-26.00],[-47.00,-29.00],[-49.00,-32.00],[-51.00,-35.00],[-54.00,-38.00],[-57.00,-42.00],[-60.00,-46.00],[-63.00,-48.00],[-66.00,-50.00],[-68.50,-52.00],[-69.50,-52.30],[-70.20,-52.40],[-70.90,-52.50],[-71.50,-52.60],[-72.00,-52.50],[-72.50,-52.40],[-73.00,-52.30],[-73.50,-52.40],[-74.00,-52.30],[-74.50,-53.00],[-73.50,-54.00],[-72.00,-55.00],[-70.50,-55.50],[-69.00,-56.00],[-70.50,-55.00],[-72.00,-53.50],[-73.50,-50.00],[-74.50,-46.00],[-74.00,-42.00],[-73.50,-38.00],[-73.00,-35.00],[-72.50,-33.00],[-72.00,-30.00],[-73.00,-27.00],[-74.00,-24.00],[-75.00,-20.00],[-76.00,-16.00],[-77.00,-12.00],[-78.00,-8.00],[-79.00,-4.00],[-80.00,0.00],[-81.00,3.00],[-82.50,6.00],[-85.00,9.00],[-88.00,12.00],[-92.00,15.00],[-97.00,18.00],[-102.00,21.00],[-108.00,24.00],[-114.00,28.00],[-118.00,33.00],[-120.50,35.50],[-122.40,37.80],[-124.00,39.00],[-128.00,38.00],[-133.00,35.00],[-138.00,32.00],[-143.00,28.00],[-148.00,24.00],[-155.00,20.00],[-160.00,16.00],[-165.00,12.00],[-170.00,8.00],[-175.00,5.00],[-180.00,3.00],[175.00,2.00],[170.00,1.50],[165.00,1.00],[160.00,1.00],[155.00,1.00],[150.00,1.00],[145.00,1.00],[140.00,1.00],[135.00,1.00],[130.00,1.00],[127.00,0.77],[124.00,0.00],[120.00,-2.00],[115.00,-4.00],[110.00,-6.00],[106.85,-6.12],[103.00,-5.00],[99.00,-3.00],[95.00,-2.00],[90.00,-1.00],[85.00,0.00],[80.00,2.00],[76.00,5.00],[72.50,8.00],[68.00,6.00],[63.00,2.00],[58.00,-3.00],[55.00,-6.00],[52.00,-10.00],[47.00,-14.00],[42.00,-18.00],[38.00,-22.00],[34.00,-26.00],[30.00,-29.00],[26.00,-31.50],[22.00,-33.00],[19.50,-34.00],[18.42,-33.92],[17.00,-32.50],[15.50,-29.00],[14.00,-24.00],[12.00,-18.00],[10.00,-12.00],[8.00,-6.00],[5.00,0.00],[1.00,4.00],[-3.00,7.00],[-7.00,10.00],[-11.00,13.00],[-15.00,16.00],[-17.00,20.00],[-16.00,24.00],[-13.00,28.00],[-10.00,32.00],[-8.00,36.00],[-6.00,40.00],[-5.00,44.00],[-5.00,47.00],[-4.14,50.38]]}""",
            CreatedDate = now,
        };

        // ── 8. Abel Tasman (1642-1643) ──────────────────────────
        yield return new FamousVoyage
        {
            Slug = "tasman-first-voyage-1642",
            Title = "Tasman's Voyage to the Unknown Southern Land",
            StartYear = 1642,
            EndYear = 1643,
            PersonName = "Abel Tasman",
            VesselName = "Heemskerk / Zeehaen",
            DistanceNauticalMiles = 13000,
            CrewSize = 110,
            VesselType = "Fluyt / Galiot",
            VesselDescription = "The Heemskerk, a small VOC combat vessel, and the Zeehaen, a fast galiot — both shallow-draught Dutch designs well suited for exploration of unknown waters.",
            Summary = "Commissioned by the VOC to explore the unknown southern land, Abel Tasman departed Batavia on 14 August 1642 with two ships. Sailing to Mauritius and then south to 49 degrees before turning east, he discovered the island he named Van Diemen's Land (Tasmania) on 24 November. Continuing east, he became the first European to sight New Zealand on 13 December, where a clash with Maori in 'Murderers Bay' (Golden Bay) killed four of his men. Sailing northeast, Tasman discovered Tonga and Fiji before returning to Batavia via New Guinea. He had circumnavigated Australia without ever seeing it.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[106.85,-6.12],[104.00,-6.00],[100.00,-5.00],[96.00,-4.00],[91.00,-4.00],[86.00,-6.00],[81.00,-8.00],[76.00,-10.00],[71.00,-12.00],[66.00,-14.00],[61.00,-16.00],[58.00,-18.00],[57.55,-20.10],[57.00,-22.00],[56.00,-26.00],[55.00,-30.00],[54.00,-34.00],[53.00,-38.00],[52.00,-42.00],[50.00,-45.00],[55.00,-47.00],[60.00,-48.00],[65.00,-48.50],[70.00,-48.00],[75.00,-47.50],[80.00,-47.00],[85.00,-46.50],[90.00,-46.00],[95.00,-45.50],[100.00,-45.00],[105.00,-44.80],[110.00,-44.60],[115.00,-44.40],[120.00,-44.20],[125.00,-44.10],[130.00,-44.00],[135.00,-43.50],[140.00,-43.00],[143.00,-42.90],[145.00,-42.88],[147.33,-42.88],[148.50,-42.50],[150.00,-42.30],[152.00,-42.20],[153.00,-42.00],[155.00,-42.00],[158.00,-42.00],[161.00,-41.80],[164.00,-41.80],[167.00,-41.80],[168.50,-41.50],[170.26,-41.27],[171.50,-41.00],[172.60,-41.05],[173.50,-40.50],[174.00,-39.00],[174.50,-37.50],[175.00,-36.00],[176.00,-35.00],[176.50,-33.00],[177.00,-30.00],[177.50,-27.00],[178.00,-24.00],[-178.00,-22.00],[-175.20,-21.21],[-177.00,-20.00],[179.00,-19.00],[178.00,-18.00],[176.00,-16.50],[174.00,-15.00],[172.00,-13.50],[170.00,-12.00],[167.00,-10.50],[164.00,-8.50],[161.00,-7.00],[158.00,-6.00],[155.00,-5.50],[152.00,-4.50],[149.00,-3.50],[146.00,-3.00],[143.00,-2.50],[140.00,-2.50],[137.00,-2.50],[134.00,-3.00],[131.00,-3.00],[128.00,-3.00],[124.00,-3.00],[120.00,-3.50],[117.00,-4.00],[114.00,-5.00],[111.00,-5.50],[108.00,-6.00],[106.85,-6.12]]}""",
            CreatedDate = now,
        };

        // ── 9. Cook First Voyage (1768-1771) — Detailed ─────────
        // NOTE: cook-endeavour-1768 exists in base pack; this version
        // has more waypoints around NZ and Australia.
        yield return new FamousVoyage
        {
            Slug = "cook-first-voyage-detailed-1768",
            Title = "Cook's First Voyage (Detailed Track)",
            StartYear = 1768,
            EndYear = 1771,
            PersonName = "Captain James Cook",
            VesselName = "HMS Endeavour",
            DistanceNauticalMiles = 30000,
            CrewSize = 94,
            VesselType = "Bark (converted collier)",
            VesselDescription = "HMS Endeavour, launched in 1764 as the Whitby collier Earl of Pembroke and purchased by the Admiralty in 1768. Measuring 106 feet in length with a burthen of 368 tons, she was flat-bottomed, sturdy, and spacious enough for a three-year scientific voyage with naturalists, artists, and stores. Armament: ten 4-pounder cannon and twelve swivel guns.",
            Summary = "Cook departed Plymouth on 26 August 1768 in the converted Whitby collier Endeavour with a complement of 94 including officers, crew, Royal Marines, and the naturalists Joseph Banks and Daniel Solander. After observing the Transit of Venus at Tahiti on 3 June 1769, Cook opened sealed orders directing him to search for Terra Australis. He circumnavigated both islands of New Zealand, proving them separate from any southern continent, then sailed west to chart the entire east coast of Australia from Point Hicks to Cape York. Near-disaster struck when Endeavour grounded on the Great Barrier Reef on 11 June 1770; seven weeks of repairs at the Endeavour River saved the ship. Returning via Batavia, where malaria and dysentery killed more than 30 men, Cook reached England on 13 July 1771.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-6.00,48.00],[-8.50,45.00],[-10.00,42.00],[-11.00,39.00],[-13.00,36.00],[-15.00,34.00],[-17.00,32.87],[-18.00,30.00],[-19.00,27.00],[-20.50,22.00],[-22.00,17.00],[-23.50,14.90],[-23.00,10.00],[-24.00,5.00],[-26.00,0.00],[-30.00,-5.00],[-34.00,-10.00],[-38.00,-15.00],[-41.00,-18.00],[-43.17,-22.91],[-46.00,-27.00],[-50.00,-32.00],[-54.00,-38.00],[-58.00,-44.00],[-62.00,-48.00],[-64.00,-52.00],[-66.00,-54.00],[-67.00,-55.98],[-68.00,-56.50],[-70.00,-56.00],[-72.00,-55.00],[-75.00,-52.00],[-78.00,-48.00],[-82.00,-43.00],[-86.00,-38.00],[-90.00,-35.00],[-95.00,-32.00],[-100.00,-30.00],[-105.00,-29.00],[-110.00,-30.00],[-115.00,-28.00],[-120.00,-25.00],[-125.00,-22.00],[-130.00,-20.00],[-135.00,-19.00],[-140.00,-18.50],[-145.00,-18.00],[-149.50,-17.55],[-150.00,-18.00],[-152.00,-20.00],[-155.00,-23.00],[-158.00,-26.00],[-162.00,-29.00],[-166.00,-32.00],[-170.00,-35.00],[-174.00,-37.00],[-176.00,-38.00],[-178.00,-38.50],[180.00,-38.50],[178.00,-38.50],[176.00,-39.00],[174.78,-41.29],[173.50,-42.50],[172.60,-43.53],[171.50,-44.50],[170.00,-46.00],[169.00,-45.50],[168.00,-44.50],[168.50,-43.50],[169.50,-43.00],[170.50,-42.50],[171.00,-42.00],[171.50,-41.50],[172.00,-41.00],[173.00,-41.00],[174.00,-41.00],[174.78,-41.29],[175.50,-40.50],[176.50,-39.50],[177.50,-38.50],[178.50,-38.00],[-180.00,-37.50],[-178.00,-37.00],[-176.00,-36.50],[-175.00,-36.00],[180.00,-36.00],[178.00,-35.50],[175.00,-35.00],[172.00,-34.50],[168.00,-34.00],[165.00,-33.80],[162.00,-33.70],[159.00,-33.70],[156.00,-33.80],[153.00,-33.85],[151.21,-33.86],[152.00,-32.00],[153.00,-30.00],[153.50,-28.00],[153.00,-27.47],[152.50,-26.00],[151.50,-24.00],[150.50,-23.00],[149.00,-23.44],[148.00,-21.00],[147.00,-19.50],[146.50,-18.00],[145.77,-16.92],[145.00,-16.00],[144.00,-15.00],[143.00,-14.50],[142.80,-13.50],[142.50,-12.50],[142.50,-10.70],[142.00,-10.00],[141.00,-8.00],[139.00,-6.00],[136.00,-5.00],[132.00,-6.00],[128.00,-6.50],[124.00,-6.50],[120.00,-6.50],[116.00,-6.50],[112.00,-6.50],[109.00,-6.50],[106.85,-6.12],[103.00,-4.00],[99.00,-2.00],[95.00,-2.00],[90.00,-3.00],[85.00,-4.00],[80.00,-5.00],[75.00,-6.00],[70.00,-8.00],[65.00,-10.00],[60.00,-12.00],[55.00,-15.00],[48.00,-20.00],[40.00,-25.00],[33.00,-29.00],[27.00,-32.00],[22.00,-33.50],[18.42,-33.92],[16.00,-30.00],[14.00,-24.00],[12.00,-18.00],[10.00,-12.00],[7.00,-5.00],[3.00,0.00],[-2.00,5.00],[-7.00,9.00],[-12.00,14.00],[-16.00,18.00],[-18.00,22.00],[-17.00,26.00],[-14.00,30.00],[-11.00,34.00],[-9.00,38.00],[-7.00,42.00],[-5.50,45.00],[-4.50,48.00],[-4.14,50.38]]}""",
            CreatedDate = now,
        };

        // ── 10. Cook Second Voyage (1772-1775) ──────────────────
        yield return new FamousVoyage
        {
            Slug = "cook-second-voyage-1772",
            Title = "Cook's Second Voyage: Into the Antarctic",
            StartYear = 1772,
            EndYear = 1775,
            PersonName = "Captain James Cook",
            VesselName = "HMS Resolution / HMS Adventure",
            DistanceNauticalMiles = 60000,
            CrewSize = 193,
            VesselType = "Sloop-of-war (converted collier)",
            VesselDescription = "HMS Resolution (462 tons burthen, launched 1770 as the collier Marquis of Granby) and HMS Adventure (340 tons burthen), both converted Whitby colliers strengthened for ice navigation. Resolution carried Larcum Kendall's K1 chronometer -- a copy of Harrison's H4 -- for the first at-sea test of reliable longitude determination.",
            Summary = "Cook's second voyage was history's first systematic exploration of the Antarctic seas. Departing Plymouth on 13 July 1772 with 118 men aboard Resolution and 81 aboard Adventure, he sailed to Cape Town and then pushed south, becoming the first commander to cross the Antarctic Circle on 17 January 1773. Over two Antarctic summers, Cook circumnavigated the Southern Ocean at extreme latitudes, reaching a farthest south of 71 degrees 10 minutes on 30 January 1774 -- a record that stood for 49 years until James Weddell reached 74 degrees 15 minutes south in 1823. Between Antarctic forays, he explored New Zealand, Tahiti, Easter Island, Tonga, Vanuatu, New Caledonia, and South Georgia. He returned to England on 30 July 1775 having conclusively disproved the existence of a habitable southern continent while charting vast stretches of the Pacific. Thanks to Cook's insistence on fresh vegetables, sauerkraut, and malt wort, only one man died of illness during the entire voyage -- a revolutionary achievement for the era.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-6.00,48.00],[-8.50,45.00],[-10.00,42.00],[-11.00,39.00],[-13.00,36.00],[-15.00,34.00],[-17.00,33.00],[-18.00,30.00],[-20.00,25.00],[-22.00,20.00],[-23.50,16.00],[-23.00,12.00],[-22.00,8.00],[-18.00,5.00],[-12.00,3.00],[-5.00,2.00],[2.00,2.00],[8.00,0.00],[12.00,-4.00],[14.00,-10.00],[16.00,-18.00],[17.50,-26.00],[18.42,-33.92],[19.00,-36.00],[20.00,-40.00],[22.00,-45.00],[24.00,-50.00],[25.00,-55.00],[24.00,-58.00],[22.00,-62.00],[20.00,-65.00],[22.00,-66.00],[26.00,-66.50],[30.00,-67.00],[35.00,-67.00],[40.00,-67.00],[45.00,-66.00],[50.00,-64.00],[55.00,-62.00],[60.00,-60.00],[65.00,-58.00],[70.00,-56.00],[80.00,-52.00],[90.00,-48.00],[100.00,-46.00],[110.00,-44.00],[120.00,-43.00],[130.00,-42.50],[140.00,-42.00],[150.00,-41.50],[160.00,-41.30],[170.26,-41.27],[172.00,-42.00],[174.00,-43.00],[176.00,-44.00],[178.00,-46.00],[-180.00,-48.00],[-176.00,-50.00],[-170.00,-52.00],[-165.00,-54.00],[-160.00,-55.00],[-155.00,-56.00],[-150.00,-57.00],[-145.00,-58.00],[-140.00,-59.00],[-135.00,-60.00],[-130.00,-60.00],[-125.00,-61.00],[-120.00,-62.00],[-115.00,-63.00],[-110.00,-65.00],[-112.00,-60.00],[-113.00,-55.00],[-112.00,-50.00],[-111.00,-45.00],[-110.00,-38.00],[-109.50,-32.00],[-109.37,-27.12],[-112.00,-23.00],[-118.00,-20.00],[-125.00,-19.00],[-135.00,-18.50],[-145.00,-18.00],[-149.50,-17.55],[-155.00,-18.00],[-160.00,-19.00],[-165.00,-20.00],[-170.00,-20.50],[-175.20,-21.21],[-173.00,-25.00],[-170.00,-30.00],[-168.00,-35.00],[-167.00,-40.00],[-165.00,-45.00],[-160.00,-48.00],[-150.00,-50.00],[-140.00,-52.00],[-130.00,-53.00],[-120.00,-55.00],[-115.00,-58.00],[-110.00,-62.00],[-105.00,-65.00],[-100.00,-68.00],[-100.00,-71.00],[-95.00,-68.00],[-90.00,-65.00],[-85.00,-62.00],[-80.00,-60.00],[-75.00,-60.00],[-70.00,-58.00],[-65.00,-56.00],[-60.00,-55.00],[-55.00,-54.50],[-50.00,-54.50],[-45.00,-54.50],[-40.00,-54.50],[-38.00,-54.50],[-36.00,-54.00],[-30.00,-55.00],[-26.53,-58.00],[-28.00,-56.00],[-25.00,-52.00],[-20.00,-48.00],[-15.00,-44.00],[-10.00,-40.00],[0.00,-38.00],[10.00,-36.00],[18.42,-33.92],[17.00,-30.00],[15.00,-24.00],[12.00,-18.00],[9.00,-10.00],[5.00,-3.00],[0.00,3.00],[-5.00,8.00],[-10.00,14.00],[-14.00,20.00],[-16.00,26.00],[-14.00,30.00],[-11.00,34.00],[-8.50,38.00],[-6.50,42.00],[-5.50,46.00],[-4.14,50.38]]}""",
            CreatedDate = now,
        };

        // ── 11. Cook Third Voyage (1776-1779) ───────────────────
        yield return new FamousVoyage
        {
            Slug = "cook-third-voyage-1776",
            Title = "Cook's Third Voyage: Search for the Northwest Passage",
            StartYear = 1776,
            EndYear = 1779,
            PersonName = "Captain James Cook",
            VesselName = "HMS Resolution / HMS Discovery",
            DistanceNauticalMiles = 35000,
            CrewSize = 182,
            VesselType = "Sloop-of-war (converted collier)",
            VesselDescription = "HMS Resolution (462 tons, re-fitted from the second voyage) and the smaller HMS Discovery (299 tons, launched 1774 as the Whitby collier Diligence and commanded by Charles Clerke). Both were converted North Sea colliers -- Resolution now showing her age after years in Antarctic waters, with persistent leaks throughout the voyage.",
            Summary = "Cook's final voyage sought the Northwest Passage from the Pacific side. Departing Plymouth on 12 July 1776, he rounded the Cape, stopped at Tasmania and New Zealand, then sailed north through the Pacific. In January 1778 he became the first European to encounter the Hawaiian Islands, which he named the Sandwich Islands. Continuing to the northwest coast of America, Cook explored Nootka Sound, mapped the Alaskan coast, and sailed through the Bering Strait into the Arctic Ocean before ice forced a retreat. Returning to Hawaii to winter over, Cook was killed in a confrontation with Hawaiians at Kealakekua Bay on 14 February 1779.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.14,50.38],[-6.00,48.00],[-8.50,45.00],[-10.00,42.00],[-11.00,39.00],[-13.00,36.00],[-15.00,34.00],[-17.00,33.00],[-18.00,30.00],[-20.00,25.00],[-22.00,20.00],[-23.50,16.00],[-22.00,10.00],[-18.00,5.00],[-12.00,2.00],[-5.00,0.00],[2.00,-2.00],[8.00,-5.00],[12.00,-10.00],[14.50,-18.00],[17.00,-26.00],[18.42,-33.92],[20.00,-36.00],[25.00,-38.00],[32.00,-38.00],[38.00,-38.00],[47.00,-38.00],[55.00,-38.00],[65.00,-38.00],[75.00,-38.00],[85.00,-39.00],[95.00,-40.00],[105.00,-40.50],[115.00,-41.00],[125.00,-41.50],[135.00,-42.00],[140.00,-42.50],[145.00,-42.80],[147.33,-42.88],[148.00,-42.50],[150.00,-41.50],[153.00,-40.00],[158.00,-39.50],[163.00,-40.00],[167.00,-41.00],[170.26,-41.27],[172.00,-40.00],[174.00,-38.00],[176.00,-35.00],[178.00,-30.00],[-180.00,-27.00],[-178.00,-24.00],[-175.20,-21.21],[-172.00,-18.00],[-168.00,-14.00],[-164.00,-10.00],[-160.00,-5.00],[-158.00,0.00],[-156.00,5.00],[-155.00,10.00],[-155.00,15.00],[-155.50,19.88],[-154.00,22.00],[-150.00,25.00],[-145.00,28.00],[-140.00,32.00],[-135.00,36.00],[-130.00,39.00],[-126.60,49.60],[-128.00,51.00],[-130.00,53.00],[-133.00,55.00],[-135.00,57.00],[-140.00,58.50],[-145.00,59.50],[-150.00,60.00],[-155.00,60.50],[-158.00,61.00],[-162.00,62.00],[-165.00,63.00],[-167.00,64.50],[-168.00,65.50],[-169.00,66.50],[-170.00,68.00],[-169.00,66.50],[-167.00,64.50],[-165.00,63.00],[-162.00,61.00],[-160.00,58.00],[-158.00,55.00],[-157.00,50.00],[-156.00,45.00],[-155.50,40.00],[-155.50,35.00],[-155.50,30.00],[-155.50,25.00],[-155.50,19.88]]}""",
            CreatedDate = now,
        };

        // ── 12. La Perouse Expedition (1785-1788) ───────────────
        yield return new FamousVoyage
        {
            Slug = "la-perouse-expedition-1785",
            Title = "La Perouse's Ill-Fated Circumnavigation",
            StartYear = 1785,
            EndYear = 1788,
            PersonName = "Jean-Francois de Galaup, comte de La Perouse",
            VesselName = "Boussole / Astrolabe",
            DistanceNauticalMiles = 38000,
            CrewSize = 220,
            VesselType = "Frigate (storeship conversion)",
            VesselDescription = "The Boussole and Astrolabe, 500-ton French naval storeships converted into exploration frigates with reinforced hulls, scientific laboratories, and ample hold space for three years of provisions.",
            Summary = "Commissioned by Louis XVI as France's answer to Cook, La Perouse departed Brest on 1 August 1785 with two frigates and 220 men on one of the most ambitious scientific expeditions ever mounted. He rounded Cape Horn, visited Easter Island and Hawaii, surveyed the Alaskan coast (where 21 men drowned at Lituya Bay), and sailed to Monterey, California. Crossing the Pacific to Macau, he explored the coasts of Korea, Japan, and Sakhalin before reaching Kamchatka. Sailing south through Samoa -- where 12 men were killed in a clash on Tutuila -- he reached Botany Bay on 26 January 1788, just as the British First Fleet was founding Sydney. La Perouse sailed north from Botany Bay and was never seen again. Wreckage was found at Vanikoro in the Solomon Islands in 1827.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-4.49,48.39],[-6.00,47.00],[-8.50,45.00],[-10.00,42.00],[-11.00,39.00],[-13.00,36.00],[-15.00,34.00],[-17.00,33.00],[-18.00,30.00],[-20.00,25.00],[-22.00,20.00],[-23.50,16.00],[-24.00,12.00],[-25.00,8.00],[-27.00,4.00],[-30.00,0.00],[-33.00,-5.00],[-37.00,-10.00],[-40.00,-15.00],[-43.00,-20.00],[-46.00,-25.00],[-49.00,-30.00],[-52.00,-35.00],[-55.00,-40.00],[-58.00,-45.00],[-61.00,-48.00],[-63.00,-50.00],[-65.00,-53.00],[-67.00,-55.98],[-68.00,-56.00],[-70.00,-55.50],[-72.00,-53.00],[-74.00,-50.00],[-75.00,-46.00],[-75.00,-42.00],[-75.00,-38.00],[-75.00,-33.00],[-78.00,-30.00],[-82.00,-28.00],[-90.00,-27.50],[-100.00,-27.50],[-109.37,-27.12],[-115.00,-25.00],[-120.00,-22.00],[-130.00,-20.00],[-140.00,-18.00],[-150.00,-17.00],[-155.00,-15.00],[-156.00,-10.00],[-157.00,-5.00],[-157.50,0.00],[-157.00,5.00],[-156.50,10.00],[-156.00,15.00],[-156.00,20.90],[-155.00,25.00],[-152.00,30.00],[-148.00,35.00],[-145.00,40.00],[-142.00,45.00],[-140.00,50.00],[-139.75,58.65],[-138.00,55.00],[-135.00,50.00],[-130.00,45.00],[-126.00,40.00],[-121.89,36.60],[-125.00,33.00],[-130.00,30.00],[-135.00,27.00],[-140.00,24.00],[-145.00,22.00],[-150.00,21.00],[-155.00,20.00],[-160.00,18.00],[-165.00,16.00],[-170.00,14.00],[-175.00,12.00],[-180.00,10.00],[175.00,10.00],[170.00,10.00],[165.00,10.00],[160.00,10.00],[155.00,10.00],[150.00,10.00],[145.00,10.00],[140.00,10.00],[135.00,12.00],[130.00,14.00],[125.00,16.00],[120.00,18.00],[115.00,20.00],[113.55,22.20],[115.00,18.00],[118.00,15.00],[120.98,14.60],[122.00,16.00],[124.00,19.00],[126.00,22.00],[127.00,25.00],[128.00,28.00],[129.00,30.00],[129.88,32.75],[131.00,34.00],[133.00,36.00],[135.00,38.00],[135.00,39.00],[137.00,41.00],[139.00,43.00],[141.00,45.00],[142.00,46.00],[144.00,48.00],[148.00,50.00],[153.00,52.00],[158.65,53.02],[160.00,50.00],[163.00,45.00],[165.00,40.00],[168.00,35.00],[170.00,28.00],[172.00,22.00],[175.00,15.00],[178.00,10.00],[-180.00,5.00],[-178.00,0.00],[-175.00,-5.00],[-173.00,-10.00],[-170.80,-14.28],[-172.00,-16.00],[-175.00,-20.00],[-178.00,-25.00],[180.00,-28.00],[177.00,-30.00],[174.00,-32.00],[170.00,-33.00],[166.00,-34.00],[162.00,-34.00],[158.00,-34.00],[155.00,-34.00],[151.21,-33.86],[153.00,-30.00],[156.00,-25.00],[158.00,-20.00],[160.00,-16.00],[163.00,-14.00],[167.00,-12.30]]}""",
            CreatedDate = now,
        };

        // ── 13. HMS Bounty and Bligh's Open Boat (1789) ─────────
        // NOTE: bligh-open-boat-1789 exists in base pack with just
        // Bligh's track. This adds the Bounty's approach voyage.
        yield return new FamousVoyage
        {
            Slug = "bounty-full-voyage-1787",
            Title = "HMS Bounty: Outbound Voyage and Mutiny",
            StartYear = 1787,
            EndYear = 1789,
            PersonName = "Lt. William Bligh / Fletcher Christian",
            VesselName = "HMS Bounty",
            DistanceNauticalMiles = 27750,
            CrewSize = 46,
            VesselType = "Armed transport (converted merchantman)",
            VesselDescription = "HMS Bounty, a small 215-ton armed transport originally the merchant vessel Bethia, purchased and refitted by the Admiralty with a specially constructed greenhouse below decks for breadfruit plants.",
            Summary = "HMS Bounty departed Spithead on 23 December 1787 under Lieutenant William Bligh, bound for Tahiti to collect breadfruit plants for Caribbean slave plantations. After failing to round Cape Horn in fierce winter storms, Bligh turned east and reached Tahiti via the Cape of Good Hope -- sailing three-quarters of the way around the world. The crew spent five idyllic months in Tahiti before departing on 4 April 1789. Twenty-four days later, near Tofua in Tonga, Fletcher Christian led the most famous mutiny in maritime history. Bligh and 18 loyalists were cast adrift in a 23-foot launch; the mutineers eventually settled on Pitcairn Island.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-1.09,50.79],[-2.00,49.50],[-4.00,48.50],[-6.00,47.00],[-8.50,45.00],[-10.00,42.00],[-11.00,39.00],[-13.00,36.00],[-15.00,34.00],[-17.00,28.00],[-18.50,24.00],[-20.00,20.00],[-22.00,15.00],[-24.00,10.00],[-26.00,5.00],[-28.00,0.00],[-30.00,-5.00],[-32.00,-10.00],[-34.00,-15.00],[-36.00,-20.00],[-35.00,-25.00],[-30.00,-28.00],[-25.00,-30.00],[-20.00,-31.00],[-15.00,-32.00],[-10.00,-33.00],[-5.00,-33.50],[0.00,-34.00],[5.00,-34.00],[10.00,-34.00],[15.00,-34.00],[18.42,-33.92],[20.00,-34.50],[24.00,-36.00],[28.00,-37.00],[33.00,-37.50],[38.00,-38.00],[42.00,-38.00],[47.00,-38.00],[52.00,-38.00],[57.00,-38.00],[62.00,-38.00],[67.00,-38.00],[72.00,-38.00],[77.00,-38.00],[82.00,-37.50],[87.00,-37.00],[92.00,-36.00],[97.00,-35.00],[102.00,-34.00],[107.00,-33.00],[110.00,-32.50],[113.00,-32.00],[115.86,-31.95],[118.00,-33.00],[122.00,-35.00],[126.00,-37.00],[130.00,-39.00],[134.00,-40.00],[138.00,-41.00],[142.00,-42.00],[145.00,-42.50],[147.33,-42.88],[148.50,-42.00],[150.00,-40.00],[151.00,-38.00],[151.50,-36.00],[151.21,-33.86],[152.00,-31.00],[153.00,-28.00],[154.00,-25.00],[155.00,-22.00],[-180.00,-20.00],[-175.00,-19.00],[-170.00,-18.50],[-165.00,-18.00],[-160.00,-18.00],[-155.00,-17.80],[-149.50,-17.55],[-152.00,-18.00],[-155.00,-18.50],[-158.00,-19.00],[-162.00,-19.50],[-165.00,-19.50],[-168.00,-19.50],[-172.00,-19.60],[-175.07,-19.75]]}""",
            CreatedDate = now,
        };

        // ── 14. Clipper Tea Race Route ──────────────────────────
        yield return new FamousVoyage
        {
            Slug = "clipper-tea-race-route-1866",
            Title = "The Great Tea Race of 1866",
            StartYear = 1866,
            EndYear = 1866,
            PersonName = "Various (Ariel, Taeping, Serica, Fiery Cross, Taitsing)",
            VesselName = "Clipper ships (composite construction)",
            DistanceNauticalMiles = 14000,
            CrewSize = 30,
            VesselType = "Clipper (composite construction)",
            VesselDescription = "Extreme composite clipper ships with iron frames and teak planking, carrying vast spreads of canvas on three masts -- built purely for speed on the China tea run. Typical dimensions ran 180-215 feet in length with gross tonnages of 800-1,000 tons.",
            Summary = "The Great Tea Race of 1866 was the most famous clipper race in history. Fiery Cross departed Fuzhou (Foochow) on 29 May 1866, with Ariel, Taeping, and Serica following on 30 May and Taitsing on 31 May -- all loaded with the season's first tea, worth a premium of ten shillings per ton to the winner plus a bonus to the crew. After 99 days racing 14,000 nautical miles through the South China Sea, Indian Ocean, and up the Atlantic, Ariel and Taeping raced neck-and-neck up the English Channel. On 6 September 1866 Taeping docked at the London Docks just twenty-eight minutes ahead of Ariel at the East India Docks, with Serica arriving on the same tide -- so close that the owners agreed to share the prize. The race marked the zenith of the clipper ship era; the opening of the Suez Canal three years later would doom the tea clippers to obsolescence.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[119.30,26.06],[118.00,24.00],[116.00,21.00],[114.00,18.00],[112.00,15.00],[110.00,12.00],[109.00,9.00],[108.00,7.00],[106.50,4.00],[105.00,2.00],[104.00,0.00],[103.50,-2.00],[103.00,-4.00],[105.87,-6.12],[103.00,-7.00],[100.00,-8.00],[97.00,-9.00],[94.00,-9.50],[91.00,-10.00],[88.00,-10.00],[85.00,-10.00],[82.00,-10.00],[79.00,-10.00],[76.00,-10.00],[73.00,-10.50],[70.00,-11.00],[67.00,-12.00],[64.00,-13.00],[61.00,-14.00],[58.00,-15.00],[55.00,-16.00],[52.00,-17.00],[49.00,-17.50],[46.00,-18.00],[43.00,-18.00],[40.00,-19.00],[37.00,-21.00],[34.00,-24.00],[31.00,-27.00],[28.00,-29.00],[25.00,-31.00],[22.00,-33.00],[20.00,-34.00],[18.47,-34.36],[17.00,-33.00],[15.50,-30.00],[14.00,-27.00],[12.50,-23.00],[11.00,-18.00],[9.00,-13.00],[7.00,-8.00],[5.00,-3.00],[3.00,2.00],[0.00,6.00],[-3.00,9.00],[-6.00,12.00],[-8.00,15.00],[-10.00,18.00],[-12.00,22.00],[-14.00,26.00],[-15.00,30.00],[-13.00,34.00],[-11.00,38.00],[-9.00,42.00],[-7.00,45.00],[-5.00,48.00],[-3.00,49.50],[-1.00,50.00],[0.10,51.50]]}""",
            CreatedDate = now,
        };

        // ── 15. Nantucket Whaling Route ─────────────────────────
        yield return new FamousVoyage
        {
            Slug = "nantucket-whaling-pacific-route",
            Title = "The Nantucket Whaling Route to the Pacific",
            StartYear = 1791,
            EndYear = 1860,
            PersonName = "Various (Nantucket and New Bedford whalers)",
            VesselName = "Various whaleships",
            DistanceNauticalMiles = 25000,
            CrewSize = 30,
            VesselType = "Whaleship (ship-rigged bark)",
            VesselDescription = "Bluff-bowed, heavily built New England whaleships with brick tryworks on deck for rendering blubber, carrying six whaleboats and provisions for a three-to-four-year voyage.",
            Summary = "From the 1790s through the 1860s, American whalers from Nantucket and New Bedford followed a well-established route to the rich Pacific whaling grounds. Ships rode the Gulf Stream to the Azores, sailed south past the Cape Verde Islands, called at Brazilian ports, and rounded Cape Horn into the Pacific. They hunted sperm whales on the 'offshore ground' west of Peru, resupplied at the Galapagos or Hawaiian Islands, and ranged as far as the Japan Ground and the Arctic. A typical voyage lasted three to four years. The Essex, sunk by a sperm whale in 1820 and immortalized in Moby-Dick, was on this route when disaster struck.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-70.10,41.28],[-68.00,41.00],[-65.00,40.50],[-60.00,40.00],[-55.00,39.50],[-50.00,39.00],[-45.00,38.50],[-40.00,38.00],[-35.00,38.20],[-30.00,38.50],[-28.00,38.50],[-30.00,36.00],[-30.00,33.00],[-28.00,30.00],[-27.00,27.00],[-26.00,24.00],[-25.00,21.00],[-25.00,17.00],[-26.00,13.00],[-28.00,9.00],[-30.00,5.00],[-32.00,1.00],[-34.00,-3.00],[-36.00,-7.00],[-38.00,-11.00],[-40.00,-15.00],[-41.50,-18.00],[-43.17,-22.91],[-45.00,-26.00],[-47.00,-29.00],[-49.00,-32.00],[-51.00,-35.00],[-53.00,-38.00],[-55.00,-40.00],[-57.00,-43.00],[-59.00,-46.00],[-61.00,-48.00],[-63.00,-50.00],[-65.00,-52.00],[-66.00,-54.00],[-67.00,-55.98],[-68.00,-56.50],[-69.50,-56.00],[-71.00,-55.00],[-73.00,-53.00],[-74.50,-50.00],[-75.50,-47.00],[-76.00,-43.00],[-76.00,-39.00],[-75.50,-35.00],[-75.00,-33.00],[-76.00,-28.00],[-78.00,-23.00],[-80.00,-18.00],[-82.00,-13.00],[-84.00,-8.00],[-87.00,-4.00],[-89.50,-1.50],[-90.50,-0.90],[-92.00,-1.00],[-95.00,-2.00],[-98.00,-3.50],[-100.00,-5.00],[-103.00,-4.00],[-106.00,-3.00],[-110.00,-2.00],[-115.00,-1.50],[-120.00,-1.00],[-125.00,-0.50],[-130.00,0.00],[-135.00,2.00],[-140.00,5.00],[-145.00,8.00],[-148.00,11.00],[-151.00,14.00],[-153.00,17.00],[-155.50,19.88],[-157.00,22.00],[-158.00,25.00],[-159.00,28.00],[-160.00,30.00],[-163.00,32.00],[-168.00,33.00],[-175.00,34.00],[180.00,34.50],[175.00,34.50],[170.00,35.00],[165.00,35.00],[160.00,35.00],[155.00,35.00],[150.00,35.00],[145.00,35.00]]}""",
            CreatedDate = now,
        };
    }

    //  VOYAGE WAYPOINTS — named stops along each voyage

    public IEnumerable<VoyageWaypointSeedStub> GetVoyageWaypoints()
    {
        // ── 1. Dias Rounds the Cape of Good Hope (1487-1488) ────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 0,
            Name = "Lisbon",
            Latitude = 38.71,
            Longitude = -9.14,
            EventDescription = "Departed with two caravels and a supply ship on orders from King Joao II to find the sea route around Africa.",
            EventDate = "August 1487",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 1,
            Name = "Cape Bojador",
            Latitude = 26.13,
            Longitude = -14.50,
            EventDescription = "Passed the once-feared psychological barrier of European exploration.",
            EventDate = "September 1487",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 2,
            Name = "Elmina (Sao Jorge da Mina)",
            Latitude = 5.08,
            Longitude = -1.35,
            EventDescription = "Resupplied at the Portuguese Gold Coast trading post.",
            EventDate = "October 1487",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 3,
            Name = "Angola Coast",
            Latitude = -8.80,
            Longitude = 13.00,
            EventDescription = "Left the supply ship anchored here and continued south with two caravels.",
            EventDate = "December 1487",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 4,
            Name = "Storm — Blown Offshore",
            Latitude = -33.00,
            Longitude = 5.00,
            EventDescription = "Fierce storms drove the fleet far south and west for thirteen days, unknowingly carrying them past the Cape.",
            EventDate = "January 1488",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 5,
            Name = "Mossel Bay",
            Latitude = -34.18,
            Longitude = 22.15,
            EventDescription = "First landfall after the storm — Dias realized he had rounded Africa when the coast trended northeast.",
            EventDate = "February 1488",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 6,
            Name = "Algoa Bay (Port Elizabeth)",
            Latitude = -33.80,
            Longitude = 26.00,
            EventDescription = "Farthest point east — the crew refused to continue and Dias reluctantly turned back.",
            EventDate = "March 1488",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 7,
            Name = "Cape of Good Hope",
            Latitude = -34.36,
            Longitude = 18.47,
            EventDescription = "On the return leg, Dias finally sighted the great headland he named Cabo das Tormentas (Cape of Storms).",
            EventDate = "May 1488",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "dias-cape-good-hope-1487",
            SortOrder = 8,
            Name = "Lisbon",
            Latitude = 38.71,
            Longitude = -9.14,
            EventDescription = "Returned to Lisbon after sixteen months at sea, proving the Indian Ocean was reachable by sea.",
            EventDate = "December 1488",
            Kind = 4,
        };

        // ── 2. Columbus' Second Voyage (1493-1496) ──────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 0,
            Name = "Cadiz",
            Latitude = 36.53,
            Longitude = -6.30,
            EventDescription = "Departed with a grand fleet of 17 ships and 1,200 men — soldiers, settlers, priests, and craftsmen.",
            EventDate = "25 September 1493",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 1,
            Name = "Canary Islands",
            Latitude = 28.10,
            Longitude = -15.40,
            EventDescription = "Final provisioning stop before the Atlantic crossing, following the established trade wind route.",
            EventDate = "October 1493",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 2,
            Name = "Dominica",
            Latitude = 15.42,
            Longitude = -61.37,
            EventDescription = "First landfall in the New World — named for the Sunday of arrival.",
            EventDate = "3 November 1493",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 3,
            Name = "Guadeloupe",
            Latitude = 16.25,
            Longitude = -61.70,
            EventDescription = "Brief stop for water and exploration of the island's lush interior.",
            EventDate = "November 1493",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 4,
            Name = "Puerto Rico",
            Latitude = 18.20,
            Longitude = -66.50,
            EventDescription = "Columbus named it San Juan Bautista; the fleet anchored briefly on the western coast.",
            EventDate = "November 1493",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 5,
            Name = "La Navidad, Hispaniola",
            Latitude = 19.80,
            Longitude = -72.34,
            EventDescription = "Found the first settlement destroyed and all 39 men dead — founded the new town of La Isabela nearby.",
            EventDate = "Late November 1493",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 6,
            Name = "Jamaica",
            Latitude = 18.11,
            Longitude = -77.00,
            EventDescription = "Explored the northern coast of Jamaica, becoming the first Europeans to visit the island.",
            EventDate = "May 1494",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 7,
            Name = "Southern Cuba",
            Latitude = 22.00,
            Longitude = -82.00,
            EventDescription = "Sailed along Cuba's southern coast, convinced it was a peninsula of mainland Asia.",
            EventDate = "June 1494",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-second-voyage-1493",
            SortOrder = 8,
            Name = "Cadiz",
            Latitude = 36.53,
            Longitude = -6.30,
            EventDescription = "Returned to Spain after nearly three years, with limited gold but extensive geographic knowledge.",
            EventDate = "11 June 1496",
            Kind = 4,
        };

        // ── 3. Columbus' Third Voyage (1498) ────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-third-voyage-1498",
            SortOrder = 0,
            Name = "Sanlucar de Barrameda",
            Latitude = 36.78,
            Longitude = -6.35,
            EventDescription = "Departed with six ships on a more southerly route than previous voyages.",
            EventDate = "30 May 1498",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-third-voyage-1498",
            SortOrder = 1,
            Name = "Cape Verde Islands",
            Latitude = 14.90,
            Longitude = -23.50,
            EventDescription = "Provisioning stop; three ships were sent directly to Hispaniola while Columbus took the southern route.",
            EventDate = "June 1498",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-third-voyage-1498",
            SortOrder = 2,
            Name = "The Doldrums",
            Latitude = 8.00,
            Longitude = -40.00,
            EventDescription = "Becalmed for eight sweltering days near the equator in windless, oppressive heat.",
            EventDate = "July 1498",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-third-voyage-1498",
            SortOrder = 3,
            Name = "Trinidad",
            Latitude = 10.44,
            Longitude = -61.50,
            EventDescription = "Sighted three peaks on the southern horizon — named the island for the Holy Trinity.",
            EventDate = "31 July 1498",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-third-voyage-1498",
            SortOrder = 4,
            Name = "Gulf of Paria (Venezuela coast)",
            Latitude = 10.50,
            Longitude = -64.00,
            EventDescription = "First recorded European landing on the South American mainland — Columbus initially believed it was a large island.",
            EventDate = "5 August 1498",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-third-voyage-1498",
            SortOrder = 5,
            Name = "Santo Domingo, Hispaniola",
            Latitude = 18.47,
            Longitude = -69.89,
            EventDescription = "Arrived to find the colony in turmoil; Columbus was eventually arrested and sent back to Spain in chains.",
            EventDate = "August 1498",
            Kind = 4,
        };

        // ── 4. Columbus' Fourth Voyage (1502-1504) ──────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-fourth-voyage-1502",
            SortOrder = 0,
            Name = "Cadiz",
            Latitude = 36.53,
            Longitude = -6.30,
            EventDescription = "Departed on his final voyage with four small caravels, seeking a strait to the Indian Ocean.",
            EventDate = "9 May 1502",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-fourth-voyage-1502",
            SortOrder = 1,
            Name = "Martinique",
            Latitude = 14.67,
            Longitude = -61.00,
            EventDescription = "Landfall in the Lesser Antilles after a fast 21-day crossing.",
            EventDate = "15 June 1502",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-fourth-voyage-1502",
            SortOrder = 2,
            Name = "Santo Domingo",
            Latitude = 18.47,
            Longitude = -69.89,
            EventDescription = "Refused entry to the harbor by the new governor — Columbus warned of an approaching hurricane, which was ignored.",
            EventDate = "29 June 1502",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-fourth-voyage-1502",
            SortOrder = 3,
            Name = "Bay Islands (Honduras)",
            Latitude = 16.00,
            Longitude = -85.97,
            EventDescription = "Encountered a large Maya trading canoe — the first European contact with a Mesoamerican civilization.",
            EventDate = "30 July 1502",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-fourth-voyage-1502",
            SortOrder = 4,
            Name = "Mosquito Coast (Nicaragua/Costa Rica)",
            Latitude = 14.70,
            Longitude = -83.50,
            EventDescription = "Battled fierce storms for weeks along the Central American coast.",
            EventDate = "September 1502",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-fourth-voyage-1502",
            SortOrder = 5,
            Name = "Veragua (Panama)",
            Latitude = 9.40,
            Longitude = -79.50,
            EventDescription = "Attempted to establish a trading post at the Rio Belen; driven off by hostile Guaymi warriors.",
            EventDate = "January 1503",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "columbus-fourth-voyage-1502",
            SortOrder = 6,
            Name = "Jamaica (St. Ann's Bay)",
            Latitude = 18.43,
            Longitude = -77.95,
            EventDescription = "Beached the worm-eaten ships; marooned for over a year before rescue arrived from Hispaniola.",
            EventDate = "25 June 1503",
            Kind = 4,
        };

        // ── 5. Balboa's Crossing (1513) ─────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "balboa-pacific-1513",
            SortOrder = 0,
            Name = "Santo Domingo",
            Latitude = 18.47,
            Longitude = -69.89,
            EventDescription = "Original departure point from the Spanish colonial capital.",
            EventDate = "1510",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "balboa-pacific-1513",
            SortOrder = 1,
            Name = "Santa Maria la Antigua del Darien",
            Latitude = 8.50,
            Longitude = -77.00,
            EventDescription = "Caribbean settlement and staging point for the overland expedition across the isthmus.",
            EventDate = "1 September 1513",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "balboa-pacific-1513",
            SortOrder = 2,
            Name = "Isthmus Ridge",
            Latitude = 8.40,
            Longitude = -77.73,
            EventDescription = "Ascended a peak on 25 September and became the first European to sight the Pacific from the Americas.",
            EventDate = "25 September 1513",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "balboa-pacific-1513",
            SortOrder = 3,
            Name = "Gulf of San Miguel (Pacific shore)",
            Latitude = 7.90,
            Longitude = -79.50,
            EventDescription = "Waded into the Pacific in full armor, sword in hand, and claimed the entire 'South Sea' for Spain.",
            EventDate = "29 September 1513",
            Kind = 4,
        };

        // ── 6. Elcano Completes the First Circumnavigation (1521-1522) ──
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "elcano-return-1521",
            SortOrder = 0,
            Name = "Tidore (Moluccas)",
            Latitude = 0.77,
            Longitude = 127.38,
            EventDescription = "Departed the Spice Islands with a cargo of cloves aboard the battered Victoria.",
            EventDate = "21 December 1521",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "elcano-return-1521",
            SortOrder = 1,
            Name = "Timor",
            Latitude = -8.00,
            Longitude = 125.50,
            EventDescription = "Final stop in the East Indies; took on provisions before the Indian Ocean crossing.",
            EventDate = "February 1522",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "elcano-return-1521",
            SortOrder = 2,
            Name = "Open Indian Ocean",
            Latitude = -12.00,
            Longitude = 65.00,
            EventDescription = "Months of open-ocean sailing across the Indian Ocean; scurvy and starvation decimated the crew.",
            EventDate = "March-April 1522",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "elcano-return-1521",
            SortOrder = 3,
            Name = "Cape of Good Hope",
            Latitude = -34.36,
            Longitude = 18.47,
            EventDescription = "Rounded the Cape on 19 May 1522, completing the proof that the world could be circumnavigated by sea.",
            EventDate = "19 May 1522",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "elcano-return-1521",
            SortOrder = 4,
            Name = "Cape Verde Islands",
            Latitude = 16.00,
            Longitude = -23.50,
            EventDescription = "Stopped for desperately needed provisions; 13 crew were arrested by the Portuguese.",
            EventDate = "July 1522",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "elcano-return-1521",
            SortOrder = 5,
            Name = "Sanlucar de Barrameda",
            Latitude = 36.78,
            Longitude = -6.35,
            EventDescription = "Just 18 emaciated survivors of the original 270 completed the first circumnavigation of the globe.",
            EventDate = "6 September 1522",
            Kind = 4,
        };

        // ── 7. Drake's Circumnavigation (1577-1580) ─────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 0,
            Name = "Plymouth",
            Latitude = 50.38,
            Longitude = -4.14,
            EventDescription = "Departed with five ships and 164 men, secretly commissioned by Elizabeth I to raid Spanish possessions.",
            EventDate = "13 December 1577",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 1,
            Name = "Cape Verde Islands",
            Latitude = 14.90,
            Longitude = -23.50,
            EventDescription = "Captured a Portuguese merchant ship and its experienced pilot.",
            EventDate = "January 1578",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 2,
            Name = "Port San Julian (Patagonia)",
            Latitude = -49.30,
            Longitude = -67.70,
            EventDescription = "Wintered here; executed Thomas Doughty for mutiny at the same site where Magellan had executed mutineers 58 years earlier.",
            EventDate = "June-August 1578",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 3,
            Name = "Strait of Magellan",
            Latitude = -52.50,
            Longitude = -70.90,
            EventDescription = "Passed through the strait in just 16 days — remarkably fast — before storms drove the fleet south.",
            EventDate = "September 1578",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 4,
            Name = "Drake Passage",
            Latitude = -56.00,
            Longitude = -69.00,
            EventDescription = "Blown far south by storms, discovering that Tierra del Fuego was an island — not part of Terra Australis.",
            EventDate = "October 1578",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 5,
            Name = "Valparaiso",
            Latitude = -33.00,
            Longitude = -71.60,
            EventDescription = "Raided the unsuspecting port and captured a ship laden with gold.",
            EventDate = "December 1578",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 6,
            Name = "Callao (Lima)",
            Latitude = -12.00,
            Longitude = -77.00,
            EventDescription = "Raided Lima's port and captured the treasure galleon Nuestra Senora de la Concepcion.",
            EventDate = "February 1579",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 7,
            Name = "Nova Albion (near San Francisco)",
            Latitude = 37.80,
            Longitude = -122.40,
            EventDescription = "Careened the Golden Hind and claimed the land for Queen Elizabeth.",
            EventDate = "June-July 1579",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 8,
            Name = "Moluccas (Ternate)",
            Latitude = 0.77,
            Longitude = 127.00,
            EventDescription = "Loaded six tons of cloves and forged an alliance with the Sultan of Ternate against the Portuguese.",
            EventDate = "November 1579",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 9,
            Name = "Cape of Good Hope",
            Latitude = -33.92,
            Longitude = 18.42,
            EventDescription = "Rounded the Cape on the homeward leg, completing the circumnavigation's most dangerous passage.",
            EventDate = "June 1580",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "drake-circumnavigation-detailed-1577",
            SortOrder = 10,
            Name = "Plymouth",
            Latitude = 50.38,
            Longitude = -4.14,
            EventDescription = "Returned with treasure worth more than the Crown's annual revenue. Elizabeth knighted Drake aboard the Golden Hind.",
            EventDate = "26 September 1580",
            Kind = 4,
        };

        // ── 8. Tasman's Voyage (1642-1643) ──────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 0,
            Name = "Batavia (Jakarta)",
            Latitude = -6.12,
            Longitude = 106.85,
            EventDescription = "Departed the VOC headquarters with orders to explore the unknown southern land.",
            EventDate = "14 August 1642",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 1,
            Name = "Mauritius",
            Latitude = -20.10,
            Longitude = 57.55,
            EventDescription = "Provisioned at the Dutch colony before sailing south into unknown waters.",
            EventDate = "October 1642",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 2,
            Name = "Roaring Forties (49 degrees S)",
            Latitude = -49.00,
            Longitude = 90.00,
            EventDescription = "Reached latitude 49 degrees south before turning east, battered by gales in the Roaring Forties.",
            EventDate = "November 1642",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 3,
            Name = "Van Diemen's Land (Tasmania)",
            Latitude = -42.88,
            Longitude = 147.33,
            EventDescription = "First European to sight this island — named it for the VOC Governor-General.",
            EventDate = "24 November 1642",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 4,
            Name = "Murderers Bay (Golden Bay, New Zealand)",
            Latitude = -41.05,
            Longitude = 172.60,
            EventDescription = "First European contact with Maori — four crew killed in a clash with war canoes.",
            EventDate = "18 December 1642",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 5,
            Name = "Three Kings Islands (New Zealand)",
            Latitude = -34.15,
            Longitude = 172.15,
            EventDescription = "Sighted on Epiphany (Three Kings Day); unable to land due to surf.",
            EventDate = "6 January 1643",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 6,
            Name = "Tongatapu (Tonga)",
            Latitude = -21.21,
            Longitude = -175.20,
            EventDescription = "Discovered the Tongan archipelago; friendly reception by islanders.",
            EventDate = "21 January 1643",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 7,
            Name = "Fiji",
            Latitude = -18.00,
            Longitude = 178.00,
            EventDescription = "Sighted the Fijian islands but did not land — navigated carefully through reef-strewn waters.",
            EventDate = "February 1643",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "tasman-first-voyage-1642",
            SortOrder = 8,
            Name = "Batavia (Jakarta)",
            Latitude = -6.12,
            Longitude = 106.85,
            EventDescription = "Returned having circumnavigated Australia without ever seeing it — the VOC considered the voyage a commercial failure.",
            EventDate = "15 June 1643",
            Kind = 4,
        };

        // ── 9. Cook's First Voyage (1768-1771) ──────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 0,
            Name = "Plymouth",
            Latitude = 50.38,
            Longitude = -4.14,
            EventDescription = "Departed in the converted Whitby collier Endeavour with 94 men, including Joseph Banks and Daniel Solander.",
            EventDate = "26 August 1768",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 1,
            Name = "Madeira",
            Latitude = 32.87,
            Longitude = -17.00,
            EventDescription = "Provisioned with wine and fresh food for the long voyage south.",
            EventDate = "September 1768",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 2,
            Name = "Rio de Janeiro",
            Latitude = -22.91,
            Longitude = -43.17,
            EventDescription = "Resupplied despite tensions with the Portuguese viceroy, who suspected the Endeavour of smuggling.",
            EventDate = "November 1768",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 3,
            Name = "Cape Horn",
            Latitude = -55.98,
            Longitude = -67.00,
            EventDescription = "Rounded Cape Horn in remarkably fine weather for the season.",
            EventDate = "January 1769",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 4,
            Name = "Tahiti (Matavai Bay)",
            Latitude = -17.55,
            Longitude = -149.50,
            EventDescription = "Observed the Transit of Venus on 3 June 1769 — the primary mission objective.",
            EventDate = "13 April - 13 July 1769",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 5,
            Name = "New Zealand (Poverty Bay)",
            Latitude = -38.68,
            Longitude = 178.02,
            EventDescription = "First landfall in New Zealand; circumnavigated and charted both islands over six months.",
            EventDate = "7 October 1769",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 6,
            Name = "Botany Bay (Australia)",
            Latitude = -33.86,
            Longitude = 151.21,
            EventDescription = "First European landing on the east coast of Australia — Banks collected hundreds of new plant species.",
            EventDate = "29 April 1770",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 7,
            Name = "Endeavour River (Great Barrier Reef)",
            Latitude = -15.47,
            Longitude = 145.25,
            EventDescription = "Grounded on the Great Barrier Reef on 11 June; seven weeks of repairs at the Endeavour River saved the ship.",
            EventDate = "June-August 1770",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 8,
            Name = "Batavia (Jakarta)",
            Latitude = -6.12,
            Longitude = 106.85,
            EventDescription = "Refitted the Endeavour; malaria and dysentery killed 30 men during the stopover.",
            EventDate = "October 1770",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 9,
            Name = "Cape of Good Hope",
            Latitude = -33.92,
            Longitude = 18.42,
            EventDescription = "Final major resupply stop before the homeward Atlantic crossing.",
            EventDate = "March 1771",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-first-voyage-detailed-1768",
            SortOrder = 10,
            Name = "Plymouth",
            Latitude = 50.38,
            Longitude = -4.14,
            EventDescription = "Returned after nearly three years with a wealth of scientific data, charts, and natural history specimens.",
            EventDate = "13 July 1771",
            Kind = 4,
        };

        // ── 10. Cook's Second Voyage (1772-1775) ────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 0,
            Name = "Plymouth",
            Latitude = 50.38,
            Longitude = -4.14,
            EventDescription = "Departed with HMS Resolution and HMS Adventure, carrying the first marine chronometer for longitude tests.",
            EventDate = "13 July 1772",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 1,
            Name = "Cape Town",
            Latitude = -33.92,
            Longitude = 18.42,
            EventDescription = "Final resupply before pushing south into the unknown Antarctic seas.",
            EventDate = "October 1772",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 2,
            Name = "Antarctic Circle (first crossing)",
            Latitude = -66.50,
            Longitude = 30.00,
            EventDescription = "Became the first commander to cross the Antarctic Circle on 17 January 1773.",
            EventDate = "17 January 1773",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 3,
            Name = "New Zealand (Queen Charlotte Sound)",
            Latitude = -41.27,
            Longitude = 174.00,
            EventDescription = "Rendezvous point between the separated ships; Adventure's crew lost 10 men to a Maori attack.",
            EventDate = "May 1773",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 4,
            Name = "Easter Island (Rapa Nui)",
            Latitude = -27.12,
            Longitude = -109.37,
            EventDescription = "Visited the mysterious moai statues — Cook found the islanders impoverished and the statues toppled.",
            EventDate = "March 1774",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 5,
            Name = "Tahiti",
            Latitude = -17.55,
            Longitude = -149.50,
            EventDescription = "Returned to the familiar anchorage at Matavai Bay to rest and refit.",
            EventDate = "April 1774",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 6,
            Name = "Tonga",
            Latitude = -21.21,
            Longitude = -175.20,
            EventDescription = "Named them the 'Friendly Islands' for the warm reception — unaware the chiefs had debated killing the crew.",
            EventDate = "June 1774",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 7,
            Name = "Farthest South (71 degrees 10 minutes S)",
            Latitude = -71.17,
            Longitude = -100.00,
            EventDescription = "Reached 71 degrees 10 minutes south — a record that stood for 49 years until James Weddell reached 74 degrees 15 minutes south in 1823.",
            EventDate = "30 January 1774",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 8,
            Name = "South Georgia",
            Latitude = -54.50,
            Longitude = -38.00,
            EventDescription = "Discovered and charted this desolate sub-Antarctic island.",
            EventDate = "January 1775",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 9,
            Name = "Cape Town",
            Latitude = -33.92,
            Longitude = 18.42,
            EventDescription = "Final stop before the homeward leg — refitted and provisioned.",
            EventDate = "March 1775",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-second-voyage-1772",
            SortOrder = 10,
            Name = "Plymouth",
            Latitude = 50.38,
            Longitude = -4.14,
            EventDescription = "Returned having disproved the habitable southern continent while charting vast stretches of the Pacific and Antarctic.",
            EventDate = "30 July 1775",
            Kind = 4,
        };

        // ── 11. Cook's Third Voyage (1776-1779) ─────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 0,
            Name = "Plymouth",
            Latitude = 50.38,
            Longitude = -4.14,
            EventDescription = "Departed seeking the Northwest Passage from the Pacific side — Cook's final voyage.",
            EventDate = "12 July 1776",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 1,
            Name = "Cape Town",
            Latitude = -33.92,
            Longitude = 18.42,
            EventDescription = "Provisioned before rounding the Cape into the Indian Ocean.",
            EventDate = "November 1776",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 2,
            Name = "Van Diemen's Land (Tasmania)",
            Latitude = -42.88,
            Longitude = 147.33,
            EventDescription = "Anchored at Adventure Bay for wood and water.",
            EventDate = "January 1777",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 3,
            Name = "New Zealand (Queen Charlotte Sound)",
            Latitude = -41.27,
            Longitude = 170.26,
            EventDescription = "Final visit to the familiar anchorage before sailing north.",
            EventDate = "February 1777",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 4,
            Name = "Tonga",
            Latitude = -21.21,
            Longitude = -175.20,
            EventDescription = "Returned to the 'Friendly Islands' — elaborate entertainments staged by the Tongan chiefs.",
            EventDate = "April-July 1777",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 5,
            Name = "Tahiti",
            Latitude = -17.55,
            Longitude = -149.50,
            EventDescription = "Visited Matavai Bay once more before heading north into unknown waters.",
            EventDate = "August 1777",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 6,
            Name = "Hawaii (Kauai)",
            Latitude = 19.88,
            Longitude = -155.50,
            EventDescription = "First European contact with the Hawaiian Islands — Cook named them the Sandwich Islands.",
            EventDate = "18 January 1778",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 7,
            Name = "Nootka Sound (Vancouver Island)",
            Latitude = 49.60,
            Longitude = -126.60,
            EventDescription = "Spent a month repairing ships and trading with the Nuu-chah-nulth people.",
            EventDate = "March-April 1778",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 8,
            Name = "Bering Strait",
            Latitude = 66.50,
            Longitude = -169.00,
            EventDescription = "Sailed through the strait into the Arctic Ocean — blocked by impenetrable pack ice at 70 degrees north.",
            EventDate = "August 1778",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "cook-third-voyage-1776",
            SortOrder = 9,
            Name = "Kealakekua Bay, Hawaii",
            Latitude = 19.48,
            Longitude = -155.93,
            EventDescription = "Cook was killed in a confrontation with Hawaiians on 14 February 1779.",
            EventDate = "14 February 1779",
            Kind = 4,
        };

        // ── 12. La Perouse Expedition (1785-1788) ───────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 0,
            Name = "Brest",
            Latitude = 48.39,
            Longitude = -4.49,
            EventDescription = "Departed with two frigates and 220 men on one of the most ambitious scientific expeditions ever mounted.",
            EventDate = "1 August 1785",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 1,
            Name = "Cape Horn",
            Latitude = -55.98,
            Longitude = -67.00,
            EventDescription = "Rounded Cape Horn in good weather after provisioning in Brazil.",
            EventDate = "February 1786",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 2,
            Name = "Easter Island",
            Latitude = -27.12,
            Longitude = -109.37,
            EventDescription = "Spent a day surveying the moai statues and observing the islanders.",
            EventDate = "April 1786",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 3,
            Name = "Hawaii (Maui)",
            Latitude = 20.90,
            Longitude = -156.00,
            EventDescription = "Brief stop to trade with Hawaiians — La Perouse was careful to avoid Cook's fate.",
            EventDate = "May 1786",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 4,
            Name = "Lituya Bay (Alaska)",
            Latitude = 58.65,
            Longitude = -139.75,
            EventDescription = "Disaster struck when 21 men drowned as their boats were swept out by the bay's treacherous tidal bore.",
            EventDate = "July 1786",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 5,
            Name = "Monterey (California)",
            Latitude = 36.60,
            Longitude = -121.89,
            EventDescription = "Visited the Spanish mission and presidio at Monterey.",
            EventDate = "September 1786",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 6,
            Name = "Macau",
            Latitude = 22.20,
            Longitude = 113.55,
            EventDescription = "Sold furs acquired in Alaska and sent dispatches and journals back to France.",
            EventDate = "January 1787",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 7,
            Name = "Sakhalin Island",
            Latitude = 46.00,
            Longitude = 142.00,
            EventDescription = "Explored the coasts of Korea, Japan, and Sakhalin — charted the strait between Sakhalin and Hokkaido.",
            EventDate = "July 1787",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 8,
            Name = "Petropavlovsk (Kamchatka)",
            Latitude = 53.02,
            Longitude = 158.65,
            EventDescription = "Sent Barthelemy de Lesseps overland across Siberia to deliver journals to Paris — the only member to survive.",
            EventDate = "September 1787",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 9,
            Name = "Tutuila (Samoa)",
            Latitude = -14.28,
            Longitude = -170.80,
            EventDescription = "Twelve men killed in a violent clash with Samoans — La Perouse was deeply shaken.",
            EventDate = "December 1787",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 10,
            Name = "Botany Bay (Sydney)",
            Latitude = -33.86,
            Longitude = 151.21,
            EventDescription = "Arrived just as the British First Fleet was founding Sydney — last confirmed sighting of the expedition.",
            EventDate = "26 January 1788",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "la-perouse-expedition-1785",
            SortOrder = 11,
            Name = "Vanikoro (Solomon Islands)",
            Latitude = -12.30,
            Longitude = 167.00,
            EventDescription = "Both ships wrecked on the reef — wreckage discovered in 1827; La Perouse and all hands lost.",
            EventDate = "1788",
            Kind = 4,
        };

        // ── 13. HMS Bounty (1787-1789) ──────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "bounty-full-voyage-1787",
            SortOrder = 0,
            Name = "Spithead (Portsmouth)",
            Latitude = 50.79,
            Longitude = -1.09,
            EventDescription = "Departed under Lt. William Bligh, bound for Tahiti to collect breadfruit plants.",
            EventDate = "23 December 1787",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "bounty-full-voyage-1787",
            SortOrder = 1,
            Name = "Tenerife",
            Latitude = 28.00,
            Longitude = -17.00,
            EventDescription = "Provisioned with wine and fresh food at the Canary Islands.",
            EventDate = "January 1788",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "bounty-full-voyage-1787",
            SortOrder = 2,
            Name = "Cape Horn (failed attempt)",
            Latitude = -55.98,
            Longitude = -67.00,
            EventDescription = "Spent 30 days trying to round the Horn in fierce winter storms — Bligh finally turned east.",
            EventDate = "March-April 1788",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "bounty-full-voyage-1787",
            SortOrder = 3,
            Name = "Cape of Good Hope",
            Latitude = -33.92,
            Longitude = 18.42,
            EventDescription = "After failing at the Horn, Bligh sailed east via the Cape — three-quarters around the world.",
            EventDate = "May 1788",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "bounty-full-voyage-1787",
            SortOrder = 4,
            Name = "Adventure Bay (Tasmania)",
            Latitude = -43.35,
            Longitude = 147.33,
            EventDescription = "Anchored to gather wood, water, and plant breadfruit shoots.",
            EventDate = "August 1788",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "bounty-full-voyage-1787",
            SortOrder = 5,
            Name = "Tahiti (Matavai Bay)",
            Latitude = -17.55,
            Longitude = -149.50,
            EventDescription = "Arrived after 10 months at sea — the crew spent five idyllic months collecting breadfruit and fraternizing with Tahitians.",
            EventDate = "26 October 1788",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "bounty-full-voyage-1787",
            SortOrder = 6,
            Name = "Near Tofua (Tonga)",
            Latitude = -19.75,
            Longitude = -175.07,
            EventDescription = "Fletcher Christian led the mutiny — Bligh and 18 loyalists cast adrift in a 23-foot launch.",
            EventDate = "28 April 1789",
            Kind = 4,
        };

        // ── 14. Clipper Tea Race (1866) ─────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 0,
            Name = "Fuzhou (Foochow)",
            Latitude = 26.06,
            Longitude = 119.30,
            EventDescription = "Sixteen tea-laden ships departed on the same tide, with five extreme clippers -- Ariel, Taeping, Serica, Fiery Cross, Taitsing -- as the chief contenders.",
            EventDate = "28 May - 6 June 1866",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 1,
            Name = "South China Sea",
            Latitude = 7.00,
            Longitude = 110.00,
            EventDescription = "Raced south through the South China Sea, jockeying for position in variable monsoon winds.",
            EventDate = "June 1866",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 2,
            Name = "Sunda Strait",
            Latitude = -6.12,
            Longitude = 105.87,
            EventDescription = "Passed between Java and Sumatra into the Indian Ocean.",
            EventDate = "June 1866",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 3,
            Name = "Indian Ocean Crossing",
            Latitude = -18.00,
            Longitude = 65.00,
            EventDescription = "Drove hard through the Indian Ocean with the southeast trades — logging 300+ miles per day.",
            EventDate = "July 1866",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 4,
            Name = "Cape of Good Hope",
            Latitude = -34.36,
            Longitude = 18.47,
            EventDescription = "Rounded the Cape into the Atlantic — Ariel and Taeping nearly neck and neck.",
            EventDate = "August 1866",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 5,
            Name = "St. Helena",
            Latitude = -15.97,
            Longitude = -5.70,
            EventDescription = "Clippers passed St. Helena without stopping, racing north through the Atlantic.",
            EventDate = "August 1866",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 6,
            Name = "Azores",
            Latitude = 38.50,
            Longitude = -28.00,
            EventDescription = "Clippers entered the westerly wind belt and surged towards the English Channel.",
            EventDate = "September 1866",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "clipper-tea-race-route-1866",
            SortOrder = 7,
            Name = "London (West India Docks)",
            Latitude = 51.50,
            Longitude = 0.10,
            EventDescription = "Taeping won by just 28 minutes over Ariel after 99 days and 14,000 miles — Serica arrived the same tide.",
            EventDate = "6 September 1866",
            Kind = 4,
        };

        // ── 15. Nantucket Whaling Route ─────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 0,
            Name = "Nantucket",
            Latitude = 41.28,
            Longitude = -70.10,
            EventDescription = "Departed on a three-to-four-year whaling voyage — wives and children gathered at the wharves to wave goodbye.",
            EventDate = "Typical: autumn departure",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 1,
            Name = "Azores",
            Latitude = 38.50,
            Longitude = -28.00,
            EventDescription = "Cruised the Azores grounds for sperm whales and recruited Azorean harpooners.",
            EventDate = "Several weeks out",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 2,
            Name = "Cape Verde Islands",
            Latitude = 17.00,
            Longitude = -25.00,
            EventDescription = "Provisioned with fresh food and water before crossing to South America.",
            EventDate = "1-2 months out",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 3,
            Name = "Rio de Janeiro",
            Latitude = -22.91,
            Longitude = -43.17,
            EventDescription = "Major resupply port for American whalers heading south.",
            EventDate = "3-4 months out",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 4,
            Name = "Cape Horn",
            Latitude = -55.98,
            Longitude = -67.00,
            EventDescription = "The most dreaded passage — mountainous seas, gale-force winds, and freezing temperatures.",
            EventDate = "5-6 months out",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 5,
            Name = "Offshore Ground (west of Peru)",
            Latitude = -5.00,
            Longitude = -100.00,
            EventDescription = "Rich sperm whale hunting grounds discovered in the 1820s — the Essex was here when struck by a whale in 1820.",
            EventDate = "6-8 months out",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 6,
            Name = "Galapagos Islands",
            Latitude = -0.90,
            Longitude = -90.50,
            EventDescription = "Resupplied with giant tortoises (kept alive as fresh meat) and water.",
            EventDate = "Periodically",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 7,
            Name = "Hawaiian Islands",
            Latitude = 19.88,
            Longitude = -155.50,
            EventDescription = "Major R&R and resupply port — Lahaina and Honolulu bustled with whalers.",
            EventDate = "Seasonally",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "nantucket-whaling-pacific-route",
            SortOrder = 8,
            Name = "Japan Ground",
            Latitude = 35.00,
            Longitude = 145.00,
            EventDescription = "Rich sperm whale grounds discovered in the 1820s east of Japan — ships ranged as far as the Arctic.",
            EventDate = "2-3 years out",
            Kind = 3,
        };
    }
}
