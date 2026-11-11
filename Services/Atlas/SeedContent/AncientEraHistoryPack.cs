using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Ancient Era history pack (-1500 to 500 AD): 22 historical ports and
/// 8 famous voyages spanning Egyptian, Phoenician, Greek, Roman,
/// Polynesian, and Asian maritime activity.
///
/// Coordinates verified against Pleiades (pleiades.stoa.org),
/// latlong.net, and Wikipedia geographic data.  GeoJSON tracks use
/// [longitude, latitude] per the GeoJSON specification (RFC 7946).
/// </summary>
public class AncientEraHistoryPack : IAtlasContentPack
{
    public string PackId => "96-ancient-era";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 22 ports across the Ancient Era

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── Egyptian ports ─────────────────────────���────────────────

        yield return new HistoricalPort
        {
            Slug = "memphis-egypt",
            Name = "Memphis, Egypt",
            Latitude = 29.85,
            Longitude = 31.25,
            EraStartYear = -2500,
            EraEndYear = -300,
            Summary = "Capital of the Old Kingdom and the administrative heart of Egypt for over two millennia. Situated at the apex of the Nile Delta near modern Mit Rahina, Memphis controlled the river trade that connected Upper Egypt's granite quarries and gold mines with the Mediterranean. Its harbour served as the departure point for Nile expeditions south to Nubia and overland caravans east to the Red Sea.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "thebes-luxor-egypt",
            Name = "Thebes (Luxor), Egypt",
            Latitude = 25.70,
            Longitude = 32.64,
            EraStartYear = -2000,
            EraEndYear = -300,
            Summary = "The religious capital of New Kingdom Egypt and the greatest temple-building city of the ancient world. Thebes' Nile quays received stone barges from Aswan, cedar timber from Byblos, and incense from Punt. The massive construction projects at Karnak and Luxor temples drove a logistics network that stretched from Lebanon to Somalia.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "byblos-lebanon",
            Name = "Byblos, Lebanon",
            Latitude = 34.12,
            Longitude = 35.65,
            EraStartYear = -3000,
            EraEndYear = -300,
            Summary = "One of the oldest continuously inhabited cities in the world and Egypt's primary source of Lebanese cedar. Byblos' harbour exported the timber that built Egyptian ships and temple roofs from the third millennium BC onward. The city gave its name to the Greek word for book (biblos) because of the papyrus trade that passed through its docks.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "berenice-red-sea",
            Name = "Berenice Troglodytica, Egypt",
            Latitude = 23.91,
            Longitude = 35.47,
            EraStartYear = -275,
            EraEndYear = 500,
            Summary = "Founded by Ptolemy II in 275 BC on the western shore of the Red Sea, Berenice was the critical staging point for Greco-Roman trade with India and East Africa. Cargoes of Mediterranean wine, olive oil, and glassware were trans-shipped here onto monsoon-riding vessels bound for the Malabar Coast, returning laden with pepper, cinnamon, and Chinese silk.",
            CreatedDate = now,
        };

