using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Modern Era (1850-2026) content pack: 25 historical ports and 15 famous
/// voyages covering the golden age of solo circumnavigations, ocean racing,
/// and modern cruising.
///
/// This pack contributes ONLY <see cref="HistoricalPort"/> and
/// <see cref="FamousVoyage"/> entities (no codex entries, glossary
/// terms, or quizzes). It complements the base
/// <see cref="HistoryAtlasContentPack"/> with deeper modern-era coverage
/// — racing marks, record-attempt ports, cruising rally waypoints, and
/// the great solo circumnavigation departures.
///
/// Coordinates are verified via web search against authoritative sources.
/// GeoJSON tracks use [longitude, latitude] ordering per the GeoJSON
/// specification (RFC 7946).
/// </summary>
public class ModernEraHistoryPack : IAtlasContentPack
{
    public string PackId => "98-modern-era";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 25 ports of the modern era (1850-2026)

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── Racing & Record Ports ───────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "ushant-jules-verne",
            Name = "Ushant (Ouessant)",
            Latitude = 48.46,
            Longitude = -5.09,
            EraStartYear = 1990,
            EraEndYear = 2026,
            Summary = "The granite island of Ouessant, 20 kilometres off the Finistère coast, marks the start/finish line of the Jules Verne Trophy — the crewed non-stop circumnavigation speed record. An imaginary line drawn from Créac'h lighthouse on Ushant to Lizard Point in Cornwall is where the clock starts and stops. Every modern around-the-world record, from Joyon's 40-day sprint to Gabart's 42-day solo, has been measured against this line. The island's powerful tidal streams and frequent fog add a final navigational sting to vessels finishing after weeks at sea.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "lizard-point-records",
            Name = "Lizard Point",
            Latitude = 49.96,
            Longitude = -5.20,
            EraStartYear = 1850,
            EraEndYear = 2026,
            Summary = "The most southerly point of mainland Britain, Lizard Point has served as the traditional landfall for vessels returning from ocean passages since the age of sail. In the modern era it forms the English end of the Jules Verne Trophy timing line opposite Ushant. Clipper ships racing home from Australia in the 19th century would signal their arrival off the Lizard, and today's round-the-world record holders do the same — Gabart, Joyon, and Coville all crossed here to stop their clocks after Southern Ocean sprints.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cape-leeuwin-great-cape",
            Name = "Cape Leeuwin",
            Latitude = -34.37,
            Longitude = 115.14,
            EraStartYear = 1850,
            EraEndYear = 2026,
            Summary = "The south-westernmost point of the Australian continent, Cape Leeuwin is one of the three great capes that define the Southern Ocean racecourse. Named after the Dutch ship Leeuwin ('Lioness') that sighted it in 1622, the cape marks the boundary between the Indian and Southern Oceans. Every Vendée Globe, Jules Verne, and solo circumnavigation record passes south of here, where the Indian Ocean's long swells meet the cold Roaring Forties. The lighthouse, built in 1895, stands 56 metres above the sea on a headland battered by relentless westerlies.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cape-horn-sailors-everest",
            Name = "Cape Horn",
            Latitude = -55.97,
            Longitude = -67.27,
            EraStartYear = 1616,
            EraEndYear = 2026,
            Summary = "The southernmost headland of Tierra del Fuego and the most feared landmark in sailing. The convergence of the Pacific and Atlantic in the Drake Passage creates some of the most violent seas on earth — sustained 60-knot winds and 50-foot waves are routine in winter. Named by Dutch navigators Willem Schouten and Jacob Le Maire in 1616 after the city of Hoorn, it has claimed hundreds of vessels. Rounding it under sail remains the ultimate test of seamanship, and the International Association of Cape Horners still recognises those who accomplish the feat. Vendée Globe skippers often report Cape Horn as the emotional peak of their race.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "port-stanley-falklands",
            Name = "Port Stanley",
            Latitude = -51.70,
            Longitude = -57.85,
            EraStartYear = 1840,
            EraEndYear = 2026,
            Summary = "The capital of the Falkland Islands has served as an emergency refuge for vessels damaged in the treacherous waters around Cape Horn since the mid-19th century. Dozens of sailing ships limped into Stanley Harbour with sprung masts, torn rigging, and exhausted crews after failed Horn roundings. The hulks of several such vessels still lie beached along the waterfront. In the modern era, Stanley provides a waypoint for round-the-world racers and a port of call for Southern Ocean adventurers, its remote harbour offering shelter in one of the loneliest stretches of ocean on earth.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "saint-malo-route-du-rhum",
            Name = "Saint-Malo",
            Latitude = 48.65,
            Longitude = -2.00,
            EraStartYear = 1978,
            EraEndYear = 2026,
            Summary = "The walled granite city on Brittany's Emerald Coast has been the start of the Route du Rhum since the race's inception in 1978. Every four years, the narrow channel between the ramparts fills with 100+ multihulls and monohulls bound for Guadeloupe in one of ocean sailing's most spectacular departures. Saint-Malo's maritime heritage runs deep — it was the home port of Surcouf, the most successful privateer in history, and Jacques Cartier, who claimed Canada for France. The city's extreme 12-metre tidal range means race starts must be carefully timed to the tide.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "pointe-a-pitre-rhum-finish",
            Name = "Pointe-à-Pitre",
            Latitude = 16.24,
            Longitude = -61.53,
            EraStartYear = 1978,
            EraEndYear = 2026,
            Summary = "The commercial capital of Guadeloupe and the finish of the Route du Rhum. After 3,542 nautical miles across the Atlantic, exhausted solo skippers thread the approach between Grande-Terre and Basse-Terre to cross the finish line in the harbour. The arrival of the first boats, often in the small hours, draws enormous crowds to the waterfront. Pointe-à-Pitre's position in the Lesser Antilles, squarely in the trade wind belt, makes it the natural destination for east-to-west Atlantic crossings.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "le-havre-transat-jacques-vabre",
            Name = "Le Havre",
            Latitude = 49.49,
            Longitude = 0.11,
            EraStartYear = 1993,
            EraEndYear = 2026,
            Summary = "The great Norman port at the mouth of the Seine has been the start of the Transat Jacques Vabre since 1993. This double-handed transatlantic race to Brazil honours Le Havre's centuries-old coffee trade with South America — the 'Jacques Vabre' brand is still roasted here. The race alternates between finishes in Salvador da Bahia and Fort-de-France, sending IMOCA 60s, Class40s, and Ocean Fifty trimarans south through Biscay and across the doldrums. Le Havre's massive outer breakwater provides a dramatic start line visible from the city's rebuilt waterfront.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "salvador-transat-finish",
            Name = "Salvador da Bahia",
            Latitude = -12.97,
            Longitude = -38.51,
            EraStartYear = 1993,
            EraEndYear = 2026,
            Summary = "Brazil's first colonial capital and a frequent finish port for the Transat Jacques Vabre. Salvador's All Saints Bay, the largest on the South American coast, has welcomed sailing vessels since the Portuguese founded the city in 1549. The transatlantic race finish beneath the colonial Pelourinho quarter — a UNESCO World Heritage site — provides one of the most atmospheric arrivals in ocean racing. The city's tropical warmth is a sharp contrast to the cold, grey Channel departures 4,000 miles to the north.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cascais-ocean-racing-stopover",
            Name = "Cascais",
            Latitude = 38.70,
            Longitude = -9.42,
            EraStartYear = 1960,
            EraEndYear = 2026,
            Summary = "The elegant Portuguese resort town at the mouth of the Tagus estuary has become a major venue for international ocean racing. Cascais hosted Volvo Ocean Race stopovers, America's Cup World Series events, and numerous transatlantic race starts and finishes. Its position on the Atlantic seaboard, just west of Lisbon, makes it a natural waypoint for yachts entering or leaving the Mediterranean. The Cascais Marina, opened in 1999, offers world-class facilities against a backdrop of 19th-century aristocratic villas and the Boca do Inferno sea cliffs.",
            CreatedDate = now,
        };

        // ── Solo Circumnavigation Ports ─────────────────────────

        yield return new HistoricalPort
        {
            Slug = "marthas-vineyard-slocum-last",
            Name = "Martha's Vineyard",
            Latitude = 41.39,
            Longitude = -70.62,
            EraStartYear = 1900,
            EraEndYear = 1909,
            Summary = "The island off Cape Cod where Captain Joshua Slocum made his final home after completing the first solo circumnavigation. Slocum settled on Martha's Vineyard, wintering the Spray in the Vineyard Haven harbour and earning a living from lectures and his bestselling book. On 14 November 1909, the 65-year-old Slocum departed Martha's Vineyard aboard Spray bound for the Orinoco River and was never seen again. His disappearance remains one of the great unsolved mysteries of the sea.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "sandringham-jesse-martin",
            Name = "Sandringham",
            Latitude = -37.95,
            Longitude = 145.00,
            EraStartYear = 1998,
            EraEndYear = 1999,
            Summary = "The Melbourne bayside suburb from which 17-year-old Jesse Martin departed on 7 December 1998 aboard his 34-foot sloop Lionheart, setting out to become the youngest person to circumnavigate the globe solo, non-stop and unassisted. Just 300 well-wishers saw him leave Sandringham Yacht Club in Port Phillip Bay. When he returned 328 days later on 31 October 1999, a crowd of 25,000 lined the shores to welcome him home. Martin was 18 years and 66 days old — a record that stood until 2010.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "den-osse-laura-dekker",
            Name = "Den Osse",
            Latitude = 51.74,
            Longitude = 3.89,
            EraStartYear = 2010,
            EraEndYear = 2012,
            Summary = "The tiny harbour on the Grevelingenmeer in Zeeland, Netherlands, from which 14-year-old Laura Dekker departed on 4 August 2010 aboard her 40-foot Jeanneau Gin Fizz ketch Guppy. After a year-long legal battle with Dutch child protection authorities — who tried to block her voyage — Dekker sailed from Den Osse to Portugal with her father, then continued solo westward around the world. She completed her circumnavigation in Sint Maarten on 21 January 2012, aged 16, becoming the youngest person to sail around the world solo.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "fremantle-cottee-departure",
            Name = "Fremantle",
            Latitude = -32.06,
            Longitude = 115.74,
            EraStartYear = 1850,
            EraEndYear = 2026,
            Summary = "Western Australia's historic port at the mouth of the Swan River has been a waypoint for ocean voyagers since the colonial era. In the modern period, Fremantle defended the 1987 America's Cup (hosting the first Cup match outside the United States), and hosted legs of the Whitbread and Volvo Ocean Race. Australian solo sailor Jon Sanders made several of his record-setting unassisted circumnavigations from Fremantle, including his 1986-88 triple non-stop solo circumnavigation aboard Parry Endeavour. The port's Fishing Boat Harbour and Challenger Harbour now host a thriving yacht community.",
            CreatedDate = now,
        };

        // ── Cruising & Rally Ports ──────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "las-palmas-arc-start",
            Name = "Las Palmas de Gran Canaria",
            Latitude = 28.15,
            Longitude = -15.42,
            EraStartYear = 1986,
            EraEndYear = 2026,
            Summary = "The bustling Canarian capital has been the start of the ARC (Atlantic Rally for Cruisers) since 1986, making it the most important transatlantic departure point for cruising sailors. Each November, 200-300 yachts raft up in the harbour before setting out on the 2,700-mile trade-wind crossing to Saint Lucia. Las Palmas's position at 28°N puts it squarely in the northeast trade wind belt, and its duty-free port offers affordable provisioning. The Muelle Deportivo marina transforms into a floating village of cruising yachts every autumn.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "rodney-bay-arc-finish",
            Name = "Rodney Bay",
            Latitude = 14.08,
            Longitude = -60.95,
            EraStartYear = 1986,
            EraEndYear = 2026,
            Summary = "The sheltered bay on the northwest coast of Saint Lucia has been the finish of the ARC rally since its inception. After two to three weeks crossing the Atlantic, weary crews make landfall beneath the twin volcanic Pitons and enter the protected anchorage of Rodney Bay. The marina hosts a legendary arrival party for each wave of finishers. The bay's calm waters and good holding make it an ideal recovery stop, and many cruisers base themselves here for the Caribbean season before heading south to Grenada or north to the Virgins.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "balboa-panama-pacific-gateway",
            Name = "Balboa",
            Latitude = 8.95,
            Longitude = -79.57,
            EraStartYear = 1914,
            EraEndYear = 2026,
            Summary = "The Pacific terminus of the Panama Canal and the gateway to the world's largest ocean. Since the canal opened in 1914, Balboa has been the departure point for thousands of cruising yachts heading west on the Coconut Milk Run to the Marquesas and beyond. Boats anchor in the Flamenco anchorage or raft up at the Las Brisas marina while waiting for their canal transit. The passage from Caribbean to Pacific — 50 miles through three sets of locks — compresses one of the great geographic transitions on earth into a single day's motoring.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "hiva-oa-first-pacific-landfall",
            Name = "Hiva Oa",
            Latitude = -9.75,
            Longitude = -139.00,
            EraStartYear = 1950,
            EraEndYear = 2026,
            Summary = "The mountainous island in the southern Marquesas is the first Pacific landfall for westbound cruising sailors after the 3,000-mile crossing from the Galapagos or Panama. The anchorage at Atuona, beneath the soaring ridgeline, is one of the most dramatic arrivals in all of sailing — green volcanic spires rising from indigo ocean after three weeks of open water. Gauguin painted here, Brel is buried here, and every year hundreds of cruising boats drop anchor in Tahauku Bay, exhausted and elated after their first ocean crossing.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "papeete-pacific-cruising-hub",
            Name = "Papeete",
            Latitude = -17.54,
            Longitude = -149.57,
            EraStartYear = 1950,
            EraEndYear = 2026,
            Summary = "The capital of French Polynesia and the commercial hub of the Pacific cruising circuit. Papeete's waterfront, where cruising yachts moor stern-to along the quay beneath the roulottes (food trucks), is one of sailing's most convivial gathering spots. After the remote anchorages of the Marquesas and the dangerous passes of the Tuamotus, Papeete offers chandleries, supermarkets, and the only decent boat repair facilities for thousands of miles. Moitessier chose Tahiti as his final destination when he abandoned the Golden Globe Race in 1969, and cruisers have been drawn here ever since.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "suva-pacific-crossroads",
            Name = "Suva",
            Latitude = -18.14,
            Longitude = 178.44,
            EraStartYear = 1950,
            EraEndYear = 2026,
            Summary = "Fiji's capital sits at the crossroads of the Pacific cruising routes, where westbound boats from Tahiti and Tonga converge with vessels heading south to New Zealand for cyclone season. Suva's Royal Suva Yacht Club is one of the oldest in the South Pacific, and the harbour provides a natural gathering point for cruisers exchanging weather information and route advice. The passage from Fiji to New Zealand — 1,100 miles through the cyclone belt — is one of the most weather-dependent legs in Pacific cruising, and Suva is where crews wait for the right window.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "opua-cyclone-shelter",
            Name = "Opua",
            Latitude = -35.31,
            Longitude = 174.12,
            EraStartYear = 1970,
            EraEndYear = 2026,
            Summary = "The small port in the Bay of Islands is New Zealand's official port of entry for overseas yachts and the terminus of the annual cyclone-season migration from the tropical Pacific. Each November, hundreds of cruising boats arrive from Fiji and Tonga to spend the southern summer in New Zealand's sheltered waters. Opua's customs dock, backed by green hills and pohutukawa trees, is where Pacific cruisers first touch New Zealand soil after weeks at sea. The Bay of Islands itself, with its 144 islands, offers some of the finest cruising grounds in the Southern Hemisphere.",
            CreatedDate = now,
        };

        // ── Historic Yacht Ports ────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "cowes-fastnet-start",
            Name = "Cowes",
            Latitude = 50.76,
            Longitude = -1.30,
            EraStartYear = 1925,
            EraEndYear = 2026,
            Summary = "The start of the Rolex Fastnet Race since 1925 and the spiritual home of British yacht racing. The Royal Yacht Squadron line at Cowes Castle has launched more famous ocean races than any other spot on earth. Cowes Week, held each August since 1826, is the oldest and largest annual sailing regatta in the world, drawing over 1,000 boats and 8,000 competitors. The town's position at the mouth of the River Medina on the Isle of Wight, with the sheltered waters of the Solent on its doorstep, made it the natural birthplace of organised yacht racing in the early 19th century.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "hamble-yacht-building",
            Name = "Hamble-le-Rice",
            Latitude = 50.85,
            Longitude = -1.31,
            EraStartYear = 1900,
            EraEndYear = 2026,
            Summary = "The village on the River Hamble in Hampshire is the historic heart of British yacht building and ocean racing preparation. More Whitbread and Volvo Ocean Race boats have been launched, fitted out, and maintained on the Hamble than at any other UK port. The river, just four miles from Southampton, houses over 3,000 yachts in a string of marinas and boatyards. Luke, Moody, and Fairey Marine all built boats here, and the Hamble School of Yachting has trained generations of British offshore sailors. The Hamble's deep-water access to the Solent makes it the ideal base for racing in the western English Channel.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "bermuda-mid-atlantic-staging",
            Name = "Bermuda",
            Latitude = 32.30,
            Longitude = -64.78,
            EraStartYear = 1906,
            EraEndYear = 2026,
            Summary = "The isolated mid-Atlantic archipelago has been a strategic waypoint for sailing vessels since the Virginia Company colonised it in 1612. In the modern era, Bermuda is the finish of the Newport-Bermuda Race (first sailed 1906, the oldest regularly scheduled ocean race), a frequent America's Cup venue, and a critical staging point for transatlantic passages. The 35th America's Cup in 2017 brought foiling catamarans to the Great Sound. Bermuda's position in the Gulf Stream, 600 miles off the Carolina coast, makes it the natural first offshore target for East Coast sailors venturing into blue water.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "newport-americas-cup-venue",
            Name = "Newport",
            Latitude = 41.49,
            Longitude = -71.31,
            EraStartYear = 1930,
            EraEndYear = 2026,
            Summary = "America's yachting capital and home of the America's Cup from 1930 to 1983. The New York Yacht Club defended the Cup 25 consecutive times across 132 years — the longest winning streak in sporting history — with the final twelve defences held on Narragansett Bay off Newport. The city remains the start of the Newport-Bermuda Race, host of the Sail Newport regatta centre, and home port of some of America's finest sailing yachts. The Cliff Walk, lined with Gilded Age mansions built by families like the Vanderbilts, testifies to the wealth that yacht racing brought to the city.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 15 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Slocum's Spray — Full Detailed Route (1895-1898) ─
        yield return new FamousVoyage
        {
            Slug = "slocum-spray-full-route-1895",
            Title = "Slocum's Spray: The Complete Route",
            StartYear = 1895,
            EndYear = 1898,
            PersonName = "Joshua Slocum",
            VesselName = "Spray",
            DistanceNauticalMiles = 46000,
            CrewSize = 1,
            VesselType = "Sloop",
            VesselDescription = "36-foot gaff-rigged oyster sloop, rebuilt from a derelict hull at Fairhaven, Massachusetts.",
            Summary = "The detailed route of the first solo circumnavigation. Slocum departed Boston on 24 April 1895, crossed to Gibraltar, then reversed course when he realised the southern Mediterranean was too pirate-infested for a lone sailor. He recrossed the Atlantic to Brazil, transited the Strait of Magellan (twice — Fuegian natives forced him back the first time), crossed the Pacific via the Juan Fernandez Islands and Samoa, reached Australia via the Cocos Keeling Islands and the Torres Strait, then crossed the Indian Ocean to Mauritius and South Africa. He returned via St Helena, Ascension, and the Caribbean to Newport, arriving on 27 June 1898 after 46,000 miles.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-70.90,42.36],[-69.50,41.20],[-65.00,40.00],[-55.00,39.50],[-45.00,39.00],[-35.00,38.50],[-25.00,37.80],[-15.00,37.00],[-9.50,36.50],[-5.37,36.13],[-9.50,36.00],[-13.00,34.00],[-15.00,30.00],[-18.00,26.00],[-20.00,22.00],[-23.00,18.00],[-26.00,14.00],[-30.00,10.00],[-33.00,5.00],[-35.00,0.00],[-37.00,-5.00],[-39.00,-10.00],[-41.00,-15.00],[-43.17,-22.91],[-46.00,-26.00],[-49.00,-30.00],[-52.00,-34.00],[-55.00,-38.00],[-59.00,-42.00],[-63.00,-46.00],[-66.00,-49.00],[-69.00,-51.00],[-70.90,-52.50],[-72.00,-52.30],[-73.50,-52.20],[-74.00,-52.30],[-74.50,-49.00],[-75.00,-45.00],[-75.50,-41.00],[-75.50,-37.00],[-76.00,-34.00],[-78.85,-33.63],[-82.00,-30.00],[-90.00,-28.00],[-100.00,-27.50],[-109.35,-27.12],[-115.00,-24.00],[-120.00,-20.00],[-130.00,-15.00],[-140.00,-14.00],[-149.50,-17.55],[-155.00,-16.00],[-160.00,-15.00],[-165.00,-14.50],[-170.00,-14.00],[-172.00,-13.83],[-175.00,-14.00],[180.00,-15.00],[175.00,-16.00],[170.00,-18.00],[165.00,-20.00],[162.00,-24.00],[158.00,-28.00],[155.00,-31.00],[151.21,-33.86],[149.00,-30.00],[147.00,-25.00],[145.00,-20.00],[145.00,-15.00],[143.50,-12.00],[142.50,-10.50],[140.00,-10.00],[135.00,-10.50],[130.00,-11.00],[125.00,-11.00],[120.00,-10.50],[115.00,-11.00],[110.00,-11.00],[105.50,-6.20],[100.00,-8.00],[96.83,-12.19],[90.00,-12.00],[85.00,-10.00],[80.00,-6.00],[73.00,-4.00],[65.00,-10.00],[60.00,-16.00],[57.50,-20.10],[52.00,-26.00],[44.00,-31.00],[35.00,-33.50],[25.00,-34.50],[18.42,-33.92],[14.00,-30.00],[8.00,-22.00],[2.00,-16.00],[-5.72,-15.93],[-10.00,-12.00],[-14.37,-7.93],[-18.00,-3.00],[-25.00,2.00],[-32.00,5.00],[-40.00,8.00],[-48.00,10.00],[-55.00,12.00],[-60.00,14.00],[-65.00,18.00],[-68.00,22.00],[-70.00,28.00],[-71.00,34.00],[-71.31,41.49]]}",
            CreatedDate = now,
        };

        // ── 2. Chichester — Gipsy Moth IV Full Route (1966-1967) ─
        yield return new FamousVoyage
        {
            Slug = "chichester-gipsy-moth-full-1966",
            Title = "Chichester's Clipper Route Circumnavigation",
            StartYear = 1966,
            EndYear = 1967,
            PersonName = "Sir Francis Chichester",
            VesselName = "Gipsy Moth IV",
            DistanceNauticalMiles = 29600,
            CrewSize = 1,
            VesselType = "Ketch",
            VesselDescription = "53-foot ketch designed by John Illingworth and Angus Primrose, built by Camper & Nicholsons.",
            Summary = "Sir Francis Chichester's solo circumnavigation with one stop, following the old clipper ship route via the three great capes. Departing Plymouth on 27 August 1966 at age 64, he sailed 14,100 miles to Sydney in 107 days, surviving a knockdown in the Tasman Sea. After seven weeks of repairs in Sydney — including a keel modification — he departed on 29 January 1967, rounded Cape Horn on 20 March in fierce conditions, and returned to Plymouth on 28 May after 119 days and 15,500 miles. Queen Elizabeth II knighted him at Greenwich with the same sword Elizabeth I had used to knight Sir Francis Drake.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-4.14,50.38],[-7.00,48.00],[-9.00,44.00],[-10.50,40.00],[-12.00,36.00],[-14.00,32.00],[-17.00,28.00],[-19.00,24.00],[-20.00,20.00],[-21.00,15.00],[-22.00,10.00],[-23.00,5.00],[-24.00,0.00],[-22.00,-4.00],[-18.00,-8.00],[-14.00,-12.00],[-10.00,-16.00],[-6.00,-20.00],[-2.00,-24.00],[2.00,-28.00],[6.00,-31.00],[10.00,-33.00],[14.00,-34.00],[18.42,-33.92],[22.00,-35.00],[26.00,-36.50],[30.00,-37.50],[35.00,-38.00],[40.00,-38.50],[45.00,-39.00],[50.00,-39.50],[55.00,-40.00],[60.00,-40.50],[65.00,-41.00],[70.00,-41.50],[75.00,-42.00],[80.00,-42.00],[85.00,-41.50],[90.00,-41.00],[95.00,-40.00],[100.00,-38.50],[105.00,-37.00],[110.00,-36.00],[115.14,-34.37],[120.00,-34.50],[125.00,-35.00],[130.00,-35.50],[135.00,-36.00],[138.00,-37.00],[142.00,-37.50],[146.00,-36.50],[149.00,-35.00],[151.21,-33.86],[155.00,-36.00],[158.00,-38.00],[160.00,-40.00],[163.00,-42.00],[167.00,-44.00],[172.00,-46.00],[176.00,-47.50],[180.00,-48.00],[-176.00,-49.00],[-172.00,-49.50],[-168.00,-50.00],[-164.00,-50.50],[-160.00,-50.50],[-155.00,-51.00],[-150.00,-51.50],[-145.00,-52.00],[-140.00,-52.00],[-135.00,-52.50],[-130.00,-53.00],[-125.00,-53.00],[-120.00,-53.50],[-115.00,-53.50],[-110.00,-54.00],[-105.00,-54.00],[-100.00,-54.50],[-95.00,-55.00],[-90.00,-55.50],[-85.00,-55.50],[-80.00,-55.80],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-59.00,-46.00],[-57.00,-42.00],[-54.00,-38.00],[-50.00,-33.00],[-45.00,-27.00],[-40.00,-22.00],[-35.00,-16.00],[-30.00,-10.00],[-25.00,-4.00],[-22.00,2.00],[-20.00,8.00],[-18.00,14.00],[-15.00,20.00],[-12.00,28.00],[-10.00,36.00],[-8.00,42.00],[-6.00,46.00],[-4.14,50.38]]}",
            CreatedDate = now,
        };

        // ── 3. Knox-Johnston — Suhaili Full Route (1968-1969) ────
        yield return new FamousVoyage
        {
            Slug = "knox-johnston-suhaili-full-1968",
            Title = "Knox-Johnston's Non-Stop Solo Circumnavigation",
            StartYear = 1968,
            EndYear = 1969,
            PersonName = "Robin Knox-Johnston",
            VesselName = "Suhaili",
            DistanceNauticalMiles = 30123,
            CrewSize = 1,
            VesselType = "Ketch",
            VesselDescription = "32-foot teak double-ended ketch, built by Knox-Johnston in Bombay, India.",
            Summary = "The first solo non-stop circumnavigation of the world. Knox-Johnston departed Falmouth on 14 June 1968 in the 32-foot ketch Suhaili — a heavy teak double-ender he had built in India — as part of the Sunday Times Golden Globe Race. Battling self-steering failures, a flooded cabin, and months of isolation, he was the only one of nine starters to finish. He arrived back in Falmouth on 22 April 1969 after 312 days at sea, covering approximately 30,000 miles. He donated his £5,000 prize money to the family of Donald Crowhurst, whose tragic deception during the same race ended in suicide.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.07,50.15],[-7.00,48.00],[-9.00,44.00],[-10.50,40.00],[-12.00,36.00],[-14.00,32.00],[-16.00,28.00],[-18.00,24.00],[-20.00,20.00],[-22.00,16.00],[-22.50,12.00],[-22.00,8.00],[-20.00,4.00],[-18.00,0.00],[-14.00,-4.00],[-10.00,-8.00],[-6.00,-14.00],[-2.00,-20.00],[2.00,-25.00],[5.00,-28.00],[10.00,-31.00],[14.00,-33.00],[18.42,-33.92],[22.00,-35.00],[26.00,-36.50],[30.00,-37.50],[35.00,-38.50],[40.00,-39.50],[45.00,-40.50],[50.00,-41.50],[55.00,-42.00],[60.00,-42.50],[65.00,-43.00],[70.00,-43.50],[75.00,-44.00],[80.00,-44.00],[85.00,-43.50],[90.00,-43.00],[95.00,-42.00],[100.00,-40.50],[105.00,-39.00],[110.00,-38.00],[115.00,-37.00],[120.00,-38.00],[125.00,-39.00],[130.00,-39.50],[135.00,-40.00],[140.00,-41.00],[145.00,-42.00],[150.00,-42.50],[155.00,-43.00],[160.00,-44.00],[165.00,-45.00],[170.00,-46.00],[175.00,-47.00],[-180.00,-48.00],[-175.00,-49.00],[-170.00,-49.50],[-165.00,-50.00],[-160.00,-50.50],[-155.00,-50.50],[-150.00,-50.50],[-145.00,-51.00],[-140.00,-51.00],[-135.00,-51.50],[-130.00,-52.00],[-125.00,-52.50],[-120.00,-52.50],[-115.00,-53.00],[-110.00,-53.00],[-105.00,-53.50],[-100.00,-54.00],[-95.00,-54.50],[-90.00,-55.00],[-85.00,-55.50],[-80.00,-55.80],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.27,-55.97],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-55.00,-40.00],[-50.00,-35.00],[-45.00,-28.00],[-40.00,-22.00],[-35.00,-16.00],[-30.00,-10.00],[-25.00,-5.00],[-22.00,0.00],[-20.00,5.00],[-18.00,10.00],[-16.00,15.00],[-14.00,22.00],[-12.00,28.00],[-10.00,35.00],[-8.00,40.00],[-6.00,46.00],[-5.07,50.15]]}",
            CreatedDate = now,
        };

        // ── 4. Moitessier — Joshua: The Long Way (1968-1969) ────
        yield return new FamousVoyage
        {
            Slug = "moitessier-joshua-long-way-1968",
            Title = "Moitessier's Long Way: 1.5 Times Around the World",
            StartYear = 1968,
            EndYear = 1969,
            PersonName = "Bernard Moitessier",
            VesselName = "Joshua",
            DistanceNauticalMiles = 37455,
            CrewSize = 1,
            VesselType = "Ketch",
            VesselDescription = "39-foot steel-hulled ketch designed by Jean Knocker, built at Meta shipyard in Toulon.",
            Summary = "The most famous non-finish in sailing history. Moitessier departed Plymouth on 22 August 1968 in the Golden Globe Race aboard his steel-hulled 39-foot ketch Joshua. He sailed brilliantly through the Southern Ocean — at one point averaging 180 miles per day — and rounded Cape Horn in a commanding position to win the race. But instead of turning north for the finish, he catapulted a message onto a passing freighter: 'I am continuing non-stop towards the Pacific Islands because I am happy at sea, and perhaps also to save my soul.' He sailed on another half-circumnavigation to Tahiti, completing roughly one and a half times around the world. His book 'The Long Way' became a counterculture classic.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-4.14,50.38],[-7.00,48.00],[-9.00,44.00],[-10.50,40.00],[-12.00,36.00],[-14.00,32.00],[-16.00,28.00],[-18.00,24.00],[-20.00,20.00],[-22.00,16.00],[-22.50,12.00],[-22.00,8.00],[-20.00,4.00],[-18.00,0.00],[-14.00,-4.00],[-10.00,-8.00],[-6.00,-14.00],[-2.00,-20.00],[2.00,-25.00],[6.00,-29.00],[10.00,-32.00],[14.00,-34.00],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.00],[35.00,-39.00],[40.00,-40.00],[45.00,-41.00],[50.00,-42.00],[55.00,-43.00],[60.00,-43.50],[65.00,-44.00],[70.00,-44.50],[75.00,-45.00],[80.00,-45.50],[85.00,-45.00],[90.00,-44.50],[95.00,-43.50],[100.00,-42.00],[105.00,-40.50],[110.00,-39.00],[115.00,-38.00],[120.00,-39.00],[125.00,-40.00],[130.00,-41.00],[135.00,-42.00],[140.00,-42.50],[145.00,-43.00],[150.00,-44.00],[155.00,-45.00],[160.00,-46.00],[165.00,-47.00],[170.00,-48.00],[175.00,-49.00],[-180.00,-49.50],[-175.00,-50.00],[-170.00,-50.50],[-165.00,-51.00],[-160.00,-51.50],[-155.00,-52.00],[-150.00,-52.50],[-145.00,-53.00],[-140.00,-53.50],[-135.00,-53.50],[-130.00,-54.00],[-125.00,-54.00],[-120.00,-54.50],[-115.00,-54.50],[-110.00,-54.50],[-105.00,-55.00],[-100.00,-55.00],[-95.00,-55.50],[-90.00,-55.50],[-85.00,-55.80],[-80.00,-55.98],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-68.00,-55.00],[-72.00,-52.00],[-78.00,-48.00],[-83.00,-44.00],[-88.00,-40.00],[-95.00,-36.00],[-100.00,-33.00],[-108.00,-30.00],[-115.00,-26.00],[-122.00,-23.00],[-130.00,-21.00],[-138.00,-19.50],[-145.00,-18.50],[-149.57,-17.54]]}",
            CreatedDate = now,
        };

        // ── 5. Ellen MacArthur — B&Q Solo Record (2004-2005) ────
        yield return new FamousVoyage
        {
            Slug = "macarthur-bq-solo-record-2004",
            Title = "MacArthur's Solo Round-the-World Speed Record",
            StartYear = 2004,
            EndYear = 2005,
            PersonName = "Ellen MacArthur",
            VesselName = "B&Q / Castorama",
            DistanceNauticalMiles = 27354,
            CrewSize = 1,
            VesselType = "Trimaran",
            VesselDescription = "75-foot Nigel Irens-designed racing trimaran, built by Boatspeed in Australia.",
            Summary = "Ellen MacArthur's solo round-the-world speed record of 71 days, 14 hours, 18 minutes aboard the 75-foot trimaran B&Q/Castorama. Departing Ushant on 28 November 2004, the 28-year-old Derbyshire-born sailor beat Francis Joyon's previous record by 1 day, 8 hours, and 35 minutes, sailing 27,354 miles through the Southern Ocean at an average speed of 15.9 knots. MacArthur slept in 20-minute increments for 71 days, maintaining the boat through calms, gales, and ice. She became a Dame Commander of the Order of the British Empire and was described by Sir Robin Knox-Johnston as 'the most remarkable sailor of our time.'",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.09,48.46],[-7.00,46.00],[-9.00,42.00],[-10.50,38.00],[-12.00,34.00],[-14.00,30.00],[-16.00,26.00],[-18.00,22.00],[-20.00,18.00],[-22.00,14.00],[-23.00,10.00],[-23.50,6.00],[-23.00,2.00],[-20.00,-3.00],[-15.00,-8.00],[-10.00,-14.00],[-5.00,-20.00],[0.00,-26.00],[4.00,-30.00],[8.00,-33.00],[12.00,-34.00],[15.00,-34.50],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.50],[35.00,-40.00],[40.00,-41.50],[45.00,-42.50],[50.00,-43.50],[55.00,-44.50],[60.00,-45.00],[65.00,-45.50],[70.00,-46.00],[75.00,-46.00],[80.00,-46.00],[85.00,-45.50],[90.00,-45.00],[95.00,-44.00],[100.00,-43.00],[105.00,-40.50],[110.00,-38.00],[115.14,-34.37],[118.00,-36.00],[122.00,-38.00],[126.00,-39.50],[130.00,-40.50],[135.00,-41.50],[140.00,-42.50],[145.00,-44.00],[150.00,-45.50],[155.00,-46.50],[160.00,-47.50],[165.00,-48.00],[170.00,-49.00],[175.00,-50.00],[-180.00,-51.00],[-175.00,-51.50],[-170.00,-52.00],[-165.00,-52.50],[-160.00,-53.00],[-155.00,-53.50],[-150.00,-53.50],[-145.00,-54.00],[-140.00,-54.00],[-135.00,-54.50],[-130.00,-54.50],[-125.00,-55.00],[-120.00,-55.00],[-115.00,-55.50],[-110.00,-55.50],[-105.00,-55.80],[-100.00,-55.80],[-95.00,-55.98],[-90.00,-55.98],[-85.00,-56.00],[-80.00,-55.98],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-55.00,-40.00],[-50.00,-34.00],[-45.00,-28.00],[-40.00,-22.00],[-35.00,-16.00],[-30.00,-10.00],[-26.00,-4.00],[-22.00,2.00],[-18.00,10.00],[-15.00,18.00],[-12.00,26.00],[-10.00,35.00],[-8.00,42.00],[-6.00,46.00],[-5.09,48.46]]}",
            CreatedDate = now,
        };

        // ── 6. First Whitbread Race — Sayula II (1973-1974) ─────
        yield return new FamousVoyage
        {
            Slug = "whitbread-sayula-ii-1973",
            Title = "First Whitbread Round the World Race",
            StartYear = 1973,
            EndYear = 1974,
            PersonName = "Ramon Carlin",
            VesselName = "Sayula II",
            DistanceNauticalMiles = 27500,
            CrewSize = 10,
            VesselType = "Sloop",
            VesselDescription = "Swan 65 production cruiser-racer, designed by Sparkman & Stephens and built by Nautor in Finland.",
            Summary = "The first Whitbread Round the World Race, precursor to today's Ocean Race. Mexican amateur Ramon Carlin, a washing-machine magnate with no ocean racing experience, entered his Swan 65 Sayula II against seasoned British military crews and professional racers. Seventeen boats started from Portsmouth on 8 September 1973 on a 27,500-mile course via Cape Town, Sydney, and Rio de Janeiro. Carlin's crew of family and friends confounded the experts by winning on corrected time, proving that determination and good seamanship could triumph over professional budgets. The race established crewed round-the-world racing as a sporting spectacle.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.09,50.80],[-3.00,49.50],[-5.00,48.00],[-7.00,45.00],[-9.00,42.00],[-10.50,40.00],[-12.00,36.00],[-14.00,32.00],[-17.00,28.00],[-19.00,24.00],[-20.00,20.00],[-21.00,16.00],[-22.00,12.00],[-22.00,8.00],[-20.00,4.00],[-16.00,0.00],[-12.00,-4.00],[-8.00,-8.00],[-4.00,-12.00],[0.00,-16.00],[4.00,-20.00],[8.00,-24.00],[10.00,-28.00],[14.00,-32.00],[18.42,-33.92],[22.00,-35.00],[26.00,-36.50],[30.00,-37.50],[35.00,-38.00],[40.00,-38.50],[45.00,-39.00],[50.00,-39.50],[55.00,-40.00],[60.00,-40.50],[65.00,-41.00],[70.00,-41.50],[75.00,-42.00],[80.00,-42.00],[85.00,-41.50],[90.00,-40.50],[95.00,-39.50],[100.00,-38.50],[105.00,-37.00],[110.00,-36.00],[115.14,-34.37],[120.00,-34.50],[125.00,-34.50],[130.00,-34.50],[135.00,-35.00],[138.00,-36.00],[142.00,-36.50],[146.00,-35.50],[149.00,-34.50],[151.21,-33.86],[155.00,-36.00],[158.00,-38.00],[160.00,-40.00],[163.00,-42.00],[167.00,-44.00],[172.00,-46.00],[176.00,-47.50],[180.00,-48.00],[-176.00,-49.00],[-172.00,-49.50],[-168.00,-50.00],[-164.00,-50.50],[-160.00,-51.00],[-155.00,-51.50],[-150.00,-52.00],[-145.00,-52.50],[-140.00,-53.00],[-130.00,-53.50],[-120.00,-54.00],[-110.00,-54.50],[-100.00,-55.00],[-90.00,-55.50],[-80.00,-55.80],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-55.00,-40.00],[-52.00,-35.00],[-48.00,-30.00],[-45.00,-25.00],[-43.17,-22.91],[-40.00,-18.00],[-38.00,-14.00],[-35.00,-10.00],[-33.00,-5.00],[-30.00,0.00],[-28.00,5.00],[-25.00,10.00],[-22.00,15.00],[-18.00,22.00],[-15.00,28.00],[-12.00,35.00],[-8.00,42.00],[-5.00,48.00],[-1.09,50.80]]}",
            CreatedDate = now,
        };

        // ── 7. Vendée Globe Typical Modern Route ────────────────
        yield return new FamousVoyage
        {
            Slug = "vendee-globe-modern-route",
            Title = "Vendée Globe: The Modern IMOCA Route",
            StartYear = 2020,
            EndYear = 2025,
            PersonName = "Various",
            VesselName = "IMOCA 60 foiling monohulls",
            DistanceNauticalMiles = 24300,
            CrewSize = 1,
            VesselType = "IMOCA 60",
            VesselDescription = "Latest-generation 60-foot foiling monohulls with canting keels and twin rudders.",
            Summary = "The modern Vendée Globe route shaped by ice exclusion zones. Since the introduction of mandatory ice gates in 2008, IMOCA 60 skippers can no longer dip as far south as they once did, but the foiling generation compensates with staggering straight-line speed — Charlie Dalin's 2024-25 winning time of 64 days, 19 hours, 22 minutes represents a quantum leap from the 109 days of the first edition in 1989. The route from Les Sables-d'Olonne passes the three great capes, threading between ice gates and the Southern Ocean's relentless depressions. The race remains the only solo, non-stop, unassisted circumnavigation event in existence.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.78,46.50],[-3.00,45.00],[-5.00,43.00],[-7.00,41.00],[-9.00,38.00],[-11.00,35.00],[-13.00,31.00],[-15.00,27.00],[-17.00,23.00],[-18.00,20.00],[-20.00,16.00],[-22.00,12.00],[-23.00,8.00],[-23.50,5.00],[-23.00,2.00],[-21.00,-2.00],[-17.00,-8.00],[-12.00,-14.00],[-6.00,-20.00],[0.00,-26.00],[4.00,-30.00],[8.00,-33.00],[12.00,-34.50],[15.00,-35.00],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.50],[35.00,-40.00],[40.00,-41.00],[45.00,-42.00],[50.00,-43.00],[55.00,-44.00],[60.00,-45.00],[65.00,-45.50],[70.00,-46.00],[75.00,-46.50],[80.00,-47.00],[85.00,-46.50],[90.00,-46.00],[95.00,-45.50],[100.00,-44.50],[105.00,-42.00],[110.00,-39.00],[115.14,-34.37],[118.00,-36.00],[122.00,-38.00],[126.00,-39.50],[130.00,-40.50],[135.00,-42.00],[140.00,-43.00],[145.00,-44.50],[150.00,-46.00],[155.00,-47.00],[160.00,-47.50],[165.00,-48.00],[170.00,-49.00],[175.00,-50.00],[-180.00,-50.50],[-175.00,-51.00],[-170.00,-51.50],[-165.00,-52.00],[-160.00,-52.50],[-155.00,-53.00],[-150.00,-53.50],[-145.00,-53.50],[-140.00,-54.00],[-135.00,-54.50],[-130.00,-54.50],[-125.00,-55.00],[-120.00,-55.00],[-115.00,-55.00],[-110.00,-55.50],[-105.00,-55.50],[-100.00,-55.50],[-95.00,-55.80],[-90.00,-55.80],[-85.00,-56.00],[-80.00,-55.98],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-55.00,-40.00],[-50.00,-35.00],[-45.00,-28.00],[-40.00,-22.00],[-35.00,-16.00],[-30.00,-10.00],[-26.00,-4.00],[-22.00,2.00],[-20.00,8.00],[-17.00,14.00],[-14.00,20.00],[-12.00,25.00],[-9.00,32.00],[-6.00,38.00],[-4.00,42.00],[-1.78,46.50]]}",
            CreatedDate = now,
        };

        // ── 8. Sydney-Hobart Race Route ─────────────────────────
        yield return new FamousVoyage
        {
            Slug = "sydney-hobart-race-route",
            Title = "Sydney-Hobart Yacht Race",
            StartYear = 1945,
            EndYear = 2026,
            PersonName = "Various",
            VesselName = "Various ocean racing yachts",
            DistanceNauticalMiles = 628,
            CrewSize = 10,
            VesselType = "Various",
            VesselDescription = "Mixed fleet from 30-foot cruiser-racers to 100-foot maxis.",
            Summary = "The 628-nautical-mile Sydney-Hobart race, first sailed on Boxing Day 1945, is one of the most gruelling short offshore races in the world. The fleet pours out of Sydney Harbour under the gaze of thousands of spectators, heads south down the New South Wales coast, crosses the notorious Bass Strait — where the shallow continental shelf amplifies Southern Ocean swells into steep, breaking seas — then runs down the east coast of Tasmania past Tasman Island. The final approach through Storm Bay into the Derwent River can be a drifting nightmare or a screaming reach. The 1998 race, in which six sailors died in a catastrophic storm, remains the darkest chapter in Australian ocean racing.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[151.21,-33.86],[151.15,-34.10],[151.05,-34.40],[150.95,-34.80],[150.85,-35.20],[150.75,-35.60],[150.65,-36.00],[150.55,-36.40],[150.45,-36.80],[150.35,-37.20],[150.10,-37.60],[149.80,-38.00],[149.50,-38.40],[149.20,-38.80],[148.90,-39.20],[148.70,-39.60],[148.50,-39.90],[148.35,-40.30],[148.20,-40.70],[148.10,-41.00],[148.00,-41.30],[147.95,-41.60],[147.90,-41.90],[147.85,-42.20],[147.80,-42.50],[147.75,-42.80],[147.60,-42.95],[147.45,-42.98],[147.33,-42.88]]}",
            CreatedDate = now,
        };

        // ── 9. Fastnet Race Route ───────────────────────────────
        yield return new FamousVoyage
        {
            Slug = "fastnet-race-route",
            Title = "The Rolex Fastnet Race",
            StartYear = 1925,
            EndYear = 2026,
            PersonName = "Various",
            VesselName = "Various ocean racing yachts",
            DistanceNauticalMiles = 603,
            CrewSize = 8,
            VesselType = "Various",
            VesselDescription = "Mixed fleet from Class40s to maxis and multihulls.",
            Summary = "The Fastnet Race, first sailed in 1925, is the classic offshore race of the British Isles and a pinnacle of the RORC calendar. The fleet starts from the Royal Yacht Squadron line at Cowes, exits the Solent through the Needles Channel, runs west along the English Channel past Portland Bill, Start Point, and the Lizard, rounds Land's End, crosses the Celtic Sea to the Fastnet Rock off southwest Ireland, then returns via the Isles of Scilly to the finish. The 1979 Fastnet, in which a Force 10 storm killed 15 sailors and sank five yachts from a fleet of 303, transformed ocean racing safety standards worldwide.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.30,50.76],[-1.40,50.72],[-1.55,50.68],[-1.70,50.65],[-1.90,50.62],[-2.10,50.58],[-2.30,50.55],[-2.50,50.52],[-2.80,50.48],[-3.10,50.40],[-3.40,50.30],[-3.63,50.22],[-3.90,50.15],[-4.20,50.10],[-4.50,50.05],[-4.80,50.00],[-5.05,49.97],[-5.20,49.96],[-5.40,50.00],[-5.55,50.05],[-5.71,50.07],[-5.85,50.12],[-6.00,50.20],[-6.15,50.30],[-6.30,50.40],[-6.60,50.50],[-7.00,50.65],[-7.40,50.80],[-7.80,50.95],[-8.20,51.10],[-8.60,51.20],[-9.00,51.30],[-9.30,51.35],[-9.60,51.39],[-9.30,51.30],[-9.00,51.15],[-8.60,51.00],[-8.20,50.85],[-7.80,50.70],[-7.40,50.55],[-7.00,50.40],[-6.60,50.20],[-6.35,49.95],[-6.10,49.85],[-5.80,49.80],[-5.50,49.78],[-5.20,49.78],[-4.80,49.80],[-4.40,49.78],[-4.00,49.75],[-3.50,49.72],[-3.00,49.68],[-2.50,49.65],[-2.07,49.65]]}",
            CreatedDate = now,
        };

        // ── 10. Route du Rhum ───────────────────────────────────
        yield return new FamousVoyage
        {
            Slug = "route-du-rhum-transatlantic",
            Title = "Route du Rhum: Saint-Malo to Guadeloupe",
            StartYear = 1978,
            EndYear = 2026,
            PersonName = "Various",
            VesselName = "Various multihulls and monohulls",
            DistanceNauticalMiles = 3542,
            CrewSize = 1,
            VesselType = "Various",
            VesselDescription = "Solo fleet: Ultim trimarans, IMOCA 60s, Class40s, Ocean Fifty multihulls, and Rhum Mono.",
            Summary = "The Route du Rhum is France's most prestigious solo transatlantic race, sailed every four years from Saint-Malo to Pointe-à-Pitre, Guadeloupe — 3,542 nautical miles across the North Atlantic. Created in 1978 by Michel Etevenon to rival British transatlantic events, the race quickly became the proving ground for French multihull design. The course heads south from Brittany through the Bay of Biscay, skirts the Azores High, picks up the northeast trades near the Canaries, and runs downwind across the tropics to the Caribbean. The fastest Ultim trimarans now complete the crossing in under seven days.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-2.00,48.65],[-3.00,48.50],[-4.00,48.40],[-5.09,48.46],[-6.00,48.00],[-7.00,47.50],[-8.00,46.50],[-9.00,45.50],[-10.00,44.50],[-11.00,43.00],[-12.00,41.50],[-13.00,40.00],[-14.00,38.50],[-15.00,37.00],[-16.00,35.50],[-17.00,34.00],[-18.00,32.00],[-19.00,30.50],[-20.00,29.00],[-22.00,27.50],[-24.00,26.00],[-26.00,25.00],[-28.00,24.00],[-30.00,23.00],[-32.00,22.50],[-34.00,22.00],[-36.00,21.50],[-38.00,21.00],[-40.00,20.50],[-42.00,20.00],[-44.00,19.50],[-46.00,19.00],[-48.00,18.50],[-50.00,18.00],[-52.00,17.50],[-54.00,17.00],[-55.00,16.80],[-57.00,16.60],[-59.00,16.40],[-61.53,16.24]]}",
            CreatedDate = now,
        };

        // ── 11. François Gabart Solo Record (2017) ──────────────
        yield return new FamousVoyage
        {
            Slug = "gabart-macif-solo-record-2017",
            Title = "Gabart's Solo Circumnavigation Record",
            StartYear = 2017,
            EndYear = 2017,
            PersonName = "François Gabart",
            VesselName = "MACIF",
            DistanceNauticalMiles = 27860,
            CrewSize = 1,
            VesselType = "Trimaran",
            VesselDescription = "100-foot VPLP-Verdier flying trimaran, capable of sustained speeds above 30 knots.",
            Summary = "François Gabart's shattering solo circumnavigation record of 42 days, 16 hours, 40 minutes aboard the 100-foot trimaran MACIF. Departing the Ushant-Lizard line on 4 November 2017, the 34-year-old Frenchman beat Thomas Coville's 2016 record by more than six days. MACIF covered 27,860 miles at an average speed of 27.2 knots — faster than many crewed records. Gabart crossed from the Cape of Good Hope to Cape Leeuwin in just over four days. The record demonstrated that the latest generation of flying trimarans had made solo sailing faster than anyone thought possible.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.09,48.46],[-7.00,46.00],[-9.00,42.00],[-11.00,38.00],[-13.00,34.00],[-15.00,30.00],[-17.00,26.00],[-19.00,22.00],[-20.00,18.00],[-21.00,14.00],[-21.50,10.00],[-21.00,6.00],[-19.00,2.00],[-15.00,-3.00],[-10.00,-10.00],[-5.00,-18.00],[0.00,-25.00],[4.00,-30.00],[8.00,-32.50],[12.00,-34.00],[15.00,-34.50],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.50],[35.00,-39.50],[40.00,-40.50],[45.00,-41.50],[50.00,-42.50],[55.00,-43.50],[60.00,-44.50],[65.00,-45.00],[70.00,-45.50],[75.00,-46.00],[80.00,-46.00],[85.00,-46.00],[90.00,-45.00],[95.00,-44.00],[100.00,-42.00],[105.00,-40.00],[110.00,-37.50],[115.14,-34.37],[120.00,-37.00],[125.00,-39.00],[130.00,-40.50],[135.00,-42.00],[140.00,-43.00],[145.00,-44.50],[150.00,-46.00],[155.00,-47.00],[160.00,-48.00],[165.00,-49.00],[170.00,-50.00],[175.00,-50.50],[-180.00,-51.00],[-175.00,-51.50],[-170.00,-52.00],[-165.00,-52.50],[-160.00,-53.00],[-155.00,-53.50],[-150.00,-53.50],[-145.00,-54.00],[-140.00,-54.00],[-135.00,-54.50],[-130.00,-54.50],[-125.00,-55.00],[-120.00,-55.00],[-115.00,-55.00],[-110.00,-55.50],[-105.00,-55.50],[-100.00,-55.50],[-95.00,-55.80],[-90.00,-55.80],[-85.00,-56.00],[-80.00,-55.98],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-54.00,-40.00],[-50.00,-35.00],[-45.00,-28.00],[-40.00,-22.00],[-35.00,-16.00],[-30.00,-10.00],[-25.00,-4.00],[-22.00,2.00],[-19.00,10.00],[-16.00,18.00],[-13.00,26.00],[-10.00,34.00],[-8.00,40.00],[-6.00,44.00],[-5.09,48.46]]}",
            CreatedDate = now,
        };

        // ── 12. Francis Joyon Crewed Record (2017) ──────────────
        yield return new FamousVoyage
        {
            Slug = "joyon-idec-sport-crewed-record-2017",
            Title = "Joyon's Jules Verne Trophy: Crewed Circumnavigation Record",
            StartYear = 2017,
            EndYear = 2017,
            PersonName = "Francis Joyon",
            VesselName = "IDEC Sport",
            DistanceNauticalMiles = 26412,
            CrewSize = 6,
            VesselType = "Trimaran",
            VesselDescription = "97-foot VPLP-designed maxi-trimaran, originally Banque Populaire V.",
            Summary = "Francis Joyon and a crew of five set the Jules Verne Trophy record of 40 days, 23 hours, 30 minutes aboard the 97-foot trimaran IDEC Sport, crossing the Ushant-Lizard line on 26 January 2017. The crew sailed 26,412 miles at an average speed of 26.85 knots with peak speeds above 44 knots. They broke six intermediate records en route, including Cape of Good Hope to Cape Leeuwin in 4 days 9 hours. Joyon, who had previously held the solo round-the-world record, proved that a small, tight crew could outperform the large professional teams that had dominated the Jules Verne Trophy.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.09,48.46],[-7.00,46.00],[-9.00,42.00],[-11.00,38.00],[-13.00,34.00],[-15.00,30.00],[-17.00,26.00],[-19.00,22.00],[-20.00,18.00],[-21.00,14.00],[-21.50,10.00],[-21.00,6.00],[-19.00,2.00],[-15.00,-3.00],[-10.00,-10.00],[-5.00,-18.00],[0.00,-25.00],[4.00,-30.00],[8.00,-32.50],[12.00,-34.00],[15.00,-34.50],[18.42,-33.92],[22.00,-35.00],[26.00,-37.00],[30.00,-38.50],[35.00,-39.50],[40.00,-40.50],[45.00,-41.50],[50.00,-42.50],[55.00,-43.50],[60.00,-44.50],[65.00,-45.00],[70.00,-45.50],[75.00,-46.00],[80.00,-46.00],[85.00,-46.00],[90.00,-45.00],[95.00,-44.00],[100.00,-42.00],[105.00,-40.00],[110.00,-37.50],[115.14,-34.37],[120.00,-37.00],[125.00,-39.00],[130.00,-40.50],[135.00,-42.00],[140.00,-43.00],[145.00,-44.50],[150.00,-46.00],[155.00,-47.00],[160.00,-48.00],[165.00,-49.00],[170.00,-50.00],[175.00,-50.50],[-180.00,-51.00],[-175.00,-51.50],[-170.00,-52.00],[-165.00,-52.50],[-160.00,-53.00],[-155.00,-53.50],[-150.00,-53.50],[-145.00,-54.00],[-140.00,-54.00],[-135.00,-54.50],[-130.00,-54.50],[-125.00,-55.00],[-120.00,-55.00],[-115.00,-55.00],[-110.00,-55.50],[-105.00,-55.50],[-100.00,-55.50],[-95.00,-55.80],[-90.00,-55.80],[-85.00,-56.00],[-80.00,-55.98],[-75.00,-55.98],[-72.00,-56.00],[-69.00,-55.80],[-67.30,-55.98],[-65.00,-54.00],[-62.00,-50.00],[-58.00,-45.00],[-54.00,-40.00],[-50.00,-35.00],[-45.00,-28.00],[-40.00,-22.00],[-35.00,-16.00],[-30.00,-10.00],[-25.00,-4.00],[-22.00,2.00],[-19.00,10.00],[-16.00,18.00],[-13.00,26.00],[-10.00,34.00],[-8.00,40.00],[-6.00,44.00],[-5.09,48.46]]}",
            CreatedDate = now,
        };

        // ── 13. ARC Rally Detailed Route ────────────────────────
        yield return new FamousVoyage
        {
            Slug = "arc-rally-detailed-route",
            Title = "ARC Rally: Las Palmas to Rodney Bay",
            StartYear = 1986,
            EndYear = 2026,
            PersonName = "Various",
            VesselName = "Various cruising yachts",
            DistanceNauticalMiles = 2700,
            CrewSize = 4,
            VesselType = "Various",
            VesselDescription = "Mixed fleet of 200-300 cruising yachts and racing boats, 35-60 feet.",
            Summary = "The Atlantic Rally for Cruisers — the world's largest transatlantic sailing event — follows the classic trade-wind route from Las Palmas de Gran Canaria to Rodney Bay, Saint Lucia. Each November, 200-300 yachts depart in a staggered start, heading south-southwest to pick up the northeast trades around 20°N before turning west for the 2,700-mile rhumb-line crossing. Most boats sail slightly south of the direct route to stay in stronger, more consistent trades, passing between the Cape Verde Islands and the Canaries. Crossing times range from 12 days for fast racing yachts to 24 days for heavy cruising boats.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-15.42,28.15],[-17.00,27.00],[-19.00,26.00],[-21.00,25.00],[-23.00,24.00],[-25.00,23.50],[-27.00,23.00],[-29.00,22.50],[-31.00,22.00],[-33.00,21.50],[-35.00,21.00],[-37.00,20.50],[-39.00,20.00],[-41.00,19.50],[-43.00,19.00],[-45.00,18.50],[-47.00,18.00],[-49.00,17.00],[-51.00,16.50],[-53.00,16.00],[-55.00,15.50],[-57.00,15.00],[-58.50,14.50],[-60.00,14.20],[-60.95,14.08]]}",
            CreatedDate = now,
        };

        // ── 14. Coconut Milk Run Detailed Route ─────────────────
        yield return new FamousVoyage
        {
            Slug = "coconut-milk-run-detailed",
            Title = "The Coconut Milk Run: Panama to New Zealand",
            StartYear = 1950,
            EndYear = 2026,
            PersonName = "Various",
            VesselName = "Various cruising yachts",
            DistanceNauticalMiles = 9500,
            CrewSize = 3,
            VesselType = "Various",
            VesselDescription = "Mix of cruising monohulls and catamarans, typically 38-50 feet, with the full Pacific passage to New Zealand.",
            Summary = "The complete trade-wind cruising route across the Pacific, from Panama to New Zealand. After transiting the Panama Canal, boats sail south to the Galapagos (a restricted anchorage requiring permits), then make the 3,000-mile downwind crossing to the Marquesas — typically 18-22 days of broad reaching in the southeast trades. From Hiva Oa, the route threads through the dangerous coral atolls of the Tuamotus to Tahiti, then continues west through the Cook Islands and Tonga to Fiji. The final 1,100-mile leg from Fiji to New Zealand must be timed carefully to avoid cyclones — most boats depart in late October or early November.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-79.57,8.95],[-80.50,8.00],[-82.00,6.50],[-83.50,5.00],[-85.00,3.50],[-87.00,2.00],[-88.50,0.50],[-90.30,-0.74],[-93.00,-1.50],[-96.00,-2.50],[-100.00,-3.50],[-104.00,-4.50],[-108.00,-5.00],[-112.00,-5.50],[-116.00,-6.00],[-120.00,-7.00],[-125.00,-8.00],[-130.00,-8.50],[-135.00,-9.00],[-139.00,-9.75],[-141.00,-10.50],[-143.00,-12.00],[-145.00,-14.00],[-147.00,-16.00],[-149.57,-17.54],[-152.00,-18.00],[-155.00,-18.50],[-158.00,-19.00],[-160.00,-19.00],[-163.00,-19.50],[-166.00,-20.00],[-169.00,-20.50],[-172.00,-20.80],[-175.20,-21.21],[-177.00,-20.50],[-179.00,-19.50],[179.50,-18.80],[178.44,-18.14],[177.00,-19.00],[176.00,-20.00],[175.50,-22.00],[175.00,-24.00],[174.80,-26.00],[174.60,-28.00],[174.40,-30.00],[174.30,-32.00],[174.20,-34.00],[174.12,-35.31]]}",
            CreatedDate = now,
        };

        // ── 15. Pardeys' Seraffyn Circumnavigation ──────────────
        yield return new FamousVoyage
        {
            Slug = "pardey-seraffyn-circumnavigation-1969",
            Title = "The Pardeys' Engineless Circumnavigation",
            StartYear = 1969,
            EndYear = 1980,
            PersonName = "Lin and Larry Pardey",
            VesselName = "Seraffyn",
            DistanceNauticalMiles = 47000,
            CrewSize = 2,
            VesselType = "Cutter",
            VesselDescription = "24-foot 7-inch engineless Lyle Hess-designed Bristol Channel cutter, built by the Pardeys in Costa Mesa, California.",
            Summary = "Lin and Larry Pardey's 11-year, 47,000-mile circumnavigation aboard Seraffyn, a 24-foot 7-inch engineless Lyle Hess cutter Larry built himself in Costa Mesa, California. Departing Southern California in late 1969, they transited the Panama Canal, crossed the Atlantic to Europe, cruised the Mediterranean and Baltic, passed through the Red Sea and Indian Ocean, explored Southeast Asia and Japan, then returned to North America via the North Pacific, completing the east-about loop in 1980. The Pardeys proved that blue-water cruising didn't require a large boat, an engine, or a large bank account — just skill, patience, and good seamanship. Their books inspired a generation of cruisers to cast off the docklines.",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-117.93,33.63],[-116.00,32.00],[-114.00,29.00],[-112.00,26.00],[-110.00,23.00],[-108.00,20.00],[-104.00,18.00],[-98.00,16.00],[-92.00,14.00],[-88.00,12.00],[-85.00,10.00],[-82.00,9.00],[-79.57,8.95],[-78.00,10.00],[-76.00,12.00],[-74.00,14.00],[-72.00,15.00],[-70.00,16.00],[-66.00,18.00],[-62.00,18.50],[-58.00,19.00],[-55.00,20.00],[-50.00,22.00],[-45.00,25.00],[-40.00,28.00],[-35.00,30.00],[-30.00,33.00],[-25.00,35.00],[-20.00,37.00],[-15.00,38.50],[-10.00,40.00],[-7.00,42.00],[-4.00,43.50],[-2.00,44.00],[0.00,43.50],[2.00,43.50],[4.00,43.20],[6.00,43.30],[8.00,43.50],[10.00,43.50],[12.00,42.00],[14.00,41.00],[16.00,39.50],[18.00,38.00],[20.00,37.50],[22.00,37.00],[24.00,36.50],[25.00,37.00],[26.00,38.00],[27.00,39.00],[28.50,40.00],[29.50,41.00],[30.00,40.50],[31.00,38.00],[32.00,35.00],[32.30,31.30],[33.00,28.00],[34.50,24.00],[38.00,20.00],[42.00,16.00],[43.00,14.50],[44.50,12.50],[48.00,11.00],[52.00,10.00],[56.00,10.00],[60.00,10.00],[65.00,8.00],[70.00,6.00],[75.00,5.00],[80.00,5.00],[85.00,3.00],[90.00,0.00],[95.00,-2.00],[100.00,-4.00],[104.00,-5.00],[105.50,-6.20],[106.00,-4.00],[106.50,-2.00],[106.50,0.00],[106.00,2.00],[108.00,5.00],[110.00,8.00],[113.00,10.00],[116.00,12.00],[118.00,14.00],[120.00,16.00],[122.00,20.00],[124.00,24.00],[126.00,28.00],[128.00,32.00],[130.00,34.00],[132.00,35.00],[135.00,35.00],[138.00,36.00],[141.00,38.00],[143.00,40.00],[145.00,42.00],[148.00,43.00],[152.00,43.50],[155.00,43.00],[160.00,42.00],[165.00,41.00],[170.00,40.50],[175.00,40.00],[-180.00,40.00],[-175.00,40.00],[-170.00,40.00],[-165.00,39.50],[-160.00,39.00],[-155.00,38.50],[-150.00,38.00],[-145.00,37.50],[-140.00,37.00],[-135.00,36.00],[-130.00,35.00],[-125.00,34.00],[-120.00,33.50],[-117.93,33.63]]}",
            CreatedDate = now,
        };
    }

    //  VOYAGE WAYPOINTS — named stops along each voyage

    public IEnumerable<VoyageWaypointSeedStub> GetVoyageWaypoints()
    {
        // ── Slocum's Spray (Full Route) ─────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 0, Name = "Boston", Latitude = 42.36, Longitude = -70.90, EventDescription = "Departure from Boston Harbor aboard the rebuilt Spray.", EventDate = "April 1895", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 1, Name = "Gibraltar", Latitude = 36.13, Longitude = -5.37, EventDescription = "Crossed the Atlantic; entered and quickly abandoned the Mediterranean due to Riffian pirate threats.", EventDate = "August 1895", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 2, Name = "Rio de Janeiro", Latitude = -22.91, Longitude = -43.17, EventDescription = "Provisioned in Brazil after recrossing the Atlantic.", EventDate = "November 1895", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 3, Name = "Strait of Magellan", Latitude = -52.50, Longitude = -70.90, EventDescription = "Navigated the treacherous strait twice — Fuegian attacks forced a retreat and second attempt.", EventDate = "February 1896", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 4, Name = "Juan Fernandez Islands", Latitude = -33.63, Longitude = -78.85, EventDescription = "Robinson Crusoe's island — restocked supplies.", EventDate = "April 1896", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 5, Name = "Samoa", Latitude = -13.83, Longitude = -172.00, EventDescription = "Met Robert Louis Stevenson's family in Apia.", EventDate = "August 1896", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 6, Name = "Sydney", Latitude = -33.86, Longitude = 151.21, EventDescription = "Warm Australian reception; gave lectures to enthusiastic crowds.", EventDate = "November 1896", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 7, Name = "Torres Strait", Latitude = -10.50, Longitude = 142.50, EventDescription = "Threaded the reef-strewn passage between Australia and New Guinea.", EventDate = "May 1897", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 8, Name = "Cocos Keeling Islands", Latitude = -12.19, Longitude = 96.83, EventDescription = "Remote Indian Ocean atoll; provisioned briefly.", EventDate = "July 1897", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 9, Name = "Mauritius", Latitude = -20.10, Longitude = 57.50, EventDescription = "Restocked at Port Louis.", EventDate = "September 1897", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 10, Name = "Cape Town", Latitude = -33.92, Longitude = 18.42, EventDescription = "Final major provisioning stop; met President Kruger (who insisted the earth was flat).", EventDate = "December 1897", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "slocum-spray-full-route-1895", SortOrder = 11, Name = "Newport, Rhode Island", Latitude = 41.49, Longitude = -71.31, EventDescription = "Completed the first solo circumnavigation in history after 46,000 miles.", EventDate = "June 1898", Kind = 4 };

        // ── Chichester (Full Route) ─────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-full-1966", SortOrder = 0, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Departed at age 64 to follow the clipper ship route solo.", EventDate = "August 1966", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-full-1966", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape in the Southern Ocean.", EventDate = "October 1966", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-full-1966", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Passed Australia's southwest cape; survived a near-capsize.", EventDate = "November 1966", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-full-1966", SortOrder = 3, Name = "Sydney", Latitude = -33.86, Longitude = 151.21, EventDescription = "Arrived after 107 days; seven weeks of repairs including a keel modification.", EventDate = "December 1966", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-full-1966", SortOrder = 4, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn in fierce conditions on 20 March 1967.", EventDate = "March 1967", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "chichester-gipsy-moth-full-1966", SortOrder = 5, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Returned after 119 days from Sydney. Knighted by the Queen at Greenwich.", EventDate = "May 1967", Kind = 4 };

        // ── Knox-Johnston (Full Route) ──────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-full-1968", SortOrder = 0, Name = "Falmouth", Latitude = 50.15, Longitude = -5.07, EventDescription = "Departed on the Golden Globe Race, solo and non-stop.", EventDate = "June 1968", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-full-1968", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape after battling self-steering failures.", EventDate = "September 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-full-1968", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Passed the second great cape; flooded cabin nearly sank the boat.", EventDate = "November 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-full-1968", SortOrder = 3, Name = "Cape Horn", Latitude = -55.97, Longitude = -67.27, EventDescription = "Rounded the Horn, completing the passage of all three great capes.", EventDate = "January 1969", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "knox-johnston-suhaili-full-1968", SortOrder = 4, Name = "Falmouth", Latitude = 50.15, Longitude = -5.07, EventDescription = "Completed the first solo non-stop circumnavigation after 312 days.", EventDate = "April 1969", Kind = 4 };

        // ── Moitessier (Long Way) ───────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-long-way-1968", SortOrder = 0, Name = "Plymouth", Latitude = 50.38, Longitude = -4.14, EventDescription = "Departed in the Golden Globe Race alongside Knox-Johnston and others.", EventDate = "August 1968", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-long-way-1968", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the Cape, averaging 180 miles per day in the Southern Ocean.", EventDate = "October 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-long-way-1968", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Passed Australia's southwest cape.", EventDate = "November 1968", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-long-way-1968", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn in commanding race position — then kept sailing.", EventDate = "February 1969", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "moitessier-joshua-long-way-1968", SortOrder = 4, Name = "Tahiti", Latitude = -17.54, Longitude = -149.57, EventDescription = "Sailed on to Tahiti: 'to save my soul.' The Long Way became a counterculture classic.", EventDate = "June 1969", Kind = 4 };

        // ── MacArthur (Solo Record) ─────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-solo-record-2004", SortOrder = 0, Name = "Ushant", Latitude = 48.46, Longitude = -5.09, EventDescription = "Crossed the Ushant-Lizard timing line to start the record attempt.", EventDate = "November 2004", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-solo-record-2004", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Rounded the first great cape ahead of record pace.", EventDate = "December 2004", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-solo-record-2004", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Passed Australia at record pace.", EventDate = "January 2005", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-solo-record-2004", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn still ahead of Joyon's record.", EventDate = "January 2005", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "macarthur-bq-solo-record-2004", SortOrder = 4, Name = "Ushant", Latitude = 48.46, Longitude = -5.09, EventDescription = "Crossed the finish, beating the record by 33 hours. Became Dame Ellen MacArthur.", EventDate = "February 2005", Kind = 4 };

        // ── Whitbread — Sayula II ───────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "whitbread-sayula-ii-1973", SortOrder = 0, Name = "Portsmouth", Latitude = 50.80, Longitude = -1.09, EventDescription = "17 boats started the first Whitbread Round the World Race.", EventDate = "September 1973", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "whitbread-sayula-ii-1973", SortOrder = 1, Name = "Cape Town", Latitude = -33.92, Longitude = 18.42, EventDescription = "First stopover — 6,500 miles from Portsmouth.", EventDate = "October 1973", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "whitbread-sayula-ii-1973", SortOrder = 2, Name = "Sydney", Latitude = -33.86, Longitude = 151.21, EventDescription = "Second stopover after the Southern Ocean leg.", EventDate = "December 1973", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "whitbread-sayula-ii-1973", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn on the leg from Sydney to Rio.", EventDate = "February 1974", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "whitbread-sayula-ii-1973", SortOrder = 4, Name = "Rio de Janeiro", Latitude = -22.91, Longitude = -43.17, EventDescription = "Third and final stopover.", EventDate = "February 1974", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "whitbread-sayula-ii-1973", SortOrder = 5, Name = "Portsmouth", Latitude = 50.80, Longitude = -1.09, EventDescription = "Amateur crew of Sayula II won on corrected time, stunning the professional sailors.", EventDate = "April 1974", Kind = 4 };

        // ── Vendée Globe Modern Route ────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-modern-route", SortOrder = 0, Name = "Les Sables-d'Olonne", Latitude = 46.50, Longitude = -1.78, EventDescription = "Race start — solo, non-stop, unassisted circumnavigation with ice exclusion zones.", EventDate = "November", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-modern-route", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "First great cape — the gate to the Southern Ocean.", EventDate = "December", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-modern-route", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Second great cape — Indian-Southern Ocean boundary.", EventDate = "January", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-modern-route", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Third and most feared great cape.", EventDate = "January", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "vendee-globe-modern-route", SortOrder = 4, Name = "Les Sables-d'Olonne", Latitude = 46.50, Longitude = -1.78, EventDescription = "Race finish — Charlie Dalin's 2024-25 record: 64 days, 19 hours, 22 minutes.", EventDate = "February", Kind = 4 };

        // ── Sydney-Hobart ───────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "sydney-hobart-race-route", SortOrder = 0, Name = "Sydney Harbour", Latitude = -33.86, Longitude = 151.21, EventDescription = "Boxing Day start beneath the Harbour Bridge and Opera House.", EventDate = "December 26", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "sydney-hobart-race-route", SortOrder = 1, Name = "Bass Strait", Latitude = -39.50, Longitude = 148.50, EventDescription = "Notorious for steep, breaking seas as Southern Ocean swells pile onto the continental shelf.", EventDate = "December 27-28", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "sydney-hobart-race-route", SortOrder = 2, Name = "Tasman Island", Latitude = -43.00, Longitude = 148.00, EventDescription = "Dramatic sea cliffs mark the turn into Storm Bay.", EventDate = "December 28-29", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "sydney-hobart-race-route", SortOrder = 3, Name = "Hobart (Constitution Dock)", Latitude = -42.88, Longitude = 147.33, EventDescription = "Finish line at Constitution Dock on the Derwent River.", EventDate = "December 28-31", Kind = 4 };

        // ── Fastnet Race ────────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "fastnet-race-route", SortOrder = 0, Name = "Cowes", Latitude = 50.76, Longitude = -1.30, EventDescription = "Start from the Royal Yacht Squadron line.", EventDate = "August", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "fastnet-race-route", SortOrder = 1, Name = "The Needles", Latitude = 50.66, Longitude = -1.58, EventDescription = "Exit the Solent through the narrow Needles Channel.", EventDate = "August", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "fastnet-race-route", SortOrder = 2, Name = "Land's End", Latitude = 50.07, Longitude = -5.71, EventDescription = "Round Land's End and enter the Celtic Sea.", EventDate = "August", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "fastnet-race-route", SortOrder = 3, Name = "Fastnet Rock", Latitude = 51.39, Longitude = -9.60, EventDescription = "Round the iconic lighthouse off southwest Ireland.", EventDate = "August", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "fastnet-race-route", SortOrder = 4, Name = "Cherbourg", Latitude = 49.65, Longitude = -2.07, EventDescription = "Finish at Cherbourg (modern route) after the return across the Channel.", EventDate = "August", Kind = 4 };

        // ── Route du Rhum ───────────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "route-du-rhum-transatlantic", SortOrder = 0, Name = "Saint-Malo", Latitude = 48.65, Longitude = -2.00, EventDescription = "Spectacular departure from beneath the walled city's ramparts.", EventDate = "November", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "route-du-rhum-transatlantic", SortOrder = 1, Name = "Bay of Biscay", Latitude = 45.00, Longitude = -8.00, EventDescription = "First test — crossing the notoriously rough bay.", EventDate = "November", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "route-du-rhum-transatlantic", SortOrder = 2, Name = "Canary Islands latitude", Latitude = 28.00, Longitude = -20.00, EventDescription = "Pick up the northeast trade winds.", EventDate = "November", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "route-du-rhum-transatlantic", SortOrder = 3, Name = "Pointe-a-Pitre, Guadeloupe", Latitude = 16.24, Longitude = -61.53, EventDescription = "Finish in the Caribbean after 3,542 miles.", EventDate = "November", Kind = 4 };

        // ── Gabart Solo Record ───────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "gabart-macif-solo-record-2017", SortOrder = 0, Name = "Ushant", Latitude = 48.46, Longitude = -5.09, EventDescription = "Crossed the timing line on 4 November 2017.", EventDate = "November 2017", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "gabart-macif-solo-record-2017", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "First great cape, well ahead of Coville's record pace.", EventDate = "November 2017", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "gabart-macif-solo-record-2017", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Good Hope to Leeuwin in just over 4 days — a staggering pace.", EventDate = "December 2017", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "gabart-macif-solo-record-2017", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "Rounded the Horn with the record firmly in hand.", EventDate = "December 2017", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "gabart-macif-solo-record-2017", SortOrder = 4, Name = "Ushant", Latitude = 48.46, Longitude = -5.09, EventDescription = "Crossed the finish: 42 days, 16 hours, 40 minutes — six days faster than the previous record.", EventDate = "December 2017", Kind = 4 };

        // ── Joyon Crewed Record ──────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "joyon-idec-sport-crewed-record-2017", SortOrder = 0, Name = "Ushant", Latitude = 48.46, Longitude = -5.09, EventDescription = "Crossed the timing line with a crew of five.", EventDate = "December 2016", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "joyon-idec-sport-crewed-record-2017", SortOrder = 1, Name = "Cape of Good Hope", Latitude = -34.36, Longitude = 18.47, EventDescription = "Set a new intermediate record to the Cape.", EventDate = "January 2017", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "joyon-idec-sport-crewed-record-2017", SortOrder = 2, Name = "Cape Leeuwin", Latitude = -34.37, Longitude = 115.14, EventDescription = "Good Hope to Leeuwin record: 4 days 9 hours.", EventDate = "January 2017", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "joyon-idec-sport-crewed-record-2017", SortOrder = 3, Name = "Cape Horn", Latitude = -55.98, Longitude = -67.30, EventDescription = "All three great capes rounded at record pace.", EventDate = "January 2017", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "joyon-idec-sport-crewed-record-2017", SortOrder = 4, Name = "Ushant", Latitude = 48.46, Longitude = -5.09, EventDescription = "Crossed the finish: 40 days, 23 hours, 30 minutes — proving a small crew could beat large teams.", EventDate = "January 2017", Kind = 4 };

        // ── ARC Rally (Detailed) ────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "arc-rally-detailed-route", SortOrder = 0, Name = "Las Palmas de Gran Canaria", Latitude = 28.15, Longitude = -15.42, EventDescription = "Annual departure of 200-300 cruising yachts.", EventDate = "November", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "arc-rally-detailed-route", SortOrder = 1, Name = "Mid-Atlantic trades", Latitude = 20.00, Longitude = -38.00, EventDescription = "Sailing downwind in the northeast trade wind belt.", EventDate = "November-December", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "arc-rally-detailed-route", SortOrder = 2, Name = "Rodney Bay, Saint Lucia", Latitude = 14.08, Longitude = -60.95, EventDescription = "Finish beneath the volcanic Pitons after 12-24 days at sea.", EventDate = "December", Kind = 4 };

        // ── Coconut Milk Run (Detailed) ─────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run-detailed", SortOrder = 0, Name = "Balboa (Panama)", Latitude = 8.95, Longitude = -79.57, EventDescription = "Pacific terminus of the Panama Canal — gateway to the largest ocean.", EventDate = "February-March", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run-detailed", SortOrder = 1, Name = "Galapagos Islands", Latitude = -0.74, Longitude = -90.30, EventDescription = "Restricted anchorage requiring permits; extraordinary wildlife.", EventDate = "March", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run-detailed", SortOrder = 2, Name = "Hiva Oa (Marquesas)", Latitude = -9.75, Longitude = -139.00, EventDescription = "First Pacific landfall after 3,000 miles — dramatic volcanic arrival.", EventDate = "April", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run-detailed", SortOrder = 3, Name = "Tahiti (Papeete)", Latitude = -17.54, Longitude = -149.57, EventDescription = "Commercial hub of French Polynesia — first decent repair facilities in thousands of miles.", EventDate = "May", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run-detailed", SortOrder = 4, Name = "Tonga", Latitude = -21.21, Longitude = -175.20, EventDescription = "Remote Polynesian kingdom; spectacular anchorages among the Vava'u islands.", EventDate = "July", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run-detailed", SortOrder = 5, Name = "Suva, Fiji", Latitude = -18.14, Longitude = 178.44, EventDescription = "Pacific crossroads — boats converge before the cyclone-season passage south.", EventDate = "September", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "coconut-milk-run-detailed", SortOrder = 6, Name = "Opua, New Zealand", Latitude = -35.31, Longitude = 174.12, EventDescription = "Official port of entry in the Bay of Islands — the cyclone-season refuge.", EventDate = "November", Kind = 4 };

        // ── Pardeys' Seraffyn ───────────────────────────────────
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 0, Name = "Newport Beach, California", Latitude = 33.63, Longitude = -117.93, EventDescription = "Departed in the 24-foot engineless cutter they built in their backyard.", EventDate = "1969", Kind = 0 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 1, Name = "Panama Canal", Latitude = 8.95, Longitude = -79.57, EventDescription = "Transited the canal under tow (no engine aboard).", EventDate = "1970", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 2, Name = "Caribbean", Latitude = 18.00, Longitude = -65.00, EventDescription = "Cruised the islands, learning the rhythms of trade-wind sailing.", EventDate = "1970-1971", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 3, Name = "English Channel", Latitude = 50.38, Longitude = -4.14, EventDescription = "Crossed the Atlantic to England, then cruised the Channel coast.", EventDate = "1972", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 4, Name = "Mediterranean", Latitude = 42.00, Longitude = 12.00, EventDescription = "Years spent cruising the Med and Baltic.", EventDate = "1973-1975", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 5, Name = "Suez Canal", Latitude = 31.30, Longitude = 32.30, EventDescription = "Transited to the Red Sea, heading east toward the Indian Ocean.", EventDate = "1975", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 6, Name = "Sri Lanka", Latitude = 7.00, Longitude = 80.00, EventDescription = "Indian Ocean crossing to Southeast Asia.", EventDate = "1976", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 7, Name = "Singapore", Latitude = 1.35, Longitude = 103.82, EventDescription = "Cruised Southeast Asian waters.", EventDate = "1977", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 8, Name = "Japan", Latitude = 35.00, Longitude = 135.00, EventDescription = "Explored the Japanese coast by sail.", EventDate = "1978", Kind = 1 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 9, Name = "North Pacific crossing", Latitude = 40.00, Longitude = -160.00, EventDescription = "Great circle route across the North Pacific back to California.", EventDate = "1979", Kind = 3 };
        yield return new VoyageWaypointSeedStub { VoyageSlug = "pardey-seraffyn-circumnavigation-1969", SortOrder = 10, Name = "Newport Beach, California", Latitude = 33.63, Longitude = -117.93, EventDescription = "Completed the circumnavigation in 1980 after 11 years and 47,000 miles — all without an engine.", EventDate = "1980", Kind = 4 };
    }
}
