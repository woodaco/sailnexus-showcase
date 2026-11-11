using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Phase 2 atlas corpus — deep dives into boat anatomy beyond what CorePack
/// covers, the complete boat-systems pillar (engines, electrical, plumbing,
/// autopilot, rigging, anti-fouling), and a rule-by-rule COLREGS reference.
/// Also contributes ~80 glossary terms and three mastery quizzes.
///
/// Quality bar: Nigel Calder for systems, the IMO COLREGS publication for
/// rules, and Sparkman and Stephens / Robert Perry design essays for anatomy.
/// Every COLREGS citation references the actual IMO rule number. Systems
/// entries name real brands and models. Anatomy entries cite real designers.
/// </summary>
public class AnatomySystemsColregsContentPack : IAtlasContentPack
{
    public string PackId => "50-anatomy-systems-colregs";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string pillar, string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, pillar, topic);

        // BOAT ANATOMY — 10 entries

        yield return E("boat-anatomy", "rigs-and-sails")
            .Slug("cutter-rig-explained")
            .Title("The Cutter Rig")
            .Subtitle("Two headsails, one mast, and the offshore sailor's favorite layout")
            .Summary("A cutter carries two headsails forward of the mast — a yankee (or genoa) on the forestay and a staysail on an inner stay. The divided foretriangle makes sail changes easier in heavy weather, improves balance, and gives the short-handed cruiser more reefing options than a sloop.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("rig", "cutter", "offshore", "headsails")
            .Anchors("rig:cutter")
            .Related("sloop-rig-explained", "ketch-and-yawl-divided-rigs", "sail-types-inventory")
            .Citation("Skene's Elements of Yacht Design", "Francis Kinney", 1981)
            .Citation("The Voyager's Handbook", "Beth Leonard", 2006)
            .Body(
@"## What makes a cutter a cutter

A cutter has **one mast** — like a sloop — but carries **two headsails** set on separate stays:

1. **The forestay** runs from the masthead (or near it) to the stemhead. It carries the larger outer headsail — historically a yankee jib, today often a high-cut genoa or working jib on a roller furler.
2. **The inner stay** (also called the staysail stay or solent stay) runs from the mast, typically at about 60-70% of the mast height, to a point on the foredeck roughly a third of the way aft from the bow. It carries the **staysail** — a smaller, lower-cut headsail that stays set in heavy weather long after the outer jib has been furled or dropped.

The mast on a true cutter is stepped further aft than on a sloop — roughly 40-45% of the waterline length from the bow — to make room for the two-sail foretriangle.

## Why cruisers love the cutter

### Easier heavy-weather sail changes

When the wind builds, you roll up or drop the outer jib and sail on the staysail alone. The staysail is small enough to manage without heroics, high enough off the water to clear waves, and low enough on the rig to keep the center of effort down. No wrestling a big genoa on a pitching foredeck.

### Better balance at reduced sail

A sloop with a deeply reefed main and a furled genoa often develops weather helm — the boat wants to round up. A cutter under staysail and full main (or staysail and reefed main) stays balanced, because the staysail's center of effort is further aft in the foretriangle.

### The slot effect

When both headsails are flying, the slot between the staysail and the yankee accelerates airflow across the staysail's leeward side, boosting lift. The two sails together can outperform a single genoa of equivalent area in moderate conditions.

### Redundancy

Two stays, two sails, two sheets, two halyards. If the forestay fails, you still have the inner stay holding the mast up. Offshore, redundancy is safety.

## Tacking through the slot

The downside: tacking a cutter means getting both headsails through the gap between the inner stay and the mast. The staysail is self-tacking on many cutters (sheeted to a club or a track on the cabintop), but the outer jib must be carefully sheeted between the shrouds and the inner stay. In tight tacking duels, a sloop is faster through the wind.

## Famous cutters

The Bristol Channel Cutter, Pacific Seacraft 34 and 37, Cabo Rico 38, and many Hinckleys are classic cruising cutters. The Hallberg-Rassy 40 and 46 use a solent stay arrangement that gives cutter-like versatility with removable inner stay.

## Sloop-cutter hybrids

Many modern cruisers are sold as sloops but fitted with a removable inner forestay — giving them a 'slutter' configuration. When the inner stay is set and a staysail hanked on, the boat functions as a cutter; when the stay is released and lashed to the mast, it's a clean sloop foretriangle. This is arguably the most versatile arrangement for boats that see both coastal weekends and offshore passages.")
            .Build();

        yield return E("boat-anatomy", "rigs-and-sails")
            .Slug("ketch-and-yawl-divided-rigs")
            .Title("Ketch and Yawl — The Divided Rigs")
            .Subtitle("Two masts, smaller sails, and the short-handed sailor's advantage")
            .Summary("Ketches and yawls carry a second, smaller mast — the mizzen — aft of the mainmast. A ketch steps the mizzen forward of the rudder post; a yawl steps it aft. Both rigs divide the sail plan into smaller, more manageable pieces, making them favorites for traditional offshore cruising.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("rig", "ketch", "yawl", "mizzen", "offshore")
            .Anchors("rig:ketch", "rig:yawl")
            .Related("sloop-rig-explained", "cutter-rig-explained", "bermudan-vs-gaff-rigs")
            .Citation("Desirable and Undesirable Characteristics of Offshore Yachts", "John Rousmaniere", 1987)
            .Citation("Skene's Elements of Yacht Design", "Francis Kinney", 1981)
            .Body(
@"## The difference: where the mizzen stands

Both ketches and yawls have two masts — a taller **mainmast** forward and a shorter **mizzenmast** aft. The distinction is anatomical:

- **Ketch**: the mizzen is stepped **forward of the rudder post**. The mizzen is a working sail — large enough to make a real contribution to drive. Typically 15-25% of the total sail area.
- **Yawl**: the mizzen is stepped **aft of the rudder post**. The mizzen is small — more of a balancing sail than a driving one. Typically 5-10% of total sail area.

In practice, if the mizzen is big enough to matter when you're beating upwind, it's a ketch. If it's a small steadying sail you mostly set at anchor or on a reach, it's a yawl.

## Why divide the rig?

### Smaller individual sails

A 45-foot ketch carries the same total sail area as a 45-foot sloop, but divided among main, mizzen, and headsail. No single sail is enormous. Before roller furling and powered winches, this was the primary argument for the ketch — two people could handle all the canvas without brute force.

### More reefing combinations

A ketch can sail under many different combinations: full main + mizzen + jib, reefed main + mizzen, mizzen + jib alone (the 'jib and jigger'), main alone, or just the mizzen as a riding sail at anchor. This flexibility is the ketch's real strength.

### Balance under shortened sail

The mizzen acts as a balancing force. Drop or reef the main, and the mizzen keeps the boat tracking without excessive weather helm. A sloop under deeply reefed main often becomes unbalanced; a ketch simply shifts its sail-plan center of effort aft.

### The mizzen staysail

In reaching conditions, a ketch can set a **mizzen staysail** — a large, light sail flown between the mainmast and the mizzenmast. It adds a huge amount of sail area at a low center of effort and is easy to set and strike. In a trade-wind passage on a broad reach, the mizzen staysail is glorious.

## The ketch's disadvantages

- **Upwind performance** suffers. The mizzen is blanketed by the main when close-hauled, contributing more drag than drive. A sloop of the same waterline length will point higher and foot faster.
- **Complexity and cost.** A second mast means a second set of standing rigging, a second set of running rigging, more blocks, more winches, more to inspect and maintain.
- **The mainmast is shorter** than it would be on a sloop of the same boat, which reduces the aspect ratio of the main and costs upwind efficiency.

## Famous ketches and yawls

The Amel Super Maramu and Amel 54 are among the most successful bluewater ketches ever built. The Hans Christian 43 and Formosa 51 represent the heavy-displacement traditional ketch. Among yawls, the Sparkman and Stephens-designed Finisterre — an S&S yawl that won three consecutive Bermuda Races (1956, 1958, 1960) — is the most celebrated.

## When to consider a ketch

If you plan to sail offshore short-handed, if you value flexibility under shortened sail over pointing ability, and if you accept the maintenance overhead of a second mast, a ketch is a deeply rewarding rig. If you need to go upwind efficiently or you want simplicity, a sloop or cutter is the better choice.")
            .Build();

        yield return E("boat-anatomy", "rigs-and-sails")
            .Slug("bermudan-vs-gaff-rigs")
            .Title("Bermudan vs Gaff Rigs")
            .Subtitle("The modern triangle against the traditional four-sided sail")
            .Summary("The Bermudan (or Marconi) rig uses a tall, triangular mainsail on a single mast with a fixed boom. The gaff rig uses a shorter mast with a four-sided mainsail whose upper edge (head) is supported by a spar called the gaff. Bermudan dominates modern sailing for upwind performance; gaff persists for its beauty, lower center of effort, and shorter mast.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("rig", "bermudan", "gaff", "marconi", "traditional")
            .Anchors("rig:bermudan", "rig:gaff")
            .Related("sloop-rig-explained", "ketch-and-yawl-divided-rigs")
            .Citation("The Gaff Rig Handbook", "John Leather", 2001)
            .Citation("Skene's Elements of Yacht Design", "Francis Kinney", 1981)
            .Body(
@"## Two shapes, two centuries

### The gaff rig

The gaff rig dominated sailing from the 18th century through the early 20th century. Its mainsail is a **quadrilateral** — four sides, four corners — whose upper edge (the **head**) is held aloft by a spar called the **gaff**. The gaff is hoisted on a **peak halyard** (lifting the outer end) and a **throat halyard** (lifting the inner end, at the mast). Setting the gaff correctly — so the peak and throat are balanced — is part of the art.

A gaff mainsail typically has more area than a Bermudan main of the same mast height, because the gaff extends the sail outboard above the boom. Many gaff rigs also set a **topsail** — a small triangular sail above the gaff — for light airs.

### The Bermudan (Marconi) rig

The Bermudan rig replaced the gaff in racing from the 1920s and in cruising from the 1950s. The mainsail is a **tall triangle** with its luff (leading edge) attached to a tall mast, its foot to the boom, and its leech (trailing edge) free. The mast must be tall enough to hold the entire sail area as a single triangle, so Bermudan masts are much taller than gaff masts for the same boat length.

The name 'Bermudan' comes from the Bermuda sloop rigs of the 17th and 18th centuries. 'Marconi' is a nickname from the 1920s — the tall mast with its many shrouds and spreaders resembled a Marconi radio antenna.

## Performance differences

### Upwind

The Bermudan rig is a better airfoil. Its high aspect ratio (tall and narrow) generates more lift for less induced drag, exactly like a high-aspect airplane wing. A Bermudan-rigged boat will point 5-10 degrees closer to the wind than a gaff-rigged boat of similar hull.

### Downwind

Gaff rigs have the advantage. The gaff sail, being wider at the top, presents more projected area to the wind on a run. Gaff boats often carry a topsail and sometimes a flying jib and a jib topsail — a cloud of canvas that pulls hard off the wind.

### Center of effort

A gaff rig's center of effort is **lower** than a Bermudan rig of the same area, because the sail area is spread wider rather than higher. This means less heeling moment and a gentler motion. For a heavy-displacement cruiser, this is a real comfort advantage.

## Practical considerations

- **Mast height**: a gaff mast is 20-30% shorter than a Bermudan mast for equivalent sail area. Shorter mast = easier to step, lower bridge clearance required, cheaper standing rigging.
- **Complexity**: the gaff rig has more moving parts — two halyards for the mainsail, the gaff jaws, possibly a topsail yard. More to break, more to maintain, more to learn.
- **Sail cost**: gaff sails are specialist items, often more expensive than Bermudan sails in the modern market.

## Who sails gaff today

Traditional boat enthusiasts, wooden boat owners, the classic yacht racing circuit, and a handful of dedicated bluewater cruisers who prize the low rig, the beauty, and the seamanlike heritage. Boats like the Bristol Channel Cutter, Cornish Crabber, and many custom wooden yachts carry gaff rigs proudly.")
            .Build();

        yield return E("boat-anatomy", "rigs-and-sails")
            .Slug("sail-types-inventory")
            .Title("Sail Types — The Complete Inventory")
            .Subtitle("Every sail a cruiser or racer might carry, from storm jib to Code 0")
            .Summary("A well-found sailboat might carry a dozen different sails. From the heavy-weather storm jib and trysail through the working jib and mainsail to the light-air gennaker, Code 0, and asymmetric spinnaker, each sail is designed for a specific wind range and angle.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Visual(CodexVisualKind.Diagram)
            .Tags("sails", "inventory", "spinnaker", "genoa", "storm")
            .Anchors("rig:sloop", "rig:cutter", "rig:ketch")
            .Related("sloop-rig-explained", "cutter-rig-explained")
            .Citation("The Art and Science of Sails", "Tom Whidden", 2016)
            .Citation("The Voyager's Handbook", "Beth Leonard", 2006)
            .Body(
@"## Working sails

These are the sails you fly most of the time — the ones that live on the boat and handle 90% of conditions.

### Mainsail

The primary sail, set behind the mast on the boom. Modern mains are fully battened (horizontal stiffeners run the full width) for shape control and easier furling. The main is the last sail you take down and the first you put up.

### Working jib

A headsail that fits inside the foretriangle — its clew does not overlap the mast. Typically 100% of the foretriangle area (called a 'J measurement' or 'LP' equal to 100%). Common on fractional-rig boats and performance cruisers.

### Genoa

A headsail **larger** than the foretriangle — it overlaps the mast and the shrouds. Genoas are classified by overlap percentage:

| Designation | Overlap (LP/J) | Typical use |
|---|---|---|
| #1 genoa | 150-155% | Light air, 5-12 knots |
| #2 genoa | 130-135% | Moderate air, 10-18 knots |
| #3 genoa | 100-110% | Fresh breeze, 15-22 knots |

Most cruising boats carry a single furling genoa (typically a #2 equivalent) and reef it as the wind builds.

## Heavy-weather sails

### Storm jib

A tiny, ultra-strong headsail — typically bright orange for visibility — designed for survival conditions (Force 8+). Set on the forestay or an inner stay. Required by many offshore race rules and recommended by the World Sailing Offshore Special Regulations.

### Trysail

A small, heavily built sail that replaces the mainsail in storm conditions. It is not attached to the boom — it sheets independently to the deck. The trysail is set on a dedicated track on the mast or on the mainsail track after the main is dropped and secured.

## Downwind and reaching sails

### Symmetric spinnaker

A large, billowing, three-cornered sail flown from the masthead on a **spinnaker pole**. The pole holds the windward clew out to present maximum area to the wind. Symmetric spinnakers are most effective on dead runs and broad reaches. They require active trimming and a crew of at least two.

### Asymmetric spinnaker

Similar in size to a symmetric spinnaker but tacked to the bow (or a bowsprit) rather than flown from a pole. Easier to handle short-handed. Best on broad reaches and beam reaches; less effective on dead runs where it tends to collapse.

### Gennaker

A hybrid between a genoa and a spinnaker — lighter and fuller than a genoa, smaller and flatter than a true spinnaker. Typically set on a furling unit at the bow. Effective from beam reach to broad reach in moderate wind.

### Code 0

A very large, flat, furling headsail designed for **close reaching** in light to moderate air. It fills the gap between the genoa (which runs out of power below 8 knots apparent) and the asymmetric spinnaker (which is too full for tight reaching angles). The Code 0 is set on its own furler, tacked at the bowsprit or stemhead.

### Drifter

An ultra-light genoa made of nylon or very light polyester, designed for ghosting conditions under 6 knots of true wind. It maximizes projected area when there is barely enough wind to fill anything.

## Staysails and specialty sails

### Staysail

A headsail set on the inner forestay of a cutter rig. Smaller and tougher than the outer jib, it becomes the primary headsail in heavy weather.

### Mizzen staysail

A large, light reaching sail set between the mainmast and mizzenmast on ketches and yawls. One of the most pleasant sails to fly — huge area, low effort, and it requires no pole.

### Yankee jib

A high-cut headsail with a clew well above the deck — common on cutters. The high cut keeps the foot clear of waves and allows the staysail beneath it to work cleanly.")
            .Build();

        yield return E("boat-anatomy", "hull-types")
            .Slug("hull-materials-fiberglass-vs-steel-vs-aluminum-vs-wood")
            .Title("Hull Materials — Fiberglass, Steel, Aluminum, and Wood")
            .Subtitle("What boats are made of, and what that means for maintenance, lifespan, and price")
            .Summary("Fiberglass dominates production boatbuilding for its low maintenance and moldability. Steel is chosen for expedition boats and custom one-offs for its toughness. Aluminum is lighter and corrosion-resistant but expensive. Wood is the original material, still built by traditionalists and cold-molded by custom yards. Each material has trade-offs that affect every year of ownership.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("hull", "fiberglass", "steel", "aluminum", "wood", "construction")
            .Anchors("hull:fiberglass", "hull:steel", "hull:aluminum", "hull:wood")
            .Related("monohull-vs-catamaran", "displacement-vs-planing-vs-semi-displacement")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("Surveying Fiberglass Sailboats", "Henry Mustin", 1994)
            .Body(
@"## Fiberglass (GRP / FRP)

**What it is**: Layers of woven fiberglass cloth saturated with polyester or vinylester resin, laid up in a female mold. Most production sailboats since the mid-1960s are fiberglass.

**Strengths**: Low maintenance (no painting, no rust, no rot), excellent moldability for complex shapes, proven 50+ year lifespan, vast repair knowledge base, and relatively low cost in production runs.

**Weaknesses**: Susceptible to **osmotic blistering** — water molecules migrate through the gelcoat and react with uncured resin to form acidic pockets. Blisters are ugly and expensive to repair but rarely structural. Impact resistance is moderate — a fiberglass hull can crack on a rock where steel would dent. Core materials (balsa, foam) in sandwich construction can absorb water if the skin is breached.

**Famous examples**: Virtually every Beneteau, Jeanneau, Catalina, Hunter, Hanse, Bavaria, Hallberg-Rassy, and Island Packet ever built.

## Steel

**What it is**: Welded mild steel plate, typically 5-8mm thick for hulls in the 35-50 foot range. Frames and stringers are welded directly to the hull plate.

**Strengths**: Enormously strong. A steel boat can take a grounding that would destroy a fiberglass hull. Steel is cheap, globally available, and weldable anywhere — critical for an expedition boat in a remote boatyard. Steel boats are often owner-built from plans because welding is a learnable skill.

**Weaknesses**: **Rust**. Steel requires meticulous surface prep, primer, and paint — and the paint must be maintained religiously. Any breach in the coating starts corrosion. Steel is heavy (a steel hull is typically 30-40% heavier than a fiberglass hull of the same size), which costs performance. Interior condensation is a chronic problem in cold climates.

**Famous examples**: The Van de Stadt Samoa, Roberts designs, Brent Swain designs, and many bluewater custom expedition yachts.

## Aluminum

**What it is**: Marine-grade aluminum alloy (5083 or 5086 series), welded. Used for hulls, decks, and superstructure.

**Strengths**: Roughly 40% lighter than steel for equivalent strength. Does not rust — aluminum forms a self-healing oxide layer. Excellent for high-latitude expedition boats where ice contact is likely. The Ovni line from Garcia Yachts and the Allures/Garcia Exploration series are among the most respected aluminum production boats.

**Weaknesses**: **Galvanic corrosion** is the nemesis. Aluminum in contact with dissimilar metals in saltwater corrodes aggressively. Every through-hull, every prop shaft, every stainless fitting must be carefully isolated. The boat must be lifted for haul-out only on slings (never a Travelift with steel pads touching the hull). Anti-fouling paint must be aluminum-compatible. Aluminum is expensive to buy and expensive to weld (requires TIG welding with inert gas shielding).

**Famous examples**: Garcia Exploration 45, Ovni 395, Allures 45, Boreal 47, many custom expedition yachts by Aluminium Marine and KM Yachtbuilders.

## Wood

**What it is**: Traditional planked construction (carvel or clinker), strip-planked, or **cold-molded** (thin veneers glued together over a mold with epoxy, creating a monocoque shell).

**Strengths**: Beautiful. Warm belowdecks. Excellent strength-to-weight ratio in cold-molded construction. Repairable with basic tools anywhere in the world. A well-maintained wooden boat can last indefinitely — there are wooden boats over 100 years old still sailing.

**Weaknesses**: Traditional planked boats require constant maintenance — recaulking, repainting, refastening. Wood rots when ventilation fails. Marine borers (teredo worms) can destroy an unprotected wooden hull in months in tropical waters. Cold-molded boats are less maintenance-intensive but are expensive to build — every hull is a one-off.

**Famous examples**: The Herreshoff designs, Concordia yawls (cold-molded rebuilds of the original Abeking and Rasmussen builds), Spirit Yachts (modern cold-molded performance), and countless traditional boats from Brooklin Boat Yard and Lyman-Morse.")
            .Build();

        yield return E("boat-anatomy", "keel-and-rudder")
            .Slug("rudder-types-spade-skeg-keel-hung")
            .Title("Rudder Types — Spade, Skeg-Hung, and Keel-Hung")
            .Subtitle("Three rudder designs, three different answers to the question of control vs protection")
            .Summary("The spade rudder is a freestanding blade mounted on a stock through the hull — responsive but vulnerable. The skeg-hung rudder is supported by a fixed skeg ahead of it — protected and strong but less agile. The keel-hung rudder is attached to the trailing edge of a full keel — the most protected and the least responsive. Each has failure modes that matter offshore.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("rudder", "spade", "skeg", "keel-hung", "steering")
            .Anchors("keel:fin", "keel:full")
            .Related("full-keel-vs-fin-keel", "bluewater-design-characteristics")
            .Citation("Seaworthiness: The Forgotten Factor", "C.A. Marchaj", 1986)
            .Citation("Desirable and Undesirable Characteristics of Offshore Yachts", "John Rousmaniere", 1987)
            .Body(
@"## Spade rudder

A **spade rudder** is a freestanding blade, typically deep and narrow, supported only by its rudder stock passing through a bearing in the hull. There is no skeg or keel protecting it. Nearly every modern production sailboat — Beneteau, Jeanneau, Hanse, Bavaria, J/Boats — uses a spade rudder.

**Advantages**: Maximum hydrodynamic efficiency. The entire blade generates lift. The rudder is **balanced** — a portion of the blade area is forward of the stock, reducing helm effort. A spade rudder gives crisp, responsive steering, tight turning circles, and excellent close-quarters handling.

**Vulnerabilities**: The stock is the single point of failure. A hard grounding, a collision with a submerged object, or a severe broach can bend or break the stock, and when the stock fails, you have no steering. Lobster pot lines and fishing nets can foul the exposed blade. In extreme following seas, the rudder can stall when the boat surfs — the water flow reverses and the rudder loses authority.

## Skeg-hung rudder

A **skeg-hung rudder** is mounted on a fixed skeg — a vertical fin that extends downward from the hull ahead of the rudder. The rudder hinges on pintles and gudgeons at the trailing edge of the skeg, similar to a door on its hinge post. Common on performance cruisers designed for offshore work — Hallberg-Rassy, Island Packet, Najad, Malo.

**Advantages**: The skeg protects the rudder from debris, lines, and grounding damage. The skeg itself provides directional stability (tracking). The rudder has two points of support — top bearing and the skeg — rather than one, spreading the load. Offshore sailors widely consider the skeg-hung rudder the best compromise between performance and safety.

**Vulnerabilities**: Less responsive than a spade — the skeg adds wetted surface and the rudder angle is limited by the skeg's trailing edge. The pintles and gudgeons must be regularly inspected; corrosion or wear at these hinges can allow the rudder to drop off. If the skeg itself is damaged, repair can be complex.

## Keel-hung rudder

A **keel-hung rudder** is attached directly to the trailing edge of a full keel. The keel protects the rudder completely — nothing can hit the rudder without first hitting the keel. Classic designs by Alden, Herreshoff, and Pacific Seacraft use this arrangement.

**Advantages**: Nearly indestructible in groundings. Superb directional stability — the boat tracks like a freight train. The rudder is protected from every direction. The entire structure is one continuous unit from keel to rudder, distributing loads across a large area.

**Vulnerabilities**: Poor maneuverability — the rudder is small relative to the boat, set far aft, and surrounded by the keel's turbulent wake. Prop walk has more effect. Backing is imprecise. In tight harbor situations, a keel-hung rudder demands patience and forward planning.

## Choosing for your sailing

- **Coastal daysailing and club racing**: spade rudder. Responsiveness matters more than protection.
- **Offshore cruising with occasional long passages**: skeg-hung. The best all-round compromise.
- **Traditional bluewater voyaging, high-latitude expedition**: full keel with keel-hung rudder. Maximum protection, maximum tracking stability, and the boat's going slowly anyway.")
            .Build();

        yield return E("boat-anatomy", "keel-and-rudder")
            .Slug("centerboard-daggerboard-swing-keel-lifting-keel")
            .Title("Shoal-Draft Options — Centerboards, Daggerboards, and Lifting Keels")
            .Subtitle("How to sail in thin water without giving up offshore capability")
            .Summary("Centerboards pivot up into a trunk, daggerboards slide straight up, swing keels hinge up into a hull cavity, and lifting keels retract hydraulically. Each reduces draft for gunkholing and thin-water cruising, with different trade-offs in complexity, performance, and cost.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("keel", "shoal-draft", "centerboard", "daggerboard", "lifting-keel")
            .Anchors("keel:centerboard", "keel:swing", "keel:lifting")
            .Related("full-keel-vs-fin-keel", "rudder-types-spade-skeg-keel-hung")
            .Citation("Understanding Boat Design", "Ted Brewer", 1994)
            .Citation("The Elements of Boat Strength", "Dave Gerr", 2000)
            .Body(
@"## Why shoal draft?

A standard fin-keel cruiser draws 5-7 feet — too deep for the Bahamas, the Chesapeake shallows, the Dutch canals, or the tidal estuaries of northern Europe. Shoal-draft arrangements let a boat reduce its draft by 50% or more, opening up cruising grounds that deep-keel boats cannot reach.

## Centerboard

A **centerboard** is a pivoting plate that swings down through a slot (the **trunk**) in the hull bottom. When deployed, it extends below the hull to provide lateral resistance for upwind sailing. When retracted, it swings up into the trunk, reducing draft dramatically.

Centerboards can be weighted (with lead) to add righting moment, or unweighted (just a plate for lateral resistance, with ballast in the hull or a shallow stub keel).

**Advantages**: Simple mechanism, well-proven over centuries. Reduces draft to the hull depth when retracted. A weighted centerboard adds stability when down.

**Disadvantages**: The trunk takes up interior space (it runs right through the cabin). Pivot pins wear. Sand and gravel can jam the board in the trunk. An unweighted centerboard does not help stability when retracted — the boat is tender in shallow water.

## Daggerboard

A **daggerboard** slides vertically — straight up and down — rather than pivoting. Common on performance boats, multihulls, and some modern cruisers. Typically lighter and more hydrodynamically efficient than a centerboard because it can be a true foil shape.

**Advantages**: No pivot mechanism to fail. The board can be precisely positioned at any depth. Foil shape gives better lift-to-drag ratio than a flat centerboard. Takes up less fore-and-aft space than a centerboard.

**Disadvantages**: If the boat runs aground with the daggerboard down, the vertical impact is transmitted directly to the hull structure — unlike a centerboard, which swings up and absorbs the shock. The trunk must be structurally very strong.

## Swing keel

A **swing keel** is a heavily ballasted keel that pivots upward into a hull cavity, typically on a single massive hinge pin. The ballast swings up with the keel, so the boat loses stability as the keel retracts. Swing keels are usually found on trailerable sailboats and coastal cruisers.

**Advantages**: A fully retracted swing keel gives very shallow draft — many swing-keel boats can dry out on a tidal flat. The ballast is in the keel, so when deployed, stability is good.

**Disadvantages**: The hinge mechanism is under enormous load and must be engineered conservatively. If the hinge fails, the keel can drop uncontrolled. Interior space is compromised by the keel trunk. Performance under sail is usually inferior to a fixed-keel boat.

## Lifting keel (hydraulic)

A **lifting keel** is a ballasted fin keel that retracts vertically into the hull, driven by a hydraulic ram or electric winch. This is the premium solution — used by Garcia/Ovni, Amel, Boreal, and other high-end expedition builders.

**Advantages**: Full keel performance when deployed, shallow draft when retracted. No pivot to wear (linear movement). The hydraulic system is powerful and precise. The boat can ground safely on its flat hull with the keel retracted.

**Disadvantages**: Expensive. Complex hydraulics require maintenance and can leak. The trunk is a potential structural weakness and must be heavily reinforced. The system adds significant weight. If the hydraulics fail, raising the keel requires a backup system (usually a manual pump).")
            .Build();

        yield return E("boat-anatomy", "hull-types")
            .Slug("displacement-vs-planing-vs-semi-displacement")
            .Title("Displacement, Semi-Displacement, and Planing Hulls")
            .Subtitle("Three hull-shape philosophies and the speed limits they impose")
            .Summary("A displacement hull pushes through the water and is limited by hull speed. A planing hull climbs on top of the water and breaks free of the hull-speed barrier. A semi-displacement hull sits between the two — capable of exceeding hull speed but not truly planing. Almost every cruising sailboat is a displacement hull; modern racing boats and foilers challenge the limit.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("hull", "displacement", "planing", "speed", "physics")
            .Anchors("hull:monohull", "hull:catamaran")
            .Related("monohull-vs-catamaran", "hull-materials-fiberglass-vs-steel-vs-aluminum-vs-wood")
            .Citation("Principles of Yacht Design", "Lars Larsson and Rolf Eliasson", 2014)
            .Citation("Skene's Elements of Yacht Design", "Francis Kinney", 1981)
            .Body(
@"## Hull speed and the displacement barrier

A boat moving through the water creates a bow wave and a stern wave. As speed increases, the wavelength of the bow wave grows. When the wavelength equals the waterline length, the boat is trapped between its own bow and stern waves — sitting in a trough it created. This is **hull speed**, and for a displacement hull it is approximately:

**Hull speed (knots) = 1.34 x square root of waterline length (feet)**

A 36-foot waterline boat has a hull speed of about 8 knots. Pushing past hull speed requires exponentially more power — the boat is literally trying to climb over its own bow wave.

## Displacement hulls

A **displacement hull** is round-bottomed, relatively heavy, and designed to push water aside rather than ride on top of it. The hull is always fully immersed. Virtually every traditional cruising sailboat — from the Westsail 32 to the Oyster 575 — is a displacement hull.

**Characteristics**: Comfortable motion, good carrying capacity (the heavier the load, the more waterline length, the higher the hull speed — within limits), fuel-efficient at moderate speeds, and forgiving in rough seas. But speed-limited: no amount of sail area or engine power will push a heavy displacement hull significantly past its hull speed.

## Planing hulls

A **planing hull** is flat-bottomed or V-bottomed, light, and designed to develop hydrodynamic lift at speed. Once the boat reaches planing speed, it climbs partly out of the water and rides on its bottom surface rather than displacing water. Wetted surface drops dramatically and speed increases sharply.

Planing is common in powerboats and racing dinghies but rare in cruising sailboats. High-performance racing multihulls (IMOCA 60, Ultim 32/23) achieve planing speeds regularly, and modern foiling boats (AC75, the SailGP F50) go further by lifting the entire hull out of the water on hydrofoils.

**Characteristics**: Very fast once on the plane. Light and responsive. But uncomfortable in waves (the flat bottom slams), poor load-carrying ability (extra weight kills planing performance), and unsuitable for heavy-displacement cruising.

## Semi-displacement hulls

A **semi-displacement hull** is a compromise — heavier and rounder than a planing hull, lighter and flatter aft than a pure displacement hull. It can exceed hull speed by 20-40% in the right conditions but never truly planes. Many modern performance cruisers — J/Boats, Dehler, X-Yachts — use semi-displacement hull forms.

**Characteristics**: Faster than pure displacement boats in moderate conditions. Capable of surfing down waves in following seas (a thrilling and sometimes alarming experience). More sensitive to weight distribution than a heavy displacement boat. A good compromise for the cruiser who values both speed and comfort.

## What this means for the marketplace

When evaluating a boat listing, the displacement-to-length ratio is a key indicator:

- **Over 300**: heavy displacement — think Westsail 32, Bristol Channel Cutter. Slow, comfortable, immensely strong.
- **200-300**: moderate displacement — Catalina 36, Island Packet 38. Good all-round cruisers.
- **100-200**: light displacement — J/40, Dehler 38. Performance-oriented, quick on a reach.
- **Under 100**: ultra-light — racing machines and foilers.")
            .Build();

        yield return E("boat-anatomy", "hull-types")
            .Slug("deck-layouts-and-cockpit-arrangements")
            .Title("Deck Layouts and Cockpit Arrangements")
            .Subtitle("Center cockpit vs aft cockpit, wheel vs tiller, and why the layout matters more than you think")
            .Summary("The cockpit is where you live when sailing — its layout determines comfort, safety, and the ease of handling the boat. Aft cockpits are traditional and give the best access to the stern. Center cockpits provide a separate aft cabin and better protection at sea. Tillers are simpler and give better feel; wheels allow more cockpit space and more leverage.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("deck", "cockpit", "layout", "wheel", "tiller")
            .Anchors("hull:monohull")
            .Related("bluewater-design-characteristics")
            .Citation("The Voyager's Handbook", "Beth Leonard", 2006)
            .Citation("The Proper Yacht", "Arthur Beiser", 1978)
            .Body(
@"## Aft cockpit

The **aft cockpit** is the traditional arrangement — the cockpit is at the stern, with the companionway leading forward and down into the main cabin. The helmsman stands or sits at the very back of the boat.

**Advantages**: The widest part of the cockpit is at the beam, so there is room for crew. The companionway opens directly into the main saloon — easy access, good ventilation. The aft end of the cockpit is open to the stern, making boarding from a dinghy or dock easy. The helmsman has a clear view forward. The engine is under the cockpit, accessible through a hatch.

**Disadvantages**: The cockpit is exposed. In heavy following seas, a pooping wave can fill the cockpit (proper drains are critical). The aft cabin, if there is one, is small — tucked under the cockpit seats. On boats under 40 feet, there may be no aft cabin at all.

## Center cockpit

The **center cockpit** places the cockpit amidships, roughly over the keel. The main saloon is forward, and a separate **aft cabin** (often the owner's stateroom) is aft under the cockpit.

**Advantages**: The aft cabin is the most comfortable sleeping space on a sailboat — large, private, with standing headroom and often its own head. The cockpit is higher above the water than an aft cockpit, making it drier in heavy seas. The boat is divided into two separate living zones, good for charter or couples cruising with guests.

**Disadvantages**: The helmsman sits higher, which raises the center of gravity and can make the motion at the helm less comfortable. The companionway drops down into the saloon through a deeper, steeper ladder. Access to the stern requires walking along the side decks. Sail handling is more awkward because the cockpit is further from the backstay and mainsheet.

## Pilothouse

A **pilothouse** is an enclosed helm station — a wheelhouse with windows on all sides. Common on high-latitude cruisers (Nordhavn, Krogen, some Hallberg-Rassys and Garcia Explorations). You get a warm, dry helm station with chart table and instruments at hand. The trade-off is cost, weight, and windage aloft.

## Wheel vs tiller

### Tiller

A **tiller** is a lever attached directly to the rudder head. Push left, the boat turns right. Simple, light, no moving parts, and transmits every nuance of the helm load to the sailor's hand. Tiller steering gives the best 'feel' for what the boat is doing.

Common on boats under 35 feet. Rare above 40 feet (the rudder forces become too heavy for a tiller without mechanical advantage).

### Wheel

A **wheel** uses cables, gears, or hydraulic lines to transmit the helmsman's input to the rudder. Turn right, the boat turns right — intuitive for anyone who has driven a car. A wheel allows the helmsman to stand behind it, freeing cockpit space forward of the wheel. Pedestal-mounted wheels often integrate an instrument pod, compass, and throttle.

Common on boats over 30 feet. Standard on boats over 35 feet. Twin wheels (one on each side of a wide cockpit) are now standard on performance cruisers over 40 feet, giving the helmsman a view to leeward past the heeled rig.

## What to look for in a listing

Look at the cockpit photo. Is there room for four adults to sit comfortably with the helmsman at the wheel? Are the winches reachable from the helm? Is the companionway protected by a bridgedeck or dodger? Are the cockpit drains large enough (4 drains, each at least 1.5 inches diameter, is the offshore standard)? The cockpit is the boat's outdoor living room — it matters.")
            .Build();

        yield return E("boat-anatomy", "rigs-and-sails")
            .Slug("designers-naval-architects-overview")
            .Title("The Great Naval Architects")
            .Subtitle("The designers who shaped the boats you see in every listing")
            .Summary("From Olin Stephens at Sparkman and Stephens to Robert Perry in Seattle, from German Frers in Buenos Aires to Ron Holland in Ireland, a handful of designers have shaped the modern cruising and racing fleet. Knowing who designed a boat tells you more about its character than any spec sheet.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Visual(CodexVisualKind.Text)
            .Tags("designers", "naval-architecture", "history")
            .Anchors("designer:Sparkman & Stephens", "designer:Robert Perry", "designer:German Frers", "designer:Ron Holland", "designer:Bruce Farr", "designer:Bill Tripp")
            .Related("bluewater-design-characteristics", "full-keel-vs-fin-keel")
            .Citation("All the Oceans", "Ron Holland", 2020)
            .Citation("Lines and Designs", "Robert Perry", 2004)
            .Citation("Olin Stephens: A Life in Yachting", "Olin Stephens", 2002)
            .Body(
@"## Sparkman and Stephens (S&S)

Founded in 1929 by **Olin Stephens** and Drake Sparkman, S&S is the most prolific yacht design office in history — over 2,700 designs across pleasure, military, and commercial vessels. Olin Stephens personally led designs that won the America's Cup six times (Ranger, Columbia, Constellation, Intrepid, Courageous, Freedom). The S&S style — moderate displacement, balanced lines, elegant proportions — defined the IOR-era racing yacht and the postwar production cruiser. Boats designed under the S&S banner include the Tartan, Nautor's Swan (early models), and many custom yachts that are still winning classic regattas decades later.

## Robert Perry

Based in Seattle, Robert Perry is arguably the most influential cruising yacht designer of the late 20th century. His breakthrough was the **Valiant 40** (1973) — one of the first 'performance cruisers,' marrying moderate displacement with a canoe-body hull form that was faster than the heavy full-keel boats of the era but still capable offshore. Perry went on to design over 380 boats resulting in more than 6,000 hulls launched, including the Passport 40, Baba 30 and 40, Tayana 37, and the Islander and Saga lines. His monthly column in Sailing Magazine, reviewing boat designs with honest, sometimes sharp, commentary, educated a generation of buyers.

## German Frers

The Frers family practice, founded by German Frers Sr. in Buenos Aires, reached its zenith under **German Frers Jr.**, who became the principal designer for Nautor's Swan from the 1980s onward. Over 900 Swans were built to Frers designs — the Swan 46, Swan 56, Swan 65 — combining racing pedigree with blue-water capability. Frers designs are characterized by sleek hull forms, moderate beam, and understated elegance. He also designed numerous successful IOR and IMS racing yachts and multiple Maxi World Championship winners.

## Ron Holland

An Irish-New Zealand designer who burst onto the scene in the 1970s with a series of IOR race winners, most famously **Imp** and the revolutionary **Ceallaigh**. Holland's early designs were radical for their time — wide, flat, and powerful. He later turned to cruising yachts and superyachts, designing for the Kiwi Yachts and other builders. His autobiography, 'All the Oceans,' is one of the best accounts of the design profession.

## Bruce Farr

New Zealander Bruce Farr transformed ocean racing design through the 1980s and 1990s. His office, Farr Yacht Design, produced a staggering number of race winners, including multiple Whitbread Round the World and Volvo Ocean Race entries. Farr designs are characterized by wide sterns, flat runs, and aggressive sail plans. The Farr 40 one-design became one of the most popular grand-prix keelboat classes. His influence extended to production boats through designs for Beneteau (the First series) and Carroll Marine.

## Bill Tripp

William H. Tripp Jr., trained under Phillip Rhodes and later at Sparkman and Stephens, struck out on his own in 1952. His masterpiece is the **Hinckley Bermuda 40** — a development of his Block Island 40 — which established Hinckley as the premier North American builder of high-quality fiberglass sailboats. More than 200 Bermuda 40s were built over a 32-year production run. Tripp also designed the Columbia 50, one of the first large production fiberglass sailboats.

## Rob Humphreys

A British designer known for the Oyster range of luxury bluewater cruisers — the Oyster 475, 545, 625, and the flagship Oyster 885. Humphreys also designed multiple IMOCA 60 and Figaro race boats, bridging the gap between performance and cruising design. His work is characterized by easily driven hull forms with moderate beam and good sea-keeping.

## Bruce King

A Maine-based designer of large, traditional-styled sailing yachts, many built in wood or cold-molded construction at yards like Hodgdon Brothers and Lyman-Morse. King's designs — including the 76-foot Whitehawk and the 115-foot Scheherazade — are among the most beautiful sailing yachts afloat. His aesthetic draws heavily on the clipper-bow tradition.

## C&C (Cuthbertson and Cassian)

George Cuthbertson and George Cassian founded C&C Yachts in Ontario, Canada, in 1969. Their designs — the C&C 30, 35, 38, and 44 — defined the North American racing-cruiser category through the 1970s and 1980s. C&C boats are known for light displacement, clean lines, and excellent upwind performance.")
            .Build();

        yield return E("boat-anatomy", "hull-types")
            .Slug("bluewater-design-characteristics")
            .Title("Bluewater Design Characteristics")
            .Subtitle("What makes a boat capable of crossing oceans safely and comfortably")
            .Summary("A bluewater sailboat is designed to cross oceans safely in all conditions. Key characteristics include a high motion-comfort ratio, low capsize screening ratio, strong construction, protected rudder, manageable sail plan, adequate tankage, and a seakindly hull form. Not every boat can go offshore — and the ones that can share a set of measurable traits.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Text)
            .Tags("bluewater", "offshore", "design", "safety")
            .Anchors("hull:monohull")
            .Related("full-keel-vs-fin-keel", "rudder-types-spade-skeg-keel-hung", "displacement-vs-planing-vs-semi-displacement")
            .Citation("Desirable and Undesirable Characteristics of Offshore Yachts", "John Rousmaniere", 1987)
            .Citation("Seaworthiness: The Forgotten Factor", "C.A. Marchaj", 1986)
            .Citation("Voyaging Under Power", "Robert Beebe", 1975)
            .Body(
@"## The two ratios every buyer should know

### Capsize Screening Formula (CSF)

Developed after the tragic 1979 Fastnet Race, the capsize screening formula estimates a boat's resistance to inversion:

**CSF = Beam / (Displacement / 64.2)^(1/3)**

A CSF below **2.0** is considered acceptable for offshore sailing. Below 1.8 is good. Many modern wide-beam production boats score above 2.0 — they are not dangerous per se, but they are less resistant to capsize in breaking seas than a narrower, heavier design.

### Motion Comfort Ratio (MCR)

Ted Brewer's motion comfort ratio estimates how comfortable a boat's motion will be in a seaway:

**MCR = Displacement / (0.65 x (0.7 x LWL + 0.3 x LOA) x Beam^1.33)**

Higher is more comfortable. A ratio above **30** is considered comfortable for offshore. Above 40 is very comfortable. Below 20 is a racing boat.

## Structural requirements

A bluewater hull must be strong enough to survive a knockdown, a collision with a floating object, and the repeated flexing of thousands of miles of ocean waves. Key markers:

- **Solid laminate below the waterline** (no cored construction where impact is likely).
- **Heavy displacement** relative to length — more weight means more momentum to punch through waves rather than being thrown by them.
- **Robust keel attachment** — through-bolted with backing plates, not bonded to a thin hull shell. The keel takes the full grounding load.
- **Skeg-hung or keel-hung rudder** — a spade rudder is the most vulnerable component on a boat. Offshore, rudder failure is a serious emergency.

## Rig and sail plan

A bluewater sail plan must be **reefable to storm canvas by one person** in deteriorating conditions at night. This means:

- Slab reefing with at least three reef points in the mainsail.
- A roller-furling headsail sized conservatively (a working jib, not a 150% genoa, as the furled sail).
- A dedicated storm jib and trysail stowed ready for use.
- An inner forestay (cutter configuration) for heavy-weather flexibility.

## Tankage and range

Offshore means self-sufficiency. A bluewater boat needs:

- **Water**: 80-150 gallons minimum, or a reliable watermaker.
- **Fuel**: enough diesel for 500+ miles of motoring (calms happen on every ocean crossing).
- **Holding tank**: legally required in most jurisdictions.

## Self-steering

No one can hand-steer 24 hours a day for 15 days. A bluewater boat needs either a reliable **electronic autopilot** (with a backup unit or spare parts) or a **windvane self-steering** system (no electricity required, no electronics to fail).

## Famous bluewater designs

The Pacific Seacraft 34 and 37 (designed by W.I.B. Crealock), Hallberg-Rassy 40 and 46 (German Frers and others), Island Packet 38 and 420 (Bob Johnson), Valiant 40 and 42 (Robert Perry), Amel Super Maramu and 54, and the Ovni/Garcia aluminum expedition yachts. All share moderate beam, moderate displacement, protected rudders, and robust construction.")
            .Build();

        // BOAT SYSTEMS — 10 entries

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("marine-diesel-engines-basics")
            .Title("Marine Diesel Engines — A Practical Guide")
            .Subtitle("Yanmar, Volvo Penta, Beta Marine, Universal — what breaks, what lasts, and what to check")
            .Summary("The diesel engine is the most critical mechanical system on a cruising sailboat. Yanmar and Volvo Penta dominate the market, with Beta Marine and Universal as alternatives. Common failure modes are fuel contamination, raw-water cooling failures, and exhaust elbow corrosion. Regular maintenance is simple, but neglect is catastrophic.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Visual(CodexVisualKind.Diagram)
            .Tags("engine", "diesel", "yanmar", "volvo-penta", "maintenance")
            .Anchors("engine:diesel")
            .Related("fuel-systems-and-contamination", "marine-electrical-12v-24v")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("Marine Diesel Engines", "Nigel Calder", 2006)
            .Body(
@"## The big four manufacturers

### Yanmar

The most popular marine diesel in the cruising sailboat market. The **3YM30** (29 hp, three-cylinder) and **3YM20** (21 hp) are workhorses found in thousands of boats from 30 to 42 feet. The older **3GM30** and **3GM** series are legendary for longevity — many have run 8,000-10,000 hours with basic maintenance. The **4JH** series (45-57 hp) powers larger cruisers.

Yanmar engines are compact, fuel-efficient, and supported by a global dealer network. Common issues: raw-water pump impeller failure (the #1 call to a marine mechanic), exhaust elbow corrosion (the #1 silent killer), and fuel delivery problems if contaminated fuel reaches the injectors.

### Volvo Penta

The **D1** series (D1-13, D1-20, D1-30) and **D2** series (D2-40, D2-55, D2-75) are common in European-built boats (Beneteau, Jeanneau, Hanse, Hallberg-Rassy). Volvo engines are well-engineered but have two notorious weaknesses: the **MDI (Marine Diagnostic Interface) module** — an electronic black box that tends to fail after 7-12 years regardless of engine hours — and expensive, sometimes hard-to-source parts. A failed MDI can prevent the engine from starting entirely.

### Beta Marine

British engines based on Kubota industrial diesel blocks, marinized by Beta Marine in Gloucester, England. Popular in the UK and increasingly in North America. Known for simplicity — no electronic engine management, purely mechanical fuel injection. The Beta 25 and Beta 38 are direct competitors to the Yanmar 3YM series. Easier and cheaper to repair in remote locations because there are no electronics to fail.

### Universal

American-marinized Kubota blocks, similar in concept to Beta Marine. The Universal M-25 series was extremely popular in American boats from the 1980s through the 2000s. Parts are still available but Universal (now owned by Westerbeke) has a smaller dealer network than Yanmar or Volvo.

## The maintenance contract

A marine diesel will run for 5,000-10,000 hours if you honor the maintenance contract:

1. **Change the oil** every 100-200 hours (check your manual).
2. **Replace the fuel filters** (primary Racor filter and secondary on-engine filter) every 200 hours or annually.
3. **Inspect and replace the raw-water pump impeller** annually, or every 200 hours — and carry two spares.
4. **Check the exhaust elbow** for corrosion annually. A corroded elbow allows cooling water to flow back into the engine cylinders. This is the single most expensive failure mode — it can hydrolock and destroy the engine.
5. **Change the coolant** every two years (freshwater-cooled engines).
6. **Inspect the belt** for the alternator and raw-water pump. Carry spares.
7. **Bleed the fuel system** whenever you change filters or run out of fuel. Air in the fuel lines means the engine will not start.

## What to check when viewing a boat

Look at the engine. A clean, dry engine with recent oil on the dipstick and a clean Racor bowl is a good sign. An engine covered in oil mist with black Racor filters and a rusted exhaust elbow is a warning. Ask for engine hours. Ask for maintenance records. Run the engine and check the exhaust — it should be clear or slightly blue on startup, turning to clear within a minute. Black smoke means poor combustion. White smoke means water in the cylinders.")
            .Build();

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("fuel-systems-and-contamination")
            .Title("Fuel Systems and Diesel Bug")
            .Subtitle("Tanks, filters, contamination, and the biological slime that kills engines")
            .Summary("Diesel fuel in a marine environment is vulnerable to water contamination and biological growth (diesel bug). A proper fuel system includes a day tank or pickup, a primary filter/water separator (Racor is the industry standard), a secondary filter on the engine, and regular fuel polishing. Neglect the fuel system and the engine will fail when you need it most.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("fuel", "diesel-bug", "racor", "filter", "maintenance")
            .Related("marine-diesel-engines-basics")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## How water gets into diesel

Water enters the fuel tank through condensation (temperature changes cause moisture in the air space above the fuel to condense), through the deck fill (rain, spray, a loose cap), and sometimes through contaminated fuel at the dock. In a marine environment, some water in the fuel is inevitable.

## Diesel bug

**Diesel bug** is the common name for a family of bacteria and fungi (most notably *Hormoconis resinae*) that thrive at the interface between water and diesel fuel. They feed on the hydrocarbons in the fuel and produce a brown-black slime that clogs filters, injectors, and fuel lines. In warm climates, diesel bug can grow from nothing to a clogged filter in weeks.

**Prevention**: Keep water out of the fuel. Keep the tank full when the boat is not in use (less air space = less condensation). Add a biocide (Biobor JF is the most widely used) at the recommended concentration when filling. Drain the water trap on the primary filter regularly.

**Treatment**: If the tank is already contaminated, the fuel must be **polished** — pumped through a fine filter and water separator in a closed loop until the slime and water are removed. Severe cases require the tank to be drained, opened, cleaned, and recoated.

## The primary filter/water separator

The **Racor** filter (made by Parker Hannifin) is the industry standard primary fuel filter. The Racor 500FG (for engines up to 60 hp) and 900MA (for larger engines) are found on the majority of cruising sailboats. The filter has three functions:

1. **Water separation**: the fuel flows through a bowl that spins water out by centrifugal action. Water collects in a clear bowl at the bottom — you can see it.
2. **Particulate filtration**: a replaceable filter element (typically 10 micron for primary, 2 micron for secondary) traps particles.
3. **Visual monitoring**: the clear bowl lets you see the fuel condition at a glance. Clean fuel is clear amber. Murky fuel means contamination.

## Best practices

- **Check the Racor bowl** before every engine start. Drain any water.
- **Carry spare filter elements** — at least four. In a fuel contamination event, you may go through several in a single day.
- **Know how to bleed the fuel system** after changing filters. Air in the lines means no start.
- **Install a fuel polishing system** if you are cruising long-term. A small electric pump on a timer that circulates fuel through a filter overnight keeps the tank clean.
- **Fill the tank before leaving the boat** for extended periods. A full tank has minimal air space for condensation.")
            .Build();

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("marine-electrical-12v-24v")
            .Title("Marine Electrical Systems — 12V, 24V, and Battery Banks")
            .Subtitle("House banks, start batteries, AGM vs lithium, and the wiring that connects it all")
            .Summary("A cruising sailboat's electrical system is a self-contained power grid. The house bank runs the lights, instruments, and refrigeration. The start battery cranks the engine. AGM batteries are the safe default; lithium (LiFePO4) is the performance choice. Getting the wiring right is a matter of safety — electrical fires are the second-most-common cause of boat loss after grounding.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("electrical", "batteries", "12v", "24v", "lithium", "agm")
            .Related("alternators-solar-wind-hydro-charging", "marine-diesel-engines-basics")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("The 12-Volt Bible for Boats", "Miner Brotherton", 2003)
            .Body(
@"## Two banks, two jobs

Nearly every cruising sailboat has two separate battery banks:

1. **House bank**: powers everything except the starter motor — lights, instruments, autopilot, refrigeration, watermaker, electronics, USB chargers. Sized for amp-hours of capacity (typically 200-600 Ah on a cruising boat). Deep-cycled regularly — discharged to 50% and recharged.

2. **Start (cranking) bank**: powers only the engine starter motor. Needs high cranking amps but low capacity (typically a single 100 Ah battery). Never deep-cycled — it sits at full charge waiting to crank the engine.

A **battery switch** or **automatic combining relay (ACR)** connects or isolates the two banks. The rule: the start battery is always isolated from the house loads so it is always available to start the engine.

## Battery chemistry

### Lead-acid (flooded)

The original marine battery. Cheap, proven, available everywhere. Must be mounted upright (acid can spill). Requires periodic topping up with distilled water. Heavy. Can only be discharged to about 50% without damage. Typical lifespan: 3-5 years.

### AGM (Absorbed Glass Mat)

A sealed lead-acid battery where the electrolyte is absorbed in fiberglass mats. No liquid to spill, no maintenance, can be mounted in any orientation. More tolerant of vibration. Can be discharged to about 50% safely. More expensive than flooded but the default choice for most cruisers. Typical lifespan: 4-7 years. Lifeline and Odyssey are well-regarded marine AGM brands.

### Lithium (LiFePO4)

Lithium iron phosphate batteries are the performance choice. They weigh 50-60% less than equivalent lead-acid, can be discharged to 80% or more of capacity, charge faster (accepting higher current), and last 2,000-5,000 cycles vs 500-800 for lead-acid. The downsides: higher upfront cost (2-3x), requirement for a **battery management system (BMS)** to prevent overcharge and undercharge, and the need to ensure all charging sources (alternator, solar controller, shore charger) are lithium-compatible. Victron, Battle Born, and Relion are popular marine lithium brands.

## 12V vs 24V

Most sailboats under 45 feet use **12V** systems. Boats over 45 feet and boats with high electrical loads (watermaker, electric winches, bow thruster) often use **24V** — which halves the current for the same power, allowing thinner wires and less voltage drop over long cable runs. Some boats run a 24V house bank with a 12V sub-system (via a DC-DC converter) for electronics that require 12V.

## Wiring safety

- Every positive wire must be **fused** within 7 inches of the battery terminal (ABYC standard E-11).
- Wire must be **marine-grade tinned copper** — not automotive wire, which corrodes in salt air.
- All connections must be **crimped with adhesive-lined heat-shrink terminals** — not twisted and taped.
- A **battery monitor** (Victron BMV-712, Simarine PICO) is essential — it tracks state of charge, current draw, and time remaining. Without one, you are guessing.")
            .Build();

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("alternators-solar-wind-hydro-charging")
            .Title("Charging Sources — Alternators, Solar, Wind, and Hydro")
            .Subtitle("How to keep the batteries full when the dock is a thousand miles away")
            .Summary("Offshore, you make your own electricity. The engine alternator is the primary charging source. Solar panels are the passive workhorse. Wind generators help on passages. Hydro generators spin from the boat's motion through the water. A smart external regulator and an MPPT solar controller tie it all together.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("charging", "solar", "alternator", "wind", "hydro", "mppt")
            .Related("marine-electrical-12v-24v")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## Engine alternator

The alternator on the engine is the fastest charging source — a 120-amp alternator at 14V delivers about 1,680 watts. Most factory alternators are small (50-70 amps) and use an internal regulator that tapers charge current early, leading to long charge times. The upgrade path:

1. **Replace the internal regulator** with an **external smart regulator** (Balmar, Wakespeed, Electromaax). A smart regulator holds the alternator at maximum output longer, following a proper multi-stage charge profile (bulk, absorption, float). This alone can cut charge times in half.

2. **Upgrade to a high-output alternator** — Balmar, Electromaax, or Leece-Neville units rated at 100-150 amps. Size the alternator to about 25-40% of the house bank capacity in amp-hours for optimal charge rate without overheating.

**Caution with lithium**: Lithium batteries accept charge at high rates, which can overheat and destroy a standard alternator. A smart regulator with a temperature sensor on the alternator is essential.

## Solar panels

Solar is the only **passive** charging source — it makes power while you sleep, sail, or sit at anchor. Modern monocrystalline panels produce 150-200 watts per square meter. A typical cruising sailboat can fit 400-800 watts of solar on the arch, bimini, or davits.

The key component is the **MPPT solar charge controller** (Victron SmartSolar, Morningstar, Renogy). MPPT (Maximum Power Point Tracking) extracts 15-30% more energy than a basic PWM controller by continuously optimizing the voltage-to-current ratio. Always use MPPT.

**Realistic expectations**: 400 watts of solar in the tropics produces about 200-250 amp-hours per day (accounting for panel angle, clouds, and heat derating). That is enough to run a modest electrical load — instruments, LED lights, autopilot, a small fridge — without running the engine.

## Wind generators

A wind generator (Superwind 350, Silentwind, Rutland 1200) mounts on a pole at the stern and produces power from wind. Output varies dramatically — useful on passage in 15+ knots of apparent wind, nearly useless at anchor in a calm anchorage. Noise is a consideration: some units howl in strong wind. Typical output: 50-150 watts in 15-20 knots of wind.

## Hydro generators

A hydro generator (Watt and Sea, Savewind) is a small propeller or turbine trailed behind the boat on a line. It generates power from the boat's motion through the water — the faster you sail, the more power it produces. Typical output: 5-10 amps at 5-7 knots of boat speed. Hydro generators are popular with offshore racers and passage-makers because they produce power 24 hours a day while sailing, regardless of sun or cloud cover. The trade-off is drag — the turbine acts as a small brake, costing 0.1-0.3 knots of boat speed.")
            .Build();

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("fresh-water-systems-and-watermakers")
            .Title("Fresh Water Systems and Watermakers")
            .Subtitle("Tanks, pumps, and the reverse osmosis machines that make the ocean drinkable")
            .Summary("Fresh water is the most precious consumable on a cruising sailboat. Tanks hold 50-200 gallons on a typical cruiser. A reverse osmosis watermaker (Schenker, Spectra, Rainman) converts seawater to drinking water at 3-25 gallons per hour. Pressure pumps, accumulator tanks, and hot-water heaters complete the plumbing.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("water", "watermaker", "plumbing", "cruising")
            .Related("marine-electrical-12v-24v")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## Tank water

Most cruising sailboats carry fresh water in one or more **polyethylene or stainless steel tanks** built into the hull. Typical capacity:

- 30-35 foot boat: 50-80 gallons
- 40-45 foot boat: 100-150 gallons
- 50+ foot boat: 150-200+ gallons

A crew of two uses roughly 3-5 gallons per day with conservation (navy showers, minimal dish washing). Without a watermaker, a 100-gallon tank gives about 20-30 days of autonomy.

## Pressure water system

A **freshwater pressure pump** (Shurflo, Jabsco, or PAR) pressurizes the water lines when a faucet is opened. An **accumulator tank** — a small tank with an air bladder — smooths pump cycling so the pump does not kick on and off with every drip. Without an accumulator, the pump short-cycles and wears out faster.

## Hot water

Most cruising boats heat water via a **heat exchanger** on the engine (the engine coolant heats a coil inside the hot-water tank) and/or a **shore-power electric element** (120V or 240V). Engine heat is free — 30 minutes of motoring gives enough hot water for two showers.

## Watermakers

A **reverse osmosis (RO) watermaker** forces seawater at high pressure (800-1,000 psi) through a semi-permeable membrane. Salt, bacteria, and contaminants are rejected; fresh water passes through. The technology is mature, reliable, and transformative for long-distance cruising — it removes the anxiety of water rationing.

### Leading brands

- **Schenker** (Italian): Known for energy efficiency. The Schenker Zen series uses an energy recovery system that reduces power consumption by up to 80% compared to traditional watermakers. Models range from 30 to 150 liters per hour. Operates on 12V, 24V, or 220V.

- **Spectra** (American): The Spectra Newport and Ventura series are known for relatively low power consumption and excellent after-sales support. The Spectra Newport 400 produces about 17 gallons per hour (400 gallons per day) at 24 amps at 12V, with a multi-speed mode that allows lower output at reduced power draw for energy-conscious cruising.

- **Rainman** (Australian): Portable and semi-portable units that can be used across multiple boats. Good entry-level option for boats that do not want a permanent installation.

### Maintenance

- Run the watermaker regularly (at least every 5-7 days) or **preserve it** with a biocide solution (propylene glycol or sodium metabisulfite) for storage.
- Replace the pre-filter regularly — sediment and particulates shorten membrane life.
- Never run the watermaker in a harbor, near a fuel dock, or in water that may be contaminated — the membrane passes anything that is molecularly smaller than salt, including some chemical pollutants.
- **Membrane replacement** every 3-5 years depending on use, at a cost of $200-600 per membrane.")
            .Build();

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("autopilot-systems")
            .Title("Autopilot Systems")
            .Subtitle("Raymarine, B&G, Simrad — how electronic self-steering works and when it fails")
            .Summary("An electronic autopilot steers the boat to a compass heading or a waypoint, freeing the crew from the helm. The system consists of a control head, a processor (course computer), a compass/heading sensor, and a drive unit (tiller, wheel, or hydraulic). Raymarine, B&G, and Simrad dominate the market. Power consumption and drive reliability are the main concerns for offshore use.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("autopilot", "raymarine", "b-and-g", "simrad", "steering")
            .Related("windvane-self-steering", "marine-electrical-12v-24v")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## Components of an autopilot system

### Control head

The user interface — a display unit mounted in the cockpit. You set the course, engage the pilot, and make adjustments here. Modern units (Raymarine p70, B&G Triton2, Simrad AP48) display heading, rudder angle, cross-track error, and mode (compass, wind, GPS track).

### Course computer (processor)

The brain. It takes heading input from the compass, compares it to the desired course, and calculates how much rudder to apply. Modern processors (Raymarine ACU-200, B&G NAC-3, Simrad NAC-3) use adaptive algorithms that learn the boat's steering characteristics — they adjust gain, counter-rudder, and response time automatically. The Raymarine Evolution system uses its own 9-axis sensor (the EV-1) and claims to not require a sea trial calibration.

### Compass / heading sensor

A fluxgate compass or solid-state sensor that provides heading data to the course computer. Must be mounted away from magnetic interference (engines, speakers, steel tools). The Raymarine EV-1 sensor combines a fluxgate compass with rate gyros and accelerometers for faster response.

### Drive unit

The muscle that moves the rudder. Three types:

- **Tiller drive**: a linear actuator that pushes and pulls the tiller. Suitable for boats up to about 13,000 lbs displacement. The Raymarine EV-100 tiller pack is the most popular unit in this class. Simple, affordable, easy to install.

- **Wheel drive**: a belt or chain drive that turns the wheel. Used on wheel-steered boats up to about 30,000 lbs. More complex than tiller drives; the belt can slip in heavy weather.

- **Hydraulic drive**: a hydraulic pump and ram connected to the rudder quadrant. Required for boats over 30,000 lbs or any boat with hydraulic steering already installed. The strongest and most reliable drive type, but the most expensive and power-hungry.

## Power consumption

Autopilots are among the heaviest electrical loads on a sailboat. A tiller pilot draws 1-3 amps in calm conditions but can spike to 5-8 amps in heavy weather as it fights the waves. A hydraulic pilot on a large boat can draw 8-15 amps continuously. Over a 24-hour passage, that adds up to 50-200+ amp-hours — a significant fraction of the house bank.

## When autopilots fail

The three most common failure modes:

1. **Drive unit failure**: the motor, belt, or hydraulic ram gives out. Carry spare belts, fuses, and a backup tiller pilot if possible.
2. **Compass interference**: a new piece of electronics, a speaker magnet, or tools left near the fluxgate sensor can cause the autopilot to wander. Always check for magnetic interference if the pilot starts weaving.
3. **Power brownout**: low battery voltage causes erratic behavior. The autopilot is often the first system to show voltage sensitivity.

## Choosing a system

For boats under 35 feet with tiller steering, the **Raymarine EV-100 tiller** or **Simrad TP32** are the go-to choices. For wheel-steered boats 35-50 feet, the **Raymarine EV-200**, **B&G NAC-3 with a Precision-9 compass**, or **Simrad NAC-3** are all proven systems. For boats over 50 feet, hydraulic drives from Raymarine, B&G, or Simrad are standard.")
            .Build();

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("windvane-self-steering")
            .Title("Windvane Self-Steering")
            .Subtitle("Monitor, Hydrovane, Aries, Cape Horn — steering by the wind with no electricity")
            .Summary("A windvane self-steering system uses the apparent wind to keep the boat on a constant angle to the wind — with no electricity, no electronics, and no moving parts that require a battery. The two main types are servo-pendulum (Monitor, Aries, Cape Horn) and auxiliary-rudder (Hydrovane). For long-distance passagemaking, a windvane is the ultimate backup to an electronic autopilot.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("windvane", "self-steering", "monitor", "hydrovane", "offshore")
            .Related("autopilot-systems")
            .Citation("Self-Steering Under Sail", "John Letcher", 1974)
            .Citation("The Voyager's Handbook", "Beth Leonard", 2006)
            .Body(
@"## The principle

A windvane self-steering system detects changes in the apparent wind direction using a **vertical wind vane** mounted at the stern. When the boat veers off course, the wind hits the vane at a different angle, causing it to tilt or rotate. That mechanical motion is translated — through linkages, gears, or lines — into a rudder correction that brings the boat back on course.

The result: the boat holds a constant angle to the apparent wind, indefinitely, with zero electrical power. The wind is both the force that moves the boat and the signal that steers it.

## Servo-pendulum systems

### How they work

A **servo-pendulum** system (Monitor, Aries, Cape Horn) uses the wind vane to control a **servo blade** — a small vertical blade or paddle immersed in the water beneath the stern, suspended like a pendulum. When the vane detects a course change, it tilts the servo blade. Hydrodynamic force from the passing water swings the blade sideways like a pendulum, generating substantial force. That force is transmitted through **control lines** to the ship's wheel or tiller, which moves the main rudder.

The servo blade does not steer the boat directly — it amplifies the wind vane's small force into a large force on the tiller. This mechanical advantage is why servo-pendulum systems can steer heavy boats.

### The Monitor

The **Monitor** windvane, designed by Scanmar International, is the most widely used servo-pendulum system. It mounts on a stainless steel frame bolted to the transom. Thousands have crossed oceans. The Monitor is robust, well-supported, and has a strong secondhand market.

### The Aries

The **Aries**, introduced in 1968 by Nick Franklin, was one of the first commercially successful servo-pendulum vanes. It was the system of choice for many Chichester-era singlehanders and remains in production.

### Cape Horn

The **Cape Horn** windvane is a more recent servo-pendulum design, lighter and more compact than the Monitor, popular with performance-oriented cruisers.

## Auxiliary-rudder systems

### How they work

An **auxiliary-rudder** system (Hydrovane) has its own small rudder mounted on the transom, completely independent of the ship's main rudder. The wind vane directly controls this auxiliary rudder — no servo blade, no control lines to the helm. The main rudder is lashed amidships and the auxiliary rudder does all the steering.

### The Hydrovane

The **Hydrovane** is the dominant auxiliary-rudder system. It is self-contained — vane, rudder, and mounting bracket in one unit. Because it has its own rudder, the Hydrovane serves as an **emergency steering system** — if the main rudder fails, the Hydrovane can steer the boat to port. This dual function makes it especially valued by offshore sailors.

## Windvane vs autopilot

| | Windvane | Autopilot |
|---|---|---|
| Power consumption | Zero | 50-200+ Ah/day |
| Steers to | Apparent wind angle | Compass heading or waypoint |
| Best conditions | Steady wind, 8+ knots | Any conditions |
| Worst conditions | Light/variable wind, motoring | Low battery |
| Maintenance | Mechanical, simple | Electronic, complex |
| Backup steering | Hydrovane = emergency rudder | None inherent |

Most serious offshore boats carry **both** — the autopilot for motoring, light air, and waypoint tracking, and the windvane for ocean passages in steady trade winds.")
            .Build();

        yield return E("boat-systems", "rigging-care")
            .Slug("anti-fouling-paint-and-osmosis")
            .Title("Anti-Fouling Paint and Osmotic Blistering")
            .Subtitle("What grows on your bottom, how to stop it, and the blisters lurking underneath")
            .Summary("Every boat in saltwater grows marine life on its hull within weeks — barnacles, algae, slime. Anti-fouling paint releases biocides (typically copper) to slow growth. Hard paint lasts longer; ablative paint is self-polishing. Beneath the paint, fiberglass hulls can develop osmotic blisters — a treatable but expensive condition.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("anti-fouling", "bottom-paint", "osmosis", "blister", "maintenance")
            .Related("hull-materials-fiberglass-vs-steel-vs-aluminum-vs-wood")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("Fiberglass Boat Repair and Maintenance", "West System", 2014)
            .Body(
@"## Why anti-fouling matters

A clean hull can sail 15-20% faster than a fouled hull. Heavy fouling — barnacles, mussels, tube worms — adds weight, increases drag, and can block through-hulls and transducers. In warm tropical waters, significant growth can occur in as little as two weeks without protection.

## Types of anti-fouling paint

### Hard (contact leaching)

Hard anti-fouling paints (Interlux Fiberglass Bottomkote, Pettit Trinidad) form a solid film that does not wear away. Biocide leaches slowly from the surface. Hard paints can be burnished smooth for racing, and they tolerate high-speed use and aggressive scrubbing without wearing off.

**Best for**: racing boats, boats kept in slips with frequent haul-outs, fast powerboats.

**Downside**: the biocide eventually leaches out of the top layer, leaving an inert 'shell' that must be sanded off before repainting. Multiple layers build up over years.

### Ablative (self-polishing)

Ablative paints (Interlux Micron 66, Pettit Hydrocoat) are designed to wear away gradually — like a bar of soap — exposing fresh biocide continuously. The hull gets thinner each season but never builds up old layers.

**Best for**: cruising boats, boats that stay in the water year-round, long-distance voyagers who cannot haul out frequently.

**Downside**: soft surface that shows scuff marks easily. Not suitable for aggressive scrubbing with hard brushes.

### Copper-free

Newer copper-free anti-fouling paints (Pettit Hydrocoat Eco, Hempel Silic One) use zinc or organic biocides instead of cuprous oxide. Required in some environmentally sensitive areas (parts of the Pacific Northwest, Scandinavia). Generally less effective than copper-based paints in heavily fouled tropical waters.

### Special cases: aluminum boats

Copper-based anti-fouling paint **must never be used on aluminum hulls** — copper in contact with aluminum causes severe galvanic corrosion. Aluminum boats use specialized barrier coats and copper-free anti-fouling (Interlux Trilux 33, or Coppercoat epoxy with encapsulated copper — though opinions vary on Coppercoat for aluminum).

## Osmotic blistering

**Osmosis** is the migration of water molecules through the gelcoat of a fiberglass hull. Over years, water reaches pockets of uncured polyester resin and reacts to form an acidic solution. The acidic liquid draws more water by osmotic pressure, forming blisters — raised bumps on the hull surface that, when punctured, release a vinegar-smelling fluid.

### Is it serious?

Cosmetic blisters in the gelcoat are unsightly but not structural. Deep blisters that penetrate into the laminate can weaken the hull over decades if left untreated. A professional surveyor can assess blister severity with a moisture meter.

### Treatment

1. Haul out and peel or grind off the gelcoat in affected areas.
2. Dry the hull thoroughly — this can take weeks or months.
3. Apply an epoxy barrier coat (Interlux Interprotect 2000E or West System 105/207) in multiple layers.
4. Apply anti-fouling paint over the barrier coat.

### Prevention

Most modern hulls built after ~1985 use vinylester resin in the outer layers (the skin coat), which is far more resistant to osmosis than polyester. Many builders now apply an epoxy barrier coat at the factory. On older boats, a professionally applied epoxy barrier coat is the best preventive measure.")
            .Build();

        yield return E("boat-systems", "rigging-care")
            .Slug("rigging-inspection-and-replacement")
            .Title("Standing Rigging — Inspection, Lifespan, and Replacement")
            .Subtitle("Swaged fittings, mechanical terminals, chainplates, and when to replace it all")
            .Summary("Standing rigging — the wires and rods that hold the mast up — has a finite lifespan. Industry consensus is 10-15 years for 1x19 stainless steel wire with swaged fittings. Failure at sea means dismasting. Inspection focuses on the terminals (swage fittings, toggles, turnbuckles) and the chainplates where the rig meets the hull.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("rigging", "standing-rigging", "swage", "chainplate", "mast", "maintenance")
            .Related("cutter-rig-explained", "sloop-rig-explained")
            .Citation("The Complete Rigger's Apprentice", "Brion Toss", 1998)
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## What standing rigging does

Standing rigging holds the mast up. It consists of:

- **Shrouds**: wires running from the mast to the chainplates on either side of the hull. Upper shrouds go to the masthead; lower shrouds go to the lower spreader base. Intermediates may also be present on boats with two or three sets of spreaders.
- **Forestay**: wire or rod from the mast to the bow — the headsail is hanked or furled on this.
- **Backstay**: wire from the masthead to the stern.
- **Spreaders**: horizontal struts that push the shrouds outward to improve the angle of the upper shrouds. Aft-swept spreaders eliminate the need for a backstay on some modern rigs.

## Materials

### 1x19 stainless steel wire

The standard. A single strand of 19 individual stainless steel wires twisted together. Strong, affordable, well-understood. The weak point is the terminal fittings, not the wire itself.

### Rod rigging (Navtec, Southern Spars)

Solid stainless steel rod instead of wire. Lighter, lower stretch, cleaner appearance. Used on racing boats and high-end cruisers. More expensive and requires specialized fittings. Rod rigging has a similar lifespan to wire but failures can be sudden — rod tends to crack without visible warning.

### Synthetic rigging (Dyneema)

Ultra-high-molecular-weight polyethylene (UHMWPE) rope used in place of wire. Lighter than stainless steel, no corrosion, and easy to inspect (you can see wear). Used on performance cruisers and some production boats (Gunboat catamarans, some Outremer models). Lifespan is shorter (5-8 years) due to UV degradation and creep.

## Terminal fittings

### Swaged fittings

The wire is inserted into a fitting and compressed (swaged) in a hydraulic press. The most common terminal type. The swage is the weakest point in the rig — internal corrosion and fatigue cracks are invisible until failure. Inspect by looking for:

- **Hairline cracks** at the swage-to-wire junction (use a magnifying glass).
- **Rust staining** (brown discoloration) running down the wire from the fitting — indicates internal corrosion.
- **Swelling** or distortion of the fitting.

### Mechanical fittings (Sta-Lok, Hi-Mod, Norseman)

The wire is inserted into a threaded fitting and a cone is compressed around the wire strands. Mechanical fittings can be inspected by disassembly, can be installed in the field without special tools, and can be reused if the wire is replaced. They are the preferred choice for offshore cruisers because they can be serviced anywhere.

## Chainplates

Chainplates are the metal plates (stainless steel or bronze) bolted through the hull or deck structure where the shrouds and stays attach to the boat. Chainplate failure is catastrophic — the entire load of the rig transfers through these points.

**Inspection**: Check for cracks at bolt holes and at the deck penetration. On boats over 15 years old, removing the chainplates for a close inspection is strongly recommended. Water intrusion around the deck seal can cause hidden crevice corrosion.

## When to replace

- **Wire rigging with swaged fittings**: replace at **10-12 years** regardless of condition, or immediately if any terminal shows cracking or corrosion.
- **Rod rigging**: replace at **12-15 years** or at the first sign of cracking.
- **Synthetic rigging**: replace at **5-8 years** or when UV damage, chafe, or creep is visible.

**The cost of re-rigging** a 40-foot sloop ranges from $5,000-15,000 depending on wire vs rod, swaged vs mechanical fittings, and local labor rates. It is the single most important maintenance investment on a sailboat — rigging failure at sea is a dismasting, and a dismasting in heavy weather can become a survival situation.")
            .Build();

        yield return E("boat-systems", "engines-and-electrical")
            .Slug("head-sanitation-black-water")
            .Title("Marine Heads and Sanitation Systems")
            .Subtitle("Toilets, holding tanks, Y-valves, and the least glamorous system on the boat")
            .Summary("The marine head (toilet) is a manually or electrically pumped system that discharges into a holding tank. A Y-valve selects between the tank and overboard discharge (legal only offshore in most jurisdictions). Proper maintenance prevents the most common complaint on any boat: the smell.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("head", "sanitation", "holding-tank", "plumbing")
            .Related("fresh-water-systems-and-watermakers")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## How a marine head works

A marine head uses a **manual pump** (Jabsco, Raritan PHII) or an **electric pump** (Jabsco Quiet Flush, Raritan Elegance) to flush with raw seawater (drawn through a seacock) and discharge waste through hoses to a holding tank. The manual head has a two-position lever: one setting opens both the intake and discharge valves for a full flush; the other closes the intake to pump the bowl dry.

## The holding tank

In U.S. waters and most developed-country coastal waters, it is **illegal** to discharge untreated sewage within 3 nautical miles of shore (federal law, 33 CFR 159). A holding tank stores waste until it can be pumped out at a marina pump-out station or discharged overboard beyond the legal limit.

Tanks are made of rigid polyethylene or flexible bladder material. Capacity ranges from 10 to 40 gallons on most cruising boats. A **deck fitting** allows connection to a marina pump-out hose.

## The Y-valve

A **Y-valve** in the discharge line lets you direct waste either to the holding tank (in coastal waters) or directly overboard (when offshore and legally permitted). Many jurisdictions require the Y-valve to be **locked** or **cable-tied** in the holding-tank position when in coastal waters.

## Ventilation and odor

The #1 complaint about marine heads is smell. The cause is almost always **permeation** — waste gases penetrate the sanitation hose walls over time. Standard PVC hose becomes permeable within 3-5 years. The fix:

- Use **Sealand OdorSafe** or **Trident XHD** sanitation hose, which resists permeation for 8-10+ years.
- Replace all sanitation hoses every 5-7 years regardless of appearance.
- Ensure the holding tank has a proper **vent** with a charcoal filter to the outside.

## Alternative systems

### Electric macerator heads

Vacuflush (Dometic/SeaLand) and similar systems macerate waste and use vacuum to flush, requiring much less water. Common on newer production boats. More comfortable to use but more complex to repair.

### Composting heads

**Nature's Head** and **Air Head** composting toilets separate liquid and solid waste. The solid waste composts with a peat-moss or coconut-coir medium. No seawater, no hoses, no holding tank, no through-hulls, no pump-outs, and virtually no smell. Increasingly popular with cruisers. The trade-off: you must empty the solids bin every 4-8 weeks and the liquids container every 2-3 days.

## The golden rule

The only things that go into a marine head are waste and single-ply marine toilet paper. Anything else — wipes, paper towels, feminine products — will clog the pump, block the hoses, and create an experience no one wants to deal with at sea.")
            .Build();

        // COLREGS — 10 entries

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rule-5-lookout")
            .Title("COLREGS Rule 5 — The Lookout Requirement")
            .Subtitle("Every vessel, at all times, by sight and hearing and all available means")
            .Summary("Rule 5 of the International Regulations for Preventing Collisions at Sea requires every vessel to maintain a proper lookout by sight and hearing as well as by all available means appropriate in the prevailing circumstances. It is the most fundamental and most violated rule in the COLREGS.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Text)
            .Tags("colregs", "rule-5", "lookout", "safety")
            .Related("colregs-give-way", "colregs-rule-7-risk-of-collision")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Citation("A Seaman's Guide to the Rule of the Road", "Morgan's Technical Books", 2018)
            .Body(
@"## The rule

Rule 5 states:

*'Every vessel shall at all times maintain a proper look-out by sight and hearing as well as by all available means appropriate in the prevailing circumstances and conditions so as to make a full appraisal of the situation and of the risk of collision.'*

## What 'proper lookout' means

The rule does not say 'glance around occasionally.' It requires a **dedicated, continuous effort** to detect other vessels, obstructions, navigational hazards, and changes in the environment. Key points:

### By sight

Someone must be **looking** — scanning the horizon, checking astern, watching for navigation lights at night. On a sailboat with a large genoa, the lookout must move to see around the headsail. At night, the helmsman's eyes must be dark-adapted — no staring at bright screens.

### By hearing

Turn off the music. Listen for fog signals, engine noise from approaching vessels, the sound of breaking waves on a shoal, and the whistle signals of maneuvering vessels. This requirement is often ignored on recreational boats.

### By all available means

If you have radar, use it. If you have AIS, monitor it. If you have a VHF radio, listen on Channel 16. The rule explicitly requires the use of whatever equipment is fitted and operational. **AIS alone is not sufficient** — not all vessels transmit AIS (fishing boats, many recreational boats, some commercial vessels with faulty equipment). Radar alone is not sufficient — small boats, kayaks, and swimmers do not show on radar reliably.

## Why Rule 5 is the most violated rule

On a pleasant day with the autopilot engaged, it is tempting to go below, read a book, or nap. Single-handers face an inherent conflict: they cannot maintain a lookout while sleeping, and they must sleep. The courts have consistently held that **the obligation under Rule 5 is absolute** — being short-handed is not a defense.

In practice, most collision cases at sea involve a failure of lookout by one or both parties. The rule is first in the steering-and-sailing section because it underpins everything else — you cannot apply Rules 6 through 18 if you have not detected the other vessel.

## Practical implementation

- **Assign a lookout** separate from the helmsman when crew is available.
- **Scan 360 degrees** every 5-10 minutes at minimum — more frequently in congested waters.
- **Use a radar alarm** set to detect targets within 6-8 miles.
- **Use an AIS alarm** to alert on CPA (closest point of approach) violations.
- At night, **protect night vision** by dimming cockpit instruments and avoiding bright lights below.
- Single-handers: use electronic alarms aggressively, and wake every 15-20 minutes on passage to scan.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rule-6-safe-speed")
            .Title("COLREGS Rule 6 — Safe Speed")
            .Subtitle("What factors define safe speed, and why 'as fast as possible' is never the answer")
            .Summary("Rule 6 requires every vessel to proceed at a safe speed at all times — a speed that allows proper and effective action to avoid collision and permits stopping within an appropriate distance. The rule lists specific factors to consider, including visibility, traffic density, vessel maneuverability, and radar limitations.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(5)
            .Visual(CodexVisualKind.Text)
            .Tags("colregs", "rule-6", "safe-speed", "navigation")
            .Related("colregs-rule-5-lookout", "colregs-rules-19-restricted-visibility")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## The rule

Rule 6 states:

*'Every vessel shall at all times proceed at a safe speed so that she can take proper and effective action to avoid collision and be stopped within a distance appropriate to the prevailing circumstances and conditions.'*

## The factors

Rule 6 lists specific factors that must be considered when determining safe speed:

### For all vessels:

- **(a)** The state of visibility (fog, rain, darkness).
- **(b)** Traffic density, including concentrations of fishing vessels.
- **(c)** The maneuverability of the vessel, with special reference to stopping distance and turning ability.
- **(d)** At night, the presence of background light (shore lights, fishing fleets).
- **(e)** The state of wind, sea, and current, and the proximity of navigational hazards.
- **(f)** The draft in relation to the available depth of water.

### For vessels with operational radar:

- **(g)** The characteristics, efficiency, and limitations of the radar equipment.
- **(h)** Any constraints imposed by the radar range scale in use.
- **(i)** The effect on radar detection of sea state, weather, and other sources of interference.
- **(j)** The possibility that small vessels, ice, and other floating objects may not be detected by radar at an adequate range.
- **(k)** The number, location, and movement of vessels detected by radar.
- **(l)** The more exact assessment of the visibility that may be possible when radar is used to determine the range of vessels or other objects in the vicinity.

## What safe speed is NOT

Safe speed is not a fixed number. It changes with conditions. A sailboat doing 7 knots in clear weather with an open horizon is at a safe speed. The same boat doing 7 knots in fog, in a shipping lane, with no radar, is not.

The rule establishes the principle that **you must be able to stop or take effective avoiding action within the distance you can detect a hazard**. In restricted visibility, this often means slowing dramatically — a concept many sailors resist.

## For sailboats specifically

Sailboats have limited ability to stop quickly and cannot maneuver with the precision of a power vessel. A sailboat under spinnaker running downwind takes much longer to stop or alter course than one close-hauled. In congested waters or restricted visibility, reducing sail is part of proceeding at safe speed.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rule-7-risk-of-collision")
            .Title("COLREGS Rule 7 — Risk of Collision")
            .Subtitle("Constant bearing, decreasing range — the geometry that means trouble")
            .Summary("Rule 7 requires every vessel to use all available means to determine if risk of collision exists. The classic test: if the compass bearing to another vessel remains constant while the range decreases, you are on a collision course. If there is any doubt, the risk shall be deemed to exist. Assumptions based on scanty information are expressly prohibited.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "rule-7", "collision", "bearing", "cbdr")
            .Related("colregs-rule-5-lookout", "colregs-rule-8-action-to-avoid-collision")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## The rule

Rule 7 states:

*'(a) Every vessel shall use all available means appropriate to the prevailing circumstances and conditions to determine if risk of collision exists. If there is any doubt such risk shall be deemed to exist.'*

*'(b) Proper use shall be made of radar equipment if fitted and operational, including long-range scanning to obtain early warning of risk of collision and radar plotting or equivalent systematic observation of detected objects.'*

*'(c) Assumptions shall not be made on the basis of scanty information, especially scanty radar information.'*

## Constant Bearing, Decreasing Range (CBDR)

The fundamental test for risk of collision is **CBDR** — if the compass bearing to another vessel does not change appreciably over time, and the range is decreasing, you are on a collision course.

### How to check

1. **By eye**: sight the other vessel over a stanchion, winch, or shroud. If its position relative to your boat's structure does not change — it stays lined up with the same stanchion — the bearing is constant.
2. **By hand bearing compass**: take bearings at regular intervals. If the bearing stays within 1-2 degrees, the risk is real.
3. **By AIS**: check the CPA (Closest Point of Approach) readout. A CPA of zero or near-zero means collision course.
4. **By radar**: plot the target's position over time. If the range is closing and the bearing is steady, CBDR is confirmed.

## The 'scanty information' clause

Rule 7(c) is aimed at a specific dangerous behavior: seeing a single radar contact and assuming it will pass clear without tracking it properly. The rule demands that you **track, plot, and confirm** — do not glance at the radar and assume. This applies equally to AIS: a single AIS target showing a CPA of 0.3 nm might be transmitting inaccurate data. Verify with a visual check or radar.

## If in doubt, act

The second sentence of Rule 7(a) is a legal presumption: if there is *any doubt* about whether risk of collision exists, you must assume it does and act accordingly under Rules 8 through 18. The standard is not certainty — it is reasonable doubt. Courts have consistently held that a master who waited for certainty waited too long.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rule-8-action-to-avoid-collision")
            .Title("COLREGS Rule 8 — Action to Avoid Collision")
            .Subtitle("Early, large, and obvious — the three qualities of proper avoiding action")
            .Summary("Rule 8 requires that any action to avoid collision shall be positive, made in ample time, and with due regard to good seamanship. Alterations of course or speed must be large enough to be readily apparent to another vessel — small, tentative changes do not satisfy the rule.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(5)
            .Visual(CodexVisualKind.Text)
            .Tags("colregs", "rule-8", "avoiding-action", "maneuvering")
            .Related("colregs-rule-7-risk-of-collision", "colregs-give-way")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## The rule

Rule 8 states, in part:

*'(a) Any action taken to avoid collision shall be taken in accordance with the Rules of this Part and shall, if the circumstances of the case admit, be positive, made in ample time and with due regard to the observance of good seamanship.'*

*'(b) Any alteration of course and/or speed to avoid collision shall, if the circumstances of the case admit, be large enough to be readily apparent to another vessel observing visually or by radar; a succession of small alterations of course and/or speed should be avoided.'*

## The three qualities

### 1. Early

Do not wait until the other vessel fills your windshield. Begin your avoiding action while there is still plenty of sea room. Early action is safer, requires a smaller course change, and is less stressful. The IMO intended this rule to prevent the dangerous game where both vessels wait and then make desperate last-second turns.

### 2. Large

A 5-degree course change is invisible to another vessel — visually or on radar. A 30-degree or 60-degree alteration is unmistakable. The rule says 'readily apparent.' In practice, this means turning boldly enough that the other vessel can see your intentions without guessing.

### 3. Obvious

The other vessel must be able to see what you are doing. Altering course to pass astern of a crossing vessel is the classic correct action — your bow swings away from them, which is visually clear. Slowing down by a knot, while technically an action, is nearly impossible for the other vessel to detect.

## The prohibition on creeping changes

Rule 8(b) specifically warns against 'a succession of small alterations.' This means: do not nibble your way out of trouble with 5 degrees here, 3 degrees there. Make one clear, decisive alteration and hold the new course until the danger is past. Multiple small changes create confusion — the other vessel cannot tell whether you are altering or just oscillating.

## Practical application for sailboats

Sailboats are slower to alter course than powerboats. Tacking or gybing takes time and may temporarily put you closer to the other vessel. The earlier you begin your avoiding action, the more options you have — including bearing off to pass astern, tacking early, or simply slowing down by easing sheets and bearing away. If the give-way vessel is not acting, Rule 17(b) allows the stand-on vessel to take action as well.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rule-9-narrow-channels")
            .Title("COLREGS Rule 9 — Narrow Channels")
            .Subtitle("Keep right, do not impede, and the sound signals for overtaking")
            .Summary("Rule 9 governs navigation in narrow channels and fairways. Vessels must keep as near to the starboard side as is safe and practicable. Vessels under 20 meters, sailing vessels, and fishing vessels must not impede the passage of a vessel that can safely navigate only within the channel. Overtaking in a narrow channel requires sound signals and assent.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "rule-9", "narrow-channel", "navigation")
            .Related("colregs-give-way", "colregs-rule-10-traffic-separation-schemes")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## The rule

Rule 9 establishes the rules for navigating in **narrow channels and fairways**. The COLREGS do not define 'narrow' — it depends on the circumstances, the size of the vessel, and the available depth.

## Keep to starboard

*'A vessel proceeding along the course of a narrow channel or fairway shall keep as near to the outer limit of the channel or fairway which lies on her starboard side as is safe and practicable.'*

This is the 'keep right' rule — it mirrors road traffic in right-hand-drive countries and applies to every vessel. The qualification 'safe and practicable' acknowledges that sometimes the deepest water is not on the starboard side, or that other hazards may require deviation.

## Do not impede

Specific vessel types must **not impede** the passage of a vessel that can navigate safely only within the channel:

- **Vessels less than 20 metres** in length.
- **Sailing vessels** (of any size).
- **Vessels engaged in fishing**.

For the recreational sailor, this is critical: your 40-foot sailboat has no right of way over a freighter in a shipping channel, regardless of whether you are under sail. The freighter cannot leave the channel; you can. Get out of the way.

## Overtaking in a narrow channel

When one vessel wishes to **overtake** another in a narrow channel, it must indicate its intention with sound signals:

- **Two prolonged blasts followed by one short blast**: 'I intend to overtake you on your starboard side.'
- **Two prolonged blasts followed by two short blasts**: 'I intend to overtake you on your port side.'

The vessel being overtaken, if in agreement, sounds **one prolonged, one short, one prolonged, one short** (the Morse code letter 'C' — Charlie). If the overtaken vessel does not agree (the channel is too narrow, there is oncoming traffic), it sounds the **danger signal**: five or more short blasts.

## Crossing a narrow channel

A vessel must **not cross a narrow channel** if doing so would impede the passage of a vessel that can safely navigate only within the channel. This means: look before you cross, and if a ship is coming, wait.

## Sound signal at a bend

A vessel nearing a bend or area of a narrow channel where other vessels may be obscured shall navigate with **particular alertness and caution** and sound **one prolonged blast**. Any vessel approaching the bend from the other side must answer with one prolonged blast.

## The sailboat's obligation

In a narrow channel, a sailboat under the COLREGS is effectively subordinate to any vessel that is constrained to the channel. Motor-sail if necessary. Stay to the edges. Monitor VHF Channel 13 (bridge-to-bridge) or the appropriate port operations frequency. Do not assume that a container ship can see you or alter course for you — in many cases, it physically cannot.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rule-10-traffic-separation-schemes")
            .Title("COLREGS Rule 10 — Traffic Separation Schemes")
            .Subtitle("The highway system of the sea — lanes, separation zones, and how to cross safely")
            .Summary("Rule 10 governs Traffic Separation Schemes (TSS) — designated shipping lanes established by the IMO in congested waterways worldwide. Vessels using a TSS must follow the traffic flow, cross lanes at right angles, and stay out of the separation zone. Sailing vessels and fishing vessels must not impede vessels following a traffic lane.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "rule-10", "tss", "traffic-separation", "shipping-lanes")
            .Related("colregs-rule-9-narrow-channels", "colregs-give-way")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## What is a TSS?

A **Traffic Separation Scheme** is a routing system established by the IMO to separate opposing streams of traffic in congested or environmentally sensitive waterways. They are marked on charts with magenta (pink) arrows indicating the direction of traffic flow in each lane, separated by a **separation zone** (a no-go area between the lanes).

Famous examples: the Dover Strait TSS (one of the busiest in the world), the San Francisco approaches, the Strait of Malacca, the Strait of Gibraltar, and the approaches to New York Harbor.

## The rules

### Using a TSS

A vessel using a traffic separation scheme shall:

- Proceed in the **appropriate traffic lane** in the general direction of traffic flow.
- **Keep clear of the separation zone** or separation line.
- Normally **join or leave a traffic lane at the termination** of the lane, or at as small an angle as practicable if joining or leaving at the side.

### Crossing a TSS

A vessel crossing a traffic lane must do so **as nearly as practicable at right angles** to the general direction of traffic flow. This minimizes the time spent in the lane and makes the crossing vessel's intentions clear to traffic following the lane.

This is counterintuitive for sailboats that cannot always hold a course perpendicular to the lane, especially when beating upwind. The rule says 'as nearly as practicable' — it does not require a motorized heading. But the intent is clear: cross quickly and cleanly.

### Do not impede

Sailing vessels, fishing vessels, and vessels less than 20 meters must **not impede the safe passage** of a power-driven vessel following a traffic lane. This is the same principle as Rule 9 for narrow channels: the ship in the lane has limited maneuverability; you do not.

### Inshore traffic zone

An **inshore traffic zone** is the area between the landward boundary of a TSS and the adjacent coast. Vessels less than 20 meters, sailing vessels, and fishing vessels may use the inshore traffic zone. Through traffic that can safely use the appropriate traffic lane should not use the inshore zone.

## Practical advice for sailboats

- **Plan your crossing** before you reach the TSS. Identify a gap in traffic using AIS and radar.
- **Cross under power** if necessary to maintain a course at right angles to the lane and to minimize time in the lane.
- **Monitor VHF Channel 16** and the appropriate port operations frequency.
- **Display proper lights and shapes** — a sailboat under engine must show a motoring cone (point down) by day and the lights of a power-driven vessel by night.
- **Do not anchor** in a TSS or in its approaches.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rules-11-18-sailing-vessels-in-sight")
            .Title("COLREGS Rules 11-18 — Vessels in Sight of One Another")
            .Subtitle("The pecking order, the crossing rules, and why overtaking always gives way")
            .Summary("Rules 11 through 18 apply when vessels are in sight of one another. Rule 12 covers sailing vessels (port tack gives way). Rule 13 makes the overtaking vessel always the give-way vessel. Rule 14 addresses head-on situations. Rule 15 covers crossing. Rule 18 establishes the hierarchy: NUC, RAM, fishing, sailing, power.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "rules-12-18", "give-way", "stand-on", "pecking-order")
            .Related("colregs-give-way", "colregs-rule-7-risk-of-collision", "the-crossing-situation-explained")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## Rule 11 — Application

Section II of Part B applies only to vessels **in sight of one another** — that is, they can see each other visually. If vessels are not in visual contact (e.g., in fog), Rule 19 applies instead.

## Rule 12 — Sailing vessels

When two sailing vessels approach each other with risk of collision:

- **Different tacks**: the vessel on **port tack** gives way to the vessel on **starboard tack**. (Port tack = wind coming over the port side.)
- **Same tack**: the **windward** vessel gives way to the **leeward** vessel.
- **Cannot determine the other's tack**: if a vessel with the wind on the port side sees another vessel to windward and cannot determine whether the other has the wind on the port or starboard side, she shall keep out of the way.

This is one of the oldest rules in seafaring — the starboard-tack boat has had right of way for centuries.

## Rule 13 — Overtaking

*'Any vessel overtaking any other shall keep out of the way of the vessel being overtaken.'*

A vessel is **overtaking** when it approaches another from a direction more than 22.5 degrees abaft the beam — that is, from behind the arc of the sternlight. The overtaking rule applies regardless of vessel type: a sailboat overtaking a powerboat must keep clear, even though sail normally has priority over power.

**Once an overtaking vessel, always an overtaking vessel**: the relationship does not change even if the overtaking vessel later draws ahead.

## Rule 14 — Head-on situation

When two power-driven vessels meet head-on or nearly head-on, each shall alter course to **starboard** so that they pass port-to-port. If there is any doubt whether the situation is head-on, assume it is and alter to starboard.

## Rule 15 — Crossing situation

When two power-driven vessels are crossing and risk of collision exists, the vessel that has the other on her **starboard side** is the give-way vessel. The old mnemonic: *'If to starboard red appear, it is your duty to keep clear.'*

## Rule 16 — Action by give-way vessel

The give-way vessel must take **early and substantial action** to keep clear.

## Rule 17 — Action by stand-on vessel

The stand-on vessel must **maintain course and speed** — but if it becomes apparent the give-way vessel is not taking appropriate action, the stand-on vessel may take action to avoid collision. If the stand-on vessel finds herself so close that collision cannot be avoided by the give-way vessel alone, the stand-on vessel **shall** take the best action to aid in avoiding collision.

## Rule 18 — Responsibilities between vessels

The hierarchy from most privileged to least:

1. **Vessel not under command (NUC)** — broken down, unable to maneuver.
2. **Vessel restricted in ability to maneuver (RAM)** — dredging, towing, laying cable, etc.
3. **Vessel constrained by her draft** — can only navigate in certain water depths.
4. **Vessel engaged in fishing** — with nets, lines, or trawls deployed.
5. **Sailing vessel** — propelled by wind alone.
6. **Power-driven vessel** — propelled by machinery.

Each vessel type keeps clear of all types above it on the list. A power-driven vessel gives way to everyone. A sailing vessel gives way to NUC, RAM, and fishing vessels.

**Important nuance on vessels constrained by draft**: Rule 18(d) uses different language for CBD vessels than for the others. It says other vessels 'shall, if the circumstances of the case admit, avoid impeding the safe passage' of a CBD vessel — which is a weaker obligation than 'shall keep out of the way.' The CBD vessel herself must also 'navigate with particular caution' (Rule 18(e)). Additionally, the CBD designation exists only in the International Rules — U.S. Inland Rules do not recognize this category.

**Critical exception**: Rule 18 does not override Rules 9 (narrow channels), 10 (TSS), or 13 (overtaking). A sailboat must not impede a ship in a narrow channel, regardless of the Rule 18 hierarchy.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-rules-19-restricted-visibility")
            .Title("COLREGS Rule 19 — Conduct in Restricted Visibility")
            .Subtitle("When you cannot see them, everything changes")
            .Summary("Rule 19 applies whenever visibility is restricted by fog, rain, snow, or any other condition. The stand-on/give-way framework of Rules 12-18 does not apply. Every vessel must proceed at safe speed, use radar, and if a close-quarters situation develops, take avoiding action. Sound signals under Rule 35 replace visual identification.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("colregs", "rule-19", "fog", "restricted-visibility", "radar")
            .Related("colregs-rule-5-lookout", "colregs-rule-6-safe-speed", "colregs-rules-32-37-sound-and-light-signals")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## When Rule 19 applies

Rule 19 applies to vessels **not in sight of one another** when navigating in or near an area of restricted visibility. 'Restricted visibility' means any condition in which visibility is reduced by fog, mist, falling snow, heavy rainstorms, sandstorms, or any similar causes (Rule 3(l)).

This is a critical distinction: **Rules 12-18 do not apply in restricted visibility.** There is no stand-on/give-way relationship when you cannot see the other vessel. Instead, Rule 19 establishes a more cautious regime.

## The requirements

### Safe speed (Rule 19(b))

Every vessel must proceed at a safe speed adapted to the circumstances and conditions of restricted visibility. A power-driven vessel must have her engines ready for immediate maneuver.

### Radar (Rule 19(c) and (d))

A vessel that detects another vessel by radar alone must determine if a close-quarters situation is developing or if risk of collision exists. If so, she must take avoiding action **in ample time**. Specific guidance:

- If possible, **avoid** altering course to port for a vessel forward of the beam.
- If possible, **avoid** altering course toward a vessel abeam or abaft the beam.

These restrictions exist because in restricted visibility, the other vessel cannot see your course change and may react unpredictably. Turning to starboard (away from the other vessel) is generally the safer action.

### Sound signal detection (Rule 19(e))

If a vessel hears a fog signal apparently forward of the beam (from another vessel she cannot see), she must reduce speed to the minimum at which she can maintain her course, or if necessary, take all way off. She must navigate with extreme caution until the danger of collision is over.

## Sound signals in restricted visibility (Rule 35)

In restricted visibility, vessels must sound fog signals:

| Vessel type | Signal | Interval |
|---|---|---|
| Power-driven vessel making way | One prolonged blast | Every 2 minutes |
| Power-driven vessel stopped | Two prolonged blasts | Every 2 minutes |
| NUC, RAM, constrained by draft, sailing, fishing, towing | One prolonged + two short blasts | Every 2 minutes |
| Vessel at anchor | Rapid bell ringing for 5 seconds | Every 1 minute |
| Vessel aground | Three distinct bell strokes + rapid ringing + three distinct strokes | Every 1 minute |

A prolonged blast is 4-6 seconds. A short blast is about 1 second.

## Practical advice

- **Slow down.** In thick fog, if you cannot see 200 meters, you should be able to stop in 200 meters.
- **Sound your fog signal.** Even on a small sailboat, a proper horn or compressed-air canister is required.
- **Use radar actively** — not just as a screen to glance at, but as a primary navigation tool with target tracking.
- **Post a lookout** forward, away from engine noise, to listen for fog signals.
- **Turn on navigation lights** even during the day in fog (Rule 20 requires lights whenever visibility warrants).
- **Call on VHF** if you detect a vessel on radar that appears to be on a collision course. Many commercial vessels monitor Channel 16 and local VTS channels.")
            .Build();

        yield return E("colregs", "lights-and-shapes")
            .Slug("colregs-rules-20-31-lights-and-shapes")
            .Title("COLREGS Rules 20-31 — Navigation Lights and Day Shapes")
            .Subtitle("What every vessel must show from sunset to sunrise, and the shapes that identify them by day")
            .Summary("Part C of the COLREGS (Rules 20-31) specifies the navigation lights every vessel must display from sunset to sunrise and in restricted visibility, plus the day shapes that identify vessel types and activities. Knowing these lights is essential for night sailing — they tell you what a vessel is, what it is doing, and which direction it is heading.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "lights", "shapes", "night-sailing", "navigation")
            .Anchors("hull:monohull", "hull:catamaran")
            .Related("colregs-give-way", "reading-vessel-lights-at-night")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Citation("Chapman Piloting & Seamanship", "Chapman", 2017)
            .Body(
@"## Rule 20 — When lights must be shown

Navigation lights must be displayed from **sunset to sunrise** and during **restricted visibility**. During these times, no other lights that might be confused with the prescribed lights shall be exhibited. The rule also requires lights during the day if visibility warrants it.

## Basic light types

| Light | Color | Arc | Purpose |
|---|---|---|---|
| Masthead light | White | 225 degrees (ahead) | Shows a power-driven vessel underway |
| Sidelights | Red (port), Green (starboard) | 112.5 degrees each | Show which side of the vessel you are seeing |
| Sternlight | White | 135 degrees (astern) | Shows the vessel from behind |
| All-round light | White/Red/Green | 360 degrees | Status indicators (anchored, NUC, RAM, etc.) |
| Towing light | Yellow | 135 degrees (astern) | Identifies a towing vessel |

## Common vessel light configurations

### Power-driven vessel underway (Rule 23)

- One or two **masthead lights** (white, 225 degrees) — one required, two if over 50m.
- **Sidelights** (red port, green starboard).
- **Sternlight** (white, astern).

### Sailing vessel underway (Rule 25)

- **Sidelights** and **sternlight** only — no masthead light. The absence of a masthead light is what tells you it is a sailing vessel.
- Vessels under 20m may combine sidelights and sternlight in a single **tricolor** light at the masthead.
- Optional: two all-round lights at the masthead (red over green) — visible from all directions, identifying the vessel as under sail.

**Critical**: a sailing vessel using its engine is a power-driven vessel and **must** show a masthead light (and by day, a cone apex downward).

### Vessel at anchor (Rule 30)

- One **all-round white light** forward (two if over 50m — forward and aft).
- Vessels under 50m may show a single all-round white light where best seen.

### Vessel not under command (Rule 27)

- Two **all-round red lights** in a vertical line where best seen.
- By day: two black balls in a vertical line.

### Vessel restricted in ability to maneuver (Rule 27)

- Three all-round lights in a vertical line: **red, white, red** (top to bottom).
- By day: ball, diamond, ball in a vertical line.

### Vessel engaged in fishing (Rule 26)

- **Trawling**: green over white all-round lights.
- **Other fishing** (nets, lines): red over white all-round lights.
- By day: two cones apex together (a shape like an hourglass).

### Vessel constrained by draft (Rule 28)

- Three **all-round red lights** in a vertical line.
- By day: a cylinder.

## Visibility ranges (Rule 22)

Lights must be visible at minimum distances based on vessel length:

- Vessels 50m+: masthead light 6 nm, sidelights 3 nm, sternlight 3 nm, towing light 3 nm, all-round 3 nm.
- Vessels 12-50m: masthead light 5 nm (3 nm if under 20m), sidelights 2 nm, sternlight 2 nm, towing light 2 nm, all-round 2 nm.
- Vessels under 12m: masthead light 2 nm, sidelights 1 nm, sternlight 2 nm, towing light 2 nm, all-round 2 nm.

## Day shapes

Day shapes are black geometric forms hoisted where best visible:

- **Ball**: anchored.
- **Cone (apex down)**: under power and sail (motor-sailing).
- **Diamond**: towing or being towed.
- **Two balls**: not under command.
- **Ball-diamond-ball**: restricted in ability to maneuver.
- **Cylinder**: constrained by draft.")
            .Build();

        yield return E("colregs", "lights-and-shapes")
            .Slug("colregs-rules-32-37-sound-and-light-signals")
            .Title("COLREGS Rules 32-37 — Sound and Light Signals")
            .Subtitle("Short blasts, prolonged blasts, and the danger signal everyone should recognize")
            .Summary("Part D of the COLREGS defines the sound and light signals used for maneuvering, warning, and restricted-visibility communication. A short blast is about one second; a prolonged blast is four to six seconds. The most important signal to recognize: five or more short rapid blasts means danger or doubt.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("colregs", "sound-signals", "whistle", "maneuvering-signals")
            .Related("colregs-rules-19-restricted-visibility", "colregs-rules-20-31-lights-and-shapes")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Body(
@"## Rule 32 — Definitions

- **Whistle**: any sound signaling appliance capable of producing the prescribed blasts.
- **Short blast**: about **one second** duration.
- **Prolonged blast**: **four to six seconds** duration.

## Rule 34 — Maneuvering and warning signals

### Signals for vessels in sight of one another

When power-driven vessels are in sight of one another and maneuvering:

| Signal | Meaning |
|---|---|
| One short blast | I am altering my course to **starboard** |
| Two short blasts | I am altering my course to **port** |
| Three short blasts | I am operating **astern propulsion** |

These signals indicate what the vessel **is doing**, not what it intends to do. Each course change is accompanied by the appropriate signal.

### Overtaking signals in a narrow channel (Rule 34(c))

| Signal | Meaning |
|---|---|
| Two prolonged + one short | I intend to overtake on your **starboard side** |
| Two prolonged + two short | I intend to overtake on your **port side** |
| One prolonged + one short + one prolonged + one short | Agreement from the overtaken vessel |

### The danger signal (Rule 34(d))

**Five or more short and rapid blasts** on the whistle: this is the **doubt/danger signal**. It means 'I am doubtful whether you are taking sufficient action to avoid collision' or 'I cannot understand your intentions or actions.'

Any vessel may supplement the whistle signal with a **light signal** of five or more short and rapid flashes.

**This is the most important sound signal to recognize.** If you hear five short blasts, someone is alarmed about a collision risk and you must immediately assess the situation.

## Rule 35 — Sound signals in restricted visibility

When visibility is restricted, vessels must sound fog signals at regular intervals:

| Vessel status | Signal | Interval |
|---|---|---|
| Power vessel making way | One prolonged blast | Every 2 minutes |
| Power vessel underway but stopped | Two prolonged blasts | Every 2 minutes |
| NUC / RAM / constrained by draft / sailing / fishing / towing | One prolonged + two short | Every 2 minutes |
| Vessel at anchor (under 100m) | Rapid bell ringing for 5 seconds | Every 1 minute |
| Vessel at anchor (100m+) | Bell forward + gong aft | Every 1 minute |
| Vessel aground | Three bell strokes + rapid ringing + three bell strokes | Every 1 minute |
| Vessel towed (if manned) | One prolonged + three short | Every 2 minutes |

## Rule 36 — Signals to attract attention

Any vessel may make light or sound signals to attract the attention of another vessel, provided the signal cannot be mistaken for any signal authorized by the Rules or for any aid to navigation.

## Rule 37 — Distress signals

Distress signals are listed in Annex IV. They include: firing a gun, continuous sounding of a fog signal apparatus, SOS by any means, Mayday by radiotelephone, orange smoke, flames on the vessel, red rocket parachute flares, and the international signal flags NC.

## Equipment requirements for sailboats

Every vessel must carry a means of making an efficient sound signal. For boats under 12 meters, this can be any means of making an efficient sound signal — a compressed-air horn, a whistle, or a manual foghorn. For boats 12 meters and over, a whistle (audible for 0.5 nm) and a bell are required. For boats 100 meters and over, a whistle, bell, and gong.")
            .Build();

        yield return E("colregs", "lights-and-shapes")
            .Slug("reading-vessel-lights-at-night")
            .Title("Reading Vessel Lights at Night")
            .Subtitle("The practical skill of identifying what you see in the dark")
            .Summary("At night, the only information you have about another vessel is its lights. Learning to read them quickly — what type of vessel, what direction it is heading, what it is doing — is one of the most important safety skills in sailing. A few mnemonics and a systematic approach make the task manageable.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "lights", "night-sailing", "identification")
            .Related("colregs-rules-20-31-lights-and-shapes", "colregs-give-way")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Citation("Learn the Nautical Rules of the Road", "Paul Boissier", 2017)
            .Body(
@"## The systematic approach

When you see lights at night, ask four questions in order:

### 1. What color lights do I see?

- **White only**: could be a vessel at anchor (all-round white), a vessel heading away (sternlight), or a distant vessel whose colored lights are not yet visible.
- **Red and/or green**: a vessel showing sidelights — you are seeing it from ahead or from the side.
- **Red over green**: a sailing vessel showing optional all-round lights.
- **Red over red**: a vessel not under command.
- **Red, white, red**: a vessel restricted in ability to maneuver.
- **Green over white**: a trawler.

### 2. Can I see a masthead light (white, above the sidelights)?

- **Masthead light present**: power-driven vessel (or a sailing vessel using its engine).
- **No masthead light, but sidelights visible**: sailing vessel.
- **Two masthead lights, one higher than the other**: power-driven vessel over 50 meters — this tells you which end is the bow (the forward masthead light is lower).

### 3. Which sidelight(s) can I see?

- **Green only**: you are on the vessel's starboard side — it is crossing from your left to your right. If power-to-power crossing, **you are the give-way vessel** (starboard red = you give way; but you see green, meaning the other vessel's starboard side faces you, and you are on its starboard side — apply Rule 15).
- **Red only**: you are on the vessel's port side — it is crossing from your right to your left. You are the stand-on vessel in a power-to-power crossing.
- **Both red and green**: the vessel is heading roughly toward you — head-on or nearly head-on.

### 4. Is the bearing changing?

Apply Rule 7: if the bearing is constant and the lights are getting brighter (range decreasing), you are on a collision course.

## Key mnemonics

### 'Is there any red port left?'
Red = port side. (Port wine is red.)

### 'If to starboard red appear, it is your duty to keep clear'
If you see the red sidelight on your starboard bow, the other vessel is crossing and you are the give-way vessel.

### 'Green to green, red to red — perfect safety, go ahead'
In a head-on situation, both vessels alter to starboard, passing port-to-port: you see green, they see green.

### 'Red over red, the captain is dead'
Two red all-round lights: vessel not under command.

### 'Red over green, sailing machine'
Optional sailing lights: red over green at the masthead.

### 'White over red, pilot ahead'
Pilot vessel: white over red all-round lights.

### 'Green over white, trawling tonight'
Trawler: green over white all-round lights.

## Common mistakes

- **Confusing a distant masthead light with a star.** Stars twinkle; masthead lights do not. Stars do not change bearing relative to the horizon.
- **Failing to detect a sailing vessel.** Sailing vessels have no masthead light — they are the dimmest targets on the water. Look hard.
- **Assuming one white light is a vessel moving away.** It could be an anchored vessel, a small vessel showing only a single white light (permitted under 7 meters), or a distant vessel whose sidelights are below your visual horizon.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("the-crossing-situation-explained")
            .Title("The Crossing Situation — A Walkthrough")
            .Subtitle("Step by step through the most common collision scenario at sea")
            .Summary("The crossing situation — two vessels converging at an angle where neither is overtaking and neither is head-on — is the most common close-quarters scenario at sea. Rule 15 assigns the give-way role to the vessel with the other on her starboard side. This entry walks through the geometry, the decision points, and the actions required.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "crossing", "give-way", "scenario")
            .Related("colregs-give-way", "colregs-rules-11-18-sailing-vessels-in-sight", "colregs-rule-7-risk-of-collision")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Citation("A Seaman's Guide to the Rule of the Road", "Morgan's Technical Books", 2018)
            .Body(
@"## Setting the scene

Two power-driven vessels, Vessel A and Vessel B, are approaching each other. Their courses converge at roughly 90 degrees. Neither is overtaking the other (neither is approaching from more than 22.5 degrees abaft the other's beam). Neither is head-on (they are not meeting on reciprocal or near-reciprocal courses). This is a **crossing situation** under Rule 15.

## Step 1: Detect and identify (Rules 5 and 7)

Vessel A spots Vessel B on her starboard bow. The compass bearing to Vessel B is approximately constant. The range is decreasing. **CBDR is confirmed** — risk of collision exists.

Vessel A can see Vessel B's **red** sidelight and a masthead light — confirming it is a power-driven vessel showing its port side.

## Step 2: Determine roles (Rule 15)

Rule 15: *'When two power-driven vessels are crossing so as to involve risk of collision, the vessel which has the other on her own starboard side shall keep out of the way.'*

Vessel A has Vessel B on her **starboard side**. Therefore, **Vessel A is the give-way vessel**. Vessel B is the stand-on vessel.

The mnemonic works: Vessel A sees **red** to starboard — 'If to starboard red appear, it is your duty to keep clear.'

## Step 3: Give-way vessel acts (Rules 8 and 16)

Vessel A must take **early and substantial action** to keep well clear. The preferred actions:

- **Alter course to starboard** — pass astern of Vessel B. This is the textbook maneuver. It is visible, intuitive, and increases the CPA.
- **Slow down or stop** — reduces the rate of convergence, but the other vessel may not detect this change.
- **Alter course to starboard AND slow down** — the belt-and-braces approach.

What Vessel A must NOT do: alter course to port (which would cut across Vessel B's bow), make small timid course changes, or do nothing and hope Vessel B alters.

## Step 4: Stand-on vessel holds (Rule 17)

Vessel B must **maintain course and speed**. Changing course or speed when you are the stand-on vessel confuses the give-way vessel — it may turn the wrong way.

### But what if the give-way vessel does nothing?

Rule 17(a)(ii): if it becomes apparent that the give-way vessel is not taking appropriate action, the stand-on vessel **may** take action to avoid collision.

Rule 17(b): when the stand-on vessel finds herself so close that collision cannot be avoided by the give-way vessel alone, the stand-on vessel **shall** take whatever action will best help avoid collision.

In the crossing situation, the stand-on vessel should **avoid turning to port** — because the give-way vessel is on the starboard side and may also turn to starboard, resulting in both vessels turning into each other.

## Step 5: Resume course

Once the danger has passed — the vessels are past each other with increasing CPA — Vessel A resumes her original course.

## Sailing vessel crossing a power vessel

If Vessel A is a sailing vessel and Vessel B is a power-driven vessel (not in a narrow channel or TSS), Rule 18 gives the sailing vessel priority and the power vessel is the give-way vessel. But the sailing vessel must still maintain a lookout, assess risk of collision, and be prepared to take action under Rule 17 if the power vessel does not give way.

## The critical takeaway

In any crossing situation, the answer to 'who gives way?' is always: **the vessel with the other on its starboard side**. Detect early. Act early. Act boldly. Pass astern.")
            .Build();

        // End of entries
    }

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm Term(string slug, string term, string shortDef,
            string? pron = null, GlossaryRarity rarity = GlossaryRarity.Common,
            string? pillar = null, string? linkedEntry = null, params string[] aliases)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug).Term(term).ShortDef(shortDef).Rarity(rarity);
            if (pron is not null) b.Pronunciation(pron);
            if (pillar is not null) b.Pillar(pillar);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // ANATOMY glossary (22 terms)
        yield return Term("gooseneck", "Gooseneck", "The universal joint fitting that connects the boom to the mast, allowing the boom to swing horizontally and vertically.", pillar: "boat-anatomy");
        yield return Term("boom-vang", "Boom Vang", "A tackle or hydraulic cylinder running from the boom to the base of the mast that prevents the boom from lifting, controlling sail twist.", pillar: "boat-anatomy", linkedEntry: "sail-trim-upwind", aliases: new[] { "kicking strap", "kicker", "rod kicker" });
        yield return Term("cunningham", "Cunningham", "A control line attached to a cringle above the tack of the mainsail, used to tension the luff and move the draft forward.", pillar: "boat-anatomy", linkedEntry: "sail-trim-upwind");
        yield return Term("outhaul", "Outhaul", "A line that tensions the foot of the mainsail by pulling the clew toward the end of the boom, flattening the lower section of the sail.", pillar: "boat-anatomy", linkedEntry: "sail-trim-upwind");
        yield return Term("boomkin", "Boomkin", "A short spar projecting aft from the transom, used to anchor the backstay or the sheet of a mizzen sail.", pron: "BUM-kin", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", aliases: new[] { "bumpkin" });
        yield return Term("traveler-bar", "Traveler", "A track mounted athwartships in the cockpit on which the mainsheet block slides, allowing the angle of the mainsheet to be adjusted without altering sheet tension.", pillar: "boat-anatomy", linkedEntry: "sail-trim-upwind", aliases: new[] { "traveller" });
        yield return Term("spinnaker-pole", "Spinnaker Pole", "A horizontal spar used to hold the tack (windward clew) of a symmetric spinnaker away from the mast and out to windward.", pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");
        yield return Term("whisker-pole", "Whisker Pole", "A lightweight pole used to hold out a jib or genoa when sailing downwind, preventing the sail from collapsing.", pillar: "boat-anatomy");
        yield return Term("spreaders-term", "Spreaders", "Horizontal struts attached to the mast that push the shrouds outward, improving the angle at which the shrouds support the mast.", pillar: "boat-anatomy", linkedEntry: "rigging-inspection-and-replacement", aliases: new[] { "crosstrees" });
        yield return Term("mast-step", "Mast Step", "The fitting on the keel or deck where the base (heel) of the mast sits and is secured.", pillar: "boat-anatomy");
        yield return Term("partners", "Partners", "The reinforced opening in the deck through which the mast passes on a keel-stepped mast.", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");
        yield return Term("chainplate-term", "Chainplate", "A metal plate bolted to the hull or bulkhead to which the shrouds and stays are attached via turnbuckles.", pillar: "boat-anatomy", linkedEntry: "rigging-inspection-and-replacement");
        yield return Term("stemhead", "Stemhead", "The fitting at the very top of the bow where the forestay and anchor roller are mounted.", pillar: "boat-anatomy");
        yield return Term("bowsprit-term", "Bowsprit", "A spar projecting forward from the bow, used to extend the base of the foretriangle and allow larger or additional headsails.", pillar: "boat-anatomy");
        yield return Term("pulpit-term", "Pulpit", "A stainless steel rail at the bow that provides a safe handhold and mounting point for navigation lights.", pillar: "boat-anatomy");
        yield return Term("pushpit", "Pushpit", "A stainless steel rail at the stern, analogous to the bow pulpit.", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", aliases: new[] { "stern rail" });
        yield return Term("lifeline-stanchion", "Lifeline Stanchion", "A vertical post supporting the lifelines (safety wires) that run around the perimeter of the deck.", pillar: "boat-anatomy");
        yield return Term("genoa-track", "Genoa Track", "A track on the side deck to which the genoa sheet lead block is attached, allowing fore-and-aft adjustment of the sheet angle.", pillar: "boat-anatomy", linkedEntry: "sail-trim-upwind", aliases: new[] { "jib track" });
        yield return Term("barberhauler", "Barberhauler", "A line that pulls the jib or genoa sheet lead outboard (or inboard), adjusting the sheeting angle without moving the car on the track.", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");
        yield return Term("fiddle-block", "Fiddle Block", "A block with two sheaves of different sizes arranged one above the other in the same frame, used for multi-part purchases.", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy");
        yield return Term("turning-block", "Turning Block", "A block mounted to the deck that redirects a line from a horizontal to a vertical (or other) direction.", pillar: "boat-anatomy");
        yield return Term("mainsheet-purchase", "Mainsheet", "The line (and its associated block-and-tackle system) that controls the angle of the boom and mainsail to the wind.", pillar: "boat-anatomy", linkedEntry: "sail-trim-upwind");

        // SYSTEMS glossary (26 terms)
        yield return Term("dripless-seal", "Dripless Seal", "A mechanical shaft seal (such as a PSS or PYI) that replaces the traditional stuffing box, providing a watertight seal around the propeller shaft without dripping.", pillar: "boat-systems");
        yield return Term("stuffing-box", "Stuffing Box", "A traditional shaft seal using compressed packing material (flax, Teflon) around the propeller shaft; adjusted to allow a slow drip for lubrication.", pillar: "boat-systems", linkedEntry: "marine-diesel-engines-basics");
        yield return Term("cutless-bearing", "Cutless Bearing", "A water-lubricated rubber bearing in the stern tube that supports the propeller shaft; the name is a trademark of Duramax.", pron: "CUT-less", pillar: "boat-systems");
        yield return Term("impeller-term", "Impeller", "A rubber or neoprene vaned wheel inside the raw-water pump that draws seawater through the cooling system; the single most common point of failure on a marine diesel.", pillar: "boat-systems", linkedEntry: "marine-diesel-engines-basics");
        yield return Term("heat-exchanger-term", "Heat Exchanger", "A device that transfers heat from the engine's freshwater coolant circuit to raw seawater, which is then discharged overboard; similar in principle to a car radiator.", pillar: "boat-systems", linkedEntry: "marine-diesel-engines-basics");
        yield return Term("raw-water", "Raw Water", "Untreated seawater drawn through a seacock and used for engine cooling, toilet flushing, and washdown.", pillar: "boat-systems", linkedEntry: "marine-diesel-engines-basics");
        yield return Term("expansion-tank", "Expansion Tank", "A small tank in the freshwater cooling circuit that accommodates coolant expansion as the engine heats up.", pillar: "boat-systems");
        yield return Term("primary-fuel-filter", "Primary Filter", "The first-stage fuel filter between the tank and the engine, typically a Racor with a water-separating bowl.", pillar: "boat-systems", linkedEntry: "fuel-systems-and-contamination", aliases: new[] { "Racor" });
        yield return Term("secondary-fuel-filter", "Secondary Filter", "The fine-mesh fuel filter mounted on the engine, downstream of the primary filter, providing final filtration before the injection pump.", pillar: "boat-systems", linkedEntry: "fuel-systems-and-contamination");
        yield return Term("lift-pump", "Lift Pump", "A low-pressure pump that draws fuel from the tank through the primary filter and delivers it to the injection pump.", rarity: GlossaryRarity.Uncommon, pillar: "boat-systems");
        yield return Term("injection-pump", "Injection Pump", "A high-pressure pump that delivers precisely metered fuel to the engine's injectors at the correct timing.", pillar: "boat-systems", linkedEntry: "fuel-systems-and-contamination");
        yield return Term("injector-term", "Injector", "A precision nozzle that sprays atomized fuel into the combustion chamber at high pressure.", pillar: "boat-systems");
        yield return Term("house-bank", "House Bank", "The battery bank that powers all electrical loads except the engine starter motor.", pillar: "boat-systems", linkedEntry: "marine-electrical-12v-24v");
        yield return Term("starter-bank", "Starter Bank", "A dedicated battery reserved solely for cranking the engine, kept isolated from house loads.", pillar: "boat-systems", linkedEntry: "marine-electrical-12v-24v", aliases: new[] { "start battery" });
        yield return Term("inverter-term", "Inverter", "A device that converts DC battery power (12V or 24V) to AC power (120V or 240V) for running household appliances aboard.", pillar: "boat-systems", linkedEntry: "marine-electrical-12v-24v");
        yield return Term("battery-charger", "Battery Charger", "A device that converts shore AC power to DC for charging the boat's batteries; modern units are multi-stage (bulk, absorption, float).", pillar: "boat-systems", linkedEntry: "alternators-solar-wind-hydro-charging");
        yield return Term("battery-monitor", "Battery Monitor", "An instrument that tracks battery state of charge, current flow, and time remaining by measuring current through a shunt.", pillar: "boat-systems", linkedEntry: "marine-electrical-12v-24v");
        yield return Term("shunt-term", "Shunt", "A precision low-resistance resistor installed in the battery's negative cable that allows a battery monitor to measure current flow.", rarity: GlossaryRarity.Uncommon, pillar: "boat-systems");
        yield return Term("galvanic-isolator", "Galvanic Isolator", "A device installed in the shore-power ground wire that blocks low-voltage galvanic currents while still providing safety grounding.", pillar: "boat-systems", linkedEntry: "anti-fouling-paint-and-osmosis");
        yield return Term("bonding-system", "Bonding System", "A network of green wires connecting all underwater metal fittings to a common bus bar, equalizing electrical potential to reduce galvanic corrosion.", pillar: "boat-systems");
        yield return Term("zinc-anode", "Zinc Anode", "A sacrificial piece of zinc attached to underwater metal fittings; it corrodes preferentially, protecting the more noble metals (bronze, stainless) from galvanic attack.", pillar: "boat-systems", linkedEntry: "anti-fouling-paint-and-osmosis", aliases: new[] { "sacrificial anode" });
        yield return Term("bow-thruster", "Bow Thruster", "A transverse propeller mounted in a tunnel through the bow, used for close-quarters maneuvering.", pillar: "boat-systems");
        yield return Term("stern-thruster", "Stern Thruster", "A transverse propeller in the stern, used with or instead of a bow thruster for docking.", rarity: GlossaryRarity.Uncommon, pillar: "boat-systems");
        yield return Term("ac-inlet", "AC Inlet", "The deck-mounted receptacle where shore power cable connects to the boat's AC electrical system.", pillar: "boat-systems", aliases: new[] { "shore power inlet" });
        yield return Term("seacock-term", "Seacock", "A valve fitted where a pipe passes through the hull below the waterline, allowing the through-hull to be opened or closed.", pillar: "boat-systems");
        yield return Term("governor-term", "Governor", "A mechanical or electronic device on a diesel engine that regulates engine speed by controlling fuel delivery.", rarity: GlossaryRarity.Uncommon, pillar: "boat-systems");

        // COLREGS glossary (23 terms)
        yield return Term("overtaking-term", "Overtaking", "Approaching another vessel from a direction more than 22.5 degrees abaft the beam — from within the arc of the sternlight.", pillar: "colregs", linkedEntry: "colregs-rules-11-18-sailing-vessels-in-sight");
        yield return Term("head-on-term", "Head-on situation", "Two vessels approaching on reciprocal or near-reciprocal courses so that each sees both sidelights of the other.", pillar: "colregs", linkedEntry: "colregs-rules-11-18-sailing-vessels-in-sight");
        yield return Term("crossing-term", "Crossing situation", "Two vessels converging at an angle that is neither head-on nor overtaking, creating risk of collision.", pillar: "colregs", linkedEntry: "the-crossing-situation-explained");
        yield return Term("in-sight-term", "In sight of one another", "A COLREGS condition meaning vessels can see each other visually; Rules 12-18 apply only when vessels are in sight.", pillar: "colregs");
        yield return Term("restricted-visibility-term", "Restricted visibility", "Any condition in which visibility is reduced by fog, mist, rain, snow, or similar cause; Rule 19 applies.", pillar: "colregs", linkedEntry: "colregs-rules-19-restricted-visibility");
        yield return Term("power-driven-vessel", "Power-driven vessel", "Any vessel propelled by machinery, including a sailing vessel using its engine.", pillar: "colregs", linkedEntry: "colregs-rules-11-18-sailing-vessels-in-sight");
        yield return Term("sailing-vessel-colregs", "Sailing vessel (COLREGS)", "A vessel under sail only, with no engine engaged; if the engine is running, she is a power-driven vessel.", pillar: "colregs", linkedEntry: "colregs-rules-11-18-sailing-vessels-in-sight");
        yield return Term("nuc-term", "Vessel not under command", "A vessel unable to maneuver as required by the Rules due to exceptional circumstances (e.g., engine failure, steering loss).", pron: "N-U-C", pillar: "colregs", linkedEntry: "colregs-rules-20-31-lights-and-shapes", aliases: new[] { "NUC" });
        yield return Term("ram-term", "Vessel restricted in ability to maneuver", "A vessel whose work (dredging, towing, laying cable) restricts her ability to maneuver as required by the Rules.", pron: "R-A-M", pillar: "colregs", linkedEntry: "colregs-rules-20-31-lights-and-shapes", aliases: new[] { "RAM" });
        yield return Term("constrained-by-draft", "Vessel constrained by draft", "A power-driven vessel that, because of her draft in relation to the available depth, is severely limited in her ability to deviate from her course.", pillar: "colregs");
        yield return Term("fishing-vessel-colregs", "Vessel engaged in fishing", "A vessel fishing with nets, lines, trawls, or other apparatus that restricts maneuverability; does not include trolling or angling.", pillar: "colregs");
        yield return Term("maneuvering-signal", "Maneuvering signal", "A sound or light signal indicating a course or speed change, used when vessels are in sight of one another.", pillar: "colregs", linkedEntry: "colregs-rules-32-37-sound-and-light-signals", aliases: new[] { "whistle signal" });
        yield return Term("short-blast", "Short blast", "A whistle blast of about one second duration.", pillar: "colregs", linkedEntry: "colregs-rules-32-37-sound-and-light-signals");
        yield return Term("prolonged-blast", "Prolonged blast", "A whistle blast of four to six seconds duration.", pillar: "colregs", linkedEntry: "colregs-rules-32-37-sound-and-light-signals");
        yield return Term("tss-term", "Traffic Separation Scheme", "An IMO-designated routing system with one-way traffic lanes separated by a zone or line, used in congested waterways.", pillar: "colregs", linkedEntry: "colregs-rule-10-traffic-separation-schemes", aliases: new[] { "TSS" });
        yield return Term("inshore-traffic-zone", "Inshore Traffic Zone", "The area between the landward boundary of a traffic separation scheme and the adjacent coast.", rarity: GlossaryRarity.Uncommon, pillar: "colregs", linkedEntry: "colregs-rule-10-traffic-separation-schemes");
        yield return Term("narrow-channel-term", "Narrow channel", "A waterway narrow enough that vessels proceeding along it must navigate with special care under Rule 9.", pillar: "colregs", linkedEntry: "colregs-rule-9-narrow-channels");
        yield return Term("all-round-light", "All-round light", "A light showing an unbroken 360-degree arc of visibility.", pillar: "colregs", linkedEntry: "colregs-rules-20-31-lights-and-shapes");
        yield return Term("sidelights-term", "Sidelights", "A red light on the port side and a green light on the starboard side, each showing over an arc of 112.5 degrees.", pillar: "colregs", linkedEntry: "colregs-rules-20-31-lights-and-shapes");
        yield return Term("sternlight-term", "Sternlight", "A white light placed at the stern showing over an arc of 135 degrees, centered on dead astern.", pillar: "colregs", linkedEntry: "colregs-rules-20-31-lights-and-shapes");
        yield return Term("masthead-light-term", "Masthead light", "A white light over the fore-and-aft centerline showing over an arc of 225 degrees, from dead ahead to 22.5 degrees abaft the beam on each side.", pillar: "colregs", linkedEntry: "reading-vessel-lights-at-night");
        yield return Term("towing-light-term", "Towing light", "A yellow light with the same characteristics as the sternlight, placed above the sternlight on a vessel engaged in towing.", pillar: "colregs", linkedEntry: "reading-vessel-lights-at-night");
        yield return Term("danger-signal", "Danger signal", "Five or more short and rapid blasts on the whistle, indicating doubt about another vessel's intentions or actions.", pillar: "colregs", linkedEntry: "colregs-rules-32-37-sound-and-light-signals");
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // Quiz 1: COLREGS Comprehensive
        yield return new QuizSeedStub
        {
            Slug = "colregs-comprehensive-quiz",
            Title = "COLREGS Comprehensive — Rules, Lights, and Situations",
            Description = "A comprehensive quiz covering give-way/stand-on rules, vessel lights, sound signals, and crossing situations.",
            TargetEntrySlug = "colregs-rules-11-18-sailing-vessels-in-sight",
            QuestionsPerAttempt = 8,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Under Rule 13, when does the overtaking rule apply?",
                    Choices = new() { "Only between power vessels", "Only when the overtaken vessel is in a narrow channel", "Whenever any vessel approaches another from more than 22.5 degrees abaft the beam", "Only during daylight hours" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Rule 13 applies to ALL vessels overtaking ANY other vessel — the overtaking vessel must always keep clear, regardless of vessel type."
                },
                new() {
                    Prompt = "In a crossing situation between two power vessels, which is the give-way vessel?",
                    Choices = new() { "The faster vessel", "The larger vessel", "The vessel with the other on her starboard side", "The vessel with the other on her port side" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Rule 15: the vessel that has the other on her starboard side is the give-way vessel."
                },
                new() {
                    Prompt = "At night you see two all-round red lights in a vertical line. What type of vessel is this?",
                    Choices = new() { "Vessel at anchor", "Vessel engaged in fishing", "Vessel not under command", "Pilot vessel" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Two all-round red lights in a vertical line indicate a vessel not under command (Rule 27)."
                },
                new() {
                    Prompt = "You see sidelights (red and green) but NO white masthead light. What are you looking at?",
                    Choices = new() { "A power-driven vessel", "A sailing vessel", "A vessel at anchor", "A trawler" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A sailing vessel underway shows sidelights and sternlight but no masthead light (Rule 25)."
                },
                new() {
                    Prompt = "What does five or more short and rapid blasts on the whistle mean?",
                    Choices = new() { "I am altering to starboard", "I am backing up", "Danger — I doubt your intentions or actions", "I am anchoring" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The danger/doubt signal (Rule 34(d)) is five or more short and rapid blasts."
                },
                new() {
                    Prompt = "Under Rule 18, which vessel type has the LEAST priority (must give way to all others)?",
                    Choices = new() { "Vessel engaged in fishing", "Sailing vessel", "Power-driven vessel", "Vessel constrained by draft" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Rule 18 hierarchy places power-driven vessels at the bottom — they must keep clear of fishing, sailing, RAM, NUC, and draft-constrained vessels."
                },
                new() {
                    Prompt = "In restricted visibility (fog), which set of rules governs vessel conduct?",
                    Choices = new() { "Rules 12-18 (vessels in sight)", "Rule 19 (restricted visibility)", "Rules 20-31 (lights and shapes)", "No specific rules apply" },
                    CorrectChoiceIndex = 1,
                    Explanation = "When vessels are not in sight of one another in restricted visibility, Rule 19 applies — NOT Rules 12-18."
                },
                new() {
                    Prompt = "A sailing vessel must not impede the passage of a larger vessel in which situation?",
                    Choices = new() { "Open ocean crossing", "When anchored", "In a narrow channel or traffic separation scheme", "Never — sail always has priority" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Rules 9 and 10 require sailing vessels to not impede vessels that can safely navigate only within a narrow channel or TSS."
                },
            }
        };

        // Quiz 2: Engine Troubleshooting
        yield return new QuizSeedStub
        {
            Slug = "engine-troubleshooting-quiz",
            Title = "Marine Diesel Engine Troubleshooting",
            Description = "Test your knowledge of marine diesel maintenance, common failures, and fuel system care.",
            TargetEntrySlug = "marine-diesel-engines-basics",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the single most common failure point on a marine diesel engine?",
                    Choices = new() { "Head gasket", "Raw-water pump impeller", "Gearbox seal", "Starter motor" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The raw-water pump impeller is the #1 service call for marine diesel engines. Carry at least two spares."
                },
                new() {
                    Prompt = "What is 'diesel bug'?",
                    Choices = new() { "An insect that breeds in engine compartments", "Bacteria and fungi that grow at the water-fuel interface in diesel tanks", "A software error in electronic engine management", "Corrosion of the fuel injectors" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Diesel bug is biological growth (bacteria, fungi) that thrives where water meets diesel fuel, producing filter-clogging slime."
                },
                new() {
                    Prompt = "A corroded exhaust elbow can cause what catastrophic failure?",
                    Choices = new() { "Battery overcharge", "Mast failure", "Water entering the engine cylinders (hydrolocking)", "Loss of steering" },
                    CorrectChoiceIndex = 2,
                    Explanation = "A corroded exhaust elbow allows cooling water to flow back into the engine cylinders, causing hydrolock that can destroy the engine."
                },
                new() {
                    Prompt = "What does a Racor filter primarily do?",
                    Choices = new() { "Filters engine oil", "Separates water from fuel and filters particulates", "Cleans the raw-water intake", "Filters the exhaust gases" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A Racor is a primary fuel filter/water separator — it removes water and particulates from diesel before they reach the engine."
                },
                new() {
                    Prompt = "What is the known weakness of Volvo Penta D1/D2 series engines?",
                    Choices = new() { "Weak pistons", "The MDI (Marine Diagnostic Interface) electronic module fails after 7-12 years", "Gearbox seals always leak", "They overheat in warm climates" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Volvo Penta MDI module is prone to age-related failure after 7-12 years, regardless of engine hours."
                },
                new() {
                    Prompt = "After changing a fuel filter, what must you do before the engine will start?",
                    Choices = new() { "Replace the impeller", "Bleed the fuel system to remove air", "Drain the oil", "Adjust the governor" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Air in the fuel lines after a filter change prevents the engine from starting. Bleeding removes the air and restores fuel flow."
                },
            }
        };

        // Quiz 3: Rig Type Identification
        yield return new QuizSeedStub
        {
            Slug = "rig-type-identification-quiz",
            Title = "Rig Type Identification — Sloop, Cutter, Ketch, and Yawl",
            Description = "Can you identify rig types from their descriptions? Test your knowledge of sloops, cutters, ketches, yawls, and gaff rigs.",
            TargetEntrySlug = "cutter-rig-explained",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "A boat has one mast and TWO headsails on separate stays. What rig type is it?",
                    Choices = new() { "Sloop", "Cutter", "Ketch", "Yawl" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A cutter has one mast with two headsails — one on the forestay and one on an inner stay (staysail)."
                },
                new() {
                    Prompt = "What distinguishes a ketch from a yawl?",
                    Choices = new() { "The number of headsails", "A ketch has a square-rigged mast", "On a ketch the mizzen is forward of the rudder post; on a yawl it is aft", "A yawl has no boom" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The mizzen mast of a ketch is stepped forward of the rudder post; on a yawl, it is aft of the rudder post."
                },
                new() {
                    Prompt = "A gaff-rigged mainsail is best described as:",
                    Choices = new() { "A tall triangle", "A four-sided sail with its upper edge supported by a spar called the gaff", "A triangular sail set from a bowsprit", "A small sail set between two masts" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The gaff rig uses a four-sided (quadrilateral) mainsail whose head is held aloft by a spar called the gaff."
                },
                new() {
                    Prompt = "What is the main advantage of a Bermudan rig over a gaff rig?",
                    Choices = new() { "Lower mast height", "Better downwind performance", "Superior upwind pointing ability due to higher aspect ratio", "Lower cost" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The Bermudan rig's tall, narrow triangle is a more efficient airfoil with higher aspect ratio, enabling a boat to point 5-10 degrees closer to the wind."
                },
                new() {
                    Prompt = "Which rig type can set a 'mizzen staysail' for reaching?",
                    Choices = new() { "Sloop", "Cutter", "Ketch (or yawl)", "Catboat" },
                    CorrectChoiceIndex = 2,
                    Explanation = "A mizzen staysail is a large, light reaching sail set between the mainmast and mizzenmast — only possible on ketches and yawls."
                },
                new() {
                    Prompt = "A 'slutter' is best described as:",
                    Choices = new() { "A sloop with a removable inner forestay, giving cutter-like versatility", "A small ketch", "A catamaran with a sloop rig", "A gaff-rigged cutter" },
                    CorrectChoiceIndex = 0,
                    Explanation = "A 'slutter' is a hybrid — a sloop-rigged boat fitted with a removable inner stay that can set a staysail, functioning as a cutter when desired."
                },
            }
        };
    }
}
