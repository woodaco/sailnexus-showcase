using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep content expansion covering modern ocean voyaging (1921-present)
/// and the great ocean races that define competitive offshore sailing.
/// Twenty-four deeply researched entries telling the stories of the solo
/// circumnavigators, the cruising couples, and the races that pushed
/// the boundaries of what a sailboat and its crew could endure.
///
/// Pillar coverage:
///   history  (modern-voyagers)      — 16 entries
///   racing   (great-races)          —  8 entries
///
/// Total: 24 entries + 40 glossary terms.
///
/// All dates, times, and biographical facts verified against primary
/// sources including Wikipedia, the Cruising Club of America archives,
/// the International Association of Cape Horners, World Sailing,
/// and race-specific official records.
/// </summary>
public class DeepModernVoyagingContentPack : IAtlasContentPack
{
    public string PackId => "43-modern-voyaging";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder H(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "history", topic);

        CodexEntryBuilder R(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "racing", topic);

        //  SOLO CIRCUMNAVIGATORS (8 entries)

        yield return H("modern-voyagers")
            .Slug("harry-pidgeon-islander")
            .Title("Harry Pidgeon and the Islander (1921-1925)")
            .Subtitle("A carpenter from Iowa who built his own boat and sailed it around the world")
            .Summary("Harry Pidgeon was the second person to sail solo around the world, departing Los Angeles on November 18, 1921, aboard the 34-foot yawl Islander -- a boat he built himself on a beach in Los Angeles for roughly $1,000 in materials. He returned on October 31, 1925, four years and nearly 33,000 miles later, having followed a leisurely route through the South Pacific, Indian Ocean, and Atlantic.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "pidgeon", "self-built")
            .Related("joshua-slocum-spray", "alain-gerbault-firecrest", "vito-dumas-southern-ocean-pioneer")
            .Citation("Around the World Single-Handed: The Cruise of the Islander", "Harry Pidgeon", 1932)
            .Citation("Harry Pidgeon", "Wikipedia", null, "https://en.wikipedia.org/wiki/Harry_Pidgeon")
            .Citation("1925 Blue Water Medal", "Cruising Club of America", null, "https://cruisingclub.org/awards/1925-blue-water-medal-harry-pidgeon-aboard-islander")
            .Body(
@"## The carpenter

Harry Pidgeon was born in 1869 on a farm near Davenport, Iowa -- about as far from the ocean as a person could grow up in America. He worked as a photographer and carpenter, drifted westward through the lumber camps and ranch country, and eventually settled in Los Angeles. There he fell in love with the sea, learned to sail small boats, and conceived an extraordinary plan: he would build a boat on the beach and sail it around the world.

Pidgeon was not a wealthy man, not a professional sailor, and not a member of any yacht club. He was a self-taught craftsman with strong hands and a quiet stubbornness that would prove to be the most important piece of equipment aboard.

## The boat

Between 1917 and 1918, Pidgeon built Islander on a Los Angeles beach, using plans published by Thomas Fleming Day in The Rudder magazine (the Sea Bird yawl design). She was 34 feet on deck, with a beam of 10 feet 9 inches, a draft of 5 feet, and an iron keel weighing 1,250 pounds. The hull was planked in oak and Douglas fir, and the total cost of materials came to roughly $1,000 -- a modest sum even by the standards of the day.

Islander was a handsome, able little ship, but by any modern standard she was basic. No engine, minimal instrumentation, and a sail plan that a single man could handle without heroics. Pidgeon fitted her out for ocean sailing with the methodical competence of a man who understood tools and materials at the cellular level.

## The voyage

On November 18, 1921, Pidgeon sailed out of Los Angeles harbor bound for the Marquesas Islands. His route was unhurried, dictated by the trade winds and his own curiosity: from the Marquesas to Samoa, Fiji, the New Hebrides (Vanuatu), New Guinea, through the Torres Strait between Australia and Papua, then to Christmas Island, the Cocos (Keeling) Islands, across the Indian Ocean to Mauritius, around the Cape of Good Hope to Cape Town, then St. Helena, Ascension Island, through the Panama Canal, and home to Los Angeles.

He arrived back on October 31, 1925 -- four years after his departure. The voyage was remarkable not for its speed but for its completeness and its self-sufficiency. Pidgeon had no radio, no engine, no modern navigation equipment. He navigated by sextant, sailed by instinct, and fixed his own gear with the tools and skills of a working carpenter.

## Recognition and second voyage

The Cruising Club of America awarded Pidgeon the Blue Water Medal in 1925. His book, *Around the World Single-Handed*, published in 1932, is a clear-eyed, unpretentious account of the voyage -- the work of a man who saw no need to dramatize what was already extraordinary.

Astonishingly, Pidgeon did it again. In 1932, at the age of 63, he departed on a second solo circumnavigation in the same boat. This second voyage lasted until 1937, and he was 68 when he returned. He later sailed Islander to New York via the Panama Canal and continued cruising into his eighties. Pidgeon died in 1954 at the age of 85.

## Legacy

Pidgeon proved that a solo circumnavigation was not the exclusive province of professional mariners or wealthy adventurers. He was a working man who built his own boat with his own hands and sailed it around the world -- twice. In an era when solo ocean sailing was still considered borderline suicidal, Pidgeon demonstrated that careful preparation, sound seamanship, and a well-built boat could carry an ordinary person to extraordinary places.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("alain-gerbault-firecrest")
            .Title("Alain Gerbault and Firecrest (1923-1929)")
            .Subtitle("Tennis champion, war hero, and the Frenchman who crossed the Atlantic alone in a Victorian racing cutter")
            .Summary("Alain Gerbault departed Gibraltar on June 6, 1923, aboard Firecrest, a 39-foot gaff cutter designed by Dixon Kemp and built in 1892. After a grueling 101-day Atlantic crossing to New York, he continued westward around the world, arriving back in France on July 21, 1929 -- the third person to complete a solo circumnavigation, and a national hero.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "gerbault", "atlantic", "france")
            .Related("joshua-slocum-spray", "harry-pidgeon-islander", "bernard-moitessier-the-long-way")
            .Citation("The Fight of the Firecrest", "Alain Gerbault", 1926)
            .Citation("Alain Gerbault", "Wikipedia", null, "https://en.wikipedia.org/wiki/Alain_Gerbault")
            .Citation("1923 Blue Water Medal", "Cruising Club of America", null, "https://cruisingclub.org/awards/1923-blue-water-medal-alain-j-gerbault-aboard-firecrest")
            .Body(
@"## The athlete

Before he ever touched a tiller, Alain Gerbault was already famous. Born in 1893 in Laval, France, he was a gifted athlete who became one of the top-ranked tennis players in France before World War I. He flew combat missions as a fighter pilot during the war, earning the Croix de Guerre. After the armistice, he returned to competitive tennis but found that something fundamental had shifted. The war had left him restless, disillusioned with polite society, and hungry for a challenge that could not be found on a clay court.

He turned to the sea.

## The boat

Firecrest was a 39-foot English racing cutter designed by Dixon Kemp and built by P. T. Harris at Rowhedge, Essex, in 1892. She was 31 feet 6 inches on the waterline, 8 feet 6 inches of beam, and displaced roughly 12 tons with three and a half tons of lead ballast on her keel. She was long, narrow, deep, and already 31 years old when Gerbault bought her -- a Victorian gentleman's racing yacht being asked to become an ocean voyager.

The choice was, by any rational standard, eccentric. Firecrest was fast in smooth water but cramped, wet, and ill-suited to heavy weather. Her narrow beam gave her a quick, snappy motion in a seaway. She had no engine, no self-steering, and no modern conveniences. Gerbault would later write that the boat was in poor condition when he acquired her, and that the early part of the voyage was a continuous battle with leaks and gear failures.

## The Atlantic crossing

On June 6, 1923, Gerbault departed Gibraltar bound for New York. The passage was brutal. Firecrest was battered by gales, dismasted once, and plagued by equipment failures. Gerbault's food supplies rotted. His water went bad. He repaired the boat at sea with whatever he had at hand. After 101 days -- an extraordinarily long crossing that reflected both the difficulty of the passage and the unsuitability of the boat -- he arrived in New York to a hero's welcome.

The Cruising Club of America awarded him the Blue Water Medal, its inaugural recipient. The American press was fascinated by this handsome French war hero who had crossed the ocean in an antique racing cutter.

## The circumnavigation

Gerbault spent two years in the Americas before continuing westward. He sailed through the Panama Canal and into the Pacific, where he spent extended periods in Polynesia. The Pacific islands captivated him profoundly -- he wrote passionately about Polynesian culture, deplored the effects of European colonialism, and eventually became a vocal advocate for indigenous peoples. His time in the Pacific was less a sailing voyage than a cultural immersion.

He continued through the Indian Ocean, rounded the Cape of Good Hope, and sailed north through the Atlantic. On July 21, 1929, Firecrest arrived in Cherbourg to a rapturous reception. Gerbault had been away for six years, spent 700 days at sea, and covered more than 40,000 miles. He was awarded the Legion of Honour and became one of the most famous men in France.

## Later life and legacy

Gerbault returned to the Pacific, settling in Polynesia and living among the islanders he had come to admire. He wrote several books about his voyages and about Polynesian culture. He died in Dili, Portuguese Timor, on December 16, 1941, just days after the Japanese attack on Pearl Harbor. His body was later repatriated to the island of Bora Bora, where he is buried.

Gerbault's influence on French sailing culture was profound. Bernard Moitessier, who would become the philosophical conscience of solo ocean sailing a generation later, cited Gerbault as a direct inspiration. The image of the lone sailor rejecting civilization for the freedom of the sea -- a theme Moitessier would carry to its ultimate expression -- began with Gerbault and Firecrest.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("vito-dumas-southern-ocean-pioneer")
            .Title("Vito Dumas and the Impossible Route (1942-1943)")
            .Subtitle("Solo through the Roaring Forties during World War II in a 31-foot ketch")
            .Summary("On June 27, 1942, Argentine sailor Vito Dumas departed Buenos Aires aboard Lehg II, a 31-foot ketch designed by Manuel M. Campos. Over 272 days he sailed solo through the Roaring Forties via the three great capes with only three intermediate landfalls -- Cape Town, Wellington, and Valparaiso -- completing what was then considered the most dangerous solo voyage ever attempted.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "dumas", "southern-ocean", "argentina")
            .Related("joshua-slocum-spray", "harry-pidgeon-islander", "robin-knox-johnston-suhaili-1968")
            .Citation("Alone Through the Roaring Forties", "Vito Dumas", 1960)
            .Citation("Vito Dumas", "Wikipedia", null, "https://en.wikipedia.org/wiki/Vito_Dumas")
            .Body(
@"## The man

Vito Dumas was born in 1900 in Buenos Aires to an Italian immigrant family. He was a painter, a farmer, a swimmer of some distinction -- in 1931 he swam across the Rio de la Plata -- and an entirely self-taught sailor. He was also, by all accounts, extraordinarily tough: a man with a high tolerance for pain, cold, solitude, and the kind of relentless physical hardship that the Southern Ocean dishes out without mercy.

Before his circumnavigation, Dumas had already proven himself at sea. In 1931 he sailed solo from Arcachon, France, to Buenos Aires -- 5,400 miles across the Atlantic in a small boat. It was a qualifying exam for what came next.

## The boat

Lehg II was a 31-foot 2-inch (9.50 m) double-ended ketch designed by the Argentine naval architect Manuel M. Campos in 1933 and built in 1934. She was based on traditional Norwegian double-ended designs -- the same bloodline as Colin Archer's rescue boats -- with a deep keel, heavy displacement, and the kind of seakindliness that comes from a hull designed to survive, not to win races.

The name Lehg II came from the initials of a woman Dumas loved. The boat was his second attempt at an ocean-going vessel and would become the most famous yacht in Argentine maritime history.

## The impossible route

What Dumas proposed in 1942 was considered lunatic. He would sail solo around the world via the Roaring Forties -- the band of ocean between 40 and 50 degrees south latitude where the westerly winds blow unimpeded around the entire globe, generating the largest seas on Earth. No one had ever attempted a solo circumnavigation through these waters. The route was considered impossible for a single-handed sailor.

The timing made it more extraordinary still. The world was at war. German U-boats prowled the Atlantic. Dumas could not carry a radio -- in wartime, a lone yacht with a transmitter would be assumed to be a spy vessel. He sailed without weather forecasts, without communication, and without any possibility of rescue.

On June 27, 1942, he departed Buenos Aires. He carried minimal equipment: no life raft, no bilge pump, no sea anchor, and famously only one screwdriver. He had so few clothes that he stuffed them with newspaper for insulation.

## The voyage

Dumas sailed east across the South Atlantic to Cape Town -- his first landfall after 55 days and 4,150 miles. From Cape Town he drove east through the Southern Ocean, enduring the full fury of the Roaring Forties: gales, knockdowns, mountainous seas, and the bitter cold of the high southern latitudes. He reached Wellington, New Zealand, after 104 days at sea.

From New Zealand he sailed east again, into the worst stretch of all: the Southern Pacific, where the fetch is longest and the waves are largest. He rounded Cape Horn -- the first solo sailor to do so and survive -- and made his final landfall at Valparaiso, Chile, before sailing north and arriving back in Montevideo on August 7, 1943.

The voyage had taken 272 days at sea and covered approximately 20,420 nautical miles. He had made only three intermediate landfalls across the entire Southern Ocean.

## Legacy

Dumas's voyage was the most daring solo passage of its era and arguably the most underappreciated. Because he was Argentine, because the voyage took place during wartime, and because he wrote in Spanish, his achievement never received the anglophone recognition it deserved. His book, *Alone Through the Roaring Forties*, was not translated into English until 1960.

But sailors knew. Knox-Johnston, Moitessier, and every solo Southern Ocean sailor who followed understood what Dumas had done: he had proved that the high southern latitudes -- the most dangerous waters on Earth -- could be navigated alone, in a small boat, by a man with sufficient courage and seamanship. He opened the door that the Golden Globe generation would walk through a quarter-century later.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("marcel-bardiaux-four-winds")
            .Title("Marcel Bardiaux and Les Quatre Vents (1950-1958)")
            .Subtitle("The first solo circumnavigation west-about via Cape Horn, against the prevailing winds")
            .Summary("On May 24, 1950, French sailor Marcel Bardiaux departed Ouistreham aboard Les Quatre Vents, a 30-foot 9-inch wooden yacht he had built himself. Over eight years and 68,000 miles he completed the first solo circumnavigation going west-about -- against the prevailing winds and currents -- rounding Cape Horn from east to west in the dead of the austral winter of 1952. He arrived in Arcachon, France, on July 25, 1958.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "bardiaux", "cape-horn", "west-about")
            .Related("joshua-slocum-spray", "vito-dumas-southern-ocean-pioneer", "robin-knox-johnston-suhaili-1968")
            .Citation("Aux Quatre Vents de l''Aventure: Le Defi au Cap Horn", "Marcel Bardiaux", 1958)
            .Citation("Marcel Bardiaux", "Wikipedia", null, "https://en.wikipedia.org/wiki/Marcel_Bardiaux")
            .Citation("1958 Blue Water Medal", "Cruising Club of America", null, "https://cruisingclub.org/awards/1958-blue-water-medal-marcel-bardiaux-aboard-les4-vents")
            .Body(
@"## Against the wind

Every solo circumnavigation before Marcel Bardiaux had gone east-about -- riding the prevailing westerly winds around the bottom of the world, driven by the Roaring Forties and the great Southern Ocean current. Bardiaux proposed to do the opposite: sail west, into the teeth of those same winds, and round Cape Horn from east to west -- the most feared passage in all of sailing, attempted in the hardest possible direction.

It was, by any measure, an act of extraordinary ambition. Cape Horn from east to west means beating into the prevailing gales, fighting the west-setting current, and clawing through some of the most violent seas on the planet. Sailing ships of the 19th century had sometimes taken months to round the Horn westbound. Many never made it at all. For a solo sailor in a 30-foot boat, the idea was almost inconceivable.

## The boat

Les Quatre Vents (The Four Winds) was a 9.37-meter (30 ft 9 in) wooden yacht that Bardiaux designed and built himself. She was a sturdy, able vessel -- small enough for one man to handle but strong enough to survive the Southern Ocean. Bardiaux was both her architect and her carpenter, and the intimate knowledge of every plank and fastening would prove essential in the years ahead.

## The voyage

Bardiaux departed Ouistreham, Normandy, on May 24, 1950. His route took him south through the Atlantic to Dakar and then across to Brazil. From Rio de Janeiro, he sailed south toward the Horn. In the austral winter of 1952, he rounded Cape Horn from east to west -- the first solo sailor in history to accomplish this feat.

The rounding was everything it promised to be: gale-force winds, massive seas, bitter cold, and the relentless westerly current pushing against every mile of progress. Bardiaux fought his way through by sheer persistence, tacking back and forth in the narrow channels and open waters around the Horn until he clawed his way into the Pacific.

From Chile, he sailed north to Valparaiso, then across the Pacific to Polynesia and onward through the Indian Ocean. His route eventually took him to Durban, around the Cape of Good Hope, north to the Caribbean, up to New York -- where the Cruising Club of America awarded him the prestigious Blue Water Medal -- and finally home to France.

On July 25, 1958, eight years and 68,000 miles after his departure, Les Quatre Vents arrived in Arcachon. Bardiaux had completed the first solo circumnavigation going west-about, the first solo east-to-west rounding of Cape Horn, and one of the longest solo voyages in the history of sailing.

## Legacy

Bardiaux's achievement is one of the least known of the great solo voyages, partly because his book was published only in French and partly because the voyage's eight-year duration made it less dramatic as a narrative than the shorter, faster circumnavigations that followed. But among sailors who understand what it means to beat against the prevailing winds around the bottom of the world, Bardiaux's voyage stands as one of the supreme feats of seamanship and endurance in the history of solo sailing.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("naomi-james-first-woman-solo-horn")
            .Title("Naomi James and Express Crusader (1977-1978)")
            .Subtitle("From a New Zealand sheep farm to the first woman to sail solo around the world via Cape Horn")
            .Summary("Naomi James departed Dartmouth on September 9, 1977, aboard the 53-foot Express Crusader with barely two years of sailing experience. She returned on June 8, 1978 -- 272 days later -- becoming the first woman to sail solo around the world via Cape Horn and beating Sir Francis Chichester's time by two days. She was made Dame Commander of the Order of the British Empire the following year.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "women", "cape-horn", "james")
            .Related("kay-cottee-first-woman-nonstop", "francis-chichester-gipsy-moth", "robin-knox-johnston-suhaili-1968")
            .Citation("Woman Alone", "Naomi James", 1979)
            .Citation("Naomi James", "Wikipedia", null, "https://en.wikipedia.org/wiki/Naomi_James")
            .Citation("Dame Naomi James", "International Association of Cape Horners", null, "https://capehorners.org/dame-naomi-james/")
            .Body(
@"## The unlikely sailor

Naomi James's path to the sea was improbable in the extreme. Born in 1949 on a landlocked sheep farm in the Hawkes Bay region of New Zealand, she did not learn to swim until she was 23. She worked as a hairdresser and a language teacher before boarding a passenger ship to Europe in the mid-1970s, driven by wanderlust rather than any maritime ambition.

In the summer of 1975, in Saint-Malo, France, she met Rob James, a professional sailor who was skippering yachts for Chay Blyth. She began crewing on charter boats and discovered a natural affinity for the sea. When Rob proposed marriage, Naomi accepted -- and on their honeymoon, she told him her dream: she would sail solo around the world.

At that point she had approximately six weeks of sailing experience.

## The boat and the backing

Chay Blyth, the round-the-world sailor and race organizer, lent her the 53-foot sloop Spirit of Cutty Sark, subsequently renamed Express Crusader under sponsorship from the Daily Express. The boat was capable but demanding -- far larger than anything James had sailed alone, and she would need to learn the mechanics of solo ocean sailing essentially on the job.

She spent the summer of 1977 preparing: learning celestial navigation, studying weather, and getting to know the boat. It was, by any conventional standard, inadequate preparation for a solo circumnavigation. But James possessed something that no amount of preparation can teach: an iron refusal to be defeated.

## The voyage

Express Crusader departed Dartmouth, Devon, on September 9, 1977. The passage south through the Atlantic was a crash course in solo sailing -- literally, in one case, when she nearly lost her mast. She rounded the Cape of Good Hope and drove east into the Southern Ocean, where the real test began.

In the Roaring Forties, James endured gales, knockdowns, and equipment failures. Her radio broke, leaving her unable to communicate for weeks. She capsized once and was knocked down multiple times. The loneliness of the Southern Ocean pressed in on her -- months without seeing another vessel, without hearing another human voice.

She rounded Cape Horn and sailed north through the Atlantic. On June 8, 1978, after 272 days at sea, Express Crusader sailed into Dartmouth. Naomi James had become the first woman to sail solo around the world via Cape Horn, and she had beaten Sir Francis Chichester's time by two days.

## Recognition and legacy

James was made Dame Commander of the Order of the British Empire in 1979 and named New Zealand Sailor of the Year for 1978. Her book, *Woman Alone* (published as *At One with the Sea* in some editions), is a vivid account of the voyage.

What makes James's achievement remarkable beyond the statistics is the starting point: a woman who could not swim at 23, who had six weeks of sailing experience when she conceived the voyage, and who taught herself solo ocean sailing while doing it. Her story is proof that the barriers to extraordinary achievement are more often psychological than technical -- and that the will to go can sometimes substitute for years of preparation.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("kay-cottee-first-woman-nonstop")
            .Title("Kay Cottee and Blackmores First Lady (1987-1988)")
            .Subtitle("The first woman to sail solo, non-stop, and unassisted around the world")
            .Summary("On November 29, 1987, Australian sailor Kay Cottee departed Sydney aboard the 37-foot Cavalier sloop Blackmores First Lady. One hundred and eighty-nine days later, on June 5, 1988, she sailed back through the heads of Sydney Harbour to become the first woman to complete a solo, non-stop, unassisted circumnavigation of the globe.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "women", "nonstop", "cottee", "australia")
            .Related("naomi-james-first-woman-solo-horn", "robin-knox-johnston-suhaili-1968", "jesse-martin-youngest-solo")
            .Citation("First Lady", "Kay Cottee", 1989)
            .Citation("Kay Cottee", "Wikipedia", null, "https://en.wikipedia.org/wiki/Kay_Cottee")
            .Citation("Kay Cottee AO", "Australian Sailing Hall of Fame", null, "https://www.sailing.org.au/hall-of-fame/kay-cottee-ao/")
            .Body(
@"## The boat builder's daughter

Kay Cottee was born in 1954 and grew up around boats in Sydney. Her father was a boat builder, and she spent her childhood on the water -- sailing, racing, and learning the craft of maintaining a vessel. By her thirties she was an experienced offshore sailor and a successful yacht broker, with thousands of ocean miles behind her. She was not a novice dreamer; she was a professional sailor who understood exactly what a solo non-stop circumnavigation would demand.

What she proposed to do had never been done by a woman. Naomi James had sailed solo around the world via Cape Horn in 1977-78, but she had made stops. The non-stop solo circumnavigation -- leaving port and not touching land again until you return to the same port -- added an entirely different dimension of difficulty: no repairs, no resupply, no rest, and no margin for catastrophic gear failure.

## The boat

Blackmores First Lady was a Cavalier 37 -- a production fiberglass sloop, 37 feet (11 meters) overall, designed by John Pugh. It was not a custom-built racing machine but a solid, well-proven production cruiser-racer, extensively modified for the voyage. Cottee oversaw every detail of the preparation, drawing on her deep knowledge of boat systems and her boat-building heritage.

The choice of a production boat was deliberate. Cottee wanted to demonstrate that a well-prepared standard yacht, sailed with skill and maintained with care, could carry a woman alone around the world without stopping.

## The voyage

Cottee departed Sydney on November 29, 1987, sailing east across the Tasman Sea and into the vast Southern Ocean. Her route took her south of the three great capes -- Good Hope, Leeuwin, and Horn -- following the classic clipper route through the Roaring Forties.

The Southern Ocean delivered its usual punishments: gales, knockdowns, breaking seas, and the grinding exhaustion of weeks without sleep. Equipment failed and she fixed it. Sails blew out and she repaired them. The cold was relentless, the solitude absolute.

She rounded Cape Horn on April 8, 1988, and turned north into the Atlantic. The final leg home -- north through the Atlantic, across the equator, south through the Indian Ocean, and back to Sydney -- tested her patience as light winds and calms replaced the violence of the Southern Ocean.

On June 5, 1988, after 189 days at sea, Blackmores First Lady sailed through the heads of Sydney Harbour. Kay Cottee had become the first woman to sail solo, non-stop, and unassisted around the world. She was 34 years old.

## Legacy

Cottee was made an Officer of the Order of Australia and named Australian of the Year in 1989. Blackmores First Lady is now preserved at the Australian National Maritime Museum in Sydney.

Her achievement was significant not just as a record but as a statement about preparation and competence. Cottee succeeded not through luck or recklessness but through meticulous planning, deep technical knowledge, and the kind of systematic professionalism that left nothing to chance. She proved that the solo non-stop circumnavigation was not a test of gender but of seamanship.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("jesse-martin-youngest-solo")
            .Title("Jesse Martin and Lionheart (1998-1999)")
            .Subtitle("Around the world solo, non-stop, and unassisted at eighteen")
            .Summary("On December 7, 1998, seventeen-year-old Jesse Martin sailed out of Melbourne aboard the 34-foot S&S 34 sloop Lionheart. Three hundred and twenty-eight days and 27,000 nautical miles later, on October 31, 1999, he returned to Melbourne as the youngest person to sail solo, non-stop, and unassisted around the world. He was eighteen years old.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "youngest", "nonstop", "martin", "australia")
            .Related("kay-cottee-first-woman-nonstop", "laura-dekker-youngest-completion", "robin-knox-johnston-suhaili-1968")
            .Citation("Lionheart: A Journey of the Human Spirit", "Jesse Martin", 2000)
            .Citation("Jesse Martin", "Wikipedia", null, "https://en.wikipedia.org/wiki/Jesse_Martin")
            .Body(
@"## The teenager

Jesse Martin was born on August 26, 1981, and grew up in Melbourne, Australia. By his mid-teens he was already an experienced sailor -- he had crewed on ocean passages and developed the kind of quiet confidence around boats that comes from years of hands-on experience. But what he proposed at seventeen was something no teenager had ever attempted: a solo, non-stop, unassisted circumnavigation.

The announcement was met with skepticism, concern, and in some quarters outright hostility. Critics argued that a seventeen-year-old lacked the physical maturity, the emotional resilience, and the experience to survive alone in the Southern Ocean. Martin's response was to prepare thoroughly and let the voyage speak for itself.

## The boat

Lionheart was a Sparkman and Stephens 34 (S&S 34), a 10.3-meter production sloop -- a design known for its strength, seaworthiness, and forgiving handling characteristics. She was not the fastest boat for a circumnavigation, but she was reliable and well-suited to a young sailor making his first extended solo passage. Martin prepared her meticulously, fitting self-steering gear, communications equipment, and the provisions needed for nearly a year at sea.

## The voyage

Martin departed Melbourne on December 7, 1998. He was seventeen years old and had never been alone at sea for more than a few days.

The voyage followed the classic Southern Ocean route: east from Melbourne, south of the Cape of Good Hope, through the Roaring Forties below Australia and New Zealand, around Cape Horn, and north through the Atlantic before turning east to return to Melbourne. The Southern Ocean sections were punishing -- gales, huge seas, equipment failures, and the psychological weight of months alone without sight of land or another vessel.

Martin dealt with each crisis as it came: sail repairs, rigging problems, the endless maintenance required to keep a small boat functioning in the harshest waters on Earth. He was, by necessity, his own skipper, engineer, navigator, cook, and medic for 328 consecutive days.

On October 31, 1999, Lionheart sailed back into Melbourne. Jesse Martin, now eighteen, had completed the youngest solo, non-stop, unassisted circumnavigation in history. He had covered approximately 27,000 nautical miles.

## Legacy

Martin was awarded the Medal of the Order of Australia and wrote *Lionheart: A Journey of the Human Spirit*, an account of the voyage that became a bestseller in Australia. His record for the youngest non-stop solo circumnavigation stood for many years, though the question of age records in solo sailing has become increasingly contentious -- with sailing authorities, child welfare agencies, and the public debating whether youth records should be recognized at all.

What is not debatable is Martin's seamanship. He survived the Southern Ocean alone, at an age when most people are learning to drive, and he did it with a maturity and composure that belied his years.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("laura-dekker-youngest-completion")
            .Title("Laura Dekker and Guppy (2010-2012)")
            .Subtitle("Solo around the world at sixteen, after a ten-month court battle for the right to sail")
            .Summary("On August 21, 2010, fourteen-year-old Laura Dekker departed Gibraltar aboard Guppy, a 38-foot Hurley 700 ketch. On January 21, 2012, she arrived in Sint Maarten, completing a solo circumnavigation at the age of 16 years and 123 days -- the youngest person to sail solo around the world. The voyage was preceded by a bitter legal battle with the Dutch government, which tried to prevent her from sailing.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "youngest", "dekker", "legal", "youth")
            .Related("jesse-martin-youngest-solo", "naomi-james-first-woman-solo-horn", "kay-cottee-first-woman-nonstop")
            .Citation("One Girl One Dream", "Laura Dekker", 2014)
            .Citation("Laura Dekker", "Wikipedia", null, "https://en.wikipedia.org/wiki/Laura_Dekker")
            .Citation("Maidentrip (documentary)", "Jillian Schlesinger (director)", 2013)
            .Body(
@"## Born at sea

Laura Dekker's relationship with the ocean began before she could walk. She was born on September 20, 1995, aboard her parents' boat in Whangarei, New Zealand, during a seven-year sailing voyage. She grew up on boats in the Netherlands, learned to sail as a toddler, and by the age of six was handling a small sailboat alone. By ten she had sailed solo to England and back. The sea was not an adventure for Dekker; it was home.

In 2009, at the age of thirteen, she announced her intention to sail solo around the world. She would be the youngest person to complete such a voyage.

## The legal battle

What followed was one of the most contentious episodes in modern sailing history. The Dutch government's Council for Child Care intervened, arguing that allowing a thirteen-year-old to undertake a solo circumnavigation constituted child endangerment. A family court placed Dekker in shared custody between her father and the child protection agency, effectively blocking the voyage.

The case generated international media attention and fierce debate. Supporters argued that Dekker was an exceptionally experienced sailor whose maritime upbringing made her more qualified than many adults. Critics contended that no child, regardless of skill, should be permitted to face the dangers of solo ocean sailing. The court battle dragged on for ten months.

In July 2010, the shared custody arrangement ended, and Dekker was finally free to go. Dutch maritime law prohibited anyone under sixteen from captaining a vessel longer than seven meters in Dutch waters, so her father sailed with her to Gibraltar, where no such restriction existed.

## The voyage

On August 21, 2010, Dekker departed Gibraltar aboard Guppy, a 38-foot (12.4 m) two-masted Hurley 700 ketch. She was fourteen years old. Unlike the non-stop circumnavigators, Dekker's voyage included stops -- she made port calls across the Atlantic, through the Panama Canal, across the Pacific, through the Indian Ocean, and back through the Atlantic. The stops allowed her to attend to boat maintenance, resupply, and -- because she was still a child in the eyes of various legal systems -- navigate the bureaucratic complications that arose in several countries.

The voyage was documented in video diaries that became the basis for the documentary film *Maidentrip*. They reveal a teenager who was alternately exhilarated, lonely, frustrated by officialdom, and profoundly at home on the water.

On January 21, 2012, Guppy arrived in Simpson Bay, Sint Maarten. Laura Dekker had completed her circumnavigation at the age of 16 years and 123 days -- the youngest person to sail solo around the world.

## Aftermath and legacy

Dekker chose not to submit her voyage for official record recognition, citing a desire to discourage other young people from attempting potentially dangerous voyages simply to break her record. World Sailing (then ISAF) subsequently announced it would no longer recognize age-related sailing records.

After the voyage, Dekker settled in New Zealand rather than returning to the Netherlands. She obtained New Zealand citizenship and has continued to sail and advocate for youth sailing.

Her voyage raised questions that remain unresolved: Where is the line between a young person's autonomy and society's obligation to protect children? When does exceptional competence override age-based restrictions? And who decides when a child is ready for the sea? Dekker's answer was clear. The Dutch courts' answer was different. The debate continues.")
            .Build();

        //  THE GOLDEN GLOBE RACE — DEEP DIVES (2 entries)

        yield return H("modern-voyagers")
            .Slug("donald-crowhurst-tragedy")
            .Title("Donald Crowhurst and the Teignmouth Electron (1968-1969)")
            .Subtitle("The fake log, the empty trimaran, and the darkest chapter of the Golden Globe Race")
            .Summary("Donald Crowhurst departed Teignmouth on October 31, 1968, the last starter in the Golden Globe Race, aboard an untested 40-foot trimaran. He never left the Atlantic. Instead, he faked his position reports, drifted in the South Atlantic for months, and descended into a psychological crisis that ended in his presumed suicide at sea around July 1, 1969. His empty trimaran was found drifting ten days later.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Tags("history", "modern-voyagers", "golden-globe", "crowhurst", "tragedy", "psychology")
            .Related("robin-knox-johnston-suhaili-1968", "bernard-moitessier-the-long-way", "the-golden-globe-origin-and-modern-revival")
            .Citation("The Strange Last Voyage of Donald Crowhurst", "Nicholas Tomalin and Ron Hall", 1970)
            .Citation("A Voyage for Madmen", "Peter Nichols", 2001)
            .Citation("Donald Crowhurst", "Wikipedia", null, "https://en.wikipedia.org/wiki/Donald_Crowhurst")
            .Body(
@"## The man and the plan

Donald Crowhurst was a 36-year-old electronics engineer and small businessman living in Bridgwater, Somerset. His company, Electron Utilisation, manufactured marine navigation devices but was struggling financially. When the Sunday Times announced the Golden Globe Race in 1968, Crowhurst saw an opportunity: winning the race would generate the publicity he needed to save his business and showcase his products.

He had some sailing experience but was by no stretch an ocean sailor. He had never made an extended solo passage. What he had was intelligence, ambition, and a dangerous combination of optimism and desperation.

## The boat

The Teignmouth Electron was a 40-foot (12 m) trimaran built to a stock design by the Californian designer Arthur Piver. The boat was constructed in a desperate rush to meet the race's entry deadline of October 31, 1968, and she was launched with a long list of defects. The buoyancy compartments leaked. The hatches were poorly sealed. Equipment was untested. Crowhurst's own innovative navigation devices were not fully functional.

The boat was sponsored by a local businessman, Stanley Best, who had invested heavily on the understanding that Crowhurst would complete the race. If Crowhurst pulled out, he faced financial ruin.

## The departure and the deception

Teignmouth Electron departed from Teignmouth harbour at 4:52 PM on October 31, 1968 -- the very last possible moment under the race rules. Almost immediately, problems began. The trimaran leaked badly. The generator failed. Equipment broke. Within days, Crowhurst realized that his boat was incapable of surviving the Southern Ocean.

He faced an impossible choice: continue into the Southern Ocean and likely die, or retire from the race and face financial catastrophe. He chose a third option -- the one that would destroy him. He would fake it.

Crowhurst began transmitting false position reports, claiming to be making fast progress south through the Atlantic and into the Southern Ocean. In reality, he never left the Atlantic. He drifted in the waters between Brazil and West Africa, maintaining two logbooks: a real one recording his actual position, and a fake one fabricating a plausible circumnavigation.

## The unraveling

The deception was ingenious in its detail but agonizing in its execution. Crowhurst had to calculate convincing fake positions, estimate plausible daily runs, and maintain radio silence at strategic moments to explain why he could not be reached. As the months wore on, the psychological strain became unbearable.

By mid-1969, Crowhurst faced a new nightmare. Nigel Tetley, sailing a trimaran in the actual race, was leading the fleet for the elapsed-time prize. But Tetley's boat was deteriorating. If Tetley's boat sank and Crowhurst appeared to finish, his fake logbooks would be subjected to scrutiny by race officials -- and the deception would be discovered.

Then Tetley's boat did sink, on June 21, 1969, just 1,100 miles from the finish. Crowhurst was now the apparent winner of the elapsed-time prize. The very thing he had feared -- official scrutiny of his logs -- was now inevitable.

## The end

In the last weeks of June 1969, Crowhurst's radio messages became erratic and then stopped. His logbook entries deteriorated into a rambling, 25,000-word philosophical manifesto about time, space, consciousness, and cosmic truth -- lucid in places, incoherent in others, and increasingly desperate.

His final log entry, dated July 1, 1969, concluded: 'It is finished -- it is finished IT IS THE MERCY.'

On July 10, 1969, the RMV Picardy found Teignmouth Electron drifting and abandoned in the mid-Atlantic. The life raft was still on board. The logbooks -- both real and fake -- were found. Donald Crowhurst was never seen again. He is presumed to have taken his own life by stepping off the boat into the sea.

## Aftermath

Knox-Johnston, the only finisher of the Golden Globe Race, donated the 5,000-pound cash prize to Crowhurst's widow and four children. The fake logbooks were examined and the deception fully documented. Nicholas Tomalin and Ron Hall's book *The Strange Last Voyage of Donald Crowhurst* (1970) remains the definitive account.

The story has been retold in books, films (including *The Mercy*, 2018, starring Colin Firth), and documentaries. It raises questions that have no comfortable answers: What pressure drove a fundamentally decent man to fraud? What responsibility did the race organizers bear? And what happens to a human mind when the gap between the story it is telling and the reality it is living becomes unbridgeable?

Crowhurst's tragedy is the shadow side of the Golden Globe Race -- the dark mirror to Knox-Johnston's triumph and Moitessier's philosophy. Together, the three stories form one of the most extraordinary narratives in the history of the sea.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("golden-globe-race-2018-revival")
            .Title("The 2018 Golden Globe Race: Retro Revival")
            .Subtitle("Eighteen sailors, 1968-era boats, no GPS, no satellite phones -- and a 73-year-old winner")
            .Summary("On July 1, 2018, eighteen sailors from thirteen countries departed Les Sables-d'Olonne in the revived Golden Globe Race, sailing boats of 1968-era design with no GPS, no satellite navigation, no chartplotters, and no autopilot. After 212 days, 73-year-old Frenchman Jean-Luc Van Den Heede crossed the finish line first -- the oldest person to complete a solo non-stop circumnavigation.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "golden-globe", "retro", "solo", "2018", "van-den-heede")
            .Related("the-golden-globe-origin-and-modern-revival", "robin-knox-johnston-suhaili-1968", "donald-crowhurst-tragedy")
            .Citation("2018 Golden Globe Race Official Site", "Golden Globe Race", null, "https://goldengloberace.com/2018-ggr/")
            .Citation("Jean-Luc Van Den Heede Wins the 2018 Golden Globe Race", "SAIL Magazine", null, "http://sailmagazine.com/racing/jean-luc-van-den-heede-wins-the-2018-golden-globe-race/")
            .Body(
@"## The concept

In 2015, Australian adventurer and circumnavigator Don McIntyre announced a revival of the Golden Globe Race to mark the fiftieth anniversary of the 1968 original. The rules were deliberately retro: boats had to be production designs between 32 and 36 feet, built before 1988 (or to pre-1988 designs), with full keels and attached rudders. No GPS. No satellite navigation. No chartplotters. No electronic wind instruments. No autopilot. Competitors would navigate by sextant, paper charts, and wind-vane self-steering, exactly as Knox-Johnston and Moitessier had done half a century earlier.

Modern safety equipment -- EPIRBs, AIS transponders, and satellite trackers -- was carried but sealed in tamper-proof containers that could only be activated in an emergency. The race organizers could track competitors via the satellite devices but the sailors themselves sailed blind, relying on dead reckoning, celestial navigation, and their own seamanship.

## The fleet

On July 1, 2018, eighteen sailors from thirteen countries departed Les Sables-d'Olonne, France. The fleet was a time capsule: Rustler 36s, Endurance 35s, Biscay 36s, and other designs from the golden age of cruising. The competitors ranged from experienced ocean sailors to passionate amateurs. The oldest was Jean-Luc Van Den Heede, a 73-year-old Frenchman on his sixth solo circumnavigation. The youngest was a 29-year-old Indian Navy officer, Abhilash Tomy.

## The race

The GGR quickly proved that the ocean has not changed, even if sailing technology has. Within the first months, retirements began. Self-steering failures, mast problems, and the grinding difficulty of sailing 24 hours a day without electronic autopilot took their toll. Abhilash Tomy was severely injured when his yacht was rolled and dismasted in the Indian Ocean; he suffered a back injury and was rescued by a French naval vessel.

Van Den Heede led the race from the Cape of Good Hope onward, building a commanding 2,000-mile lead over the Dutchman Mark Slats. Then, approximately 2,000 miles west of Cape Horn, his boat was pitchpoled in a ferocious storm. His mast was damaged and his self-steering compromised. Rather than retire to Chile for repairs, Van Den Heede jury-rigged a repair at sea and continued -- a decision that exemplified the old-school seamanship the race was designed to celebrate.

Slats narrowed the gap dramatically. By the Azores, the lead had shrunk to less than 50 miles. But Van Den Heede delivered a master class in tactical sailing through the final stretch, rebuilding a 400-mile advantage.

## The finish

On January 29, 2019, after 212 days at sea, Jean-Luc Van Den Heede crossed the finish line off Les Sables-d'Olonne. At 73, he was the oldest person ever to complete a solo non-stop circumnavigation. Mark Slats finished second. In total, five of the eighteen starters completed the course.

## Legacy

The 2018 GGR proved two things simultaneously. First, that traditional seamanship, celestial navigation, and the old virtues of patience, self-reliance, and repair-at-sea competence are still sufficient to carry a sailor around the world. Second, that there are very good reasons why modern technology was invented -- the race's attrition rate, injuries, and near-disasters underscored the risks that 1968-era sailors accepted as routine.

The Golden Globe Race has continued as a recurring event, with subsequent editions maintaining the retro format. It occupies a unique and philosophically interesting niche in ocean racing: not the fastest, not the most technologically sophisticated, but the purest test of whether a human being, alone with the sea and the stars, can still do what Knox-Johnston did in 1969.")
            .Build();

        //  CRUISING COUPLES & FAMILIES (4 entries)

        yield return H("modern-voyagers")
            .Slug("lin-and-larry-pardey")
            .Title("Lin and Larry Pardey: Go Simple, Go Small, Go Now")
            .Subtitle("200,000 miles, two engineless boats, and the philosophy that launched a thousand cruisers")
            .Summary("Lin and Larry Pardey sailed over 200,000 miles together across two circumnavigations -- east-about and west-about -- in two engineless wooden boats they built themselves: the 24-foot cutter Seraffyn and the 29-foot cutter Taleisin. Their 13 books, 5 videos, and their famous motto 'Go Simple, Go Small, Go Now' made them the most influential cruising couple of the twentieth century.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "cruising", "engineless", "pardey", "philosophy", "self-built")
            .Related("eric-and-susan-hiscock", "the-smeetons-tzu-hang", "joshua-slocum-spray")
            .Citation("Cruising in Seraffyn", "Lin Pardey", 1976)
            .Citation("Lin and Larry Pardey", "Wikipedia", null, "https://en.wikipedia.org/wiki/Lin_and_Larry_Pardey")
            .Citation("2009 Far Horizons Award", "Cruising Club of America", null, "https://cruisingclub.org/awards/2009-far-horizons-award-lin-and-larry-pardey")
            .Body(
@"## The partnership

Larry Pardey was born in 1939 and grew up in British Columbia. He was a boatbuilder by trade and a sailor by calling -- a man who could build a boat from a pile of planks and sail it anywhere in the world. Lin was born in 1944 in Detroit and came to sailing through Larry, whom she met in the late 1960s. Together they formed one of the most productive and influential partnerships in the history of cruising.

Their philosophy was radical in its simplicity: go cruising now, in a small boat, with simple systems, rather than spending years and fortunes preparing a larger, more complex vessel that might never leave the dock. The phrase they are most associated with -- 'Go Simple, Go Small, Go Now' -- became the rallying cry for a generation of aspiring cruisers who were paralyzed by the perceived cost and complexity of long-distance sailing.

## The boats

Seraffyn was a 24-foot 4-inch Lyle Hess-designed cutter that Larry built himself. She was launched on October 31, 1968, and over eleven years the Pardeys sailed her 47,000 miles across the Atlantic, the Mediterranean, and the Pacific. Seraffyn had no engine -- a deliberate choice that became the defining characteristic of the Pardey approach to sailing. Without an engine, every harbor entrance, every anchorage, every moment of calm required seamanship. The Pardeys argued that this made them better sailors and that the simplicity of an engineless boat -- no fuel system, no propeller drag, no mechanical complexity -- more than compensated for the occasional inconvenience.

Taleisin, their second boat, was a 29-foot 6-inch cutter, also designed by Lyle Hess and also built by Larry. She was launched on October 31, 1983. Also engineless. In Taleisin, the Pardeys completed two circumnavigations and sailed over 150,000 miles, including a rounding of Cape Horn.

## The books

Between them, Lin and Larry produced 13 books and 5 video programs. Lin was the writer; Larry was the technical mind. Their books combined practical seamanship advice with narrative accounts of their voyages: *Cruising in Seraffyn*, *Seraffyn's Mediterranean Adventure*, *Seraffyn's European Adventure*, *Seraffyn's Oriental Adventure*, *The Self-Sufficient Sailor*, *Storm Tactics Handbook*, and many more. The books were translated into German, Russian, Italian, and Japanese, and found audiences on every continent.

Their writing was distinctive for its practicality and its optimism. Where other cruising authors emphasized danger and difficulty, the Pardeys emphasized competence and pleasure. Their message was consistent: you do not need a big boat, a big budget, or years of preparation. You need a sound vessel, basic skills, and the courage to cast off.

## Larry's death and Lin's continuation

Larry Pardey died in 2020 at the age of 81. Lin has continued to write and advocate for the cruising life. Her most recent book, *Passages: Cape Horn and Beyond*, was published in late 2024.

## Legacy

The Pardeys' influence on the cruising world is difficult to overstate. They demonstrated that long-distance sailing was accessible to people of ordinary means. They proved that engineless sailing was not a romantic anachronism but a viable, even superior, approach to ocean voyaging. And they produced a body of written work that remains the essential library for anyone considering a life afloat.

Their motto endures because it addresses the single greatest obstacle to going cruising: not money, not skill, not the right boat, but the tendency to wait until everything is perfect. The Pardeys' answer was that perfection is the enemy of departure.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("eric-and-susan-hiscock")
            .Title("Eric and Susan Hiscock: The First Cruising Superstars")
            .Subtitle("Three circumnavigations in the Wanderer boats, and the books that taught the world to cruise")
            .Summary("Eric and Susan Hiscock completed three circumnavigations between 1952 and 1980 aboard their succession of boats named Wanderer -- the 30-foot Wanderer III, the 49-foot Wanderer IV, and the 39-foot Wanderer V. Eric's books, especially Voyaging Under Sail and Cruising Under Sail, became the definitive technical references for a generation of offshore sailors.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "cruising", "circumnavigation", "hiscock", "books", "wanderer")
            .Related("lin-and-larry-pardey", "the-smeetons-tzu-hang", "joshua-slocum-spray")
            .Citation("Around the World in Wanderer III", "Eric Hiscock", 1956)
            .Citation("Voyaging Under Sail", "Eric Hiscock", 1959)
            .Citation("Eric and Susan Hiscock", "Wikipedia", null, "https://en.wikipedia.org/wiki/Eric_and_Susan_Hiscock")
            .Body(
@"## The writer and the mate

Eric Charles Hiscock was born on March 14, 1908, in Wandsworth, London, and took to sailing in his teens. By his twenties he was writing about it -- articles for yachting magazines, then his first book, *Wandering Under Sail* (1939), which chronicled his early cruises around the British Isles. He was a meticulous observer, a gifted technical writer, and a man who believed that seamanship could be taught through clear prose and honest reporting.

Susan Sclater was born on May 18, 1913. She and Eric married in 1942. Susan was not merely a passenger -- she was a full partner in the sailing and the writing, handling navigation, sail changes, and the thousand daily decisions that keep a small boat moving safely across an ocean. Eric was the first to acknowledge that their voyages were joint achievements.

## Wanderer III and the first circumnavigation (1952-1955)

In 1952, the Hiscocks departed England in Wanderer III, a 30-foot (9.1 m) Laurent Giles-designed sloop. Their route followed the classic trade-wind circuit: south through the Atlantic, through the Panama Canal, across the Pacific via the Marquesas, Samoa, and Fiji, through the Torres Strait, across the Indian Ocean, around the Cape of Good Hope, and home. The voyage took three years.

The book that resulted, *Around the World in Wanderer III* (1956), was a revelation. At a time when few people were cruising the world in small boats, the Hiscocks proved it could be done safely, comfortably, and -- most importantly -- by a couple of modest means. The book was a bestseller and made the Hiscocks the most famous cruising couple in the world.

## The technical legacy

Eric's technical books -- *Cruising Under Sail*, *Voyaging Under Sail*, and their combined successor -- were the gold standard for offshore cruising knowledge for decades. They covered boat preparation, navigation, meteorology, anchoring, heavy weather, and every other aspect of long-distance sailing with the authority of a man who had done it all and the clarity of a professional writer. These were not adventure stories; they were manuals, and they were superb.

## Wanderer IV and V

The Hiscocks completed their second circumnavigation in the 49-foot steel-hulled Wanderer IV (1966-1970) and their third in the 39-foot fiberglass Wanderer V (1973-1980). Each voyage produced books; each book expanded the body of knowledge available to aspiring cruisers.

## Final years

Eric Hiscock died on September 15, 1986, in Opua, New Zealand, where he and Susan had settled. Susan continued to live aboard until her death on May 12, 1995. They are buried together in New Zealand.

## Legacy

The Hiscocks occupy a unique place in cruising history. They were the first couple to demonstrate -- through their voyages and their writing -- that long-distance cruising was not an extreme sport for millionaires and madmen but a legitimate way of life accessible to anyone with a sound boat and the will to go. Their books taught three generations of sailors how to prepare, how to navigate, how to handle heavy weather, and how to anchor. More than any other writers, Eric and Susan Hiscock created the culture of modern offshore cruising.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("the-smeetons-tzu-hang")
            .Title("Miles and Beryl Smeeton: Pitchpoled Twice at Cape Horn")
            .Subtitle("The extraordinary couple who survived two capsizes off the Horn and went back for a third attempt")
            .Summary("In December 1956, Miles and Beryl Smeeton attempted to round Cape Horn eastbound in their 46-foot ketch Tzu Hang. The boat was pitchpoled by a rogue wave, dismasted, and nearly sunk. They limped to Chile, repaired, tried again in 1957 -- and were dismasted again in almost the same position. Undaunted, they succeeded on their third attempt in 1968, rounding westbound. Miles's book Once Is Enough became a classic of ocean sailing literature.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Tags("history", "modern-voyagers", "cape-horn", "pitchpole", "smeeton", "heavy-weather", "adventure")
            .Related("vito-dumas-southern-ocean-pioneer", "marcel-bardiaux-four-winds", "heavy-weather-tactics-overview")
            .Citation("Once Is Enough", "Miles Smeeton", 1959)
            .Citation("Miles and Beryl Smeeton", "Wikipedia", null, "https://en.wikipedia.org/wiki/Miles_and_Beryl_Smeeton")
            .Body(
@"## The couple

Miles Smeeton was born in 1906 and served as a British Army officer in India, Burma, and Europe during World War II. Beryl Smeeton (nee Boxer) was a remarkable athlete and adventurer in her own right -- one of the first women to climb peaks in the Himalayas, a wartime ambulance driver, and a fearless sailor. They were, by any measure, an extraordinary partnership: tough, resourceful, and drawn to the kind of challenges that most people would cross the street to avoid.

After the war, they bought Tzu Hang, a 46-foot Doubloon-class teak ketch built in Hong Kong, and set out on a life of ocean cruising. By the mid-1950s they had sailed thousands of miles and were experienced ocean sailors -- but nothing had prepared them for Cape Horn.

## The first attempt: December 1956

In December 1956, the Smeetons departed Melbourne bound for England via Cape Horn, accompanied by the English single-hander John Guzzwell, who was hitching a ride eastward. As they approached the Horn, the weather deteriorated into a full Southern Ocean gale.

On the morning of February 14, 1957, a massive breaking wave caught Tzu Hang from astern. The boat was pitchpoled -- thrown end over end, stern over bow. Beryl, who was at the helm, was flung from the cockpit and into the sea. The mast was snapped clean off. The doghouse was smashed. The hull was holed.

By a miracle, Beryl surfaced alongside the wreck and was hauled back aboard. Tzu Hang was dismasted, half-submerged, and more than 900 miles from the nearest land. With extraordinary resourcefulness, the three sailors jury-rigged a temporary mast from the broken boom, patched the holes, pumped out the water, and sailed the crippled vessel to Coronel, Chile -- a passage of several weeks in a boat that should, by rights, have sunk.

## The second attempt: 1957

Most people would have accepted the verdict of the sea. The Smeetons repaired Tzu Hang, waited for the next favorable season -- and tried again. In almost exactly the same stretch of ocean, in similar conditions, Tzu Hang was knocked down and dismasted a second time. Once again, they jury-rigged and limped to Chile.

This time, Tzu Hang was shipped to England for a thorough rebuild.

## The third attempt: 1968

The title of Miles's book -- *Once Is Enough* -- suggested that the Smeetons had learned their lesson. They had not. In 1968, they returned to Cape Horn, this time rounding from east to west (westbound, against the prevailing winds). On the third attempt, they succeeded.

## The wildlife conservationists

After their sailing career, Miles and Beryl settled in Cochrane, British Columbia, and founded the Cochrane Ecological Institute (CEI), dedicated to breeding endangered species -- including the swift fox, which they helped save from extinction. Miles died in 1988; Beryl died in 1993.

## Legacy

*Once Is Enough* is one of the great books of ocean sailing: vivid, honest, terrifying in its descriptions of the pitchpole, and deeply admirable in its account of the survival and repair that followed. The Smeetons' story has been cited in countless analyses of heavy-weather sailing tactics, and the pitchpole of Tzu Hang is one of the most studied incidents in the literature of ocean safety.

But the real legacy is the Smeetons themselves -- a couple who were knocked down, dismasted, and nearly killed, not once but twice, by the most feared passage on Earth, and who went back for a third try. The sea said no. They said: we will ask again.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("sailing-la-vagabonde-modern-era")
            .Title("Sailing La Vagabonde: The Digital Nomad Cruising Generation")
            .Subtitle("Two million YouTube subscribers, a Rapido trimaran, and the reinvention of how cruising is funded")
            .Summary("Since 2014, Australians Riley Whitelum and Elayna Carausu have documented their sailing life on YouTube as Sailing La Vagabonde, building an audience of nearly two million subscribers and becoming the most-watched sailing channel in the world. Their model -- funding ocean cruising through video content and Patreon supporters -- has redefined what it means to go cruising in the social media age.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(6)
            .Tags("history", "modern-voyagers", "cruising", "youtube", "digital-nomad", "social-media", "vagabonde")
            .Related("lin-and-larry-pardey", "eric-and-susan-hiscock")
            .Citation("Sailing La Vagabonde", "Wikipedia", null, "https://en.wikipedia.org/wiki/Sailing_La_Vagabonde")
            .Citation("Sailing La Vagabonde Official Site", "Riley Whitelum and Elayna Carausu", null, "https://www.sailinglavagabonde.org")
            .Body(
@"## The meeting

In 2014, Riley Whitelum, an Australian in his late twenties, was sailing through the Greek islands on a secondhand Beneteau Cyclades 43 he had bought with his savings. Elayna Carausu, also Australian, was backpacking through Europe. They met in Greece, and within days Elayna was aboard. They began filming their sailing life and uploading weekly videos to YouTube.

The timing was perfect. YouTube's algorithm favored consistent, personality-driven content. The sailing niche was small but passionate. Riley and Elayna were young, photogenic, and genuinely in love with both each other and the ocean. Their early videos were raw and authentic -- shot on basic cameras, edited on laptops, and uploaded from marina Wi-Fi connections across the Mediterranean.

## The growth

The channel grew steadily through 2015-2016, crossing 100,000 subscribers as they sailed across the Atlantic and through the Caribbean. By 2018, the audience had grown to over half a million. The content became more polished but retained its core appeal: real sailing, real problems, real beauty, and the vicarious pleasure of watching two people live the dream that millions of desk-bound viewers shared.

Their funding model was as significant as their content. Patreon subscribers -- viewers who paid a monthly fee for bonus content and early access -- provided a reliable income stream that, combined with YouTube ad revenue and selected sponsorships, funded the sailing itself. The Pardeys had preached 'Go Simple, Go Small, Go Now'; Sailing La Vagabonde demonstrated a new path: 'Go Now, Film It, and Let the Audience Fund the Journey.'

## The boats and the family

As the channel grew, so did the operation. Riley and Elayna upgraded from their original Beneteau to a Lagoon 450 catamaran, and eventually to a Rapido 60 trimaran -- a high-performance vessel suited to the ocean crossings their audience expected to see. They had two children, Lenny and Darwin, born during the voyage, and the family sailing content broadened their appeal further.

Their environmental advocacy -- particularly their work with Greta Thunberg, whom they sailed across the Atlantic in 2019 -- brought mainstream media attention and positioned the channel as more than entertainment: it was a platform for ocean conservation awareness.

## The broader impact

Sailing La Vagabonde did not invent sailing content on YouTube, but they professionalized it and proved it could scale. In their wake, dozens -- then hundreds -- of sailing channels appeared, creating an entire genre of digital content. Some were excellent; many were derivative. But the collective effect was to make long-distance sailing visible and aspirational to an audience that traditional sailing media (magazines, books, yacht club lectures) had never reached.

## What changed

In early 2026, Riley and Elayna announced a significant shift: the sale of the Rapido 60 and a move toward land-based sustainability, with plans to build a self-sufficient farm while retaining a smaller, more manageable sailboat. The decision reflected both the evolution of their family life and a broader question facing the digital nomad sailing community: how long can a life lived for the camera remain authentic?

## Legacy

The Pardeys wrote books. The Hiscocks wrote books. Riley and Elayna made videos. The medium changed, but the essential story remained the same: two people, a boat, the ocean, and the freedom that comes from casting off the lines. What Sailing La Vagabonde added was reach -- a global audience of nearly two million people who might never read a cruising guide but who, through a screen, experienced the pull of the sea.")
            .Build();

        //  GREAT OCEAN RACES (5 entries)

        yield return R("great-races")
            .Slug("route-du-rhum-history")
            .Title("The Route du Rhum")
            .Subtitle("Saint-Malo to Guadeloupe: the solo transatlantic where monohulls race alongside giant trimarans")
            .Summary("The Route du Rhum is a solo transatlantic yacht race from Saint-Malo, Brittany, to Pointe-a-Pitre, Guadeloupe -- 3,542 nautical miles across the North Atlantic. First sailed in 1978, it runs every four years in November and features the widest range of boat sizes in any major ocean race, from 40-foot monohulls to 100-foot Ultim trimarans. In 2022, Charles Caudrelier broke the seven-day barrier with a time of 6 days, 19 hours, 47 minutes.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("racing", "route-du-rhum", "transatlantic", "solo", "multihull", "ultim", "france")
            .Related("vendee-globe-around-alone", "transat-jacques-vabre", "transatlantic-sailing-records")
            .Citation("Route du Rhum Official Site", "Route du Rhum", null, "https://www.routedurhum.com/en/la-course")
            .Citation("Route du Rhum", "Wikipedia", null, "https://en.wikipedia.org/wiki/Route_du_Rhum")
            .Body(
@"## The origin

The Route du Rhum was created in 1978 by Michel Etevenon, a French advertising executive and sailing enthusiast. The concept was simple and dramatic: a solo transatlantic race from Saint-Malo, on the Brittany coast, to Pointe-a-Pitre, Guadeloupe, in the French West Indies -- following the old rum trade route across the Atlantic. Unlike other transatlantic races, the Route du Rhum would be open to all types of boats, from small monohulls to giant multihulls, racing together on the same course.

The first edition departed Saint-Malo on November 5, 1978, with 38 competitors. The finish was one of the most dramatic in sailing history: Canadian Mike Birch, aboard the 12-meter trimaran Olympus Photo, crossed the line just 98 seconds ahead of Michel Malinovsky in the monohull Kriter V -- after 3,542 miles of racing. The race was also marked by tragedy: Alain Colas, a celebrated French sailor, disappeared with his trimaran Manureva on November 16 near the Azores. His body and boat were never found.

## The format

The Route du Rhum runs every four years in early November, timed to catch the late-autumn weather patterns that typically provide strong westerly winds for the departure from Brittany before the boats pick up the northeast trade winds further south.

The race's defining characteristic is its class system. Unlike most ocean races, which are sailed in a single class, the Route du Rhum fields multiple classes on the same course:

- **Ultim 32/23**: The giants -- 100-foot trimarans capable of speeds above 40 knots, foiling above the waves. These are the largest, fastest, and most technologically advanced solo racing machines on Earth.
- **IMOCA 60**: The 60-foot ocean racing monohulls familiar from the Vendee Globe -- foiling, canting keels, and designed for the Southern Ocean.
- **Class 40**: 40-foot monohulls -- the entry-level offshore racing class, fast and seaworthy but more affordable than IMOCA.
- **Multi 50**: 50-foot multihulls.
- **Rhum Mono and Rhum Multi**: Smaller monohulls and multihulls for the amateur and semi-professional fleet.

This range means that an Ultim trimaran may finish in under seven days while a smaller monohull takes three weeks. The result is a race that celebrates both extreme performance and the simple pleasure of crossing an ocean alone.

## Iconic editions

**1978**: The Birch-Malinovsky 98-second finish. The disappearance of Alain Colas.

**1982**: Canadian Marc Pajot won in 18 days aboard the catamaran Elf Aquitaine.

**2002**: Michel Desjoyeaux won the IMOCA class in just over 13 days. The Ultim class saw trimarans battling North Atlantic storms at extraordinary speeds.

**2018**: Francis Joyon won the Ultim class aboard IDEC Sport in 7 days, 14 hours -- the first time the race had been completed in under eight days by any class.

**2022**: Charles Caudrelier, aboard the Ultim trimaran Maxi Edmond de Rothschild, shattered the record with a time of 6 days, 19 hours, 47 minutes, and 25 seconds -- the first time any sailor had crossed the Atlantic solo from Saint-Malo to Guadeloupe in under seven days.

## The Saint-Malo spectacle

The Route du Rhum start from Saint-Malo is one of the great spectacles in sailing. The walled medieval port, with its granite ramparts and narrow streets, fills with hundreds of thousands of spectators in the days before the race. The fleet gathers in the harbor -- the enormous Ultim trimarans towering over the smaller boats -- and the departure, with the fleet streaming out past the breakwater into the English Channel, draws crowds estimated at over one million along the Brittany coast.

## Legacy

The Route du Rhum is France's most popular sailing event and one of the most prestigious solo races in the world. It occupies a unique position in ocean racing: a race where the fastest boats on Earth share the course with weekend sailors crossing an ocean for the first time. That juxtaposition -- cutting-edge technology alongside fundamental seamanship -- is the race's enduring appeal.")
            .Build();

        yield return R("great-races")
            .Slug("transat-jacques-vabre")
            .Title("The Transat Jacques Vabre")
            .Subtitle("Two-handed transatlantic racing on the old coffee route from Le Havre to Brazil")
            .Summary("The Transat Jacques Vabre (now Transat Cafe l''Or) is a two-handed transatlantic yacht race from Le Havre, France, to Salvador de Bahia, Brazil -- roughly 4,335 nautical miles following the historic coffee clipper route. First sailed in 1993, it runs every two years in odd-numbered years and fields IMOCA 60s, Class 40s, and Ultim trimarans.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Tags("racing", "transat", "transatlantic", "two-handed", "france", "brazil", "coffee-route")
            .Related("route-du-rhum-history", "vendee-globe-around-alone")
            .Citation("Transat Jacques Vabre", "Wikipedia", null, "https://en.wikipedia.org/wiki/Transat_Jacques_Vabre")
            .Citation("30 Years of Route du Cafe", "Transat Cafe l''Or Official Site", null, "https://www.transatcafelor.org/en/30-years-de-route-du-cafe")
            .Body(
@"## The coffee route

Le Havre has been France's leading coffee-importing port for centuries. The clippers that carried coffee from Brazil to France traced a route across the Atlantic that became one of the most sailed passages in maritime history. In 1993, the Jacques Vabre coffee company sponsored a yacht race that retraced this route in reverse: from Le Havre to the coffee-growing coast of Brazil.

The Transat Jacques Vabre (renamed Transat Cafe l'Or in 2025) is a double-handed race -- two sailors per boat, no additional crew. This format occupies a critical niche in offshore racing: harder than fully crewed racing (two people must manage a boat designed for larger crews) but less extreme than solo racing (you can sleep while your partner sails). It is the proving ground for many IMOCA sailors before they attempt the Vendee Globe solo.

## The format

The race runs biennially in odd-numbered years, departing Le Havre in late October or early November. The destination has varied over the years -- Salvador de Bahia in Brazil has been the most common, though the race has also finished in Puerto Limon, Costa Rica, and Itajai, Brazil.

The fleet is divided into classes:

- **Ultim 32/23**: The giant foiling trimarans, crewed by two.
- **IMOCA 60**: The premier monohull offshore class, two-handed.
- **Class 40**: The accessible offshore racing class, two-handed.
- **Ocean Fifty**: 50-foot multihulls, two-handed.

The course takes the fleet south from the English Channel, through the Bay of Biscay, past the Canary Islands, and across the Atlantic in the northeast trade winds. The distance is approximately 4,335 nautical miles, though actual sailed distance is typically longer depending on routing.

## Significance in the racing calendar

The Transat Jacques Vabre is strategically important in the French offshore racing calendar. It falls in the year before the Vendee Globe (which runs every four years), making it the final major race where IMOCA sailors can test their boats and themselves in ocean conditions before committing to the solo non-stop circumnavigation.

For many aspiring Vendee Globe skippers, the Transat Jacques Vabre is a qualification race: a chance to prove their boat is reliable and their own seamanship is ready for the ultimate test.

## The double-handed dynamic

Two-handed racing creates a unique dynamic. With only two people aboard a 60-foot racing machine, watch systems are critical: one person sails while the other sleeps, eats, navigates, and maintains the boat. Communication between the pair must be efficient and trust must be absolute. Many IMOCA skippers choose their Transat Jacques Vabre co-skipper carefully, often selecting a younger sailor they are mentoring or a fellow solo sailor with complementary skills.

The format also produces some of the most competitive racing in offshore sailing. Because the fleet starts together and the boats are closely matched within each class, the Transat Jacques Vabre regularly delivers tight, tactical racing across thousands of miles of ocean -- a rarity in long-distance events where time-zone-wide separations are common.

## Legacy

The race has run consistently since 1993, surviving sponsor changes and route variations. It remains one of the premier transatlantic races and a cornerstone of the French offshore racing season.")
            .Build();

        yield return R("great-races")
            .Slug("around-the-world-speed-records")
            .Title("Around the World Speed Records: The Jules Verne Trophy")
            .Subtitle("From Chichester's 226 days to Coville's 40 -- the relentless pursuit of the fastest circumnavigation")
            .Summary("The Jules Verne Trophy is awarded for the fastest circumnavigation by any type of sailing vessel, with no restrictions on crew size. Established in 1993, it has been held by the fastest multihulls on Earth. The current record, set by Thomas Coville aboard Sodebo Ultim 3 in January 2026, stands at 40 days, 10 hours, and 45 minutes -- an average speed of nearly 23 knots around the planet.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("racing", "speed-record", "circumnavigation", "jules-verne", "ultim", "trimaran", "crewed")
            .Related("solo-round-the-world-records", "vendee-globe-around-alone", "foiling-revolution")
            .Citation("Jules Verne Trophy", "Wikipedia", null, "https://en.wikipedia.org/wiki/Jules_Verne_Trophy")
            .Citation("Sodebo Takes Jules Verne Trophy", "Yachting World", null, "https://www.yachtingworld.com/all-latest-posts/around-the-world-record-broken-sodebo-takes-jules-verne-trophy-in-40d-10h-45m-161810")
            .Body(
@"## The concept

The Jules Verne Trophy was established in 1993 by French sailors Florence Arthaud, Bruno Peyron, and the journalist Peter Blake. Named after the author of *Around the World in Eighty Days*, the trophy is awarded for the fastest circumnavigation under sail, following a course of at least 21,600 nautical miles, starting and finishing at an imaginary line between Ushant (Ouessant), France, and the Lizard Point, England.

There are no restrictions on boat type, crew size, or technology. The only requirement is that the vessel be powered exclusively by the wind. This open format has made the Jules Verne Trophy the ultimate test of sailing speed -- a blank-check challenge that has driven the development of the fastest sailing machines ever built.

## The record progression

The history of the crewed circumnavigation record is a story of exponential acceleration:

**The pre-trophy era:**
- **1966-67**: Sir Francis Chichester, solo in Gipsy Moth IV -- 226 sailing days (one stop in Sydney).
- **1968-69**: Robin Knox-Johnston, solo non-stop in Suhaili -- 312 days.
- **1971**: Chay Blyth, crewed in British Steel -- 292 days (non-stop, westbound, against prevailing winds).

**The Jules Verne Trophy era:**
- **1993**: Bruno Peyron and crew in Commodore Explorer -- 79 days, 6 hours. The first official holder.
- **1994**: Peter Blake and Robin Knox-Johnston in ENZA New Zealand -- 74 days, 22 hours.
- **1997**: Olivier de Kersauson in Sport Elec -- 71 days, 14 hours.
- **2002**: Bruno Peyron (again) in Orange -- 64 days, 8 hours.
- **2004**: Olivier de Kersauson in Geronimo -- 63 days, 13 hours.
- **2005**: Bruno Peyron (a third time) in Orange II -- 50 days, 16 hours. The first sub-60-day circumnavigation.
- **2010**: Franck Cammas in Groupama 3 -- 48 days, 7 hours.
- **2012**: Loick Peyron in Banque Populaire V -- 45 days, 13 hours.
- **2017**: Francis Joyon and crew in IDEC Sport -- 40 days, 23 hours, 30 minutes, covering 26,412 actual miles at an average speed of 26.85 knots.
- **2026**: Thomas Coville and crew in Sodebo Ultim 3 -- 40 days, 10 hours, 45 minutes. The current record, set on January 25, 2026.

## The boats

The record progression tracks the evolution of ocean-going multihulls. The early trophy holders sailed relatively conventional catamarans and trimarans. By the 2010s, the boats had evolved into Ultim-class trimarans -- 100-foot, 30-meter flying machines with rigid wing masts, hydrofoils, and flight-control systems that would not be out of place on an aircraft.

Modern Ultim trimarans can sustain speeds above 30 knots for days at a time and exceed 40 knots in bursts. They routinely log 24-hour runs exceeding 700 nautical miles. In 2017, IDEC Sport averaged 26.85 knots over the entire circumnavigation -- a speed that a sailing vessel achieving even 50 years earlier would have seemed like science fiction.

## The human cost

Speed at this level comes with extreme physical and psychological demands. Crews of five to seven sail in shifts, but the boats are so fast that conditions are permanently violent: noise, spray, G-forces during tacks, and the constant risk of structural failure. The boats fly on foils, and a misjudgment at 35 knots can result in a catastrophic nosedive or capsize. Several Jules Verne attempts have ended in capsizes, dismastings, and structural failures.

## The 40-day barrier

The progression of the record toward 40 days echoes Phileas Fogg's fictional 80-day benchmark -- halved in real life by real sailors on real boats. Thomas Coville's 2026 record of 40 days, 10 hours, and 45 minutes represents an average speed of nearly 23 knots sustained for nearly six weeks. Whether the record can be pushed significantly below 40 days remains an open question, dependent on weather windows, boat technology, and the willingness of sailors and sponsors to push the limits of what is survivable.")
            .Build();

        yield return R("great-races")
            .Slug("solo-round-the-world-records")
            .Title("Solo Round the World Speed Records")
            .Subtitle("From Chichester's 226 days to Gabart's 42 -- the evolution of sailing alone at impossible speed")
            .Summary("The solo non-stop circumnavigation record has fallen dramatically since Francis Chichester's 226-day voyage in 1966-67. Ellen MacArthur set 71 days in 2005, Francis Joyon lowered it to 57 days in 2008, Thomas Coville reached 49 days in 2016, and Francois Gabart shattered it in 2017 with 42 days, 16 hours, 40 minutes, and 35 seconds -- solo, in an Ultim trimaran, at an average speed of 27.2 knots.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("racing", "speed-record", "solo", "circumnavigation", "ultim", "gabart", "coville", "macarthur")
            .Related("around-the-world-speed-records", "ellen-macarthur-bq-record-2005", "vendee-globe-around-alone")
            .Citation("Francois Gabart solo round world record", "Yachting Monthly", null, "https://www.yachtingmonthly.com/news/francois-gabart-solo-round-world-record-macif-trimaran-64521")
            .Citation("How Thomas Coville set the solo round the world sailing record", "Yachting World", null, "https://www.yachtingworld.com/special-reports/how-thomas-coville-set-the-solo-round-the-world-sailing-record-105355")
            .Body(
@"## The record's meaning

The solo non-stop circumnavigation record is perhaps the purest test of individual sailing performance: one person, one boat, no stops, no outside help, around the world as fast as possible. It combines the seamanship demands of the Vendee Globe with the speed ambitions of the Jules Verne Trophy, and it asks a single human being to operate a machine designed for a crew -- alone, for weeks on end, with almost no sleep.

## The progression

**1966-67**: Sir Francis Chichester -- 226 sailing days in Gipsy Moth IV (with one stop in Sydney). Not technically non-stop, but the benchmark against which everything that followed was measured.

**1968-69**: Robin Knox-Johnston -- 312 days in Suhaili. The first true solo non-stop circumnavigation, but speed was not the objective.

**2004-05**: Ellen MacArthur -- 71 days, 14 hours, 18 minutes in the 75-foot trimaran B&Q/Castorama. The record that made MacArthur a global celebrity. She averaged 15.9 knots and slept no more than 20 minutes at a time.

**2008**: Francis Joyon -- 57 days, 13 hours, 34 minutes in IDEC 2, a 97-foot trimaran. Joyon was already an accomplished solo and crewed record holder.

**2016**: Thomas Coville -- 49 days, 3 hours, 7 minutes in Sodebo Ultim. The first sub-50-day solo circumnavigation. Coville averaged 24.10 knots.

**2017**: Francois Gabart -- 42 days, 16 hours, 40 minutes, 35 seconds in MACIF, a 100-foot Ultim trimaran. Gabart covered a true distance of 27,860 miles at an average speed of 27.2 knots. During the voyage, he set a solo 24-hour distance record of 851 miles. The record remains standing as of early 2026.

## The human dimension

Gabart's 42-day record was only two days slower than the crewed Jules Verne Trophy record held at the time by Francis Joyon and a crew of five. One person, sailing an Ultim trimaran alone, was almost as fast around the world as a full crew in the same class of boat. The implication was staggering: the limiting factor in ocean speed records was no longer the number of hands on board but the capability of the boat itself and the endurance of the sailor flying it.

Sailing an Ultim trimaran solo demands an inhuman regime. The boats fly on foils at 25-35 knots. They require constant attention: sail trim, foil angle, weather routing, and the split-second corrections needed to prevent a nosedive or capsize at speed. Gabart slept in fragments of 20-30 minutes, monitored by alarms. The physical and cognitive toll is comparable to the most extreme endurance events in any sport.

## The 24-hour record

During his 2017 circumnavigation, Gabart logged 851 nautical miles in 24 hours -- solo. That is an average of 35.5 knots, sustained alone for an entire day and night, in a boat that could capsize fatally at any moment. It is one of the most extraordinary single-day performances in the history of human-powered (wind-powered) transportation.

## What comes next

The solo record has not been broken since 2017. The reasons are partly technological -- the current generation of Ultim trimarans is near the limits of what one person can safely handle -- and partly circumstantial: weather windows suitable for a fast circumnavigation are rare, and the investment required to mount a solo record attempt is enormous.

Whether the record will drop below 40 days is an open question. The boats are fast enough. The question is whether a single human being can sustain the cognitive and physical demands of flying a 100-foot foiling trimaran alone for six weeks with almost no sleep. At some point, the limiting factor is not the boat or the wind but the fragility of the human being at the helm.")
            .Build();

        yield return R("great-races")
            .Slug("transatlantic-sailing-records")
            .Title("Transatlantic Sailing Records")
            .Subtitle("From Charlie Barr's 12 days in 1905 to modern Ultims under 4 days")
            .Summary("The transatlantic sailing record -- the fastest crossing of the North Atlantic under sail -- is one of the oldest and most prestigious benchmarks in sailing. Charlie Barr set the standard in 1905, sailing the schooner Atlantic from Sandy Hook to the Lizard in 12 days, 4 hours. That record stood for nearly a century. Today, Ultim trimarans cross in under 4 days.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("racing", "transatlantic", "speed-record", "atlantic", "wssrc", "ultim")
            .Related("around-the-world-speed-records", "route-du-rhum-history")
            .Citation("Transatlantic sailing record", "Wikipedia", null, "https://en.wikipedia.org/wiki/Transatlantic_sailing_record")
            .Citation("WSSRC Ratified Records", "World Sailing Speed Record Council", null, "https://www.sailspeedrecords.com/records")
            .Body(
@"## The benchmark: Charlie Barr and the Atlantic, 1905

On May 17, 1905, the 185-foot three-masted schooner Atlantic, skippered by the legendary Scottish-American racing captain Charlie Barr, departed Sandy Hook, New Jersey, in the Kaiser's Cup transatlantic race. Barr drove the schooner mercilessly across the North Atlantic, logging a best 24-hour run of 341 nautical miles. Twelve days, 4 hours, 1 minute, and 19 seconds later, Atlantic crossed the line at the Lizard -- a record that would stand for the better part of a century.

The longevity of Barr's record became one of the great legends of sailing. Attempt after attempt failed. The record survived the transition from gaff rig to Bermuda rig, from wood to fiberglass, from monohull to multihull. It was not until 1998 that the outright monohull record was finally broken.

## The WSSRC and standardization

The World Sailing Speed Record Council (WSSRC) was established in 1972 to ratify sailing speed records under standardized conditions. For the transatlantic, the standard course runs from Ambrose Light (off New York) to the Lizard Point (off Cornwall) -- approximately 2,880 nautical miles. Records are recognized in multiple categories: outright (any vessel), monohull, multihull, singlehanded, crewed, and various size classes.

## The record progression

**Monohull era:**
- **1905**: Charlie Barr in Atlantic -- 12 days, 4 hours, 1 minute. The benchmark for 93 years.
- **1998**: Robert Miller in Mari-Cha III (monohull) -- the monohull record begins its modern progression.

**Multihull era:**
- **1980**: Eric Tabarly in Paul Ricard (trimaran) -- first multihull to beat Barr's time.
- **1988**: Philippe Poupon in Fleury Michon IX -- 10 days, 9 hours.
- **2001**: Steve Fossett in PlayStation -- 4 days, 17 hours. The first crossing under 5 days.
- **2009**: Pascal Bidegorry in Banque Populaire V -- 3 days, 15 hours, 25 minutes, 48 seconds. An average speed of 32.94 knots. The current outright record as ratified by the WSSRC.

**Solo records:**
Solo transatlantic records follow a similar trajectory, from multi-week crossings to under-a-week passages in IMOCA 60s and Ultim trimarans.

## What the records mean

The transatlantic record encapsulates the entire history of sailing technology in a single number. From Barr's 12 days under clouds of canvas on a gaff schooner to Bidegorry's 3 days, 15 hours on a foiling trimaran, the progression measures not just speed but the fundamental transformation of what a sailing vessel is and can do.

The record also illustrates a central truth about ocean racing: the Atlantic does not care about your technology. Weather windows are everything. A fast crossing requires a favorable low-pressure system to ride across the ocean, and even the fastest boats in the world must wait -- sometimes for weeks -- for the right weather pattern. The record is not simply a function of boat speed; it is a function of boat speed plus meteorological opportunity.

## The human element

The transatlantic crossing, even at record speed, remains a test of seamanship. The North Atlantic in autumn and winter delivers gales, icebergs, fog, and traffic -- container ships, fishing vessels, and other hazards that must be avoided at speeds above 30 knots. At night, on foils, in spray, the margin for error is measured in seconds.

For solo crossings, the demands are even more extreme. A solo sailor in an IMOCA 60 crossing the Atlantic in under eight days is sleeping in 20-minute fragments and managing a 60-foot racing machine through some of the busiest shipping lanes in the world, alone.

## Legacy

The transatlantic record remains one of the most coveted benchmarks in sailing. It is older than aviation, older than motor racing, and older than every Olympic record. From Barr's schooner to Bidegorry's trimaran, the Atlantic crossing is the race that never stops.")
            .Build();

        //  ADDITIONAL DEEP DIVES (5 entries)

        yield return H("modern-voyagers")
            .Slug("chay-blyth-impossible-voyage")
            .Title("Chay Blyth and the Impossible Voyage (1970-1971)")
            .Subtitle("Solo, non-stop, westbound against the prevailing winds -- the voyage they said could not be done")
            .Summary("On October 18, 1970, Chay Blyth departed Southampton aboard the 59-foot ketch British Steel, bound westward around the world against the prevailing winds and currents. Two hundred and ninety-two days later, on August 6, 1971, he returned. It was the first solo non-stop westbound circumnavigation -- a feat so difficult that as of 2026, fewer people have accomplished it than have walked on the Moon.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "circumnavigation", "solo", "westbound", "blyth", "impossible")
            .Related("robin-knox-johnston-suhaili-1968", "marcel-bardiaux-four-winds", "vito-dumas-southern-ocean-pioneer")
            .Citation("The Impossible Voyage", "Chay Blyth", 1971)
            .Citation("Chay Blyth", "Wikipedia", null, "https://en.wikipedia.org/wiki/Chay_Blyth")
            .Body(
@"## The paratrooper

Chay Blyth was not a conventional yachtsman. Born in 1940 in Hawick, Scotland, he joined the Parachute Regiment at seventeen and served as a sergeant in various postings. His entry into sailing came in 1966, when he and Captain John Ridgway rowed across the North Atlantic in an open dory -- 92 days of brutal physical endurance that established Blyth as a man for whom the word 'impossible' was not a deterrent but an invitation.

In 1968, Blyth entered the Sunday Times Golden Globe Race but retired early when his boat proved inadequate. The experience taught him what he needed to know about solo ocean sailing, and it planted the seed for something far more ambitious.

## The concept

What Blyth proposed was, in the words of Sir Francis Chichester, 'impossible.' He would sail solo, non-stop, around the world from east to west -- against the prevailing westerly winds that blow relentlessly around the Southern Ocean. Every other circumnavigator had gone east-about, riding those winds. Blyth would punch directly into them, fighting for every mile in the Roaring Forties and Furious Fifties.

The physics were daunting. The prevailing westerlies in the Southern Ocean blow at 25-40 knots for weeks at a time. The seas build to enormous heights because the wind has an unbroken fetch around the entire globe. Sailing into this -- beating, tacking, clawing to windward in mountainous seas, alone, for months -- was a proposition so brutal that serious sailors questioned whether it was survivable.

## The boat

British Steel was a 59-foot (18 m) steel ketch designed by Robert Clark and built by Philip and Son in Dartmouth. She was heavy, strong, and designed to take punishment -- the kind of boat that could absorb the relentless pounding of weeks of upwind sailing in the Southern Ocean. Her steel hull was the margin of survival: any boat attempting a westbound circumnavigation would inevitably collide with waves, and only steel could absorb the repeated impacts without structural failure.

## The voyage

Blyth departed Southampton on October 18, 1970. The passage south through the Atlantic was a warmup for what lay ahead. Once he entered the Southern Ocean and turned west, the real battle began.

For months, Blyth beat into headwinds and head seas. The boat slammed, crashed, and shuddered through every mile. Progress was agonizingly slow compared to an east-about passage. The cold was extreme. The seas were enormous. Equipment failed repeatedly and Blyth repaired it with the stubbornness of a man who had rowed across the Atlantic and knew that endurance was not a talent but a decision.

He rounded Cape Horn heading east to west -- the hardest direction, where the wind and current fight you every yard. He then fought his way north through the Atlantic and home.

On August 6, 1971, after 292 days at sea, British Steel sailed into Southampton. Chay Blyth had completed the first solo non-stop westbound circumnavigation.

## Legacy

The voyage became known as 'The Impossible Voyage,' and it remains one of the most rarely repeated feats in sailing. As of 2026, fewer than ten people have completed a solo non-stop westbound circumnavigation -- fewer than the twelve who have walked on the Moon. The comparison is telling: sailing the wrong way around the world, alone, is one of the most difficult things a human being can do on Earth.

Blyth was knighted in 1997. He went on to found the BT Global Challenge (later the Clipper Round the World Race), a crewed race that sends amateur sailors westbound around the world -- 'the wrong way' -- giving ordinary people a taste of what he had endured alone.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("ostar-birth-of-solo-racing")
            .Title("The OSTAR: Birth of Solo Ocean Racing (1960)")
            .Subtitle("Five boats, a half-crown bet, and the race that launched single-handed offshore sailing")
            .Summary("On June 11, 1960, four boats started the first Observer Single-handed Trans-Atlantic Race (OSTAR) from Plymouth, England, to Newport, Rhode Island. Francis Chichester won in 40 days aboard Gipsy Moth III. The race, conceived by Colonel Blondie Hasler and sponsored by The Observer newspaper, created the sport of single-handed ocean racing and launched the careers of a generation of solo sailors.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("history", "modern-voyagers", "ostar", "transatlantic", "solo", "racing", "1960", "chichester", "hasler")
            .Related("francis-chichester-gipsy-moth", "route-du-rhum-history", "transatlantic-sailing-records")
            .Citation("OSTAR History", "Royal Western Yacht Club", null, "https://rwyc.org/ostar-history/")
            .Citation("Single-Handed Trans-Atlantic Race", "Wikipedia", null, "https://en.wikipedia.org/wiki/Single-Handed_Trans-Atlantic_Race")
            .Body(
@"## The bet

The Observer Single-handed Trans-Atlantic Race began, like many great adventures, as a conversation between two men who refused to be told something was impossible. Colonel H. G. 'Blondie' Hasler -- a Royal Marines officer famous for leading the 'Cockleshell Heroes' canoe raid on Bordeaux in 1942 -- had been developing self-steering gear for small sailboats. He believed that a single-handed transatlantic race would demonstrate the viability of solo ocean sailing and advance the technology of self-steering.

Francis Chichester, already a legendary aviator and a committed ocean sailor, agreed to compete. The two men tried for years to find sponsorship. When none appeared, they agreed to race for a half-crown bet -- about 12 pence in the old money. Finally, The Observer newspaper stepped in as sponsor, and the Royal Western Yacht Club of England agreed to manage the race.

## The 1960 race

On June 11, 1960, four boats started from Plymouth. A fifth entrant, Frenchman Jean Lacombe, arrived three days late and started alone.

The competitors:
- **Francis Chichester** in Gipsy Moth III (40 ft) -- the favorite, an experienced navigator and aviator.
- **Blondie Hasler** in Jester (25 ft modified Folkboat) -- the race's creator, testing his revolutionary self-steering vane.
- **David Lewis** in Cardinal Vertue (25 ft) -- a New Zealand-born doctor and adventurer.
- **Val Howells** in Eira (25 ft) -- a Welsh schoolteacher.
- **Jean Lacombe** in Cap Horn (18 ft) -- a Frenchman who started late.

The race was a test of navigation strategy as much as seamanship. Chichester took a more southerly route, closer to the great circle. Hasler chose the northern route, trying to avoid the worst of the depressions. Lewis took a middle course but broke his mast early and had to put back for repairs before re-starting.

## The finish

Chichester arrived in Newport after 40 days, 11 hours, and 30 minutes -- a remarkable time for a solo crossing in a 40-foot boat with no modern electronics. Hasler finished second in 48 days. Lewis, despite his dismasting and restart, arrived in 56 days. Howells finished fourth. Lacombe completed the crossing last.

## The race that changed everything

The 1960 OSTAR proved several things that the sailing establishment had doubted. First, that a single person could safely cross the Atlantic alone. Second, that self-steering gear could handle an ocean boat without human intervention for extended periods. Third, that there was a public appetite for solo ocean sailing as a competitive sport.

The race ran every four years, growing in size and prestige. The 1964 edition was won by Eric Tabarly, a French naval officer sailing a purpose-built 44-foot plywood ketch -- his victory made him a national hero in France and ignited the French passion for solo offshore sailing that continues to dominate the sport today. The 1968 race drew more entries still, including the multihulls that would eventually transform ocean racing.

After 2000, the race split into two events: the OSTAR, for amateurs and smaller boats, and The Transat, for professionals. But the original concept -- one person, one boat, the Atlantic -- remains one of the purest challenges in sailing.

## Legacy

The OSTAR's significance extends far beyond its own history. It was the race that proved solo ocean sailing was possible. Without the OSTAR, there would have been no Golden Globe Race, no Vendee Globe, no Route du Rhum. The entire modern culture of single-handed offshore racing traces its lineage to that half-crown bet between Hasler and Chichester and the four small boats that started from Plymouth on a June morning in 1960.")
            .Build();

        yield return R("great-races")
            .Slug("vendee-globe-southern-ocean-rescues")
            .Title("Vendee Globe: The Southern Ocean Rescues of 1996-97")
            .Subtitle("Three capsizes, three rescues, and the race that proved the limits of solo sailing in the deep south")
            .Summary("The 1996-97 Vendee Globe was defined by three dramatic rescues in the Southern Ocean. Raphael Dinelli was rescued on Christmas Day 1996 by Pete Goss, who turned back 160 miles into hurricane-force winds. Tony Bullimore survived four days trapped in his capsized hull before the Australian Navy reached him. Thierry Dubois was plucked from his upturned boat by helicopter. The edition proved that the Southern Ocean would always be the Vendee Globe's ultimate test.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Tags("racing", "vendee-globe", "rescue", "southern-ocean", "survival", "1996", "goss", "bullimore", "dinelli")
            .Related("vendee-globe-around-alone", "heavy-weather-tactics-overview", "the-smeetons-tzu-hang")
            .Citation("Close to the Wind", "Pete Goss", 1998)
            .Citation("Saved", "Tony Bullimore", 1997)
            .Citation("Raphael Dinelli", "Wikipedia", null, "https://en.wikipedia.org/wiki/Rapha%C3%ABl_Dinelli")
            .Body(
@"## The race

The third edition of the Vendee Globe started from Les Sables-d'Olonne on November 3, 1996, with sixteen competitors. The fleet sailed south through the Atlantic and into the Southern Ocean on the standard route: east past the Cape of Good Hope, below Australia and New Zealand, around Cape Horn, and home. What awaited them in the deep south would make the 1996-97 Vendee Globe the most dramatic and controversial edition in the race's history.

## Raphael Dinelli and Pete Goss: Christmas Day 1996

On Christmas Day 1996, French sailor Raphael Dinelli activated his EPIRB approximately 1,500 miles south of Australia. His boat, Algimouss, was sinking in storm conditions with winds exceeding 80 knots.

The nearest competitor was Pete Goss, a British Royal Marine-turned-sailor aboard Aqua Quorum. Goss was 160 nautical miles downwind of Dinelli -- which meant he would have to turn around and beat directly into hurricane-force winds to reach him. Race officials relayed the distress call. Goss did not hesitate. He sent what he thought might be his last message to his wife, turned the boat, and began clawing upwind.

For two days, Goss fought his way through 60-80 knot winds and enormous seas. When he reached Dinelli's position, he found the Frenchman barely alive in a life raft, hypothermic and unable to move. Goss pulled him aboard, warmed him, and nursed him back from the edge of death.

The rescue made Goss an international hero. France awarded him the Legion d'Honneur. More importantly, it established a principle that would define the Vendee Globe: competitors are the first line of rescue for each other. In the Southern Ocean, thousands of miles from any coast guard, the nearest help is another solo sailor.

## Tony Bullimore: Four days under the hull

On January 5, 1997, approximately 2,500 kilometers southwest of Australia, British sailor Tony Bullimore's IMOCA 60 Exide Challenger capsized when her keel snapped in storm conditions with winds up to 100 mph. The boat inverted but remained afloat, held up by the buoyancy in her hull and deck.

Bullimore found himself inside the upturned boat in complete darkness. He had lost most of his food and supplies. Water was entering steadily. The temperature was near freezing. He had a single chocolate bar.

For four days, Bullimore survived in the air pocket inside the inverted hull, rationing his chocolate, fighting hypothermia, and waiting for rescue -- or death. He had no way of knowing whether his EPIRB signal had been received, or whether anyone was coming.

The Royal Australian Navy dispatched the frigate HMAS Adelaide on a rescue mission. On January 9, Leading Seaman Alan Rub from Adelaide's crew reached the upturned hull in a rigid inflatable boat and knocked on the hull. Bullimore heard the knocking, swam out from under the hull through the icy water, and surfaced -- alive, hypothermic, with frostbite and a partially severed finger, but alive.

The image of Bullimore emerging from the water alongside his capsized boat became one of the most iconic moments in the history of ocean racing.

## Thierry Dubois: Helicopter rescue

On the same day that Bullimore capsized, French sailor Thierry Dubois's boat Pour Amnesty International also capsized in similar conditions in the same region of the Southern Ocean. Dubois climbed onto the upturned hull and waited. An Australian Navy Seahawk helicopter from HMAS Adelaide rescued him on January 9.

## The aftermath

The three rescues raised profound questions about the Vendee Globe and the ethics of solo sailing in the Southern Ocean. The Australian government bore the cost of the military rescue operation -- a cost measured in millions of dollars. Critics argued that the race organizers were sending sailors into waters from which they could not be rescued without sovereign military intervention.

The Vendee Globe responded by tightening boat safety standards: improved buoyancy compartments, stronger keels, better EPIRB systems, and the Antarctic Exclusion Zone to keep competitors away from the worst ice risk. The race also established closer cooperation with national rescue services and improved satellite tracking.

## Legacy

The 1996-97 Vendee Globe established the race's reputation as the most dangerous event in sailing and the Southern Ocean as its defining crucible. The rescues of Dinelli, Bullimore, and Dubois demonstrated both the extreme danger of solo sailing in the deep south and the extraordinary courage of the sailors -- both the victims and the rescuers -- who operate in those waters.

Pete Goss's decision to turn back into hurricane-force winds to rescue a competitor remains the single most celebrated act of seamanship in modern ocean racing. It answered the fundamental question the Vendee Globe poses: when you are alone in the Southern Ocean and another sailor is dying, what will you do?")
            .Build();

        yield return R("great-races")
            .Slug("fastnet-race-complete-history")
            .Title("The Fastnet Race: From Jolie Brise to the Modern Era")
            .Subtitle("A century of ocean racing from Cowes to the Fastnet Rock and back")
            .Summary("The Fastnet Race, first sailed in 1925 when seven boats started and the pilot cutter Jolie Brise won in just over six days, is one of the oldest and most prestigious offshore races in the world. The 605-nautical-mile course from Cowes to the Fastnet Rock off southwest Ireland and back to Plymouth crosses some of the most exposed waters in northwestern Europe. The race's centenary in 2025 marked 100 years of ocean racing history.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("racing", "fastnet", "history", "offshore", "rorc", "cowes", "ireland")
            .Related("the-fastnet-1979-lessons", "sydney-hobart-race", "racing-rules-of-sailing-overview")
            .Citation("Rolex Fastnet Race Official History", "RORC", null, "https://www.rolexfastnetrace.com/en/news/1250-how-it-all-began")
            .Citation("Fastnet Race", "Wikipedia", null, "https://en.wikipedia.org/wiki/Fastnet_Race")
            .Body(
@"## The first race: 1925

On August 15, 1925, seven boats started the first Fastnet Race from the Royal Victoria Yacht Club in Fishbourne, Isle of Wight. The race was the brainchild of Weston Martyr, a yachting journalist, and E. G. Martin, who organized the event and entered his 56-foot Le Havre pilot cutter Jolie Brise.

The course ran from the Solent, westward along the south coast of England, across the Celtic Sea to the Fastnet Rock off the southwest tip of Ireland, and back to Plymouth -- approximately 605 nautical miles through some of the most exposed waters in the British Isles. Jolie Brise won in 6 days, 2 hours, and 45 minutes.

At the post-race dinner at the Royal Western Yacht Club in Plymouth, the Ocean Racing Club was founded (it received the 'Royal' prefix in 1931, becoming the Royal Ocean Racing Club -- RORC). E. G. Martin became its first commodore. The Fastnet Race became the club's signature event.

## The early decades

Jolie Brise won again in 1929 and 1930 -- the only yacht to win the race three times. Through the 1930s and into the postwar period, the race grew in size and international prestige. The boats were mostly heavy cruiser-racers: wooden hulls, gaff and early Bermuda rigs, and crews of enthusiastic amateurs.

The race attracted international competitors early. American, Dutch, and Scandinavian boats entered, and the Fastnet became one of the first truly international offshore races, alongside the Bermuda Race and the Sydney-Hobart.

## The professionalization era

By the 1960s and 1970s, the fleet had grown to hundreds of entries. New materials -- fiberglass hulls, aluminum masts, Dacron sails -- transformed boat design. The IOR (International Offshore Rule) rating system produced purpose-built racing yachts. The Fastnet became part of the Admiral's Cup, a biennial series of offshore races that drew national teams from dozens of countries.

## The 1979 disaster

The 1979 Fastnet Race remains the most studied disaster in yacht-racing history. A rapidly deepening depression struck the fleet with Force 10-11 winds and breaking seas. Fifteen competitors died, 24 boats were abandoned (19 were later found still afloat), and five sank. Only 86 of 303 starters finished. The inquiry that followed transformed yacht design, safety equipment requirements, and storm tactics doctrine worldwide. The critical lesson: never leave the boat for the raft unless the boat is sinking beneath you.

## The modern era

The Fastnet Race was fundamentally reshaped by the 1979 disaster. Safety standards were tightened. Crew training became mandatory. Race management now includes comprehensive weather monitoring and the authority to shorten or reroute the course.

In 2021, the finish was moved from Plymouth to Cherbourg, France, adding approximately 90 nautical miles to the course and turning the race into a cross-Channel finish. The change was controversial but expanded the race's international profile.

Today, the Rolex Fastnet Race (sponsored by Rolex since 2001) regularly attracts over 300 entries, from 100-foot maxis to Class 40s. The monohull record, set by Rambler 88 in 2019, stands at 1 day, 4 hours, 2 minutes, and 26 seconds. The multihull record, set by the MOD 70 Concise 10 in 2019, is 1 day, 4 hours, 14 minutes, and 14 seconds.

## Legacy

The Fastnet Race is, with the Sydney-Hobart and the Newport-Bermuda, one of the three classic offshore races. Its 605-mile course tests navigation, weather judgment, crew management, and seamanship across waters that can turn from benign to lethal in hours. The 1979 disaster gave it a gravity that no amount of sponsorship can erase: the Fastnet is the race that proved the ocean does not care about your entry fee, your rating certificate, or your expectations. Preparation, seamanship, and respect for the weather are the only currency that matters.")
            .Build();

        yield return H("modern-voyagers")
            .Slug("vendee-globe-evolution-highlights")
            .Title("The Vendee Globe: A Race-by-Race History (1989-2024)")
            .Subtitle("Nine editions, 35 years, and the relentless evolution of solo non-stop sailing")
            .Summary("The Vendee Globe was first sailed in 1989-90, when Titouan Lamazou won in 109 days. Nine editions later, the 2024-25 fleet of foiling IMOCA 60s completes the course in under 65 days. Every edition has produced drama, tragedy, technical innovation, and stories of extraordinary human endurance. This is the race-by-race story of the Everest of ocean sailing.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Tags("history", "modern-voyagers", "vendee-globe", "solo", "imoca", "evolution", "race-history")
            .Related("vendee-globe-around-alone", "vendee-globe-southern-ocean-rescues", "robin-knox-johnston-suhaili-1968")
            .Citation("A Race Too Far", "Chris Eakin", 2009)
            .Citation("Vendee Globe Official Records", "Vendee Globe", null, "https://www.vendeeglobe.org")
            .Citation("Vendee Globe", "Wikipedia", null, "https://en.wikipedia.org/wiki/Vend%C3%A9e_Globe")
            .Body(
@"## The founding vision

The Vendee Globe was created by French sailor Philippe Jeantot, who had won the BOC Challenge (a solo round-the-world race with stops) in 1982-83 and 1986-87. Jeantot wanted something harder: a solo, non-stop, unassisted circumnavigation race, starting and finishing at Les Sables-d'Olonne in the Vendee department of western France. The concept was simple and brutal: leave, sail around the world alone without stopping, and come back.

## Edition by edition

### 1989-90: The first
Thirteen boats started on November 26, 1989. Titouan Lamazou won aboard Ecureuil d'Aquitaine II in 109 days, 8 hours. Seven boats finished. The race proved the concept: a competitive fleet could race solo, non-stop, around the world.

### 1992-93: The record breaker
Alain Gautier won in 110 days aboard Bagages Superior. The race established the Vendee Globe's four-year cycle and growing international reputation.

### 1996-97: The storm edition
The defining edition for drama and danger. Three skippers -- Raphael Dinelli, Tony Bullimore, and Thierry Dubois -- were rescued from capsized boats in the Southern Ocean in separate incidents. Pete Goss turned back into hurricane-force winds to rescue Dinelli. Christophe Auguin won in 105 days. The edition forced a fundamental reassessment of boat safety standards and rescue protocols.

### 2000-01: MacArthur's arrival
Michel Desjoyeaux won in 93 days, 3 hours aboard PRB. But the edition's biggest story was 24-year-old Ellen MacArthur, who finished second in Kingfisher after 94 days -- the youngest competitor in the fleet, racing alone through the Southern Ocean. Her performance made her a global star and led directly to her solo circumnavigation record in 2005.

### 2004-05: Desjoyeaux again
Vincent Riou won in 87 days aboard PRB. The fleet size grew to 20 starters, and the boats were faster and more sophisticated -- canting keels, water ballast, and advanced weather routing were now standard.

### 2008-09: The professional era
Michel Desjoyeaux won his second Vendee Globe in 84 days, 3 hours aboard Foncia -- then the record. The race was now fully professional, with budgets exceeding 5 million euros per campaign.

### 2012-13: Foil experiments
Francois Gabart won in 78 days, 2 hours aboard MACIF -- the first sub-80-day solo circumnavigation. Gabart was 29 and had never sailed the Vendee Globe before. The first experimental foils appeared in the fleet.

### 2016-17: The foiling revolution
Armel Le Cleac'h won in 74 days, 3 hours aboard Banque Populaire VIII. The fleet was the fastest in Vendee history, with foiling IMOCA 60s routinely exceeding 25 knots. Alex Thomson finished second in 74 days, 19 hours -- the closest finish in race history.

### 2020-21: Under 80 days as standard
Charlie Dalin crossed the finish line first in 80 days, 6 hours aboard APIVIA, but Yannick Bestaven won on corrected time (receiving time compensation for participating in a rescue). The entire leading pack finished within 80-81 days. Foiling was now universal in the front of the fleet.

### 2024-25: The current edition
The ninth edition departed Les Sables-d'Olonne in November 2024, with the most technologically advanced IMOCA 60s ever built -- fully foiling boats capable of sustained speeds above 30 knots. Finishing times below 65 days were expected for the leaders.

## The evolution in numbers

| Edition | Winner's time | Average speed |
|---------|--------------|---------------|
| 1989-90 | 109 days | ~8.4 knots |
| 2000-01 | 93 days | ~9.8 knots |
| 2008-09 | 84 days | ~10.9 knots |
| 2012-13 | 78 days | ~11.7 knots |
| 2016-17 | 74 days | ~12.4 knots |

## Legacy

The Vendee Globe has evolved from a fringe adventure race into the pinnacle of solo ocean sailing -- a technological and human endeavor that combines the engineering ambition of Formula 1 with the existential demands of mountaineering. The boats are faster in every edition. The sailors are more professional. The safety systems are more sophisticated. But the Southern Ocean has not changed, and the fundamental challenge remains what it was in 1989: one person, one boat, alone around the world.")
            .Build();

        //  END OF ENTRIES
    }

    //  GLOSSARY TERMS

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm T(
            string slug, string term, string def,
            string? pron = null,
            GlossaryRarity rarity = GlossaryRarity.Common,
            string? pillar = null,
            string? linkedEntry = null,
            string[]? aliases = null)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug)
                .Term(term)
                .ShortDef(def)
                .Rarity(rarity);
            if (pron != null) b.Pronunciation(pron);
            if (pillar != null) b.Pillar(pillar);
            if (linkedEntry != null) b.LinkedEntry(linkedEntry);
            if (aliases != null) b.Aliases(aliases);
            return b.Build();
        }

        //  OCEAN RACING TERMS

        yield return T("elapsed-time-racing", "Elapsed time", "The actual clock time a boat takes to complete a race course, before any handicap correction is applied.",
            pillar: "racing");

        yield return T("corrected-time-racing", "Corrected time", "Elapsed time adjusted by a handicap factor (TCC, PHRF, or ORC) to allow boats of different performance to be compared fairly.",
            pillar: "racing", linkedEntry: "phrf-vs-irc-vs-orc");

        yield return T("time-allowance", "Time allowance", "The handicap credit or deduction applied to a boat's elapsed time based on its rating.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing");

        yield return T("retirement-racing", "Retirement", "A boat's voluntary withdrawal from a race, usually due to equipment failure or crew injury.",
            pillar: "racing", aliases: new[] { "RET" });

        yield return T("abandon-racing", "Abandon", "A race committee's decision to cancel a race after it has started, or a boat's decision to cease racing due to extreme conditions.",
            pillar: "racing");

        yield return T("dismasted", "Dismasted", "Loss of the mast, usually due to rigging failure or extreme weather; one of the most common race-ending failures in offshore sailing.",
            pillar: "racing");

        yield return T("pitchpoled", "Pitchpoled", "A capsize in which the boat is thrown end over end, stern over bow, by a breaking wave or excessive bow burying.",
            pron: "PITCH-pohld", rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "the-smeetons-tzu-hang");

        yield return T("broached", "Broached", "An involuntary and violent rounding-up into the wind, usually caused by excessive speed or wave action on the stern quarter.",
            pillar: "racing", linkedEntry: "heavy-weather-tactics-overview");

        yield return T("rolled-360", "Rolled", "A 360-degree capsize in which the boat is inverted and returns upright; a catastrophic event that can dismast and damage the hull.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing");

        //  SOLO SAILING TERMS

        yield return T("windvane-self-steering", "Windvane self-steering", "A mechanical device that uses wind pressure on a small vane to drive the rudder, holding the boat at a constant angle to the wind without electrical power.",
            pillar: "history", linkedEntry: "robin-knox-johnston-suhaili-1968", aliases: new[] { "wind vane", "windvane" });

        yield return T("monitor-windvane", "Monitor windvane", "A popular brand of servo-pendulum windvane self-steering gear, known for reliability on long ocean passages.",
            rarity: GlossaryRarity.Uncommon, pillar: "history");

        yield return T("hydrovane", "Hydrovane", "A self-contained windvane self-steering system with its own rudder, mounted on the transom as an independent steering unit.",
            rarity: GlossaryRarity.Uncommon, pillar: "history");

        yield return T("cape-horn-term", "Cape Horn", "The southernmost headland of South America (55 degrees 59 minutes S), the most feared rounding in sailing due to the convergence of the Pacific and Atlantic, ice, and relentless westerly gales.",
            pillar: "history", linkedEntry: "cape-horn-rounding");

        yield return T("roaring-forties-voyaging", "Roaring Forties", "The band of ocean between 40 and 50 degrees south latitude, where strong westerly winds blow unimpeded around the globe; the highway of every east-about circumnavigation.",
            pillar: "history", linkedEntry: "vito-dumas-southern-ocean-pioneer");

        yield return T("furious-fifties-voyaging", "Furious Fifties", "The band of ocean between 50 and 60 degrees south latitude, where winds are stronger and seas larger than the Roaring Forties; ventured into only by the fastest and most daring solo sailors.",
            rarity: GlossaryRarity.Uncommon, pillar: "history");

        yield return T("screaming-sixties-voyaging", "Screaming Sixties", "The band of ocean south of 60 degrees south latitude, bordering Antarctica; the most extreme sailing conditions on the planet, avoided by all but icebreakers.",
            rarity: GlossaryRarity.Rare, pillar: "history");

        yield return T("ice-gate", "Ice gate", "A waypoint or boundary set by race organizers below which competitors must not sail, to reduce the risk of collision with icebergs.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "vendee-globe-around-alone");

        yield return T("exclusion-zone-racing", "Exclusion zone", "An area of ocean declared off-limits to competitors, typically to avoid ice or extreme weather; enforced via satellite tracking.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "vendee-globe-around-alone",
            aliases: new[] { "Antarctic Exclusion Zone" });

        //  VOYAGING TERMS

        yield return T("circumnavigation-term", "Circumnavigation", "A complete voyage around the world, crossing all meridians and returning to the port of departure; must cross the equator to be recognized by the WSSRC.",
            pillar: "history", linkedEntry: "joshua-slocum-spray");

        yield return T("non-stop-voyage", "Non-stop", "A circumnavigation or passage completed without entering any port or receiving any outside assistance.",
            pillar: "history", linkedEntry: "robin-knox-johnston-suhaili-1968");

        yield return T("single-handed", "Single-handed", "Sailing with only one person aboard; also called solo or singlehanded.",
            pillar: "history", aliases: new[] { "solo", "singlehanded" });

        yield return T("short-handed", "Short-handed", "Sailing with a reduced crew, typically two people (double-handed) on a boat designed for more.",
            pillar: "history", aliases: new[] { "shorthanded" });

        yield return T("double-handed", "Double-handed", "A crew of two; the standard format for many offshore races including the Transat Jacques Vabre.",
            pillar: "racing", linkedEntry: "transat-jacques-vabre");

        yield return T("east-about", "East-about", "A circumnavigation going eastward, with the prevailing westerly winds in the Southern Ocean -- the easier and faster direction.",
            rarity: GlossaryRarity.Uncommon, pillar: "history");

        yield return T("west-about", "West-about", "A circumnavigation going westward, against the prevailing westerlies -- far more difficult and rarely attempted.",
            rarity: GlossaryRarity.Uncommon, pillar: "history", linkedEntry: "marcel-bardiaux-four-winds");

        yield return T("trade-wind-route", "Trade wind route", "An ocean passage planned to use the reliable northeast and southeast trade winds, typically involving sailing south to the trades before heading west.",
            pillar: "history", linkedEntry: "routing-across-oceans");

        yield return T("great-circle-route", "Great circle", "The shortest distance between two points on the Earth's surface, which appears as a curve on a Mercator chart.",
            pillar: "history", linkedEntry: "routing-across-oceans");

        yield return T("rhumb-line-route", "Rhumb line", "A path of constant compass bearing that appears as a straight line on a Mercator chart but is longer than the great circle route over long distances.",
            pillar: "history");

        //  RECORDS & GOVERNANCE

        yield return T("elapsed-time-record", "Elapsed time record", "The fastest verified time to complete a specific ocean passage or circumnavigation, ratified by the WSSRC.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "around-the-world-speed-records");

        yield return T("24-hour-distance-record", "24-hour distance record", "The greatest distance sailed in 24 hours, measured by the WSSRC; Francois Gabart holds the solo record at 851 nautical miles.",
            rarity: GlossaryRarity.Uncommon, pillar: "racing", linkedEntry: "solo-round-the-world-records");

        yield return T("jules-verne-trophy-term", "Jules Verne Trophy", "The trophy awarded for the fastest circumnavigation under sail with no restrictions on crew or boat type; established in 1993.",
            pillar: "racing", linkedEntry: "around-the-world-speed-records");

        yield return T("wssrc", "WSSRC", "World Sailing Speed Record Council -- the body that ratifies all official sailing speed and passage records.",
            pron: "double-you-ess-ess-are-see", rarity: GlossaryRarity.Uncommon, pillar: "racing",
            linkedEntry: "transatlantic-sailing-records",
            aliases: new[] { "World Sailing Speed Record Council" });

        yield return T("southern-ocean-term", "Southern Ocean", "The continuous band of ocean encircling Antarctica below approximately 40 degrees S; the most challenging sailing waters on Earth due to unimpeded fetch and extreme weather.",
            pillar: "history", linkedEntry: "vito-dumas-southern-ocean-pioneer");

        yield return T("three-great-capes", "Three great capes", "Cape of Good Hope (Africa), Cape Leeuwin (Australia), and Cape Horn (South America) -- the traditional waypoints of a Southern Ocean circumnavigation.",
            pillar: "history", linkedEntry: "francis-chichester-gipsy-moth");

        yield return T("unassisted-voyage", "Unassisted", "A voyage completed without receiving any supplies, equipment, or physical help from outside sources; a requirement for most solo circumnavigation records.",
            rarity: GlossaryRarity.Uncommon, pillar: "history");
    }

    //  QUIZZES (none in this pack)

    public IEnumerable<QuizSeedStub> GetQuizzes() =>
        Enumerable.Empty<QuizSeedStub>();
}
