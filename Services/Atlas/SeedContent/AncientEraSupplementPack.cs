using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Supplement to the Ancient Era pack: additional voyages and ports
/// covering Nearchus' return from India, the Battle of Actium,
/// Periplus-era Red Sea trade, Greek colonization of Magna Graecia,
/// Polynesian expansion to the Marquesas, the Argonaut route through
/// the Black Sea, Roman exploration of Taprobane (Sri Lanka), and
/// Hannibal's naval crossing from Carthage to Iberia.
///
/// Adds 8 new voyages and 10 new ports that do not overlap with
/// existing content in AncientEraHistoryPack or HistoryAtlasContentPack.
///
/// Coordinates verified against Pleiades (pleiades.stoa.org),
/// Barrington Atlas, and Wikipedia geographic data. GeoJSON tracks
/// use [longitude, latitude] per the GeoJSON specification (RFC 7946).
/// </summary>
public class AncientEraSupplementPack : IAtlasContentPack
{
    public string PackId => "96a-ancient-supplement";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 10 ports supplementing the Ancient Era

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── Greek colonial ports ────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "byzantium-pre-constantine",
            Name = "Byzantium (pre-Constantinople), Turkey",
            Latitude = 41.01,
            Longitude = 28.98,
            EraStartYear = -667,
            EraEndYear = 330,
            Summary = "Founded by Megarian colonists around 667 BC on the European shore of the Bosporus, Byzantium commanded the narrow strait linking the Black Sea grain trade to the Mediterranean. Every ship carrying Scythian wheat, Colchian timber, or Pontic salt fish had to pass beneath its walls and pay toll. The city's strategic position made it a prize fought over by Persians, Athenians, and Spartans before Constantine refounded it as his imperial capital in 330 AD.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "tarentum-magna-graecia",
            Name = "Tarentum (Taranto), Italy",
            Latitude = 40.47,
            Longitude = 17.24,
            EraStartYear = -706,
            EraEndYear = -209,
            Summary = "The only Spartan colony, founded in 706 BC in the instep of the Italian boot. Tarentum's double harbour — the Mare Grande facing the open sea and the Mare Piccolo forming a sheltered inner basin — made it the dominant naval power of Magna Graecia. Its fleet controlled the sea lanes of the Ionian Sea and its murex-purple dyeworks rivalled those of Tyre. The city's wealth in wool, pottery, and shellfish dye drew the envy of Rome, leading to the Pyrrhic War and eventual Roman conquest in 272 BC.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cumae-first-greek-west",
            Name = "Cumae, Italy",
            Latitude = 40.85,
            Longitude = 14.05,
            EraStartYear = -750,
            EraEndYear = -400,
            Summary = "Traditionally the oldest Greek colony in the western Mediterranean, established by Euboean settlers from Chalcis and Eretria around 750 BC on the volcanic coast north of the Bay of Naples. Cumae served as the beachhead for Greek civilization in Italy, spreading the alphabet to the Etruscans and Romans. Its acropolis overlooked the harbour from which colonists departed to found Neapolis (Naples), Zancle (Messina), and other settlements that transformed southern Italy into a Greek-speaking world.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "sinope-black-sea",
            Name = "Sinope, Turkey (Black Sea)",
            Latitude = 42.03,
            Longitude = 35.15,
            EraStartYear = -631,
            EraEndYear = -70,
            Summary = "The greatest Greek emporium on the Black Sea coast, founded by Milesian colonists around 631 BC on a defensible promontory jutting into the sea. Sinope controlled the Black Sea shipping lanes and grew wealthy on the trade in Pontic iron, timber, and preserved fish. It was the birthplace of the Cynic philosopher Diogenes and the capital of the Pontic kingdom under Mithridates VI, whose pirate fleets and mercantile navy challenged Roman supremacy in the eastern Mediterranean.",
            CreatedDate = now,
        };

        // ── Indian Ocean and Red Sea ports ──────────────────────────

        yield return new HistoricalPort
        {
            Slug = "barbarikon-indus-delta",
            Name = "Barbarikon (Indus Delta), Pakistan",
            Latitude = 24.75,
            Longitude = 67.50,
            EraStartYear = -200,
            EraEndYear = 300,
            Summary = "The principal port of the Indo-Scythian kingdom at the mouth of the Indus River, described in detail by the Periplus of the Erythraean Sea around 50 AD. Barbarikon received Roman ships carrying wine, coral, frankincense, and gold coin, exchanging them for costus root, bdellium, lycium, nard, turquoise, lapis lazuli, Chinese silk, and indigo. It was governed by Parthian vassal kings and served as the western terminus of overland routes connecting Central Asia to the sea.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "taprobane-mantai",
            Name = "Mantai (Taprobane), Sri Lanka",
            Latitude = 8.87,
            Longitude = 79.93,
            EraStartYear = -300,
            EraEndYear = 500,
            Summary = "The ancient port of Mantota on the northwestern coast of Sri Lanka, the island the Greeks and Romans knew as Taprobane. Pliny records that a Roman freedman blown off course during the reign of Claudius reached Taprobane and returned with ambassadors to Rome. Mantai sat at the crossroads of east-west maritime trade, where ships from the Red Sea exchanged Mediterranean goods for gems, pearls, cinnamon, and Chinese silk before continuing east to the Bay of Bengal and beyond.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "kane-frankincense-port",
            Name = "Kane (Qana), Yemen",
            Latitude = 14.02,
            Longitude = 48.52,
            EraStartYear = -300,
            EraEndYear = 500,
            Summary = "The great frankincense-exporting port on the southern Arabian coast, identified in the Periplus of the Erythraean Sea as a key waypoint between Egypt and India. Kane received incense brought overland from the Hadramawt groves and loaded it onto ships bound for Berenice and Myos Hormos. Roman, Indian, and Arabian vessels crowded its harbour, and its warehouses stored pepper, silk, and tortoiseshell transshipped from India alongside the local aromatics that perfumed temples from Rome to Chang'an.",
            CreatedDate = now,
        };

        // ── Western Mediterranean ───────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "emporion-greek-iberia",
            Name = "Emporion (Empuries), Spain",
            Latitude = 42.13,
            Longitude = 3.12,
            EraStartYear = -575,
            EraEndYear = -100,
            Summary = "Founded by Phocaean Greeks from Massalia around 575 BC on the Catalan coast, Emporion was the principal Greek trading post on the Iberian Peninsula. Its name literally means 'trading place' in Greek. The town's harbour served as the gateway through which Greek wine, olive oil, and pottery reached Iberian and Celtic communities inland, while Iberian silver, esparto grass, and salt fish flowed back to the Mediterranean world. Gnaeus Cornelius Scipio Calvus landed here in 218 BC with Roman troops to open the Spanish front of the Second Punic War.",
            CreatedDate = now,
        };

        // ── Nile and Red Sea corridor ───────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "coptos-desert-gateway",
            Name = "Coptos (Qift), Egypt",
            Latitude = 25.99,
            Longitude = 32.81,
            EraStartYear = -300,
            EraEndYear = 400,
            Summary = "The critical Nile-side transshipment point where goods from the Mediterranean world were unloaded from river barges and loaded onto camel caravans for the five-day desert crossing to the Red Sea ports of Myos Hormos and Berenice. Coptos' position at the closest point of the Nile bend to the Red Sea made it the indispensable inland node of the Roman-Indian trade. Inscriptions record the taxes, water stations, and armed escorts that Roman authorities organized along the desert road from Coptos to keep this vital artery of commerce open.",
            CreatedDate = now,
        };

        // ── Polynesian expansion ────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "nuku-hiva-early-polynesian",
            Name = "Nuku Hiva (Early Polynesian Settlement), Marquesas",
            Latitude = -8.87,
            Longitude = -140.10,
            EraStartYear = 900,
            EraEndYear = 1300,
            Summary = "The Marquesas Islands, with Nuku Hiva as the largest, were among the first islands of eastern Polynesia settled by voyagers expanding from western Polynesia. High-precision radiocarbon dating has revised earlier estimates dramatically: current archaeological consensus places initial settlement between roughly 900 and 1100 AD, several centuries later than once believed. These remote volcanic islands, over 1,000 miles from the nearest inhabited land, required extraordinary open-ocean navigation to reach. The Marquesan settlements served as the critical stepping-stone from which later voyagers launched the final great expansions to Hawai'i to the north and Rapa Nui to the southeast between approximately 1190 and 1290 AD, completing the Polynesian Triangle.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 8 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Nearchus' Fleet: Indus to Persian Gulf (~325 BC) ─────
        yield return new FamousVoyage
        {
            Slug = "nearchus-indus-to-susa",
            Title = "Nearchus' Fleet from the Indus to the Persian Gulf",
            StartYear = -325,
            EndYear = -324,
            PersonName = "Nearchus of Crete",
            VesselName = "Macedonian fleet (~100 galleys and transports)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[67.50,24.75],[66.70,24.85],[65.00,25.20],[63.00,25.30],[61.00,25.50],[58.50,25.30],[57.00,25.60],[56.30,26.20],[55.00,26.50],[53.80,26.70],[52.00,27.00],[50.50,27.50],[49.00,29.00],[48.40,30.50]]}",
            Summary = "After Alexander the Great's Indian campaign, his admiral Nearchus was tasked with sailing the Macedonian fleet from the mouth of the Indus River along the desolate Makran coast to the head of the Persian Gulf, a voyage of roughly 1,300 miles through largely unknown waters. Departing in October 325 BC to catch the retreating northeast monsoon, the fleet of around 100 vessels hugged the barren coastline of Gedrosia (modern Balochistan), suffering chronic shortages of food and fresh water. Nearchus' detailed logbook, preserved by the historian Arrian, constitutes the first systematic coastal survey of the Arabian Sea and remains an invaluable source for the geography and ethnography of the region in antiquity.",
            CreatedDate = now,
        };

        // ── 2. Battle of Actium Fleet Movements (~31 BC) ────────────
        yield return new FamousVoyage
        {
            Slug = "actium-fleet-movements",
            Title = "The Actium Campaign: Octavian versus Antony and Cleopatra",
            StartYear = -31,
            EndYear = -30,
            PersonName = "Marcus Agrippa (commanding Octavian's fleet)",
            VesselName = "Roman quinqueremes and liburnians",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[12.29,41.76],[15.29,37.08],[18.50,37.00],[20.72,38.83],[20.49,38.95],[20.49,38.95],[21.00,37.80],[23.65,37.94],[26.00,35.00],[29.92,31.20]]}",
            Summary = "The naval campaign that decided the fate of the Roman Republic culminated on 2 September 31 BC at the Battle of Actium, fought at the mouth of the Ambracian Gulf in western Greece. Octavian's fleet of agile Liburnian warships, commanded by the brilliant Marcus Agrippa, blockaded the larger but disease-weakened fleet of Mark Antony and Cleopatra VII. When Cleopatra's reserve squadron of sixty Egyptian ships hoisted sail and passed through a gap in the battle line to flee south, Antony abandoned his fleet to follow her, effectively conceding naval supremacy of the Mediterranean to Octavian. The victorious pursuit continued to Alexandria, where both Antony and Cleopatra took their own lives the following year, leaving Octavian as the undisputed master of the Roman world.",
            CreatedDate = now,
        };

        // ── 3. Periplus Trade Route: Red Sea to India (~50 AD) ──────
        yield return new FamousVoyage
        {
            Slug = "periplus-erythraean-sea-trade",
            Title = "The Periplus Route: Roman Trade to India and East Africa",
            StartYear = 40,
            EndYear = 70,
            PersonName = "Anonymous Greek-Egyptian merchant",
            VesselName = "Roman-Egyptian merchant vessels",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[35.47,23.91],[34.28,26.10],[38.50,18.00],[39.66,15.26],[43.15,11.59],[45.02,12.78],[48.52,14.02],[53.00,16.50],[58.00,18.00],[62.00,20.00],[67.50,24.75],[72.85,19.07],[76.21,10.16],[79.93,8.87]]}",
            Summary = "The Periplus of the Erythraean Sea, written around 40-70 AD by an anonymous Greek-speaking merchant based in Roman Egypt, documents the most detailed ancient account of Indian Ocean trade routes. The text describes a clockwise circuit from Berenice or Myos Hormos on the Egyptian Red Sea coast, south along the African shore to the Horn of Africa, then east across the Arabian Sea to the ports of western India. The merchant catalogues the imports and exports of every port — frankincense from Kane, pepper from Muziris, gems from Taprobane, and Chinese silk arriving overland — providing an invaluable snapshot of the global trading system that connected Rome, East Africa, Arabia, India, and China two millennia ago.",
            CreatedDate = now,
        };

        // ── 4. Roman Expedition to Taprobane (~50 AD) ───────────────
        yield return new FamousVoyage
        {
            Slug = "roman-expedition-taprobane",
            Title = "Roman Voyage to Taprobane (Sri Lanka)",
            StartYear = 45,
            EndYear = 50,
            PersonName = "Annius Plocamus' freedman (unnamed)",
            VesselName = "Roman merchant vessel",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[35.47,23.91],[40.00,15.00],[43.50,12.60],[48.52,14.02],[56.00,20.00],[62.00,22.00],[67.50,24.75],[72.85,19.07],[76.21,10.16],[79.93,8.87],[79.93,8.87],[79.84,7.00],[80.23,6.03]]}",
            Summary = "Pliny the Elder records that during the reign of Emperor Claudius (41-54 AD), a freedman of the tax-farmer Annius Plocamus was blown off course while sailing around Arabia and, after fifteen days of storm-driven passage, made landfall on Taprobane (Sri Lanka). The freedman spent six months on the island, learning its geography and trade goods, before returning to Rome accompanied by four Sinhalese ambassadors who marvelled at the wealth of the Roman capital. This accidental voyage opened direct Roman contact with Sri Lanka and provided the detailed geographical information about the island that Pliny incorporated into his Natural History, including the remarkable observation that Sinhalese merchants could see the stars of both the Great Bear and the Southern Cross from their homeland.",
            CreatedDate = now,
        };

        // ── 5. Greek Colonization of Sicily/Magna Graecia (~750 BC) ─
        yield return new FamousVoyage
        {
            Slug = "greek-colonization-magna-graecia",
            Title = "Greek Colonization of Sicily and Magna Graecia",
            StartYear = -750,
            EndYear = -600,
            PersonName = "Euboean, Corinthian, and Spartan colonists",
            VesselName = "Greek pentekonters and merchant galleys",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[23.60,38.47],[23.65,37.94],[22.88,37.91],[21.73,36.80],[20.72,38.83],[18.50,37.00],[15.65,38.19],[15.29,37.08],[14.05,40.85],[14.27,40.85],[17.24,40.47]]}",
            Summary = "Beginning around 750 BC, waves of Greek colonists sailed westward across the Ionian Sea in one of the greatest seaborne migrations of the ancient world. Euboean settlers from Chalcis founded Cumae on the Bay of Naples and Naxos on the Sicilian coast; Corinthians established Syracuse, which grew to rival Athens in size and wealth; Spartans planted Tarentum in the heel of Italy. Over a century and a half, dozens of colonies transformed southern Italy and Sicily into Magna Graecia — 'Greater Greece' — a network of independent city-states whose combined population may have exceeded that of the Greek homeland. These colonies dominated western Mediterranean trade, introduced the Greek alphabet to the Italian peninsula, and laid the cultural foundations upon which Roman civilization would later build.",
            CreatedDate = now,
        };

        // ── 6. Polynesian Expansion to the Marquesas (~300 AD) ──────
        yield return new FamousVoyage
        {
            Slug = "polynesian-expansion-marquesas",
            Title = "Polynesian Expansion to the Marquesas Islands",
            StartYear = 900,
            EndYear = 1100,
            PersonName = "Polynesian navigators (oral tradition)",
            VesselName = "Double-hulled voyaging canoes (vaka hourua)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-171.75,-13.92],[-168.00,-14.50],[-163.00,-15.00],[-158.00,-14.00],[-154.00,-12.50],[-150.00,-11.00],[-147.00,-10.00],[-143.00,-9.50],[-140.10,-8.87]]}",
            Summary = "High-precision radiocarbon dating has substantially revised the chronology of eastern Polynesian settlement. Current evidence places the colonisation of the Marquesas Islands between roughly 900 and 1100 AD — several centuries later than early radiocarbon estimates suggested. Polynesian voyagers departed western Polynesia on one of the most daring open-ocean crossings in human history: a roughly 2,000-mile eastward passage against the prevailing trade winds and current. Navigation relied entirely on reading stars, ocean swells, cloud formations, phosphorescent marine life, and the flight patterns of migratory birds. The settlement of the Marquesas was a pivotal moment in human migration — these isolated volcanic islands became the staging ground from which later Polynesian voyagers launched the final great expansions northward to Hawai'i and southeastward to Rapa Nui (Easter Island) between approximately 1190 and 1290 AD, completing the settlement of the largest cultural area on Earth.",
            CreatedDate = now,
        };

        // ── 7. The Argonaut Route: Black Sea Trade (~1200 BC) ────────
        yield return new FamousVoyage
        {
            Slug = "argonaut-route-black-sea",
            Title = "The Argonaut Route: Greek Trade to Colchis",
            StartYear = -1200,
            EndYear = -700,
            PersonName = "Mythological: Jason and the Argonauts (representing Mycenaean/Archaic Greek traders)",
            VesselName = "Argo (mythological; representing early Greek pentekonters)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[22.87,39.36],[23.65,37.94],[24.94,37.72],[26.04,39.96],[29.00,41.00],[28.98,41.01],[30.00,41.20],[33.00,42.00],[35.15,42.03],[38.00,41.50],[40.00,41.60],[41.63,42.16],[41.63,42.16],[38.00,41.50],[35.15,42.03],[30.00,41.20],[28.98,41.01],[26.04,39.96],[23.65,37.94],[22.87,39.36]]}",
            Summary = "The myth of Jason and the Argonauts sailing to Colchis to retrieve the Golden Fleece encodes the memory of real Mycenaean and early Greek trading voyages through the Hellespont and across the Black Sea to the gold-rich kingdom of Colchis in modern Georgia. The route from Iolcos in Thessaly through the treacherous narrows of the Bosporus to the eastern Black Sea coast was one of the most important trade corridors of the Bronze and early Iron Ages, carrying gold, timber, beeswax, and slaves westward to Greek markets. Archaeological finds of Mycenaean pottery along the Black Sea coast confirm that Greek sailors were navigating these waters centuries before the historical colonization of the region by Milesian traders in the seventh century BC.",
            CreatedDate = now,
        };

        // ── 8. Hannibal's Naval Crossing from Carthage (~218 BC) ────
        yield return new FamousVoyage
        {
            Slug = "hannibal-naval-crossing-iberia",
            Title = "Hannibal's Naval Operations: Carthage to Iberia",
            StartYear = -218,
            EndYear = -218,
            PersonName = "Hannibal Barca",
            VesselName = "Carthaginian war galleys and transports",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[10.32,36.85],[9.50,37.00],[8.00,37.30],[5.00,37.00],[3.00,37.50],[1.50,38.00],[0.50,38.50],[-0.30,38.00],[-0.99,37.60],[-0.30,38.00],[1.00,39.00],[2.92,39.55],[3.50,39.80],[2.92,39.55],[1.00,39.00],[-0.30,38.00],[-0.99,37.60]]}",
            Summary = "Before his legendary march over the Alps, Hannibal Barca relied on Carthaginian naval supremacy to secure the western Mediterranean and supply his invasion of Italy. In 218 BC, Carthaginian fleets transported troops, war elephants, and vast quantities of materiel from the North African capital to the Iberian base at Carthago Nova (Cartagena), maintaining the sea lanes that fed the Barcid military machine in Spain. Hannibal dispatched his brother Hasdrubal's fleet to patrol the African coast while sending additional squadrons to garrison the Balearic Islands and watch the Strait of Messina. Though Hannibal ultimately chose the overland Alpine route to surprise Rome, his careful naval preparations ensured that his rear was secured and that Carthage could reinforce and resupply his campaign by sea throughout the long years of the Second Punic War.",
            CreatedDate = now,
        };
    }
}
