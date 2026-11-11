using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Supplement to Age of Sail coverage (1600-1850): additional voyages
/// and ports covering the golden age of sailing ships, naval warfare,
/// scientific expeditions, and global trade routes. Includes Anson's
/// disastrous circumnavigation, Bougainville's French Pacific voyage,
/// the First Fleet to Australia, Flinders' charting of the Australian
/// coastline, Darwin's Beagle, the Manila Galleon route, and more.
///
/// No codex entries, glossary terms, or quizzes from this pack.
/// </summary>
public class AgeOfSailSupplementPack : IAtlasContentPack
{
    public string PackId => "97b-age-of-sail-supplement";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds) { yield break; }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds) { yield break; }

    public IEnumerable<QuizSeedStub> GetQuizzes() { yield break; }

    //  HISTORICAL PORTS — 12 ports across the Age of Sail (1600-1850)

    public IEnumerable<HistoricalPort> GetHistoricalPorts()
    {
        var now = DateTime.UtcNow;

        // ── 1. Batavia / Jakarta — VOC headquarters ─────────────
        yield return new HistoricalPort
        {
            Slug = "batavia-voc-capital",
            Name = "Batavia (Jakarta)",
            Latitude = -6.1343,
            Longitude = 106.8078,
            EraStartYear = 1619,
            EraEndYear = 1799,
            Summary = "Founded by Jan Pieterszoon Coen in 1619 after razing the Javanese town of Jayakarta, Batavia became the administrative capital of the VOC's sprawling Asian empire. From its canal-laced waterfront, the Governor-General coordinated a commercial network stretching from Dejima in Japan to the Cape of Good Hope, dispatching over 4,700 ships during the Company's 200-year existence. Batavia's tropical climate was so lethal to Europeans that mortality rates among new arrivals exceeded fifty percent in some years, earning it the grim epithet 'graveyard of the East.' The city's massive warehouses stored cloves, nutmeg, pepper, tea, and Chinese porcelain awaiting the annual return fleet to Amsterdam.",
            CreatedDate = now,
        };

        // ── 2. Dejima / Nagasaki — Dutch window into Japan ──────
        yield return new HistoricalPort
        {
            Slug = "dejima-nagasaki-dutch-post",
            Name = "Dejima (Nagasaki)",
            Latitude = 32.7434,
            Longitude = 129.8710,
            EraStartYear = 1641,
            EraEndYear = 1853,
            Summary = "When the Tokugawa shogunate sealed Japan from the outside world in 1639, the tiny fan-shaped artificial island of Dejima in Nagasaki harbor became the sole point of Western contact with Japan for over two centuries. Only Dutch traders were permitted, confined to the 120-by-75-meter island and allowed just one or two ships per year. Through this extraordinary bottleneck, Western science, medicine, astronomy, and military technology trickled into Japan via the 'Rangaku' (Dutch Learning) movement, quietly preparing the nation for its explosive modernization after Commodore Perry's arrival in 1853.",
            CreatedDate = now,
        };

        // ── 3. Port Royal, Jamaica — pirate haven ───────────────
        yield return new HistoricalPort
        {
            Slug = "port-royal-pirate-haven",
            Name = "Port Royal",
            Latitude = 17.9361,
            Longitude = -76.8411,
            EraStartYear = 1655,
            EraEndYear = 1692,
            Summary = "Captured from Spain by England in 1655, Port Royal on the tip of the Palisadoes sand spit became the unofficial capital of Caribbean piracy and privateering. At its peak in the 1680s, it was reputedly the richest and most debauched city in the New World -- 'the wickedest city on Earth' according to contemporary clergy -- with one drinking house for every ten residents. Henry Morgan used it as his base for raids on Panama and Portobelo. On 7 June 1692, a catastrophic earthquake plunged two-thirds of the city into the sea, killing some 2,000 people and ending Port Royal's reign as the Caribbean's most notorious port.",
            CreatedDate = now,
        };

        // ── 4. Acapulco — Manila Galleon Pacific terminus ───────
        yield return new HistoricalPort
        {
            Slug = "acapulco-galleon-port",
            Name = "Acapulco",
            Latitude = 16.8634,
            Longitude = -99.8901,
            EraStartYear = 1565,
            EraEndYear = 1815,
            Summary = "For 250 years Acapulco served as the Pacific terminus of the Manila Galleon trade, the longest continuously operated maritime trade route in history. Each year the great galleon -- sometimes displacing over 2,000 tons -- arrived laden with Chinese silk, porcelain, lacquerware, ivory, and spices, triggering the spectacular Feria de Acapulco that drew merchants from across New Spain. The goods were carried overland by mule train to Veracruz for transshipment to Spain, while Mexican silver flowed westward to fuel the Chinese economy. The port's deep natural harbor and defensive batteries made it virtually impregnable from seaward.",
            CreatedDate = now,
        };

        // ── 5. Manila — Spanish East Indies capital ─────────────
        yield return new HistoricalPort
        {
            Slug = "manila-spanish-capital",
            Name = "Manila",
            Latitude = 14.5995,
            Longitude = 120.9842,
            EraStartYear = 1571,
            EraEndYear = 1815,
            Summary = "Founded by Miguel Lopez de Legazpi in 1571, Manila became the Asian terminus of the Manila Galleon route and the capital of Spain's East Indies possessions. The walled city of Intramuros, built with volcanic stone and defended by massive fortifications, presided over the richest entrepot in the Pacific, where Chinese junks brought silk, porcelain, and spices to exchange for Mexican silver. The galleon trade linked three continents for nearly 250 years and created the first truly global commercial network. The British briefly captured Manila in 1762 during the Seven Years' War, exposing the vulnerability of Spain's Pacific empire.",
            CreatedDate = now,
        };

        // ── 6. Calcutta — British East India Company HQ ─────────
        yield return new HistoricalPort
        {
            Slug = "calcutta-eic-headquarters",
            Name = "Calcutta (Kolkata)",
            Latitude = 22.5726,
            Longitude = 88.3639,
            EraStartYear = 1690,
            EraEndYear = 1858,
            Summary = "Job Charnock established a trading post on the Hooghly River in 1690 that grew into the capital of British India and the East India Company's most important eastern base. After Robert Clive's victory at the Battle of Plassey in 1757, Calcutta became the seat of British power over Bengal and eventually all of India. Its docks handled enormous exports of opium, indigo, jute, and tea that powered the Company's revenues. The Black Hole of Calcutta incident in 1756, though likely exaggerated, became a potent justification for British imperial expansion across the subcontinent.",
            CreatedDate = now,
        };

        // ── 7. Ile de France / Mauritius — French Indian Ocean base
        yield return new HistoricalPort
        {
            Slug = "ile-de-france-mauritius",
            Name = "Ile de France (Mauritius)",
            Latitude = -20.1609,
            Longitude = 57.5012,
            EraStartYear = 1715,
            EraEndYear = 1810,
            Summary = "The French took possession of Mauritius from the Dutch in 1715 and transformed it into a formidable Indian Ocean naval base under the name Ile de France. Governor Mahe de La Bourdonnais fortified Port Louis and built dockyards that could refit warships, making the island a springboard for French operations against British India. During the Napoleonic Wars, French frigates and corsairs operating from Ile de France ravaged British merchant shipping in the Indian Ocean until a massive British amphibious force captured the island in December 1810. Its strategic position midway between the Cape of Good Hope and India made it invaluable for any power aspiring to control the eastern seas.",
            CreatedDate = now,
        };

        // ── 8. Rio de Janeiro — Portuguese colonial capital ─────
        yield return new HistoricalPort
        {
            Slug = "rio-de-janeiro-colonial-resupply",
            Name = "Rio de Janeiro",
            Latitude = -22.9068,
            Longitude = -43.1729,
            EraStartYear = 1565,
            EraEndYear = 1850,
            Summary = "Founded in 1565 to expel French Huguenot settlers from Guanabara Bay, Rio de Janeiro became the capital of Portuguese Brazil in 1763 and one of the most important resupply stops for ships rounding Cape Horn or heading to the Indian Ocean via the Cape of Good Hope. When Napoleon invaded Portugal in 1807, the entire Portuguese court fled to Rio aboard a British-escorted fleet, making it the only European capital to operate from a colony. The city's magnificent natural harbor, flanked by Sugar Loaf Mountain and ringed by lush mountains, provided safe anchorage for vessels of every nation and became a vital hub of the South Atlantic trade in sugar, gold, diamonds, and enslaved Africans.",
            CreatedDate = now,
        };

        // ── 9. Canton / Whampoa — sole Chinese port for Western trade
        yield return new HistoricalPort
        {
            Slug = "canton-whampoa-western-trade",
            Name = "Canton / Whampoa (Guangzhou)",
            Latitude = 23.1000,
            Longitude = 113.3000,
            EraStartYear = 1757,
            EraEndYear = 1842,
            Summary = "Under the Canton System imposed by the Qing dynasty in 1757, Guangzhou's Thirteen Factories district was the only point of legal contact between Chinese and Western merchants. Foreign traders were confined to a narrow strip of waterfront outside the city walls and forbidden to learn Chinese, bring women, or enter the city itself. Tea, silk, and porcelain flowed out in staggering quantities while British merchants, desperate to balance the trade deficit, smuggled opium in, precipitating the First Opium War of 1839-1842. Ships too large to navigate the Pearl River anchored at Whampoa, twelve miles downstream, where lighters transferred cargo under the watchful eyes of Chinese customs officials.",
            CreatedDate = now,
        };

        // ── 10. Kronstadt — Russian naval base ──────────────────
        yield return new HistoricalPort
        {
            Slug = "kronstadt-russian-naval-base",
            Name = "Kronstadt",
            Latitude = 59.9964,
            Longitude = 29.7679,
            EraStartYear = 1704,
            EraEndYear = 1850,
            Summary = "Peter the Great founded the fortress of Kronstadt on Kotlin Island in 1704 to guard the approaches to his new capital of St. Petersburg and serve as the principal base of the Imperial Russian Navy. From Kronstadt's docks the Russian fleet sortied to challenge Swedish dominance in the Baltic, and by the mid-18th century the base supported expeditions to the Mediterranean, the Pacific, and even Antarctica. The naval base's elaborate system of forts, batteries, and artificial harbors made it virtually impregnable -- the British and French fleets that bombarded it during the Crimean War in 1854-1855 failed to force a passage to St. Petersburg.",
            CreatedDate = now,
        };

        // ── 11. Toulon — French Mediterranean naval base ────────
        yield return new HistoricalPort
        {
            Slug = "toulon-french-naval-base",
            Name = "Toulon",
            Latitude = 43.1242,
            Longitude = 5.9280,
            EraStartYear = 1680,
            EraEndYear = 1850,
            Summary = "Louis XIV's minister Colbert transformed Toulon into the principal base of the French Mediterranean fleet in the 1680s, building the great arsenal, rope walks, and dry docks that made it one of Europe's foremost naval installations. Napoleon's career began here in 1793 when the young artillery captain distinguished himself at the siege to recapture the port from British and royalist forces. It was from Toulon that Napoleon embarked his Army of Egypt in 1798 with 335 ships and 40,000 troops, and the French Mediterranean fleet sheltered here between its disastrous encounters with Nelson at the Nile and Trafalgar.",
            CreatedDate = now,
        };

        // ── 12. Freetown, Sierra Leone — anti-slavery patrol base
        yield return new HistoricalPort
        {
            Slug = "freetown-anti-slavery-patrol",
            Name = "Freetown",
            Latitude = 8.4657,
            Longitude = -13.2317,
            EraStartYear = 1792,
            EraEndYear = 1860,
            Summary = "Founded in 1792 as a settlement for freed slaves from Britain, Nova Scotia, and Jamaica, Freetown became the operational headquarters of the Royal Navy's West Africa Squadron after Britain abolished the slave trade in 1807. From this sweltering, fever-ridden port, British warships patrolled the West African coast intercepting slave ships of all nations, liberating an estimated 150,000 enslaved Africans over six decades. The squadron's sailors died in appalling numbers from malaria and yellow fever -- the West Africa station was known as 'the white man's grave' -- but their sustained campaign was the most ambitious humanitarian naval operation of the 19th century.",
            CreatedDate = now,
        };
    }

    //  FAMOUS VOYAGES — 12 voyages with GeoJSON LineString tracks

    public IEnumerable<FamousVoyage> GetFamousVoyages()
    {
        var now = DateTime.UtcNow;

        // ── 1. Anson's Circumnavigation (1740-1744) ─────────────
        yield return new FamousVoyage
        {
            Slug = "anson-circumnavigation-1740",
            Title = "Anson's Circumnavigation",
            StartYear = 1740,
            EndYear = 1744,
            PersonName = "Commodore George Anson",
            VesselName = "HMS Centurion (flagship), five warships, and two storeships",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-4.14,50.38],[-17.00,28.00],[-23.50,16.00],[-30.00,-5.00],[-43.17,-22.91],[-55.00,-35.00],[-67.00,-55.98],[-75.00,-45.00],[-82.00,-33.58],[-88.00,-18.00],[-105.00,16.00],[-122.00,37.00],[-155.00,20.00],[-170.00,10.00],[113.55,22.20],[116.00,14.00],[114.17,22.30],[106.00,-6.00],[80.00,5.00],[18.42,-33.92],[-25.00,0.00],[-4.14,50.38]]}",
            Summary = "Commodore George Anson departed Spithead in September 1740 with six warships, two storeships, and roughly 1,854 men on a mission to harass Spanish possessions in the Pacific during the War of the Austrian Succession. The voyage became one of the most catastrophic in Royal Navy history: scurvy, typhus, and storms killed the vast majority of his men, and only 188 of the original complement would survive the voyage. His battered squadron was reduced to the flagship Centurion alone by the time he reached Canton. Yet Anson's capture of the Manila Galleon Nuestra Senora de Covadonga off Cape Espiritu Santo in June 1743, laden with 1.3 million pieces of eight, turned the expedition into a spectacular financial success. His return to London in 1744 with thirty-two wagons of treasure parading through the streets made him a national hero and funded his later reforms of the Royal Navy.",
            CreatedDate = now,
        };

        // ── 2. Bougainville's Circumnavigation (1766-1769) ──────
        yield return new FamousVoyage
        {
            Slug = "bougainville-circumnavigation-1766",
            Title = "Bougainville's Circumnavigation",
            StartYear = 1766,
            EndYear = 1769,
            PersonName = "Louis-Antoine de Bougainville",
            VesselName = "La Boudeuse (frigate) / L'Etoile (storeship)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-4.49,48.39],[-17.00,28.00],[-43.17,-22.91],[-58.00,-35.00],[-67.00,-55.98],[-75.00,-40.00],[-109.37,-27.12],[-149.50,-17.55],[-170.00,-15.00],[167.00,-16.00],[155.00,-6.00],[130.00,-3.00],[106.85,-6.12],[80.00,5.00],[57.55,-20.10],[18.42,-33.92],[-25.00,0.00],[-5.00,47.00],[-4.49,48.39]]}",
            Summary = "Louis-Antoine de Bougainville, a mathematician and soldier who had served under Montcalm in Canada, departed Nantes on 15 November 1766 commanding the first official French circumnavigation. After ceding the Falkland Islands to Spain at French government insistence, Bougainville sailed through the Strait of Magellan and crossed the Pacific, reaching Tahiti in April 1768. His descriptions of the island as an earthly paradise of free love and natural abundance captivated European intellectuals and helped inspire Rousseau's 'noble savage' philosophy. Continuing west through Samoa, Vanuatu, and the Solomon Islands, and narrowly missing the Great Barrier Reef, Bougainville returned to Saint-Malo on 16 March 1769 after a voyage of two years and four months that brought the naturalist Philibert Commerson's botanical treasures to France -- including the flowering vine he named bougainvillea.",
            CreatedDate = now,
        };

        // ── 3. La Perouse's Expedition (1785-1788) ──────────────
        yield return new FamousVoyage
        {
            Slug = "la-perouse-vanished-1785",
            Title = "La Perouse's Lost Expedition",
            StartYear = 1785,
            EndYear = 1788,
            PersonName = "Jean-Francois de Galaup, comte de La Perouse",
            VesselName = "La Boussole / L'Astrolabe",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-4.49,48.39],[-17.00,28.00],[-30.00,-5.00],[-67.00,-55.98],[-75.00,-33.00],[-109.37,-27.12],[-155.50,19.88],[-139.75,58.65],[-121.89,36.60],[-170.00,10.00],[113.55,22.20],[120.98,14.60],[129.88,32.75],[142.00,46.00],[158.65,53.02],[-170.80,-14.28],[151.21,-33.86],[167.00,-12.30]]}",
            Summary = "Commissioned by Louis XVI as France's answer to Captain Cook, La Perouse departed Brest on 1 August 1785 with two frigates and 220 men on the most ambitious scientific expedition of the 18th century. After rounding Cape Horn, the expedition surveyed the Pacific coast from Chile to Alaska, where 21 men drowned in the tidal currents at Lituya Bay. La Perouse crossed the Pacific to Macau, explored the Sea of Japan, charted the strait between Sakhalin and Hokkaido that still bears his name, and reached Kamchatka before turning south. After losing twelve men in a clash with Samoans on Tutuila, the expedition reached Botany Bay on 26 January 1788 -- the very day the British First Fleet was founding Sydney. La Perouse departed Botany Bay on 10 March and was never seen again. The wreckage of both ships was finally identified on the reefs of Vanikoro in the Solomon Islands in 1827, though the fate of the crew remains a mystery.",
            CreatedDate = now,
        };

        // ── 4. First Fleet to Australia (1787-1788) ─────────────
        yield return new FamousVoyage
        {
            Slug = "first-fleet-australia-1787",
            Title = "The First Fleet to Australia",
            StartYear = 1787,
            EndYear = 1788,
            PersonName = "Captain Arthur Phillip",
            VesselName = "HMS Sirius (flagship), ten other vessels",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.09,50.79],[-9.00,38.00],[-16.00,28.00],[-23.50,16.00],[-43.17,-22.91],[-34.00,-33.50],[18.42,-33.92],[115.86,-31.95],[147.33,-42.88],[151.21,-33.86]]}",
            Summary = "On 13 May 1787, eleven ships carrying over 1,400 people -- some 775 convicts, along with marines, officers, and their families -- departed Portsmouth under Captain Arthur Phillip to establish the first European settlement in Australia. The fleet called at Tenerife, Rio de Janeiro, and Cape Town for provisions before the long final leg across the southern Indian Ocean. After a voyage of over 15,000 miles lasting eight months, the First Fleet arrived at Botany Bay on 18-20 January 1788, but finding the site unsuitable, Phillip moved the settlement to the magnificent harbor of Port Jackson (Sydney) on 26 January. The date is now commemorated as Australia Day, marking the founding of the penal colony that would grow into a nation.",
            CreatedDate = now,
        };

        // ── 5. Matthew Flinders' Circumnavigation of Australia (1801-1803)
        yield return new FamousVoyage
        {
            Slug = "flinders-australia-circumnavigation-1801",
            Title = "Flinders' Circumnavigation of Australia",
            StartYear = 1801,
            EndYear = 1803,
            PersonName = "Captain Matthew Flinders",
            VesselName = "HMS Investigator",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-4.14,50.38],[-17.00,28.00],[-25.00,0.00],[18.42,-33.92],[115.86,-31.95],[116.50,-34.00],[121.00,-34.00],[130.00,-32.00],[136.00,-35.50],[138.60,-34.93],[140.00,-38.00],[145.00,-38.50],[147.33,-42.88],[151.21,-33.86],[153.00,-27.47],[149.00,-23.44],[145.77,-16.92],[142.50,-10.70],[136.00,-12.00],[130.00,-12.50],[125.00,-14.00],[120.00,-16.00],[115.00,-22.00],[113.50,-24.00],[115.86,-31.95],[57.55,-20.10]]}",
            Summary = "Matthew Flinders departed England in July 1801 in the aging sloop HMS Investigator with orders from the Admiralty to complete the first full survey of the Australian coastline. Accompanied by the botanist Robert Brown and the Aboriginal navigator Bungaree, Flinders charted the southern coast from Cape Leeuwin to Sydney, discovering and naming Spencer Gulf, Gulf St Vincent, and Kangaroo Island. He then sailed north inside the Great Barrier Reef, rounded Cape York, and continued along the northern and western coasts back to Sydney, completing the circumnavigation in July 1803. Flinders was the first to use the name 'Australia' in print (in his 1814 publication 'A Voyage to Terra Australis'), replacing the older 'New Holland.' Tragically, his return to England was delayed by six and a half years of imprisonment on Mauritius by the French, and he died at age forty, just one day after his masterwork was finally published.",
            CreatedDate = now,
        };

        // ── 6. HMS Beagle with Darwin (1831-1836) ───────────────
        yield return new FamousVoyage
        {
            Slug = "beagle-darwin-voyage-1831",
            Title = "HMS Beagle with Darwin",
            StartYear = 1831,
            EndYear = 1836,
            PersonName = "Captain Robert FitzRoy / Charles Darwin (naturalist)",
            VesselName = "HMS Beagle",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-4.14,50.38],[-16.50,32.75],[-23.50,16.00],[-23.50,14.90],[-35.00,-8.00],[-43.17,-22.91],[-58.00,-38.00],[-64.00,-42.00],[-67.00,-55.98],[-75.00,-33.00],[-72.00,-13.50],[-90.50,-0.90],[-109.37,-27.12],[-149.50,-17.55],[-174.00,-18.00],[174.00,-18.00],[151.21,-33.86],[115.86,-31.95],[57.55,-20.10],[18.42,-33.92],[-25.00,0.00],[-4.14,50.38]]}",
            Summary = "HMS Beagle departed Plymouth on 27 December 1831 under Captain Robert FitzRoy, carrying the twenty-two-year-old Charles Darwin as gentleman naturalist on what would become the most consequential scientific voyage in history. Over nearly five years, Darwin collected specimens and made geological observations across South America, the Galapagos Islands, Tahiti, New Zealand, Australia, and the Indian Ocean. His study of finch species on the Galapagos, combined with observations of geological uplift along the Chilean coast and fossil beds in Patagonia, provided the empirical foundation for his theory of evolution by natural selection, published in 'On the Origin of Species' in 1859. FitzRoy's meticulous hydrographic surveys of the South American coast remained in use by the Royal Navy for over a century.",
            CreatedDate = now,
        };

        // ── 7. Dutch Brouwer Route to Batavia (1611+) ───────────
        yield return new FamousVoyage
        {
            Slug = "brouwer-route-batavia-1611",
            Title = "Brouwer Route: The Roaring Forties to Batavia",
            StartYear = 1611,
            EndYear = 1611,
            PersonName = "Hendrik Brouwer",
            VesselName = "VOC East Indiaman (various)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[4.90,52.37],[-5.00,48.00],[-17.00,28.00],[-23.50,16.00],[-25.00,0.00],[18.42,-33.92],[30.00,-38.00],[50.00,-40.00],[70.00,-40.00],[90.00,-38.00],[105.00,-35.00],[110.00,-30.00],[112.00,-20.00],[108.00,-10.00],[106.85,-6.12]]}",
            Summary = "In 1611, Dutch navigator Hendrik Brouwer discovered that VOC ships could dramatically shorten the voyage from the Cape of Good Hope to Batavia by sailing east through the Roaring Forties rather than following the traditional route north along the African coast and across the Indian Ocean via India. By exploiting the powerful westerly winds between 35 and 40 degrees south latitude, Brouwer cut the passage from twelve months to roughly six. The VOC made the Brouwer Route mandatory for all its vessels in 1616, transforming the economics of the spice trade. The route's one dangerous feature was the need to turn north at exactly the right moment -- ships that overshot their longitude in the pre-chronometer era risked being wrecked on the uncharted coast of Western Australia, as happened to the Batavia in 1629, the Vergulde Draeck in 1656, and the Zuytdorp in 1712.",
            CreatedDate = now,
        };

        // ── 8. Battle of the Nile / Nelson's pursuit (1798) ─────
        yield return new FamousVoyage
        {
            Slug = "nelson-nile-pursuit-1798",
            Title = "Nelson's Pursuit to the Battle of the Nile",
            StartYear = 1798,
            EndYear = 1798,
            PersonName = "Rear Admiral Horatio Nelson",
            VesselName = "HMS Vanguard (flagship) and thirteen other ships of the line",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.09,50.79],[-5.00,36.00],[5.93,43.12],[8.00,39.00],[10.00,37.00],[15.00,38.00],[15.29,37.07],[18.00,35.00],[21.00,33.00],[25.00,35.50],[28.00,35.00],[25.00,33.00],[21.00,35.00],[15.29,37.07],[38.00,35.00],[30.05,31.20]]}",
            Summary = "In May 1798, the Admiralty dispatched Rear Admiral Horatio Nelson into the Mediterranean with fourteen ships of the line to find and destroy Napoleon's armada, which had sailed from Toulon with 40,000 troops bound for an unknown destination. Nelson's pursuit became one of the great naval detective stories -- he chased the French fleet across the Mediterranean, arrived at Alexandria before them, found the harbor empty, sailed back to Sicily, received intelligence, and raced east again. On 1 August 1798, Nelson finally discovered the French fleet anchored in Aboukir Bay near the mouth of the Nile. In a devastating night action, his captains doubled the French line and destroyed or captured eleven of thirteen ships of the line, stranding Napoleon's army in Egypt. The Battle of the Nile shattered French naval power in the Mediterranean and established Nelson as the foremost admiral of the age.",
            CreatedDate = now,
        };

        // ── 9. Manila Galleon Trade Route (1565-1815) ───────────
        yield return new FamousVoyage
        {
            Slug = "manila-galleon-trade-route-1565",
            Title = "The Manila Galleon Trade Route",
            StartYear = 1565,
            EndYear = 1815,
            PersonName = "Andres de Urdaneta (discoverer of return route) / Various",
            VesselName = "Manila Galleon (various nao de China)",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-99.89,16.86],[-105.00,16.00],[-120.00,13.00],[-140.00,10.00],[-155.00,10.00],[-170.00,10.00],[180.00,10.00],[160.00,12.00],[140.00,13.00],[120.98,14.60],[120.98,14.60],[125.00,18.00],[135.00,28.00],[145.00,35.00],[155.00,38.00],[170.00,40.00],[-170.00,42.00],[-150.00,40.00],[-135.00,38.00],[-120.00,34.00],[-110.00,25.00],[-99.89,16.86]]}",
            Summary = "The Manila Galleon route, operated from 1565 to 1815, was the longest continuously running maritime trade route in history, connecting Acapulco in New Spain to Manila in the Philippines across the vast Pacific Ocean. The westward passage, following the trade winds near 13 degrees north, typically took three to four months. The return voyage, pioneered by the Augustinian friar Andres de Urdaneta in 1565, sailed north to catch the Kuroshio Current and westerly winds near 40 degrees north before running south down the California coast -- a grueling five to six month passage that often killed a third of the crew from scurvy. The galleons carried Chinese silk, porcelain, and spices westward and Mexican silver eastward, creating the first permanent commercial link across the Pacific and funneling an estimated one-third of all New World silver into the Chinese economy.",
            CreatedDate = now,
        };

        // ── 10. Roggeveen discovers Easter Island (1722) ────────
        yield return new FamousVoyage
        {
            Slug = "roggeveen-easter-island-1722",
            Title = "Roggeveen Discovers Easter Island",
            StartYear = 1722,
            EndYear = 1722,
            PersonName = "Jacob Roggeveen",
            VesselName = "Arend (flagship), Thienhoven, Afrikaansche Galei",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[4.90,52.37],[-5.00,48.00],[-17.00,28.00],[-23.50,16.00],[-30.00,0.00],[-43.17,-22.91],[-57.00,-43.00],[-67.00,-55.98],[-75.00,-45.00],[-85.00,-33.00],[-100.00,-28.00],[-109.37,-27.12],[-120.00,-20.00],[-140.00,-15.00],[-149.50,-17.55],[-170.00,-15.00],[167.00,-16.00],[106.85,-6.12]]}",
            Summary = "Dutch navigator Jacob Roggeveen departed the Netherlands in August 1721 with three ships of the West India Company, seeking the hypothetical southern continent Terra Australis. After passing through the Strait of Le Maire and rounding Cape Horn, Roggeveen sailed northwest across the Pacific and on Easter Sunday, 5 April 1722, sighted a small, treeless island at 27 degrees south -- the most isolated inhabited place on earth, over 2,000 miles from the nearest population center. The Dutch found a Polynesian population of several thousand living among hundreds of enormous stone statues (moai), some towering over thirty feet, which astonished the European visitors. Roggeveen named the island Paasch-Eyland (Easter Island) and continued west through the Tuamotus and Samoa before reaching Batavia, where the VOC confiscated his ships for trespassing on their trading monopoly.",
            CreatedDate = now,
        };

        // ── 11. Charles Wilkes US Exploring Expedition (1838-1842)
        yield return new FamousVoyage
        {
            Slug = "wilkes-us-exploring-expedition-1838",
            Title = "Wilkes' United States Exploring Expedition",
            StartYear = 1838,
            EndYear = 1842,
            PersonName = "Lieutenant Charles Wilkes",
            VesselName = "USS Vincennes (flagship) and five others",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-73.97,40.75],[-28.00,38.50],[-23.50,16.00],[-43.17,-22.91],[-67.00,-55.98],[-75.00,-33.00],[-80.00,-18.00],[-149.50,-17.55],[-174.00,-18.00],[151.21,-33.86],[140.00,-50.00],[120.00,-65.00],[100.00,-66.00],[80.00,-65.00],[151.21,-33.86],[174.00,-41.27],[-175.00,-15.00],[-155.50,19.88],[-122.40,37.80],[-130.00,45.00],[-122.00,48.50],[-155.50,19.88],[-109.37,-27.12],[-67.00,-55.98],[-43.17,-22.91],[-73.97,40.75]]}",
            Summary = "Lieutenant Charles Wilkes departed Norfolk, Virginia in August 1838 commanding six vessels and 346 men on the largest exploring expedition the United States had ever mounted. Over nearly four years the squadron surveyed vast stretches of the Pacific, including Samoa, Fiji (where two officers were killed and eaten), and the Hawaiian Islands. Most significantly, in January 1840 Wilkes sailed along 1,500 miles of the Antarctic coast, providing sufficient evidence to confirm Antarctica as a continent -- a claim disputed by the British and French but now vindicated by the naming of Wilkes Land. The expedition also surveyed the Pacific Northwest coast from the Columbia River to Puget Sound, strengthening American claims to Oregon. Wilkes returned to New York in June 1842 having circumnavigated the globe and amassed scientific collections so vast they formed the nucleus of the Smithsonian Institution.",
            CreatedDate = now,
        };

        // ── 12. Battle of Trafalgar approach (1805) ─────────────
        yield return new FamousVoyage
        {
            Slug = "nelson-trafalgar-approach-1805",
            Title = "Nelson's Fleet Movements Before Trafalgar",
            StartYear = 1805,
            EndYear = 1805,
            PersonName = "Vice Admiral Horatio Nelson",
            VesselName = "HMS Victory (flagship) and twenty-six other ships of the line",
            TrackGeoJson = @"{""type"":""LineString"",""coordinates"":[[-1.09,50.79],[-5.00,36.00],[5.93,43.12],[10.00,39.00],[7.00,38.00],[3.00,39.50],[1.30,38.90],[-1.00,38.00],[-4.00,36.50],[-15.40,28.10],[-25.00,20.00],[-40.00,15.00],[-61.37,15.42],[-61.37,15.42],[-40.00,20.00],[-15.40,28.10],[-5.37,36.13],[-6.30,36.53]]}",
            Summary = "The naval campaign leading to Trafalgar was one of the greatest strategic chases in maritime history. In early 1805, Nelson blockaded the French fleet at Toulon while Villeneuve planned to break out and combine with the Spanish fleet for an invasion of England. When Villeneuve escaped in March, Nelson pursued him across the Atlantic to the West Indies and back, covering thousands of miles in a fruitless stern chase before finally cornering the Combined Fleet at Cadiz. On 21 October 1805, Nelson attacked in two columns perpendicular to the enemy line -- a revolutionary tactic that sacrificed the traditional advantages of the weather gauge for a decisive close-quarters melee. The British captured seventeen enemy ships and destroyed another (the Achille blew up) without losing a single vessel of their own, but Nelson was struck by a musket ball fired from the rigging of the French ship Redoutable and died aboard Victory as the battle ended. Trafalgar ended Napoleon's invasion threat and established British naval supremacy for the next century.",
            CreatedDate = now,
        };
    }
}
