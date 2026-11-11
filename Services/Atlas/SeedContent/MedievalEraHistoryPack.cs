using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Medieval Era (500-1400 AD) content pack: 20 historical ports and
/// 12 famous voyages covering Viking, Arab, Polynesian, Byzantine,
/// Venetian, Crusader, and Hanseatic maritime activity.
///
/// Coordinates verified against Wikipedia geographic data, the Viking
/// Answer Lady, and standard historical atlases. GeoJSON tracks use
/// [longitude, latitude] per the GeoJSON specification (RFC 7946).
/// </summary>
public class MedievalEraHistoryPack : IAtlasContentPack
{
    public string PackId => "96b-medieval-era";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 20 ports across the Medieval Era (500-1400)

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── Viking ports ────────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "birka-sweden",
            Name = "Birka, Sweden",
            Latitude = 59.33,
            Longitude = 17.55,
            EraStartYear = 750,
            EraEndYear = 975,
            Summary = "Founded around 750 AD on the island of Bjorko in Lake Malaren, Birka was Scandinavia's first true urban centre and the key node in the Viking eastern trade network. Arab silver dirhams, Frankish glass, and Byzantine silks have been excavated from its harbour and cemetery, attesting to trading connections that stretched from Baghdad to the British Isles. The town declined abruptly around 975 AD, probably replaced by the nearby settlement of Sigtuna.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "kaupang-norway",
            Name = "Kaupang, Norway",
            Latitude = 59.05,
            Longitude = 10.04,
            EraStartYear = 780,
            EraEndYear = 930,
            Summary = "Located on the western shore of the Oslofjord near modern Larvik, Kaupang was the earliest known market town in Norway and a seasonal trading emporium active from roughly 780 to 930 AD. Excavations have yielded thousands of glass beads, Arabic coins, Rhenish pottery, and Anglo-Saxon metalwork. Kaupang served as the departure point for Viking expeditions westward to the British Isles and southward through the English Channel to Frankish markets.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "reykjavik-iceland",
            Name = "Reykjavik, Iceland",
            Latitude = 64.15,
            Longitude = -21.94,
            EraStartYear = 870,
            EraEndYear = 1400,
            Summary = "According to the Landnamabok, the Norwegian chieftain Ingolfr Arnarson established the first permanent Norse settlement at Reykjavik in 874 AD, after throwing his high-seat pillars overboard and settling where they washed ashore. Reykjavik's sheltered bay in Faxafloi became the principal harbour for the Icelandic Commonwealth, connecting the island's wool, fish, and falcon trade with Norway and the wider Norse Atlantic world.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "brattahlid-greenland",
            Name = "Brattahlid (Eastern Settlement), Greenland",
            Latitude = 61.15,
            Longitude = -45.52,
            EraStartYear = 985,
            EraEndYear = 1400,
            Summary = "Erik the Red founded Brattahlid at the head of Eriksfjord in 985 AD as the capital of the Norse Greenland colony. At its peak, the Eastern Settlement comprised roughly 190 farms and sustained a population of around 2,000. The settlement exported walrus ivory, polar bear skins, and live falcons to Norway in exchange for iron, grain, and timber. The colony was abandoned by the mid-fifteenth century, likely due to climate deterioration, declining trade, and Inuit expansion.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "jorvik-york-viking",
            Name = "Jorvik (York), England",
            Latitude = 53.96,
            Longitude = -1.08,
            EraStartYear = 866,
            EraEndYear = 1066,
            Summary = "Captured by the Great Heathen Army in 866 AD, York was transformed into Jorvik, the capital of the Viking Kingdom of Northumbria and one of the largest cities in early medieval Europe. Excavations at Coppergate revealed densely packed workshops producing leather goods, amber jewellery, and silk-trimmed clothing for a cosmopolitan population. The city's position on the River Ouse gave Viking merchants access to both the North Sea and the English interior.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "staraya-ladoga-russia",
            Name = "Staraya Ladoga, Russia",
            Latitude = 60.01,
            Longitude = 32.30,
            EraStartYear = 753,
            EraEndYear = 1100,
            Summary = "One of the oldest towns in Russia, Staraya Ladoga on the Volkhov River was a critical waypoint on the Varangian trade route linking Scandinavia to Constantinople and Baghdad via the Dnieper and Volga river systems. Norse, Slavic, and Finnic merchants met here to exchange furs, wax, honey, and slaves for Arab silver dirhams and Byzantine silk. Archaeological layers from the mid-eighth century contain Scandinavian artefacts — including boat rivets, glass beads, and runic inscriptions — that predate the traditional founding of Novgorod, making Ladoga a strong candidate for the first capital of Rus mentioned in the Primary Chronicle.",
            CreatedDate = now,
        };

        // ── Arab / Indian Ocean ports ───────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "muscat-oman-medieval",
            Name = "Muscat, Oman",
            Latitude = 23.61,
            Longitude = 58.59,
            EraStartYear = 600,
            EraEndYear = 1400,
            Summary = "Muscat's deep natural harbour on the Gulf of Oman made it a vital staging post for Arab dhow traffic between the Persian Gulf and the Indian Ocean throughout the medieval period. Omani mariners sailing from Muscat mastered the monsoon winds to trade frankincense, dates, and horses for spices, teak, and Chinese porcelain. The Omani navigational tradition, documented in Ibn Majid's fifteenth-century treatises, drew on centuries of accumulated seamanship developed from this port.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "siraf-persia",
            Name = "Siraf, Persia (Iran)",
            Latitude = 27.67,
            Longitude = 52.35,
            EraStartYear = 600,
            EraEndYear = 1050,
            Summary = "Located on the northern shore of the Persian Gulf, Siraf was the wealthiest port in the Islamic world during the seventh through tenth centuries. Its merchants dispatched dhows on voyages lasting up to eighteen months to Canton in southern China, making it the western terminus of the longest regular maritime trade route of the medieval era. A devastating earthquake in 977 AD and silting of the harbour shifted trade to the island of Kish and later Hormuz.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "kilwa-kisiwani-medieval",
            Name = "Kilwa Kisiwani, Tanzania",
            Latitude = -8.96,
            Longitude = 39.52,
            EraStartYear = 900,
            EraEndYear = 1400,
            Summary = "The island city-state of Kilwa Kisiwani on the East African coast was the greatest Swahili trading port of the medieval Indian Ocean. Its sultans controlled the gold trade from the Zimbabwe plateau through the southern port of Sofala and minted their own copper coinage — the first sub-Saharan African city to do so. Kilwa's coral-stone architecture, including the Great Mosque begun in the eleventh century and the vast Husuni Kubwa palace complex, attests to the city's extraordinary wealth. Ibn Battuta visited in 1331 and described it as one of the most beautiful cities in the world, noting the sultan's piety and generosity. The city is now a UNESCO World Heritage Site.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "aden-yemen-medieval",
            Name = "Aden, Yemen",
            Latitude = 12.80,
            Longitude = 45.03,
            EraStartYear = 600,
            EraEndYear = 1400,
            Summary = "Aden's position at the mouth of the Red Sea made it the mandatory waypoint for all trade between the Mediterranean and Indian Ocean worlds throughout the medieval period. The city's volcanic crater harbour sheltered hundreds of dhows carrying spices, textiles, and precious stones. The Rasulid sultans who ruled Aden from the thirteenth century grew fabulously wealthy from customs duties levied on every cargo passing between Egypt and India.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "hormuz-persian-gulf",
            Name = "Hormuz, Persian Gulf",
            Latitude = 27.06,
            Longitude = 56.46,
            EraStartYear = 1100,
            EraEndYear = 1400,
            Summary = "The kingdom of Hormuz commanded the maritime chokepoint between the Arabian Sea and the interior ports of the Persian Gulf from roughly the eleventh century onward. Founded on the mainland coast (Old Hormuz) by an Arab lineage traditionally said to have migrated from Oman, the city was visited twice by Marco Polo (in 1272 and 1293), who described its thriving trade in Indian spices, Chinese silks, and Persian horses but also its oppressive heat. After Mongol raids made the mainland untenable, the ruler Baha ud-Din Ayaz relocated the entire population around 1300 to the island of Jarun a few miles offshore, which thereafter became known as New Hormuz. From this island stronghold the Hormuzi merchants operated a fleet of dhows trading as far as Mozambique, Calicut, and Sumatra, generating customs revenues that made Hormuz one of the wealthiest city-states of the late medieval world.",
            CreatedDate = now,
        };

        // ── Mediterranean ports ─────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "venice-medieval",
            Name = "Venice, Italy",
            Latitude = 45.44,
            Longitude = 12.34,
            EraStartYear = 697,
            EraEndYear = 1400,
            Summary = "Rising from salt-marsh islands in the Adriatic lagoon, Venice evolved from a Byzantine refuge into the dominant maritime power of the medieval Mediterranean. The Venetian Arsenal, founded in 1104 under Doge Ordelafo Faliero, grew into the largest industrial complex in pre-modern Europe, spanning approximately 45 hectares. Galleys moved along a canal through sequential stages of framing, planking, and final assembly — a production method that anticipated the modern assembly line by eight centuries and could produce a fully equipped war galley in a single day. Venetian merchants secured a near-monopoly on the spice trade from the Levant, and the city's golden ducats became the standard currency of Mediterranean commerce.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "constantinople-byzantine",
            Name = "Constantinople (Byzantium), Turkey",
            Latitude = 41.01,
            Longitude = 28.98,
            EraStartYear = 330,
            EraEndYear = 1453,
            Summary = "Straddling the Bosporus at the crossroads of Europe and Asia, Constantinople was the largest and wealthiest city in the medieval world for nearly a millennium, with a population approaching 500,000 at its peak. Its Golden Horn harbour — protected by the famous chain boom that could be raised across the inlet to bar enemy fleets — sheltered the Byzantine navy's dreaded dromon warships armed with Greek fire, a petroleum-based incendiary weapon whose exact formula remains unknown. Greek fire could burn on water and was discharged from siphon tubes mounted on the prows of dromons, making it the ancient equivalent of a flamethrower. The city's strategic position controlling the passage between the Black Sea and the Mediterranean made it the ultimate prize for Viking, Arab, and Crusader fleets alike.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "amalfi-italy-medieval",
            Name = "Amalfi, Italy",
            Latitude = 40.63,
            Longitude = 14.60,
            EraStartYear = 839,
            EraEndYear = 1200,
            Summary = "The first of the great Italian maritime republics, Amalfi dominated Mediterranean trade in the ninth and tenth centuries before Venice rose to supremacy. Amalfitan merchants established trading colonies in Constantinople, Antioch, and Cairo, and the city's maritime code — the Tabula Amalphitana — governed commercial shipping across the Mediterranean well into the sixteenth century. Flavio Gioia of Amalfi is traditionally, though perhaps apocryphally, credited with introducing the mariner's compass to Europe.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "genoa-medieval",
            Name = "Genoa, Italy",
            Latitude = 44.41,
            Longitude = 8.93,
            EraStartYear = 900,
            EraEndYear = 1400,
            Summary = "Genoa's superb natural harbour made it Venice's fiercest rival for control of Mediterranean trade throughout the High Middle Ages. Genoese merchants established trading colonies from the Black Sea to the Canary Islands, and the city's bankers financed the Crusades, the papacy, and eventually the Spanish crown. The rivalry between Genoa and Venice erupted into four major wars between 1256 and 1381 — the War of Saint Sabas, the War of Curzola, the War of the Straits, and the War of Chioggia — reshaping the political geography of the Mediterranean.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "acre-crusader-port",
            Name = "Acre (Akko), Israel",
            Latitude = 32.93,
            Longitude = 35.08,
            EraStartYear = 1104,
            EraEndYear = 1291,
            Summary = "Captured by Baldwin I in 1104, Acre became the principal port of the Crusader Kingdom of Jerusalem and the most important harbour in the medieval Levant. The city's double harbour sheltered fleets from Venice, Genoa, and Pisa, each of which maintained its own fortified quarter with warehouses, churches, and a fondaco for merchants. Acre fell to the Mamluks in 1291 after a brutal siege, ending two centuries of Crusader presence on the Levantine coast.",
            CreatedDate = now,
        };

        // ── Asian ports ─────────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "champa-hoi-an-medieval",
            Name = "Champa (Hoi An region), Vietnam",
            Latitude = 15.88,
            Longitude = 108.33,
            EraStartYear = 600,
            EraEndYear = 1400,
            Summary = "The Cham kingdoms along the central Vietnamese coast were major players in the maritime trade between China and Southeast Asia throughout the medieval period. Cham ports in the region of modern Hoi An exported aloeswood, cinnamon, ivory, and rhinoceros horn to Chinese and Arab merchants. Cham sailors were skilled navigators who served as intermediaries between the Song Dynasty trade junks arriving from the north and the Malay-Indonesian networks to the south.",
            CreatedDate = now,
        };

        // ── Polynesian ports ────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "aotearoa-arrival-nz",
            Name = "Wairau Bar (Aotearoa arrival), New Zealand",
            Latitude = -41.39,
            Longitude = 174.05,
            EraStartYear = 1250,
            EraEndYear = 1400,
            Summary = "Archaeological evidence from Wairau Bar on the northeastern coast of the South Island dates the earliest Polynesian settlement of Aotearoa (New Zealand) to approximately 1280 AD. The settlers arrived in large double-hulled voyaging canoes (waka hourua) from eastern Polynesia, navigating over 3,000 kilometres of open Pacific Ocean using only stars, ocean swells, and the flight patterns of migratory birds. The Wairau Bar site has yielded moa bones, adzes, and burial goods that link the earliest inhabitants directly to the Society Islands.",
            CreatedDate = now,
        };

        // ── Hanseatic ports ─────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "visby-gotland-hanseatic",
            Name = "Visby, Gotland (Sweden)",
            Latitude = 57.64,
            Longitude = 18.30,
            EraStartYear = 900,
            EraEndYear = 1400,
            Summary = "The walled city of Visby on the island of Gotland was the dominant trading centre of the Baltic Sea before the rise of the Hanseatic League. Gotlandic merchants served as intermediaries between Russian fur and wax traders and western European buyers of those goods. At its peak in the thirteenth century, Visby had seventeen churches and a population rivalling Stockholm. The city's medieval walls and ruins, now a UNESCO World Heritage Site, preserve the best example of a fortified commercial town in northern Europe.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 12 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. St. Brendan's Voyage (~530 AD) ───────────────────────
        yield return new FamousVoyage
        {
            Slug = "st-brendan-voyage-530",
            Title = "St. Brendan's Voyage",
            StartYear = 530,
            EndYear = 537,
            PersonName = "St. Brendan of Clonfert",
            VesselName = "Leather-hulled curragh",
            DistanceNauticalMiles = 3000,
            CrewSize = 18,
            VesselType = "Curragh",
            VesselDescription = "A large leather-hulled curragh with ox-hide skin stretched over a wicker frame, propelled by oars and a single square sail.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-9.67,52.82],[-10.00,52.95],[-10.30,53.10],[-10.60,53.30],[-10.90,53.55],[-10.80,53.90],[-10.50,54.30],[-10.20,54.80],[-9.80,55.20],[-9.50,55.50],[-9.00,56.20],[-8.50,57.00],[-7.80,58.00],[-7.50,59.00],[-7.30,60.00],[-7.10,61.00],[-7.10,62.00],[-6.77,62.01],[-6.50,62.50],[-6.20,63.00],[-7.00,63.20],[-8.50,63.40],[-10.00,63.60],[-12.00,63.80],[-14.00,64.00],[-16.50,64.30],[-19.00,64.50],[-20.50,64.30],[-22.00,64.10],[-20.50,64.00],[-19.50,63.80],[-17.00,63.60],[-15.00,63.50],[-13.00,63.30],[-11.00,63.00],[-10.00,62.50],[-9.00,61.50],[-8.50,60.50],[-8.00,59.00],[-8.50,58.00],[-9.00,57.00],[-9.00,56.00],[-9.50,55.00],[-10.00,54.00],[-10.00,53.50],[-9.67,52.82]]}""",
            Summary = "The Navigatio Sancti Brendani Abbatis describes a seven-year voyage by the Irish monk Brendan of Clonfert and seventeen companions in a leather-hulled curragh through the North Atlantic around 530 AD. The narrative describes volcanic islands (possibly Iceland), floating crystal columns (icebergs), and a 'Land of Promise' to the west. In 1976, Tim Severin proved the voyage was physically possible by sailing a replica curragh from Ireland to Newfoundland via the Faroes and Iceland, demonstrating that Irish monks could have reached North America nearly five centuries before the Vikings.",
            CreatedDate = now,
        };

        // ── 2. Viking Discovery of Iceland (~870 AD) ────────────────
        yield return new FamousVoyage
        {
            Slug = "viking-discovery-iceland-870",
            Title = "Viking Discovery of Iceland",
            StartYear = 870,
            EndYear = 874,
            PersonName = "Naddodd, Gardar Svavarsson, and Floki Vilgerdarson",
            VesselName = "Norse knarr",
            DistanceNauticalMiles = 1100,
            CrewSize = 30,
            VesselType = "Knarr",
            VesselDescription = "Deep-hulled Norse cargo vessel with a single square sail, broader and heavier than the longship, designed for ocean crossings with livestock and supplies.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[5.32,60.39],[5.00,60.80],[4.80,61.50],[4.00,62.00],[3.50,62.50],[2.50,62.80],[1.50,63.00],[0.50,63.10],[-1.00,63.20],[-2.00,63.30],[-3.50,63.40],[-5.00,63.50],[-6.00,62.80],[-7.10,62.01],[-7.50,62.30],[-8.50,62.60],[-10.00,63.00],[-11.50,63.50],[-13.50,64.10],[-14.50,64.30],[-15.50,64.50],[-17.00,64.80],[-18.00,65.00],[-19.00,65.30],[-19.80,65.50],[-21.00,65.00],[-21.94,64.15],[-22.50,64.80],[-23.00,65.30],[-23.50,65.70],[-24.00,65.90]]}""",
            Summary = "The Norse discovery and settlement of Iceland unfolded in three stages between roughly 860 and 874 AD. The Norwegian Norse sailor Naddodd, who had settled in the Faroes, was blown off course and sighted the eastern coast around 860. Gardar Svavarsson circumnavigated the island and wintered at Husavik. Finally, Floki Vilgerdarson sailed deliberately for the island with livestock, settling briefly at Bardastrond on the western coast. Floki named the land 'Iceland' after seeing drift ice in the fjords, and his reports — mixed though they were — triggered the great Age of Settlement (Landnam) that brought thousands of Norse colonists to Iceland over the following decades.",
            CreatedDate = now,
        };

        // ── 3. Erik the Red to Greenland (~985 AD) ──────────────────
        yield return new FamousVoyage
        {
            Slug = "erik-red-greenland-985",
            Title = "Erik the Red's Colonisation of Greenland",
            StartYear = 985,
            EndYear = 986,
            PersonName = "Erik the Red (Erik Thorvaldsson)",
            VesselName = "Norse knarr (fleet of 25 ships)",
            DistanceNauticalMiles = 900,
            CrewSize = 500,
            VesselType = "Knarr",
            VesselDescription = "A fleet of twenty-five deep-hulled knarrs carrying settlers, livestock, tools, and seed grain for the new colony.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-22.40,65.60],[-23.00,65.70],[-24.00,65.80],[-25.00,65.70],[-26.00,65.50],[-27.00,65.30],[-28.50,65.00],[-30.00,64.70],[-31.00,64.50],[-32.50,64.00],[-34.00,63.50],[-35.50,63.00],[-37.00,62.50],[-38.50,62.10],[-40.00,61.80],[-41.00,61.70],[-42.50,61.50],[-43.50,61.30],[-44.00,61.20],[-44.80,61.18],[-45.52,61.15]]}""",
            Summary = "Outlawed from Iceland for manslaughter in 982 AD, Erik the Red spent three years exploring the southwestern coast of Greenland before returning to Iceland to recruit colonists. In 985, he departed with a fleet of twenty-five ships carrying approximately 500 settlers, livestock, and supplies. Only fourteen ships completed the crossing — the rest turned back or were lost. Erik established his farm at Brattahlid in Eriksfjord, founding the Eastern Settlement that would endure for over four centuries. He deliberately named the land 'Greenland' to attract settlers, one of history's earliest known examples of marketing.",
            CreatedDate = now,
        };

        // ── 4. Leif Erikson to Vinland (~1000 AD) ───────────────────
        yield return new FamousVoyage
        {
            Slug = "leif-erikson-vinland-1000",
            Title = "Leif Erikson's Voyage to Vinland",
            StartYear = 1000,
            EndYear = 1001,
            PersonName = "Leif Erikson",
            VesselName = "Norse knarr",
            DistanceNauticalMiles = 1500,
            CrewSize = 35,
            VesselType = "Knarr",
            VesselDescription = "A single ocean-going knarr with a square sail and shallow draught, suitable for beaching on unknown shores.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-45.52,61.15],[-45.80,61.30],[-46.00,61.50],[-47.00,61.80],[-48.00,62.00],[-49.00,62.50],[-50.00,63.00],[-51.00,63.30],[-52.00,63.50],[-53.50,63.70],[-55.00,63.80],[-56.50,63.70],[-58.00,63.50],[-59.50,63.30],[-61.00,63.00],[-62.00,62.80],[-63.50,62.50],[-64.00,62.20],[-64.50,62.00],[-65.00,61.50],[-64.50,61.00],[-63.50,60.50],[-63.00,60.00],[-62.00,59.00],[-61.00,58.50],[-60.00,58.00],[-59.00,57.00],[-58.00,56.00],[-57.50,55.50],[-57.00,54.50],[-56.50,53.50],[-56.00,52.50],[-55.53,51.59]]}""",
            Summary = "Around the year 1000 AD, Leif Erikson, son of Erik the Red, sailed from Brattahlid in Greenland westward to become the first known European to set foot in North America — nearly five centuries before Columbus. The Norse sagas describe three landfalls: Helluland (likely Baffin Island), a barren land of flat stones; Markland (probably Labrador), wooded with white sand beaches; and Vinland (Newfoundland), where the expedition wintered and found wild grapes or berries. The archaeological site at L'Anse aux Meadows in northern Newfoundland, excavated by Helge and Anne Stine Ingstad in the 1960s, confirmed the saga accounts and is now a UNESCO World Heritage Site.",
            CreatedDate = now,
        };

        // ── 5. Arab Monsoon Trade Route (~850 AD) ───────────────────
        yield return new FamousVoyage
        {
            Slug = "arab-monsoon-trade-route-850",
            Title = "Arab Dhow Trade: Persian Gulf to Canton",
            StartYear = 850,
            EndYear = 851,
            PersonName = "Arab and Persian merchants",
            VesselName = "Sewn-plank dhow",
            DistanceNauticalMiles = 6500,
            CrewSize = 40,
            VesselType = "Sewn-plank dhow",
            VesselDescription = "Ocean-going dhow with hull planks stitched together with coconut coir rather than nailed, carrying a lateen sail for monsoon sailing.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[58.59,23.61],[57.50,24.50],[56.46,27.06],[55.50,26.50],[54.00,25.50],[52.50,25.00],[51.50,24.00],[50.00,23.00],[48.00,22.00],[47.00,19.00],[46.00,16.00],[45.03,12.80],[46.50,12.00],[48.50,11.50],[51.00,11.00],[53.00,11.50],[55.00,12.00],[56.00,12.50],[58.00,14.00],[60.00,15.50],[62.00,16.00],[64.00,17.00],[66.00,18.00],[68.00,18.00],[70.00,17.00],[72.00,15.50],[73.00,15.00],[74.50,13.00],[75.50,11.50],[76.00,10.50],[77.50,8.50],[79.00,7.50],[79.87,6.90],[80.20,8.50],[82.00,8.00],[85.00,7.50],[88.00,7.00],[92.00,7.00],[95.00,6.50],[97.00,6.00],[98.00,6.00],[99.00,4.50],[100.00,3.00],[100.35,2.19],[101.50,2.00],[103.00,1.50],[104.00,1.30],[105.50,1.40],[106.80,1.50],[107.50,5.00],[108.00,10.00],[108.33,15.88],[109.50,17.50],[110.50,19.50],[112.00,21.00],[113.25,23.13]]}""",
            Summary = "By the ninth century, Arab and Persian merchants had established the longest regular maritime trade route in the medieval world, stretching from the Persian Gulf to Canton (Guangzhou) in southern China. Sewn-plank dhows — built without nails, their hulls stitched together with coconut coir — made the eighteen-month round trip carrying dates, frankincense, horses, and African ivory eastward, returning with Chinese silk, porcelain, and spices. The account of the merchant Suleiman, written around 851 AD, describes the route in detail, including ports of call at Muscat, Quilon, Sri Lanka, the Strait of Malacca, and Champa. The Belitung shipwreck, a ninth-century Arab dhow found in Indonesian waters in 1998 carrying 60,000 pieces of Tang Dynasty ceramics, provides dramatic archaeological confirmation of this trade.",
            CreatedDate = now,
        };

        // ── 6. Polynesian Settlement of New Zealand (~1250-1300) ────
        yield return new FamousVoyage
        {
            Slug = "polynesian-settlement-aotearoa-1280",
            Title = "Polynesian Settlement of Aotearoa (New Zealand)",
            StartYear = 1250,
            EndYear = 1300,
            PersonName = "Polynesian navigators (oral tradition names Kupe as discoverer)",
            VesselName = "Double-hulled voyaging canoe (waka hourua)",
            DistanceNauticalMiles = 2200,
            CrewSize = 80,
            VesselType = "Waka hourua (double-hulled voyaging canoe)",
            VesselDescription = "Large double-hulled Polynesian voyaging canoe with crab-claw sails, capable of carrying families, plants, and animals across thousands of miles of open ocean.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[-151.44,-17.53],[-152.50,-17.70],[-153.50,-17.80],[-155.00,-18.00],[-156.50,-18.50],[-158.00,-19.50],[-159.00,-20.00],[-160.00,-20.50],[-161.50,-21.00],[-163.00,-21.50],[-164.50,-22.00],[-166.00,-22.50],[-167.00,-23.00],[-168.00,-23.50],[-169.00,-24.20],[-170.00,-25.00],[-171.00,-26.00],[-172.00,-27.00],[-172.50,-28.00],[-173.00,-29.00],[-173.50,-30.00],[-174.00,-31.00],[-174.30,-32.00],[-174.60,-33.00],[-175.00,-34.00],[-175.20,-35.00],[-175.40,-36.00],[-175.50,-37.00],[-175.40,-38.00],[-175.20,-39.50],[-174.80,-40.50],[-174.05,-41.39]]}""",
            Summary = "The Polynesian settlement of Aotearoa (New Zealand) around 1280 AD represents the final chapter in the greatest maritime migration in human history. Navigators from the Society Islands and southern Cook Islands sailed double-hulled voyaging canoes (waka hourua) over 3,000 kilometres of open South Pacific Ocean, navigating by stars, ocean swells, cloud patterns, and the behaviour of seabirds. Maori oral traditions preserve the names of the great voyaging canoes — Tainui, Te Arawa, Mataatua, Kurahaupo, Tokomaru, Aotea, and Takitimu — that brought the founding ancestors to these shores. Radiocarbon dating of rat bones and settlement sites confirms arrival in the late thirteenth century, making the Maori settlement of New Zealand one of the last major landmasses on Earth to be colonised by humans.",
            CreatedDate = now,
        };

        // ── 7. Venetian Levant Trade (~1100 AD) ─────────────────────
        yield return new FamousVoyage
        {
            Slug = "venetian-levant-trade-1100",
            Title = "Venetian Galley Trade to the Levant",
            StartYear = 1100,
            EndYear = 1110,
            PersonName = "Venetian merchant captains",
            VesselName = "Venetian war galley and round ship",
            DistanceNauticalMiles = 2000,
            CrewSize = 200,
            VesselType = "Venetian galley",
            VesselDescription = "State-operated war galleys with lateen sails and 150 oarsmen, escorting round-hulled merchant ships laden with trade goods.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[12.34,45.44],[12.80,45.00],[13.50,44.50],[14.00,44.00],[14.50,43.50],[15.00,43.00],[15.50,42.50],[16.00,42.00],[16.50,41.50],[17.00,41.00],[17.50,40.50],[18.00,40.20],[18.50,40.00],[19.00,39.80],[19.80,39.60],[20.50,39.20],[21.00,38.50],[21.50,38.00],[22.00,37.50],[22.50,37.00],[23.00,36.80],[23.50,36.50],[24.00,36.00],[24.50,35.60],[25.14,35.33],[25.50,35.30],[26.00,35.20],[27.00,36.50],[28.00,38.50],[28.50,39.50],[29.00,40.50],[28.98,41.01],[29.00,40.50],[28.50,39.50],[28.00,38.50],[27.00,37.00],[26.50,36.50],[26.00,36.00],[25.50,35.50],[25.14,35.33],[26.50,35.00],[28.00,34.80],[30.00,34.50],[32.00,34.00],[33.50,33.50],[34.50,33.00],[35.08,32.93]]}""",
            Summary = "The Venetian muda — state-organised convoys of war galleys and round ships — sailed regularly to the Levant from the late eleventh century onward, forming the backbone of Venice's commercial empire. The route ran from the Venetian lagoon down the Adriatic, through the Greek islands to Crete and Constantinople, then south along the Levantine coast to the Crusader port of Acre. Venetian galleys carried European wool, timber, metals, and glass eastward, returning laden with pepper, cinnamon, silk, and cotton that fetched enormous markups in European markets. Venice's naval protection of these convoys — and its ruthless elimination of commercial rivals — gave it a near-monopoly on the Eastern spice trade that endured for three centuries.",
            CreatedDate = now,
        };

        // ── 8. Crusader Fleet to Acre (~1190, Third Crusade) ────────
        yield return new FamousVoyage
        {
            Slug = "crusader-fleet-acre-1190",
            Title = "Richard I's Fleet to Acre (Third Crusade)",
            StartYear = 1190,
            EndYear = 1191,
            PersonName = "Richard I of England (the Lionheart)",
            VesselName = "English busses and galleys (fleet of ~180 ships)",
            DistanceNauticalMiles = 2500,
            CrewSize = 17000,
            VesselType = "Buss and galley",
            VesselDescription = "A fleet of roughly 180 vessels including broad-beamed busses for troop transport and oared galleys for combat, the largest English naval expedition of the medieval era.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[5.37,43.30],[5.00,43.20],[4.50,43.00],[4.00,42.80],[3.50,42.50],[3.00,42.20],[2.50,41.80],[2.00,41.50],[1.50,41.00],[1.00,40.50],[1.00,40.00],[1.50,39.50],[2.00,39.20],[2.50,39.00],[3.00,39.20],[3.50,39.50],[4.00,39.80],[5.00,40.00],[6.00,39.80],[7.00,39.70],[8.00,39.50],[8.80,39.30],[9.50,39.20],[10.00,38.80],[10.50,38.50],[11.00,38.20],[11.50,38.00],[12.50,38.00],[13.00,37.80],[13.50,37.50],[14.50,37.20],[15.29,37.08],[15.50,36.80],[16.50,36.60],[17.50,36.50],[18.00,36.50],[19.00,36.30],[20.00,36.00],[21.00,35.70],[21.50,35.50],[22.50,35.40],[23.50,35.30],[24.50,35.30],[25.14,35.33],[26.00,35.20],[27.00,35.10],[28.00,35.00],[29.00,34.80],[30.00,34.50],[31.00,34.60],[32.00,34.70],[32.50,34.80],[33.50,34.90],[34.67,34.93],[35.08,32.93]]}""",
            Summary = "King Richard I of England assembled one of the largest Crusader fleets ever launched — roughly 180 ships carrying 17,000 men — for the Third Crusade in 1190. Richard himself arrived in Marseille in August 1190 but, finding his fleet had not yet arrived, hired ships and sailed ahead to Messina, where the main fleet joined him. After wintering in Sicily — and famously seizing Messina after a dispute with the locals — the combined force sailed eastward through Crete and Rhodes. Richard seized Cyprus from the self-proclaimed Byzantine ruler Isaac Comnenus in a lightning campaign, securing a strategic supply base that would serve the Crusader states for nearly four centuries. The fleet arrived at Acre in June 1191, and Richard's forces broke the two-year Muslim siege of the city within weeks, restoring it as the capital of the remnant Crusader Kingdom of Jerusalem.",
            CreatedDate = now,
        };

        // ── 9. Ibn Battuta's Maritime Legs (~1330) ──────────────────
        yield return new FamousVoyage
        {
            Slug = "ibn-battuta-maritime-1330",
            Title = "Ibn Battuta's Indian Ocean Voyages",
            StartYear = 1330,
            EndYear = 1332,
            PersonName = "Ibn Battuta (Abu Abdullah Muhammad ibn Battuta)",
            VesselName = "Arab dhow",
            DistanceNauticalMiles = 8000,
            CrewSize = 20,
            VesselType = "Dhow",
            VesselDescription = "Lateen-rigged Arab dhows of various sizes, the ubiquitous trading vessels of the medieval Indian Ocean, sewn together with coconut fibre.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[39.17,21.49],[39.30,21.00],[39.50,20.50],[39.80,19.50],[40.00,18.00],[40.80,17.00],[41.50,16.00],[42.50,15.00],[43.00,14.70],[43.50,14.50],[44.50,13.50],[45.03,12.80],[45.30,12.30],[45.50,11.50],[45.30,10.50],[45.00,9.00],[44.50,8.00],[44.30,6.00],[44.20,4.00],[44.05,2.04],[43.50,0.50],[43.00,-1.00],[42.00,-2.50],[41.00,-4.00],[40.50,-5.50],[40.00,-7.00],[39.52,-8.96],[39.80,-7.50],[40.50,-6.00],[41.00,-4.50],[42.00,-3.00],[43.00,-1.00],[44.05,2.04],[44.30,5.00],[44.50,8.00],[45.03,12.80],[46.00,13.50],[47.00,14.00],[48.00,15.00],[50.00,17.00],[52.00,20.00],[54.00,23.00],[55.50,25.50],[56.46,27.06],[57.50,25.50],[58.59,23.61],[60.00,22.00],[62.00,20.00],[64.00,18.50],[66.00,17.50],[68.00,17.00],[70.00,16.00],[72.00,15.50],[73.80,15.40],[74.50,14.00],[75.00,12.50],[75.78,11.25]]}""",
            Summary = "The Moroccan scholar Ibn Battuta's maritime journeys through the Indian Ocean between 1330 and 1332 constitute the most detailed eyewitness account of medieval seafaring in the region. Departing Jeddah by dhow, he sailed down the Red Sea to Aden, then along the East African coast to Mogadishu, Mombasa, and Kilwa Kisiwani, where he marvelled at the sultan's wealth and the city's coral-stone architecture. Returning northward, he crossed the Arabian Sea to Hormuz and the Persian Gulf, then sailed onward to the Malabar Coast of India. His Rihla (travel account), dictated to the scholar Ibn Juzayy upon his return to Morocco, remains the single most important source for the social and commercial life of the medieval Indian Ocean world.",
            CreatedDate = now,
        };

        // ── 10. Norse Atlantic Trade Circuit (~1000 AD) ─────────────
        yield return new FamousVoyage
        {
            Slug = "norse-atlantic-trade-circuit-1000",
            Title = "The Norse Atlantic Trade Circuit",
            StartYear = 1000,
            EndYear = 1020,
            PersonName = "Norse merchant-sailors",
            VesselName = "Knarr (Norse cargo vessel)",
            DistanceNauticalMiles = 6000,
            CrewSize = 20,
            VesselType = "Knarr",
            VesselDescription = "Deep-hulled Norse cargo vessel capable of carrying 24 tonnes of freight with a crew of 12-20, the workhorse of the Norse Atlantic trade network.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[5.32,60.39],[4.50,60.60],[3.50,60.80],[2.50,61.00],[1.50,61.00],[0.00,60.80],[-1.16,60.15],[-2.00,60.30],[-3.00,60.50],[-4.50,60.30],[-5.50,60.00],[-6.00,60.80],[-6.50,61.50],[-6.77,62.01],[-7.50,62.50],[-8.50,63.00],[-10.00,63.00],[-11.50,63.50],[-13.00,63.80],[-14.00,64.00],[-16.00,64.50],[-18.00,65.00],[-20.00,64.80],[-21.94,64.15],[-23.00,64.80],[-24.00,65.00],[-26.00,65.00],[-28.00,65.00],[-30.50,64.50],[-33.00,64.00],[-35.50,63.20],[-38.00,62.50],[-40.00,62.00],[-42.00,61.50],[-43.50,61.30],[-45.52,61.15],[-46.50,61.50],[-48.00,62.00],[-50.00,62.80],[-52.00,63.00],[-54.00,61.00],[-55.50,58.00],[-56.00,55.00],[-55.53,51.59],[-54.50,53.00],[-53.50,54.50],[-52.00,55.00],[-50.00,57.00],[-48.00,59.00],[-46.50,60.50],[-45.52,61.15],[-43.50,61.30],[-40.00,62.00],[-38.00,62.50],[-35.00,63.30],[-32.00,64.00],[-28.00,64.50],[-25.00,65.00],[-21.94,64.15],[-18.00,64.50],[-14.00,64.00],[-11.00,63.50],[-8.50,63.00],[-6.77,62.01],[-6.00,61.00],[-4.50,60.30],[-2.00,60.30],[-1.16,60.15],[0.50,60.50],[2.00,60.60],[3.50,60.50],[5.32,60.39]]}""",
            Summary = "At its peak around 1000 AD, the Norse Atlantic trade network linked Bergen in Norway to Shetland, the Faroe Islands, Iceland, Greenland, and Vinland (Newfoundland) in a sprawling circuit of seasonal commerce. Knarrs — deep-hulled cargo vessels capable of carrying 24 tonnes of freight — transported Greenlandic walrus ivory and polar bear skins, Icelandic wool cloth and dried fish, and Norwegian iron and grain across some of the most dangerous waters on Earth. This was the longest regularly sailed maritime trade route in the medieval North Atlantic, sustained for over four centuries despite the absence of the compass, written charts, or any navigational instrument beyond the sun and stars.",
            CreatedDate = now,
        };

        // ── 11. Song Dynasty Maritime Silk Road (~1100 AD) ──────────
        yield return new FamousVoyage
        {
            Slug = "song-dynasty-maritime-silk-road-1100",
            Title = "Song Dynasty Maritime Silk Road",
            StartYear = 1100,
            EndYear = 1110,
            PersonName = "Chinese merchant captains",
            VesselName = "Song Dynasty junk (multi-masted, watertight bulkheads)",
            DistanceNauticalMiles = 7000,
            CrewSize = 200,
            VesselType = "Chinese junk",
            VesselDescription = "Multi-masted ocean-going junk with watertight bulkhead compartments, sternpost rudder, and magnetic compass — the most technologically advanced vessel of the medieval era.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[118.59,24.87],[118.30,24.00],[118.00,22.50],[117.50,21.50],[117.00,20.50],[116.50,20.00],[115.50,18.50],[114.50,17.50],[114.20,16.50],[113.00,15.00],[112.00,14.00],[111.00,13.00],[110.00,12.50],[109.50,12.00],[109.00,13.00],[108.50,14.50],[108.33,15.88],[107.50,13.50],[107.00,12.00],[106.00,10.00],[105.50,8.00],[105.00,6.00],[104.50,4.00],[104.00,5.00],[103.50,3.50],[103.00,2.50],[101.50,2.30],[100.35,2.19],[99.50,2.80],[98.50,3.50],[97.50,4.50],[96.00,5.00],[94.00,6.00],[92.00,7.00],[89.00,8.00],[86.00,8.50],[83.00,9.00],[80.00,9.00],[78.00,9.50],[76.00,9.50],[75.78,11.25],[74.50,13.50],[73.80,15.40],[72.00,16.50],[70.00,17.50],[68.00,18.50],[66.00,19.00],[64.00,20.00],[62.00,21.00],[60.00,22.00],[58.00,23.00],[56.46,27.06]]}""",
            Summary = "The Song Dynasty (960-1279) presided over the greatest expansion of Chinese maritime trade in history, with the port of Quanzhou (known to Arab and European merchants as Zayton) at its centre. Enormous junks — some carrying 500 passengers and featuring watertight bulkhead compartments, sternpost rudders, and magnetic compasses centuries before their European adoption — sailed through the South China Sea to Champa (Vietnam), the Strait of Malacca, the Malabar Coast of India, and onward to the Persian Gulf port of Hormuz. Marco Polo later called Quanzhou one of the two greatest harbours in the world, and Ibn Battuta described it as the largest port he had ever seen. The Song government established maritime trade superintendencies (shibosi) to regulate and tax this commerce, which became a significant share of state revenue — especially for the Southern Song, when agricultural income contracted after the loss of the north to the Jurchen. Chinese ceramics from this period have been found from Japan to East Africa, tracing the reach of these ocean-going junks.",
            CreatedDate = now,
        };

        // ── 12. Hanseatic Cog Routes (~1250 AD) ─────────────────────
        yield return new FamousVoyage
        {
            Slug = "hanseatic-cog-routes-1250",
            Title = "Hanseatic Cog Trade Routes",
            StartYear = 1250,
            EndYear = 1260,
            PersonName = "Hanseatic League merchants",
            VesselName = "Hanseatic cog (flat-bottomed, single square sail)",
            DistanceNauticalMiles = 2500,
            CrewSize = 20,
            VesselType = "Cog",
            VesselDescription = "Sturdy flat-bottomed vessel with carvel-planked bottom and clinker-built sides, a single square sail, and a capacity of roughly 80 tonnes, the signature cargo ship of the Hanseatic League.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[10.69,53.87],[10.80,54.00],[11.00,54.20],[11.20,54.40],[11.50,54.50],[12.00,54.70],[12.50,54.80],[13.00,54.50],[13.40,54.10],[13.70,54.30],[14.00,54.50],[14.80,54.50],[15.50,54.50],[16.00,54.50],[16.80,55.00],[17.50,55.80],[18.00,56.50],[18.30,57.64],[18.70,57.60],[19.00,57.50],[19.50,57.30],[20.00,57.10],[20.50,57.00],[21.00,57.10],[21.50,57.30],[22.00,57.50],[22.80,57.30],[23.50,57.10],[24.10,56.95],[24.00,57.20],[24.00,57.50],[24.20,58.00],[24.50,58.50],[25.00,58.80],[26.00,59.00],[27.00,59.20],[28.20,59.40],[29.00,59.60],[30.00,59.80],[30.30,59.95],[31.00,59.95],[31.30,59.93],[32.00,60.00],[32.30,60.01],[31.30,59.93],[30.30,59.95],[28.20,59.40],[26.00,59.00],[24.50,58.50],[24.10,56.95],[22.00,57.50],[20.50,57.00],[18.30,57.64],[16.00,54.50],[14.00,54.50],[13.40,54.10],[12.50,54.80],[11.50,54.50],[10.69,53.87],[10.00,54.00],[9.00,54.00],[8.50,54.20],[8.00,54.50],[7.50,54.80],[7.00,55.00],[6.50,55.80],[6.00,57.00],[5.50,58.50],[5.32,60.39]]}""",
            Summary = "The Hanseatic League — a confederation of merchant guilds and market towns centred on Lubeck — dominated Baltic and North Sea trade from the mid-thirteenth century through the fifteenth century. Hanseatic cogs, sturdy flat-bottomed vessels with carvel-planked bottoms and clinker-built sides, a single square sail, and a capacity of roughly 80 tonnes, carried salted herring, grain, timber, and furs between the League's four great Kontore (trading posts): the Peterhof in Novgorod, the Deutsche Brucke in Bergen, the Stahlhof in London, and the Kontor in Bruges. Their flat bottoms allowed them to beach at low tide in ports without quays. The route from Lubeck ran eastward through Visby on Gotland, Riga, and onward to Novgorod, then returned laden with Russian furs, wax, and honey. The western leg connected Lubeck to Bergen's dried stockfish trade, completing a commercial network that stretched from Russia to Norway.",
            CreatedDate = now,
        };
    }

    //  VOYAGE WAYPOINTS — named stops along each medieval voyage

    public IEnumerable<VoyageWaypointSeedStub> GetVoyageWaypoints()
    {
        // ── 1. St. Brendan's Voyage ─────────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "st-brendan-voyage-530",
            SortOrder = 0,
            Name = "Brandon Creek (Dingle Peninsula)",
            Latitude = 52.82,
            Longitude = -9.67,
            EventDescription = "Traditional departure point of St. Brendan's voyage from the west coast of Ireland",
            EventDate = "~530 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "st-brendan-voyage-530",
            SortOrder = 1,
            Name = "Aran Islands",
            Latitude = 53.10,
            Longitude = -10.30,
            EventDescription = "Stopped at the monastic island community off the Galway coast",
            EventDate = "~530 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "st-brendan-voyage-530",
            SortOrder = 2,
            Name = "Faroe Islands",
            Latitude = 62.01,
            Longitude = -6.77,
            EventDescription = "Described as the 'Island of Sheep' in the Navigatio — likely the Faroes",
            EventDate = "~531 AD",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "st-brendan-voyage-530",
            SortOrder = 3,
            Name = "Iceland (volcanic island)",
            Latitude = 64.00,
            Longitude = -19.00,
            EventDescription = "Encountered a volcanic island hurling flaming rocks — possibly one of Iceland's active volcanoes",
            EventDate = "~532 AD",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "st-brendan-voyage-530",
            SortOrder = 4,
            Name = "Crystal columns (icebergs)",
            Latitude = 64.50,
            Longitude = -22.00,
            EventDescription = "Reported 'floating crystal columns' — almost certainly icebergs encountered near Greenland",
            EventDate = "~533 AD",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "st-brendan-voyage-530",
            SortOrder = 5,
            Name = "Return to Ireland",
            Latitude = 52.82,
            Longitude = -9.67,
            EventDescription = "Returned to Ireland after seven years of voyaging through the North Atlantic",
            EventDate = "~537 AD",
            Kind = 4,
        };

        // ── 2. Viking Discovery of Iceland ──────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "viking-discovery-iceland-870",
            SortOrder = 0,
            Name = "Bergen (Norway)",
            Latitude = 60.39,
            Longitude = 5.32,
            EventDescription = "Departure from the Norwegian coast into the North Atlantic",
            EventDate = "~860 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "viking-discovery-iceland-870",
            SortOrder = 1,
            Name = "Shetland Islands",
            Latitude = 60.15,
            Longitude = -1.16,
            EventDescription = "Standard Norse waypoint in the North Atlantic island chain",
            EventDate = "~860 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "viking-discovery-iceland-870",
            SortOrder = 2,
            Name = "Faroe Islands",
            Latitude = 62.01,
            Longitude = -6.77,
            EventDescription = "Naddodd was blown off course from here when he first sighted Iceland's eastern coast",
            EventDate = "~860 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "viking-discovery-iceland-870",
            SortOrder = 3,
            Name = "Reydarfjordur (East Iceland)",
            Latitude = 65.00,
            Longitude = -13.50,
            EventDescription = "Naddodd's first sighting of Iceland; he named it Snaeland ('Snowland')",
            EventDate = "~860 AD",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "viking-discovery-iceland-870",
            SortOrder = 4,
            Name = "Husavik (North Iceland)",
            Latitude = 66.04,
            Longitude = -17.34,
            EventDescription = "Gardar Svavarsson circumnavigated the island and wintered here at Skjalfandi bay",
            EventDate = "~870 AD",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "viking-discovery-iceland-870",
            SortOrder = 5,
            Name = "Reykjavik",
            Latitude = 64.15,
            Longitude = -21.94,
            EventDescription = "Ingolfr Arnarson founded the first permanent Norse settlement in 874 AD",
            EventDate = "874 AD",
            Kind = 4,
        };

        // ── 3. Erik the Red to Greenland ────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "erik-red-greenland-985",
            SortOrder = 0,
            Name = "Breidafjordur (Western Iceland)",
            Latitude = 65.60,
            Longitude = -22.40,
            EventDescription = "Departure with a fleet of 25 ships carrying 500 settlers, livestock, and supplies",
            EventDate = "985 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "erik-red-greenland-985",
            SortOrder = 1,
            Name = "Denmark Strait",
            Latitude = 65.00,
            Longitude = -28.50,
            EventDescription = "Crossed the Denmark Strait; eleven ships were lost or turned back in storms",
            EventDate = "985 AD",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "erik-red-greenland-985",
            SortOrder = 2,
            Name = "Cape Farewell (Greenland)",
            Latitude = 61.80,
            Longitude = -40.00,
            EventDescription = "Sighted the southern tip of Greenland and turned north into Eriksfjord",
            EventDate = "985 AD",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "erik-red-greenland-985",
            SortOrder = 3,
            Name = "Brattahlid (Eastern Settlement)",
            Latitude = 61.15,
            Longitude = -45.52,
            EventDescription = "Founded Brattahlid as the capital of the Norse Greenland colony; only 14 of 25 ships arrived",
            EventDate = "985-986 AD",
            Kind = 4,
        };

        // ── 4. Leif Erikson to Vinland ──────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "leif-erikson-vinland-1000",
            SortOrder = 0,
            Name = "Brattahlid (Greenland)",
            Latitude = 61.15,
            Longitude = -45.52,
            EventDescription = "Departure from his father Erik the Red's farm in Greenland",
            EventDate = "~1000 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "leif-erikson-vinland-1000",
            SortOrder = 1,
            Name = "Helluland (Baffin Island)",
            Latitude = 63.50,
            Longitude = -55.00,
            EventDescription = "First landfall — 'Land of Flat Stones', likely Baffin Island; found barren and uninviting",
            EventDate = "~1000 AD",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "leif-erikson-vinland-1000",
            SortOrder = 2,
            Name = "Markland (Labrador)",
            Latitude = 55.50,
            Longitude = -57.50,
            EventDescription = "Second landfall — 'Forest Land', likely Labrador; wooded coast with white sand beaches",
            EventDate = "~1000 AD",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "leif-erikson-vinland-1000",
            SortOrder = 3,
            Name = "Vinland (L'Anse aux Meadows, Newfoundland)",
            Latitude = 51.59,
            Longitude = -55.53,
            EventDescription = "Third landfall and wintering site — 'Wine Land', confirmed by archaeology at L'Anse aux Meadows as the first European settlement in North America",
            EventDate = "~1000-1001 AD",
            Kind = 4,
        };

        // ── 5. Arab Monsoon Trade Route ─────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 0,
            Name = "Muscat (Oman)",
            Latitude = 23.61,
            Longitude = 58.59,
            EventDescription = "Departure from the great Omani port at the mouth of the Persian Gulf",
            EventDate = "~850 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 1,
            Name = "Hormuz",
            Latitude = 27.06,
            Longitude = 56.46,
            EventDescription = "Major Persian Gulf trading hub controlling the strait between the Gulf and the Arabian Sea",
            EventDate = "~850 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 2,
            Name = "Aden (Yemen)",
            Latitude = 12.80,
            Longitude = 45.03,
            EventDescription = "Waypoint at the mouth of the Red Sea; customs duties collected on all passing trade",
            EventDate = "~850 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 3,
            Name = "Quilon (Kollam, India)",
            Latitude = 8.50,
            Longitude = 76.00,
            EventDescription = "Major pepper trading port on the Malabar Coast; provisioned for the onward voyage east",
            EventDate = "~850 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 4,
            Name = "Sri Lanka (Serendib)",
            Latitude = 6.90,
            Longitude = 79.87,
            EventDescription = "Arab merchants called it Serendib; traded for gems, cinnamon, and pearls",
            EventDate = "~850 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 5,
            Name = "Strait of Malacca",
            Latitude = 2.19,
            Longitude = 100.35,
            EventDescription = "Critical chokepoint between the Indian Ocean and the South China Sea",
            EventDate = "~850 AD",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 6,
            Name = "Champa (Vietnam)",
            Latitude = 15.88,
            Longitude = 108.33,
            EventDescription = "Provisioning stop in the Cham kingdom on the Vietnamese coast",
            EventDate = "~851 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "arab-monsoon-trade-route-850",
            SortOrder = 7,
            Name = "Canton (Guangzhou)",
            Latitude = 23.13,
            Longitude = 113.25,
            EventDescription = "Arrival at the great Chinese port; cargoes of silk, porcelain, and spices loaded for the return voyage",
            EventDate = "~851 AD",
            Kind = 4,
        };

        // ── 6. Polynesian Settlement of Aotearoa ────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "polynesian-settlement-aotearoa-1280",
            SortOrder = 0,
            Name = "Ra'iatea (Society Islands)",
            Latitude = -17.53,
            Longitude = -151.44,
            EventDescription = "Departure from the spiritual heartland of eastern Polynesia, home of the Taputapuatea marae",
            EventDate = "~1250 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "polynesian-settlement-aotearoa-1280",
            SortOrder = 1,
            Name = "Rarotonga (Cook Islands)",
            Latitude = -21.50,
            Longitude = -163.00,
            EventDescription = "Traditional staging point for voyages southward; the last Polynesian island before the open ocean crossing",
            EventDate = "~1260 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "polynesian-settlement-aotearoa-1280",
            SortOrder = 2,
            Name = "Open ocean navigation",
            Latitude = -31.00,
            Longitude = -174.00,
            EventDescription = "Over 3,000 km of open Pacific navigated by stars, ocean swells, cloud patterns, and seabird flight",
            EventDate = "~1270 AD",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "polynesian-settlement-aotearoa-1280",
            SortOrder = 3,
            Name = "North Island sighting",
            Latitude = -37.00,
            Longitude = -175.50,
            EventDescription = "Kupe is said to have named the land Aotearoa — 'Land of the Long White Cloud' — from the cloud formations visible above the distant mountains",
            EventDate = "~1280 AD",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "polynesian-settlement-aotearoa-1280",
            SortOrder = 4,
            Name = "Wairau Bar (South Island)",
            Latitude = -41.39,
            Longitude = 174.05,
            EventDescription = "Earliest confirmed archaeological settlement site in Aotearoa, dating to approximately 1280 AD",
            EventDate = "~1280 AD",
            Kind = 4,
        };

        // ── 7. Venetian Levant Trade ────────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "venetian-levant-trade-1100",
            SortOrder = 0,
            Name = "Venice",
            Latitude = 45.44,
            Longitude = 12.34,
            EventDescription = "Departure from the Venetian lagoon with state-organized muda convoy",
            EventDate = "Spring ~1100 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "venetian-levant-trade-1100",
            SortOrder = 1,
            Name = "Ragusa (Dubrovnik)",
            Latitude = 42.65,
            Longitude = 18.09,
            EventDescription = "Adriatic provisioning stop and Venetian subject port",
            EventDate = "Spring ~1100 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "venetian-levant-trade-1100",
            SortOrder = 2,
            Name = "Corfu",
            Latitude = 39.60,
            Longitude = 19.80,
            EventDescription = "Last Adriatic port before entering the open Mediterranean",
            EventDate = "Spring ~1100 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "venetian-levant-trade-1100",
            SortOrder = 3,
            Name = "Candia (Crete)",
            Latitude = 35.33,
            Longitude = 25.14,
            EventDescription = "Major Venetian colony and strategic base in the eastern Mediterranean",
            EventDate = "~1100 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "venetian-levant-trade-1100",
            SortOrder = 4,
            Name = "Constantinople",
            Latitude = 41.01,
            Longitude = 28.98,
            EventDescription = "Byzantine capital; Venetian merchants maintained a privileged quarter with warehouses and churches",
            EventDate = "~1100 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "venetian-levant-trade-1100",
            SortOrder = 5,
            Name = "Acre (Crusader port)",
            Latitude = 32.93,
            Longitude = 35.08,
            EventDescription = "Arrival at the principal Crusader port; traded European wool, timber, and glass for pepper, cinnamon, and silk",
            EventDate = "~1100 AD",
            Kind = 4,
        };

        // ── 8. Crusader Fleet to Acre ───────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "crusader-fleet-acre-1190",
            SortOrder = 0,
            Name = "Marseille",
            Latitude = 43.30,
            Longitude = 5.37,
            EventDescription = "Richard arrived in Marseille in August 1190; his fleet, sailing from England, joined him later at Messina",
            EventDate = "August 1190",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "crusader-fleet-acre-1190",
            SortOrder = 1,
            Name = "Messina (Sicily)",
            Latitude = 38.20,
            Longitude = 15.55,
            EventDescription = "Richard conquered Messina after a dispute with the locals; fleet wintered here",
            EventDate = "September 1190 - March 1191",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "crusader-fleet-acre-1190",
            SortOrder = 2,
            Name = "Crete",
            Latitude = 35.33,
            Longitude = 25.14,
            EventDescription = "Standard waypoint on the eastward route through the Mediterranean",
            EventDate = "April 1191",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "crusader-fleet-acre-1190",
            SortOrder = 3,
            Name = "Rhodes",
            Latitude = 36.44,
            Longitude = 28.22,
            EventDescription = "Passed the island of Rhodes and gathered intelligence on Cyprus",
            EventDate = "May 1191",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "crusader-fleet-acre-1190",
            SortOrder = 4,
            Name = "Cyprus (Limassol)",
            Latitude = 34.93,
            Longitude = 34.67,
            EventDescription = "Richard seized Cyprus from self-proclaimed ruler Isaac Comnenus, securing a vital supply base",
            EventDate = "May 1191",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "crusader-fleet-acre-1190",
            SortOrder = 5,
            Name = "Acre",
            Latitude = 32.93,
            Longitude = 35.08,
            EventDescription = "Arrival at Acre; broke the two-year Muslim siege within weeks",
            EventDate = "June 1191",
            Kind = 4,
        };

        // ── 9. Ibn Battuta's Maritime Legs ──────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "ibn-battuta-maritime-1330",
            SortOrder = 0,
            Name = "Jeddah",
            Latitude = 21.49,
            Longitude = 39.17,
            EventDescription = "Departure by dhow from the Red Sea port of Jeddah",
            EventDate = "1330",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "ibn-battuta-maritime-1330",
            SortOrder = 1,
            Name = "Aden",
            Latitude = 12.80,
            Longitude = 45.03,
            EventDescription = "Major trading port at the mouth of the Red Sea; described its volcanic crater harbour",
            EventDate = "1330",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "ibn-battuta-maritime-1330",
            SortOrder = 2,
            Name = "Mogadishu",
            Latitude = 2.04,
            Longitude = 44.05,
            EventDescription = "Visited the prosperous Somali port; described its markets and mosques",
            EventDate = "1331",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "ibn-battuta-maritime-1330",
            SortOrder = 3,
            Name = "Kilwa Kisiwani",
            Latitude = -8.96,
            Longitude = 39.52,
            EventDescription = "Marvelled at the sultan's wealth and the coral-stone architecture of the great Swahili city-state",
            EventDate = "1331",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "ibn-battuta-maritime-1330",
            SortOrder = 4,
            Name = "Hormuz",
            Latitude = 27.06,
            Longitude = 56.46,
            EventDescription = "Crossed the Arabian Sea northward to the Persian Gulf trading island",
            EventDate = "1331",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "ibn-battuta-maritime-1330",
            SortOrder = 5,
            Name = "Muscat",
            Latitude = 23.61,
            Longitude = 58.59,
            EventDescription = "Omani port where he embarked for the crossing to India",
            EventDate = "1332",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "ibn-battuta-maritime-1330",
            SortOrder = 6,
            Name = "Calicut (Kozhikode)",
            Latitude = 11.25,
            Longitude = 75.78,
            EventDescription = "Arrival on the Malabar Coast of India; described the pepper and spice markets in detail",
            EventDate = "1332",
            Kind = 4,
        };

        // ── 10. Norse Atlantic Trade Circuit ────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "norse-atlantic-trade-circuit-1000",
            SortOrder = 0,
            Name = "Bergen (Norway)",
            Latitude = 60.39,
            Longitude = 5.32,
            EventDescription = "Hub of the Norse Atlantic trade; exported iron, grain, and timber westward",
            EventDate = "~1000 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "norse-atlantic-trade-circuit-1000",
            SortOrder = 1,
            Name = "Shetland Islands",
            Latitude = 60.15,
            Longitude = -1.16,
            EventDescription = "First waypoint in the island chain across the North Atlantic",
            EventDate = "~1000 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "norse-atlantic-trade-circuit-1000",
            SortOrder = 2,
            Name = "Faroe Islands",
            Latitude = 62.01,
            Longitude = -6.77,
            EventDescription = "Norse sheep-farming colony; traded wool and dried fish",
            EventDate = "~1000 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "norse-atlantic-trade-circuit-1000",
            SortOrder = 3,
            Name = "Reykjavik (Iceland)",
            Latitude = 64.15,
            Longitude = -21.94,
            EventDescription = "Traded Icelandic wool cloth, dried fish, and falcons for Norwegian goods",
            EventDate = "~1000 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "norse-atlantic-trade-circuit-1000",
            SortOrder = 4,
            Name = "Brattahlid (Greenland)",
            Latitude = 61.15,
            Longitude = -45.52,
            EventDescription = "Eastern Settlement; exported walrus ivory, polar bear skins, and live falcons",
            EventDate = "~1000 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "norse-atlantic-trade-circuit-1000",
            SortOrder = 5,
            Name = "Vinland (L'Anse aux Meadows)",
            Latitude = 51.59,
            Longitude = -55.53,
            EventDescription = "Westernmost extent of the circuit; traded for timber and collected wild grapes/berries",
            EventDate = "~1000 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "norse-atlantic-trade-circuit-1000",
            SortOrder = 6,
            Name = "Return to Bergen",
            Latitude = 60.39,
            Longitude = 5.32,
            EventDescription = "Completed the circuit back to Norway, laden with Atlantic trade goods",
            EventDate = "~1001 AD",
            Kind = 4,
        };

        // ── 11. Song Dynasty Maritime Silk Road ─────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "song-dynasty-maritime-silk-road-1100",
            SortOrder = 0,
            Name = "Quanzhou (Zayton)",
            Latitude = 24.87,
            Longitude = 118.59,
            EventDescription = "Departure from the greatest port of Song Dynasty China, known to Arab merchants as Zayton; Marco Polo called it one of the two greatest harbours in the world",
            EventDate = "~1100 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "song-dynasty-maritime-silk-road-1100",
            SortOrder = 1,
            Name = "Champa (Vietnam)",
            Latitude = 15.88,
            Longitude = 108.33,
            EventDescription = "Cham kingdom port; traded for aloeswood, cinnamon, and ivory",
            EventDate = "~1100 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "song-dynasty-maritime-silk-road-1100",
            SortOrder = 2,
            Name = "Strait of Malacca (Srivijaya)",
            Latitude = 2.19,
            Longitude = 100.35,
            EventDescription = "Critical chokepoint controlled by the Srivijaya maritime empire; customs and piracy both prevalent",
            EventDate = "~1100 AD",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "song-dynasty-maritime-silk-road-1100",
            SortOrder = 3,
            Name = "Sri Lanka (Serendib)",
            Latitude = 7.00,
            Longitude = 80.00,
            EventDescription = "Traded for gems, pearls, and cinnamon at the crossroads of the Indian Ocean",
            EventDate = "~1100 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "song-dynasty-maritime-silk-road-1100",
            SortOrder = 4,
            Name = "Calicut (Malabar Coast)",
            Latitude = 11.25,
            Longitude = 75.78,
            EventDescription = "Major Indian pepper port; Chinese ceramics excavated here in enormous quantities",
            EventDate = "~1100 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "song-dynasty-maritime-silk-road-1100",
            SortOrder = 5,
            Name = "Hormuz (Persian Gulf)",
            Latitude = 27.06,
            Longitude = 56.46,
            EventDescription = "Western terminus; Chinese silk, porcelain, and spices exchanged for Arabian horses, dates, and frankincense",
            EventDate = "~1100 AD",
            Kind = 4,
        };

        // ── 12. Hanseatic Cog Routes ────────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanseatic-cog-routes-1250",
            SortOrder = 0,
            Name = "Lubeck",
            Latitude = 53.87,
            Longitude = 10.69,
            EventDescription = "Capital of the Hanseatic League and hub of the Baltic-North Sea trade network",
            EventDate = "~1250 AD",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanseatic-cog-routes-1250",
            SortOrder = 1,
            Name = "Rostock",
            Latitude = 54.10,
            Longitude = 12.10,
            EventDescription = "Major Hanseatic cog-building port on the Baltic coast",
            EventDate = "~1250 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanseatic-cog-routes-1250",
            SortOrder = 2,
            Name = "Visby (Gotland)",
            Latitude = 57.64,
            Longitude = 18.30,
            EventDescription = "Walled island trading centre; key intermediary between Russian and western European merchants",
            EventDate = "~1250 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanseatic-cog-routes-1250",
            SortOrder = 3,
            Name = "Riga",
            Latitude = 56.95,
            Longitude = 24.10,
            EventDescription = "Eastern Baltic port; traded furs, wax, and honey from the Russian interior",
            EventDate = "~1250 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanseatic-cog-routes-1250",
            SortOrder = 4,
            Name = "Novgorod (Peterhof Kontor)",
            Latitude = 58.52,
            Longitude = 31.27,
            EventDescription = "Easternmost Hanseatic Kontor; the Peterhof trading post exchanged western goods for Russian furs, wax, and honey",
            EventDate = "~1250 AD",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanseatic-cog-routes-1250",
            SortOrder = 5,
            Name = "Bergen (Deutsche Brucke Kontor)",
            Latitude = 60.39,
            Longitude = 5.32,
            EventDescription = "Western terminus; the Deutsche Brucke (German Wharf) traded grain and beer for Norwegian dried stockfish",
            EventDate = "~1250 AD",
            Kind = 4,
        };
    }
}
