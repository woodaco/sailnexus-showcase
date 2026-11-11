using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Supplement to Discovery Era coverage (1400-1600): additional voyages
/// and ports filling gaps in the Age of Exploration. Covers John Cabot's
/// Newfoundland landfall, Vespucci's proof of a new continent, Cabral's
/// discovery of Brazil, Cartier's St. Lawrence exploration, the Portuguese
/// arrival in Japan, Gil Eanes rounding Cape Bojador, Ponce de Leon's
/// Florida expedition, and more.
///
/// No codex entries, glossary terms, or quizzes from this pack.
/// </summary>
public class DiscoveryEraSupplementPack : IAtlasContentPack
{
    public string PackId => "97a-discovery-supplement";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 10 ports filling Discovery-era gaps

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        yield return new HistoricalPort
        {
            Slug = "ternate-spice-islands",
            Name = "Ternate",
            Latitude = 0.7833,
            Longitude = 127.3667,
            EraStartYear = 1512,
            EraEndYear = 1663,
            Summary = "Ternate was the most coveted prize in the Spice Islands -- a tiny volcanic island that produced more cloves than anywhere else on earth. The Portuguese built a fortress here in 1522 and fought bitterly with the local sultanate and rival Spanish claimants from nearby Tidore. Control of Ternate meant control of the global clove supply, a commodity that sold in Europe for its weight in gold. The Dutch eventually expelled the Portuguese in 1605 and dismantled the fortress, redirecting the spice trade through their own network.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "tidore-spanish-spice-island",
            Name = "Tidore",
            Latitude = 0.6833,
            Longitude = 127.4000,
            EraStartYear = 1521,
            EraEndYear = 1663,
            Summary = "The survivors of Magellan's fleet reached Tidore in November 1521 and loaded the Victoria's hold with cloves that would pay for the entire expedition many times over. Spain claimed Tidore under the Treaty of Tordesillas, creating a decades-long rivalry with Portugal's garrison on neighboring Ternate just ten miles away. The two tiny islands, visible to each other across a narrow strait, became the focal point of the first genuinely global territorial dispute between European empires.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "mombasa-portuguese-east-africa",
            Name = "Mombasa",
            Latitude = -4.0435,
            Longitude = 39.6682,
            EraStartYear = 1498,
            EraEndYear = 1698,
            Summary = "Vasco da Gama's fleet encountered fierce resistance at Mombasa in 1498 during the first Portuguese voyage to India. The port's Arab rulers saw the newcomers as a direct threat to the Indian Ocean trade they had dominated for centuries. The Portuguese returned with warships, sacked the city multiple times, and in 1593 built the massive Fort Jesus to control the East African coast. Fort Jesus changed hands nine times before the Omani Arabs finally expelled the Portuguese in 1698 after a siege lasting nearly three years.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "hormuz-portuguese-fortress",
            Name = "Hormuz",
            Latitude = 27.0586,
            Longitude = 56.4608,
            EraStartYear = 1507,
            EraEndYear = 1622,
            Summary = "Afonso de Albuquerque seized this barren island at the mouth of the Persian Gulf in 1507, recognizing that whoever controlled Hormuz controlled all maritime trade between the Indian Ocean and the wealthy markets of Persia, Mesopotamia, and Arabia. The Portuguese fortress, built on an island so arid it had no fresh water, became one of the richest trading posts in the Estado da India. The English and Persians combined to capture it in 1622, ending over a century of Portuguese dominance over Gulf commerce.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "nagasaki-portuguese-trade",
            Name = "Nagasaki",
            Latitude = 32.7503,
            Longitude = 129.8779,
            EraStartYear = 1543,
            EraEndYear = 1639,
            Summary = "Portuguese traders were the first Europeans to reach Japan in 1543, shipwrecked on the island of Tanegashima. Within decades, Nagasaki became the principal port for the enormously profitable Macau-Japan trade, where Portuguese carracks exchanged Chinese silk for Japanese silver at profit margins of 100 to 200 percent. Jesuit missionaries followed the merchants, converting hundreds of thousands of Japanese to Christianity before the Tokugawa shogunate expelled all Portuguese in 1639 and sealed the country to Catholic nations.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "san-juan-spanish-caribbean",
            Name = "San Juan",
            Latitude = 18.4655,
            Longitude = -66.1057,
            EraStartYear = 1508,
            EraEndYear = 1600,
            Summary = "Founded by Juan Ponce de Leon in 1508, San Juan became Spain's first major fortified port in the Caribbean and the staging ground for expeditions to Florida, Central America, and beyond. Its natural harbor, guarded by the massive fortress of El Morro begun in 1539, made it a key waypoint for the treasure fleets and the strongest defensive position in the Spanish Caribbean. English fleets under Drake in 1595 and the Earl of Cumberland in 1598 both attacked San Juan, underscoring its strategic importance.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "nombre-de-dios-treasure-port",
            Name = "Nombre de Dios",
            Latitude = 9.5944,
            Longitude = -79.4711,
            EraStartYear = 1510,
            EraEndYear = 1597,
            Summary = "Nombre de Dios on Panama's Caribbean coast was the Atlantic terminus of the Camino Real, the overland route that carried Peruvian silver across the isthmus. Every year during the trading season, mule trains laden with treasure descended to this swampy, fever-ridden port where the treasure fleet waited. Francis Drake raided it in 1572, launching his career as England's most feared privateer. Spain eventually replaced it with the more defensible Portobelo in 1597.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "st-johns-newfoundland-fishing",
            Name = "St. John's",
            Latitude = 47.5615,
            Longitude = -52.7126,
            EraStartYear = 1497,
            EraEndYear = 1600,
            Summary = "John Cabot's landfall near Newfoundland in 1497 revealed the richest fishing grounds in the world. Within a decade, hundreds of Basque, Breton, Portuguese, and English vessels were crossing the Atlantic annually to fish the Grand Banks for cod. St. John's harbor became the informal capital of this transatlantic fishing industry, a seasonal settlement where crews dried their catch on wooden flakes before the return voyage. The cod trade fed Catholic Europe and generated wealth that rivaled the Spanish silver fleets.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "stadacona-cartier-settlement",
            Name = "Stadacona (Quebec City)",
            Latitude = 46.8139,
            Longitude = -71.2080,
            EraStartYear = 1535,
            EraEndYear = 1543,
            Summary = "Jacques Cartier reached the Iroquoian settlement of Stadacona in 1535 during his second voyage, establishing the first French foothold on the St. Lawrence River. The site commanded the narrows where the river visibly tightened -- the Algonquin word 'kebec' meaning 'where the river narrows' would later give Quebec its name. Cartier's men endured a brutal winter here in 1535-1536, with twenty-five dying of scurvy before the local Iroquoians showed them a cure made from boiled white cedar bark.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "arguin-portuguese-factory",
            Name = "Arguin Island",
            Latitude = 20.5833,
            Longitude = -16.3833,
            EraStartYear = 1445,
            EraEndYear = 1633,
            Summary = "The Portuguese built a fortified trading post on Arguin Island off the coast of Mauritania in 1445, making it the first European commercial establishment in sub-Saharan West Africa. The factory traded European cloth, horses, and wheat for gold dust and enslaved people brought by Saharan caravans from the interior. Arguin served as a prototype for the chain of coastal forts that Portugal would build along the entire West African seaboard over the following century, fundamentally altering the pattern of trans-Saharan trade.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 10 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Gil Eanes rounds Cape Bojador (1434) ─────────────
        yield return new FamousVoyage
        {
            Slug = "eanes-cape-bojador-1434",
            Title = "Gil Eanes Rounds Cape Bojador",
            StartYear = 1434,
            EndYear = 1434,
            PersonName = "Gil Eanes",
            VesselName = "Barcha (unnamed)",
            Summary = "Gil Eanes' rounding of Cape Bojador in 1434 shattered the most enduring psychological barrier in European exploration. For decades, Portuguese captains had turned back at this headland on the West African coast, terrified by legends of boiling seas, sea monsters, and a point of no return. Prince Henry the Navigator had dispatched fifteen expeditions before Eanes finally stood offshore, sailed past the cape, and returned safely to Sagres with nothing more dramatic than a sprig of rosemary picked from the beach beyond. That simple act of defiance opened the entire African coastline to systematic exploration.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-8.94,37.01],[-9.14,36.00],[-9.50,34.00],[-10.50,31.00],[-12.00,28.50],[-13.50,27.00],[-14.50,26.13],[-14.80,25.50],[-14.50,26.13],[-13.50,27.00],[-12.00,28.50],[-10.50,31.00],[-9.14,36.00],[-8.94,37.01]]}",
            CreatedDate = now,
        };

        // ── 2. John Cabot to Newfoundland (1497) ────────────────
        yield return new FamousVoyage
        {
            Slug = "cabot-newfoundland-1497",
            Title = "Cabot's Voyage to Newfoundland",
            StartYear = 1497,
            EndYear = 1497,
            PersonName = "John Cabot (Giovanni Caboto)",
            VesselName = "Matthew",
            Summary = "John Cabot, a Genoese navigator sailing under the English flag of Henry VII, departed Bristol in early May 1497 in the small ship Matthew with a crew of about eighteen. After a transatlantic crossing of roughly five weeks, he made landfall on 24 June -- most likely at the northern tip of Newfoundland or Cape Breton Island. Cabot went ashore, planted the banners of England and Venice, and explored the coastline for about a month before returning to Bristol in August. His report of waters so thick with cod that they could be caught in baskets launched the transatlantic fishing industry that would draw thousands of European vessels annually to the Grand Banks.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-2.60,51.45],[-5.00,51.00],[-10.00,51.50],[-20.00,51.00],[-30.00,50.00],[-40.00,49.50],[-48.00,48.50],[-52.71,47.56],[-55.50,51.00],[-52.71,47.56],[-40.00,49.50],[-20.00,50.00],[-10.00,51.50],[-2.60,51.45]]}",
            CreatedDate = now,
        };

        // ── 3. Amerigo Vespucci's South American Coast (1501-1502) ──
        yield return new FamousVoyage
        {
            Slug = "vespucci-south-america-1501",
            Title = "Vespucci's Voyage Along the South American Coast",
            StartYear = 1501,
            EndYear = 1502,
            PersonName = "Amerigo Vespucci",
            VesselName = "Portuguese expedition (vessels unnamed)",
            Summary = "Amerigo Vespucci's 1501-1502 voyage along the coast of South America under the Portuguese flag was the journey that proved the New World was a separate continent, not the eastern fringe of Asia as Columbus had insisted. Departing Lisbon, the expedition crossed to the Brazilian coast near Cape Sao Roque and sailed south for thousands of miles, passing Guanabara Bay (future Rio de Janeiro), the Rio de la Plata, and continuing to Patagonia at roughly 50 degrees south. Vespucci's published letters, describing this vast landmass in vivid detail, led the German cartographer Martin Waldseemuller to label the new continent 'America' on his 1507 world map.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-9.14,38.71],[-15.40,28.10],[-23.50,16.00],[-20.00,5.00],[-35.21,-5.80],[-38.50,-12.97],[-39.00,-15.00],[-40.00,-20.00],[-43.17,-22.91],[-48.50,-28.35],[-52.33,-32.75],[-56.00,-35.00],[-60.00,-40.00],[-63.00,-45.00],[-65.00,-50.00],[-35.00,-30.00],[-9.14,38.71]]}",
            CreatedDate = now,
        };

        // ── 4. Pedro Alvares Cabral discovers Brazil (1500) ─────
        yield return new FamousVoyage
        {
            Slug = "cabral-brazil-1500",
            Title = "Cabral's Discovery of Brazil",
            StartYear = 1500,
            EndYear = 1501,
            PersonName = "Pedro Alvares Cabral",
            VesselName = "Flagship (unnamed nau)",
            Summary = "Pedro Alvares Cabral departed Lisbon on 9 March 1500 with a grand fleet of thirteen ships, ostensibly following Vasco da Gama's route to India. Swinging far west into the Atlantic to catch favorable winds via the volta do mar, the fleet sighted an unknown coast on 22 April -- the coast of Brazil near present-day Porto Seguro. Cabral spent ten days ashore, claiming the land for Portugal, before continuing east across the Atlantic and around the Cape of Good Hope to Calicut. Whether his landfall was deliberate or accidental remains one of history's enduring maritime debates, but it secured Portugal's claim to the largest territory in South America.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-9.14,38.71],[-15.40,28.10],[-23.50,16.00],[-30.00,5.00],[-38.00,-10.00],[-39.07,-16.37],[-38.00,-10.00],[-20.00,-20.00],[5.00,-35.00],[18.47,-34.36],[30.00,-30.00],[40.00,-15.00],[50.00,-5.00],[73.83,15.49],[75.78,11.26]]}",
            CreatedDate = now,
        };

        // ── 5. Ponce de Leon explores Florida (1513) ────────────
        yield return new FamousVoyage
        {
            Slug = "ponce-de-leon-florida-1513",
            Title = "Ponce de Leon's Exploration of Florida",
            StartYear = 1513,
            EndYear = 1513,
            PersonName = "Juan Ponce de Leon",
            VesselName = "Santiago (flagship) and two others",
            Summary = "Juan Ponce de Leon, the former governor of Puerto Rico, departed San Juan on 3 March 1513 with three ships, sailing northwest through the Bahamas in search of new lands and the rumored Fountain of Youth. On 2 April, during the Easter season of Pascua Florida, he sighted a lush coastline and named it La Florida. Landing near present-day St. Augustine, his expedition became the first recorded European contact with the North American mainland. Sailing south, Ponce de Leon's pilots discovered the powerful Gulf Stream current flowing northward through the Straits of Florida -- a discovery that would shape transatlantic navigation for three centuries as Spanish treasure fleets rode it homeward.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-66.11,18.47],[-65.00,20.00],[-68.00,22.00],[-74.00,24.50],[-78.00,26.00],[-80.50,27.50],[-81.30,29.90],[-81.00,28.50],[-80.50,27.50],[-80.10,25.76],[-81.80,24.55],[-82.50,24.00],[-82.00,26.00],[-81.80,24.55],[-78.00,22.00],[-66.11,18.47]]}",
            CreatedDate = now,
        };

        // ── 6. Jacques Cartier explores the St. Lawrence (1535-1536) ──
        yield return new FamousVoyage
        {
            Slug = "cartier-st-lawrence-1535",
            Title = "Cartier's Second Voyage: Up the St. Lawrence",
            StartYear = 1535,
            EndYear = 1536,
            PersonName = "Jacques Cartier",
            VesselName = "Grande Hermine (flagship), Petite Hermine, Emerillon",
            Summary = "Jacques Cartier departed Saint-Malo on 19 May 1535 with three ships and 110 men, guided by two Iroquoian captives he had taken to France on his first voyage. Entering the Gulf of St. Lawrence, Cartier sailed upriver past the Iroquoian settlement of Stadacona (Quebec City) and pressed on in a smaller vessel to Hochelaga (Montreal), where he climbed the mountain he named Mont Royal and gazed out at the vast interior of North America. Trapped by winter ice at Stadacona, his crew suffered terribly from scurvy until the Iroquoians taught them to brew a tea from white cedar bark. Cartier returned to France in July 1536, having mapped the principal route into the heart of a continent.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-2.00,48.65],[-5.00,48.50],[-10.00,48.00],[-20.00,48.50],[-30.00,48.00],[-40.00,47.50],[-50.00,47.00],[-56.00,47.50],[-59.00,48.00],[-63.00,48.50],[-67.00,48.00],[-69.50,47.30],[-71.21,46.81],[-73.55,45.51],[-71.21,46.81],[-63.00,48.50],[-40.00,48.00],[-10.00,48.00],[-2.00,48.65]]}",
            CreatedDate = now,
        };

        // ── 7. Portuguese reach Japan (1542-1543) ───────────────
        yield return new FamousVoyage
        {
            Slug = "portuguese-tanegashima-japan-1543",
            Title = "Portuguese Arrival in Japan",
            StartYear = 1542,
            EndYear = 1543,
            PersonName = "Fernao Mendes Pinto, Antonio da Mota, Francisco Zeimoto",
            VesselName = "Chinese junk (storm-driven)",
            Summary = "In 1543, three Portuguese traders aboard a Chinese junk were blown far off course by a typhoon and shipwrecked on the island of Tanegashima at the southern tip of Japan. They were the first Europeans to reach the Japanese archipelago. The two matchlock firearms they carried fascinated the local lord, who purchased them and set his swordsmiths to copying the design. Within a decade, Japanese armorers were producing firearms in quantity, and within fifty years the gun had transformed Japanese warfare. The Portuguese followed their accidental discovery with a lucrative trade route between Macau and Nagasaki, exchanging Chinese silk for Japanese silver at extraordinary profit margins.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[113.55,22.20],[114.17,22.30],[115.00,20.00],[117.00,16.00],[118.00,12.00],[119.00,14.00],[120.50,16.00],[122.00,20.00],[124.00,24.00],[126.00,27.00],[128.00,29.00],[130.50,30.73],[130.72,30.40]]}",
            CreatedDate = now,
        };

        // ── 8. Cabral / Da Gama: Second Portuguese India Armada (1500) ──
        // Covered by cabral-brazil-1500 for the outbound; this adds the
        // focused Vasco da Gama second voyage.
        yield return new FamousVoyage
        {
            Slug = "da-gama-second-voyage-1502",
            Title = "Da Gama's Second Voyage to India",
            StartYear = 1502,
            EndYear = 1503,
            PersonName = "Vasco da Gama",
            VesselName = "Flagship (unnamed carrack), 20-ship armada",
            Summary = "Vasco da Gama's second voyage to India in 1502 was not a voyage of discovery but of conquest. Commanding a fleet of twenty warships, he departed Lisbon on 10 February 1502, rounded the Cape, and sailed up the East African coast, bombarding the port of Kilwa into submission and forcing its sultan to pay tribute. Arriving off the Malabar Coast, da Gama intercepted the Miri, a large merchant vessel carrying over 200 Muslim pilgrims returning from Mecca, looted it, and burned the ship with hundreds of men, women, and children locked aboard -- an atrocity that shocked the Indian Ocean trading world. He then bombarded Calicut with naval artillery before establishing the Portuguese factory at Cochin that would become the foundation of the Estado da India.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-9.14,38.71],[-15.40,28.10],[-23.50,16.00],[-20.00,0.00],[-10.00,-20.00],[18.47,-34.36],[30.00,-30.00],[39.50,-8.94],[40.20,-2.27],[44.00,-4.00],[49.35,-12.17],[60.00,-5.00],[73.83,15.49],[75.78,11.26],[76.24,9.93]]}",
            CreatedDate = now,
        };

        // ── 9. Francis Xavier's voyage to Japan (1549) ──────────
        yield return new FamousVoyage
        {
            Slug = "xavier-japan-mission-1549",
            Title = "Francis Xavier's Voyage to Japan",
            StartYear = 1549,
            EndYear = 1551,
            PersonName = "Saint Francis Xavier",
            VesselName = "Chinese junk (from Malacca)",
            Summary = "Francis Xavier, co-founder of the Jesuit order, departed Goa in April 1549 on a mission to bring Christianity to Japan, a land no European missionary had ever visited. Sailing via Malacca and the Chinese coast, he reached Kagoshima on the southern tip of Kyushu on 15 August 1549 with two Japanese converts and two Jesuit companions. Over two years Xavier traveled through southern and central Japan, reaching as far as Kyoto, and succeeded in establishing small Christian communities that would grow to hundreds of thousands of converts. His letters back to Europe describing Japanese civilization as sophisticated, literate, and honor-bound astonished a continent that had expected to find only barbarians at the edge of the known world.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[73.83,15.49],[76.00,10.00],[80.00,7.00],[90.00,5.00],[98.00,3.00],[102.25,2.19],[104.00,1.35],[110.00,7.00],[113.55,22.20],[118.00,24.00],[122.00,26.00],[126.00,28.00],[129.00,30.00],[130.55,31.60]]}",
            CreatedDate = now,
        };

        // ── 10. Albuquerque's capture of Goa and Malacca (1510-1511) ──
        yield return new FamousVoyage
        {
            Slug = "albuquerque-goa-malacca-1510",
            Title = "Albuquerque's Conquest of Goa and Malacca",
            StartYear = 1510,
            EndYear = 1511,
            PersonName = "Afonso de Albuquerque",
            VesselName = "Frol de la Mar (flagship) and fleet",
            Summary = "Afonso de Albuquerque, the 'Caesar of the East,' executed the most consequential naval campaign of the Age of Discovery when he seized Goa on India's west coast in November 1510 and then Malacca on the strait between Sumatra and the Malay Peninsula in July 1511. With these two conquests, Portugal gained control of both the western and eastern gateways to the Indian Ocean spice trade. Goa became the capital of the Estado da India, seat of a viceroy and an archbishop, while Malacca's capture broke the sultanate's monopoly on the strait and opened the door to the Spice Islands beyond. Albuquerque's grand strategy -- seize the chokepoints, let the trade flow through Portuguese hands -- defined European maritime imperialism for the next century.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-9.14,38.71],[-15.40,28.10],[-23.50,16.00],[-15.00,-5.00],[5.00,-30.00],[18.47,-34.36],[40.00,-15.00],[50.00,-5.00],[60.00,10.00],[73.83,15.49],[76.00,10.00],[80.00,7.00],[90.00,5.00],[95.00,3.00],[102.25,2.19]]}",
            CreatedDate = now,
        };
    }
}