        // ── Phoenician ports ────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "sidon-lebanon",
            Name = "Sidon, Lebanon",
            Latitude = 33.56,
            Longitude = 35.38,
            EraStartYear = -1500,
            EraEndYear = -300,
            Summary = "One of the great Phoenician mother-cities and a centre of glass manufacture and purple dye production. Sidonian artisans are credited with inventing glassblowing in the first century BC, a revolutionary technique that transformed glass from a rare luxury into an everyday material across the Roman world. The master glassblower Ennion of Sidon, active around 1-50 AD, was the first known maker of decorated mould-blown glass, and his signed vessels have been found from Italy to the Black Sea. Sidon's murex-derived purple dye was so valuable that it became synonymous with royalty across the ancient Mediterranean, and Homer called the Sidonians the finest craftsmen of the age.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "cadiz-gades",
            Name = "Cadiz (Gades), Spain",
            Latitude = 36.53,
            Longitude = -6.29,
            EraStartYear = -1100,
            EraEndYear = 200,
            Summary = "Founded by Phoenician traders around 1100 BC, Cadiz (ancient Gades) was the westernmost outpost of the Mediterranean trading world. Located beyond the Pillars of Hercules, it served as the gateway to Atlantic tin and amber routes reaching Britain and the Baltic. Its temple of Melqart attracted pilgrims and merchants from across the Phoenician diaspora.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "leptis-magna-punic",
            Name = "Leptis Magna (Punic era), Libya",
            Latitude = 32.64,
            Longitude = 14.30,
            EraStartYear = -600,
            EraEndYear = -100,
            Summary = "Originally a Phoenician trading post on the Libyan coast, Leptis Magna grew under Carthaginian influence into a prosperous emporium. Its natural harbour at the mouth of the Wadi Lebda sheltered merchant galleys trading olive oil, ivory, and exotic animals from the African interior with markets across the Mediterranean.",
            CreatedDate = now,
        };

        // ── Greek ports ─────────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "corinth-greece",
            Name = "Corinth, Greece",
            Latitude = 37.91,
            Longitude = 22.88,
            EraStartYear = -800,
            EraEndYear = -146,
            Summary = "Commanding the narrow isthmus between the Saronic and Corinthian gulfs, Corinth controlled east-west trade across Greece. Its diolkos — a stone trackway built around 600 BC for dragging ships overland — allowed vessels to avoid the dangerous voyage around the Peloponnese. According to Thucydides, Corinth was the first city on the Greek mainland to adopt the trireme around 700 BC, and the Corinthian shipwright Ameinocles built four such ships for the Samians. The city's distinctive pottery dominated Mediterranean export markets from the late eighth through the mid-sixth century BC.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "syracuse-sicily",
            Name = "Syracuse, Sicily",
            Latitude = 37.08,
            Longitude = 15.29,
            EraStartYear = -733,
            EraEndYear = -212,
            Summary = "Syracuse was the largest and wealthiest Greek city in the western Mediterranean. Its Great Harbour sheltered the fleet that destroyed the Athenian expedition in 413 BC, the most catastrophic naval defeat in Greek history. Archimedes designed the city's famous defensive engines — including the legendary burning mirrors — during the Roman siege that ended the city's independence in 212 BC.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "massalia-marseille",
            Name = "Massalia (Marseille), France",
            Latitude = 43.30,
            Longitude = 5.37,
            EraStartYear = -600,
            EraEndYear = 400,
            Summary = "Founded around 600 BC by Phocaean Greeks from the Ionian coast, Massalia was the first major Greek colony in the western Mediterranean. According to the founding legend preserved by Justin, the Phocaean leader Protis married Gyptis, daughter of the Ligurian king Nannus, sealing the alliance that secured the colony's site on the Lacydon inlet. Massalian merchants traded wine and olive oil for tin from Britain and amber from the Baltic, establishing trade networks that reached far beyond the Mediterranean world. The city produced its own coinage bearing the image of Artemis, became the principal conduit for Greek culture into Celtic Gaul, and was the home port of the explorer Pytheas, who departed on his famous voyage to the Arctic around 325 BC.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "rhodes-greece",
            Name = "Rhodes, Greece",
            Latitude = 36.44,
            Longitude = 28.22,
            EraStartYear = -408,
            EraEndYear = 200,
            Summary = "One of the great naval powers of the Hellenistic world, Rhodes controlled vital sea lanes between the Aegean and the Levant. The Colossus of Rhodes, a bronze statue of the sun god Helios standing approximately 33 metres (70 cubits) tall, was one of the Seven Wonders of the Ancient World until an earthquake toppled it in 226 BC. Rhodian maritime law became the foundation of admiralty law throughout the Roman Empire and beyond.",
            CreatedDate = now,
        };

        // ── Roman ports ─────────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "puteoli-pozzuoli",
            Name = "Puteoli (Pozzuoli), Italy",
            Latitude = 40.84,
            Longitude = 14.09,
            EraStartYear = -200,
            EraEndYear = 400,
            Summary = "Rome's principal deep-water port before the construction of Trajan's hexagonal harbour basin at Portus near Ostia. Puteoli's volcanic concrete moles — made with local pozzolana ash that sets underwater, the first use of hydraulic cement in harbour construction — sheltered the enormous Alexandrian grain ships that fed Rome. Some of these grain carriers were among the largest wooden vessels of the ancient world, with the Isis reaching an estimated 55 metres in length. The apostle Paul landed here in 61 AD on his voyage to Rome (Acts 28:13), and Seneca described the excitement when the Alexandrian fleet was sighted from shore.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "caesarea-maritima",
            Name = "Caesarea Maritima, Israel",
            Latitude = 32.50,
            Longitude = 34.89,
            EraStartYear = -22,
            EraEndYear = 640,
            Summary = "King Herod the Great's engineering masterpiece: an artificial deep-water harbour built on the open Levantine coast between 22 and 10 BC using Roman hydraulic concrete. Caesarea's twin breakwaters enclosed a harbour rivalling Piraeus in size, and the city became the administrative capital of Roman Judaea. Underwater archaeology has revealed the concrete caissons Herod's engineers sank to form the moles.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "londinium-roman",
            Name = "Londinium (London), England",
            Latitude = 51.51,
            Longitude = -0.13,
            EraStartYear = 43,
            EraEndYear = 410,
            Summary = "Established shortly after the Roman invasion of Britain in 43 AD, Londinium grew into the largest city in Roman Britain. Its timber wharves along the Thames received grain, wine, olive oil, and pottery from across the Empire. Archaeological excavations near London Bridge have revealed a sophisticated port infrastructure including warehouses, cranes, and a customs house.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "leptis-magna-roman",
            Name = "Leptis Magna (Roman era), Libya",
            Latitude = 32.64,
            Longitude = 14.30,
            EraStartYear = 100,
            EraEndYear = 400,
            Summary = "Under Emperor Septimius Severus, who was born here in 145 AD, Leptis Magna was transformed into one of the most magnificent cities in the Roman Empire. Severus expanded the harbour with a massive new basin and lighthouse, and the city exported olive oil on an industrial scale. Its ruins, including a complete artificial harbour, are among the best-preserved Roman remains in the Mediterranean.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "ravenna-fleet-base",
            Name = "Ravenna, Italy",
            Latitude = 44.42,
            Longitude = 12.20,
            EraStartYear = -27,
            EraEndYear = 476,
            Summary = "Augustus chose Ravenna as the base of the Classis Praetoria — the Roman Adriatic fleet — around 27 BC. The naval base at Classe, three kilometres from the city, could shelter 250 warships and controlled the eastern Mediterranean approaches to Italy. Ravenna later became the capital of the Western Roman Empire in 402 AD, chosen for the protection its surrounding marshes and lagoons afforded.",
            CreatedDate = now,
        };

        // ── Asian ports ─────────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "muziris-pattanam",
            Name = "Muziris (Pattanam), India",
            Latitude = 10.16,
            Longitude = 76.21,
            EraStartYear = -100,
            EraEndYear = 400,
            Summary = "The most important Roman trading terminus on the Malabar Coast of India. Pliny lamented the drain of Roman gold to Muziris for pepper, and the Periplus of the Erythraean Sea describes its bustling market where Greek, Arab, and Indian merchants traded alongside one another. Recent excavations at Pattanam have uncovered Roman amphorae, Mediterranean pottery, and a wharf dating to the first century BC.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "oc-eo-funan",
            Name = "Oc Eo, Vietnam",
            Latitude = 10.23,
            Longitude = 105.16,
            EraStartYear = 100,
            EraEndYear = 600,
            Summary = "Principal port of the Funan kingdom in the Mekong Delta, Oc Eo was a cosmopolitan entrepot linking the trade networks of Rome, India, and China. French archaeologists discovered Roman gold medallions, Persian glass beads, Indian statuary, and Chinese mirrors at the site — evidence of a truly global trading hub two thousand years ago. The 450-hectare site is now a UNESCO tentative listing.",
            CreatedDate = now,
        };

        // ── Polynesian ports ────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "tongatapu-lapita",
            Name = "Tongatapu, Tonga",
            Latitude = -21.21,
            Longitude = -175.15,
            EraStartYear = -900,
            EraEndYear = 500,
            Summary = "One of the earliest Lapita settlements in Polynesia, reached by seafaring migrants from Island Melanesia. Radiocarbon dating of the Nukuleka site on Tongatapu places the earliest settlement around 900-800 BC, with the distinctive dentate-stamped Lapita pottery appearing in the archaeological record from approximately this period. Over thirty Lapita sites have been identified across the Tongan archipelago. From Tonga, Polynesian navigators launched further voyages east to Samoa and eventually to the far-flung islands of the Polynesian Triangle.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "upolu-samoa-lapita",
            Name = "Upolu, Samoa",
            Latitude = -13.92,
            Longitude = -171.75,
            EraStartYear = -800,
            EraEndYear = 500,
            Summary = "Settled by Lapita voyagers around 800 BC, Samoa became the crucible of Polynesian culture. For over a millennium, Samoan navigators refined the star-path wayfinding techniques, double-hulled canoe designs, and oral traditions that would later carry their descendants across thousands of miles of open ocean to Hawai'i, Aotearoa, and Rapa Nui.",
            CreatedDate = now,
        };

        // ── Additional ports ────────────────────────────────────────

        yield return new HistoricalPort
        {
            Slug = "adulis-eritrea",
            Name = "Adulis, Eritrea",
            Latitude = 15.26,
            Longitude = 39.66,
            EraStartYear = -400,
            EraEndYear = 700,
            Summary = "The principal Red Sea port of the Aksumite Empire, Adulis was the gateway through which ivory, gold, emeralds, and exotic animals from the African interior reached the Mediterranean and Indian Ocean markets. The Periplus of the Erythraean Sea describes it as a major entrepot, and archaeological excavations have revealed a cosmopolitan trading city with Roman, Indian, and Arabian artifacts.",
            CreatedDate = now,
        };

        yield return new HistoricalPort
        {
            Slug = "phocaea-ionia",
            Name = "Phocaea, Ionia (Turkey)",
            Latitude = 38.67,
            Longitude = 26.75,
            EraStartYear = -1000,
            EraEndYear = -540,
            Summary = "The most adventurous of the Ionian Greek city-states, Phocaea pioneered long-distance western Mediterranean colonisation. Phocaean mariners founded Massalia (Marseille) around 600 BC and established trading posts across southern France and Spain. Herodotus records that they were the first Greeks to make long sea voyages in pentekonters — fast fifty-oared galleys that gave them the speed and range to chart the Adriatic, Tyrrhenian, and Iberian coasts.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 8 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Hatshepsut's Punt Expedition (~1470 BC) ──────────────
        yield return new FamousVoyage
        {
            Slug = "hatshepsut-punt-expedition",
            Title = "Hatshepsut's Expedition to Punt",
            StartYear = -1470,
            EndYear = -1468,
            PersonName = "Nehsi (expedition leader for Queen Hatshepsut)",
            VesselName = "Five Egyptian sailing vessels",
            DistanceNauticalMiles = 3200,
            CrewSize = 210,
            VesselType = "Egyptian sailing galley",
            VesselDescription = "Flat-bottomed Nile-style vessels adapted for Red Sea coastal sailing, each about 21 metres long with a single square sail and fifteen oars per side.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[32.64,25.70],[33.20,26.10],[33.92,26.55],[34.50,25.80],[35.10,24.90],[35.47,23.91],[36.20,22.50],[37.00,21.00],[37.50,20.00],[38.00,19.00],[38.50,18.00],[39.10,17.00],[39.40,16.00],[39.66,15.26],[40.20,14.50],[40.80,13.80],[41.50,13.00],[42.30,12.30],[43.15,11.59],[43.80,12.00],[44.40,12.40],[45.02,12.78],[44.40,12.40],[43.80,12.00],[43.15,11.59],[42.30,12.30],[41.50,13.00],[40.80,13.80],[40.20,14.50],[39.66,15.26],[39.40,16.00],[39.10,17.00],[38.50,18.00],[38.00,19.00],[37.50,20.00],[37.00,21.00],[36.20,22.50],[35.47,23.91],[35.10,24.90],[34.50,25.80],[33.92,26.55],[33.20,26.10],[32.64,25.70]]}""",
            Summary = "The most famous trading expedition of ancient Egypt, recorded on the walls of Hatshepsut's mortuary temple at Deir el-Bahri. Five ships carrying 210 men sailed from Thebes down the Nile, were portaged overland to the Red Sea at Mersa Gawasis, then hugged the coast south to the Land of Punt (likely modern Eritrea/Somalia). They returned with myrrh trees, ebony, ivory, gold, and exotic animals — treasures that filled the temple precincts at Karnak.",
            CreatedDate = now,
        };

        // ── 2. Phoenician Circumnavigation of Africa (~600 BC) ──────
        yield return new FamousVoyage
        {
            Slug = "necho-phoenician-circumnavigation",
            Title = "Phoenician Circumnavigation of Africa",
            StartYear = -600,
            EndYear = -597,
            PersonName = "Phoenician mariners (commissioned by Pharaoh Necho II)",
            VesselName = "Phoenician merchant galleys",
            DistanceNauticalMiles = 16000,
            CrewSize = 150,
            VesselType = "Phoenician bireme",
            VesselDescription = "Heavy-timbered merchant galleys with two banks of oars and a single square sail, built with mortise-and-tenon hull planking for ocean durability.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[32.57,29.97],[33.50,27.50],[34.50,25.80],[35.47,23.91],[36.50,22.00],[37.50,20.00],[38.50,18.00],[39.66,15.26],[40.50,14.00],[41.50,13.00],[42.50,12.30],[43.15,11.59],[44.00,10.00],[45.00,8.00],[46.00,5.00],[46.50,2.00],[46.00,-1.00],[45.00,-4.00],[43.50,-7.00],[42.00,-10.00],[41.00,-13.00],[40.00,-16.00],[38.50,-19.00],[36.50,-22.00],[35.00,-25.00],[33.50,-27.50],[32.00,-29.50],[30.00,-31.50],[28.00,-33.50],[25.50,-34.50],[22.00,-35.00],[18.50,-34.80],[16.00,-33.50],[14.00,-30.00],[13.00,-26.00],[12.50,-22.00],[12.00,-17.00],[11.00,-12.00],[10.00,-7.00],[8.00,-3.00],[5.50,1.00],[3.00,4.00],[0.00,5.50],[-2.00,6.50],[-5.00,9.00],[-7.00,12.00],[-9.00,16.00],[-10.50,20.00],[-12.00,23.00],[-11.50,26.00],[-10.00,29.00],[-9.28,32.54],[-7.00,35.00],[-5.60,35.90],[-3.00,35.50],[-1.00,36.00],[2.00,36.50],[5.00,36.80],[8.00,37.00],[10.32,36.85],[13.00,36.50],[16.00,35.50],[19.00,34.50],[22.00,33.50],[25.00,32.50],[28.00,31.80],[29.92,31.20]]}""",
            Summary = "The first circumnavigation of Africa, reported by Herodotus. Pharaoh Necho II commissioned Phoenician sailors to depart from the Red Sea and sail clockwise around the African continent, returning through the Pillars of Hercules. The three-year voyage — during which the crew stopped to sow and harvest grain along the African coast — is one of the greatest feats of ancient navigation. The sailors reported that as they rounded the southern tip of Africa, the sun stood to their north, a detail that Herodotus found incredible but which modern geographers recognise as proof the voyage actually occurred.",
            CreatedDate = now,
        };

        // ── 3. Hanno the Navigator (~500 BC) ────────────────────────
        yield return new FamousVoyage
        {
            Slug = "hanno-navigator-west-africa",
            Title = "Hanno's Voyage down the West African Coast",
            StartYear = -500,
            EndYear = -499,
            PersonName = "Hanno the Navigator",
            VesselName = "Sixty Carthaginian pentekonters",
            DistanceNauticalMiles = 5500,
            CrewSize = 30000,
            VesselType = "Pentekonter",
            VesselDescription = "Fast fifty-oared Carthaginian war galleys with a single square sail, shallow draught for coastal exploration and river entry.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[10.32,36.85],[8.50,37.10],[6.00,37.00],[3.50,36.80],[1.50,36.50],[-0.50,36.20],[-2.50,35.80],[-4.50,35.90],[-5.60,35.90],[-5.80,35.79],[-6.29,36.53],[-6.50,35.50],[-6.84,34.02],[-7.50,33.50],[-8.00,33.00],[-8.80,32.80],[-9.28,32.54],[-9.60,31.50],[-9.80,30.40],[-10.50,29.00],[-11.50,28.00],[-13.00,27.00],[-14.00,26.00],[-15.00,24.50],[-15.98,23.00],[-16.30,21.00],[-16.50,19.00],[-16.50,17.50],[-16.50,16.00],[-16.50,14.70],[-16.30,13.45],[-15.80,12.50],[-15.00,11.00],[-14.00,10.00],[-13.50,9.50],[-12.00,8.00],[-10.50,7.00],[-8.50,5.50],[-6.00,5.00],[-3.00,5.00],[0.00,4.50],[3.00,4.50],[6.00,4.20],[8.00,4.00],[9.80,4.00]]}""",
            Summary = "The Carthaginian explorer Hanno led a fleet of sixty ships carrying 30,000 colonists down the West African coast, the most ambitious colonial expedition of the ancient world. His Periplus — inscribed on a bronze tablet at the Temple of Ba'al in Carthage — describes founding colonies along the Moroccan coast, encountering crocodiles and hippopotamuses in a great river (likely the Senegal), and reaching a volcanic mountain he called the 'Chariot of the Gods' (possibly Mount Cameroon). He reported encountering hairy wild people the interpreters called 'Gorillai' — the origin of the word gorilla.",
            CreatedDate = now,
        };

        // ── 4. Phocaean Voyage to Massalia (~600 BC) ────────────────
        yield return new FamousVoyage
        {
            Slug = "phocaea-to-massalia",
            Title = "Phocaean Founding Voyage to Massalia",
            StartYear = -600,
            EndYear = -600,
            PersonName = "Phocaean colonists",
            VesselName = "Phocaean pentekonters",
            DistanceNauticalMiles = 1400,
            CrewSize = 500,
            VesselType = "Pentekonter",
            VesselDescription = "Fast fifty-oared Greek galleys optimized for long open-water passages, the signature vessel of the Phocaean maritime tradition.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[26.75,38.67],[26.00,38.40],[25.30,38.00],[24.94,37.72],[24.30,37.80],[23.65,37.94],[23.00,37.90],[22.88,37.91],[22.00,38.20],[21.30,38.50],[20.72,38.83],[19.80,39.20],[18.50,39.80],[17.50,39.50],[16.50,39.00],[16.00,38.50],[15.60,37.80],[15.29,37.08],[14.00,37.00],[13.00,37.50],[12.00,37.80],[11.10,36.80],[10.00,37.50],[9.50,38.50],[9.00,39.00],[8.50,39.20],[8.00,40.00],[7.50,41.00],[7.00,42.00],[6.50,42.80],[6.00,43.10],[5.37,43.30]]}""",
            Summary = "The founding voyage of Massalia (modern Marseille), the most important Greek colony in the western Mediterranean. Phocaean mariners from the coast of Ionia sailed their fast pentekonters westward through the Greek islands, past Sicily and Sardinia, to establish a colony on the Lacydon inlet of the Provencal coast around 600 BC. According to legend, the Phocaean leader Protis married Gyptis, daughter of the local Ligurian king, sealing the alliance that secured the colony's future.",
            CreatedDate = now,
        };

        // ── 5. Pytheas of Massalia (~325 BC) ────────────────────────
        yield return new FamousVoyage
        {
            Slug = "pytheas-massalia-thule",
            Title = "Pytheas' Voyage to Thule",
            StartYear = -325,
            EndYear = -323,
            PersonName = "Pytheas of Massalia",
            VesselName = "Greek merchant vessel",
            DistanceNauticalMiles = 7500,
            CrewSize = 30,
            VesselType = "Greek merchant galley",
            VesselDescription = "A sturdy round-hulled merchant vessel with a single square sail and auxiliary oars, built for the heavy Atlantic swells beyond the Strait of Gibraltar.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[5.37,43.30],[4.50,43.10],[3.50,42.80],[2.50,42.00],[1.50,41.50],[0.50,40.80],[-0.50,39.80],[-1.50,38.50],[-2.50,37.50],[-4.00,36.50],[-5.60,35.90],[-6.50,36.20],[-7.50,37.00],[-8.50,37.80],[-9.14,38.71],[-9.30,39.50],[-9.00,40.50],[-8.80,41.50],[-8.60,42.80],[-7.50,43.50],[-6.00,44.50],[-5.00,46.00],[-4.50,48.38],[-5.00,49.00],[-5.54,50.07],[-4.50,50.50],[-3.00,50.60],[-1.30,50.77],[0.00,51.30],[1.16,51.89],[0.50,52.50],[-0.42,53.74],[-1.50,54.50],[-2.50,55.30],[-3.20,55.95],[-4.26,57.49],[-5.00,58.00],[-5.50,58.44],[-5.80,59.50],[-6.00,60.50],[-6.20,62.00],[-8.00,62.80],[-10.00,63.30],[-13.00,63.80],[-15.00,64.00],[-18.00,64.15],[-15.00,64.00],[-13.00,63.80],[-10.00,63.30],[-8.00,62.80],[-6.20,62.00],[-6.00,60.50],[-5.80,59.50],[-5.50,58.44],[-4.26,57.49],[-3.20,55.95],[-2.00,55.00],[-0.42,53.74],[1.16,51.89],[0.00,51.30],[-1.30,50.77],[-3.00,50.00],[-4.50,48.38],[-5.00,46.00],[-6.00,44.50],[-7.50,43.50],[-8.60,42.80],[-9.00,41.50],[-9.14,38.71],[-8.50,37.80],[-7.50,37.00],[-5.60,35.90],[-4.00,36.50],[-2.00,37.00],[0.00,38.00],[1.50,39.50],[3.00,41.50],[4.50,42.80],[5.37,43.30]]}""",
            Summary = "The most ambitious voyage of exploration in the ancient Greek world. Pytheas, an astronomer and geographer from Massalia, sailed through the Strait of Gibraltar, up the Atlantic coast to Britain, and onward to a land he called Thule — likely Iceland or northern Norway — where the sun barely set in summer. He was the first Mediterranean explorer to describe the midnight sun, sea ice, and the tides of the Atlantic. His account, 'On the Ocean,' is lost but was widely quoted by later authors including Strabo and Pliny, who dismissed many of his claims as fantasy.",
            CreatedDate = now,
        };

        // ── 6. Lapita Migration (~1100 BC) ──────────────────────────
        yield return new FamousVoyage
        {
            Slug = "lapita-migration-pacific",
            Title = "Lapita Migration across the Pacific",
            StartYear = -1200,
            EndYear = -800,
            PersonName = "Lapita seafarers",
            VesselName = "Outrigger and double-hulled canoes",
            DistanceNauticalMiles = 3500,
            CrewSize = 50,
            VesselType = "Double-hulled voyaging canoe",
            VesselDescription = "Ocean-going double-hulled canoes with pandanus-leaf sails, capable of carrying families, livestock, and seed plants across hundreds of miles of open Pacific.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[150.73,-5.73],[151.50,-5.90],[152.50,-6.20],[153.50,-6.50],[154.50,-6.80],[155.50,-7.00],[156.50,-7.50],[157.50,-8.00],[158.50,-8.80],[159.95,-9.43],[161.00,-10.00],[162.50,-11.00],[163.50,-12.00],[164.50,-13.50],[166.00,-14.50],[167.00,-15.40],[167.50,-16.00],[168.00,-16.80],[168.30,-17.73],[169.50,-18.00],[171.00,-18.10],[173.00,-18.10],[175.00,-18.12],[178.00,-18.14],[179.50,-18.80],[-179.00,-19.50],[-177.50,-20.00],[-175.15,-21.21],[-174.50,-19.00],[-173.50,-17.00],[-173.00,-15.50],[-172.50,-14.50],[-171.75,-13.92]]}""",
            Summary = "The Lapita expansion was the greatest maritime migration in human history before the European Age of Discovery. Beginning around 1200 BC, Austronesian seafarers in outrigger and double-hulled canoes island-hopped eastward from the Bismarck Archipelago through the Solomon Islands, Vanuatu, and New Caledonia, crossing progressively larger stretches of open ocean until they reached Fiji around 1000 BC and Tonga and Samoa by 900-800 BC. Over roughly four centuries they traversed more than 3,500 nautical miles of the Pacific. They navigated by stars, ocean swells, cloud formations, and the flight patterns of birds — techniques that their Polynesian descendants would later use to settle the most remote islands on Earth.",
            CreatedDate = now,
        };

        // ── 7. Roman Grain Route ─────────────────────────────���──────
        yield return new FamousVoyage
        {
            Slug = "roman-grain-route-alexandria-ostia",
            Title = "The Roman Grain Fleet: Alexandria to Ostia",
            StartYear = -30,
            EndYear = 400,
            PersonName = "Various (Roman grain fleet captains)",
            VesselName = "Alexandrian grain ships (navis oneraria)",
            DistanceNauticalMiles = 1200,
            CrewSize = 300,
            VesselType = "Navis oneraria",
            VesselDescription = "Massive Roman grain freighters up to 55 metres long, the largest commercial vessels in the ancient world, each carrying over 1,000 tonnes of Egyptian wheat.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[29.92,31.20],[29.00,31.80],[28.00,33.00],[27.10,34.90],[26.50,35.10],[25.50,35.15],[24.40,35.20],[23.50,35.50],[22.50,36.00],[21.50,36.50],[20.00,36.80],[18.50,36.50],[17.00,36.00],[15.50,36.00],[14.51,35.90],[14.50,36.50],[15.00,37.00],[15.29,37.08],[15.00,37.80],[14.50,38.50],[14.00,39.50],[13.50,40.00],[13.00,40.80],[12.50,41.30],[12.29,41.76]]}""",
            Summary = "The lifeline of Imperial Rome. Each sailing season from April to October, enormous grain ships — some carrying 1,200 tonnes of Egyptian wheat — sailed from Alexandria to Ostia via Crete, Malta, and Syracuse. The voyage westward against prevailing winds could take two months, though the return run with the wind took as little as fourteen days. At its peak under Trajan, the fleet transported 150,000 tonnes of grain annually, enough to feed a million Romans. The loss of a grain fleet to storms could trigger famine and political crisis.",
            CreatedDate = now,
        };

        // ── 8. Hippalus Monsoon Route (~100 AD) ─────────────────────
        yield return new FamousVoyage
        {
            Slug = "hippalus-monsoon-route-india",
            Title = "The Hippalus Route: Rome to India by Monsoon",
            StartYear = 100,
            EndYear = 200,
            PersonName = "Hippalus (attributed discoverer) / Roman merchants",
            VesselName = "Roman merchant vessels",
            DistanceNauticalMiles = 3400,
            CrewSize = 60,
            VesselType = "Roman merchant vessel",
            VesselDescription = "Broad-beamed Roman merchant ships with artemon (foresail) and mainsail, built to ride the monsoon winds across the open Arabian Sea.",
            TrackGeoJson = """{"type":"LineString","coordinates":[[35.47,23.91],[36.50,22.00],[37.50,20.00],[38.50,18.00],[39.50,16.00],[40.00,15.00],[41.00,14.00],[42.50,13.00],[43.50,12.60],[44.50,12.30],[46.00,12.00],[48.00,12.00],[50.00,12.50],[52.00,14.00],[54.00,15.50],[56.00,16.50],[58.00,15.00],[60.00,14.00],[62.00,14.50],[64.00,16.00],[67.00,20.00],[69.00,19.00],[71.00,17.00],[73.00,15.00],[74.50,13.00],[75.50,11.50],[76.21,10.16]]}""",
            Summary = "The discovery that the southwest monsoon could carry ships directly across the Arabian Sea from the Red Sea to India revolutionised ancient long-distance trade. Instead of hugging the Arabian and Persian coasts for months, Roman merchantmen departing Berenice in July could ride the monsoon winds to Muziris on the Malabar Coast in just forty days. The route is attributed to the navigator Hippalus, though the precise date and nature of his contribution are debated — Pliny credits him with discovering the monsoon wind itself, while the Periplus credits the route. Pliny the Elder lamented that Rome spent at least 55 million sesterces annually on Indian luxuries alone — pepper, cinnamon, pearls, and Chinese silk — with 100 million sesterces flowing to India, China, and Arabia combined, a drain of gold that alarmed the Roman Senate. The northeast monsoon carried the ships home the following winter.",
            CreatedDate = now,
        };
    }

    //  VOYAGE WAYPOINTS — named stops along each ancient voyage

    public IEnumerable<VoyageWaypointSeedStub> GetVoyageWaypoints()
    {
        // ── 1. Hatshepsut's Punt Expedition ─────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hatshepsut-punt-expedition",
            SortOrder = 0,
            Name = "Thebes (Luxor)",
            Latitude = 25.70,
            Longitude = 32.64,
            EventDescription = "Departure from the great Nile port of Thebes, capital of New Kingdom Egypt",
            EventDate = "~1470 BC",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hatshepsut-punt-expedition",
            SortOrder = 1,
            Name = "Mersa Gawasis",
            Latitude = 26.55,
            Longitude = 33.92,
            EventDescription = "Red Sea portage point where disassembled ships were carried overland from the Nile and reassembled",
            EventDate = "~1470 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hatshepsut-punt-expedition",
            SortOrder = 2,
            Name = "Berenice Troglodytica",
            Latitude = 23.91,
            Longitude = 35.47,
            EventDescription = "Provisioning stop along the Egyptian Red Sea coast",
            EventDate = "~1470 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hatshepsut-punt-expedition",
            SortOrder = 3,
            Name = "Adulis (Eritrea)",
            Latitude = 15.26,
            Longitude = 39.66,
            EventDescription = "Coastal waypoint on the approach to the Land of Punt",
            EventDate = "~1469 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hatshepsut-punt-expedition",
            SortOrder = 4,
            Name = "Bab el-Mandeb",
            Latitude = 12.60,
            Longitude = 43.30,
            EventDescription = "Passage through the strait at the southern entrance to the Red Sea",
            EventDate = "~1469 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hatshepsut-punt-expedition",
            SortOrder = 5,
            Name = "Land of Punt",
            Latitude = 11.59,
            Longitude = 43.15,
            EventDescription = "Arrival at the fabled Land of Punt; traded for myrrh trees, ebony, ivory, gold, and exotic animals",
            EventDate = "~1469 BC",
            Kind = 4,
        };

        // ── 2. Phoenician Circumnavigation of Africa ────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 0,
            Name = "Suez (Red Sea departure)",
            Latitude = 29.97,
            Longitude = 32.57,
            EventDescription = "Departure from Egypt into the Red Sea under orders of Pharaoh Necho II",
            EventDate = "~600 BC",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 1,
            Name = "Bab el-Mandeb",
            Latitude = 12.60,
            Longitude = 43.30,
            EventDescription = "Exit from the Red Sea into the Indian Ocean",
            EventDate = "~600 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 2,
            Name = "Cape Guardafui (Horn of Africa)",
            Latitude = 11.59,
            Longitude = 50.30,
            EventDescription = "Rounded the Horn of Africa and turned south along the East African coast",
            EventDate = "~600 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 3,
            Name = "Mozambique Channel",
            Latitude = -16.00,
            Longitude = 40.00,
            EventDescription = "Sailed south along the East African coast; stopped to plant and harvest grain",
            EventDate = "~599 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 4,
            Name = "Southern tip of Africa",
            Latitude = -34.80,
            Longitude = 18.50,
            EventDescription = "Rounded the southern cape; the crew reported the sun was to their north — proof of a sub-equatorial passage",
            EventDate = "~598 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 5,
            Name = "West African coast",
            Latitude = 6.50,
            Longitude = -2.00,
            EventDescription = "Sailed north along the West African coast, stopping again to plant grain",
            EventDate = "~598 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 6,
            Name = "Pillars of Hercules (Strait of Gibraltar)",
            Latitude = 35.90,
            Longitude = -5.60,
            EventDescription = "Entered the Mediterranean through the Strait of Gibraltar after nearly three years at sea",
            EventDate = "~597 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "necho-phoenician-circumnavigation",
            SortOrder = 7,
            Name = "Egypt (Nile Delta)",
            Latitude = 31.20,
            Longitude = 29.92,
            EventDescription = "Returned to Egypt, completing the first known circumnavigation of Africa",
            EventDate = "~597 BC",
            Kind = 4,
        };

        // ── 3. Hanno the Navigator ──────────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanno-navigator-west-africa",
            SortOrder = 0,
            Name = "Carthage",
            Latitude = 36.85,
            Longitude = 10.32,
            EventDescription = "Departure with sixty ships and 30,000 colonists",
            EventDate = "~500 BC",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanno-navigator-west-africa",
            SortOrder = 1,
            Name = "Pillars of Hercules (Strait of Gibraltar)",
            Latitude = 35.90,
            Longitude = -5.60,
            EventDescription = "Passed through the Strait of Gibraltar into the Atlantic",
            EventDate = "~500 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanno-navigator-west-africa",
            SortOrder = 2,
            Name = "Cadiz (Gades)",
            Latitude = 36.53,
            Longitude = -6.29,
            EventDescription = "Provisioned at the Phoenician colony of Gades before heading south",
            EventDate = "~500 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanno-navigator-west-africa",
            SortOrder = 3,
            Name = "Lixus (Morocco)",
            Latitude = 35.19,
            Longitude = -6.11,
            EventDescription = "Recruited local interpreters at the Phoenician colony of Lixus",
            EventDate = "~500 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanno-navigator-west-africa",
            SortOrder = 4,
            Name = "Cerne Island",
            Latitude = 23.00,
            Longitude = -15.98,
            EventDescription = "Established a base colony on Cerne Island, likely near modern Herne Island off Western Sahara",
            EventDate = "~500 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanno-navigator-west-africa",
            SortOrder = 5,
            Name = "Senegal River",
            Latitude = 16.00,
            Longitude = -16.50,
            EventDescription = "Encountered a great river with crocodiles and hippopotamuses — likely the Senegal",
            EventDate = "~499 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hanno-navigator-west-africa",
            SortOrder = 6,
            Name = "Chariot of the Gods (Mount Cameroon)",
            Latitude = 4.00,
            Longitude = 9.80,
            EventDescription = "Sighted a volcanic mountain with rivers of fire — probably Mount Cameroon; encountered 'Gorillai' (gorillas)",
            EventDate = "~499 BC",
            Kind = 2,
        };

        // ── 4. Phocaean Voyage to Massalia ──────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "phocaea-to-massalia",
            SortOrder = 0,
            Name = "Phocaea (Ionia)",
            Latitude = 38.67,
            Longitude = 26.75,
            EventDescription = "Departure from the Ionian Greek city-state of Phocaea",
            EventDate = "~600 BC",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "phocaea-to-massalia",
            SortOrder = 1,
            Name = "Piraeus (Athens)",
            Latitude = 37.94,
            Longitude = 23.65,
            EventDescription = "Watered and provisioned near Athens before the westward crossing",
            EventDate = "~600 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "phocaea-to-massalia",
            SortOrder = 2,
            Name = "Corinth",
            Latitude = 37.91,
            Longitude = 22.88,
            EventDescription = "Stopped at the great trading city on the isthmus",
            EventDate = "~600 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "phocaea-to-massalia",
            SortOrder = 3,
            Name = "Syracuse (Sicily)",
            Latitude = 37.08,
            Longitude = 15.29,
            EventDescription = "Stopped at the great Greek colony in Sicily",
            EventDate = "~600 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "phocaea-to-massalia",
            SortOrder = 4,
            Name = "Sardinia (east coast)",
            Latitude = 39.20,
            Longitude = 8.50,
            EventDescription = "Coasted past Sardinia heading northwest",
            EventDate = "~600 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "phocaea-to-massalia",
            SortOrder = 5,
            Name = "Massalia (Marseille)",
            Latitude = 43.30,
            Longitude = 5.37,
            EventDescription = "Founded the colony of Massalia on the Lacydon inlet; leader Protis married the Ligurian princess Gyptis",
            EventDate = "~600 BC",
            Kind = 4,
        };

        // ── 5. Pytheas' Voyage to Thule ─────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 0,
            Name = "Massalia (Marseille)",
            Latitude = 43.30,
            Longitude = 5.37,
            EventDescription = "Departure from his home city, the Greek colony of Massalia",
            EventDate = "~325 BC",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 1,
            Name = "Strait of Gibraltar",
            Latitude = 35.90,
            Longitude = -5.60,
            EventDescription = "Passed through the Pillars of Hercules into the Atlantic Ocean",
            EventDate = "~325 BC",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 2,
            Name = "Lisbon (Olisipo)",
            Latitude = 38.71,
            Longitude = -9.14,
            EventDescription = "Followed the Iberian coast north past the Phoenician trading port",
            EventDate = "~325 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 3,
            Name = "Brittany (Armorica)",
            Latitude = 48.38,
            Longitude = -4.50,
            EventDescription = "Explored the tin-trading coast of Armorica",
            EventDate = "~325 BC",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 4,
            Name = "Belerion (Cornwall)",
            Latitude = 50.07,
            Longitude = -5.54,
            EventDescription = "Visited the tin mines of Belerion (modern Cornwall), first Mediterranean contact with British tin",
            EventDate = "~325 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 5,
            Name = "Caledonia (Scotland)",
            Latitude = 57.49,
            Longitude = -4.26,
            EventDescription = "Sailed north along the British coast, recording tidal observations",
            EventDate = "~324 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 6,
            Name = "Thule (Iceland or Northern Norway)",
            Latitude = 64.15,
            Longitude = -18.00,
            EventDescription = "Reached the farthest point of the voyage — Thule, where the sun barely set in summer and Pytheas observed the midnight sun",
            EventDate = "~324 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "pytheas-massalia-thule",
            SortOrder = 7,
            Name = "Return to Massalia",
            Latitude = 43.30,
            Longitude = 5.37,
            EventDescription = "Returned home to Massalia after approximately two years, carrying astronomical observations and geographic data",
            EventDate = "~323 BC",
            Kind = 4,
        };

        // ── 6. Lapita Migration ─────────────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "lapita-migration-pacific",
            SortOrder = 0,
            Name = "Bismarck Archipelago",
            Latitude = -5.73,
            Longitude = 150.73,
            EventDescription = "Departure from the Bismarck Archipelago, homeland of the Lapita people",
            EventDate = "~1200 BC",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "lapita-migration-pacific",
            SortOrder = 1,
            Name = "Solomon Islands",
            Latitude = -7.00,
            Longitude = 155.50,
            EventDescription = "First major island group reached during the eastward expansion",
            EventDate = "~1050 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "lapita-migration-pacific",
            SortOrder = 2,
            Name = "Vanuatu",
            Latitude = -15.40,
            Longitude = 167.00,
            EventDescription = "Settled the Vanuatu archipelago; distinctive Lapita pottery found at multiple sites",
            EventDate = "~1000 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "lapita-migration-pacific",
            SortOrder = 3,
            Name = "New Caledonia",
            Latitude = -17.73,
            Longitude = 168.30,
            EventDescription = "Reached New Caledonia, establishing settlements with characteristic Lapita pottery",
            EventDate = "~1000 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "lapita-migration-pacific",
            SortOrder = 4,
            Name = "Fiji",
            Latitude = -18.14,
            Longitude = 178.00,
            EventDescription = "Crossed the open ocean gap to Fiji — the longest open-water passage yet attempted",
            EventDate = "~900 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "lapita-migration-pacific",
            SortOrder = 5,
            Name = "Tongatapu (Tonga)",
            Latitude = -21.21,
            Longitude = -175.15,
            EventDescription = "Settled Tonga, one of the earliest Polynesian settlements; Nukuleka site dates to approximately 900-800 BC",
            EventDate = "~900-800 BC",
            Kind = 2,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "lapita-migration-pacific",
            SortOrder = 6,
            Name = "Upolu (Samoa)",
            Latitude = -13.92,
            Longitude = -171.75,
            EventDescription = "Reached Samoa, where Polynesian culture crystallized over the following millennium",
            EventDate = "~800 BC",
            Kind = 4,
        };

        // ── 7. Roman Grain Route ────────────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "roman-grain-route-alexandria-ostia",
            SortOrder = 0,
            Name = "Alexandria",
            Latitude = 31.20,
            Longitude = 29.92,
            EventDescription = "Departure from the great granary port of Ptolemaic and Roman Egypt",
            EventDate = "April (sailing season)",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "roman-grain-route-alexandria-ostia",
            SortOrder = 1,
            Name = "Crete (Lutro/Phoenix)",
            Latitude = 35.20,
            Longitude = 24.40,
            EventDescription = "Standard waypoint on the southern coast of Crete, sheltering from the prevailing northwesterlies",
            EventDate = "May",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "roman-grain-route-alexandria-ostia",
            SortOrder = 2,
            Name = "Malta (Melita)",
            Latitude = 35.90,
            Longitude = 14.51,
            EventDescription = "Mid-route anchorage; Saint Paul was shipwrecked near here in 60 AD",
            EventDate = "June",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "roman-grain-route-alexandria-ostia",
            SortOrder = 3,
            Name = "Syracuse (Sicily)",
            Latitude = 37.08,
            Longitude = 15.29,
            EventDescription = "Major provisioning stop on the eastern coast of Sicily",
            EventDate = "June",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "roman-grain-route-alexandria-ostia",
            SortOrder = 4,
            Name = "Strait of Messina",
            Latitude = 38.50,
            Longitude = 14.50,
            EventDescription = "Navigated the narrow strait between Sicily and the Italian mainland",
            EventDate = "July",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "roman-grain-route-alexandria-ostia",
            SortOrder = 5,
            Name = "Ostia (Rome's port)",
            Latitude = 41.76,
            Longitude = 12.29,
            EventDescription = "Arrival at Rome's harbour; grain unloaded into state warehouses for distribution",
            EventDate = "July-August",
            Kind = 4,
        };

        // ── 8. Hippalus Monsoon Route ───────────────────────────────
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hippalus-monsoon-route-india",
            SortOrder = 0,
            Name = "Berenice Troglodytica",
            Latitude = 23.91,
            Longitude = 35.47,
            EventDescription = "Departure from the Roman Red Sea port during the southwest monsoon season (July)",
            EventDate = "July",
            Kind = 0,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hippalus-monsoon-route-india",
            SortOrder = 1,
            Name = "Adulis (Eritrea)",
            Latitude = 15.26,
            Longitude = 39.66,
            EventDescription = "Passed the Aksumite port of Adulis on the approach to Bab el-Mandeb",
            EventDate = "July",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hippalus-monsoon-route-india",
            SortOrder = 2,
            Name = "Bab el-Mandeb",
            Latitude = 12.60,
            Longitude = 43.50,
            EventDescription = "Exited the Red Sea and entered the Arabian Sea",
            EventDate = "August",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hippalus-monsoon-route-india",
            SortOrder = 3,
            Name = "Eudaemon Arabia (Aden)",
            Latitude = 12.80,
            Longitude = 45.03,
            EventDescription = "Optional stop at the Arabian entrepot before catching the monsoon wind across open ocean",
            EventDate = "August",
            Kind = 1,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hippalus-monsoon-route-india",
            SortOrder = 4,
            Name = "Arabian Sea crossing",
            Latitude = 15.00,
            Longitude = 58.00,
            EventDescription = "Open-ocean monsoon crossing — the revolutionary shortcut discovered by Hippalus, bypassing months of coastal sailing",
            EventDate = "August-September",
            Kind = 3,
        };
        yield return new VoyageWaypointSeedStub
        {
            VoyageSlug = "hippalus-monsoon-route-india",
            SortOrder = 5,
            Name = "Muziris (Pattanam)",
            Latitude = 10.16,
            Longitude = 76.21,
            EventDescription = "Arrival at the great Indian pepper port on the Malabar Coast after approximately forty days at sea",
            EventDate = "September",
            Kind = 4,
        };
    }
}
