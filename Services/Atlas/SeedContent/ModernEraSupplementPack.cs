using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Supplement to Modern Era coverage (1850-2026): additional voyages
/// and ports covering ocean racing, record attempts, solo
/// circumnavigations, and modern sailing milestones.
///
/// This pack contributes ONLY <see cref="HistoricalPort"/> and
/// <see cref="FamousVoyage"/> entities. It complements
/// <see cref="ModernEraHistoryPack"/> with deeper coverage of clipper
/// racing, ocean racing disasters, youth solo circumnavigations,
/// scientific expeditions, and the evolution of professional sailing.
///
/// Coordinates are historically accurate. GeoJSON tracks use
/// [longitude, latitude] ordering per RFC 7946.
/// </summary>
public class ModernEraSupplementPack : IAtlasContentPack
{
    public string PackId => "98a-modern-supplement";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 11 ports of the modern era (1850-2026)

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── 1. Brest ────────────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "brest-naval-racing-port",
            Name = "Brest",
            Latitude = 48.39,
            Longitude = -4.49,
            EraStartYear = 1631,
            EraEndYear = 2026,
            Summary = "France's premier Atlantic naval base since Richelieu founded the arsenal in 1631, Brest has served as a departure point for ocean racing and record attempts throughout the modern era. The Rade de Brest — one of the world's great natural harbours — sheltered French fleets during the Napoleonic Wars and Allied convoys in both World Wars. In the sailing world, Brest is best known as the host of the Fetes Maritimes Internationales, held every four years since 1992, which brings together over a thousand traditional sailing vessels. The port's Pôle Course au Large now houses several IMOCA 60 and Ultim trimaran campaigns, making it a rival to Lorient as France's ocean racing capital.",
            CreatedDate = now,
        };

        // ── 2. Pointe-à-Pitre — Route du Rhum finish context ───────

        yield return new HistoricalPort
        {
            Slug = "pointe-a-pitre-caribbean-gateway",
            Name = "Pointe-à-Pitre (Greater Caribbean Context)",
            Latitude = 16.24,
            Longitude = -61.54,
            EraStartYear = 1850,
            EraEndYear = 1978,
            Summary = "Before becoming the Route du Rhum finish in 1978, Pointe-à-Pitre was the commercial heart of France's Caribbean sugar empire. The city's deep harbour at the junction of Grande-Terre and Basse-Terre processed vast quantities of sugar cane, rum, and molasses through the 19th century. Trade schooners and barques connected Guadeloupe to Martinique, Saint-Martin, and the wider Caribbean in a web of inter-island commerce. The great fire of 1871 destroyed much of the colonial waterfront, but the rebuilt quays continued to handle sailing cargo well into the 20th century, establishing the maritime infrastructure that later made the port ideal for transatlantic race finishes.",
            CreatedDate = now,
        };

        // ── 3. Saint-Malo — corsair and racing history ──────────────

        yield return new HistoricalPort
        {
            Slug = "saint-malo-corsair-city",
            Name = "Saint-Malo (Corsair Heritage)",
            Latitude = 48.65,
            Longitude = -2.00,
            EraStartYear = 1590,
            EraEndYear = 1978,
            Summary = "Long before the Route du Rhum transformed its waterfront, Saint-Malo was France's most famous corsair port. Robert Surcouf, who terrorised British East India Company shipping in the Indian Ocean from 1795 to 1809, was born within the granite ramparts. Jacques Cartier departed these walls in 1534 to explore the St Lawrence River. The city's fierce independence — it briefly declared itself an independent republic in 1590 — shaped a culture of seamanship and daring that made it a natural home for solo ocean racing. Saint-Malo's massive tidal range of up to 14 metres, among the highest in Europe, has tested the skill of navigators for centuries.",
            CreatedDate = now,
        };

        // ── 4. Itajaí, Brazil ───────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "itajai-ocean-race-stopover",
            Name = "Itajaí",
            Latitude = -26.91,
            Longitude = -48.67,
            EraStartYear = 2005,
            EraEndYear = 2026,
            Summary = "The Brazilian port city at the mouth of the Rio Itajaí-Açu in Santa Catarina state has been a regular stopover for the Volvo Ocean Race and its successor The Ocean Race since 2005. Itajaí's modern marina facilities and enthusiastic local support have made it one of the most popular stopovers on the round-the-world circuit — the race village routinely draws over 500,000 visitors during the fleet's two-week stay. The port's position on Brazil's southern coast provides a strategic mid-Atlantic waypoint for legs between Cape Town and the Southern Ocean, and the warm Brazilian welcome has become legendary among professional ocean racing crews.",
            CreatedDate = now,
        };

        // ── 5. Barcelona ────────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "barcelona-americas-cup-2024",
            Name = "Barcelona",
            Latitude = 41.38,
            Longitude = 2.17,
            EraStartYear = 1850,
            EraEndYear = 2026,
            Summary = "Barcelona's maritime heritage stretches back to the medieval Catalan trading empire that dominated the western Mediterranean, but the city entered the modern sailing spotlight as host of the 37th America's Cup in 2024. The AC75 foiling monohulls raced on courses laid in the waters off the Barceloneta beachfront, bringing the oldest trophy in international sport to the Mediterranean for the first time since 1851. The Port Olimpic, built for the 1992 Summer Games, provided world-class shore facilities. Emirates Team New Zealand defended the Cup against INEOS Britannia in a series that showcased Barcelona's reliable sea breezes and the spectacular backdrop of the Sagrada Familia skyline.",
            CreatedDate = now,
        };

        // ── 6. San Francisco Bay ────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "san-francisco-bay-sailing",
            Name = "San Francisco Bay",
            Latitude = 37.81,
            Longitude = -122.42,
            EraStartYear = 1849,
            EraEndYear = 2026,
            Summary = "San Francisco Bay has been one of America's great sailing waters since the Gold Rush of 1849, when hundreds of clipper ships raced around Cape Horn to deliver prospectors and supplies. The bay's powerful afternoon westerlies, funnelling through the Golden Gate, create some of the most challenging and exhilarating sailing conditions in the world. In 2013, the 34th America's Cup transformed the sport when Oracle Team USA mounted the greatest comeback in Cup history, rallying from 1-8 down to defeat Emirates Team New Zealand 9-8 in AC72 foiling catamarans that reached speeds of 47 knots. The dramatic racing, visible from the city's waterfront, was watched by millions and ushered in the era of foiling in top-level yacht racing.",
            CreatedDate = now,
        };

        // ── 7. Fremantle — 1987 America's Cup ───────────────────────

        yield return new HistoricalPort
        {
            Slug = "fremantle-americas-cup-1987",
            Name = "Fremantle (1987 America's Cup)",
            Latitude = -32.06,
            Longitude = 115.74,
            EraStartYear = 1986,
            EraEndYear = 1988,
            Summary = "Fremantle hosted the 1987 America's Cup after Australia II's historic victory in Newport in 1983 ended the longest winning streak in sport — 132 years of American dominance. The Cup's arrival in Fremantle triggered a massive redevelopment of the port's waterfront and marina facilities, transforming a working-class harbour town into a world-class sailing venue. Dennis Conner, who had lost the Cup in 1983, returned aboard Stars & Stripes 87 and defeated the Australian defender Kookaburra III 4-0 in the final to take the trophy back to the San Diego Yacht Club. The event drew 1.5 million visitors and permanently established Fremantle as a centre of Australian sailing.",
            CreatedDate = now,
        };

        // ── 8. Gothenburg ───────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "gothenburg-ocean-race-finish",
            Name = "Gothenburg",
            Latitude = 57.71,
            Longitude = 11.97,
            EraStartYear = 2001,
            EraEndYear = 2026,
            Summary = "Sweden's second city and the home of the Volvo Group has served as the final finish port of the Volvo Ocean Race (now The Ocean Race) since the 2001-2002 edition. The fleet's arrival in Gothenburg's inner harbour, surrounded by the city's neoclassical waterfront architecture, provides one of the most dramatic finishes in professional sailing. As the corporate home of the race's title sponsor, Gothenburg invested heavily in waterfront race village facilities that draw hundreds of thousands of visitors. The final in-port race through the narrow archipelago channels tests crews' boat-handling after nine months and 40,000 miles of ocean racing.",
            CreatedDate = now,
        };

        // ── 9. Cape Town (modern racing) ────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "cape-town-modern-racing-stopover",
            Name = "Cape Town (Modern Racing Era)",
            Latitude = -33.92,
            Longitude = 18.42,
            EraStartYear = 1973,
            EraEndYear = 2026,
            Summary = "In the modern era, Cape Town has reinvented itself as a critical stopover for round-the-world ocean races. Every edition of the Whitbread, Volvo Ocean Race, and The Ocean Race has stopped beneath Table Mountain, where crews repair Southern Ocean damage and prepare for the next brutal leg to Australia. The V&A Waterfront marina hosts the race village, and the city's boatbuilding and repair facilities have grown to support the demands of professional racing. Cape Town is also a regular waypoint for the Clipper Round the World Race and a departure point for Southern Ocean record attempts. The dramatic backdrop of Table Mountain rising behind the harbour makes it one of the most photographed race stopovers in the world.",
            CreatedDate = now,
        };

        // ── 10. Bermuda (America's Cup 2017) ────────────────────────

        yield return new HistoricalPort
        {
            Slug = "bermuda-americas-cup-2017",
            Name = "Bermuda (America's Cup 2017)",
            Latitude = 32.28,
            Longitude = -64.84,
            EraStartYear = 2015,
            EraEndYear = 2017,
            Summary = "Bermuda's Great Sound hosted the 35th America's Cup in June 2017, the first time the event was held on the island since the Newport-Bermuda tradition began in 1906. Emirates Team New Zealand, sailing the revolutionary AC50 foiling catamaran, dominated the regatta with a 7-1 victory over Oracle Team USA, ending the American team's two-Cup reign. The compact race course in the Great Sound — visible from multiple shore vantage points — proved ideal for spectators and television coverage alike. Bermuda's consistent thermal breezes and warm waters provided near-perfect racing conditions, and the event left a lasting legacy of improved marine infrastructure on the island.",
            CreatedDate = now,
        };

        // ── 11. La Trinité-sur-Mer ──────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "la-trinite-sur-mer-solo-capital",
            Name = "La Trinité-sur-Mer",
            Latitude = 47.59,
            Longitude = -3.03,
            EraStartYear = 1960,
            EraEndYear = 2026,
            Summary = "The tiny Breton port on the Rivière de Crac'h in southern Morbihan is widely regarded as the capital of French solo sailing. Virtually every major French offshore sailor — from Tabarly and Kersauson to Le Cam and Dalin — has trained, based boats, or lived in La Trinité. The port's sheltered position inside the Quiberon Bay, combined with easy access to the open Atlantic past Belle-Île, makes it an ideal training ground for singlehanded ocean racing. The annual SailGP and Solitaire du Figaro stages frequently use the bay as a race course. With a population of barely 1,700, La Trinité has more ocean racing pedigree per capita than any port on earth.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 14 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Cutty Sark vs Thermopylae Tea Race (1872) ────────────
        yield return new FamousVoyage
        {
            Slug = "cutty-sark-thermopylae-tea-race-1872",
            Title = "Cutty Sark vs Thermopylae: The Great Tea Race of 1872",
            StartYear = 1872,
            EndYear = 1872,
            PersonName = "Captain Moodie (Cutty Sark) / Captain Kemball (Thermopylae)",
            VesselName = "Cutty Sark / Thermopylae",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[121.47,31.23],[118.00,25.00],[114.00,20.00],[110.00,15.00],[106.00,10.00],[104.00,2.00],[98.00,-2.00],[80.00,5.00],[68.00,10.00],[55.00,12.00],[43.50,12.70],[38.50,15.00],[35.50,20.00],[32.50,30.00],[30.00,35.00],[15.00,36.00],[5.00,37.00],[-5.00,38.00],[-9.50,39.00],[-9.14,42.00],[-5.00,48.00],[-1.00,50.00],[0.00,51.50]]}",
            Summary = "The legendary 1872 race between the two fastest tea clippers ever built, from Shanghai to London with the season's first tea cargo. Cutty Sark, launched in 1869 at Dumbarton, and Thermopylae, launched in 1868 at Aberdeen, left Shanghai within hours of each other on 18 June 1872. The ships traded leads through the South China Sea and Indian Ocean, but Cutty Sark lost her rudder in a storm in the Indian Ocean and Captain Moodie fashioned a jury rig from spare spars. Despite this setback, Cutty Sark arrived in London only a week behind Thermopylae. The race cemented both ships' legends and marked the twilight of the clipper era, as steamships were already making tea clippers obsolete.",
            CreatedDate = now,
        };

        // ── 2. Fastnet Race Disaster (1979) ─────────────────────────
        yield return new FamousVoyage
        {
            Slug = "fastnet-race-disaster-1979",
            Title = "The 1979 Fastnet Race Disaster",
            StartYear = 1979,
            EndYear = 1979,
            PersonName = "303 crews / Ted Turner (Tenacious, overall winner)",
            VesselName = "303 yachts — largest Fastnet fleet to date",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.30,50.76],[-1.58,50.68],[-2.44,50.55],[-3.00,50.30],[-3.63,50.22],[-4.50,50.10],[-5.20,49.96],[-5.71,50.07],[-6.30,50.30],[-7.00,50.60],[-8.00,51.00],[-9.60,51.39],[-8.50,51.00],[-7.50,50.80],[-6.35,49.87],[-5.50,49.50],[-4.80,50.10],[-3.50,49.80],[-2.07,49.65]]}",
            Summary = "The deadliest disaster in the history of ocean racing. On 13-14 August 1979, a rapidly deepening low-pressure system crossed the Western Approaches, generating Force 10-11 winds and steep, confused seas of 40-50 feet in the Celtic Sea south of Ireland. Of the 303 yachts that started from Cowes, only 85 finished. Fifteen sailors died, five yachts sank, and 136 crews abandoned their boats — many of which were later found still afloat. The tragedy prompted a fundamental rethinking of ocean racing safety: mandatory safety equipment, improved life raft standards, better weather forecasting, and stability requirements for offshore racing yachts all emerged from the subsequent inquiry. Ted Turner's Tenacious won overall, having passed through the worst of the storm before it fully developed.",
            CreatedDate = now,
        };

        // ── 3. First Whitbread Round the World Race (1973-1974) ─────
        yield return new FamousVoyage
        {
            Slug = "first-whitbread-rtw-1973",
            Title = "The First Whitbread Round the World Race",
            StartYear = 1973,
            EndYear = 1974,
            PersonName = "17 crews — Ramon Carlin (Sayula II, overall winner)",
            VesselName = "Various (Swan 65, Sparkman & Stephens designs)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.09,50.80],[-10.00,42.00],[-15.00,32.00],[-18.00,20.00],[-15.00,5.00],[-5.00,-15.00],[5.00,-28.00],[18.42,-33.92],[40.00,-38.00],[65.00,-42.00],[90.00,-42.00],[115.14,-34.37],[135.00,-37.00],[151.21,-33.86],[165.00,-42.00],[180.00,-48.00],[-170.00,-50.00],[-120.00,-53.00],[-75.00,-55.98],[-55.00,-35.00],[-43.17,-22.91],[-35.00,-5.00],[-25.00,15.00],[-15.00,35.00],[-5.00,45.00],[-1.09,50.80]]}",
            Summary = "The inaugural Whitbread Round the World Race, the event that created the modern concept of fully crewed, multi-leg, around-the-world ocean racing. Seventeen boats started from Portsmouth on 8 September 1973 on a 27,500-mile course with stopovers in Cape Town, Sydney, and Rio de Janeiro. The field ranged from military-backed entries like the Royal Navy's Adventure to Mexican businessman Ramon Carlin's privately entered Swan 65 Sayula II, crewed largely by his family and amateur friends. Against all expectations, Carlin won on corrected time, while British soldier Chay Blyth's Great Britain II took line honours. Three crew members died during the race — two washed overboard and one from injuries sustained in a knockdown — underscoring the extreme dangers of Southern Ocean racing that would define the event for decades.",
            CreatedDate = now,
        };

        // ── 4. Golden Globe Race 2018 ───────────────────────────────
        yield return new FamousVoyage
        {
            Slug = "golden-globe-race-2018",
            Title = "The 2018 Golden Globe Race: 50th Anniversary Recreation",
            StartYear = 2018,
            EndYear = 2019,
            PersonName = "Jean-Luc Van Den Heede (winner) / 18 starters",
            VesselName = "Rustler 36 (Matmut, Van Den Heede's yacht)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.07,50.15],[-10.00,42.00],[-15.00,32.00],[-20.00,18.00],[-18.00,5.00],[-10.00,-15.00],[5.00,-30.00],[18.42,-33.92],[40.00,-38.00],[60.00,-42.00],[85.00,-45.00],[115.14,-34.37],[140.00,-42.00],[165.00,-46.00],[-175.00,-50.00],[-140.00,-52.00],[-100.00,-55.00],[-67.27,-55.97],[-55.00,-40.00],[-35.00,-20.00],[-20.00,0.00],[-12.00,25.00],[-5.07,50.15]]}",
            Summary = "Fifty years after Knox-Johnston's pioneering solo non-stop circumnavigation, the 2018 Golden Globe Race recreated the original challenge with strict retro rules: no GPS, no satellite communications, no modern materials, and only boats of similar design to those available in 1968. Eighteen skippers departed Les Sables-d'Olonne on 1 July 2018. The race was marked by drama — Indian skipper Abhilash Tomy was dismasted and seriously injured in the Southern Ocean, requiring a multinational rescue. Frenchman Jean-Luc Van Den Heede, at 73 years old, won the race aboard his Rustler 36 Matmut, arriving back in Les Sables-d'Olonne on 29 January 2019 after 212 days at sea — nearly 100 days faster than Knox-Johnston's original time. Only five of the eighteen starters completed the course.",
            CreatedDate = now,
        };

        // ── 5. Jessica Watson Solo Circumnavigation (2009-2010) ─────
        yield return new FamousVoyage
        {
            Slug = "jessica-watson-solo-circumnavigation-2009",
            Title = "Jessica Watson: Youngest Solo Circumnavigator (Non-Stop, Unassisted)",
            StartYear = 2009,
            EndYear = 2010,
            PersonName = "Jessica Watson",
            VesselName = "Ella's Pink Lady (S&S 34)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[151.21,-33.86],[160.00,-36.00],[175.00,-40.00],[-175.00,-42.00],[-150.00,-40.00],[-120.00,-38.00],[-90.00,-40.00],[-75.00,-50.00],[-67.27,-55.97],[-55.00,-42.00],[-30.00,-30.00],[0.00,-35.00],[18.42,-33.92],[40.00,-38.00],[65.00,-42.00],[90.00,-43.00],[115.14,-34.37],[135.00,-37.00],[151.21,-33.86]]}",
            Summary = "Australian teenager Jessica Watson departed Sydney on 18 October 2009, aged 16, aboard her 34-foot Sparkman & Stephens sloop Ella's Pink Lady, painted bright pink. Over the next 210 days she sailed 23,000 nautical miles non-stop and unassisted, rounding Cape Horn and the Cape of Good Hope through the Southern Ocean. She was knocked down multiple times, endured weeks of heavy weather in the Roaring Forties, and managed all sail changes, navigation, and repairs alone. Watson returned to Sydney Harbour on 15 May 2010 to a hero's welcome, with then-Prime Minister Kevin Rudd declaring her 'Australia's newest hero.' While some disputed whether her route met the technical distance threshold for circumnavigation, her achievement was recognised by the Office of the Prime Minister and she was named Young Australian of the Year.",
            CreatedDate = now,
        };

        // ── 6. Laura Dekker Solo Circumnavigation (2010-2012) ───────
        yield return new FamousVoyage
        {
            Slug = "laura-dekker-solo-circumnavigation-2010",
            Title = "Laura Dekker: Youngest Solo Circumnavigator",
            StartYear = 2010,
            EndYear = 2012,
            PersonName = "Laura Dekker",
            VesselName = "Guppy (Jeanneau Gin Fizz ketch, 40 ft)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[3.89,51.74],[-9.00,38.00],[-17.00,28.00],[-25.00,16.00],[-45.00,12.00],[-61.53,16.24],[-70.00,12.00],[-79.57,8.95],[-82.00,5.00],[-90.30,-0.74],[-130.00,-10.00],[-149.57,-17.54],[-175.00,-18.00],[175.00,-17.00],[155.00,-8.00],[130.00,-5.00],[115.00,-8.00],[105.00,-6.00],[80.00,5.00],[55.00,0.00],[43.00,12.50],[38.00,20.00],[32.50,30.00],[15.00,36.00],[-9.00,38.00],[-63.05,18.07]]}",
            Summary = "Dutch-New Zealand teenager Laura Dekker departed Den Osse, Netherlands, on 4 August 2010 aboard her 40-foot Jeanneau Gin Fizz ketch Guppy, beginning a solo circumnavigation that had been delayed for over a year by Dutch child protection authorities who attempted to block the voyage through the courts. Dekker, who had been born on a boat in New Zealand and sailed from age six, made stops in Portugal, the Canaries, the Caribbean, Panama, the Galapagos, French Polynesia, Australia, South Africa, and Saint Martin. She completed her circumnavigation in Sint Maarten on 21 January 2012, aged 16 years and 123 days, becoming the youngest person to sail solo around the world. Dekker chose to sail a tropical route rather than a Southern Ocean course, crossing the equator twice and transiting the Panama Canal. After the voyage she settled in New Zealand, renouncing her Dutch citizenship.",
            CreatedDate = now,
        };

        // ── 7. Francis Joyon Jules Verne Trophy (2017) ──────────────
        yield return new FamousVoyage
        {
            Slug = "joyon-jules-verne-trophy-2017",
            Title = "Francis Joyon's Jules Verne Trophy Record (2017)",
            StartYear = 2017,
            EndYear = 2017,
            PersonName = "Francis Joyon and crew of five",
            VesselName = "IDEC Sport (97-ft trimaran)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.09,48.46],[-10.00,40.00],[-15.00,30.00],[-20.00,15.00],[-15.00,0.00],[-5.00,-18.00],[5.00,-30.00],[18.42,-33.92],[40.00,-40.00],[55.00,-43.00],[75.00,-46.00],[95.00,-45.00],[115.14,-34.37],[130.00,-40.00],[150.00,-45.00],[170.00,-49.00],[-170.00,-52.00],[-140.00,-54.00],[-100.00,-55.00],[-67.27,-55.97],[-50.00,-38.00],[-30.00,-18.00],[-18.00,0.00],[-12.00,20.00],[-8.00,38.00],[-5.09,48.46]]}",
            Summary = "On 26 January 2017, Francis Joyon and a crew of just five aboard the 97-foot trimaran IDEC Sport crossed the Ushant-Lizard line to set a new Jules Verne Trophy record of 40 days, 23 hours, 30 minutes, and 30 seconds. The crew sailed 26,412 nautical miles at an average speed of 26.85 knots, with peak surfing speeds exceeding 44 knots in the Southern Ocean. Joyon — who had previously held the solo round-the-world record — broke six intermediate passage records en route, including Cape of Good Hope to Cape Leeuwin in 4 days 9 hours. The achievement was remarkable for the minimal crew size; previous Jules Verne holders like Fossett and Cammas had used crews of 13-14. Joyon proved that a small, experienced team could outperform the heavily resourced professional campaigns that had dominated the trophy.",
            CreatedDate = now,
        };

        // ── 8. Thomas Coville Solo Circumnavigation Record (2016) ───
        yield return new FamousVoyage
        {
            Slug = "coville-solo-record-2016",
            Title = "Thomas Coville's Solo Circumnavigation Record (2016)",
            StartYear = 2016,
            EndYear = 2017,
            PersonName = "Thomas Coville",
            VesselName = "Sodebo Ultim' (103-ft trimaran)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.09,48.46],[-12.00,38.00],[-18.00,25.00],[-22.00,10.00],[-15.00,-5.00],[0.00,-25.00],[18.42,-33.92],[45.00,-40.00],[70.00,-44.00],[95.00,-46.00],[115.14,-34.37],[140.00,-43.00],[165.00,-48.00],[-175.00,-50.00],[-140.00,-53.00],[-100.00,-55.00],[-67.27,-55.97],[-50.00,-36.00],[-28.00,-12.00],[-18.00,8.00],[-10.00,30.00],[-5.09,48.46]]}",
            Summary = "After four failed attempts over 13 years, French sailor Thomas Coville finally shattered the solo round-the-world record on 25 December 2016, crossing the Ushant-Lizard line aboard the 103-foot trimaran Sodebo Ultim' in 49 days, 3 hours, 7 minutes, and 38 seconds — beating Francis Joyon's 2008 record by more than eight days. Coville departed on 6 November 2016 and sailed 28,744 miles at an average speed of 24.4 knots, navigating through the Southern Ocean winter with no support. His Christmas Day finish was an emotional culmination of years of perseverance. The record lasted only 11 months before François Gabart lowered it to 42 days aboard MACIF, but Coville's achievement proved that solo sailing on giant trimarans was viable at extreme speeds.",
            CreatedDate = now,
        };

        // ── 9. Volvo Ocean Race / The Ocean Race Route ──────────────
        yield return new FamousVoyage
        {
            Slug = "volvo-ocean-race-typical-route",
            Title = "The Ocean Race: Around the World in Legs",
            StartYear = 2001,
            EndYear = 2023,
            PersonName = "Various professional crews",
            VesselName = "VO65 / IMOCA 60 / VO70 class yachts",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[2.17,41.38],[-9.50,38.70],[-15.42,28.15],[-25.00,15.00],[-48.67,-26.91],[-18.00,-33.00],[18.42,-33.92],[55.00,-20.00],[80.00,-10.00],[100.00,1.00],[115.00,-8.00],[140.00,-20.00],[174.76,-36.85],[180.00,-48.00],[-170.00,-50.00],[-120.00,-53.00],[-75.00,-55.98],[-48.67,-26.91],[-50.00,-10.00],[-40.00,5.00],[-30.00,15.00],[-15.00,32.00],[-5.00,43.00],[0.00,48.00],[5.00,52.00],[11.97,57.71]]}",
            Summary = "The Ocean Race (formerly the Whitbread Round the World Race, then the Volvo Ocean Race) is the premier fully crewed around-the-world sailing race, contested every three to four years since 1973. The modern format sends teams on a nine-month odyssey of 45,000+ nautical miles through some of the most hostile waters on earth, with stopovers on every continent. Legs through the Southern Ocean, where boats surf 60-foot waves at 30+ knots, represent the ultimate test of crew and machinery. The 2022-23 edition, rebranded as The Ocean Race, departed Alicante and visited Cape Town, Itajaí, Newport, Aarhus, The Hague, and Genoa before the grand finale in Genoa. The race has produced legends of offshore sailing: Conner, Cayard, Torben Grael, and Charles Caudrelier have all etched their names in the record books.",
            CreatedDate = now,
        };

        // ── 10. Route du Rhum Transatlantic (1978+) ─────────────────
        yield return new FamousVoyage
        {
            Slug = "route-du-rhum-history-1978",
            Title = "Route du Rhum: The Birth of Solo Transatlantic Racing",
            StartYear = 1978,
            EndYear = 1978,
            PersonName = "Mike Birch (winner by 98 seconds)",
            VesselName = "Olympus Photo (trimaran) / Kriter V (monohull)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-2.00,48.65],[-5.09,48.46],[-8.00,46.00],[-12.00,43.00],[-15.00,38.00],[-20.00,32.00],[-25.00,28.00],[-30.00,24.00],[-38.00,20.00],[-48.00,18.00],[-55.00,16.50],[-58.00,16.30],[-61.53,16.24]]}",
            Summary = "The first Route du Rhum in November 1978 produced one of the most dramatic finishes in sailing history. Canadian Mike Birch, sailing the small yellow trimaran Olympus Photo, crossed the finish line in Pointe-à-Pitre just 98 seconds ahead of Michel Malinovsky's massive monohull Kriter V after 3,542 miles and 23 days of racing. The race was the brainchild of Michel Etevenon, who sought to create a French rival to the British OSTAR transatlantic race. Thirty-eight solo sailors started from Saint-Malo in conditions that quickly turned brutal — a severe storm in the Bay of Biscay damaged or eliminated nearly a third of the fleet. The race proved that multihulls could beat monohulls across an ocean, launching the French multihull revolution that continues to dominate the sport. The Route du Rhum has been sailed every four years since, growing into France's most celebrated solo ocean race.",
            CreatedDate = now,
        };

        // ── 11. Mini Transat (1977+) ────────────────────────────────
        yield return new FamousVoyage
        {
            Slug = "mini-transat-race-1977",
            Title = "The Mini Transat: Small Boats, Giant Ocean",
            StartYear = 1977,
            EndYear = 2023,
            PersonName = "Various — breeding ground for future champions",
            VesselName = "Mini 6.50 class (6.50 metres / 21 feet)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-2.00,48.65],[-5.00,47.00],[-8.00,44.00],[-10.00,40.00],[-14.00,36.00],[-17.00,28.00],[-17.00,22.00],[-18.00,15.20],[-28.00,15.00],[-38.00,14.50],[-48.00,14.00],[-55.00,14.50],[-59.63,14.60]]}",
            Summary = "The Mini Transat is solo ocean racing in its most elemental form: one sailor, a 6.50-metre (21-foot) boat, and 4,000 miles of open Atlantic. Created by Briton Bob Salmon in 1977 to prove that small boats could safely cross oceans, the race runs from France to the Caribbean via a stop in the Canary Islands or Lanzarote. The tiny boats, which have no autopilots and only rudimentary electronics, force skippers to hand-steer for days and make do with minimal food and sleep. Yet the Mini Transat has become the most important proving ground in ocean racing — an astonishing number of Vendee Globe skippers, including Gabart, Beyou, Le Cleac'h, and Thomson, cut their teeth in the Mini class. The race also drives innovation: the Proto (prototype) division has pioneered foiling, canting keels, and asymmetric hull designs that later migrated up to IMOCA 60s.",
            CreatedDate = now,
        };

        // ── 12. America's Cup 2013 San Francisco ────────────────────
        yield return new FamousVoyage
        {
            Slug = "americas-cup-2013-san-francisco",
            Title = "The 34th America's Cup: Oracle's Impossible Comeback",
            StartYear = 2013,
            EndYear = 2013,
            PersonName = "Jimmy Spithill (Oracle Team USA) vs Dean Barker (ETNZ)",
            VesselName = "AC72 foiling catamarans",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-122.48,37.83],[-122.46,37.82],[-122.44,37.81],[-122.42,37.80],[-122.40,37.82],[-122.42,37.83],[-122.44,37.84],[-122.46,37.83],[-122.48,37.82],[-122.46,37.80],[-122.44,37.79],[-122.42,37.81],[-122.44,37.83],[-122.46,37.84]]}",
            Summary = "The 34th America's Cup in San Francisco Bay in September 2013 produced the greatest comeback in the 162-year history of the event and transformed sailing forever. Emirates Team New Zealand, led by Dean Barker, raced to an 8-1 lead over Oracle Team USA in a first-to-nine series, needing just one more win to claim the Cup. What followed was unprecedented: Oracle Team USA, with Australian Jimmy Spithill at the helm, reeled off eight consecutive victories to win 9-8, completing the most improbable comeback in sporting history. The AC72 foiling catamarans — 72 feet long, capable of speeds exceeding 47 knots — lifted completely out of the water on hydrofoils, revolutionising yacht design and proving that sailboats could fly. British Olympic champion Sir Ben Ainslie joined Oracle's afterguard mid-series as tactician, contributing to the turnaround. The racing, held on San Francisco Bay in full view of the city's waterfront, drew massive television audiences and changed the trajectory of the America's Cup permanently toward foiling boats.",
            CreatedDate = now,
        };

        // ── 13. Spindrift 2 Women's Circumnavigation Record (2024) ──
        yield return new FamousVoyage
        {
            Slug = "bertarelli-spindrift-circumnavigation-2024",
            Title = "Dona Bertarelli's Women's Circumnavigation Record Attempt",
            StartYear = 2024,
            EndYear = 2024,
            PersonName = "Dona Bertarelli and mixed crew",
            VesselName = "Sails of Change (ex-Spindrift 2, 131-ft maxi-trimaran)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-5.09,48.46],[-10.00,40.00],[-18.00,25.00],[-20.00,10.00],[-12.00,-5.00],[0.00,-25.00],[18.42,-33.92],[40.00,-40.00],[60.00,-44.00],[85.00,-47.00],[110.00,-44.00],[115.14,-34.37],[140.00,-42.00],[165.00,-47.00],[-170.00,-50.00],[-135.00,-53.00],[-100.00,-55.00],[-67.27,-55.97],[-50.00,-38.00],[-30.00,-18.00],[-18.00,0.00],[-10.00,25.00],[-5.09,48.46]]}",
            Summary = "Swiss-Italian sailor Dona Bertarelli has been at the forefront of efforts to establish a women's circumnavigation record, campaigning the 131-foot maxi-trimaran Sails of Change (formerly Spindrift 2, the largest racing trimaran ever built) on multiple Jules Verne Trophy attempts. In 2024, Bertarelli led a mixed crew seeking to lower the women's crewed around-the-world record, which had stood since 2015 when a crew aboard the same vessel set a time of approximately 47 days. The campaign represented a broader push to increase women's participation in offshore sailing — Bertarelli, who holds the women's Transat record and multiple offshore titles, has been instrumental in promoting mixed-crew requirements that were adopted by The Ocean Race and SailGP. The Sails of Change trimaran, originally launched in 2015 as Banque Populaire V before becoming Spindrift 2, has accumulated more Southern Ocean miles than almost any multihull in history.",
            CreatedDate = now,
        };

        // ── 14. HMS Challenger Scientific Expedition (1872-1876) ─────
        yield return new FamousVoyage
        {
            Slug = "hms-challenger-expedition-1872",
            Title = "HMS Challenger: The Birth of Oceanography",
            StartYear = 1872,
            EndYear = 1876,
            PersonName = "Captain George Nares / Sir Charles Wyville Thomson",
            VesselName = "HMS Challenger (steam corvette with auxiliary sail)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.09,50.80],[-10.00,43.00],[-17.00,28.00],[-28.70,27.92],[-17.00,15.00],[-24.00,5.00],[-30.00,-5.00],[-43.17,-22.91],[-14.37,-7.93],[18.42,-33.92],[28.00,-33.00],[55.00,-38.00],[70.00,-48.00],[77.50,-53.00],[115.14,-34.37],[130.00,-20.00],[151.21,-33.86],[174.76,-36.85],[-175.00,-18.00],[-149.57,-17.54],[-74.00,-33.00],[-67.27,-55.97],[-57.85,-51.70],[-38.51,-12.97],[-30.00,5.00],[-28.70,27.92],[-5.00,36.00],[-1.09,50.80]]}",
            Summary = "The voyage that created the science of oceanography. HMS Challenger, a 200-foot steam corvette converted for scientific research under the direction of Professor Charles Wyville Thomson, departed Portsmouth on 21 December 1872 on a 68,890-nautical-mile expedition that would circumnavigate the globe. Over three and a half years, the ship's scientific team made 362 observation stations, sounding the ocean depths, measuring temperatures and currents, collecting biological specimens, and dredging the sea floor. The expedition discovered 4,717 new species of marine life, mapped the Mid-Atlantic Ridge, and sounded the Mariana Trench — finding the deepest point in the ocean, later named the Challenger Deep (36,000 feet). The fifty volumes of reports published over the following twenty years established the fundamental framework of marine science. Captain Nares left the expedition partway through to lead an Arctic expedition, and Captain Frank Thomson completed the voyage, returning to Spithead on 24 May 1876.",
            CreatedDate = now,
        };
    }
}
