using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Original Phase 1 atlas corpus — the minimal curated set that ships
/// with the feature at launch. Covers the most essential starter
/// chapters across fundamentals, boat anatomy, seamanship, navigation,
/// weather, COLREGS, safety, and history, plus ~60 glossary terms and
/// three mastery quizzes.
///
/// All subsequent content packs are additive — they layer on top of
/// this baseline. Reference this file as the canonical example of
/// how to use <see cref="CodexEntryBuilder"/> and
/// <see cref="GlossaryTermBuilder"/>.
/// </summary>
public class CoreContentPack : IAtlasContentPack
{
    public string PackId => "00-core";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string pillar, string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, pillar, topic);

        yield return E("fundamentals", "points-of-sail")
            .Slug("points-of-sail")
            .Title("Points of Sail")
            .Subtitle("Every direction you can sail relative to the wind")
            .Summary("The six zones around a boat defined by the wind direction — from the no-go zone upwind through close-hauled, close reach, beam reach, broad reach, and running with the wind dead astern.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("wind", "points-of-sail", "fundamentals")
            .Related("apparent-vs-true-wind", "sail-force-basics")
            .Anchors("rig:sloop", "rig:cutter", "rig:ketch")
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("US Sailing Learn to Sail", "US Sailing", 2020)
            .Body(
@"## The six zones

Sailboats cannot sail directly into the wind. The **no-go zone** — roughly 45° on either side of the true wind — is the dead ground where sails luff and the boat stalls. Everything else is fair game, but each zone requires different sail trim and produces a different feel on the helm.

Starting from the wind and working downwind:

| Zone | True wind angle | What it feels like |
|---|---|---|
| No-go | 0°–45° | Sails luff, boat stops |
| Close-hauled | ~45° | Heeled, wet, fastest upwind VMG |
| Close reach | ~60°–80° | Fast and balanced, sails eased slightly |
| Beam reach | ~90° | The fastest and most comfortable point of sail |
| Broad reach | ~120°–150° | Downwind power, rolling, spinnaker territory |
| Running | ~180° | Wind astern, sails winged out or downwind sail set |

## Why 45° is not negotiable

A sail is an **airfoil**. Upwind, it works like an airplane wing: the curved shape accelerates air across the leeward face, producing lift. That lift has a forward component (drive) and a sideways component (heel + leeway). As you try to point closer and closer to the wind, the forward component shrinks. Around 45° — the exact angle depends on the boat and the sails — it goes to zero and the sail starts to flap.

Modern racing boats with efficient deep keels and high-aspect sails can point slightly higher (42°-ish); a traditional cruiser with a full keel and a roller-furled genoa might struggle to hold 50°. **A boat is a compromise between upwind performance and every other quality you want in it.**

## Tacking and gybing

To get somewhere upwind of you, you **tack**: steer the bow through the wind from close-hauled on one side to close-hauled on the other. To get somewhere downwind, you **gybe**: bring the stern across the wind. Tacking is gentle; gybing — especially in heavy air — can be violent, because the boom swings across the cockpit under full load.

## Apparent wind changes everything

The wind you feel on your face is not the true wind — it's the vector sum of the true wind and the wind your own motion creates. On a broad reach, your boat's motion *reduces* the apparent wind; on a close reach, it increases it. This is why a well-trimmed boat on a reach feels like it's sailing in more wind than a boat hove-to next to it.

## Practice

Find the wind. Point at it. That's 0°. Rotate 45° — that's the edge of the no-go zone and your tightest upwind point of sail. Rotate another 45° — you're on a beam reach, the easiest and fastest point of sail for most boats. Another 45° — broad reach. Another 45° — dead downwind. Every boat behaves differently in each zone, and learning to *feel* which one you're in is the foundation of everything else.")
            .Build();

        yield return E("fundamentals", "wind-and-physics")
            .Slug("apparent-vs-true-wind")
            .Title("Apparent vs True Wind")
            .Subtitle("Why the wind you feel is not the wind on the weather map")
            .Summary("True wind is the wind blowing across the water. Apparent wind is what a moving boat actually feels — the vector sum of true wind and boat motion. Sails trim to apparent wind; navigation uses true wind.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("wind", "physics", "instruments")
            .Prereqs("points-of-sail")
            .Related("sail-force-basics")
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Body(
@"## Two winds, two jobs

A motionless boat feels the **true wind** — the wind blowing across the water. The moment the boat starts moving, it also generates a wind of its own: the exact opposite of its direction of travel, with magnitude equal to its speed. What a sailor *feels*, and what a masthead wind instrument *reads*, is the vector sum of those two — the **apparent wind**.

- **True wind** is a property of the atmosphere. It's what forecasts predict and what other boats around you also experience.
- **Apparent wind** is a property of your boat's motion through that atmosphere. Change your boat speed or heading and apparent wind changes with it.

## The shift

On a **close-hauled** course, your forward motion adds to the true wind: apparent wind is **stronger** and **further forward** than true wind. On a **run** (directly downwind), your forward motion subtracts from true wind: apparent wind is **weaker** and might even come from behind you if boat speed exceeds wind speed (yes, iceboats and fast catamarans do this).

The practical effect: sails always trim to apparent wind, never true. If you round a mark from upwind to downwind, the apparent wind angle shifts dramatically and the sails must be re-trimmed instantly or the boat loses power.

## Instruments

Masthead wind instruments read **apparent wind** directly. Modern instrument systems compute **true wind** by subtracting the boat's speed and heading from the apparent reading. Routing software uses true wind for long-range planning; trim software uses apparent for real-time decisions.

## Rules of thumb

- Upwind, apparent wind is ~1.3–1.5× stronger than true (depending on boat speed and pointing angle).
- Downwind, apparent wind can be less than half of true.
- A 10-knot true wind with a 6-knot boat gives ~15 knots apparent close-hauled (at 45° TWA), ~4 knots dead downwind.")
            .Build();

        yield return E("fundamentals", "wind-and-physics")
            .Slug("sail-force-basics")
            .Title("How a Sail Makes the Boat Move")
            .Subtitle("Lift, drag, and why sailing upwind is counterintuitive")
            .Summary("A sail is an airfoil. Upwind, it generates lift perpendicular to the apparent wind, which has a forward component (drive) and a sideways component countered by the keel. Downwind, sails act more like parachutes, catching the wind as pure drag.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("physics", "sails", "lift")
            .Prereqs("points-of-sail", "apparent-vs-true-wind")
            .Citation("The Art and Science of Sails", "Tom Whidden", 2016)
            .Body(
@"## Upwind: lift, not push

The most common misconception about sailing is that wind *pushes* a boat forward. Downwind, that's roughly true. But upwind — the half of sailing that feels most magical — the wind doesn't push at all. It **lifts**.

A trimmed sail is a curved airfoil. Air flowing across its leeward side speeds up, creating lower pressure. Air on the windward side slows down, creating higher pressure. The pressure difference — summed across the whole sail area — is a force *perpendicular* to the apparent wind, called **lift**.

That lift vector points roughly 90° to the wind. It has a forward component (the **drive** that moves the boat) and a sideways component (the **heeling force** that tries to push the boat sideways).

## The keel's job

The keel exists to convert that sideways force into vertical righting moment. A deep, efficient keel with a lot of ballast turns most of the heeling force into heel angle (the boat leans) rather than leeway (the boat slides sideways). Without a keel, an upwind boat would crab sideways faster than it moves forward.

## Downwind: drag, not lift

Once the wind is behind the beam, the airflow across the sail becomes turbulent and the lift-based model breaks down. Downwind sails — spinnakers, Code 0s, asymmetric chutes — work primarily by **drag**: the wind pushes them and the boat. This is why downwind sails are enormous and made of lightweight cloth — area matters more than shape.

## Why it matters

Understanding the distinction tells you *why* certain things work:

- Why a beam reach is the fastest point of sail: maximum sail area presented to the wind AND the sail is still generating lift efficiently.
- Why upwind boats can go faster than the wind (apparent wind speed can exceed true wind speed, making more lift available).
- Why downwind boats generally cannot exceed true wind speed (you can't push a balloon faster than the air that's pushing it).
- Why foilers are so fast: their hulls escape wave drag, and their apparent wind keeps building as they accelerate.")
            .Build();

        yield return E("boat-anatomy", "rigs-and-sails")
            .Slug("sloop-rig-explained")
            .Title("The Sloop Rig")
            .Subtitle("Why most modern sailboats carry one mast, a mainsail, and a single headsail")
            .Summary("The sloop — one mast, mainsail aft, single jib or genoa forward — is the dominant modern sailboat rig. Simple, efficient upwind, and easy to single-hand. Almost every production cruiser and racer built since 1970 is a sloop.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("rig", "sloop", "anatomy")
            .Anchors("rig:sloop")
            .Citation("Skene's Elements of Yacht Design", "Francis Kinney", 1981)
            .Body(
@"## What makes a sloop a sloop

Three features define a sloop:

1. **One mast**, stepped roughly one-third aft from the bow.
2. **A mainsail** abaft the mast, attached to the mast along its luff and to the boom along its foot.
3. **A single headsail** forward of the mast — a jib (smaller, slot inside the foretriangle) or a genoa (larger, overlapping the mast).

Everything else — Bermudan vs gaff, fractional vs masthead, backstay vs runners — is a variation inside the sloop family.

## Why the sloop won

Before 1960, cruising yachts were often **cutters** (one mast, two headsails), **ketches** (two masts, smaller mast aft), or **yawls** (two masts, very small mast aft of the rudder post). These rigs divided sail area into smaller pieces — easier to handle without winches and in heavy weather.

The sloop won the production-boat era for three reasons:

- **Winches and roller furling** made it possible for one person to handle a single large headsail.
- **Upwind performance**: two sails are aerodynamically more efficient than three small ones in the same area.
- **Cost**: one mast, one rigging set, fewer sails, simpler layout.

## Masthead vs fractional

A **masthead sloop** runs the forestay from the very top of the mast, giving a big headsail relative to the main. Popular on 1970s-80s cruisers (Catalina, Hunter, Pearson) — the genoa is the primary driver and the main is small.

A **fractional sloop** runs the forestay from 7/8 or 3/4 of the way up the mast. This lets the main be bigger and the jib smaller — better for short-handed sailing and for reefing progression. Nearly every modern cruiser and racer built after ~1995 is fractional.

## What to know when looking at listings

- Sloop rigs are the easiest to maintain and the easiest to sail short-handed.
- A masthead sloop without a furler is a lot of sail to wrestle when the wind builds — look for either a roller-furling genoa or a smaller jib.
- Fractional rigs with a runner or running backstays demand more active trim.")
            .Build();

        yield return E("boat-anatomy", "hull-types")
            .Slug("monohull-vs-catamaran")
            .Title("Monohull vs Catamaran")
            .Subtitle("Two fundamentally different boats, two very different compromises")
            .Summary("Monohulls heel, recover from knockdowns, and point higher upwind. Catamarans stay flat, have more living space, and sail faster on a reach — but cost more, draw less, and have a different failure mode in extreme weather.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("hull", "monohull", "catamaran", "cruising")
            .Anchors("hull:monohull", "hull:catamaran")
            .Citation("Multihull Seamanship", "Gavin Le Sueur", 2006)
            .Citation("Desirable and Undesirable Characteristics of Offshore Yachts", "John Rousmaniere", 1987)
            .Body(
@"## The short version

| | Monohull | Catamaran |
|---|---|---|
| Stability | Heels, recovers via ballast | Flat, resists heeling via beam |
| Upwind performance | Better (tighter to wind) | Worse (wider tacking angles) |
| Reaching / downwind | Good | Excellent |
| Living space | Compact, narrow | Generous, wide |
| Draft | Deep (5-7 ft common) | Shallow (3-4 ft common) |
| Motion at anchor | Rolls | Stable |
| Capsize recovery | Self-rights from knockdown | Stays inverted |
| Cost (same LOA) | Lower | 1.5-2× higher |

## Why monohulls roll and cats don't

A monohull's stability comes from **ballast** — typically 30-50% of the boat's weight hung as far below the center of gravity as possible (usually in the keel bulb). When the wind heels the boat, that ballast swings to windward and creates a righting moment that fights back. The boat finds an equilibrium heel angle.

A catamaran has no ballast. Its stability comes from **beam** — two hulls set far apart. The windward hull acts as a lever arm. As long as the windward hull stays in the water, the boat cannot heel much. If the windward hull lifts out of the water, however, the lever is gone and the boat flips — and stays flipped.

## What this means in practice

- **For anchoring and harbor life**, cats are obviously nicer. No rolling at anchor, flat decks, wide walkways, more space below.
- **For coastal cruising in known waters**, either works. Cats draw less, so they can tuck into thinner anchorages. Monohulls punch through chop better upwind.
- **For bluewater passages**, the debate is old and still unresolved. Monohull advocates point to self-righting after a knockdown; cat advocates point to the extreme conditions needed to capsize a well-designed modern cat, plus the comfort of a level boat on a 15-day passage.
- **For racing**, it depends on the course. Cats dominate offshore records (Ultims, MOD70s). Monohulls still rule around-the-cans racing in most venues.")
            .Build();

        yield return E("boat-anatomy", "keel-and-rudder")
            .Slug("full-keel-vs-fin-keel")
            .Title("Full Keel vs Fin Keel")
            .Subtitle("Tracking and safety vs speed and maneuverability")
            .Summary("A full keel runs most of the length of the boat and is structurally continuous with the hull. A fin keel is a narrow, deep blade bolted to the middle. The older design is more forgiving and stronger; the newer design is faster and more agile. Almost every production boat since 1985 is a fin keel.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("keel", "bluewater", "design")
            .Anchors("keel:full", "keel:fin", "keel:bulb")
            .Citation("Seaworthiness: The Forgotten Factor", "C.A. Marchaj", 1986)
            .Body(
@"## Two philosophies, decades apart

The **full keel** is the traditional approach: a keel that runs most of the length of the boat, structurally continuous with the hull, often with the rudder hung from its trailing edge. Think of boats designed before ~1970 — most Alden, Crocker, Herreshoff, and early Bruce King designs. Also still built today in traditional offshore cruisers like Pacific Seacraft, Bristol Channel Cutter, and some Valiants.

The **fin keel** appeared in the 1960s racing scene and went mainstream in the 1980s. It's a narrow, deep blade bolted to the middle-to-aft third of the hull, with a separate spade or skeg-hung rudder further aft. Every modern Beneteau, Jeanneau, Hanse, Bavaria, J/Boat, and most Catalinas use some variation of it.

## What the shapes do

A full keel spreads its wetted area over a long distance. Water flow is smooth and slow, drag is high, and the boat *tracks* strongly — meaning it resists changes in direction from waves or crew weight. This is calming in bad weather, where you want the boat to hold its heading, but it's also sluggish in light air and harbor maneuvering.

A fin keel concentrates its wetted area and lateral resistance in a small, deep area. Water flow is fast, drag is low, the boat accelerates quickly, points higher, and pivots around its keel with very little sternway. But it also has less damping — in a steep seaway it can feel twitchy, and the rudder is exposed to logs, lobster pots, and groundings in a way a protected full-keel rudder is not.

## The bulb variation

A **bulb keel** is a fin keel with a torpedo-shaped lead bulb at the bottom. The bulb pushes the ballast as deep as possible, maximizing righting moment for a given weight. Bulb keels are standard on performance cruisers and most racing boats.

## Modified full keel

A middle ground, common on 1970s cruisers (Valiant, Westsail, Tayana): a shorter, cut-back full keel with a skeg-mounted or partial-skeg rudder. Most of the tracking of a full keel, most of the performance of a fin. This is what many bluewater voyagers still prefer today.")
            .Build();

        yield return E("seamanship", "knots")
            .Slug("the-bowline-knot")
            .Title("The Bowline")
            .Subtitle("The most important knot on a sailboat")
            .Summary("The bowline makes a fixed loop at the end of a line. It holds under enormous load, unties even after being shock-loaded, and can be tied one-handed in the dark. Every sailor should be able to tie one in under ten seconds.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(4)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "seamanship", "essential")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Body(
@"## Why this knot

The bowline is the most useful knot in sailing. It:

- Makes a **fixed, non-slipping loop** at the end of a line.
- Holds under shock loading (essential when the load is a sail filling suddenly).
- **Unties** even after being shock-loaded hard (many knots don't).
- Can be tied **one-handed** in the dark with cold, wet fingers.

Every sailor must be able to tie one automatically. Tying one in a calm cockpit with good light is not the test — tying one over the side at 3am while trying to recover a jib that's gone in the drink is the test.

## The rhyme

Generations of sailors have learned it with the rabbit-hole story:

> The rabbit comes out of the hole, runs around the tree, and goes back down the hole.

- The **hole** is a small loop you make in the standing part of the line.
- The **rabbit** is the tail (the short end).
- The **tree** is the standing part (the long running side).

1. Make the small loop, crossing the standing part over itself.
2. Bring the tail up through the small loop (out of the hole).
3. Wrap it around behind the standing part (around the tree).
4. Bring it back down through the small loop (back into the hole).
5. Pull tight.

## Common mistakes

- **The left-handed bowline** (sometimes called 'Dutch bowline'): the tail exits on the wrong side of the loop. It holds but is slightly weaker and considered bad form.
- **Not dressing the knot**: a sloppy bowline can collapse under load. Before loading, tug each strand individually to snug the knot.
- **Using it where it's wrong**: the bowline is a loop knot. Don't use it to join two lines (use a sheet bend). Don't use it as a stopper knot (use a figure-eight).")
            .Build();

        yield return E("seamanship", "docking")
            .Slug("cleat-hitch")
            .Title("The Cleat Hitch")
            .Subtitle("How to tie a line to a horn cleat — properly")
            .Summary("The cleat hitch secures a line to a horn cleat on a dock or boat. One full wrap, one figure-eight, one locking half-hitch — in that order, no exceptions. A proper cleat hitch holds forever and unties in a second.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(3)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "docking", "essential")
            .Related("the-bowline-knot")
            .Citation("Chapman Piloting & Seamanship", "Chapman", 2017)
            .Body(
@"## Why getting this right matters

The cleat hitch is how every dock line, spring line, and fender line gets secured on a boat. Done right, it holds under any reasonable load and can be released instantly — even when the load is still pulling. Done wrong, it jams under load and you can't release it when you need to.

You will tie this knot ten times every time you dock. Learn it once, properly.

## The steps

1. **One full wrap around the base.** Take the line under and around the far horn first, then back across under the near horn. This puts one full turn on the base of the cleat before anything else.
2. **One figure-eight across the horns.** Bring the line up over the near horn, diagonally across the top to the far horn, under the far horn, back across diagonally to the near horn.
3. **One locking half-hitch under the last horn.** Make a half-hitch with the tail and drop it over the horn so the standing part and the tail are captured together. The locking hitch should lie in the same direction as the final figure-eight turn — not against it.

## Common mistakes

- **Starting with a figure-eight instead of a base wrap.** The line will eat itself under load.
- **Stacking multiple locking hitches.** Looks serious, holds the same, and welds the knot shut the first time a line comes tight.
- **Tying it on the wrong side of the cleat.** The load should pull the first wrap INTO the cleat, not away from it.")
            .Build();

        yield return E("seamanship", "anchoring")
            .Slug("anchoring-basics")
            .Title("Anchoring Basics")
            .Subtitle("Drop, set, sleep — the three-step contract")
            .Summary("An anchor only holds if the bottom will take it, the scope is enough, and you've backed down hard enough to prove the set. Get any of the three wrong and you'll drift. Get all three right and you can sleep through a gale.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("anchor", "cruising", "essential")
            .Related("the-bowline-knot")
            .Citation("The Complete Anchoring Handbook", "Alain Poiraud et al.", 2007)
            .Citation("US Sailing Offshore Safety", "US Sailing", 2019)
            .Body(
@"## The three-step contract

An anchor holds because three things are true at once. Break any one and the anchor drags.

### 1. The bottom will take it

Anchors hold in **mud, sand, and clay**. They do not hold reliably in **grass, rock, hard-pan, or shell**. Before dropping, check the chart for the bottom type — harbor charts show it.

Different anchor designs handle different bottoms better:

- **Rocna / Manson / Spade / Mantus** (new-generation scoop anchors) — excellent in mud and sand, good in most mixed bottoms. The best general-purpose choice today.
- **CQR / plow** — decent in sand and mud.
- **Delta** — plow variant, sets easily.
- **Danforth / Fortress** — great in sand and mud (fantastic holding for their weight), poor in grass or rock.

### 2. Scope is enough

**Scope** is the ratio of **rode length** (chain + line out) to **depth from the bow roller to the bottom**. Include the bow-roller height above the water, not just the charted depth.

- **Minimum scope for holding: 5:1** in calm, protected anchorages.
- **Normal cruising scope: 7:1.**
- **Storm scope: 10:1 or more.**

A shallow angle between the rode and the bottom is what lets the anchor bury itself. A steep angle (too little scope) lifts the shank and pulls the anchor out.

### 3. You backed down hard enough

Once the anchor is down and the scope is out, **back down** in reverse at ~1500 RPM for 30-60 seconds, looking at a fixed object on shore. If the boat holds its position, the anchor is set. If it's dragging, you'll see the shore object move.

This is non-negotiable. **Back down before you leave the cockpit.**

## Swing room

A boat on anchor turns around its anchor as wind and current shift. You need at least a circle of radius equal to your rode length (not scope — full rode out).")
            .Build();

        yield return E("navigation", "buoyage")
            .Slug("iala-buoyage")
            .Title("IALA Buoyage — A vs B")
            .Subtitle("Red right returning, except in half the world where it's the opposite")
            .Summary("Every buoy you see at sea is part of the IALA buoyage system. Region A (Europe, Africa, most of Asia) and Region B (Americas, Japan, Korea, Philippines) have opposite conventions for red and green lateral marks. Mixing them up has sunk boats.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "buoyage")
            .Related("reading-a-chart")
            .Citation("IALA Maritime Buoyage System", "IALA", 2010)
            .Citation("NOAA Chart No. 1", "NOAA", 2019)
            .Body(
@"## Two regions, opposite colors

The International Association of Marine Aids to Navigation and Lighthouse Authorities (IALA) defines a global buoyage system with two regions that use **opposite color conventions** for the lateral marks.

### Region A — Europe, Africa, Gulf, most of Asia, Australia, NZ
- **Red** is **port hand** (left side of the channel as you return from sea).
- **Green** is **starboard hand** (right side).
- Mnemonic: 'is there any red port left?' (red = port)

### Region B — Americas, Japan, Korea, Philippines
- **Red** is **starboard hand**.
- **Green** is **port hand**.
- Mnemonic: 'red right returning' (red = right when returning from sea)

## The five buoyage families

Both regions share the same five types of marks — only the colors of the lateral marks change.

1. **Lateral marks.** Red/green. Mark the sides of a channel. Region-specific.
2. **Cardinal marks.** Yellow/black. Mark the *safe side* of a danger — North, East, South, or West.
3. **Isolated danger marks.** Black body with one or more red horizontal bands, two black spheres top-mark.
4. **Safe water marks.** Red/white vertical stripes.
5. **Special marks.** Yellow, any shape. Mark something special (cable, pipeline, spoil area, racing course).

## Lights and sounds

- **Cardinal marks** use white lights with specific rhythms — north is continuous quick flashing, east is Q(3) every 10 seconds, south is Q(6) + 1 long every 15 seconds, west is Q(9) every 15 seconds. The rhythm maps to the compass face (clock positions).
- **Isolated danger** is two white flashes (FI(2)).
- **Safe water** is usually LFl (long flash) or Morse 'A' (. −).
- **Special marks** use yellow lights.

## Why this matters

A transatlantic passage from Europe to the Caribbean takes you from Region A to Region B. The moment you cross the mid-ocean boundary (charts show it), red and green swap sides. **Write it on your chart table before departure.**")
            .Build();

        yield return E("navigation", "charts-and-piloting")
            .Slug("reading-a-chart")
            .Title("Reading a Nautical Chart")
            .Subtitle("Depths, hazards, aids to navigation, and the symbols you need to recognize")
            .Summary("A nautical chart is a dense, standardized document. Depths are in meters or feet (check the units). Hazards have specific symbols. Aids to navigation show position, color, and light rhythm. Chart No. 1 is the key; everything else is practice.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "charts")
            .Related("iala-buoyage")
            .Citation("Chart No. 1: Symbols, Abbreviations and Terms", "NOAA / NGA", 2019)
            .Citation("American Practical Navigator", "Nathaniel Bowditch", 2017)
            .Body(
@"## The units question first

Before reading anything else on a chart, look at the **units**. US charts are usually in **feet**, but offshore charts are often in **fathoms** (1 fathom = 6 feet) or **meters**. British Admiralty charts are exclusively in meters. A depth labeled '6' could mean 6 feet, 6 fathoms (36 feet), or 6 meters (about 20 feet) depending on the chart. Misreading this has wrecked boats.

## The key symbols

### Depths
- **Soundings** — numbers scattered across water areas are depths at the chart datum (usually Mean Lower Low Water in the US, or Lowest Astronomical Tide in the UK/EU). Actual depth is soundings **plus** the current tide above datum.
- **Depth contours** — lines connecting equal depths.
- **Drying heights** — areas that are underwater at high tide but exposed at low tide.

### Hazards
- **Rocks**: `+` (submerged), `*` (partly submerged)
- **Wrecks**: a tiny crossed shape, sometimes with depth over the wreck
- **Obstructions**: `Obstn` abbreviation, often with depth
- **Foul ground**: dashed line enclosing an area with dots

### Bottom composition
- `M` = mud, `S` = sand, `Cl` = clay, `G` = gravel, `Rk` = rock, `Co` = coral, `Sh` = shells, `Grs` = grass

### Magnetic variation
Every chart has a **compass rose** with two circles — the outer is true (geographic), the inner is magnetic. The difference between them is **variation**, and it's printed in the center with its annual change rate.

## Chart No. 1

Both the US (NOAA/NGA) and UK (Admiralty) publish a reference document called **Chart No. 1** — it's the key to every symbol and abbreviation used on their charts. Every boat should have a copy aboard.")
            .Build();

        yield return E("weather", "synoptic")
            .Slug("beaufort-scale")
            .Title("The Beaufort Scale")
            .Subtitle("Wind force described by what it does to the sea")
            .Summary("The Beaufort scale maps wind speed to observable effects on the sea surface — the same way you can't see a frequency but you can see the wave it makes. Force 0 is glassy calm, Force 12 is a hurricane. Every sailor should know the scale by heart from Force 4 (fresh breeze) upward.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("weather", "wind", "forecasting")
            .Citation("Beaufort Scale (official)", "UK Met Office", 2020)
            .Citation("The Onboard Weather Handbook", "Chris Tibbs", 2011)
            .Body(
@"## Why a 200-year-old scale is still used

Commander Francis Beaufort of the Royal Navy devised his scale in 1805 as a way to log wind force from what a sailor could **see** — before accurate anemometers existed. (He later rose to Rear Admiral and was knighted.) Two centuries later, it's still the most useful wind scale a sailor has because it ties an abstract number (knots) to observable reality.

## The scale

| Force | Name | Wind (knots) | Sea state |
|---|---|---|---|
| 0 | Calm | <1 | Sea like a mirror |
| 1 | Light air | 1–3 | Ripples, no foam |
| 2 | Light breeze | 4–6 | Small wavelets, glassy |
| 3 | Gentle breeze | 7–10 | Large wavelets, scattered whitecaps |
| 4 | Moderate breeze | 11–16 | Small waves, frequent whitecaps |
| 5 | Fresh breeze | 17–21 | Moderate waves, many whitecaps, some spray |
| 6 | Strong breeze | 22–27 | Large waves, white foam crests, some spray |
| 7 | Near gale | 28–33 | Sea heaps up, streaks of foam |
| 8 | Gale | 34–40 | Moderately high waves, foam blown in streaks |
| 9 | Severe gale | 41–47 | High waves, dense foam streaks |
| 10 | Storm | 48–55 | Very high waves, sea appears white |
| 11 | Violent storm | 56–63 | Exceptionally high waves, visibility affected |
| 12 | Hurricane | 64+ | Air filled with foam, visibility seriously impaired |

## What to do at each force

- **F4 (11–16 kt)**: The sweet spot for most cruisers. Full main, full genoa, level and fast.
- **F5 (17–21 kt)**: Reduce genoa to a #2 or reef to first reef on modern boats.
- **F6 (22–27 kt)**: Second reef in the main, small jib or Solent.
- **F7 (28–33 kt)**: Third reef, storm jib or storm staysail. Approaching the limit of what most cruisers should be carrying sail for.
- **F8 (34–40 kt)**: Storm tactics. Heave-to, run off under trysail and storm jib, or lie to a drogue.
- **F9+**: Survival storm tactics.

The scale is based on **sustained** wind, not gusts. A forecast of Force 6 means sustained 22-27 knots — gusts can be 30-40% higher.")
            .Build();

        yield return E("colregs", "give-way-and-stand-on")
            .Slug("colregs-give-way")
            .Title("COLREGS — Who Gives Way")
            .Subtitle("The stand-on / give-way rules that keep boats from hitting each other")
            .Summary("The International Regulations for Preventing Collisions at Sea (COLREGS) define who must alter course in every encounter. Sail has priority over power (with exceptions). On starboard has priority over on port. Overtaking vessel must always keep clear.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Visual(CodexVisualKind.Diagram)
            .Tags("colregs", "rules", "safety")
            .Related("iala-buoyage")
            .Citation("International Regulations for Preventing Collisions at Sea", "IMO", 1972)
            .Citation("A Seaman's Guide to the Rule of the Road", "Morgan's Technical Books", 2018)
            .Body(
@"## The structure of the rules

The COLREGS are 41 rules divided into five parts (A–E), plus four technical annexes:

- **Part A** (Rules 1-3): Application and definitions.
- **Part B** (Rules 4-19): Steering and sailing — the heart of who gives way.
- **Part C** (Rules 20-31): Lights and shapes.
- **Part D** (Rules 32-37): Sound and light signals.
- **Part E** (Rule 38): Exemptions.
- **Part F** (Rules 39-41): Verification of compliance (added 2016).

## Stand-on and give-way

When two vessels meet, one is the **stand-on vessel** — it must hold its course and speed. The other is the **give-way vessel** — it must alter course in good time to keep clear.

## The pecking order (Rule 18)

From greatest privilege to least:

1. **Vessel not under command**
2. **Vessel restricted in ability to maneuver**
3. **Vessel constrained by draft**
4. **Vessel engaged in fishing**
5. **Sailing vessel**
6. **Power-driven vessel**

A sailboat with its engine engaged is a **power vessel** for the purposes of the rules, even if its sails are up.

## Rules between sailing vessels (Rule 12)

- **Different tacks** (one on port, one on starboard): the **port-tack boat gives way**.
- **Same tack**: the **windward boat gives way** (the leeward boat has priority).

## Rules between power vessels (Rules 13-15)

- **Overtaking** (Rule 13): Any vessel overtaking must keep clear of the overtaken vessel. *Always.* This rule trumps everything else.
- **Head-on** (Rule 14): Both vessels alter course to **starboard**.
- **Crossing** (Rule 15): The vessel that has the other on her **starboard side** gives way. ('If to starboard red appear, it is your duty to keep clear.')

## Rule 5 — look out, always

Rule 5 requires every vessel to maintain a proper lookout by sight and hearing at all times. This is the most-violated rule in sailing.

## Rule 7 — risk of collision

If another vessel's **bearing is constant and range is decreasing**, you are on a collision course. Use a hand bearing compass or a bearing line on the chartplotter.")
            .Build();

        yield return E("safety", "man-overboard")
            .Slug("man-overboard-basics")
            .Title("Man Overboard — The First 60 Seconds")
            .Subtitle("What to do, in order, when a person goes in the water")
            .Summary("The first 60 seconds after a man overboard determine the outcome. Shout, point, throw, mark — then turn the boat. Practice it before you need it. A crew member in 55°F water has about 30 minutes of useful time.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("safety", "emergency", "mob")
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Citation("Crew Overboard Rescue Symposium Report", "US Sailing / BoatUS Foundation", 2005)
            .Body(
@"## The timeline that matters

In water below 60°F, a person has roughly **30 minutes of useful consciousness**. In water below 50°F, that drops to **10-15 minutes**. The first 60 seconds decide everything.

## The immediate actions (in order)

### 1. Shout 'MAN OVERBOARD' — loudly
Every crew member needs to know immediately.

### 2. Assign a spotter — point and do not stop pointing
One person stares at the MOB and points at them without interruption. A head in waves is almost invisible at 50 yards.

### 3. Throw flotation
Whatever buoyancy is closest: horseshoe buoy, throwable cushion, MOB module, anything.

### 4. Hit the MOB button on the GPS
Every modern chartplotter has a MOB button. Press it **immediately** — within the first 10 seconds.

### 5. Start the engine
Even if you're under sail, start the engine.

### 6. Turn the boat

- **Quick-stop maneuver**: Immediately tack the boat — don't release the jib. The boat will come through the wind onto the opposite tack and slow dramatically.
- **Figure-eight**: Reach off 90° from the original course, jibe around, then reach back toward the MOB.

## Recovery aboard

Getting a conscious, uninjured person back aboard is **hard**. Getting an unconscious or injured person aboard is **much harder**.

- **Swim-step recovery**: if the transom has a boarding ladder and the MOB is conscious.
- **Lifesling hoist**: a Lifesling is a horse-collar-shaped flotation device on a long line.
- **Dedicated MOB lifting tackle**: a 4:1 or 6:1 block-and-tackle rigged to a halyard.

## Preparation

None of this works if you haven't practiced. **Every boat should do at least one MOB drill per season.** Offshore, wear a **PFD with harness and tether**. A crew that's clipped in cannot go overboard.")
            .Build();

        yield return E("history", "modern-voyagers")
            .Slug("joshua-slocum-spray")
            .Title("Joshua Slocum and the Spray (1895-1898)")
            .Subtitle("The first solo circumnavigation, and the book that started a century of singlehanders")
            .Summary("A 51-year-old unemployed ship captain rebuilt a rotted 37-foot oyster sloop and sailed her alone around the world — 46,000 miles, three years, no radio, no engine, no GPS. His 1900 book made the dream ordinary and started the tradition of singlehanded voyaging.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Text)
            .Tags("history", "singlehander", "slocum", "spray")
            .Citation("Sailing Alone Around the World", "Joshua Slocum", 1900)
            .Citation("The Hard Way Around: The Passages of Joshua Slocum", "Geoffrey Wolff", 2010)
            .Body(
@"## The man

Joshua Slocum was born in 1844 in Nova Scotia and went to sea at 14. He spent his youth on clipper ships in the last era of commercial sail, rose to master and part-owner of the bark **Aquidneck**, survived a mutiny, lost his wife (buried in Buenos Aires) and later the Aquidneck herself to a Brazilian sandbar. By 1892 he was 48, widowed, broke, and — most damning in an age of steam — an unemployed master of sail. He was given a rotted 37-foot oyster sloop called the **Spray** by a friend in Fairhaven, Massachusetts, 'if he could get her to go.'

## The boat

The Spray was roughly a hundred years old when Slocum received her. She was beached, her topsides held together by habit. Over 13 months he rebuilt her from the keel up in a friend's field, using timber he cut himself. The finished boat was a gaff-rigged sloop, 37 feet on deck, 12.5 feet beam, 4 feet draft, displacing about 12 tons.

The Spray was famously **self-steering**. Slocum could trim her for days at a time with the helm lashed and go below to read.

## The voyage

On April 24, 1895, Slocum left Boston. He sailed to Gibraltar, then south to reach the trades, across the Atlantic to Brazil, down through the Straits of Magellan (his worst passages), across the Pacific to the Marquesas, then Samoa, then Australia, then around the Cape of Good Hope, then back across the Atlantic. He arrived in Newport, Rhode Island on June 27, 1898 — **three years, two months, and three days** after leaving Boston.

Distance: roughly **46,000 miles**. Navigation: sextant, chronometer, dead reckoning. Communication: letters posted at ports. Safety equipment: none by modern standards. Propulsion: sail only.

## The book

Slocum's account, **Sailing Alone Around the World**, was published in 1900 and has never been out of print.

## The legacy

Slocum was lost at sea in 1909 — he set out from Martha's Vineyard for the West Indies aboard the Spray and was never heard from again. Every singlehander who followed — Chichester, Moitessier, Knox-Johnston, Graham, Manry, the Golden Globe crowd — walked through the door Slocum opened.")
            .Build();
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

        // Hull & anatomy
        yield return Term("bow", "Bow", "The forward end of the boat.", pillar: "boat-anatomy");
        yield return Term("stern", "Stern", "The aft end of the boat.", pillar: "boat-anatomy");
        yield return Term("port", "Port", "The left side of the boat when facing forward.", pillar: "boat-anatomy", aliases: new[] { "portside" });
        yield return Term("starboard", "Starboard", "The right side of the boat when facing forward.", pron: "star-bord", pillar: "boat-anatomy");
        yield return Term("beam", "Beam", "The width of the boat at its widest point.", pillar: "boat-anatomy");
        yield return Term("freeboard", "Freeboard", "The vertical distance from the waterline to the deck.", pillar: "boat-anatomy");
        yield return Term("draft", "Draft", "The vertical distance from the waterline to the lowest point of the keel — how deep the boat sits.", pillar: "boat-anatomy", aliases: new[] { "draught" });
        yield return Term("displacement", "Displacement", "The weight of water the boat pushes aside — effectively the boat's weight.", pillar: "boat-anatomy", linkedEntry: "displacement-vs-planing-vs-semi-displacement");
        yield return Term("ballast", "Ballast", "Heavy weight (usually lead or iron) carried low to provide righting moment.", pillar: "boat-anatomy", linkedEntry: "righting-moment-and-stability");
        yield return Term("keel", "Keel", "The central structural member running along the bottom of the hull; in sailboats, also the ballasted fin that provides lateral resistance.", pillar: "boat-anatomy", linkedEntry: "full-keel-vs-fin-keel");
        yield return Term("transom", "Transom", "The flat vertical surface forming the stern of the boat.", pillar: "boat-anatomy");
        yield return Term("cockpit", "Cockpit", "The area of the deck where the helm and crew work the boat.", pillar: "boat-anatomy", linkedEntry: "deck-layouts-and-cockpit-arrangements");
        yield return Term("cabin", "Cabin", "An enclosed space below deck for sleeping, cooking, or navigation.", pillar: "boat-anatomy");
        yield return Term("waterline", "Waterline", "The line along the hull where it meets the water at rest.", pillar: "boat-anatomy", aliases: new[] { "lwl" });

        // Rigging & sails
        yield return Term("mast", "Mast", "The vertical spar that supports the sails.", pillar: "boat-anatomy");
        yield return Term("boom", "Boom", "The horizontal spar attached to the bottom of the mainsail.", pillar: "boat-anatomy");
        yield return Term("mainsail", "Mainsail", "The principal sail, set on the mast abaft the mast.", pillar: "boat-anatomy", linkedEntry: "sail-types-inventory", aliases: new[] { "main" });
        yield return Term("jib", "Jib", "A triangular headsail set forward of the mast, inside the foretriangle.", pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");
        yield return Term("genoa", "Genoa", "A large headsail that overlaps the mast.", pron: "je-NOH-ah", pillar: "boat-anatomy", linkedEntry: "sail-types-inventory");
        yield return Term("spinnaker", "Spinnaker", "A large, lightweight downwind sail, often brightly colored.", pillar: "boat-anatomy", linkedEntry: "sail-types-inventory", aliases: new[] { "kite", "chute" });
        yield return Term("halyard", "Halyard", "A line used to raise (haul) a sail.", pillar: "seamanship", linkedEntry: "line-handling-basics");
        yield return Term("sheet", "Sheet", "A line used to control a sail's angle to the wind — not the sail itself.", pillar: "seamanship", linkedEntry: "line-handling-basics");
        yield return Term("tack-term", "Tack", "The lower forward corner of a sail; also the side the wind comes from; also, to turn the bow through the wind.", pillar: "seamanship", linkedEntry: "tacking-vs-gybing-explained");
        yield return Term("clew", "Clew", "The lower aft corner of a sail, where the sheet attaches.", pillar: "boat-anatomy");
        yield return Term("luff", "Luff", "The forward edge of a sail; also the fluttering of a sail when pointed too close to the wind.", pillar: "fundamentals", linkedEntry: "points-of-sail");
        yield return Term("leech", "Leech", "The aft edge of a sail.", pillar: "boat-anatomy");
        yield return Term("foot", "Foot", "The bottom edge of a sail.", pillar: "boat-anatomy");
        yield return Term("reef", "Reef", "To reduce sail area by partially lowering or rolling up a sail.", pillar: "seamanship", linkedEntry: "reefing-the-mainsail");
        yield return Term("furl", "Furl", "To roll up or stow a sail.", pillar: "seamanship");
        yield return Term("forestay", "Forestay", "The stay (wire) running from the mast to the bow, on which the headsail is hoisted.", pillar: "boat-anatomy", linkedEntry: "rigging-inspection-and-replacement");
        yield return Term("backstay", "Backstay", "The stay running from the top of the mast to the stern.", pillar: "boat-anatomy", linkedEntry: "rigging-inspection-and-replacement");
        yield return Term("shrouds", "Shrouds", "Lateral wires supporting the mast from the sides.", pillar: "boat-anatomy", linkedEntry: "rigging-inspection-and-replacement");

        // Points of sail & wind
        yield return Term("close-hauled", "Close-hauled", "Sailing as close to the wind as possible, typically about 45° off the true wind.", pillar: "fundamentals", linkedEntry: "points-of-sail", aliases: new[] { "on the wind", "beating" });
        yield return Term("close-reach", "Close reach", "Sailing with the wind slightly forward of abeam, between close-hauled and beam reach.", pillar: "fundamentals", linkedEntry: "points-of-sail");
        yield return Term("beam-reach", "Beam reach", "Sailing with the wind directly abeam — 90° off the bow.", pillar: "fundamentals", linkedEntry: "points-of-sail");
        yield return Term("broad-reach", "Broad reach", "Sailing with the wind abaft the beam but not dead astern.", pillar: "fundamentals", linkedEntry: "points-of-sail");
        yield return Term("run", "Run", "Sailing with the wind dead astern.", pillar: "fundamentals", linkedEntry: "points-of-sail", aliases: new[] { "running", "downwind" });
        yield return Term("no-go-zone", "No-go zone", "The ~90° arc directly into the wind where a sailboat cannot sail.", pillar: "fundamentals", linkedEntry: "points-of-sail");
        yield return Term("apparent-wind", "Apparent wind", "The wind a moving boat actually feels — the vector sum of true wind and boat motion.", pillar: "fundamentals", linkedEntry: "apparent-vs-true-wind");
        yield return Term("true-wind", "True wind", "The wind blowing across the water independent of the boat's motion.", pillar: "fundamentals", linkedEntry: "apparent-vs-true-wind");
        yield return Term("leeward", "Leeward", "The side of the boat away from the wind; pronounced 'loo-ard' by tradition.", pron: "loo-ard", pillar: "fundamentals", linkedEntry: "points-of-sail");
        yield return Term("windward", "Windward", "The side of the boat the wind is coming from.", pillar: "fundamentals", linkedEntry: "points-of-sail", aliases: new[] { "weather" });
        yield return Term("heel", "Heel", "The angle a sailboat leans from vertical when sailing under press of sail.", pillar: "fundamentals", linkedEntry: "sail-force-basics");
        yield return Term("gybe", "Gybe", "To turn the stern through the wind so the boom swings across to the opposite side.", pillar: "seamanship", linkedEntry: "tacking-vs-gybing-explained", aliases: new[] { "jibe" });

        // Navigation
        yield return Term("bearing", "Bearing", "The direction from one point to another, usually measured in degrees from north.", pillar: "navigation", linkedEntry: "coastal-piloting-basics");
        yield return Term("heading", "Heading", "The direction a boat is pointing.", pillar: "navigation", linkedEntry: "coastal-piloting-basics");
        yield return Term("course", "Course", "The direction a boat is traveling over the ground.", pillar: "navigation", linkedEntry: "coastal-piloting-basics");
        yield return Term("dead-reckoning", "Dead reckoning", "Navigation by calculating position from a known starting point, course, and speed.", pillar: "navigation", linkedEntry: "dead-reckoning-method", aliases: new[] { "dr" });
        yield return Term("fix", "Fix", "A confirmed position from multiple lines of bearing, a GPS, or celestial observation.", pillar: "navigation", linkedEntry: "coastal-piloting-basics");
        yield return Term("variation", "Variation", "The difference between magnetic north and true north at a given location.", pillar: "navigation", linkedEntry: "magnetic-variation-and-deviation", aliases: new[] { "declination" });
        yield return Term("deviation", "Deviation", "The error in a magnetic compass caused by iron and electrical fields on the boat itself.", pillar: "navigation", linkedEntry: "magnetic-variation-and-deviation");
        yield return Term("sounding", "Sounding", "A measurement of water depth.", pillar: "navigation", linkedEntry: "depth-sounders-and-bottom");
        yield return Term("fathom", "Fathom", "A unit of depth equal to 6 feet (1.83 m).", rarity: GlossaryRarity.Uncommon, pillar: "navigation");
        yield return Term("knot-speed", "Knot", "One nautical mile per hour. Never 'knots per hour'.", pillar: "navigation");
        yield return Term("nautical-mile", "Nautical mile", "1,852 meters — one minute of arc along a meridian.", pillar: "navigation");

        // COLREGS & safety
        yield return Term("stand-on", "Stand-on vessel", "The vessel that must maintain course and speed in an encounter under the COLREGS.", pillar: "colregs", linkedEntry: "colregs-give-way");
        yield return Term("give-way", "Give-way vessel", "The vessel that must alter course or speed to avoid collision under the COLREGS.", pillar: "colregs", linkedEntry: "colregs-give-way");
        yield return Term("pfd", "PFD", "Personal Flotation Device — a life jacket.", pillar: "safety", linkedEntry: "pfd-types-and-selection");
        yield return Term("epirb", "EPIRB", "Emergency Position-Indicating Radio Beacon — a satellite distress beacon registered to a vessel.", pron: "EE-perb", pillar: "safety", linkedEntry: "epirbs-and-plbs");
        yield return Term("plb", "PLB", "Personal Locator Beacon — a smaller EPIRB registered to a person.", pillar: "safety", linkedEntry: "epirbs-and-plbs");
        yield return Term("mob", "MOB", "Man Overboard — both the event and the recovery procedure.", pillar: "safety", linkedEntry: "man-overboard-basics", aliases: new[] { "cob" });

        // Weather
        yield return Term("beaufort-term", "Beaufort scale", "A 0-12 scale mapping wind force to observable effects on the sea surface.", pillar: "weather", linkedEntry: "beaufort-scale");
        yield return Term("squall", "Squall", "A sudden, sharp increase in wind speed — usually associated with a line of weather.", pillar: "weather", linkedEntry: "squalls-and-thunderstorm-cells");
        yield return Term("grib", "GRIB", "Gridded Binary — a compact file format used to distribute numerical weather forecast data to boats at sea.", pron: "grib", pillar: "weather", linkedEntry: "grib-files-and-weather-routing");

        // Boat types
        yield return Term("sloop", "Sloop", "A sailboat with one mast and a single headsail.", pillar: "boat-anatomy", linkedEntry: "sloop-rig-explained");
        yield return Term("cutter", "Cutter", "A sailboat with one mast and two or more headsails.", pillar: "boat-anatomy", linkedEntry: "cutter-rig-explained");
        yield return Term("ketch", "Ketch", "A two-masted sailboat with the smaller (mizzen) mast stepped forward of the rudder post.", pillar: "boat-anatomy", linkedEntry: "ketch-and-yawl-divided-rigs");
        yield return Term("yawl", "Yawl", "A two-masted sailboat with the smaller mizzen mast stepped aft of the rudder post.", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", linkedEntry: "ketch-and-yawl-divided-rigs");
        yield return Term("schooner", "Schooner", "A sailboat with two or more masts where the foremost is shorter than or equal to the others.", rarity: GlossaryRarity.Uncommon, pillar: "boat-anatomy", linkedEntry: "bermudan-vs-gaff-rigs");
        yield return Term("catamaran", "Catamaran", "A multihull with two parallel hulls connected by a bridge deck.", pillar: "boat-anatomy", linkedEntry: "monohull-vs-catamaran", aliases: new[] { "cat" });
        yield return Term("trimaran", "Trimaran", "A multihull with one central hull and two smaller outer amas.", pillar: "boat-anatomy", linkedEntry: "monohull-vs-catamaran");
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        yield return new QuizSeedStub
        {
            Slug = "points-of-sail-quiz",
            Title = "Points of Sail — Mastery Check",
            TargetEntrySlug = "points-of-sail",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Approximately how close to the true wind can most modern cruising sailboats sail?",
                    Choices = new() { "0°", "22°", "45°", "90°" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Most boats can sail about 45° off the true wind. Tighter angles are the no-go zone where sails luff."
                },
                new() {
                    Prompt = "What is the 'no-go zone'?",
                    Choices = new() { "The area directly downwind", "The area within about 45° either side of the true wind", "Any shallow water", "The stern wake" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The no-go zone is the ~90° arc where sails cannot generate drive."
                },
                new() {
                    Prompt = "Which point of sail is typically fastest and most comfortable?",
                    Choices = new() { "Close-hauled", "Close reach", "Beam reach", "Run" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Beam reach is usually the fastest and most comfortable point of sail."
                },
                new() {
                    Prompt = "To turn the bow from close-hauled on one tack to close-hauled on the opposite tack, you:",
                    Choices = new() { "Gybe", "Heave-to", "Tack", "Reef" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Tacking turns the bow through the wind. Gybing turns the stern through the wind."
                },
                new() {
                    Prompt = "On a close-hauled course, apparent wind compared to true wind is:",
                    Choices = new() { "Weaker and further aft", "Stronger and further forward", "Exactly equal", "Stronger and further aft" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Upwind, your motion adds to the true wind, making apparent wind both stronger and more forward."
                },
            }
        };

        yield return new QuizSeedStub
        {
            Slug = "bowline-quiz",
            Title = "The Bowline — Mastery Check",
            TargetEntrySlug = "the-bowline-knot",
            QuestionsPerAttempt = 4,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the primary purpose of the bowline knot?",
                    Choices = new() { "Join two lines together", "Create a fixed, non-slipping loop at the end of a line", "Stop a line from running through a block", "Shorten a long line" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The bowline makes a fixed loop at the end of a line."
                },
                new() {
                    Prompt = "Which characteristic makes the bowline especially valuable after shock loading?",
                    Choices = new() { "It tightens forever", "It unties easily", "It becomes waterproof", "It changes color" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The bowline can be untied even after being loaded hard."
                },
                new() {
                    Prompt = "In the rabbit-hole mnemonic, what is the 'tree'?",
                    Choices = new() { "The small loop", "The standing part of the line", "The tail (short end)", "The cleat" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The standing part is the tree; the tail is the rabbit; the small loop is the hole."
                },
                new() {
                    Prompt = "A 'left-handed' or 'Dutch' bowline:",
                    Choices = new() { "Is a completely different knot", "Has the tail exit on the wrong side of the loop", "Is tied with the left hand only", "Is a stronger variation" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Dutch bowline exits the tail on the outside of the loop instead of inside — it holds but is slightly weaker."
                },
            }
        };

        yield return new QuizSeedStub
        {
            Slug = "colregs-quiz",
            Title = "COLREGS — Who Gives Way",
            TargetEntrySlug = "colregs-give-way",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Two sailing vessels approach each other on different tacks. Who gives way?",
                    Choices = new() { "The faster vessel", "The boat on port tack", "The boat on starboard tack", "The smaller vessel" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 12: when sailing vessels are on different tacks, the port-tack vessel gives way."
                },
                new() {
                    Prompt = "When two power-driven vessels meet head-on, both should alter course to:",
                    Choices = new() { "Port", "Starboard", "Whichever is clearer", "Stay the course" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 14: both vessels alter course to starboard."
                },
                new() {
                    Prompt = "A sailing vessel overtaking a power vessel must:",
                    Choices = new() { "Stand on — sail has priority", "Keep clear of the power vessel", "Sound the horn", "Slow down" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 13: any overtaking vessel must keep clear. This rule trumps all others."
                },
                new() {
                    Prompt = "In a crossing situation between two power vessels, which gives way?",
                    Choices = new() { "The vessel with the other on her port side", "The vessel with the other on her starboard side", "The smaller vessel", "The vessel going faster" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 15: the vessel that has the other on her starboard side is the give-way vessel."
                },
                new() {
                    Prompt = "A sailboat with its engine engaged is, for purposes of the COLREGS:",
                    Choices = new() { "Still a sailing vessel", "A power-driven vessel", "A fishing vessel", "Exempt from the rules" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Even with sails up, a boat under engine is a power-driven vessel."
                },
                new() {
                    Prompt = "Rule 5 requires every vessel to:",
                    Choices = new() { "Fly a flag", "Maintain a proper lookout by sight and hearing at all times", "Carry a radar", "Use navigation lights at all times" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 5 — the lookout rule — is foundational."
                },
            }
        };
    }
}
