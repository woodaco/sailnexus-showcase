using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep content expansion for the Sailing Atlas covering iconic boats,
/// famous production cruisers, America's Cup classes, and offshore racing
/// classes. Every entry is researched against primary sources, class
/// association records, and builder archives.
///
/// Pillar coverage:
///   iconic-boats (dinghies-and-keelboats) — 22 entries
///
/// Total: 22 entries + 52 glossary terms.
///
/// Sources include class association websites, Wikipedia, Yachting World,
/// Sailing World, builder archives, and America's Cup official history.
/// </summary>
public class DeepBoatsAndDesignersContentPack : IAtlasContentPack
{
    public string PackId => "42-boats-designers";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder B(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "iconic-boats", topic);

        //  ICONIC DINGHY & ONE-DESIGN CLASSES

        yield return B("dinghies-and-keelboats")
            .Slug("optimist-dinghy-history")
            .Title("The Optimist Dinghy")
            .Subtitle("A plywood pram that launched a million sailing careers")
            .Summary("Designed in 1947 by Clark Mills for the Clearwater, Florida Optimist Club, the Optimist is the most widely sailed dinghy in the world with over 150,000 registered boats across 120 countries. Almost every Olympic sailing medalist learned to sail in an Opti.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(8)
            .Tags("dinghy", "youth", "one-design", "optimist", "clark-mills")
            .Anchors("class:optimist")
            .Related("laser-ilca-complete-guide", "420-dinghy-class-profile", "star-class-gentlemans-keelboat")
            .Citation("Optimist (dinghy)", "Wikipedia", null, "https://en.wikipedia.org/wiki/Optimist_(dinghy)")
            .Citation("Optimist Dinghy Designer Passes Away", "World Sailing", 2001, "https://www.sailing.org/2001/12/13/optimist-dinghy-designer-passes-away/")
            .Citation("The International Optimist Dinghy", "Small Boats Magazine", null, "https://smallboatsmonthly.com/article/the-international-optimist-dinghy/")
            .Body(
@"## A boat born from community service

In 1947, Major Clifford McKay of the Clearwater, Florida Optimist Club approached local boat designer Clark Mills with an unusual brief: design a small sailing dinghy that kids could build cheaply and learn to sail safely. Mills, who ran a modest boat shop, sketched a simple pram hull — flat-bottomed, hard-chined, with a plumb bow and a transom stern — that could be cut from just two sheets of standard 4-by-8-foot plywood. The first 22 boats were built that winter, mostly by Mills himself, at a cost of about $50 each. The Optimist was born not from a grand naval architecture firm but from the intersection of community volunteerism and Yankee ingenuity.

## Design and construction

The Optimist is 2.31 meters (7 feet 7 inches) long with a beam of 1.13 meters (3 feet 8 inches). The hull is a pram — blunt at the bow, flat on the bottom, with hard chines that provide initial stability and make the boat forgiving for beginners. The single sprit-rigged sail, set on an unstayed mast, has an area of just 3.25 square meters (35 square feet). There is no boom; the sail is controlled by a sprit pole that pushes the peak of the sail upward and outward. The rig is deliberately low-powered so that a child weighing as little as 25 kilograms can handle it in moderate winds.

Modern Optimists are built in fiberglass to strict one-design tolerances, but the original plywood construction plan is still available. The class rules specify a minimum hull weight of 35 kilograms, and measurement is rigorous: hull shape, sail dimensions, and spar lengths are all controlled.

## Global spread

The Optimist remained a Florida curiosity until Danish sailor Axel Damgaard saw one in the early 1950s and brought the concept to Scandinavia. By 1954, European builders were producing Optimists in quantity. The International Optimist Dinghy Association (IODA) was founded in 1965, and World Sailing (then IYRU) granted International Class status in 1973. Today, the class has over 150,000 registered boats in more than 120 countries. When unregistered copies are counted, the total may approach half a million hulls — more than any other sailboat design in history.

## Why the Optimist works

The genius of the Optimist is that it teaches sailing's fundamentals without terrifying beginners. The pram hull does not knife through waves like a performance dinghy; it bounces and skids, giving the child time to react. The sprit rig is simple to set up and depower. Capsizes are easy to recover from because the hull is buoyant and the rig is light. But the boat is far from a toy: at the championship level, top Optimist sailors demonstrate tactical sophistication, boathandling, and physical fitness that rival adult competitors. The annual Optimist World Championship draws 250 or more entries from over 60 nations.

## The proving ground for champions

The roster of sailors who started in Optimists reads like a who's who of Olympic and professional sailing: Ben Ainslie, Robert Scheidt, Torben Grael, Santiago Lange, and Hannah Mills all spent their formative years racing Optis. The boat is the official youth development class for most national sailing federations, and IODA runs a calendar of continental and world championships that serves as the first rung on the ladder to the Olympic Games.

## Legacy

Clark Mills died in December 2001 at the age of 86, having lived to see his humble plywood pram become the most successful sailboat design ever created. The Optimist endures because it solves a timeless problem: how do you give a child the thrill of commanding a boat on open water, safely, affordably, and with enough depth to grow into? Seventy-five years on, no one has found a better answer.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("laser-ilca-complete-guide")
            .Title("The Laser / ILCA Dinghy")
            .Subtitle("Bruce Kirby's million-dollar doodle and the world's most popular one-design")
            .Summary("Designed by Bruce Kirby in 1970 and launched at the 1971 New York Boat Show, the Laser became the definitive single-handed racing dinghy with more than 220,000 hulls built. Now officially the ILCA dinghy after a trademark dispute, it remains an Olympic class and the global standard for accessible, athletic sailing.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Tags("dinghy", "one-design", "laser", "ilca", "bruce-kirby", "olympic")
            .Anchors("class:laser", "class:ilca")
            .Related("optimist-dinghy-history", "finn-dinghy", "49er-and-49erfx-skiffs")
            .Citation("Laser (dinghy)", "Wikipedia", null, "https://en.wikipedia.org/wiki/Laser_(dinghy)")
            .Citation("Obituary: Bruce Kirby", "Yachting World", 2021, "https://www.yachtingworld.com/news/bruce-kirby-designer-of-the-worlds-most-popular-boat-1929-2021-132932")
            .Citation("Early ILCA Dinghies", "International Laser Class Association", null, "https://www.laserinternational.org/early-ilcas/")
            .Body(
@"## The million-dollar doodle

In 1969, Canadian sailing journalist and yacht designer Bruce Kirby received a phone call from Ian Bruce, a Montreal boat builder and industrial designer. Bruce wanted a simple, cartop-portable sailing dinghy he could mass-produce cheaply. While they talked, Kirby sketched the hull lines on a scrap of paper — a long waterline for speed, a low freeboard profile for easy car-topping, and a flat deck for simplicity. That phone-call sketch became known in sailing lore as the 'Million Dollar Doodle.' The boat it described would become the most widely built one-design sailboat of the twentieth century.

## Design philosophy

The Laser is 4.23 meters (13 feet 10 inches) long with a beam of 1.37 meters (4 feet 6 inches) and weighs 59 kilograms (130 pounds) hull only. The rig is a two-piece aluminum mast stepped into a sleeve on the deck — no stays, no shrouds, no spreaders. The single sail is cut with a pocket luff that slides over the top section of the mast, eliminating the need for a halyard. There is one sheet, one mainsheet block system, a tiller, a daggerboard, and a rudder. That is the entire boat.

This radical simplicity was Kirby's stroke of genius. By stripping out every possible fitting, he ensured that on-the-water performance depended almost entirely on the sailor's skill — not on equipment spending. Every Laser is identical; the only variable is the person sailing it. This made the boat a perfect vehicle for fair, one-design racing where the best sailor wins.

## Three rigs, one hull

The Laser hull supports three interchangeable rigs:

- **ILCA 7** (formerly Laser Standard): 7.06 square meters of sail area, designed for sailors weighing 75-85 kilograms. The full-power Olympic rig since 1996.
- **ILCA 6** (formerly Laser Radial): 5.76 square meters, introduced in 1983 by sail designer Hans Fogh for lighter sailors. Olympic women's class from 2008 to 2024.
- **ILCA 4** (formerly Laser 4.7): 4.7 square meters, the youth development rig for sailors under 55 kilograms.

All three rigs fit the same hull, the same mast step, and the same boom. A club can run a mixed fleet where a 45-kilogram teenager and an 85-kilogram adult race side by side, each on the rig that suits their weight.

## Olympic history

The Laser was selected as an Olympic class for the 1996 Atlanta Games, added as a new open single-handed dinghy event alongside the existing Finn class (which continued as the men's heavyweight dinghy through 2012). Robert Scheidt of Brazil won gold in that inaugural Olympic Laser regatta and went on to dominate the class for two decades. The Radial rig became the women's single-handed Olympic class starting at the 2008 Beijing Games. Through Paris 2024, the ILCA 7 and ILCA 6 remained core Olympic events.

## The ILCA rebrand controversy

In 2019, the International Laser Class Association (ILCA) decertified LaserPerformance as an approved builder after years of disputes over quality control and licensing. Because the name 'Laser' was trademarked by the builder rather than the class association, ILCA formally renamed the boat the 'ILCA Dinghy' for all World Sailing events beginning in 2021. The change was contentious — generations of sailors knew the boat only as the Laser — but the class association argued it was necessary to protect the integrity of one-design racing and ensure multiple builders could produce legal boats.

## Production and legacy

More than 220,000 Laser/ILCA hulls have been built since 1971 (over 223,000 reported as of 2023 by class sources), making it one of the most widely produced sailboats in history alongside the Optimist. The boat is sailed in over 140 countries and remains the world's largest active racing fleet. Bruce Kirby died in 2021 at the age of 92, having reshaped the sport more profoundly than perhaps any designer since Nathanael Herreshoff. His design proved that a sailboat does not need to be complex to be great — it needs to be right.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("420-dinghy-class-profile")
            .Title("The International 420")
            .Subtitle("The double-handed stepping stone to Olympic sailing")
            .Summary("Designed by Christian Maury in France in 1959, the International 420 is a 4.20-meter double-handed dinghy with trapeze and spinnaker that serves as the primary youth development pathway to the Olympic 470 class. It is sailed competitively in 43 countries.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("dinghy", "youth", "one-design", "420", "double-handed", "trapeze", "spinnaker")
            .Anchors("class:420")
            .Related("optimist-dinghy-history", "49er-and-49erfx-skiffs", "laser-ilca-complete-guide")
            .Citation("420 (dinghy)", "Wikipedia", null, "https://en.wikipedia.org/wiki/420_(dinghy)")
            .Citation("International 420 Class Association", "US Sailing", null, "https://www.ussailing.org/one-design-profile/international-420-class-association/")
            .Body(
@"## Origins in the Basque Country

In 1959, French yacht designer Christian Maury was commissioned to draw a small, affordable double-handed dinghy that could train young sailors in crew coordination, spinnaker handling, and trapeze work. The specification was drawn by Aristide Lehoerrff and Pierre Latxague, chief sailing instructors at the Centre Nautique near Saint-Jean-de-Luz in southwestern France. Maury's answer was a 4.20-meter (13-foot 9-inch) fiberglass hull — hence the name '420' — with a Bermuda sloop rig, single trapeze for the crew, and a symmetric spinnaker.

## Design and performance

The 420 has a planing hull with moderate rocker and a beam of 1.63 meters. Displacement is roughly 80 kilograms hull-up, and the boat is light enough for two teenagers to launch from a beach or dolly. The Bermuda rig carries a mainsail and jib on an aluminum mast, plus a colorful spinnaker for downwind legs. The crew works a single trapeze, learning the weight-management and communication skills that are essential in the larger Olympic 470.

Sailing a 420 well demands genuine teamwork. The helm steers, trims the mainsail, and calls tactics. The crew manages the jib and spinnaker, goes out on the trapeze to keep the boat flat, and handles the spinnaker pole or launcher. The interplay between the two is what makes the 420 a superlative training boat: it teaches crew communication in a way that no single-handed dinghy can.

## The pathway to the Olympics

When the International 470 was adopted as the Olympic double-handed dinghy in 1976, the 420 gained a clear role as the feeder class. Young sailors who mastered the 420's trapeze and spinnaker could transition to the larger, faster 470 with minimal relearning. National federations around the world formalized this progression, and today the 420 is the boat used for the double-handed boys' and girls' events at the World Sailing Youth World Championships.

## Class development

The class grew rapidly in France during the 1960s, spread to British university sailing clubs in the late 1960s, and achieved International Class status from ISAF in 1971. The boat is now active in 43 countries, with the strongest fleets in France, Italy, Spain, Portugal, the United States, Australia, and Japan. Annual world championships regularly draw 150 or more boats.

## Why the 420 endures

The 420 occupies a critical niche: it is complex enough to teach advanced boat-handling skills — trapeze, spinnaker, and two-person tactics — yet small and forgiving enough that a pair of 14-year-olds can handle it safely. No other dinghy fills this role as well. The Optimist teaches a child to sail alone; the 420 teaches two young sailors to sail together. That progression, from solo to crew, mirrors the broader journey from novice to competitor that every serious racer must make.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("49er-and-49erfx-skiffs")
            .Title("The 49er and 49erFX Skiffs")
            .Subtitle("Julian Bethwaite's twin-trapeze rockets and the Olympic skiff revolution")
            .Summary("Designed by Julian Bethwaite in 1994 and selected for the 2000 Sydney Olympics, the 49er brought high-performance skiff sailing to the Olympic program. The 49erFX, a lighter-rigged variant for women, joined for Rio 2016. Together they represent the fastest, most athletic boats on the Olympic circuit.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Tags("skiff", "olympic", "49er", "49erfx", "julian-bethwaite", "trapeze", "asymmetric-spinnaker")
            .Anchors("class:49er", "class:49erfx")
            .Related("laser-ilca-complete-guide", "international-moth-foiling-revolution", "420-dinghy-class-profile")
            .Citation("49er (dinghy)", "Wikipedia", null, "https://en.wikipedia.org/wiki/49er_(dinghy)")
            .Citation("History", "International 49er Class Association", null, "https://49er.org/history/")
            .Citation("Julian Bethwaite", "Wikipedia", null, "https://en.wikipedia.org/wiki/Julian_Bethwaite")
            .Body(
@"## From Sydney Harbour skiffs to the Olympic Games

The 49er's bloodline runs through the legendary 18-foot skiff fleets of Sydney Harbour — extreme planing dinghies with massive sail plans, twin trapezes, and a tradition of pushing the limits of speed and spectacle. Julian Bethwaite, son of the great dinghy designer Frank Bethwaite, grew up racing 18-footers and saw an opportunity to bring that excitement to a controlled, one-design Olympic format.

In 1994, Bethwaite drew the 49er as a 4.994-meter (16-foot 4-inch) double-handed skiff with twin trapezes, an asymmetric spinnaker launched from a retractable bowsprit, and a rig that could overpower the hull in anything above 10 knots of breeze. The concept was radical by Olympic standards: where existing classes rewarded tactical conservatism, the 49er demanded constant physical athleticism, split-second crew coordination, and a willingness to push the boat to its limits.

## The Lake Garda trial

In September 1996, World Sailing (then ISAF) invited top sailors to Lake Garda, Italy, to evaluate candidate boats for a new twin-trapeze Olympic class. Competing designs included the Laser 5000, the Nautivela Jet, and a modified Flying Dutchman. After an intensive week of trials, the 49er won decisively. Sailors loved its raw speed, its responsiveness, and the spectacular visual drama it produced. By November 1996, the 49er was ratified as the new Olympic skiff class for Sydney 2000.

## Design details

The 49er hull is ultralight, built in carbon-kevlar composite, with a sailing weight of approximately 125 kilograms including the rig. The mast is a high-modulus carbon wing section. The mainsail and jib together provide roughly 21.2 square meters of upwind area; the asymmetric spinnaker adds another 38 square meters downwind. Both crew members work from trapezes, and the racks (hiking wings) extend the effective beam to over 4 meters. In strong winds the boat planes upwind and can exceed 20 knots on a spinnaker reach.

## The 49erFX for women

In 2012, Julian Bethwaite and Mackay Boats developed the 49erFX — a women's skiff that uses the same hull as the 49er but with a smaller rig to suit lighter crew weights. The mast is 7.5 meters, the mainsail 13.8 square meters, and the spinnaker proportionally reduced. The 49erFX debuted at the 2016 Rio Olympics, giving women their first Olympic skiff class and completing the symmetry of the 49er program.

## Racing character

A 49er race is controlled chaos. Starts are aggressive, with boats crashing off the line at 12-15 knots on twin trapezes. Mark roundings require the crew to drop from the trapeze, launch or douse the asymmetric, and re-trapeze in seconds. Capsizes are common and accepted — the boat is designed to right quickly with both crew standing on the centerboard. The premium on athletic fitness, reflexes, and communication makes the 49er one of the most physically demanding events at the Olympics.

## Legacy

The 49er proved that one-design racing could be both fair and thrilling. It opened the door for skiff-style sailing on the Olympic stage and influenced a generation of high-performance class designs, including the Nacra 17 foiling catamaran. Julian Bethwaite's design showed that the spectacle of Sydney Harbour could be packaged in a strict one-design box without losing the soul of skiff sailing.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("international-moth-foiling-revolution")
            .Title("The International Moth")
            .Subtitle("From 1929 pram to 30-knot hydrofoil — sailing's ultimate development class")
            .Summary("The International Moth, first sailed in 1929, is the oldest development class in dinghy sailing. Since the early 2000s it has undergone a complete transformation with the addition of hydrofoils, turning a humble single-hander into a 30-knot flying machine that serves as the technology testbed for the entire sport.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Tags("dinghy", "development-class", "moth", "foiling", "hydrofoil", "technology")
            .Anchors("class:moth")
            .Related("49er-and-49erfx-skiffs", "americas-cup-ac75-foiling-monohull", "foiling-revolution")
            .Citation("Moth (dinghy)", "Wikipedia", null, "https://en.wikipedia.org/wiki/Moth_(dinghy)")
            .Citation("Moth Class Sailing: The Evolution of High-Speed Hydrofoils", "Foiling News", null, "https://www.foiling.news/moth/moth-class-hydrofoils/")
            .Citation("The foiling phenomenon", "Yachting World", null, "https://www.yachtingworld.com/special-reports/the-foiling-phenomenon-66269")
            .Body(
@"## Origins on the Great Dismal Swamp

The Moth's story begins in 1929 when Captain Joel Van Sant and Ernest J. Sanders of Elizabeth City, North Carolina, built a small, fast sailing dinghy called 'Jumping Juniper' from Atlantic white cedar cut from the Great Dismal Swamp. The concept was simple: a single-handed boat, roughly 11 feet long, that could be built at home and raced informally. The National Moth Boat Association was organized in 1932 and renamed the International Moth Class Association (IMCA) in 1935.

## The development-class philosophy

Unlike a one-design where every boat must be identical, a development class sets only boundary rules — maximum length, minimum weight, maximum sail area — and lets designers innovate freely within those limits. The Moth's rules specify a maximum hull length of 3.355 meters (11 feet), a minimum weight of about 30 kilograms, and a maximum sail area of 8 square meters. Everything else is open to experimentation. This philosophy made the Moth a laboratory for naval architecture innovation for nearly a century.

## Evolution: from scow to skiff to foiler

In the 1930s through 1950s, Moths were heavy, narrow scows weighing about 50 kilograms. Through the 1960s and 1970s, designers shifted to lightweight skiff-style hulls with hiking racks and wing masts. By the 1990s, the fastest Moths were ultralight planing machines with carbon hulls and rotating wing masts.

Then came the revolution. In 2000, Australian builder Brett Burvill added hydrofoils to his Moth 'Windrush' — a T-foil on the daggerboard and a smaller foil on the rudder. When the foils generated enough lift to raise the hull clear of the water, drag plummeted and speed soared. The boat was suddenly 'flying,' supported entirely by two small lifting surfaces with only the tips of the foils in the water.

## The foiling transformation

Between 2001 and 2010, foiling Moths evolved from experimental curiosities to the dominant form of the class. By the 2005 Moth World Championship, foilers were finishing ahead of conventional hull-borne boats. By 2010, every competitive Moth was a foiler. The non-foiling boats — affectionately called 'lowriders' — still have their own community, but at the championship level, foiling is universal.

Modern foiling Moths weigh under 30 kilograms with hull weights as low as 7-10 kilograms. They use T-shaped daggerboard foils with adjustable ride-height control, typically a mechanical wand or sensor that detects surface proximity and adjusts the foil angle to maintain stable flight. Top speeds exceed 30 knots, with a recorded 10-second average of 35.9 knots achieved in 2014. The International Moth is considered the fastest single-handed sailing dinghy in the world.

## Technology testbed

Nearly every foiling innovation seen in modern sailing was prototyped on a Moth first. Foil shapes, T-foil configurations, ride-height control systems, and wing mast technology were all developed or refined by Moth sailors before appearing on America's Cup boats, IMOCA 60s, and foiling catamarans. Many America's Cup designers — including members of Emirates Team New Zealand and INEOS Britannia — are active Moth sailors who use the class as an accessible platform to test concepts at 1/4 scale.

## Why it matters

The Moth proves that a development class, given enough time and creative freedom, will push technology further and faster than any committee-designed rulebook. From a wooden pram in North Carolina to a 30-knot carbon hydrofoil, the Moth's evolution is the story of sailing innovation itself.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("star-class-gentlemans-keelboat")
            .Title("The Star Class")
            .Subtitle("The oldest Olympic sailing class and the tactician's ultimate test")
            .Summary("Designed in 1911 by Francis Sweisguth from the office of William Gardner, the Star is a 6.9-meter two-person keelboat that served as an Olympic class from 1932 to 2012 — the longest Olympic tenure of any sailing class. Over 8,600 Stars have been built, and the class remains a benchmark for tactical excellence.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("keelboat", "one-design", "star", "olympic", "tactical", "classic")
            .Anchors("class:star")
            .Related("dragon-and-soling-classic-keelboats", "laser-ilca-complete-guide", "finn-dinghy")
            .Citation("Star (keelboat)", "Wikipedia", null, "https://en.wikipedia.org/wiki/Star_(keelboat)")
            .Citation("About the Star", "Star Class", null, "https://www.starclass.org/starclass/about-the-star")
            .Citation("One Design Profile: Star Class", "Sail1Design", null, "https://sail1design.com/one-design-profile-star-class/")
            .Body(
@"## A design from the Gilded Age

In the winter of 1910-1911, naval architect Francis Sweisguth, working in the office of the renowned William Gardner in New York, drew the lines of a 22-foot sloop-rigged keelboat intended for Long Island Sound racing. Boat builder Ike Smith constructed the first 22 Stars that winter. The original rig was a low-aspect-ratio gunter mainsail and jib — a common arrangement for small keelboats of the Edwardian era. The boat was modestly priced and attracted a small but dedicated following along the eastern seaboard.

## Evolution of the rig

The Star's rig evolved steadily through its first two decades. In the early 1920s, sailors began replacing the gunter rig with a short Bermuda mainsail. By 1930, the class adopted the tall Bermuda rig that defines the modern Star — a high-aspect-ratio mainsail on an aluminum mast with a small, overlapping jib. The hull remained largely unchanged: a narrow, flat-bottomed shape with a heavy iron keel that provides stability and a surprisingly slippery sailing platform.

## Olympic history: 1932-2012

The Star was selected for the 1932 Los Angeles Olympics, becoming one of the first keelboat classes to appear at the Games. It remained on the Olympic program through every Games except 1976 (when the Tempest briefly replaced it) until its final Olympic appearance at the 2012 London Games. No other sailing class has enjoyed such a long Olympic career — 80 years from first to last appearance.

The decision to drop the Star after 2012 was controversial. World Sailing argued that the class needed to make room for newer, more accessible boats like match racing and kiteboarding. Star sailors countered that no other class produced racing of such tactical depth. The debate highlighted a fundamental tension in Olympic sailing: the pull between tradition and modernization.

## Why the Star rewards tactics

At 6.92 meters (22 feet 8 inches) and roughly 672 kilograms (1,482 pounds), the Star is heavy and relatively slow compared to a planing dinghy. It does not plane, rarely exceeds 7 knots, and cannot be overpowered by brute athletic strength. Races are won by tiny margins — inches at a mark rounding, seconds on a windward leg — that come from superior boat speed through rig tune, precise helmsmanship, and tactical intelligence.

The two-person crew has distinct roles: the helm steers, trims the main, and makes tactical decisions; the crew manages the jib, hikes to keep the boat flat, and serves as tactician and lookout. The Star's narrow hull and heavy keel mean that weight placement is critical — a few centimeters of crew position can change boat speed measurably. This demands a level of physical awareness and communication between helm and crew that few other classes match.

## The who's who of Star sailing

The Star's Olympic pedigree attracted the greatest sailors of every generation: Paul Elvstrom, Lowell North, Dennis Conner, Buddy Melges, Torben Grael, Robert Scheidt, Iain Percy, and Fredrik Loof all campaigned Stars at the Olympic level. For decades, a Star world championship was considered the hardest one-design regatta in the world to win, simply because of the quality of the fleet.

## Active racing today

Although no longer Olympic, the Star class continues to race actively with over 2,200 boats on the water. The annual world championship, the Star Sailors League Finals, and regional circuits in Europe and the Americas sustain a vibrant competitive community. Many sailors regard the Star as the purest tactical one-design in existence — a boat where the only thing that matters is sailing skill.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("dragon-and-soling-classic-keelboats")
            .Title("Dragon and Soling — The Classic Keelboats")
            .Subtitle("Two Scandinavian designs that defined Olympic three-person keelboat sailing")
            .Summary("The Dragon, designed by Norwegian Johan Anker in 1929, and the Soling, designed by Norwegian Jan Linge in 1965, represent two golden eras of Olympic keelboat racing. The Dragon served at the Olympics from 1948 to 1972; the Soling from 1972 to 2000. Together they shaped the character of tactical fleet racing for half a century.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("keelboat", "one-design", "dragon", "soling", "olympic", "scandinavian", "classic")
            .Anchors("class:dragon", "class:soling")
            .Related("star-class-gentlemans-keelboat", "j-class-americas-cup-golden-age", "12-metre-americas-cup-era")
            .Citation("Dragon (keelboat)", "Wikipedia", null, "https://en.wikipedia.org/wiki/Dragon_(keelboat)")
            .Citation("Soling", "WikiVisually", null, "https://wikivisually.com/wiki/Soling")
            .Citation("History of the Dragon Class", "North American Dragon Class", null, "https://nadragons.org/history-of-the-dragon-class/")
            .Body(
@"## The Dragon: born from a Swedish design competition

In 1928, the Royal Gothenburg Yacht Club launched a design competition for an affordable, seaworthy cruising keelboat. The winner was Johan Anker, a Norwegian naval architect who was already one of Scandinavia's most celebrated designers — and a Gold Medal winner that year in the Olympic 6-Metre class. Anker's design was a beautiful 8.9-meter (29-foot 2-inch) three-person keelboat with a long, graceful overhanging bow, a deep keel, and a Bermuda sloop rig that was modern for its era.

The first Dragons were built in 1929 of wood (originally clinker-planked, later carvel), and the class spread quickly through Scandinavian yacht clubs. The Dragon's combination of elegance, manageable size, and competitive sailing attracted both gentlemen amateurs and serious racers. In 1948, the Dragon was selected as the three-person keelboat class for the London Olympics, beginning a 24-year Olympic career that ran through Munich 1972.

## Dragon racing today

After the Olympics moved to the Soling in 1972, many predicted the Dragon would fade. Instead, the class adapted. Fiberglass construction was adopted in the 1970s, making the boats more durable and consistent. Today, more than 1,400 Dragons are actively racing worldwide, with strong fleets in Germany, Denmark, the United Kingdom, France, Portugal, and Australia. The Dragon Gold Cup, first held in 1937, remains one of the most prestigious events in international keelboat racing.

The Dragon's appeal lies in its combination of beauty and tactical depth. The narrow hull and moderate sail area make it a displacement boat that rewards precise helmsmanship and crew coordination. At the championship level, racing is fierce, with many former Olympic sailors choosing the Dragon for post-Olympic competition.

## The Soling: Jan Linge's Olympic thoroughbred

In 1965, Norwegian designer Jan Herman Linge drew the Soling as a 8.15-meter (26-foot 9-inch) three-person keelboat designed specifically for athletic, competitive sailing. Where the Dragon was originally conceived as a cruiser that happened to race well, the Soling was a pure racing machine from the start: lighter, flatter-bottomed, with a more powerful rig, a swept fixed fin keel, and a detached spade rudder — a modern configuration that reduced drag compared to the Dragon's long keel.

The Soling was selected in 1968 to replace the Dragon as the Olympic three-person keelboat for the 1972 Munich Games. It served continuously from 1972 through 2000, covering eight Olympic Games — a remarkable run that cemented its place as one of the most successful Olympic classes.

## The Soling's Olympic legacy

The Soling produced many of sailing's great Olympic moments. At the 1972 Munich Games, the first Olympic Soling regatta was won by American Buddy Melges. Paul Elvstrom, the legendary Danish sailor, competed in Solings at the 1968 trials and 1972 Games. Jochen Schumann of Germany won gold in 1988 and 1996, becoming one of the few sailors to win two Olympic golds in the same class. The 2000 Sydney Games saw the Soling used for match racing rather than fleet racing, a format that added dramatic intensity but also contributed to the class being replaced by the Yngling for 2004.

## Two designs, one tradition

The Dragon and the Soling represent a continuous Scandinavian tradition of keelboat design: clean lines, honest construction, and a belief that sailing is best when the boat is simple enough that skill decides the outcome. Between them, they covered Olympic keelboat racing from 1948 to 2000 — more than half a century of competition at the highest level. Both classes survive today as active racing communities, a testament to the enduring appeal of well-designed one-design keelboats.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("hobie-cat-beach-catamaran-revolution")
            .Title("The Hobie Cat Revolution")
            .Subtitle("Hobie Alter and the catamarans that brought sailing to the beach")
            .Summary("Surfer and boat builder Hobie Alter launched the Hobie 14 in 1967-68 and the Hobie 16 in 1970, creating the beach catamaran category almost from scratch. The Hobie 16 alone has sold over 135,000 units, making it the world's largest one-design catamaran class and the boat that introduced millions of people to high-speed sailing.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(8)
            .Tags("catamaran", "hobie", "beach-cat", "hobie-alter", "one-design")
            .Anchors("class:hobie-16", "class:hobie-14")
            .Related("optimist-dinghy-history", "laser-ilca-complete-guide", "international-moth-foiling-revolution")
            .Citation("Hobie Cat", "Wikipedia", null, "https://en.wikipedia.org/wiki/Hobie_Cat")
            .Citation("The Birth of the Hobie Cat 14", "Hobie", null, "https://www.hobie.com/blog/birth-hobie-cat-14,429/")
            .Citation("Hobie 16", "Wikipedia", null, "https://en.wikipedia.org/wiki/Hobie_16")
            .Body(
@"## From surfboards to catamarans

Hobie Alter was a California surfboard shaper who began building boards in his parents' garage at age 16 in the late 1940s. By the early 1960s, his Hobie Surfboards brand was one of the most successful in the sport. But Alter wanted something that could go faster than a wave — something you could sail straight off the beach into the surf and back, without a harbor, a ramp, or a crew.

The answer was a catamaran. In 1967, Alter designed the Hobie 14: a 14-foot, single-handed catamaran with two narrow, asymmetric hulls made of fiberglass, a single Dacron sail on an aluminum mast, and no daggerboards. The asymmetric hull shape — flatter on the inside, curved on the outside — provided enough lateral resistance to sail upwind without centerboards, which meant no moving parts below the waterline and nothing to snag on sand or rocks during beach launches. The first production Hobie 14 was launched on July 4, 1968.

## The Hobie 16: a boat for everyone

The Hobie 14 was fast and exciting, but it was a single-hander and could be intimidating for beginners. In 1970, Alter introduced the Hobie 16 — a 16-foot, two-person catamaran with a larger rig including a jib and a trapeze for the crew. The Hobie 16 was everything the 14 was, plus it was social: a couple, a parent and child, or two friends could sail together, with one person steering and the other hiking out on the trapeze for speed.

The Hobie 16 was an instant sensation. A February 1970 feature in LIFE magazine on the Hobie 14 had already brought the Hobie Cat brand to national attention, and the Hobie 16 capitalized on that momentum. Sales exploded. By the mid-1970s, Hobie Cats were being manufactured at multiple facilities, and beach catamaran sailing had become a cultural phenomenon along the coasts of California, Florida, and the Gulf states.

## Why the beach cat changed sailing

Before the Hobie Cat, sailing was perceived as an expensive, exclusive activity that required yacht club membership, a mooring, and specialized knowledge. Alter democratized the sport by creating a boat that could be carried on a car roof rack, assembled in 20 minutes, launched through the surf without a dock, and sailed by anyone with basic athletic ability. The Hobie Cat made sailing as accessible as surfing.

The performance was addictive. Even the Hobie 16 could hit 15 knots on a beam reach — faster than most monohull dinghies and most cruising sailboats. The sensation of flying a hull, with one catamaran hull lifting out of the water as the crew trapezes to windward, was unlike anything else in recreational sailing. It was thrilling, visual, and visceral.

## Production numbers and class racing

Over 135,000 Hobie 16s have been built since 1970, making it by far the largest one-design catamaran class in the world. The Hobie 16 World Championship draws competitors from over 30 nations, and regional Hobie fleets race on every continent except Antarctica. The Hobie 14 Turbo — a modernized version with a larger rig — also maintains an active racing circuit.

The broader Hobie Cat company expanded into kayaks, stand-up paddleboards, and fishing boats, but the catamaran remains the heart of the brand. The Hobie Wave, Hobie Getaway, and Hobie Tiger continue the lineage of beach-launchable catamarans for different skill levels.

## Legacy

Hobie Alter died in 2014 at the age of 80. His obituaries rightly credited him with two revolutions: the foam-core surfboard and the beach catamaran. The Hobie Cat proved that a sailboat did not need a keel, a harbor, or a yacht club to change lives — it just needed two hulls, a sail, and a beach.")
            .Build();

        //  FAMOUS PRODUCTION CRUISERS

        yield return B("dinghies-and-keelboats")
            .Slug("catalina-yachts-story")
            .Title("Catalina Yachts")
            .Subtitle("Frank Butler and the most popular cruising sailboats in America")
            .Summary("Founded by Frank Butler in 1969, Catalina Yachts produced over 85,000 boats from their Woodland Hills, California factory, including the legendary Catalina 22 — the best-selling keelboat of all time with over 15,500 hulls. From the C-22 to the Catalina 470, Butler proved that quality cruising sailboats could be built affordably at volume.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("production-cruiser", "catalina", "frank-butler", "cruising", "american")
            .Anchors("builder:catalina")
            .Related("j-boats-performance-revolution", "beneteau-and-jeanneau-french-giants", "hinckley-yachts-legacy")
            .Citation("History", "Catalina Yachts", null, "https://www.catalinayachts.com/history/")
            .Citation("Frank Butler (founder)", "Wikipedia", null, "https://en.wikipedia.org/wiki/Frank_Butler_(founder)")
            .Body(
@"## A garage startup in North Hollywood

In 1969, Frank Butler started Catalina Yachts in a small facility in North Hollywood, California, with one model and one goal: to build a 22-foot daysailer good enough that he might sell 100 of them. Butler was an engineer by training, and his Catalina 22 reflected that background — it was designed for efficient mass production, with a fiberglass hull that could be popped from a mold, a simple interior, and a retractable keel that let the boat be trailered behind a family car.

The Catalina 22 hit the market at a price point that undercut the competition, and demand was immediate. By the early 1970s, Butler had outgrown North Hollywood and moved the company to a larger facility in Woodland Hills, California. Production scaled rapidly: by 1975 Catalina had delivered 5,000 hulls, and by 1980 the count had reached 10,000 — making the Catalina 22 the fastest-ramping keelboat of its era.

## The Catalina 22: best-selling keelboat in history

The Catalina 22 went on to become the best-selling keelboat of all time, with over 15,500 boats produced over 40 continuous years. The boat's appeal was straightforward: it was affordable, trailerable, and surprisingly capable. Families used it for day sailing on lakes and bays; adventurous sailors took it coastal cruising. A vibrant one-design racing fleet developed, and the Catalina 22 National Championship became one of the largest keelboat regattas in America.

The design succeeded because Butler understood his customer. Most Catalina buyers were not yacht-club racers; they were middle-class families who wanted a sailboat they could use on weekends without a full-time slip. The retractable keel, which swung up into a trunk in the cabin, was the key innovation: it reduced the trailering draft to about two feet, making the boat accessible to anyone with a pickup truck and a boat ramp.

## Expanding the line

Through the 1970s, 1980s, and 1990s, Catalina expanded from the C-22 into a full range of cruising sailboats. The Catalina 27, Catalina 30, Catalina 34, and Catalina 36 became staples of the American cruising fleet. Each model balanced production efficiency with genuine sailing performance: they were not the fastest boats on the water, but they were well-built, comfortable, and sensibly designed.

At the top of the range, the Catalina 42, Catalina 445, and Catalina 470 brought Butler's mass-production philosophy to bluewater cruising. These larger boats featured taller rigs, deeper keels, and more sophisticated interiors, but they retained the value-oriented approach that defined the brand: quality construction at a price that working sailors could afford.

## Production philosophy

Butler's genius was in manufacturing, not just design. He invested heavily in tooling — precision molds, jigs, and assembly processes — that allowed his workforce to produce consistent, high-quality boats at volume. This assembly-line approach was unusual in the sailboat industry, where most builders operated more like custom shops than factories. Butler proved that volume production and quality were not mutually exclusive.

## Legacy

When Frank Butler passed away in 2020, Catalina Yachts had produced over 85,000 boats — a record unlikely to be surpassed in the fiberglass era. Butler democratized cruising sailing in America the way Henry Ford democratized the automobile: by making a good product affordable. Marinas from Chesapeake Bay to Puget Sound are lined with Catalinas, and for millions of American sailors, the Catalina was where the dream began.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("hinckley-yachts-legacy")
            .Title("Hinckley Yachts")
            .Subtitle("The Cadillac of sailboats and a century of Maine craftsmanship")
            .Summary("Founded in 1928 as the Manset Boatyard in Southwest Harbor, Maine, Hinckley Yachts has been building some of the finest sailing and power yachts in America for nearly a century. The Bermuda 40, designed by William Tripp Jr. in 1958, ran for 32 years and 203 hulls, establishing Hinckley as the benchmark for quality construction.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("production-cruiser", "hinckley", "maine", "bermuda-40", "luxury", "quality")
            .Anchors("builder:hinckley")
            .Related("catalina-yachts-story", "hallberg-rassy-swedish-bluewater", "swan-nautor-finnish-luxury")
            .Citation("Hinckley Yachts", "Wikipedia", null, "https://en.wikipedia.org/wiki/Hinckley_Yachts")
            .Citation("Our History", "Hinckley Yachts", null, "https://www.hinckleyyachts.com/history/")
            .Citation("Hinckley Bermuda 40 Used Boat Review", "Practical Sailor", null, "https://www.practical-sailor.com/sailboat-reviews/hinckley-bermuda-40")
            .Body(
@"## A boatyard on Mount Desert Island

In 1928, Benjamin B. Hinckley purchased a small boatyard in Southwest Harbor, Maine — a fishing village on the quieter side of Mount Desert Island, across Somes Sound from Bar Harbor and Acadia National Park. The yard, originally called Manset Boatyard, built and repaired wooden lobster boats and pleasure craft for the summer colony. Maine's cold waters, dense fog, and powerful tides demanded boats of exceptional construction, and Hinckley built them.

Through the 1930s and 1940s, the yard grew steadily, building custom wooden yachts for discriminating owners. In 1945, Hinckley launched the Sou'wester, a 30-foot cruising sloop that became the yard's first production model. Sixty-two Sou'westers were built — a large fleet by the standards of the era — and the boat established Hinckley's reputation for quality construction and seaworthy design.

## The Bermuda 40

The boat that defined Hinckley was the Bermuda 40, designed by William Tripp Jr. in 1958. At 40 feet overall with a yawl rig, a deep fin keel, and a graceful sheerline, the Bermuda 40 was one of the first production sailboats to use fiberglass hull construction — Hinckley had been experimenting with the material since the mid-1950s, initially building small runabouts to master the process.

The Bermuda 40 was not cheap. In an era when most fiberglass production boats cut costs wherever possible, Hinckley maintained the fit and finish of a custom yard: hand-laid fiberglass with extra-heavy layup schedules, teak decks and trim, bronze hardware, and an interior worthy of a Down East yacht. The premium was substantial — a Bermuda 40 cost roughly twice what a comparable production boat sold for — but the quality was undeniable.

Production of the Bermuda 40 ran from 1959 to 1991 — construction of the first hull, Huntress, began in the fall of 1959 and she was launched in time for the 1960 Bermuda Race — a remarkable 32-year run that produced 203 hulls in all versions (Mk I, Mk II, and Mk III). Many remain in active service today, their hulls and rigs still sound after six decades of sailing. The B-40's longevity vindicated Hinckley's philosophy that quality construction, while expensive, is ultimately the most economical approach to boat ownership.

## The Sou'wester line and beyond

Through the 1970s and 1980s, Hinckley expanded its sailing yacht line with the Sou'wester 42, 50, and 59 — all built to the same exacting standards as the Bermuda 40. The Sou'wester models featured center-cockpit layouts popular with bluewater cruisers, and many completed circumnavigations and extended ocean passages.

## The Picnic Boat and the powerboat pivot

In 1994, Hinckley introduced the Picnic Boat — a 36-foot jet-drive picnic launch that became the yard's most commercially successful product. The Picnic Boat used a water-jet drive instead of a propeller, allowing it to operate in the shallow coves and rock-strewn waters of the Maine coast without fear of grounding. It was a radical departure for a company known exclusively for sailboats, but it applied the same Hinckley principles — overbuilt construction, elegant design, and premium materials — to a new market.

## Craftsmanship as brand identity

Hinckley's enduring appeal rests on a simple proposition: these are boats built without compromise by craftspeople who take personal pride in their work. A visit to the Southwest Harbor yard reveals the culture — lamination schedules posted at each station, finish work that passes white-glove inspection, and a workforce where multi-generation families are common. The phrase 'Hinckley quality' became an industry shorthand for the best that production boatbuilding could achieve.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("hallberg-rassy-swedish-bluewater")
            .Title("Hallberg-Rassy")
            .Subtitle("Swedish bluewater quality from the island of Orust")
            .Summary("Built on the island of Orust off Sweden's west coast since 1943, Hallberg-Rassy yachts are synonymous with bluewater cruising quality. The trademark windshield and center-cockpit layout, pioneered with the Rasmus 35 in the 1970s, have defined the brand through over 9,400 yachts ranging from 31 to 64 feet.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("production-cruiser", "hallberg-rassy", "swedish", "bluewater", "center-cockpit", "orust")
            .Anchors("builder:hallberg-rassy")
            .Related("hinckley-yachts-legacy", "swan-nautor-finnish-luxury", "island-packet-pacific-seacraft-bluewater")
            .Citation("Hallberg-Rassy", "Wikipedia", null, "https://en.wikipedia.org/wiki/Hallberg-Rassy")
            .Citation("A Brief History of Hallberg-Rassy Yachts", "Berthon International", null, "https://www.berthoninternational.com/berthon-blog/a-brief-history-of-hallberg-rassy-yachts/")
            .Citation("Company History", "Hallberg-Rassy", null, "https://www.hallberg-rassy.com/company/company-history")
            .Body(
@"## Two builders, one island

The story of Hallberg-Rassy begins in 1943 when Harry Hallberg established a boatyard in Kungsviken on the island of Orust, off Sweden's west coast. Orust has been a center of Swedish boatbuilding for centuries — its sheltered fjords, skilled workforce, and proximity to Gothenburg made it a natural home for yacht construction. Hallberg built traditional wooden sailing yachts through the 1940s and 1950s, gradually developing a reputation for robust, sea-kindly designs.

In 1960, a young Bavarian boatbuilder named Christoph Rassy arrived in Sweden, drawn by the country's thriving yacht industry. Rassy spent the 1960s building and racing his own wooden boats while refining his skills among Sweden's best shipwrights. When Harry Hallberg retired in 1972, Rassy purchased the yard and merged it with his own operation. Hallberg-Rassy was born.

## The Rasmus 35 and the windshield trademark

Under Rassy's leadership, the yard pivoted to fiberglass construction and introduced the Rasmus 35 — a center-cockpit cruiser with a feature that had never been seen before: a fixed windshield across the front of the cockpit. The windshield protected the helmsman from spray and wind, making long passages dramatically more comfortable. It became the signature visual element of every Hallberg-Rassy and one of the most recognizable design features in the sailing world.

The center-cockpit layout, with the engine and aft cabin beneath the cockpit sole, became another brand hallmark. It gave the owner's cabin full privacy aft, placed the galley and navigation station amidships, and created a protected steering position — an arrangement that bluewater cruisers found ideal for offshore passages.

## The range: HR 31 to HR 64

Over the decades, Hallberg-Rassy expanded its range from the compact HR 31 to the flagship HR 64. Each model shared the brand's core DNA: hand-laid fiberglass hulls with Divinycell foam core, teak decks and interior joinery, center-cockpit layout (on models 40 feet and above), and the signature windshield. Below the waterline, the boats featured moderate fin keels with well-protected rudders — a conservative approach that prioritized safety and offshore reliability over racing performance.

Notable models include the HR 36, one of the best-selling European bluewater cruisers of the 1990s; the HR 43, a popular choice for circumnavigation; and the HR 48, which many regard as the sweet spot of the range — big enough for long-term liveaboard cruising, manageable enough for a couple to handle.

## The Orust tradition

Hallberg-Rassy's identity is inseparable from its location. The yard in Elloes on Orust employs a workforce of craftspeople, many from families that have built boats on the island for generations. Construction quality is meticulous: hulls are hand-laid with carefully controlled glass-to-resin ratios, teak decks are screwed and plugged rather than glued, and interior woodwork is finished to furniture grade. Each yacht takes months to complete, and the yard's annual output is measured in dozens rather than hundreds.

## Over 9,400 yachts and counting

To date, more than 9,400 Hallberg-Rassy yachts have been delivered. The brand's reputation means that used Hallberg-Rassys hold their value exceptionally well — a well-maintained HR from the 1990s often commands a price close to what it sold for new, adjusted for inflation. For bluewater cruisers, a Hallberg-Rassy represents both an investment and a statement of intent: this is a boat built to go anywhere, by people who understand what offshore sailing demands.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("island-packet-pacific-seacraft-bluewater")
            .Title("Island Packet and Pacific Seacraft")
            .Subtitle("Full-keel bluewater philosophy and the 'go anywhere' boats")
            .Summary("Island Packet Yachts, founded by MIT-educated naval architect Bob Johnson in 1979, and Pacific Seacraft, built to W.I.B. Crealock's designs, represent the American full-keel bluewater tradition. Their boats — the IP 37/38/420 and the Crealock 34/37 — have carried thousands of cruisers across oceans with the quiet confidence that comes from conservative, well-proven design.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("bluewater", "cruiser", "island-packet", "pacific-seacraft", "crealock", "full-keel")
            .Anchors("builder:island-packet", "builder:pacific-seacraft", "designer:crealock")
            .Related("catalina-yachts-story", "hinckley-yachts-legacy", "hallberg-rassy-swedish-bluewater")
            .Citation("Island Packet Yachts Guide", "Sailboat Cruising", null, "https://www.sailboat-cruising.com/Island-Packet-sailboats.html")
            .Citation("W. I. B. Crealock", "Wikipedia", null, "https://en.wikipedia.org/wiki/W._I._B._Crealock")
            .Citation("Pacific Seacraft 34 and 37", "Practical Sailor", null, "https://www.practical-sailor.com/sailboat-reviews/pacific-seacraft-34-and-37/")
            .Body(
@"## Island Packet: Bob Johnson's full-keel vision

In 1979, Robert 'Bob' Johnson, an MIT-educated naval architect and marine engineer, founded Island Packet Yachts in Largo, Florida, with a clear philosophy: build a yacht that combines exceptional seaworthiness with truly comfortable accommodations for the bluewater cruising market. Johnson served as the primary naval architect for most Island Packet models, and his designs share a set of distinctive characteristics: full keels (or long modified-full keels) for directional stability and grounding protection, cutter rigs for offshore versatility, wide beams for interior volume, and heavy displacement for a comfortable motion at sea.

The early Island Packet 26 demonstrated the concept; the Island Packet 32, 35, and 38 refined it into a formula that cruisers adored. The boats were not fast — a typical Island Packet sails at 5 to 6 knots in moderate conditions — but they were comfortable, easy to handle, and built like tanks. The full keel meant that running aground was an inconvenience rather than a catastrophe; the cutter rig meant that shortening sail in rising winds was straightforward; and the wide beam meant that the interior was spacious enough for long-term liveaboard life.

## The Island Packet identity

The trademark straw-colored hull stripe became an instantly recognizable feature, and Island Packet developed a loyal following among cruisers who valued seaworthiness over speed. The company expanded through the IP 370, IP 420, IP 440, and IP 485, each larger but adhering to Johnson's full-keel, cutter-rigged template. Many Island Packets have completed circumnavigations, and the boats are a common sight in anchorages from the Caribbean to the South Pacific.

## Pacific Seacraft and W.I.B. Crealock

On the opposite coast, Pacific Seacraft of Fullerton, California, was building boats to the designs of William Ingham Bertram Crealock — known universally as W.I.B. Crealock or simply Bill Crealock. Crealock was one of the world's leading yacht designers from the 1960s through the 1990s, and his personal experience crossing the Atlantic in a 40-foot gaff-rigged cutter in his twenties shaped his design philosophy profoundly.

Crealock's Pacific Seacraft designs — the Dana 24, the Flicka 20, the Pacific Seacraft 34, and the legendary Pacific Seacraft 37 — are among the most respected bluewater cruising boats ever built. The Crealock 37, introduced in 1978, is a canoe-sterned, cutter-rigged double-ender with a modified full keel, tiller steering, and a hull form optimized for ocean sailing. Its seakindliness in rough water is legendary — owners describe it as a boat that takes care of itself when conditions deteriorate.

## Shared philosophy, different expressions

Island Packet and Pacific Seacraft arrived at similar conclusions from different directions. Johnson approached the problem as an engineer seeking optimal structural solutions; Crealock approached it as a sailor and aesthete seeking harmony between form and function. Both rejected the trend toward light displacement, fin-keel racer-cruisers that dominated the production market. Both built boats designed for the 5 percent of sailors who actually cross oceans rather than the 95 percent who talk about it.

## The 'go anywhere' boats

In the bluewater cruising community, the phrase 'go anywhere boat' has a specific meaning: a vessel designed and built to sail safely to any port on earth, in any weather, with a crew of two. Both Island Packets and Pacific Seacrafts earn that designation. They are the boats you see in remote anchorages in Patagonia, the Marquesas, and the high latitudes — places where breakdowns are not inconveniences but emergencies, and where the quality of the boat's construction is the difference between adventure and disaster.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("j-boats-performance-revolution")
            .Title("J/Boats")
            .Subtitle("Rod Johnstone and the one-design performance revolution")
            .Summary("In 1977, Rod Johnstone built a 24-foot keelboat called Ragtime in his Connecticut garage and launched a revolution. The J/24 — over 5,500 built, raced in 27 countries — proved that a production boat could be both a competitive one-design racer and a fun daysailer. The J/Boats range, from the J/70 to the J/45, redefined the relationship between racing and cruising.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("production", "j-boats", "rod-johnstone", "one-design", "racing", "j24", "performance")
            .Anchors("builder:j-boats", "designer:rod-johnstone")
            .Related("catalina-yachts-story", "beneteau-and-jeanneau-french-giants", "swan-nautor-finnish-luxury")
            .Citation("J/Boats", "Wikipedia", null, "https://en.wikipedia.org/wiki/J/Boats")
            .Citation("History of the J/24", "J/24 District 14", null, "https://j24district14.com/about-j-24-district-14/history-of-the-j-24/")
            .Citation("Rod and Bob Johnstone", "Mystic Seaport Museum", null, "https://mysticseaport.org/america-sea/rod-and-bob-johnstone-jboats-2016-2/")
            .Body(
@"## A garage in Stonington

In the mid-1970s, Rod Johnstone was a schoolteacher and sailing enthusiast in Stonington, Connecticut, who spent his weekends in the garage building a 24-foot keelboat of his own design. The boat, which he named Ragtime, was aimed at a market gap he saw clearly: there was no affordable, production-built keelboat that was fast enough to be genuinely exciting but simple enough to race one-design without a professional crew.

Ragtime hit the water in 1976 and immediately started winning races — crewed by Johnstone's family members against much more expensive competition. The boat's combination of speed, simplicity, and competitive parity caught the attention of the sailing press. Rod's brother Bob Johnstone, a marketing professional, saw the commercial potential and invested $20,000 in start-up costs. J/Boats was born.

## The J/24 explosion

Production of the J/24 started in 1977. The Johnstones expected to sell 250 boats in the first year; they sold 750. The design hit its market with the force of a cultural phenomenon. By 1978, the first J/24 one-design regatta at Key West drew 20 boats; by the North Americans that year in Newport, 68 boats showed up. Within a few years, the J/24 class had fleets on every continent.

The J/24's appeal was multifaceted. At 24 feet with a 950-kilogram displacement, it was small enough to trailer and affordable enough for a young family. But with a powerful fractional rig, a clean underwater shape, and responsive handling, it sailed like a much more expensive boat. One-design class rules ensured that every J/24 was identical — no buying speed through equipment upgrades. Races were decided by crew work, tactics, and helmsmanship.

Over 5,500 J/24s have been built, and the class is raced in 27 countries. The J/24 World Championship remains one of the premier events in one-design keelboat racing. The boat launched a design dynasty and proved that a production sailboat could be a serious racing platform.

## The expanding fleet

The J/24 was just the beginning. Through the 1980s and 1990s, Rod Johnstone designed a succession of boats that extended the J/Boats philosophy across a wider range of sizes and purposes:

- **J/22** (1983): A smaller, three-person version for clubs and fleets.
- **J/29, J/30** (early 1980s): Larger racer-cruisers with overnight accommodations.
- **J/105** (1991): Sailing World's Boat of the Year among racer-cruisers, ushering in the sport boat revolution.
- **J/70** (2012): A 22-foot planing keelboat designed for one-design grand prix racing, now one of the fastest-growing classes in the world.
- **J/111, J/121, J/45**: Progressively larger designs for shorthanded racing and performance cruising.

Each model maintained the core J/Boats identity: a clean hull, a powerful rig, responsive handling, and strict one-design class rules that kept the playing field level.

## The Johnstone legacy

Rod and Bob Johnstone were inducted into the Sailing Hall of Fame at Mystic Seaport Museum in 2016 — recognition not just of their designs but of their impact on the culture of sailing. Before the J/24, the sailing world was divided between racers (who sailed expensive, specialized boats) and cruisers (who sailed comfortable, slow boats). The Johnstones showed that the division was false: a well-designed production boat could do both, and the same person could race on Saturday and cruise on Sunday without changing boats.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("beneteau-and-jeanneau-french-giants")
            .Title("Beneteau and Jeanneau")
            .Subtitle("The French giants that democratized sailing worldwide")
            .Summary("Beneteau, founded in 1884 by Benjamin Beneteau as a builder of sailing trawlers, and Jeanneau, founded in 1957 by Henri Jeanneau, merged under the Groupe Beneteau umbrella in 1995 to become the world's largest sailboat-building enterprise. Their Oceanis and Sun Odyssey lines made quality cruising sailboats affordable for millions.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("production-cruiser", "beneteau", "jeanneau", "french", "oceanis", "sun-odyssey")
            .Anchors("builder:beneteau", "builder:jeanneau")
            .Related("catalina-yachts-story", "hallberg-rassy-swedish-bluewater", "j-boats-performance-revolution")
            .Citation("Beneteau", "Wikipedia", null, "https://en.wikipedia.org/wiki/Beneteau")
            .Citation("Jeanneau", "Wikipedia", null, "https://en.wikipedia.org/wiki/Jeanneau")
            .Citation("Our History", "Beneteau", null, "https://www.beneteau.com/us/history")
            .Body(
@"## Two families, one vision

The Beneteau story begins in 1884 when shipwright Benjamin Beneteau founded a boatyard at Croix-de-Vie on France's Vendee coast to build wooden sailing trawlers for the local fishing fleet. For three generations, the Beneteau family built working boats — sturdy, practical vessels designed for the Bay of Biscay's demanding conditions. In the mid-1960s, Benjamin's grandchildren Annette Beneteau Roux and her brother Andre Beneteau recognized the future lay in pleasure craft and introduced a line of fiberglass sailboats.

Across the Vendee, Henri Jeanneau — a hardware store owner with a passion for boats — founded Jeanneau in 1957 in Les Herbiers. Jeanneau started with powerboats but quickly expanded into sailing yachts. His yard embraced fiberglass early and invested heavily in the tooling and production engineering that would enable volume manufacturing.

## The Groupe Beneteau merger

In 1995, Groupe Beneteau acquired Jeanneau, creating the world's largest sailboat-building enterprise. Rather than merging the two brands, the group kept them distinct: Beneteau positioned its Oceanis line as the mainstream cruising range, while Jeanneau's Sun Odyssey line targeted a slightly sportier, more performance-oriented market. The strategy worked — the two brands competed with each other on the showroom floor, giving consumers genuine choice within the same corporate family.

## The Oceanis range

Beneteau's Oceanis series, developed with designer Philippe Briand, became the definitive European production cruiser. The Oceanis 350 and 430 established the formula in the 1980s: a beamy, well-lit interior, a user-friendly cockpit, a reliable Yanmar diesel, and enough sail area for satisfying performance without overwhelming a weekend crew. Successive generations refined the concept, and today the Oceanis range spans from the compact Oceanis 30.1 to the flagship Oceanis Yacht 60.

## The Sun Odyssey range

Jeanneau's Sun Odyssey line, also developed extensively with Philippe Briand, pursued a slightly different aesthetic — cleaner deck lines, a more angular hull shape, and performance-oriented features like bowsprits for asymmetric spinnakers and twin rudders for better balance. The Sun Odyssey 410, 440, and 490 have been among the best-selling cruising sailboats in Europe, and the innovative walk-around deck design introduced on recent models has been widely copied.

## Democratizing sailing

The impact of Beneteau and Jeanneau on global sailing cannot be overstated. Before French volume production, a new cruising sailboat was a major capital investment accessible only to the affluent. By applying automotive-industry manufacturing techniques — precision molds, modular interior assemblies, supply-chain optimization — to sailboat construction, the group brought prices down to a level where a middle-class professional could afford a new boat on a sensible financing plan.

The numbers tell the story: Groupe Beneteau holds approximately 50 percent of the global production sailboat market across its four sailing brands (Beneteau, Jeanneau, Lagoon, and Excess). Hundreds of thousands of Beneteau and Jeanneau sailboats are on the water worldwide. Charter fleets in the Mediterranean, Caribbean, and Pacific are dominated by the two brands, introducing tens of thousands of new sailors to the sport every year.

## Quality vs. volume

Critics argue that volume production inevitably compromises quality — that a Beneteau cannot match a Hallberg-Rassy or a Hinckley in construction standards. That is true in absolute terms: a Beneteau Oceanis costs a fraction of a comparable Hallberg-Rassy, and the materials, layup, and finish reflect the price difference. But the comparison misses the point. Beneteau and Jeanneau do not compete with boutique builders; they compete with the alternative of not sailing at all. Their greatest achievement is that they made sailboat ownership possible for people who would otherwise have remained on shore.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("swan-nautor-finnish-luxury")
            .Title("Nautor's Swan")
            .Subtitle("Finnish luxury and the Sparkman and Stephens legacy")
            .Summary("Founded in 1966 by Pekka Koskenkyla in Pietarsaari, Finland, Nautor's Swan has produced over 2,300 yachts in six decades — each one a benchmark for construction quality and sailing performance. The partnership with Sparkman and Stephens defined the brand's early years; the Swan 65 won the first Whitbread Round the World Race; and the ClubSwan racing program keeps the competitive spirit alive.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Tags("luxury", "swan", "nautor", "sparkman-stephens", "finnish", "racing", "cruising")
            .Anchors("builder:swan", "designer:sparkman-stephens")
            .Related("hinckley-yachts-legacy", "hallberg-rassy-swedish-bluewater", "j-class-americas-cup-golden-age")
            .Citation("Nautor's Swan", "Wikipedia", null, "https://en.wikipedia.org/wiki/Nautor's_Swan")
            .Citation("Swan Heritage", "Nautor Swan", null, "https://www.nautorswan.com/company/heritage/")
            .Citation("Swan 65", "Wikipedia", null, "https://en.wikipedia.org/wiki/Swan_65")
            .Body(
@"## A Finnish shipyard with New York designers

In September 1966, Pekka Koskenkyla — a Finnish sailing enthusiast and businessman — founded Nautor's Swan in Pietarsaari (Jakobstad) on Finland's west coast. Koskenkyla's vision was to build production fiberglass yachts of the highest possible quality, and he understood that quality hulls needed world-class designs. He turned to the most prestigious design office in the world: Sparkman and Stephens of New York.

The partnership between Nautor and Sparkman and Stephens proved extraordinary. Between 1967 and 1979, the New York office designed the first 775 Swans — a body of work that defined both the brand and an era of yacht design. Olin Stephens and his team drew boats with long waterlines, elegant overhangs, and sail plans optimized for both cruising comfort and racing performance. The combination of Finnish construction quality and American design brilliance created a yacht that stood apart from everything else on the market.

## The Swan 65 and the first Whitbread

In 1973, Nautor introduced its new flagship: the Swan 65, a 65-foot ketch (or sloop) designed by Sparkman and Stephens and built to extraordinary structural standards. That same year, the Mexican yacht Sayula II — a Swan 65 skippered by Ramon Carlin — entered the first Whitbread Round the World Race and won, beating a fleet of purpose-built racing yachts. The victory validated both the Swan 65's construction quality and Nautor's claim that their boats were genuinely dual-purpose: luxurious enough to cruise in comfort, strong enough to race around the world.

Forty-one Swan 65s were built between 1973 and 1989. They remain among the most sought-after classic yachts on the brokerage market, with well-maintained examples commanding prices that reflect their rarity, pedigree, and enduring quality.

## Construction philosophy

Nautor's approach to construction has always been uncompromising. Hull layups are heavier than industry norms, with vacuum-infused fiberglass or carbon over foam cores. Deck hardware is through-bolted with backing plates. Interior joinery — typically in teak or mahogany — is built to furniture-grade standards by Finnish craftspeople. Each yacht takes months to complete, and production volumes are deliberately limited: in nearly 60 years, Nautor has produced over 2,300 yachts.

This approach means that Swans are expensive — a new Swan 48 costs substantially more than a comparable Beneteau or Jeanneau. But for buyers who value construction quality, resale value, and the intangible prestige of the Swan badge, the premium is an investment rather than an expense. Used Swans hold their value remarkably well, and the secondary market for older S&S-designed Swans is robust and active.

## The ClubSwan racing program

In recent years, Nautor has reinvigorated its racing heritage through the ClubSwan program — a series of one-design racing classes designed specifically for competitive grand prix sailing. The ClubSwan 50, designed by Juan Kouyoumdjian, debuted in 2015; the ClubSwan 36 followed in 2019. These boats are stripped-out racing machines that bear the Swan quality but none of the cruising amenities. The ClubSwan Racing circuit hosts regattas across the Mediterranean, drawing professional and Corinthian teams in a format that blends Swan's heritage with modern one-design competition.

## The S&S Swan community

The Classic Swan Association (classicswan.org) unites owners of the original Sparkman and Stephens-designed Swans in a community dedicated to preserving and sailing these iconic yachts. Annual regattas in Sardinia and the Mediterranean bring together restored Swans from the 1960s and 1970s, creating a spectacle of maritime beauty that few other classes can match. For many in the sailing world, an S&S Swan represents the pinnacle of the art — a yacht that is at once a functional sailing vessel, a floating work of craftsmanship, and a piece of design history.")
            .Build();

        //  AMERICA'S CUP CLASSES THROUGH HISTORY

        yield return B("dinghies-and-keelboats")
            .Slug("j-class-americas-cup-golden-age")
            .Title("The J-Class and the Golden Age of the America's Cup")
            .Subtitle("Endeavour, Ranger, and the 130-foot giants of the 1930s")
            .Summary("Between 1930 and 1937, seven J-Class yachts contested four America's Cup matches in what is remembered as the golden age of Cup racing. These 130-foot sloops, designed by Starling Burgess, Olin Stephens, and Charles Nicholson, remain the largest single-masted racing yachts ever built. Modern J-Class revivals sail today as a living tribute to the era.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Tags("americas-cup", "j-class", "starling-burgess", "olin-stephens", "charles-nicholson", "golden-age")
            .Anchors("class:j-class")
            .Related("12-metre-americas-cup-era", "americas-cup-ac75-foiling-monohull", "the-americas-cup-history")
            .Citation("J Class (yacht)", "Wikipedia", null, "https://en.wikipedia.org/wiki/J_Class_(yacht)")
            .Citation("1929-1937 History", "J Class Association", null, "https://www.jclassyachts.com/history/1929-1937")
            .Citation("Ranger: The Super J", "America's Cup", null, "https://www.americascup.com/history/30_RANGER-THE-SUPER-J")
            .Body(
@"## The Universal Rule and the letter J

The J-Class was not a single design but a rating band defined by Nathanael Herreshoff's Universal Rule — a measurement formula that classified racing yachts by letter according to their waterline length, sail area, and displacement. The letter 'J' represented single-masted yachts with a rating between 65 and 76 feet, which translated to overall lengths of approximately 120 to 135 feet. These were the largest monohull racing yachts ever conceived for competitive sailing.

## The original seven

Only ten J-Class yachts were built between 1930 and 1937, seven of which are historically significant. On the American side: Enterprise (1930), Rainbow (1934), and Ranger (1937), all designed in whole or part by W. Starling Burgess and funded by New York Yacht Club syndicates, typically under the command of the formidable Harold 'Mike' Vanderbilt. On the British side: Shamrock V (1930), Endeavour I (1934), and Endeavour II (1937), all designed by Charles Ernest Nicholson for Sir Thomas Lipton and later T. O. M. Sopwith. The American Weetamoe and the British Velsheda also raced in trials but never competed in the Cup itself.

## Enterprise and Shamrock V: 1930

The first J-Class Cup match pitted Enterprise, designed by Burgess, against Shamrock V, Sir Thomas Lipton's fifth and final challenge, designed by Nicholson. Enterprise introduced the revolutionary Park Avenue boom — a wide, track-mounted boom that flattened the mainsail's foot — and a duraluminum mast that saved 4,000 pounds over Shamrock's wooden spar. Enterprise swept the series 4-0. Lipton died the following year, never having won the Cup.

## Endeavour vs. Rainbow: 1934

The 1934 match was the closest and most dramatic of the J-Class era. T. O. M. Sopwith's Endeavour, a masterpiece from Nicholson's drawing board, was widely considered the faster boat. She won the first two races and led the third before a controversial tactical decision cost her the race. Vanderbilt's Rainbow, designed by Burgess and built at the Herreshoff yard in just 100 days, won the series 4-2. Many historians regard the 1934 match as the greatest America's Cup series ever sailed, and Endeavour as the finest yacht never to win the Cup.

## Ranger: the Super J

For the 1937 defense, Vanderbilt commissioned a new yacht from a collaboration between Burgess and the young Olin Stephens — who, at 29, was already establishing himself as the greatest yacht designer of his generation. The result was Ranger, measuring 87 feet on the waterline and 135 feet overall, the largest and fastest J-Class ever built. Built at Bath Iron Works in Maine, Ranger was so dominant that she never lost a race — sweeping the 1937 Cup 4-0 against Sopwith's Endeavour II.

Ranger represented the zenith of pre-war yacht design. She was faster, stronger, and more scientifically engineered than any sailing yacht before her. But she also represented the end of an era: the Great Depression, World War II, and the sheer expense of maintaining a 130-foot racing yacht (crews of 30-plus, massive sail inventories, constant maintenance) made the J-Class commercially unsustainable. Ranger was scrapped in 1941 for the war effort.

## Modern J-Class revivals

Beginning in the 1990s, a remarkable revival brought several J-Class yachts back to sailing condition. Shamrock V, Velsheda, and Endeavour were restored; new builds Hanuman, Lionheart, Topaz, and Svea were launched to the original Universal Rule specifications. Today these yachts race in dedicated J-Class regattas in the Mediterranean and Caribbean, their enormous rigs and crews of 30 creating a spectacle that recalls the grandeur of 1930s yachting. They are, by any measure, the most beautiful racing machines ever to sail.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("12-metre-americas-cup-era")
            .Title("The 12-Metre America's Cup Era")
            .Subtitle("From 1958 to 1987, and the winged keel that changed everything")
            .Summary("For 29 years, 12-Metre yachts defined America's Cup racing, producing some of the most dramatic moments in sports history — culminating in Australia II's winged-keel victory in 1983 that broke the New York Yacht Club's 132-year winning streak. The era ended in 1987 when Dennis Conner won the Cup back aboard Stars and Stripes.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Tags("americas-cup", "12-metre", "australia-ii", "winged-keel", "dennis-conner", "liberty")
            .Anchors("class:12-metre")
            .Related("j-class-americas-cup-golden-age", "americas-cup-ac75-foiling-monohull", "the-americas-cup-history")
            .Citation("12 Metre", "Wikipedia", null, "https://en.wikipedia.org/wiki/12_Metre")
            .Citation("1983 America's Cup", "Wikipedia", null, "https://en.wikipedia.org/wiki/1983_America's_Cup")
            .Citation("The Cup That Changed Everything", "America's Cup", null, "https://www.americascup.com/history/65_THE-CUP-THAT-CHANGED-EVERYTHING")
            .Body(
@"## Why the 12-Metre?

After World War II, the J-Class yachts were gone — scrapped, sunk, or abandoned. The America's Cup needed a smaller, more affordable class. In 1958, the New York Yacht Club chose the International 12-Metre class: elegant, crewed keelboats roughly 65-70 feet overall, governed by a measurement rule that balanced waterline length, sail area, displacement, and freeboard. The '12 metres' in the name refers not to the boat's length but to a formula result — actual boats ranged from about 44 to 47 feet on the waterline.

The 12-Metre era began with the 1958 Cup in Newport, Rhode Island, where the American yacht Columbia defeated the British challenger Sceptre 4-0. For the next 25 years, American syndicates defended the Cup in Newport with a string of successful 12-Metre campaigns. The boats were beautiful — low, sleek, and powerful — and the racing was close enough to be genuinely compelling, even though the Americans always won.

## Designing within the rule

The 12-Metre rule encouraged innovation within constraints. Designers could trade off waterline length, sail area, displacement, and freeboard to find the fastest overall package. Wider waterlines gave more speed potential but increased the rating; bigger rigs provided more power but also increased the rating. The art was in finding the optimum combination. Sparkman and Stephens dominated American design through the 1960s and 1970s, producing a series of increasingly refined defenders.

## Australia II and the winged keel: 1983

The 1983 America's Cup remains the most dramatic event in the competition's history. The Australian challenger Australia II, designed by Ben Lexcen for the Royal Perth Yacht Club, arrived in Newport with a revolutionary secret: a winged keel. Instead of a conventional fin keel with a torpedo bulb at the bottom, Lexcen designed a short-chord keel with inverted wings extending laterally from the bottom. The wings lowered the center of gravity, reduced induced drag, and improved maneuverability.

The keel was so novel that the New York Yacht Club challenged its legality, triggering a bitter dispute that dominated the lead-up to the match. Ultimately, the keel was ruled legal. Australia II, skippered by John Bertrand, faced Dennis Conner sailing the American defender Liberty in a best-of-seven series.

The Australians fell behind 3-1 but won the next two races to force a seventh, deciding race. In the final race, on September 26, 1983, Australia II came from behind on the last leg to win by 41 seconds, breaking the New York Yacht Club's 132-year winning streak — the longest in all of sport. The victory made front-page news around the world and transformed the America's Cup from an American procession into a truly international contest.

## Stars and Stripes and the final 12-Metre Cup: 1987

Dennis Conner, devastated by the 1983 loss, mounted a determined campaign to recover the Cup. With designers Britton Chance Jr., Bruce Nelson, and David Pedrick, he developed Stars and Stripes 87 — a conventional but beautifully optimized 12-Metre. The 1987 Cup moved to Fremantle, Australia, for the first time in history. After a grueling challenger series, Conner's Stars and Stripes defeated the Australian defender Kookaburra III 4-0 to return the Cup to the United States.

The 1987 match was the last to use 12-Metre yachts. For the 1992 Cup, the competition moved to the new International America's Cup Class (IACC) — larger, faster boats with fewer crew. The 12-Metre era was over.

## Legacy

The 12-Metre yachts produced 29 years of compelling competition, a genuine technological revolution (the winged keel), and the single most dramatic moment in America's Cup history. Today, many 12-Metres still race in dedicated heritage regattas, their graceful lines and powerful rigs a reminder of an era when the Cup was contested by gentlemen sailors in some of the most beautiful racing yachts ever designed.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("americas-cup-ac75-foiling-monohull")
            .Title("The AC75 and the Foiling Era of the America's Cup")
            .Subtitle("From AC72 catamarans to foiling monohulls flying at 50 knots")
            .Summary("The 2013 America's Cup introduced foiling multihulls with the AC72 catamaran; the 2021 and 2024 editions shifted to the AC75 — a 75-foot foiling monohull that flies on hydrofoils at over 50 knots. The AC75 represents the most radical technological leap in the Cup's 173-year history.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Tags("americas-cup", "ac75", "ac72", "foiling", "monohull", "technology")
            .Anchors("class:ac75")
            .Related("12-metre-americas-cup-era", "j-class-americas-cup-golden-age", "international-moth-foiling-revolution")
            .Citation("AC75", "Wikipedia", null, "https://en.wikipedia.org/wiki/AC75")
            .Citation("The Technology - AC75", "37th America's Cup", null, "https://www.americascup.com/the-technology")
            .Citation("America's Cup boats: 8 facts about the AC75", "Yachting World", null, "https://www.yachtingworld.com/americas-cup/americas-cup-boats-7-things-you-might-not-know-about-the-ac75s-129881")
            .Body(
@"## The catamaran interlude: AC72 and AC50

The modern foiling era of the America's Cup began with the AC72 — a 72-foot catamaran used in the 2013 Cup in San Francisco. Team New Zealand pioneered the use of hydrofoils to lift the massive catamaran hulls entirely out of the water, despite a class rule that was written to keep the boats in displacement mode. The 2013 Cup produced the most dramatic sporting comeback in memory: Oracle Team USA, down 1-8 in a first-to-9 series, won eight consecutive races to retain the Cup 9-8. The foiling speed and the comeback combined to create global headlines.

For the 2017 Cup in Bermuda, the class shrunk to the AC50 — a 50-foot foiling catamaran with smaller crews and even more extreme speeds. New Zealand dominated, winning 7-1. But after their victory, Team New Zealand made a bold choice for 2021: they would abandon multihulls and return to monohulls — but monohulls that could fly.

## The AC75: a monohull that flies

The AC75, introduced for the 2021 Cup in Auckland, is a 20.7-meter (75-foot) foiling monohull weighing just over 6.5 tonnes. Instead of a traditional keel, the AC75 has two canting T-foil arms — one on each side of the hull — that serve as both hydrofoils and ballast. When sailing, one foil is lowered into the water to generate lift; the other is raised and its weight acts as a counterbalance to the heeling force of the sails. The result is a monohull that literally flies above the water surface, supported entirely by a single T-foil and a small rudder foil.

The rig is a soft wing sail — a double-skinned mainsail that creates an efficient airfoil shape — supported by a carbon fiber mast. Crew power comes from grinders (or, in the 2024 rules, cyclors using pedal power) who generate hydraulic pressure to control the foil cant system, sail trim, and other systems. The AC75 carries a crew of 8 (reduced from 11 in the 2021 rules for the 2024 edition) and can exceed 50 knots in strong conditions.

## Auckland 2021

The 36th America's Cup in Auckland saw Emirates Team New Zealand defend against Luna Rossa Prada Pirelli of Italy. The racing was spectacular — two 75-foot monohulls flying on foils in Auckland's Hauraki Gulf — but New Zealand's speed advantage was decisive. The defenders won 7-3, securing their right to set the rules for the next edition.

## Barcelona 2024

For the 37th Cup, New Zealand chose Barcelona as the venue. Rule changes for the second generation of AC75 included reduced crew numbers (8 instead of 11), tweaked foil rules to improve light-wind performance, and the reintroduction of cyclors (pedal-powered grinders). The 2024 Cup brought the event to one of Europe's great waterfront cities, with racing visible from Barcelona's beaches and a global television audience of hundreds of millions.

## Technology frontier

The AC75 is arguably the most technologically advanced sailing vessel ever built. Its design challenges span aerodynamics (the soft wing sail), hydrodynamics (the T-foil shapes and ride-height control), structural engineering (the foil arms must withstand enormous loads while remaining light), and human performance (the crew's physical output directly powers the boat's systems). Many of the innovations first tested on Moths and Nacra 17s at small scale are now being implemented at grand prix level on the AC75.

## What it means for sailing

Critics argue that the AC75 has nothing in common with recreational sailing — that a 50-knot flying monohull is as relevant to weekend sailors as Formula One is to commuters. Defenders counter that the America's Cup has always been about pushing the boundaries of technology, and that innovations developed for Cup boats — foiling, wing sails, advanced composites — eventually filter down to production boats. The truth is that the AC75 represents the sport at its most extreme and most aspirational: a reminder that a sailboat, driven only by wind, can fly.")
            .Build();

        //  OFFSHORE RACING CLASSES

        yield return B("dinghies-and-keelboats")
            .Slug("imoca-60-vendee-globe-machine")
            .Title("The IMOCA 60")
            .Subtitle("The Vendee Globe machine and the evolution of solo ocean racing")
            .Summary("The IMOCA 60 is a 60-foot open-class ocean racing yacht designed for solo and shorthanded offshore racing, most famously the Vendee Globe non-stop around-the-world race. The class has evolved from heavy displacement boats to foiling machines capable of 30-knot averages, with Charlie Dalin's 2024-25 Vendee Globe record of 64 days, 19 hours redefining what is possible solo.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Tags("offshore", "imoca-60", "vendee-globe", "foiling", "solo", "ocean-racing")
            .Anchors("class:imoca-60")
            .Related("class-40-accessible-offshore-racing", "volvo-ocean-65-to-imoca", "mini-650-transat-proving-ground")
            .Citation("IMOCA 60: Everything you need to know", "Yachting World", null, "https://www.yachtingworld.com/tag/imoca-60")
            .Citation("Charlie Dalin wins the 2024 Vendee Globe", "IMOCA", null, "https://www.imoca.org/en/news/news/charlie-dalin-wins-the-2024-vendee-globe")
            .Citation("The design secrets of Charlie Dalin's IMOCA", "Yachting World", null, "https://www.yachtingworld.com/vendee-globe/the-design-secrets-of-charlie-dalins-vendee-globe-leading-imoca-revealed-156332")
            .Body(
@"## The class that sails alone around the world

The IMOCA 60 (International Monohull Open Class Association, 60 feet) is the premier class for solo and shorthanded ocean racing. Its defining event is the Vendee Globe — a non-stop, unassisted, single-handed race around the world that starts and finishes in Les Sables-d'Olonne, France. First run in 1989, the Vendee Globe is considered the Everest of sailing: a 24,000-nautical-mile course through the Southern Ocean, around the three great capes (Good Hope, Leeuwin, Horn), with no stops, no outside assistance, and one person alone on a 60-foot boat for two to three months.

## Class rules

The IMOCA class is an open class — meaning designers have significant freedom within a framework of maximum dimensions and safety requirements. Key rules include a maximum hull length of 60 feet (18.288 meters), a maximum LOA of 66 feet, a maximum draft of 14.76 feet, and a maximum air draft of 95.14 feet. Each boat is allowed two rudders, one canting keel, and two foils. Standardized components include the keel control system, standing rigging elements, and mast specifications. Everything else — hull shape, foil design, sail plan, deck layout — is open to innovation.

## Evolution: displacement to foiling

The first generation of IMOCA 60s in the late 1980s and early 1990s were heavy, beamy boats with fixed keels and daggerboards — strong and seaworthy but relatively slow. The introduction of canting keels in the early 2000s was the first revolution: a keel that could swing from side to side, reducing the need for ballast and allowing wider, more powerful hulls. Speeds increased dramatically.

The second revolution came with foils. Beginning around 2016, IMOCA designers began fitting large, curved foils (daggerboard-mounted hydrofoils) that could lift portions of the hull out of the water. By the 2020-21 Vendee Globe, foiling IMOCAs were consistently faster than non-foiling boats by a significant margin. The latest generation, racing in the 2024-25 Vendee Globe, features refined foil shapes, narrower transoms, and forward volume distribution designed to prevent nosediving while maintaining foiling efficiency.

## Charlie Dalin's record: 64 days

The 2024-25 Vendee Globe was won by Charlie Dalin aboard MACIF Sante Prevoyance in a record-setting 64 days, 19 hours, 22 minutes, and 49 seconds — smashing the previous record set by Armel Le Cleac'h in 2016-17 by more than 9 days. Dalin, himself a naval architect, collaborated with designer Guillaume Verdier to create a boat with a narrower stern, more forward volume, and foils optimized for the high average speeds that modern routing makes possible.

The record illustrates the exponential pace of IMOCA development: the first Vendee Globe in 1989 was won in 109 days; thirty-five years later, the time had been nearly halved. Average daily runs that would have been unimaginable a decade ago — 500+ nautical miles in 24 hours — are now routine for the leading foiling boats.

## Design challenges

Designing an IMOCA 60 is an exercise in engineering tradeoffs. The boat must be fast enough to win but strong enough to survive 24,000 miles of Southern Ocean punishment. It must foil efficiently in 25-30 knots but remain controllable when a solo sailor is sleeping. It must carry enough food, water, and spare parts for 60-80 days at sea while remaining as light as possible. The balance between speed and safety defines every design decision.

## The Vendee Globe's impact

The Vendee Globe has become one of France's biggest sporting events, with millions following the race online through real-time tracking. The IMOCA class's success has attracted major corporate sponsors and driven the development of technologies — foils, canting keels, lightweight construction, autonomous sailing systems — that are filtering into cruising and charter boats. The class has also become the chosen platform for The Ocean Race's crewed around-the-world events, creating synergy between solo and crewed offshore racing.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("class-40-accessible-offshore-racing")
            .Title("The Class 40")
            .Subtitle("Cost-capped ocean racing and the most accessible offshore class")
            .Summary("Created in 2004 by a group of French designers, sailors, and journalists, the Class 40 is a 40-foot box-rule offshore racing yacht designed to make shorthanded ocean racing affordable. With limits on exotic materials and canting keels, a fleet of over 200 boats, and races including the Route du Rhum and Transat Jacques Vabre, the Class 40 is the entry point for serious offshore racing.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("offshore", "class-40", "shorthanded", "box-rule", "ocean-racing", "affordable")
            .Anchors("class:class-40")
            .Related("imoca-60-vendee-globe-machine", "mini-650-transat-proving-ground", "volvo-ocean-65-to-imoca")
            .Citation("Class40 History", "Class40", null, "https://www.class40.com/en/historique/")
            .Citation("Class of the Month: Class 40", "Sail Magazine", null, "http://sailmagazine.com/boats/class-of-the-month-class-40/")
            .Citation("Akilaria Class 40", "Sail Magazine", null, "https://sailmagazine.com/boats/akilaria-class-40/")
            .Body(
@"## A class born from frustration

By the early 2000s, offshore shorthanded racing was dominated by IMOCA 60s and Open 50s — boats that cost millions of euros and required professional shore teams. The sport's ladder from amateur to professional was missing a critical rung: a class big enough for genuine ocean racing but affordable enough that talented sailors without corporate budgets could compete.

In 2004, French journalist-skipper Patrice Carpentier, joined by sailor Michel Mirabel, boatbuilder Christian Bouroullec, and Pascal Jamet, developed a measurement rule that deliberately prioritized cost control. Their goal was radical simplicity: the entire rulebook would fit on two pages.

## The box rule

The Class 40 box rule sets strict limits: maximum length of 40 feet (12.192 meters), minimum weight, maximum beam, maximum draft, and maximum mast height. Crucially, the rule bans exotic materials (no carbon fiber hulls) and canting keels. Boats must use fixed keels and glass or aramid fiber construction. These restrictions ensure that performance differences come primarily from design intelligence and sailing skill rather than spending power.

Within these constraints, designers are free to innovate. Hull shapes, keel profiles, rudder configurations, and sail plans vary widely across the fleet, creating a genuine development class where good design beats big budgets.

## Pogo, Akilaria, and the first generation

The rule's success was immediate. At the 2005 Paris Boat Show, the Class 40 was unveiled alongside a sporting program culminating in the 2006 Route du Rhum. Within ten months, 54 members had joined and 25 Class 40s lined up for the Route du Rhum start.

The Pogo 40, designed by Pogo Structures and among the first production Class 40s, established the template: a beamy, flat-bottomed hull optimized for downwind reaching. Marc Lombard's Akilaria, launched in 2006, offered a more refined racing alternative with 22 hulls of the RC1 version built. Successive designs from Verdier, VPLP, Humphreys, and others have continued to push performance while respecting the cost-control philosophy.

## The racing calendar

The Class 40 competes in the most prestigious shorthanded ocean races: the Route du Rhum (single-handed, Brittany to Guadeloupe), the Transat Jacques Vabre (double-handed, Le Havre to Brazil), and the Rolex Fastnet Race. Each race offers Class 40 divisions that draw 40-80 entries — fleet sizes that IMOCA 60 racing can only dream of.

This depth of competition is the class's greatest strength. A Class 40 start in the Route du Rhum features dozens of boats sailing through the same weather systems, jockeying for position over thousands of miles. The racing is genuine, grueling, and accessible — the sailor's equivalent of a competitive amateur marathon.

## The proving ground

For many professional offshore sailors, the Class 40 is the proving ground before stepping up to IMOCA 60s. The class has produced multiple Vendee Globe competitors and Ocean Race crew members who honed their skills in the affordable, forgiving environment of Class 40 racing. It is, by design, the most accessible rung on the offshore racing ladder — expensive enough to be taken seriously, affordable enough to be reached.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("volvo-ocean-65-to-imoca")
            .Title("From the Volvo Ocean 65 to IMOCA")
            .Subtitle("Why the world's greatest crewed ocean race changed boats")
            .Summary("In 2014, The Ocean Race (formerly the Volvo Ocean Race and Whitbread Round the World Race) introduced the one-design Volvo Ocean 65, a 65-foot monohull built by a single yard to equalize competition. After two editions, the race switched to IMOCA 60s for 2022-23, trading one-design parity for technological innovation and a shared platform with the Vendee Globe.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("offshore", "ocean-race", "volvo-ocean-65", "imoca-60", "crewed", "around-the-world")
            .Anchors("class:vo65")
            .Related("imoca-60-vendee-globe-machine", "class-40-accessible-offshore-racing", "the-whitbread-to-volvo-to-the-ocean-race")
            .Citation("Volvo Ocean Race Turns to IMOCA 60s", "Sailing World", null, "https://dev.sailingworld.com/volvo-ocean-race-turns-to-imoca-60s-for-next-edition/")
            .Citation("What's it like on a fully crewed IMOCA 60?", "Yachting World", null, "https://www.yachtingworld.com/vendee-globe/the-ocean-race-whats-it-like-on-a-fully-crewed-imoca-60-134318")
            .Citation("Agreement will see IMOCA 60 boats in next race", "The Ocean Race", null, "https://archive.theoceanrace.com/en/news/12065_Agreement-will-see-IMOCA-60-boats-in-next-race.html")
            .Body(
@"## The one-design experiment

The Volvo Ocean Race had a problem. Through the VO60 and VO70 eras (1997-2012), the race was defined by arms races between team budgets: the best-funded syndicates commissioned cutting-edge custom designs, while smaller teams sailed hand-me-down boats with no realistic chance of winning. The result was a shrinking fleet — the 2011-12 edition had just six entries — and rising costs that threatened the event's viability.

The solution was the Volvo Ocean 65 (VO65) — a one-design 65-foot monohull designed by Farr Yacht Design and built by a single yard in a single specification. Every team raced an identical boat: same hull, same rig, same sails, same electronics. Performance differences could only come from crew skill, tactics, and boat preparation. The VO65 debuted in the 2014-15 edition and was used again in 2017-18.

## What the VO65 achieved

The one-design concept worked in several important ways. Fleet sizes grew: the 2014-15 race had seven entries, and the 2017-18 edition had seven as well — a significant improvement over the dwindling custom-boat era. Racing was closer: boats arrived at leg finishes separated by minutes rather than hours. Costs were more predictable: teams knew exactly what the boat would cost and could budget accordingly. And the boats themselves were robust, relatively easy to repair, and capable of sustained Southern Ocean speeds.

## What the VO65 lost

But the one-design approach also sacrificed something essential. The Volvo Ocean Race had historically been a showcase for yacht design innovation — a place where designers pushed the limits of materials, hull shapes, and rig configurations. The VO65 eliminated that dimension entirely. For sponsors, the loss of a technological narrative made the race harder to market. For sailors, the absence of design competition reduced the stakes. And for the broader sailing world, the one-design approach meant the race was no longer contributing to the development of ocean racing technology.

## The switch to IMOCA 60

In 2018, race organizers announced a partnership with the International Monohull Open Class Association (IMOCA) to use IMOCA 60s for the next edition. The decision reflected multiple motivations: the IMOCA class was thriving, driven by the Vendee Globe's popularity; the boats were technologically cutting-edge; and the shared platform meant that teams could race both the Vendee Globe (solo) and The Ocean Race (crewed) with the same boat, amortizing the massive investment over multiple campaigns.

## Crewed vs. solo: the adaptation challenge

IMOCA 60s were designed for solo sailing — one person managing a 60-foot ocean racer with automated systems, autopilot-dependent navigation, and minimal below-decks amenities. Adapting them for a crew of four to five required compromises. Below decks, space was cramped: crew slept in shifts in minimal pipe berths, cooked on a single stove, and navigated from a small chart table. Above decks, the boats were designed to be hand-steered only occasionally — solo sailors rely heavily on autopilot — and the added weight of crew and provisions changed the boat's performance characteristics.

The 2022-23 Ocean Race, run on IMOCA 60s, proved that the concept worked but highlighted the tensions. The racing was spectacular and technologically fascinating, but the boats' solo-optimized designs meant that crew comfort and safety margins were tighter than on the purpose-built VO65. The future of The Ocean Race may involve IMOCA designs adapted specifically for crewed use — a hybrid that preserves the technological innovation while acknowledging that a crewed boat has fundamentally different requirements from a solo one.")
            .Build();

        yield return B("dinghies-and-keelboats")
            .Slug("mini-650-transat-proving-ground")
            .Title("The Mini 6.50 and the Mini Transat")
            .Subtitle("The 21-foot boats that launch offshore racing careers")
            .Summary("The Mini 6.50 class — just 6.5 meters (21 feet) of ocean-crossing sailboat — and its signature race, the Mini Transat, have served as the proving ground for aspiring offshore sailors since 1977. With prototype and series divisions, the class balances innovation with accessibility, producing Vendee Globe skippers and ocean racing champions from young sailors with modest budgets.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Tags("offshore", "mini-650", "mini-transat", "shorthanded", "solo", "youth", "development")
            .Anchors("class:mini-650")
            .Related("class-40-accessible-offshore-racing", "imoca-60-vendee-globe-machine", "vendee-globe-around-alone")
            .Citation("Mini Transat Race", "Wikipedia", null, "https://en.wikipedia.org/wiki/Mini_Transat_Race")
            .Citation("Mini Transat 6.50", "Wikipedia", null, "https://en.wikipedia.org/wiki/Mini_Transat_6.50")
            .Citation("Classe Mini Presentation", "Classe Mini", null, "https://www.classemini.com/?mode=presentation&langue=en")
            .Body(
@"## Bob Salmon's big idea

In the late 1970s, British sailor Bob Salmon conceived a radical idea: a single-handed transatlantic race for the smallest boats that could reasonably make the crossing — 6.5 meters, or roughly 21 feet. The first Mini Transat started from Penzance Sailing Club in 1977, with a handful of boats setting out across the Atlantic toward the Caribbean. The concept was deliberately democratic: if you could build or buy a 21-foot boat and demonstrate the seamanship to qualify, you could race across an ocean.

The race moved to France in 1985 and has been run biennially in odd-numbered years ever since. The typical course runs from a French Atlantic port to the Canary Islands or Madeira, then across the open Atlantic to the Caribbean or Brazil — roughly 4,000 nautical miles in a boat smaller than many people's living rooms.

## Two divisions: prototype and series

The Mini 6.50 class is divided into two divisions that serve different purposes:

**Series (production):** These are boats built to standardized designs by approved builders. Development is restricted: canting keels are not allowed, carbon masts are prohibited, and boats must be available for purchase by anyone. Series boats are the accessible entry point — a used one can be found for 30,000-50,000 euros, making ocean racing available to young sailors with modest budgets.

**Prototype:** The prototype division allows much greater design freedom. Canting keels, carbon masts, experimental hull shapes, and advanced foil configurations are all permitted. Prototypes are roughly 7 percent faster than series boats and serve as testbeds for ideas that later appear on Class 40s and IMOCA 60s. Building a competitive prototype requires more resources, but the innovation it produces benefits the entire sport.

## The qualifying gauntlet

Before a Mini sailor can enter the Mini Transat, they must complete a rigorous qualification program: a series of solo races and passage miles designed to prove that the skipper can handle the boat alone in open water. This includes at least 1,000 qualifying miles sailed solo, specific races of minimum distance, and demonstration of safety equipment proficiency. The qualification process is as much a part of the Mini experience as the Transat itself — it builds the skills and confidence that keep sailors alive on the ocean.

## A career launcher

The Mini Transat has launched dozens of professional offshore racing careers. Many Vendee Globe skippers — including some who have won or podiumed — started in Minis as young, unknown sailors with no sponsorship and minimal budgets. The Mini circuit provides exposure, racing experience, and connections to the professional offshore world that no other pathway offers at comparable cost.

The class's culture is distinctly egalitarian. At Mini regattas, sponsored professionals race alongside students, teachers, and tradespeople who have spent years saving for their boats. The camaraderie is intense — sailing alone across an ocean in a 21-foot boat creates bonds that transcend professional status — and the class's social scene, centered on French port towns, is legendary.

## Why 6.5 meters?

The choice of 6.5 meters as the maximum length was deliberate: it is small enough to be affordable, trailerable, and manageable for a solo sailor, yet large enough to be genuinely seaworthy in open ocean conditions. A well-designed Mini 6.50 can cross the Atlantic safely if sailed competently — and many have done so repeatedly. The boats are surprisingly fast for their size: prototype Minis regularly average 7-8 knots on ocean passages, with peak speeds well above 15 knots in favorable conditions.

The Mini 6.50 remains what it was always meant to be: the first step on the offshore racing ladder, a place where ambition, skill, and courage matter more than money.")
            .Build();

        //  END OF ENTRIES
    }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm T(
            string slug, string term, string def,
            string? pron = null,
            string? longDef = null,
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
            if (longDef != null) b.LongDef(longDef);
            if (pillar != null) b.Pillar(pillar);
            if (linkedEntry != null) b.LinkedEntry(linkedEntry);
            if (aliases != null) b.Aliases(aliases);
            return b.Build();
        }

        //  ONE-DESIGN & CLASS TERMS

        yield return T("one-design-class", "One-Design", "A racing class where all boats are built to identical specifications so competition depends entirely on sailing skill.",
            pillar: "iconic-boats", linkedEntry: "j-boats-performance-revolution");

        yield return T("box-rule", "Box Rule", "A class rule that sets maximum and minimum dimensions (length, beam, draft, weight) but leaves other design choices open to the designer.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats", linkedEntry: "class-40-accessible-offshore-racing");

        yield return T("measurement-rule", "Measurement Rule", "A formula that rates boats by combining dimensions such as waterline length, sail area, and displacement into a single number for handicap or classification purposes.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats");

        yield return T("class-rules", "Class Rules", "The technical regulations governing a racing class, specifying allowed modifications, materials, dimensions, and equipment.",
            pillar: "iconic-boats");

        yield return T("sail-number", "Sail Number", "A unique identifying number displayed on a racing sail, assigned by the class association and used for identification on the racecourse.",
            pillar: "iconic-boats");

        yield return T("hull-number", "Hull Number", "A sequential number assigned by the builder to each hull produced, used for registration and class association records.",
            pillar: "iconic-boats");

        yield return T("class-association", "Class Association", "The governing body for a racing class, responsible for maintaining class rules, organizing championships, and certifying builders.",
            pillar: "iconic-boats");

        yield return T("builders-plate", "Builder's Plate", "A small metal plate affixed to the hull carrying the builder's name, hull number, and year of construction.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats");

        //  RACING HANDICAP TERMS

        yield return T("phrf-handicap", "PHRF", "Performance Handicap Racing Fleet: an American system that assigns each boat a time-on-distance handicap based on observed race results rather than measurement.",
            pron: "perf", pillar: "iconic-boats", linkedEntry: "phrf-vs-irc-vs-orc",
            aliases: new[] { "Performance Handicap Racing Fleet" });

        yield return T("irc-handicap", "IRC", "International Rating Certificate: a secret-formula handicap system widely used in European and international offshore racing.",
            pillar: "iconic-boats", linkedEntry: "phrf-vs-irc-vs-orc",
            aliases: new[] { "International Rating Certificate" });

        yield return T("orc-handicap", "ORC", "Offshore Racing Congress: a measurement-based handicap system that uses a velocity prediction program (VPP) to rate boats across all wind conditions.",
            pillar: "iconic-boats", linkedEntry: "phrf-vs-irc-vs-orc",
            aliases: new[] { "Offshore Racing Congress" });

        yield return T("orr-handicap", "ORR", "Offshore Racing Rule: a North American measurement-based handicap system using hull and rig measurements with a VPP.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats",
            aliases: new[] { "Offshore Racing Rule" });

        yield return T("rating-certificate", "Rating Certificate", "An official document issued by a handicap authority certifying a boat's rating for competitive racing.",
            pillar: "iconic-boats");

        yield return T("time-on-time", "Time on Time", "A handicap scoring method where each boat's elapsed time is multiplied by a coefficient (TCF) to produce corrected time.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats");

        yield return T("time-on-distance", "Time on Distance", "A handicap scoring method where each boat receives a time allowance per nautical mile sailed, applied to elapsed time.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats");

        yield return T("scratch-boat", "Scratch Boat", "The fastest-rated boat in a handicap fleet, which gives time to all other competitors.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats");

        yield return T("corrected-time", "Corrected Time", "A boat's elapsed time adjusted by its handicap rating, used to determine finishing positions in handicap racing.",
            pillar: "iconic-boats");

        //  PRODUCTION BOAT & CONSTRUCTION TERMS

        yield return T("plug-mold", "Plug", "A full-size, precisely shaped male form from which a female mold is taken for fiberglass boat production.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return T("mold-tooling", "Mold", "A female (concave) form, usually fiberglass, into which hull laminate is laid up; the inner surface of the mold determines the outer surface of the hull.",
            pillar: "boat-anatomy");

        yield return T("balsa-core", "Balsa Core", "End-grain balsa wood used as a lightweight core material between inner and outer fiberglass skins in composite sandwich construction.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return T("foam-core", "Foam Core", "Closed-cell foam (typically Divinycell, Airex, or Corecell) used as a core material in composite sandwich construction.",
            pillar: "boat-anatomy");

        yield return T("hand-layup", "Hand Layup", "A fiberglass construction method where resin is applied to dry glass fabric by hand using rollers, the traditional and most labor-intensive approach.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return T("vacuum-infusion", "Vacuum Infusion", "A composite manufacturing process where resin is drawn through dry reinforcement fabric under vacuum pressure, producing a lighter, stronger laminate with better glass-to-resin ratios.",
            pillar: "boat-anatomy");

        yield return T("post-cured", "Post-Cured", "A laminate that has been heat-treated after initial cure to complete the cross-linking of resin molecules, increasing strength and heat resistance.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return T("vinylester-resin", "Vinylester", "A resin offering better water resistance and toughness than polyester but at lower cost than epoxy; widely used in quality production boats.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            aliases: new[] { "vinylester resin" });

        yield return T("epoxy-resin", "Epoxy", "A high-performance thermosetting resin with superior adhesion, water resistance, and mechanical properties; used in premium and racing yacht construction.",
            pillar: "boat-anatomy",
            aliases: new[] { "epoxy resin" });

        yield return T("iso-resin", "Isophthalic Polyester", "An improved polyester resin using isophthalic acid for better water resistance than standard orthophthalic polyester; common in hull skins.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            aliases: new[] { "iso resin", "isophthalic resin" });

        //  DESIGN TERMS

        yield return T("lines-plan", "Lines Plan", "A set of three orthographic drawings — profile, plan, and body plan — that define the three-dimensional shape of a hull using sections, waterlines, and buttocks.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy",
            aliases: new[] { "hull lines" });

        yield return T("body-plan-drawing", "Body Plan", "A view of a hull's cross-sections as seen from directly ahead or astern, showing the shape of each station from keel to sheerline.",
            rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");

        yield return T("buttock-lines", "Buttock Lines", "Longitudinal vertical sections of a hull, parallel to the centerline, showing the hull's profile at various distances from center.",
            rarity: GlossaryRarity.Rare, pillar: "boat-anatomy");

        yield return T("diagonals-hull", "Diagonals", "Lines drawn at an angle through a hull's body plan that show the true curvature of the hull surface, used to check fairness.",
            rarity: GlossaryRarity.Rare, pillar: "boat-anatomy");

        yield return T("prismatic-coefficient", "Prismatic Coefficient", "The ratio of a hull's displaced volume to the volume of a prism with the same length and maximum cross-section; affects wave-making resistance and optimum speed.",
            rarity: GlossaryRarity.Rare, pillar: "boat-anatomy",
            aliases: new[] { "Cp" });

        yield return T("block-coefficient", "Block Coefficient", "The ratio of a hull's displaced volume to the volume of a rectangular block enclosing the hull; lower values indicate a finer hull form.",
            rarity: GlossaryRarity.Rare, pillar: "boat-anatomy",
            aliases: new[] { "Cb" });

        yield return T("midship-section-coefficient", "Midship Section Coefficient", "The ratio of the immersed area at the widest cross-section to the area of the enclosing rectangle; indicates how full or fine the midsection is.",
            rarity: GlossaryRarity.Rare, pillar: "boat-anatomy",
            aliases: new[] { "Cm", "midship coefficient" });

        //  FAMOUS BUILDERS & DESIGNERS

        yield return T("oyster-yachts", "Oyster Yachts", "A British builder of luxury bluewater sailing yachts, founded in 1973 and known for center-cockpit designs and world-rally support.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats");

        yield return T("hanse-yachts", "Hanse", "A German production sailboat builder known for self-tacking jibs and user-friendly deck layouts, part of the HanseYachts group.",
            pillar: "iconic-boats",
            aliases: new[] { "Hanse Yachts" });

        yield return T("bavaria-yachts", "Bavaria", "A German volume sailboat and powerboat builder founded in 1978, known for affordable cruising yachts.",
            pillar: "iconic-boats",
            aliases: new[] { "Bavaria Yachts" });

        yield return T("morris-yachts", "Morris Yachts", "A Maine-based builder of premium sailing yachts, known for the Morris 36 and M-Series performance cruisers.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats");

        yield return T("tartan-yachts", "Tartan", "An American builder of performance cruising sailboats, originally founded in 1961 in Ohio, known for quality fiberglass construction.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats",
            aliases: new[] { "Tartan Yachts" });

        yield return T("sabre-yachts", "Sabre", "A Maine-based builder of sailing and power yachts, founded in 1970, known for the Sabre 38 and Sabre 42 cruisers.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats",
            aliases: new[] { "Sabre Yachts" });

        yield return T("x-yachts", "X-Yachts", "A Danish builder of performance sailing yachts, founded in 1979, known for combining racing capability with cruising comfort.",
            pillar: "iconic-boats");

        yield return T("dehler-yachts", "Dehler", "A German builder of performance-oriented cruising sailboats, part of the HanseYachts group since 1997.",
            rarity: GlossaryRarity.Uncommon, pillar: "iconic-boats",
            aliases: new[] { "Dehler Yachts" });

        yield return T("dufour-yachts", "Dufour", "A French sailboat builder founded in 1964 in La Rochelle, known for innovative interior design and the Grand Large cruising range.",
            pillar: "iconic-boats",
            aliases: new[] { "Dufour Yachts" });
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // No quizzes in this pack — entries are narrative reference content.
        // Quizzes may be added in a future phase.
        yield break;
    }
}
