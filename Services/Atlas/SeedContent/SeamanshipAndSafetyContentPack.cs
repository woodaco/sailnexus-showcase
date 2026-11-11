using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Content pack covering the Seamanship and Safety pillars of the
/// Sailing Atlas. Contributes 22 codex entries (12 seamanship,
/// 10 safety), 100 glossary terms, and 5 mastery quizzes.
///
/// Sources cited throughout include:
///   - The Ashley Book of Knots, Clifford W. Ashley, 1944
///   - Chapman Piloting &amp; Seamanship, Elbert S. Maloney (68th ed, 2013)
///   - The Annapolis Book of Seamanship, John Rousmaniere, 2014
///   - US Sailing Safety at Sea, US Sailing, 2021
///   - World Sailing Offshore Special Regulations, World Sailing, 2024
///   - USCG Navigation Rules (COLREGS), USCG, 2023
/// </summary>
public class SeamanshipAndSafetyContentPack : IAtlasContentPack
{
    public string PackId => "20-seamanship-safety";

    // ───────────────────────────── ENTRIES ─────────────────────────────

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string pillar, string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, pillar, topic);

        // ═══════════════════════════════════════════════════════════════
        // SEAMANSHIP — Knots (7 entries)
        // ═══════════════════════════════════════════════════════════════

        yield return E("seamanship", "knots")
            .Slug("figure-eight-stopper")
            .Title("The Figure-Eight Stopper Knot")
            .Subtitle("The universal stopper knot every sailor ties first")
            .Summary("The figure-eight (ABoK #520) is the standard stopper knot on every sailboat. Tied at the end of a sheet or halyard, it prevents the line from running out through a block or clutch. It is easy to tie, easy to untie after loading, and bulkier than an overhand knot.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(4)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "stopper", "fundamentals")
            .Related("the-bowline-knot", "cleat-hitch", "reef-knot-and-square-knot")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Body(
@"## Why every line needs a stopper

On a sailboat, sheets and halyards run through blocks, clutches, and winches. Without a stopper knot at the bitter end, a released jib sheet can fly through the deck organizer and leave you with a flogging sail and no way to control it. Losing a halyard up the mast is worse — somebody has to go aloft.

The **figure-eight** (Ashley #520) is the stopper of choice because:

- It is **50% bulkier** than a simple overhand knot, so it jams reliably in blocks and fairleads.
- It **unties easily** even after heavy loading — unlike an overhand, which can fuse into a rock-hard lump.
- It takes **three seconds** to tie.

## How to tie it — step by step

1. Hold the line vertically, working end up.
2. Make a **single loop** away from you — the working end crosses over the standing part.
3. Bring the working end **behind** the standing part.
4. Pass the working end **through the loop** from front to back.
5. Pull both ends to dress the knot — you should see a clear figure-eight shape.

The finished knot has two distinct lobes, like the numeral 8 viewed from the side.

## Common mistakes

- **Tying an overhand instead.** An overhand knot (ABoK #515) looks similar when rushed, but it cinches down to a small, hard lump that is nearly impossible to untie after loading.
- **Not dressing the knot.** A sloppy figure-eight with twisted strands reduces the knot's effective diameter and can slip through a large-bore block.
- **Tying it too far from the end.** Leave about 3-4 inches (8-10 cm) of tail beyond the knot. Too short and the knot can capsize under vibration; too long and the excess line fouls.

## Where it belongs

- The bitter end of every **jib sheet**.
- The bitter end of every **spinnaker sheet and guy**.
- Any **halyard** that is not kept under load on a winch.
- The tails of **reefing lines** routed through the boom.

## Breaking strength

A figure-eight reduces the breaking strength of the line by roughly 20-25% at the knot — less than most other stopper knots. For a 7/16-inch (11 mm) double-braid polyester sheet rated at 6,200 lbs, the knot point fails at approximately 4,700-5,000 lbs. In practice, no jib sheet on a cruising boat ever sees loads approaching those numbers.")
            .Build();

        yield return E("seamanship", "knots")
            .Slug("clove-hitch")
            .Title("The Clove Hitch")
            .Subtitle("For fenders, temporary attachment, and the start of lashings")
            .Summary("The clove hitch (ABoK #1245) is a quick, easy-to-adjust hitch for attaching fender lines to lifelines, tying to pilings temporarily, and starting lashings. It holds well under steady load but can slip or work loose under intermittent loading — always back it up when it matters.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(4)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "fenders", "docking")
            .Prereqs("figure-eight-stopper")
            .Related("the-bowline-knot", "round-turn-two-half-hitches")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## What the clove hitch does

The clove hitch is two half-hitches stacked on top of each other around a rail, piling, or post. It is the fastest hitch to tie and the easiest to adjust — slide it along a lifeline to reposition a fender, or add a half-hitch to lock it in place. Sailors use it dozens of times per docking.

## When to use it

- **Fender lines on lifelines.** The clove hitch is the standard fender attachment. Tie it, adjust the fender height, add a half-hitch to lock.
- **Temporary attachment to a piling.** Quick turn around a piling while you sort out proper dock lines.
- **Starting a lashing.** The clove hitch is the foundation of many lashing patterns — it grips the spar to start, and you build from there.
- **Tying to a rail for a flag halyard or light line.**

## When NOT to use it

- **Any permanent or safety-critical attachment.** The clove hitch can slip or roll off the end of a smooth pole under cyclic loading.
- **Large-diameter posts relative to line size.** It needs friction to grip.
- **Heavy or shock loading.** Use a round turn and two half hitches or a bowline instead.

## How to tie it — two methods

### Method 1: Around an object (the standard way)

1. Pass the working end over the rail.
2. Cross over the standing part and go around the rail again.
3. Tuck the working end under the second turn.
4. Pull tight. The two turns should cross in an X on the front of the rail.

### Method 2: Dropped over a post (the fast way)

1. Make two identical loops in the line, both facing the same way.
2. Place the second loop behind the first.
3. Drop both loops over the post or bollard.
4. Pull both ends to tighten.

Method 2 is how experienced dock handlers tie fender lines in seconds: form the two loops in the air, drop them over the lifeline, done.

## The half-hitch backup

A clove hitch alone is a **temporary** knot. To make it semi-permanent, add a half-hitch around the standing part after the clove hitch. This is called a **clove hitch with a half-hitch** and is the proper finished fender attachment. Ashley recommends this as standard practice (ABoK #1245 note).")
            .Build();

        yield return E("seamanship", "knots")
            .Slug("reef-knot-and-square-knot")
            .Title("The Reef Knot (Square Knot)")
            .Subtitle("When it works, when it kills — and why it is not a bend")
            .Summary("The reef knot (ABoK #1402) ties two ends of the same line around a bundle — classically, the reef points of a mainsail. It is NOT a bend for joining two separate lines: it capsizes and spills under uneven load. Misuse of the reef knot has caused more dropped loads than any other knot in history.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "reef", "reefing")
            .Related("figure-eight-stopper", "sheet-bend")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## What the reef knot is FOR

The reef knot has exactly one correct purpose: tying two ends of the **same line** around a **cylindrical bundle** — originally the rolled-up belly of a reefed sail gathered against the boom and secured through reef points. Both ends of the line come from the same direction, the load is even and steady, and the bundle prevents capsizing.

The formula is ancient: **right over left, then left over right** (or the reverse — the point is that the two crossings alternate). The result is a flat, symmetrical knot that lies snug against the bundle and is easy to spill by pulling one end sharply.

## How to tie it

1. Take the two ends of the line — call them A and B.
2. Cross A over B, tuck A under B. Pull snug.
3. Now cross B over A, tuck B under A. Pull snug.
4. The finished knot should be flat and symmetrical, with both working ends exiting on the same side as their respective standing parts.

If the ends exit on opposite sides, you have tied a **granny knot** — a dangerous impostor that slips under load and jams under strain.

## When it FAILS

The reef knot **capsizes** — it flips into two half-hitches and slides apart — whenever:

- The two lines are **different diameters or materials**.
- The load is **not straight and even** on both standing parts.
- One end is **jerked or shock-loaded** while the other is slack.
- The knot is used to **join two separate lines** (this is a bend, and the reef knot is not a bend).

Ashley wrote bluntly in ABoK: 'There have probably been more lives lost as a result of using a Square Knot as a bend (to tie two ropes together) than from any other cause.'

## The correct alternative for joining two lines

If you need to join two lines of similar diameter, use a **sheet bend** (ABoK #1431). If the lines are different diameters, use a **double sheet bend**. If you need a loop, use a **bowline**. The reef knot is not a substitute for any of these.

## Modern use on boats

On modern boats with slab reefing, reef points are less common than they once were. But the reef knot still appears when:

- Tying **sail ties** (gaskets) around a furled sail on the boom.
- Bundling a sail on deck for a sail change.
- Tying **bandages** — the reef knot lies flat and is easy to spill for re-dressing.")
            .Build();

        yield return E("seamanship", "knots")
            .Slug("rolling-hitch")
            .Title("The Rolling Hitch")
            .Subtitle("The friction hitch that grips under load and slides when slack")
            .Summary("The rolling hitch (ABoK #1734) attaches a smaller line to a larger one (or to a spar) when the pull is parallel. It grips under tension but can be slid along when unloaded. The primary sailing use is transferring load off a jammed winch or taking strain off a sheet for repairs.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "friction", "rigging")
            .Prereqs("the-bowline-knot", "clove-hitch")
            .Related("clove-hitch", "anchor-bend")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Body(
@"## Why you need a friction hitch

Imagine a jib sheet is jammed in a self-tailer under full load. You cannot release the winch. The solution: tie a rolling hitch onto the loaded sheet with a separate line, take the new line to another winch, grind in the slack, and the original sheet goes slack enough to free it. This is the rolling hitch's signature move, and every offshore sailor should be able to do it blindfolded.

## How it works

The rolling hitch is a directional friction knot. Two turns wrap the host line (or spar) in the direction of the load, jamming against each other. A third turn crosses over and is finished with a half-hitch on the far side. When the line is loaded in the direction of the two jammed turns, friction locks it in place. When unloaded, it slides freely.

## How to tie it — step by step

Assume the host line runs left-right and the load will pull to the **left**:

1. Pass the working end **over** the host line from front to back.
2. Wrap **around** the host line **to the left** (toward the load) and come up on the front again — this is the first turn.
3. Wrap around a **second** time in the same direction, crossing **over** the first turn — this is the jamming turn.
4. Now pass the working end **to the right** (away from the load), cross over both turns, go around the host line once more, and tuck **under** this final crossing to form a half-hitch.
5. Pull the standing part toward the load to test. The two left-hand turns should bite into the host line.

## Where it belongs on a boat

- **Relieving a loaded sheet.** The classic use described above.
- **Snugging down a flag or burgee halyard** that vibrates in the wind.
- **Attaching a snubber to an anchor chain** when a chain hook is not available — wrap the nylon snubber around the chain with a rolling hitch, then cleat the snubber to a bow cleat.
- **Tensioning a lashing** along a spar.

## Limitations

- The rolling hitch **does not grip well on slippery modern lines** (Dyneema, Spectra). On high-modulus line, use a Prusik loop or a dedicated line grabber.
- It works in **one direction only.** If the load reverses, the knot slides.
- On a very thick host line relative to the hitch line, the turns may not develop enough friction. Keep the hitch line at least half the diameter of the host.")
            .Build();

        yield return E("seamanship", "knots")
            .Slug("sheet-bend")
            .Title("The Sheet Bend")
            .Subtitle("Joining two lines of different diameter — the bend every sailor needs")
            .Summary("The sheet bend (ABoK #1431) joins two lines, especially lines of different diameter. It is structurally identical to the bowline but formed in the bight of the larger line. For wet, slippery, or mismatched lines, the double sheet bend adds a second turn for security.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "bend", "joining")
            .Prereqs("the-bowline-knot")
            .Related("reef-knot-and-square-knot", "double-sheet-bend")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## The first knot in Ashley

The sheet bend is so essential that Clifford Ashley placed it as the very first knot in The Ashley Book of Knots. It is the correct knot for joining two separate lines — the job that the reef knot fatally fails at.

## How it works

The larger (or stiffer) line forms a **bight** — a U-shaped loop. The smaller line passes up through the bight, around the back of both legs of the bight, and tucks under its own standing part. The nip of the smaller line against the bight creates friction; the geometry prevents capsizing as long as both free ends exit on the **same side** of the knot.

## How to tie it — step by step

1. Form a **bight** in the thicker line — fold the end back to form a U.
2. Pass the working end of the thinner line **up through** the bight from below.
3. Go **around the back** of both legs of the bight (behind the U).
4. Tuck the working end **under its own standing part** but **over** the bight. Both tails should be on the same side.
5. Pull all four parts to dress the knot.

## Critical rule: tails on the same side

If the free ends exit on opposite sides, the knot becomes a **left-handed sheet bend**, which is significantly weaker and can slip. Always verify both tails are on the same side of the finished knot.

## Strength

The sheet bend retains approximately 45-55% of the weaker line's rated breaking strength. It is not the strongest bend in existence, but it is the fastest to tie and the easiest to inspect visually.

## The double sheet bend

When lines are markedly different in diameter, wet, or made of slippery synthetic material, a **double sheet bend** provides additional security. The only difference: in step 3, take the thinner line around the bight **twice** before tucking under. The second turn adds friction without meaningfully reducing strength.

## When to use it on a boat

- **Extending a dock line** by bending two lines together.
- **Joining a heaving line to a heavier mooring line** — the heaving line is the smaller rope.
- **Bending a sail to a halyard** in traditional rigs where the halyard ends in a rope tail.
- **Any situation where you would wrongly reach for a reef knot.** If the two ends come from different lines, use a sheet bend.")
            .Build();

        yield return E("seamanship", "knots")
            .Slug("anchor-bend")
            .Title("The Anchor Bend (Fisherman's Bend)")
            .Subtitle("The best knot for tying a line to an anchor ring")
            .Summary("The anchor bend (ABoK #1723) passes the working end through the anchor ring twice before finishing with a half-hitch, creating a knot that tightens under load and resists the cyclic jerking of an anchor rode. It is the standard for attaching a nylon rode to an anchor shackle or ring.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(4)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "anchoring", "rode")
            .Prereqs("the-bowline-knot")
            .Related("anchoring-basics", "anchoring-scope-and-technique", "round-turn-two-half-hitches")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Body(
@"## Why not just a bowline?

Many sailors tie a bowline through the anchor ring and call it done. A bowline works, but it has a weakness at the anchor: the cyclic loading of waves, tide changes, and wind shifts can work the bowline loose over time, especially in stiff nylon line. The anchor bend solves this with an extra round turn through the ring that traps the working end under tension.

## How to tie it — step by step

1. Pass the working end through the anchor ring (or shackle eye).
2. Pass it through the ring a **second time**, forming a round turn — two full wraps through the ring.
3. Bring the working end across the standing part.
4. Tuck the working end **under both turns** of the round turn and over the standing part — this is the critical step that distinguishes the anchor bend from a simple round turn and two half hitches.
5. Finish with a **half-hitch** around the standing part for security.
6. For permanent installations, **seize the tail** to the standing part with twine or a cable tie.

## Why the double pass matters

The two turns through the ring distribute the load across a wider contact area, reducing chafe. More importantly, the working end is trapped between the turns and the standing part under load. As the rode tightens, the knot grips harder — the opposite of what happens with knots that rely on friction alone.

## Where to use it

- **Nylon anchor rode to anchor ring or shackle.** This is the anchor bend's primary purpose.
- **Dinghy painter to a bow ring.**
- **Any line attached to a ring or eye where cyclic loading is expected.**

## The name confusion

Despite being called a 'bend,' the anchor bend is technically a **hitch** — it ties a line to an object, not to another line. Ashley noted this misnomer (ABoK #1723) but kept the traditional name. The alternative name 'fisherman's bend' is equally established.

## For all-chain rodes

If your rode is all chain, the chain connects to the anchor with a **shackle**, not a knot. The anchor bend is for **rope rodes** or the rope-to-chain splice junction in mixed rodes. Always mouse the shackle pin with seizing wire to prevent it from unscrewing.")
            .Build();

        yield return E("seamanship", "knots")
            .Slug("round-turn-two-half-hitches")
            .Title("Round Turn and Two Half Hitches")
            .Subtitle("The quick, reliable hitch for docking, towing, and general attachment")
            .Summary("A round turn and two half hitches (ABoK #1720) is one of the most versatile hitches on a boat. The round turn absorbs load and reduces friction on the hands while tying; the two half hitches lock the line in place. Fast to tie, easy to untie, and strong enough for docking.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(4)
            .Visual(CodexVisualKind.Diagram)
            .Tags("knots", "docking", "hitch")
            .Related("clove-hitch", "anchor-bend", "the-bowline-knot")
            .Citation("The Ashley Book of Knots", "Clifford W. Ashley", 1944)
            .Body(
@"## Why the round turn matters

Compare two scenarios. In the first, you are trying to tie a half hitch around a bollard while holding the full weight of a drifting boat — impossible with bare hands in any wind. In the second, you take a round turn (a full 360-degree wrap) around the bollard first. The friction of that single round turn absorbs most of the load, freeing your hands to tie the half hitches calmly.

This is the genius of the round turn and two half hitches: the **round turn does the work** while you finish the knot.

## How to tie it

1. Pass the working end **around** the post, ring, or bollard — all the way around, 360 degrees. This is the round turn.
2. Bring the working end across the standing part and tuck it under to form a **half hitch**.
3. Repeat: cross the standing part again and tuck under to form a **second half hitch** in the same direction.
4. Pull snug. Both half hitches should nestle against each other.

## When to use it

- **Docking to a piling, ring, or bollard** when a cleat is not available.
- **Tying a dinghy painter to a dock ring.**
- **Securing a tow line** to a towing post or bitt.
- **Any attachment to a ring, rail, or post** where moderate to heavy loads are expected.

## How it compares

| Knot | Speed | Security | Adjustable? | Unties under load? |
|---|---|---|---|---|
| Clove hitch | Very fast | Fair (slips) | Yes | No |
| Round turn + 2 half hitches | Fast | Good | No | Easy after unloading |
| Bowline | Moderate | Excellent | No | Easy |

The round turn and two half hitches sits between the quick-but-insecure clove hitch and the bomb-proof-but-slower bowline. For most docking and temporary attachment work, it is the best compromise.

## Tips

- The two half hitches are identical — each one is the working end crossing over the standing part and tucking under. If you accidentally alternate direction, you get a clove hitch on the standing part, which is less secure.
- For heavy loads or overnight docking, add a **third half hitch** for extra insurance.
- Always leave enough tail — at least 6 inches (15 cm) — to prevent the knot from working loose.")
            .Build();

        // ═══════════════════════════════════════════════════════════════
        // SEAMANSHIP — Sail handling, anchoring, docking (5 entries)
        // ═══════════════════════════════════════════════════════════════

        yield return E("seamanship", "sail-trim")
            .Slug("reefing-the-mainsail")
            .Title("Reefing the Mainsail")
            .Subtitle("Slab reefing, in-mast furling, in-boom furling — reducing sail before you wish you had")
            .Summary("Reefing reduces mainsail area to match increasing wind. Slab reefing (the most common method) uses pre-sewn reef cringles and reef lines to fold a horizontal band of sail along the boom. The golden rule: reef before you need to. If you are thinking about it, you are already late.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("sail-trim", "reefing", "heavy-weather", "mainsail")
            .Prereqs("points-of-sail", "sail-force-basics")
            .Related("heaving-to", "sail-trim-upwind")
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("Stress-Free Sailing", "Duncan Wells", 2015)
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Body(
@"## The golden rule

**Reef early.** If you are wondering whether you should reef, the answer is yes. The penalty for reefing too early is a slightly slower boat for 20 minutes until you shake the reef out. The penalty for reefing too late is a dangerous wrestle with a flogging sail in 30 knots, a torn mainsail, or a broach.

A common guideline: **reef when sustained wind reaches 15-18 knots apparent for a cruising boat**, or when the boat is heeled past 20 degrees and the helm feels heavy. Most modern cruisers have two or three reef points. Racing boats push the limits further, but the principle is the same — sail fast, not flat.

## Slab reefing (jiffy reefing) — the standard method

### Equipment

Each reef has two **cringles** — reinforced eyes sewn into the sail:

- A **tack cringle** at the luff (forward edge), near the boom.
- A **clew cringle** at the leech (aft edge), near the boom.

A **reef line** runs from the boom, up through the clew cringle, and back down to a block on the boom, then forward to a clutch or winch in the cockpit. The tack cringle is secured by a **horn** on the gooseneck or a separate tack line.

### Procedure — single slab reef

1. **Head up slightly** to a close reach to reduce load on the sail.
2. **Ease the mainsheet** and **vang** to de-power the sail.
3. **Lower the halyard** until the tack cringle reaches the boom. Hook the tack cringle over the **reef horn** at the gooseneck (or tension the tack reef line).
4. **Re-tension the halyard.** The luff should be taut from the new, lower tack to the head.
5. **Tension the reef line** to pull the clew cringle down to the boom. Winch it tight — the new clew must be as taut as the original.
6. **Trim the mainsheet** and resume course.
7. **Tidy the excess sail.** The loose belly of sail below the reef can be rolled and tied to the boom with sail ties through the intermediate reef points, or it can hang — unsightly but functional.

### Going from first reef to second

Repeat the same process using the second set of cringles and the second reef line. On a well-set-up boat with all reef lines led to the cockpit, a practiced crew can put in a reef in under two minutes without leaving the cockpit.

## In-mast furling

The mainsail rolls into a slot in the mast. Advantages: reef from the cockpit with one line, infinitely adjustable area. Disadvantages: the sail must be **flat-cut** (no battens, no roach), so it is less powerful; the furling mechanism adds weight and complexity aloft; a jam means you cannot reduce sail at all. Common on charter boats and some cruisers (Jeanneau, Beneteau).

## In-boom furling

The sail rolls into the boom around a mandrel. Advantages: allows **fully-battened sails with roach**, better sail shape than in-mast, reefs from the cockpit. Disadvantages: complex, expensive, heavy boom, and the mechanism requires careful maintenance. Seen on higher-end cruisers (Hallberg-Rassy, Oyster, some Bavarias).

## Reef progression in rising wind

| Apparent wind | Action (typical 38-42 ft cruiser) |
|---|---|
| 15-18 kt | First reef in main, reduce genoa to 90% |
| 20-25 kt | Second reef in main, roll genoa to staysail size |
| 25-30 kt | Third reef (or trysail), storm jib or deeply rolled genoa |
| 30+ kt | Consider heaving-to or deploying storm sails |

These are guidelines, not rules. Boat size, displacement, rig type, and sea state all change the numbers. The constant is the principle: **reduce sail in stages, early, and keep the boat balanced.**")
            .Build();

        yield return E("seamanship", "sail-trim")
            .Slug("heaving-to")
            .Title("Heaving-To")
            .Subtitle("The pause button of sailing — how to stop and rest mid-ocean")
            .Summary("Heaving-to parks a sailboat in a stable, roughly stationary attitude by backing the jib, sheeting the main, and lashing the tiller to leeward. The boat drifts slowly (1-2 knots) and the motion calms dramatically. It is used for cooking, resting, waiting for weather, or riding out a storm.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("sail-trim", "heavy-weather", "tactics", "storm")
            .Prereqs("points-of-sail", "reefing-the-mainsail")
            .Related("man-overboard-basics")
            .Citation("Heavy Weather Sailing", "Adlard Coles / Peter Bruce", 2008)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## What heaving-to looks like

A hove-to boat sits at roughly 50-60 degrees off the wind, barely moving forward (1-2 knots), drifting gently to leeward. The backed jib tries to push the bow downwind; the main tries to push it upwind; the rudder is lashed to leeward (toward the mainsail). These three forces balance, and the boat parks herself.

The motion change is immediate and dramatic. A boat that was heeled, pounding, and throwing spray suddenly sits nearly upright in comparative calm. The slick of disturbed water to windward (the 'wake' of the drift) partially flattens incoming waves.

## How to heave-to — step by step

Starting from a **close-hauled** course on starboard tack:

1. **Tack the boat** — push the tiller to leeward (or turn the wheel to windward) as you would to tack.
2. **Do NOT release the jib sheet.** Leave the jib cleated on the original (now windward) side. As the bow comes through the wind, the jib will be **backwinded** — filling on the wrong side.
3. **Trim the mainsail** to about halfway — not fully sheeted, not fully eased.
4. **Lash the tiller to leeward** (toward the mainsail) or turn the wheel and lock it to windward. This forces the rudder to try to head up into the wind.
5. The boat will find her balance. She may hunt slightly — rounding up as the main overpowers the jib, then falling off as the jib backfills — but the oscillation should be small and gentle.

## When to use it

- **Lunch, coffee, or a rest.** Heaving-to in moderate conditions frees the whole crew.
- **Waiting for a tide change or daylight** before entering a harbor.
- **A sail change.** Heaving-to while you hank on a new headsail is vastly safer than doing it underway.
- **Man overboard recovery.** Heaving-to immediately after the MOB stops the boat near the victim.
- **Heavy weather.** In gale conditions with reefed main and storm jib, heaving-to can be the safest tactic. The boat drifts at 1-2 knots and the slick to windward smooths breaking waves.

## Tuning the balance

Every boat heaves-to differently. The variables are:

- **Jib size.** A smaller jib heaves-to better — a full genoa may overpower the rudder. Roll the genoa to about 50% for best results.
- **Main trim.** More main = more tendency to head up. Ease the main if the boat rounds up too aggressively.
- **Helm position.** More tiller to leeward = more tendency to head up.

## Boats that do not heave-to well

Some modern fin-keel, spade-rudder designs with small mainsails and large genoas struggle to heave-to. Catamarans are generally poor at it. These boats may need a **storm jib set as a riding sail aft** or a different tactic (lying ahull, running off, deploying a drogue).")
            .Build();

        yield return E("seamanship", "sail-trim")
            .Slug("sail-trim-upwind")
            .Title("Sail Trim Upwind")
            .Subtitle("Mainsail shape, traveler, backstay, jib lead — the art of going to weather")
            .Summary("Upwind sail trim is about shaping two airfoils — the main and the jib — so they produce maximum forward drive with minimum drag. Draft position, twist, slot width, and the balance between pointing and footing are the variables; telltales, heel angle, and boat speed are the feedback.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("sail-trim", "upwind", "telltales", "performance")
            .Prereqs("points-of-sail", "apparent-vs-true-wind", "sail-force-basics")
            .Related("reefing-the-mainsail")
            .Citation("North Sails Trim Guide", "North Sails", 2020)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Body(
@"## The two sails, the slot, and the groove

Upwind, the jib and the mainsail work as a **pair**. Air accelerates through the **slot** between them — the gap between the leech of the jib and the leeward side of the main. Too narrow a slot chokes the airflow and stalls the main. Too wide a slot loses the acceleration benefit.

The goal of upwind trim is to keep the boat in the **groove** — the narrow band of heading where both sails are working efficiently, the boat is moving fast, and the helm is light.

## Telltales: the feedback system

Every well-trimmed jib has telltales on both sides of the luff — short ribbons of yarn or nylon tape 8-12 inches aft of the headstay, spaced vertically at one-third intervals.

- **Both streaming aft:** the sail is trimmed correctly.
- **Windward telltale lifting or fluttering:** the sail is **under-trimmed** (too loose) or the boat is pointing too high. Either bear off or trim the sheet.
- **Leeward telltale fluttering or stalled:** the sail is **over-trimmed** (too tight) or the boat is pointing too low. Either head up or ease the sheet.

The mainsail leech should have telltales too — short ribbons at each batten pocket, streaming aft. If they stall (disappear behind the leech), the main is too tight.

## The five controls

### 1. Jib sheet tension
Controls the **angle of attack** and **draft depth** of the jib. Tighter = more power but a narrower groove; looser = less power but more forgiving.

### 2. Jib lead position (fore-and-aft)
Moves the jib sheet fairlead forward or aft. This controls **twist** — the difference in trim angle between the top and bottom of the sail. Move the lead forward to reduce twist (in light air or smooth water). Move it aft to add twist (in heavy air or chop, to spill power from the top of the sail).

### 3. Mainsheet
Controls both the **angle** of the boom and the **leech tension** of the main. Tight mainsheet = tight leech = more power (and more heel). Ease the mainsheet to twist the top of the main open and spill power.

### 4. Traveler
Moves the mainsheet attachment point to windward or leeward without changing leech tension. Traveler up = more power and pointing ability. Traveler down = depowers the main without changing leech shape.

### 5. Backstay tension
Bends the mast, which **flattens the main** and **tightens the headstay** (reducing jib sag and making the jib flatter). More backstay = flatter sails = less power = better for heavy air.

## Pointing vs footing

Pointing high means sailing as close to the wind as possible. Footing means bearing off a few degrees for more speed. There is no single right answer — it depends on the conditions:

- **Flat water, moderate wind:** Point high, tight sails, traveler up.
- **Chop or waves:** Foot off 5-10 degrees, ease sails slightly, let the boat drive through the waves.
- **Light air:** Foot for speed. A fast boat makes its own apparent wind, which shifts forward, letting you gradually point higher.
- **Heavy air:** Depower with backstay, traveler down, mainsheet eased. If still overpowered, reef.")
            .Build();

        yield return E("seamanship", "anchoring")
            .Slug("anchoring-scope-and-technique")
            .Title("Anchoring: Scope, Technique, and Holding")
            .Subtitle("Scope calculation, setting the hook, overnight security, and what to do when the wind pipes up")
            .Summary("Anchoring well is the most important seamanship skill for a cruiser. The core variables are scope ratio (rode length to depth), bottom composition, and the technique used to set the anchor. A 7:1 scope on chain in good sand is the baseline. Every deviation from that baseline requires understanding why.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("anchoring", "scope", "rode", "holding")
            .Prereqs("anchoring-basics")
            .Related("anchor-bend", "line-handling-basics")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("The Complete Anchoring Handbook", "Alain Poiraud", 2008)
            .Body(
@"## Scope: the single most important variable

**Scope** is the ratio of rode (anchor line) paid out to the vertical distance from the bow roller to the seabed. That vertical distance is the water depth **plus** the height of the bow roller above the waterline (freeboard at the bow, typically 4-6 feet on a cruising sailboat).

### Why scope matters

An anchor holds by digging into the bottom and resisting a **horizontal** pull. If the rode angle at the seabed is steep (short scope), the pull lifts the anchor out of the bottom. If the angle is shallow (long scope), the pull is nearly horizontal and the anchor digs deeper.

| Scope | Rode angle at bottom | Holding power (relative) |
|---|---|---|
| 3:1 | ~18 degrees | Poor — acceptable for lunch stops in calm |
| 5:1 | ~11 degrees | Good — the cruising minimum in fair weather |
| 7:1 | ~8 degrees | Excellent — the standard for overnight anchoring |
| 10:1 | ~6 degrees | Maximum — for storms or uncertain bottom |

### The scope formula

**Rode length = Scope ratio x (water depth + bow height)**

Example: Anchoring in 15 feet of water with 5 feet of bow height at 7:1 scope:
Rode = 7 x (15 + 5) = **140 feet**

Always account for tidal range — if the tide will rise 4 feet overnight, add that to the depth.

## All-chain vs rope-and-chain

### All-chain rode

Chain is heavy — it hangs in a **catenary** (a downward curve) that absorbs shock loads and ensures the pull at the anchor is nearly horizontal even at shorter scopes. Most cruising boats over 30 feet use all-chain rodes (typically 200-300 feet of 5/16-inch or 3/8-inch BBB or G43 high-test chain).

With all-chain, a scope of **5:1 is adequate** in moderate conditions because the catenary does the work that extra scope does with rope. In heavy weather, the catenary straightens and scope becomes critical again — pay out to 7:1 or more.

### Rope-and-chain

A mixed rode — typically 15-30 feet of chain at the anchor end followed by nylon rope — is lighter and easier to handle. The nylon acts as a **shock absorber** that chain alone cannot provide. Scope must be at least **7:1** because rope floats and does not form a catenary.

## Setting the anchor — the procedure

1. **Survey the anchorage.** Note depth, bottom type (check the chart — sand and mud hold best), swing radius, and other boats.
2. **Motor slowly upwind or upcurrent** to the spot where you want the anchor to lie.
3. **Stop the boat.** Let her drift back or reverse gently.
4. **Lower the anchor to the bottom** — do not throw it. Let it down on the windlass or by hand.
5. **Pay out rode** as the boat drifts or reverses. Do not pile rode on top of the anchor.
6. **At the desired scope, cleat the rode** and let the boat load the anchor.
7. **Set the anchor** by backing down under power — start at idle, increase to 1,500-2,000 RPM for 15-30 seconds. Watch your transits (two fixed objects on shore in line): if the boat is not dragging, the transits will hold steady.
8. **Set an anchor alarm** on the chartplotter. A GPS anchor alarm that beeps if the boat moves more than a set radius is the single best sleeping aid in the cruising inventory.

## The snubber

With an all-chain rode, the chain is **inelastic** — shock loads from gusts and waves go straight to the windlass, which is not designed for it. A **snubber** is a length of nylon line (20-30 feet) with a chain hook at one end and a cleat connection at the other. Hook it to the chain at the bow roller, pay out a few feet of chain so the snubber takes the load, and cleat the snubber to a bow cleat. The nylon absorbs shocks, the windlass is unloaded, and the boat rides more quietly.

## Anchor types and bottom

- **Sand and firm mud:** New-generation anchors (Rocna, Mantus, Ultra, Spade) set quickly and hold tenaciously. Older designs (CQR, Bruce, Delta) hold adequately but require more scope.
- **Grass or weed:** Most anchors struggle. The Rocna and Mantus have a roll-bar that helps them cut through and reach the substrate.
- **Rock or coral:** A Danforth (Fortress) with its thin flukes can wedge into crevices. In coral, always use a trip line.
- **Soft mud:** CQR and Bruce types penetrate well but can pull out if the load reverses sharply. New-generation anchors are superior here too.")
            .Build();

        yield return E("seamanship", "docking")
            .Slug("docking-in-wind-and-current")
            .Title("Docking in Wind and Current")
            .Subtitle("Spring lines, approach angles, prop walk, and the art of getting alongside without damage")
            .Summary("Docking a sailboat in wind or current is the skill that separates confident sailors from anxious ones. The principles are simple: always approach into the wind or current when possible, use spring lines to pivot the boat, understand your prop walk, and go slowly. Speed is the enemy.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("docking", "spring-lines", "prop-walk", "seamanship")
            .Prereqs("anchoring-basics")
            .Related("line-handling-basics", "round-turn-two-half-hitches", "clove-hitch")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## First principles

1. **Approach into the wind or current** (whichever is stronger). This gives you a natural brake — the boat slows as you reduce power.
2. **Go slowly.** You can always add power; you cannot take back momentum. As the old saying goes: 'Never approach a dock faster than you are willing to hit it.'
3. **Have all lines and fenders ready BEFORE the approach.** Once you are committed, there is no time to rig fenders.
4. **Understand prop walk.** Most boats with right-hand propellers have the stern kick to port in reverse. This is either your best friend or your worst enemy depending on which side you dock on.

## The four dock lines

A properly docked boat uses four lines:

- **Bow line:** From the bow cleat forward to a piling or cleat on the dock ahead of the boat.
- **Stern line:** From the stern cleat aft to a piling or cleat behind the boat.
- **Forward spring line:** From the bow area **aft** to a dock cleat near amidships. Prevents the boat from surging forward.
- **After spring line:** From the stern area **forward** to a dock cleat near amidships. Prevents the boat from surging aft.

Springs are the most important lines for holding a boat alongside, yet many recreational sailors skip them. In any tidal area, spring lines prevent the boat from moving fore and aft as the current reverses.

## Approach angles

### Wind blowing you off the dock (offshore wind)

This is the easiest scenario. Approach at a **30-40 degree angle** to the dock, aiming to bring the bow in first. As the bow touches (fender first), step ashore or pass the after spring line. Put the engine in forward with the helm turned toward the dock — the spring line holds the stern, and the engine and rudder pivot the stern in.

### Wind blowing you onto the dock (onshore wind)

This is the hardest scenario. The wind is trying to push you in faster than you want to go. Approach on a **nearly parallel course**, very slowly, with fenders deployed along the entire exposed side. Use reverse to control speed. Get the spring line on first, then use it to control the boat while securing the remaining lines.

### Wind on the bow (headwind)

Motor in slowly — the wind is your brake. Approach nearly parallel to the dock. Easy.

### Wind on the stern (tailwind)

Difficult. The wind accelerates you. Use reverse early and often. Consider circling to approach from the other direction if possible.

## Springing off — leaving the dock

The most elegant departure technique:

1. Rig a **single after spring line** from a stern cleat to a dock cleat near the bow.
2. Remove all other lines.
3. Fender the bow quarter heavily.
4. Put the engine in **forward** with the helm turned **toward the dock.**
5. The spring line holds the bow; the propeller thrust pushes the stern out away from the dock.
6. When the stern is well clear (30-45 degrees off the dock), shift to neutral, retrieve the spring line, and reverse away.

This technique lets you leave a tight slip even with wind pinning you to the dock.

## Prop walk — use it, do not fight it

Most sailboat engines rotate the propeller clockwise in forward (right-hand prop). In **reverse**, the prop walk pulls the stern to **port**. This means:

- **Docking port-side-to** is easier: reverse pulls the stern toward the dock.
- **Docking starboard-side-to** is harder: reverse pushes the stern away from the dock.

Every boat handles differently. Spend 30 minutes in open water practicing tight turns, reverse handling, and stopping distances in various wind conditions. This is the cheapest insurance against docking damage.")
            .Build();

        yield return E("seamanship", "docking")
            .Slug("line-handling-basics")
            .Title("Line Handling: Coiling, Heaving, Cleating, and Winching")
            .Subtitle("The hand skills that make everything else on a boat work smoothly")
            .Summary("Good line handling is the foundation of seamanship. Knowing how to coil a line so it runs free, heave a line accurately, secure a line on a cleat, and use a winch safely separates competent crew from passengers. These are motor skills that require practice, not just reading.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("line-handling", "coiling", "winch", "cleat", "fundamentals")
            .Related("cleat-hitch", "figure-eight-stopper", "docking-in-wind-and-current")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## Coiling a line

A tangled line at the wrong moment can be dangerous. Every line on a boat should be coiled and hung or stowed when not in use.

### Three-strand (laid) rope

Coil clockwise — **with the lay** (the twist direction of the rope). Each loop should be roughly the same diameter (arm-span for dock lines, smaller for halyards). Give each loop a slight clockwise twist with your fingers as you form it to prevent figure-eights.

### Double-braid rope

Modern braided rope has no lay, so it resists coiling into neat circles. The technique: form **figure-eight coils** instead of round coils. Alternate each loop forward and back. This eliminates the twist that causes kinks.

### Finishing the coil

Wrap the working end three or four times around the top of the coil, pass a bight through the top, and loop it over the coil. Hang on a cleat or hook. On a sailboat, halyards are coiled and hung from their cleats; dock lines are coiled and stowed in cockpit lockers.

## Heaving a line

Throwing a line to a dock hand, a piling, or a crew member on another boat is a specific skill:

1. **Coil the line loosely** in your non-throwing hand — 6-8 large loops.
2. **Split the coil.** Take the upper half (connected to the working end you will throw) in your throwing hand.
3. **Swing underhand** and release at about 45 degrees upward, letting the coils fly.
4. The lower coil in your non-throwing hand should pay out freely. If it tangles, the throw fails.

Practice: a good heave should reach 30-40 feet consistently.

## Securing a line on a cleat

The **cleat hitch** is a fundamental skill (covered in its own entry), but here are the principles:

1. Take a full **round turn** around the base of the cleat.
2. Make **figure-eight crosses** over the horns — at least two.
3. Finish with a **locking hitch** — a turn where the loop is flipped under itself. This prevents the line from working loose.
4. Do NOT pile extra turns on a cleat. Two figure-eights and a locking hitch is sufficient. Extra turns make the line impossible to release under load.

## Using a winch safely

### Loading the winch

1. Take **three clockwise turns** around the drum (looking down). Always clockwise — a winch is designed to grip in one direction.
2. Keep turns low and neat — overlapping turns on a winch can lock and jam catastrophically under load.
3. **Never wrap the line around your hand** when loading a winch. A sudden gust can load the line to hundreds of pounds instantly, and a hand trapped in a winch turn can be crushed.

### Grinding

1. Insert the winch handle in the top socket.
2. **Tail** the line (pull the slack side) with one hand while grinding with the other, or use a self-tailing winch.
3. Grind until the sail is trimmed to the desired shape.

### Easing a line under load

1. Keep at least **two turns** on the drum.
2. Take the tail in your hand — **never let go of the tail.**
3. Ease the tail slowly, letting the friction of the drum control the load.
4. **Never uncleat a loaded line and try to hold it by hand.** The load will rip it through your hands and cause rope burns or worse.

### The riding turn

If turns overlap on a winch drum, the upper turn can trap the lower turn — this is a **riding turn** and it locks the line immovably. The solution: tie a rolling hitch on the loaded side of the line, take the rolling hitch line to another winch, transfer the load, and clear the jam. This is why the rolling hitch is indispensable.")
            .Build();

        // ═══════════════════════════════════════════════════════════════
        // SAFETY & EMERGENCY (10 entries)
        // ═══════════════════════════════════════════════════════════════

        yield return E("safety", "emergency-gear")
            .Slug("pfd-types-and-selection")
            .Title("PFDs: Types, Selection, and When to Wear Them")
            .Subtitle("Type I through V, inflatable vs foam, auto vs manual — the life jacket decision tree")
            .Summary("The USCG classifies personal flotation devices into Types I-V. Type I (offshore) provides the most buoyancy and turns unconscious wearers face-up; Type III (flotation aid) is the most comfortable for active sailing. Inflatable PFDs are compact and cool but require maintenance. The best PFD is the one you are actually wearing.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("safety", "pfd", "life-jacket", "uscg")
            .Related("harnesses-and-tethers", "man-overboard-basics")
            .Citation("USCG PFD Selection Guide", "US Coast Guard", 2023)
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Citation("World Sailing Offshore Special Regulations", "World Sailing", 2024)
            .Body(
@"## The USCG type system

### Type I — Offshore life jacket
- **Buoyancy:** 22 lbs (adult), 11 lbs (child).
- **Designed to:** Turn an unconscious wearer face-up in rough water.
- **Best for:** Open ocean, remote water, situations where rescue may be delayed.
- **Typical form:** Bulky vest or bib. Not comfortable for active sailing.

### Type II — Near-shore buoyant vest
- **Buoyancy:** 15.5 lbs (adult).
- **Designed to:** Turn some unconscious wearers face-up in calm water.
- **Best for:** Calm, inland waters where quick rescue is likely.
- **Typical form:** The classic orange horseshoe-collar vest. Inexpensive.

### Type III — Flotation aid
- **Buoyancy:** 15.5 lbs (adult).
- **Designed to:** Keep a conscious wearer floating upright. Will NOT reliably turn an unconscious wearer face-up.
- **Best for:** Active watersports, dinghy sailing, coastal sailing in fair weather.
- **Typical form:** Vest or jacket. The most comfortable and most commonly worn type.

### Type IV — Throwable device
- **Not worn.** Ring buoys, horseshoe buoys, throwable cushions.
- **Required:** Every recreational vessel 16 feet and longer must carry at least one Type IV device.

### Type V — Special-use device
- **Covers:** Inflatable PFDs, deck suits, hybrid PFDs, and sailboard harnesses.
- **Must be worn to count** as a PFD — they do not meet requirements stowed in a locker.
- Most **inflatable PFDs** are Type V, approved for the activity on the label (typically equivalent to Type I, II, or III performance when inflated).

## Inflatable vs foam

### Foam PFDs
- Always buoyant — no mechanism to fail.
- Bulkier and hotter.
- No maintenance required beyond inspection.
- Best for: children, non-swimmers, anyone who might be unconscious.

### Inflatable PFDs
- Compact and comfortable when not inflated — easy to wear all day.
- Use a CO2 cartridge fired by pulling a manual toggle or by an automatic hydrostatic mechanism.
- **Require maintenance:** CO2 cartridge must be checked (not discharged, not corroded); auto-inflate mechanism must be armed; oral inflation tube must work.
- **Do not work if not armed, not worn, or the cartridge is spent.**
- Best for: experienced sailors who maintain their gear.

### Automatic vs manual inflatable
- **Automatic (hydrostatic):** A water-soluble tablet or membrane triggers inflation when submerged. Good for unconscious wearers.
- **Manual:** Requires pulling a toggle. Better for sailors in wet cockpits who do not want accidental inflation from spray.

## When to wear a PFD

US Sailing's Safety at Sea seminars teach a simple rule: **always**. The World Sailing Offshore Special Regulations (OSR 5.01) require PFDs to be worn at all times on deck on Category 1-4 offshore races. For cruising, the practical guidelines are:

- **Always at night** — falling overboard unnoticed at night is the most common fatal scenario.
- **Always in heavy weather** — Force 5 and above, or whenever the boat is reefed.
- **Always when single-handed** — there is no rescue if you go over.
- **Always for children and non-swimmers** — no exceptions.
- **Always when you feel you should** — trust the instinct.

## Brands and models (representative, not exhaustive)

- **Spinlock Deckvest:** The offshore racing standard. Type V, 170N or 275N, integral harness, sprayhood, light, and AIS beacon pocket.
- **Mustang Survival MIT:** Popular manual and auto inflatable series.
- **Crewsaver ErgoFit:** 190N auto-inflate with harness.
- **Astral (foam):** Comfortable Type III for dinghy and coastal sailing.

## The bottom line

The statistics are stark: in over 80% of drowning fatalities in recreational boating, the victim was **not wearing a PFD**. The best PFD is the one you wear. If a bulky Type I sits in the locker while you sail without it, it is useless. Buy a comfortable inflatable, maintain it, and wear it.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("harnesses-and-tethers")
            .Title("Harnesses and Tethers")
            .Subtitle("Jacklines, ISO 12401, tether length, and staying on the boat")
            .Summary("The safest way to survive a man-overboard situation is to not go overboard. Harnesses and tethers, clipped to jacklines running fore-and-aft along the deck, keep crew attached to the boat. ISO 12401 governs construction; World Sailing OSR specifies requirements. A tether must not allow you to reach the water.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("safety", "harness", "tether", "jackline", "offshore")
            .Prereqs("pfd-types-and-selection")
            .Related("man-overboard-basics")
            .Citation("World Sailing Offshore Special Regulations", "World Sailing", 2024)
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Citation("ISO 12401:2009 Small Craft Deck Safety Harness", "ISO", 2009)
            .Body(
@"## The philosophy: stay on the boat

Every MOB recovery is a lottery. Even in daylight, calm seas, with a trained crew, recovering a person from the water is difficult and slow. At night, in heavy weather, with a short-handed crew, it may be impossible. The harness and tether system exists to ensure the MOB never happens.

## Harnesses

Modern offshore PFDs (Spinlock Deckvest, Crewsaver ErgoFit, Mustang Ocean) integrate the harness with the life jacket — a single garment does both jobs. The harness has a **stainless steel D-ring** on the chest to which the tether clips.

Standalone harnesses (worn over or under foul-weather gear) are still common. The critical requirement: the harness must distribute load across the chest and shoulders, not concentrate it on the waist. A crotch strap prevents the harness from riding up and the wearer from sliding out.

## Tethers

A tether is a short line with a snap hook at each end — one clips to the harness D-ring, the other to a jackline, U-bolt, or padeye on the boat.

### ISO 12401 requirements

- Maximum length: **2 meters (6 ft 6 in)** including hooks.
- Hooks must be **self-closing** and capable of withstanding a drop-test load.
- An **overload indicator** (colored thread or flag in the stitching) shows whether the tether has been shock-loaded and should be replaced.

### Single vs double tether

- **Single tether:** One hook to the boat, one to the harness. Simple but requires unclipping to move past an obstruction — and for that moment, you are unattached.
- **Double tether (Y-tether):** Two hooks to the boat (on separate legs), one common end to the harness. You can always keep one hook attached while moving the other. **This is the offshore standard.**

### Short tether vs long tether

Many double tethers have one **short leg** (~1 meter) and one **long leg** (~2 meters). Use the short leg whenever possible — it keeps you closer to the centerline and further from the water. The long leg is for reaching the bow or moving around large obstacles.

### Elastic vs non-elastic

Elastic tethers reduce shock loading on the harness and the attachment point. They are more comfortable in routine movement. Non-elastic tethers are slightly stronger and do not stretch when loaded. Both are acceptable; World Sailing OSR does not mandate one over the other.

## Jacklines

Jacklines are **flat webbing straps** (not wire — wire is slippery and rolls underfoot) running fore and aft along the deck, typically from the cockpit to a foredeck padeye. They are attached at both ends to strong points (padeyes, U-bolts) through-bolted to the deck structure.

### Key rules for jacklines

- **Run them along the centerline or inboard of the shrouds** — a tether clipped to a jackline near the rail can let the wearer swing overboard and be dragged through the water.
- **Keep them taut** — a slack jackline adds effective length to the tether.
- **Inspect before every passage.** UV degrades webbing. Replace annually on actively cruising boats.
- **The tether plus jackline must not allow the wearer to reach the water.** Test this: clip in, walk to the rail, and see if you could go over. If yes, shorten the jackline or use the short tether leg.

## Clipping points

- **Cockpit U-bolts:** For the helm and cockpit crew.
- **Jacklines:** For moving forward along the deck.
- **Mast base padeyes:** For sail changes at the mast.
- **Never clip to the lifelines.** Lifelines are not designed to hold a dynamic load — they will fail, and the tether will take you overboard with a false sense of security.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("liferafts-ocean-vs-coastal")
            .Title("Liferafts: Ocean vs Coastal")
            .Subtitle("SOLAS A, SOLAS B, ISO 9650, service intervals, deployment, and the decision to abandon ship")
            .Summary("A liferaft is the last resort — you step up into a liferaft only when the boat is sinking beneath you. Offshore liferafts conforming to ISO 9650-1 are the standard for ocean sailing. Service intervals are typically 3 years. Knowing how to deploy, board, and manage a liferaft in the open ocean is a skill that must be practiced before it is needed.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("safety", "liferaft", "abandon-ship", "offshore", "solas")
            .Related("epirbs-and-plbs", "abandon-ship-preparation", "flares-and-visual-signals")
            .Citation("World Sailing Offshore Special Regulations", "World Sailing", 2024)
            .Citation("ISO 9650-1 Small Craft Inflatable Liferafts", "ISO", 2022)
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Body(
@"## The cardinal rule

**Never abandon ship to a liferaft unless the ship is actually sinking.** A damaged yacht — even holed, dismasted, or on fire — is almost always more visible, more buoyant, and more habitable than a liferaft. There are numerous documented cases of sailors abandoning to liferafts and dying when their yacht was later found still afloat.

Step **up** into a liferaft — meaning the deck should be awash before you step off.

## ISO 9650: the standard for yacht liferafts

ISO 9650 governs inflatable liferafts for recreational craft under 24 meters.

### ISO 9650-1 (Offshore / Type 1)
- Designed for open ocean use beyond 24 hours.
- Must inflate and remain stable in severe conditions.
- **Group A:** Operable from -15 C to +65 C (required for high-latitude sailing).
- **Group B:** Operable from 0 C to +65 C (adequate for tropical and temperate waters).

### ISO 9650-2 (Coastal / Type 2)
- For use within sight of land, sheltered waters.
- Lighter construction, smaller equipment pack.
- **Not suitable for offshore passages.**

## Equipment packs

Liferafts come with different equipment levels:

### SOLAS A pack (commercial standard)
The most comprehensive: parachute flares, handheld flares, smoke signals, sea anchor, bailer, repair kit, paddles, signaling mirror, whistle, first aid kit, seasickness tablets, drinking water, food rations, fishing kit, thermal protective aids. **Rarely found on yacht-sized rafts** — too heavy and expensive.

### SOLAS B pack (common for yachts)
A reduced set: parachute flares (fewer), handheld flares, bailer, repair kit, sea anchor, paddles, signaling mirror, whistle, sponge, and basic first aid. This is the most common offshore yacht configuration.

### Less-than-24-hour pack
Minimal equipment for coastal use: sea anchor, bailer, repair kit, and a whistle. For sailing within range of quick rescue.

## Service intervals

Liferaft manufacturers specify a **service interval** — typically **3 years** for ocean-rated rafts (some premium manufacturers allow 5 years with a 3-year inspection). Service involves:

- Unpacking and inflating the raft.
- Inspecting all seams, valves, and the inflation system (CO2 cylinder).
- Replacing expired flares and food/water rations.
- Repacking in a certified facility.

**Never skip service.** A raft that has been packed for 5 years with an expired CO2 cylinder may not inflate.

## Deployment

1. Confirm the **painter line** is secured to a strong point on the boat (a dedicated padeye, not a lifeline stanchion).
2. Remove the raft container from its cradle.
3. **Throw the container into the water** to leeward (downwind of the boat).
4. **Pull the painter sharply** — this triggers the CO2 inflation. The raft inflates in 10-30 seconds.
5. Pull the raft alongside the boat.
6. Board **directly from the deck** if possible — stepping into the water loses body heat and makes boarding much harder.
7. **Cut the painter only after everyone is aboard.** Use the knife provided in the raft or on your PFD.

## Stowage

- **Canister/container on deck:** Most common on sailboats. The canister is cradle-mounted on deck or on the stern rail with a hydrostatic release unit (HRU) that will deploy the raft automatically if the boat sinks.
- **Valise in a locker:** Lighter and cheaper but must be carried to the rail and deployed manually. Not suitable for boats sailing offshore with a small crew.

## Brands (representative)

- **Viking:** Commercial SOLAS standard, available in yacht sizes.
- **Winslow:** Premium US-made, 5-year service intervals.
- **Zodiac / Plastimo:** Common European yacht rafts.
- **Ocean Safety (UK):** Popular in the UK offshore racing fleet.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("epirbs-and-plbs")
            .Title("EPIRBs and PLBs")
            .Subtitle("406 MHz satellite beacons — how they work, how to register, when to activate")
            .Summary("An EPIRB (Emergency Position-Indicating Radio Beacon) or PLB (Personal Locator Beacon) transmits a 406 MHz distress signal to the Cospas-Sarsat satellite system, providing your identity and GPS position to rescue authorities worldwide. Registration is free and mandatory. Battery life is at least 48 hours. This is the single most important piece of safety equipment on an offshore boat.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("safety", "epirb", "plb", "gmdss", "beacon", "satellite")
            .Related("liferafts-ocean-vs-coastal", "flares-and-visual-signals", "abandon-ship-preparation")
            .Citation("USCG Navigation Center EPIRB Information", "US Coast Guard", 2023)
            .Citation("Cospas-Sarsat System Data", "Cospas-Sarsat Secretariat", 2023)
            .Citation("World Sailing Offshore Special Regulations", "World Sailing", 2024)
            .Body(
@"## How the system works

1. The beacon is **activated** — either manually (push a button, deploy an antenna) or automatically (hydrostatic release on an EPIRB).
2. The beacon transmits a **406 MHz digital signal** containing a unique 15-hex-digit identification code.
3. **Cospas-Sarsat satellites** (in low-earth and geostationary orbits) detect the signal and relay it to ground stations called **Local User Terminals (LUTs)**.
4. The LUT decodes the beacon ID and forwards it to the **Mission Control Center (MCC)**, which looks up the registration database to identify the vessel, owner, and emergency contacts.
5. The MCC alerts the appropriate **Rescue Coordination Center (RCC)** — in the US, this is the USCG.
6. The beacon's built-in **GPS** provides a position accurate to approximately 100 meters. Without GPS lock, Doppler processing gives a position accurate to about 5 km.
7. The beacon also transmits a **121.5 MHz homing signal** that rescue aircraft and ships use for close-range direction-finding once they are in the area.

**Time to first alert:** typically **5 minutes or less** from activation to receipt by the RCC, with GPS-equipped beacons.

## EPIRB vs PLB

### EPIRB (Emergency Position-Indicating Radio Beacon)
- **Registered to a vessel.**
- Typically mounted in a deck bracket with a **hydrostatic release unit (HRU)** that deploys automatically if the boat sinks to a depth of 1-4 meters.
- **48 hours minimum battery life** at -20 C.
- Larger, more powerful signal.
- Required under GMDSS for SOLAS vessels; mandated by World Sailing OSR for Category 0-2 offshore races.

### PLB (Personal Locator Beacon)
- **Registered to a person** — carries with you from boat to boat.
- Manually activated only — no hydrostatic release.
- **24 hours minimum battery life** (some models: 28-48 hours).
- Smaller — fits in a PFD pocket or clips to a harness.
- Ideal for: crew members, dinghy sailors, kayakers, hikers who also sail.

## Registration

In the US, register at **beaconregistration.noaa.gov** — it is **free**. Elsewhere, register with your national authority. The registration links your beacon ID to:

- Vessel name, type, and description.
- Owner name and emergency contacts.
- Alternative phone numbers (so the RCC can call before launching a search to confirm it is not a false alarm).

**An unregistered beacon is nearly useless.** The RCC receives the signal but has no way to know who or where you are beyond the GPS coordinates.

## Battery and maintenance

- Battery replacement: every **5-10 years** depending on manufacturer (marked on the unit).
- **Self-test monthly** — every beacon has a self-test mode that confirms the electronics and GPS without transmitting a live distress signal.
- Replace the HRU per manufacturer schedule (typically every 2 years or after immersion).
- Store in a dry, accessible location — on deck in a bracket, or in the grab bag.

## When to activate

Activate the beacon when:

- You are in **grave and imminent danger** to life or vessel.
- You need **immediate assistance** from search and rescue.
- The vessel is sinking, on fire, or disabled in conditions that threaten survival.

**Do not activate for:** a mechanical breakdown in calm weather, running aground on a sandbar at low tide, or any situation you can resolve with a VHF radio call. False alerts consume enormous SAR resources.

## Brands

- **ACR Electronics (US):** GlobalFix V5 EPIRB, ResQLink PLB.
- **Ocean Signal (UK):** rescueME EPIRB3, rescueME PLB3.
- **McMurdo (UK):** SmartFind G8 EPIRB.
- **Kannad (France):** SafePro EPIRB.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("flares-and-visual-signals")
            .Title("Flares and Visual Distress Signals")
            .Subtitle("Parachute rockets, handheld reds, orange smoke, electronic alternatives — what to carry and when to fire")
            .Summary("Visual distress signals are the oldest and most universal method of attracting rescue attention at sea. SOLAS-grade parachute rockets reach 300 meters and burn for 40 seconds; handheld red flares burn for 60 seconds at close range; orange smoke is visible by day. USCG requires visual distress signals on all vessels 16 feet and over in coastal waters. Flares expire after 42 months.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("safety", "flares", "signals", "distress", "uscg")
            .Related("epirbs-and-plbs", "liferafts-ocean-vs-coastal")
            .Citation("USCG Navigation Rules and Regulations", "US Coast Guard", 2023)
            .Citation("SOLAS Chapter III Life-Saving Appliances", "IMO", 2020)
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Body(
@"## USCG requirements for recreational vessels

All recreational vessels **16 feet and over** operating in coastal waters (beyond the COLREGS demarcation line) must carry **approved visual distress signals** — both day and night types.

### Minimum requirement (the common setup)
- **3 handheld or floating orange smoke signals** (day only), AND
- **3 red handheld flares or 3 red meteor/parachute flares** (night), OR
- **3 red combination (day/night) flares** that satisfy both requirements.

Many sailors carry a combination kit: 3 handheld red flares (night) + 3 orange smoke canisters (day), which satisfies the regulation.

## Types of pyrotechnic signals

### Parachute rocket (red)
- **SOLAS standard:** Reaches 300 meters altitude, deploys a parachute, burns brilliant red for at least 40 seconds at 30,000 candelas.
- **Best for:** Attracting attention from maximum distance, especially at night. Visible for 20-40 nautical miles in clear conditions.
- **How to fire:** Remove end caps, hold at arm's length angled slightly downwind (15-20 degrees from vertical), pull the firing lanyard sharply.
- **Caution:** These are explosive devices. Fire downwind, never under a helicopter, never horizontally.

### Handheld red flare
- Burns bright red for approximately **60 seconds**.
- **Best for:** Close-range signaling when a rescue vessel is already searching for you.
- Hold at arm's length, downwind, away from the liferaft or rigging. Molten residue drips from the flare — it will burn through clothing and inflatable fabric.

### Orange smoke (day signal)
- Emits dense orange smoke for **3-4 minutes** (floating canister) or **60 seconds** (handheld).
- **Best for:** Daytime only. Highly visible from the air — helicopter pilots can see orange smoke long before they see a boat or a person in the water.
- Does not work well in high wind — the smoke disperses too quickly.

### Red meteor (shooting star)
- A small rocket that burns a red trail without a parachute. Shorter range and duration than a parachute rocket.
- Useful for a quick attention-getting signal when a vessel is visible on the horizon.

## Expiration

All pyrotechnic distress signals have a **manufacture date stamped on the casing**. The USCG considers them serviceable for **42 months** from manufacture. After expiration:

- They may not function reliably.
- They do not satisfy the legal carriage requirement.
- **Do not throw them away.** Expired flares are still useful as backups. Many jurisdictions have flare disposal programs — contact your local fire department or Coast Guard Auxiliary.

## Electronic alternatives

The USCG has approved certain **electronic visual distress signals (eVDSD)** as nighttime substitutes for pyrotechnic flares:

- **SOS LED distress light:** An LED light that flashes the SOS pattern (three short, three long, three short). Does not expire, does not deplete, always works.
- **Laser flare:** A fan-shaped green laser visible for miles. Legal as a day/night alternative in some configurations.

Electronic signals satisfy the **nighttime** requirement but not the daytime requirement — you still need orange smoke or other day signals.

## Best practice for offshore cruising

- **SOLAS parachute rockets x 4** (more than minimum — they may misfire).
- **Handheld red flares x 4.**
- **Orange smoke x 2-4.**
- **SOS LED light x 1** (as backup and for non-emergency signaling).
- Keep a set in the **liferaft grab bag** and a separate set in the **cockpit** accessible without going below.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("fire-at-sea")
            .Title("Fire at Sea")
            .Subtitle("Engine room fires, galley fires, electrical fires — types, extinguishers, and the protocol that saves boats")
            .Summary("Fire at sea is one of the most dangerous emergencies because there is nowhere to retreat. The three most common sources are the engine room, the galley, and the electrical system. Every crew member must know the location of every extinguisher, how to use them, and the sequence: alert the crew, cut off the fuel or air supply, fight the fire, and prepare to abandon ship if it cannot be controlled.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("safety", "fire", "extinguisher", "emergency")
            .Related("abandon-ship-preparation", "liferafts-ocean-vs-coastal")
            .Citation("USCG Boating Safety Circular", "US Coast Guard", 2021)
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Body(
@"## Why fire at sea is so dangerous

On land, you evacuate. At sea, there is no exit — you fight the fire or you lose the boat. Fiberglass burns fiercely once ignited. A boat full of diesel fuel, propane, and fiberglass resin is a floating fuel source. The good news: most boat fires are caught early and extinguished quickly by crew who know what to do.

## The three most common fire sources

### 1. Engine room
- **Cause:** Diesel fuel leaking onto hot exhaust components, raw-water cooling failure causing overheating, or electrical faults.
- **Response:** Shut down the engine immediately. Close the engine room if possible to starve the fire of air. Use a **fixed fire suppression system** if installed (clean agent or CO2). If no fixed system, use a portable extinguisher through the smallest opening possible — do not open the engine compartment fully, as the rush of air will feed the fire.

### 2. Galley
- **Cause:** Cooking oil or grease igniting on the stove, propane leak and ignition, alcohol stove flare-up.
- **Response:** Turn off the stove fuel supply at the tank (not just the burner). Smother a grease fire with a **fire blanket** or a lid — NEVER use water on a grease fire. Use a Class B extinguisher if the fire blanket is insufficient.

### 3. Electrical system
- **Cause:** Overloaded circuits, corroded connections, chafed wiring against sharp edges, battery short circuits.
- **Response:** Disconnect the battery switch. Use a **Class C (electrical)** extinguisher or a CO2 extinguisher. Do not use water.

## Extinguisher classes

| Class | Fire type | Agent |
|---|---|---|
| A | Ordinary combustibles (wood, paper, fiberglass) | Water, foam, dry chemical |
| B | Flammable liquids (diesel, gasoline, oil) | Dry chemical, CO2, foam |
| C | Electrical equipment | CO2, dry chemical (non-conductive) |
| K | Cooking oils and grease | Wet chemical |

**ABC-rated dry chemical extinguishers** are the most versatile and most commonly carried on boats. Since April 2022, the USCG uses 5-B/20-B ratings (replacing the older B-I/B-II labels). Boats 26-40 feet must carry at least two 5-B extinguishers (or one 20-B); boats 40-65 feet must carry at least three 5-B extinguishers (or one 20-B plus one 5-B). Extinguishers expire 12 years from date of manufacture.

## The fire protocol

1. **ALERT the crew.** Shout 'FIRE!' and state the location.
2. **PUT ON PFDs.** If the fire is not immediately controllable, everyone must be ready to abandon ship.
3. **CUT THE FUEL.** Shut off the fuel valve, battery switch, or propane solenoid depending on the fire source.
4. **FIGHT THE FIRE.** Use the appropriate extinguisher. Aim at the base of the flames, not the top. Sweep side to side.
5. **VENTILATE** only after the fire is out — opening hatches during a fire feeds it oxygen.
6. **MONITOR** for reignition. A fire that appears extinguished can reignite from hot spots. Post a watch for at least 30 minutes.

## Prevention

- **Install smoke detectors** in the cabin, galley, and engine room.
- **Install an engine room heat sensor** or fixed suppression system.
- **Inspect the propane system** for leaks annually (soap bubble test on all fittings). Keep the solenoid valve closed when the stove is not in use.
- **Inspect electrical wiring** for chafe, especially where wires pass through bulkheads or near the engine.
- **Carry fire blankets** in the galley and near the engine room access.
- **Never store flammable materials near the engine or exhaust.**")
            .Build();

        yield return E("safety", "man-overboard")
            .Slug("crew-overboard-under-sail")
            .Title("Crew Overboard Recovery Under Sail")
            .Subtitle("Quick-stop, figure-eight, reach-tack-reach — the maneuvers that bring a person back")
            .Summary("Recovering a crew overboard under sail requires a specific maneuver to return the boat to the victim. The quick-stop method (immediate tack, do not release the jib) is now the recommended standard for most boats. The figure-eight and reach-tack-reach are alternatives for larger or short-handed crews. All methods require practice.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("safety", "mob", "recovery", "sailing", "drill")
            .Prereqs("man-overboard-basics", "points-of-sail")
            .Related("heaving-to", "pfd-types-and-selection", "harnesses-and-tethers")
            .Citation("Crew Overboard Rescue Symposium Report", "US Sailing / BoatUS Foundation", 2005)
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## Why the standard MOB entry matters

The first-60-seconds protocol (shout, point, throw, mark) is covered in the Man Overboard Basics entry. This entry covers what happens next: the **maneuver to return the boat to the victim** and the **physical recovery** of the person from the water.

## Method 1: The Quick-Stop (recommended)

The quick-stop was endorsed by US Sailing after the 2005 Crew Overboard Rescue Symposium as the best all-around method for most boats with a crew of 2 or more.

### Procedure

1. **Tack immediately** — push the helm to leeward the moment the alarm is raised.
2. **Do NOT release the jib sheet.** The jib will be backed (backwinded) after the tack, which slows the boat dramatically and starts a tight circle.
3. Allow the boat to continue turning (the backed jib helps push the bow downwind).
4. **Ease the mainsheet** and let the boat bear off onto a broad reach or run, circling back toward the MOB.
5. As you approach the MOB from downwind, **head up gently** to a close reach and slow the boat.
6. Approach the MOB on the **leeward side** — this creates a lee for the person in the water and ensures the boat drifts toward rather than away from them.
7. **Stop the boat** alongside the MOB. Use the sails or the engine to hold position.

### Why it works

The quick-stop keeps the boat close to the victim. The entire maneuver takes place within a radius of 2-3 boat lengths. The backed jib acts as a natural brake. The boat never gets far away — which is critical because a person in the water becomes invisible at 100 meters.

## Method 2: The Figure-Eight

Older method, still taught widely. Better for boats that tack slowly or have small crews.

### Procedure

1. **Reach off** on a beam reach for 4-5 boat lengths.
2. **Tack** (release and trim the jib normally).
3. **Sail a reciprocal beam reach** back toward the MOB.
4. **Bear off** below the MOB and round up to approach from leeward.

### Disadvantage

The boat travels further from the victim, and the maneuver takes longer. In rough seas, losing sight of the victim during the reach away is a real risk.

## Method 3: Reach-Tack-Reach (sailing school standard)

Similar to the figure-eight but with a more structured geometry that is easier to teach.

1. **Reach off** perpendicular to the original course.
2. **Tack.**
3. **Reach back** toward the MOB on the opposite tack.
4. Approach from leeward.

## Recovery: the hardest part

Getting the person back aboard is often harder than the maneuver. A conscious, uninjured adult in the water weighs 150-250+ lbs when waterlogged — and they cannot help if hypothermic.

### Methods for recovery

- **Swim platform / transom ladder:** If the stern has a boarding ladder and the person is conscious, guide them to the stern. Be careful — the propeller must be confirmed OFF.
- **Lifesling (Life Sling):** A horseshoe-shaped flotation collar on a long floating line. Tow it in a circle around the MOB; they grab it and put it under their arms. Then use a halyard winch to hoist them aboard.
- **Halyard hoist:** Clip a halyard to the MOB's harness or lifesling, then winch them up and swing them over the rail using a block-and-tackle or the boom. A 4:1 purchase is minimum; 6:1 is better.
- **Parbuckle:** Rig a sail or a net alongside the hull. Roll the person into it and lift. Most effective for unconscious victims.

## The non-negotiable rule

**Practice.** Throw a fender overboard and recover it — do this drill at least twice per season, under sail only (no engine). Every crew member must be able to perform the maneuver, not just the skipper. The US Sailing Safety at Sea seminar considers MOB drills the single most important safety practice for any sailing crew.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("cold-water-survival")
            .Title("Cold Water Survival")
            .Subtitle("Cold shock, swim failure, hypothermia — and why the first minute matters most")
            .Summary("Cold water kills through three mechanisms that unfold in sequence: cold shock (first 1-3 minutes), swim failure (3-30 minutes), and hypothermia (30+ minutes). The widely cited 1-10-1 principle (1 minute to control breathing, 10 minutes of purposeful movement, 1 hour before unconsciousness) is a useful teaching framework, though individual responses vary greatly.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("safety", "hypothermia", "cold-water", "survival", "immersion")
            .Related("pfd-types-and-selection", "man-overboard-basics", "harnesses-and-tethers")
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Citation("Essentials of Sea Survival", "Frank Golden / Michael Tipton", 2002)
            .Citation("National Center for Cold Water Safety", "NCCWS", 2023)
            .Body(
@"## The three phases of cold water immersion

### Phase 1: Cold shock (0-3 minutes)

The instant you hit cold water (below about 60 F / 15 C), your body triggers a **gasp reflex** — an involuntary, massive inhalation. If your head is underwater at that moment, you inhale water and may drown in seconds. Following the gasp, breathing becomes rapid and uncontrollable (**hyperventilation**), heart rate and blood pressure spike, and panic sets in.

**What to do:** If you are wearing a PFD (and you should be), it holds your head above water through the gasp. **Float on your back, grab the PFD, and focus on controlling your breathing.** Slow, deliberate breaths. The gasp reflex subsides in 1-3 minutes. Until it does, do nothing else — do not try to swim, do not try to remove clothing, do not try to inflate anything. Just breathe.

### Phase 2: Swim failure (3-30 minutes)

As your body loses heat, blood retreats from the extremities to protect the core. Your hands and arms lose dexterity and strength. Swimming becomes progressively weaker. After 10-30 minutes (depending on water temperature and your physiology), you may not be able to swim at all — even a strong swimmer.

**What to do:** If you can reach a flotation device or the boat within the first few minutes, do it immediately. After that, **stop swimming and adopt the HELP position** (Heat Escape Lessening Posture): draw your knees to your chest, cross your arms over your PFD, and float still. Swimming accelerates heat loss. If others are in the water, huddle together.

### Phase 3: Hypothermia (30+ minutes)

Core body temperature drops below 95 F (35 C). Symptoms progress through shivering, confusion, loss of consciousness, and cardiac arrest.

| Core temp | Stage | Symptoms |
|---|---|---|
| 95-98 F (35-37 C) | Mild | Shivering, impaired judgment |
| 90-95 F (32-35 C) | Moderate | Violent shivering, confusion, drowsiness |
| 82-90 F (28-32 C) | Severe | Shivering stops, loss of consciousness |
| Below 82 F (28 C) | Profound | Cardiac arrest likely |

## The 1-10-1 principle

Dr. Gordon Giesbrecht of the University of Manitoba coined the phrase **1-10-1** as a teaching tool:

- **1 minute** to get your breathing under control (cold shock phase).
- **10 minutes** of meaningful movement (swim failure window).
- **1 hour** before losing consciousness to hypothermia (in near-freezing water).

These are approximations. Warmer water extends all three phases; colder water compresses them. Individual variation is enormous — body fat, clothing, fitness, and psychological state all matter.

## What the rescuer must know

A person pulled from cold water is **not safe yet.** Two dangerous phenomena:

- **Circum-rescue collapse:** The victim loses consciousness or goes into cardiac arrest during or just after rescue. The cause is debated, but it may involve a sudden drop in blood pressure when the hydrostatic pressure of the water is removed.
- **After-drop:** Core temperature continues to fall even after the person is out of the water, because cold blood from the extremities returns to the core.

**Treatment:** Handle the victim gently (rough handling can trigger cardiac arrest in a severely hypothermic person). Lay them flat. Remove wet clothing and insulate with blankets, sleeping bags, or dry clothing. Apply gentle external warmth (warm water bottles to the armpits, groin, and neck — NOT the extremities). Do NOT give alcohol. Seek medical evacuation.

## Prevention

- **Wear a PFD at all times on deck** — the gasp reflex is survivable if your head stays above water.
- **Wear a harness and tether** — staying on the boat is the best cold water survival strategy.
- **Dress for the water temperature, not the air temperature.** In New England in May, the air may be 70 F and the water 50 F.
- **Carry a personal MOB light and whistle** on your PFD — being found is the other half of survival.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("abandon-ship-preparation")
            .Title("Abandon Ship Preparation")
            .Subtitle("The grab bag, the survival suit, and the decision framework for leaving the boat")
            .Summary("Abandoning ship is the last resort — but if it becomes necessary, the difference between survival and death is preparation. A pre-packed grab bag, a practiced deployment sequence, and a clear decision framework transform an emergency into a survivable event. The grab bag should be ready at all times on any offshore passage.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(7)
            .Visual(CodexVisualKind.Text)
            .Tags("safety", "abandon-ship", "grab-bag", "survival", "offshore")
            .Prereqs("liferafts-ocean-vs-coastal", "epirbs-and-plbs")
            .Related("cold-water-survival", "flares-and-visual-signals")
            .Citation("World Sailing Offshore Special Regulations", "World Sailing", 2024)
            .Citation("US Sailing Safety at Sea", "US Sailing", 2021)
            .Citation("Heavy Weather Sailing", "Adlard Coles / Peter Bruce", 2008)
            .Body(
@"## The decision to abandon

The cardinal rule, repeated because lives depend on it: **step UP into the liferaft.** The boat should be sinking beneath you before you leave it. A damaged yacht is almost always a better survival platform than a liferaft — it is larger, more visible, better insulated, and carries more supplies.

Ask three questions before abandoning:

1. **Is the boat actually sinking?** Water in the bilge is not sinking. A hole below the waterline that you cannot stop is sinking.
2. **Is the fire beyond control?** If you have exhausted your extinguishers and the fire is spreading, it is time.
3. **Is the structural failure catastrophic?** A dismasting is not abandonment-worthy. A hull failure that opens the boat to the sea may be.

If the answer to any question is yes, begin the abandon ship sequence. If no, stay with the boat, activate the EPIRB, call on VHF Channel 16, and wait for rescue.

## The grab bag

A grab bag is a waterproof, buoyant duffel packed in advance and stored near the companionway or in the cockpit, ready to throw into the liferaft.

### Essential contents

- **Handheld VHF radio (waterproof, charged)** — the single most important item after the EPIRB. A VHF can talk directly to rescue vessels.
- **PLB or second EPIRB** — redundancy in distress signaling.
- **Handheld GPS** — know your position if electronics fail.
- **Flares** — a separate set from the boat's flares (parachute rockets, handheld reds, orange smoke).
- **Signaling mirror and whistle.**
- **Flashlight / headlamp** with spare batteries.
- **Water** — canned water or sealed water pouches, minimum 1 liter per person per day for 3 days.
- **Food** — high-calorie energy bars, sealed.
- **Seasickness medication** — seasickness in a liferaft leads to vomiting, dehydration, and incapacitation. Include both pills and suppositories (a vomiting person cannot keep pills down).
- **First aid kit** — compact, waterproof, including hypothermia blankets.
- **Knife** — for cutting the painter, rigging, or fishing line.
- **Fishing kit** — hooks, line, lures. In the open ocean, fish are the most reliable food source.
- **Sunscreen and hat** — exposure kills. In tropical waters, sunburn and dehydration are as dangerous as hypothermia is in cold water.
- **Passport and ship's papers** (copies in a waterproof pouch) — you may arrive in a foreign country with nothing.

### Nice to have

- Waterproof chart of the area.
- Portable watermaker (hand-operated desalinator).
- Solar blanket.
- Pencil and paper (for logging position and conditions).

## The abandon ship sequence

1. **Activate the EPIRB.**
2. **Broadcast a MAYDAY** on VHF Channel 16: your position, nature of the distress, number of persons aboard, description of the vessel.
3. **Don PFDs, harnesses, and survival suits** (if carried and conditions warrant).
4. **Deploy the liferaft** — to leeward, painter attached to the boat.
5. **Pass the grab bag** into the raft.
6. **Board the raft** directly from the deck if possible. The person in the best physical condition goes first to stabilize the raft and assist others.
7. **Cut the painter** only after everyone is aboard and you are certain the boat is sinking.
8. **Paddle or drift clear** of the sinking vessel to avoid entanglement with rigging and debris.

## In the liferaft

- **Deploy the sea anchor** immediately to slow drift and keep the raft stable.
- **Bail and dry the floor** — even a few inches of water saps body heat.
- **Close the canopy** to reduce heat loss and wave splash.
- **Inventory supplies** and ration water immediately — assume rescue will take 3-5 days.
- **Post a watch** for ships and aircraft. Use flares only when a potential rescuer is visible.
- **Maintain morale.** Assign tasks. Keep talking. Survival situations are won by preparation and will.")
            .Build();

        yield return E("safety", "emergency-gear")
            .Slug("dismasting-and-jury-rigs")
            .Title("Dismasting: Emergency Response and Jury Rigs")
            .Subtitle("What to do when the rig comes down, how to cut away, and how to get home")
            .Summary("A dismasting is violent, disorienting, and immediately dangerous — the fallen rig becomes a battering ram that can hole the hull. The priorities are: prevent hull damage, secure the wreckage, assess the situation, and either jury-rig enough sail to reach port or prepare for rescue. Speed matters in the first minutes; patience matters in the hours that follow.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Text)
            .Tags("safety", "dismasting", "jury-rig", "emergency", "rigging")
            .Related("abandon-ship-preparation", "harnesses-and-tethers")
            .Citation("Heavy Weather Sailing", "Adlard Coles / Peter Bruce", 2008)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("World Sailing Offshore Special Regulations", "World Sailing", 2024)
            .Body(
@"## The first 10 minutes — prevent hull damage

When the mast breaks, it typically falls to leeward, taking spreaders, shrouds, halyards, sails, and often part of the standing rigging with it. The broken spar and rigging land in the water alongside or over the bow. In any seaway, waves immediately begin slamming the wreckage against the hull.

### Priority 1: Protect the hull

A broken mast end pounding against a fiberglass hull will hole it in minutes. This is the most immediate danger.

1. **Start the engine** (if operational) and motor slowly to take pressure off the wreckage.
2. **Assess which rigging is still attached.** Shrouds and stays are held by clevis pins, toggles, and cotter rings at the chain plates. The wreckage is connected to the boat by this hardware plus halyards, lazy jacks, topping lift, and any running rigging still attached.
3. **Cut the rigging to free the wreckage** if it is pounding the hull. In order of preference:
   - **Undo the clevis pins** with pliers (safest, preserves hardware).
   - **Cut rigging wire with bolt cutters.** Every offshore boat should carry 24-inch or larger bolt cutters capable of cutting 5/16-inch (8 mm) stainless wire. Stow them accessibly, not buried under equipment.
   - **Cut rod rigging with a hacksaw** — bolt cutters will not cut rod.
   - Cut running rigging (Dyneema, polyester) with a knife.

### Priority 2: Salvage what you can

If the wreckage is not damaging the hull and conditions permit, **do not cut everything away immediately.** A broken mast alongside can be lashed and salvaged — the spar, boom, sails, and rigging are the raw materials for a jury rig. A mast section lashed to the stump can set enough sail to make 3-4 knots.

## Assessing the situation

Once the immediate danger is past:

- **Check the hull for damage.** Inspect below the waterline at every chainplate — the shock of a dismasting can crack the hull, pop chainplate bolts, or delaminate the deck.
- **Check the engine and propulsion.** Lines in the water can foul the propeller.
- **Activate the EPIRB** if you are offshore and cannot make port under your own power.
- **Broadcast a SECURITE or PAN-PAN** on VHF Channel 16 to alert nearby traffic.
- **Inventory your resources:** remaining mast height (stump), boom, spinnaker poles, whisker poles, sails, rigging wire, rope, tools.

## Jury-rigging

A jury rig is an improvised sailing rig built from whatever is available. The goal is not to sail well — it is to sail **at all**, making 2-4 knots toward the nearest port or shipping lane.

### Common jury rig configurations

- **Stump rig:** If a section of mast remains standing, lash the boom or a spinnaker pole vertically to extend it. Set a storm jib or trysail on the extended stump.
- **A-frame rig:** Lash two spinnaker poles or the boom and a pole into an A-frame at the mast stump. Set a small sail between them.
- **Bipod rig:** Two poles lashed at the top and spread at the base, stepped into the mast stump or deck-mounted.

### Materials

- **Spinnaker pole or whisker pole** as a vertical spar.
- **Boom** as a yard (horizontal spar).
- **Storm jib or trysail** as the sail — small, flat, heavily built.
- **Halyards and sheets** reused as stays and running rigging.
- **Rigging wire or Dyneema** for improvised shrouds and stays.
- **Hose clamps, lashings, duct tape, and through-bolts** for connections.

### The key principle

A jury rig must be **stayed.** An unstayed pole will break immediately. Improvise shrouds (side stays) and a forestay from whatever wire, rope, or Dyneema is available. Lead them to strong points on deck — chainplates, winches, or padeyes.

## Prevention

Most dismastings result from **rigging failure**, not from the mast itself breaking. A rigorous annual inspection of:

- **Swage fittings** at the top and bottom of each shroud and stay — look for cracks at the base of the swage.
- **Toggles and clevis pins** — corrosion, wear, cracking.
- **Spreader tips and roots** — the spreader-to-mast connection is a common failure point.
- **Chainplates** — inspect where they pass through the deck for water intrusion and corrosion.

Replace standing rigging on a schedule: **every 10 years for cruisers, every 5-7 years for actively raced boats**, or immediately if any fitting shows cracks.")
            .Build();
    }

    // ───────────────────────────── GLOSSARY ─────────────────────────────

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm T(string slug, string term, string shortDef,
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

        // ── Knot terminology ──
        yield return T("bight", "Bight", "A U-shaped loop or curve in a line, formed without crossing the line over itself.", pillar: "seamanship");
        yield return T("round-turn", "Round turn", "A full 360-degree wrap of a line around a post, ring, or another line.", pillar: "seamanship");
        yield return T("half-hitch-term", "Half hitch", "A single loop around an object or standing part, tucked under itself; the simplest hitch.", pillar: "seamanship");
        yield return T("working-end", "Working end", "The active end of a line being used to tie a knot; opposite of the standing part.", pillar: "seamanship");
        yield return T("standing-part", "Standing part", "The portion of a line not actively involved in tying the knot; the long, loaded section.", pillar: "seamanship");
        yield return T("eye-knot", "Eye", "A fixed loop formed in a line, as in the eye of a bowline.", pillar: "seamanship");
        yield return T("bend-term", "Bend", "A knot that joins two separate lines together (e.g., sheet bend, double fisherman's).", pillar: "seamanship", linkedEntry: "sheet-bend");
        yield return T("hitch-term", "Hitch", "A knot that attaches a line to an object — a post, ring, rail, or another line under load.", pillar: "seamanship");
        yield return T("splice-term", "Splice", "A permanent joint made by interweaving the strands of two ropes or a rope back into itself.", pillar: "seamanship", aliases: new[] { "eye splice", "short splice" });
        yield return T("whipping", "Whipping", "Thread or twine wrapped tightly around the end of a line to prevent the strands from unraveling.", pillar: "seamanship");
        yield return T("seizing", "Seizing", "A binding of small cord used to hold two lines or two parts of the same line tightly together.", rarity: GlossaryRarity.Uncommon, pillar: "seamanship");
        yield return T("stopper-knot", "Stopper knot", "A knot tied at the end of a line to prevent it from running through a block, clutch, or fairlead.", pillar: "seamanship", linkedEntry: "figure-eight-stopper");
        yield return T("bitter-end", "Bitter end", "The very last end of a line or chain; the end made fast aboard the vessel.", pillar: "seamanship");
        yield return T("fairlead", "Fairlead", "A fitting that guides a line in a specific direction, preventing chafe and maintaining a fair lead.", pillar: "seamanship");

        // ── Rigging terms ──
        yield return T("shackle-term", "Shackle", "A U-shaped metal fitting closed by a pin, used to connect chain to anchors, sails to halyards, and rigging to fittings.", pillar: "seamanship");
        yield return T("snap-shackle", "Snap shackle", "A shackle with a spring-loaded plunger gate for quick release under load; used on spinnaker halyards and sheets.", pillar: "seamanship", linkedEntry: "rigging-inspection-and-replacement");
        yield return T("turnbuckle", "Turnbuckle", "A threaded fitting used to adjust the tension of standing rigging (shrouds and stays).", pillar: "seamanship", linkedEntry: "rigging-inspection-and-replacement", aliases: new[] { "bottlescrew", "rigging screw" });
        yield return T("toggle-fitting", "Toggle", "A hinged link between a turnbuckle and a chainplate that allows multi-directional movement and prevents metal fatigue.", pillar: "seamanship", linkedEntry: "rigging-inspection-and-replacement");
        yield return T("hank-term", "Hank", "A metal or plastic clip used to attach a headsail luff to the forestay on non-roller-furling rigs.", pillar: "seamanship");
        yield return T("slug-sail", "Slug", "A small plastic or metal fitting sewn to a sail's luff or foot that slides in a mast or boom track.", pillar: "seamanship");
        yield return T("slide-sail", "Slide", "Similar to a slug — a fitting on the sail that runs in a track on the mast or boom to allow the sail to be raised and lowered.", pillar: "seamanship");
        yield return T("track-term", "Track", "An aluminum or stainless steel rail on the mast, boom, or deck in which slides, cars, or travelers run.", pillar: "seamanship");
        yield return T("car-term", "Car", "A sliding fitting on a track, used to position jib sheet leads or the mainsheet traveler.", pillar: "seamanship");
        yield return T("traveler-term", "Traveler", "An athwartships track and car that controls the lateral position of the mainsheet attachment point.", pillar: "seamanship", linkedEntry: "sail-trim-upwind");
        yield return T("boom-bail", "Boom bail", "A U-shaped stainless fitting on top of the boom, usually at the aft end, to which the mainsheet block attaches.", rarity: GlossaryRarity.Uncommon, pillar: "seamanship");
        yield return T("gooseneck", "Gooseneck", "The universal-joint fitting that connects the boom to the mast, allowing the boom to swing horizontally and vertically.", pillar: "seamanship");
        yield return T("block-term", "Block", "A pulley used on a sailboat to change the direction of a line or provide mechanical advantage.", pillar: "seamanship", aliases: new[] { "pulley" });
        yield return T("clutch-term", "Clutch", "A cam-action deck fitting that grips a line under load, allowing it to be held without a winch or cleat.", pillar: "seamanship", aliases: new[] { "rope clutch", "line stopper" });
        yield return T("winch-term", "Winch", "A drum-shaped mechanical device that provides mechanical advantage for trimming sheets and halyards.", pillar: "seamanship");
        yield return T("self-tailer", "Self-tailer", "A winch with a built-in gripping mechanism at the top that holds the tail of the line, allowing single-handed operation.", pillar: "seamanship");
        yield return T("vang-term", "Vang", "A tackle or hydraulic ram running from the base of the mast to the boom that controls boom lift and mainsail leech tension.", pillar: "seamanship", linkedEntry: "sail-trim-upwind", aliases: new[] { "boom vang", "kicking strap" });
        yield return T("preventer-term", "Preventer", "A line rigged from the boom to the foredeck to prevent an accidental gybe; critical when sailing deep downwind.", pillar: "seamanship", linkedEntry: "tacking-vs-gybing-explained");
        yield return T("lazy-jacks", "Lazy jacks", "Lines running from the mast to the boom on either side of the mainsail that catch the sail as it is lowered, keeping it on the boom.", pillar: "seamanship");
        yield return T("topping-lift", "Topping lift", "A line from the masthead to the end of the boom that supports the boom when the mainsail is lowered.", pillar: "seamanship");

        // ── Safety terms ──
        yield return T("jackline-term", "Jackline", "A flat webbing strap or wire running fore and aft along the deck to which crew tether with safety harnesses.", pillar: "safety", linkedEntry: "harnesses-and-tethers", aliases: new[] { "jackstay" });
        yield return T("d-ring-harness", "D-ring", "The stainless steel attachment ring on a safety harness chest plate to which the tether clips.", pillar: "safety", linkedEntry: "harnesses-and-tethers");
        yield return T("lifesling-term", "Lifesling", "A horseshoe-shaped flotation collar on a long floating line used to recover a person overboard.", pillar: "safety", linkedEntry: "crew-overboard-under-sail", aliases: new[] { "life sling" });
        yield return T("throw-bag", "Throw bag", "A small bag containing coiled floating line; thrown to a person in the water for rescue.", pillar: "safety", linkedEntry: "crew-overboard-under-sail");
        yield return T("horseshoe-buoy", "Horseshoe buoy", "A U-shaped flotation device mounted on the stern pulpit, designed to be thrown to a MOB.", pillar: "safety", linkedEntry: "crew-overboard-under-sail");
        yield return T("dan-buoy", "Dan buoy", "A tall, weighted pole with a flag and a light, attached to a horseshoe buoy, that marks the position of a MOB and remains visible in waves.", pillar: "safety", linkedEntry: "crew-overboard-under-sail");
        yield return T("tether-term", "Tether", "A short line with snap hooks at each end connecting a safety harness to the boat via jacklines or padeyes.", pillar: "safety", linkedEntry: "harnesses-and-tethers");
        yield return T("karabiner-term", "Karabiner", "A metal snap-link (usually not load-rated for sailing safety); in sailing, replaced by purpose-built tether hooks meeting ISO 12401.", pron: "KAR-uh-bee-ner", rarity: GlossaryRarity.Uncommon, pillar: "safety");
        yield return T("strop-term", "Strop", "A short loop of line or webbing used as a sling for lifting or as an attachment point.", pillar: "safety");
        yield return T("padeye", "Padeye", "A metal eye bolted through the deck, used as a strong attachment point for blocks, tethers, or rigging.", pillar: "safety");
        yield return T("fire-blanket", "Fire blanket", "A sheet of fire-resistant material used to smother small galley fires, especially grease and oil fires.", pillar: "safety", linkedEntry: "fire-at-sea");
        yield return T("fire-extinguisher-marine", "Fire extinguisher (marine)", "A USCG-approved portable extinguisher rated for boat fires; most common is the ABC dry chemical type.", pillar: "safety", linkedEntry: "fire-at-sea");
        yield return T("grab-bag", "Grab bag", "A pre-packed waterproof bag containing survival essentials, ready to throw into the liferaft during an abandon-ship event.", pillar: "safety", linkedEntry: "abandon-ship-preparation", aliases: new[] { "ditch bag", "panic bag" });
        yield return T("survival-suit", "Survival suit", "An insulated, waterproof full-body suit designed to delay hypothermia in cold water immersion.", pillar: "safety", linkedEntry: "cold-water-survival", aliases: new[] { "immersion suit" });
        yield return T("hru-term", "HRU", "Hydrostatic Release Unit — a mechanism that automatically deploys a liferaft or EPIRB when submerged to a set depth.", pillar: "safety", linkedEntry: "liferafts-ocean-vs-coastal");
        yield return T("help-position", "HELP position", "Heat Escape Lessening Posture — knees drawn to chest, arms crossed — adopted in the water to slow heat loss.", pillar: "safety", linkedEntry: "cold-water-survival");
        yield return T("cospas-sarsat", "Cospas-Sarsat", "The international satellite-based search and rescue system that detects 406 MHz distress beacons (EPIRBs and PLBs).", pron: "KOS-pass SAR-sat", rarity: GlossaryRarity.Uncommon, pillar: "safety", linkedEntry: "epirbs-and-plbs");
        yield return T("gmdss-term", "GMDSS", "Global Maritime Distress and Safety System — the international framework for maritime distress communication using DSC, EPIRB, NAVTEX, and Inmarsat.", pillar: "safety");
        yield return T("mayday-term", "Mayday", "The international voice distress call on VHF Channel 16, used when there is grave and imminent danger to life or vessel.", pillar: "safety", linkedEntry: "flares-and-visual-signals");
        yield return T("pan-pan-term", "Pan-Pan", "An urgency call on VHF Channel 16, one step below Mayday — used when the situation is serious but not immediately life-threatening.", pron: "PAHN-PAHN", pillar: "safety", linkedEntry: "flares-and-visual-signals");
        yield return T("securite-term", "Securite", "A safety call on VHF Channel 16 used to broadcast navigational or meteorological warnings to other vessels.", pron: "SAY-cure-ih-TAY", pillar: "safety");

        // ── Anchoring terms ──
        yield return T("scope-term", "Scope", "The ratio of anchor rode paid out to the vertical distance from bow roller to seabed; 7:1 is the standard overnight ratio.", pillar: "seamanship", linkedEntry: "anchoring-scope-and-technique");
        yield return T("rode-term", "Rode", "The line (chain, rope, or both) connecting the anchor to the boat.", pillar: "seamanship", linkedEntry: "anchoring-scope-and-technique");
        yield return T("chain-rode", "Chain (anchor)", "The metal chain portion of an anchor rode; heavier than rope, resists chafe, and forms a catenary that improves holding.", pillar: "seamanship", linkedEntry: "anchoring-scope-and-technique");
        yield return T("swivel-anchor", "Swivel", "A rotating link between the anchor chain and the anchor that prevents the chain from twisting as the boat swings.", pillar: "seamanship");
        yield return T("snubber-term", "Snubber", "A length of nylon line attached to an all-chain rode via a chain hook, absorbing shock loads and unloading the windlass.", pillar: "seamanship", linkedEntry: "anchoring-scope-and-technique");
        yield return T("kellet-term", "Kellet", "A weight (typically 10-25 lbs of lead or chain) lowered partway down the anchor rode to steepen the catenary and improve holding.", rarity: GlossaryRarity.Uncommon, pillar: "seamanship", linkedEntry: "anchoring-scope-and-technique", aliases: new[] { "angel", "sentinel" });
        yield return T("bridle-anchor", "Bridle", "A Y-shaped nylon line attached to both bow cleats and the anchor chain, distributing load and reducing yawing at anchor.", pillar: "seamanship", linkedEntry: "anchoring-scope-and-technique");
        yield return T("trip-line", "Trip line", "A light line attached to the crown of an anchor and buoyed at the surface, used to pull the anchor out backwards if it fouls.", pillar: "seamanship");
        yield return T("anchor-ball", "Anchor ball", "A black ball shape hoisted in the forward rigging during daylight to signal the vessel is at anchor (COLREGS Rule 30).", pillar: "seamanship", linkedEntry: "colregs-rules-20-31-lights-and-shapes");
        yield return T("crown-anchor", "Crown", "The curved base of an anchor where the shank meets the flukes.", pillar: "seamanship");
        yield return T("stock-anchor", "Stock", "A crossbar at the top of the shank (on traditional anchors) that forces the flukes to dig into the bottom.", rarity: GlossaryRarity.Uncommon, pillar: "seamanship");
        yield return T("shank-anchor", "Shank", "The main shaft of an anchor, connecting the crown and flukes to the attachment point for the rode.", pillar: "seamanship");
        yield return T("flukes-anchor", "Flukes", "The flat, blade-like projections at the bottom of an anchor that dig into the seabed to provide holding power.", pillar: "seamanship");
        yield return T("catenary-term", "Catenary", "The natural downward curve of a weighted anchor chain between the bow roller and the seabed.", pillar: "seamanship");
        yield return T("windlass-term", "Windlass", "A mechanical winch (manual or electric) mounted on the foredeck used to raise and lower the anchor and chain.", pillar: "seamanship", linkedEntry: "anchoring-scope-and-technique");
        yield return T("hawsepipe", "Hawsepipe", "A pipe or tube through the deck or hull through which the anchor chain passes between the windlass and the water.", rarity: GlossaryRarity.Uncommon, pillar: "seamanship");
        yield return T("anchor-locker", "Anchor locker", "A compartment in the bow where the anchor chain is stowed when the anchor is raised.", pillar: "seamanship");
        yield return T("chain-hook", "Chain hook", "A hook that grabs a chain link, used to attach a snubber to the anchor chain.", pillar: "seamanship");

        // ── Heavy weather terms ──
        yield return T("drogue-term", "Drogue", "A cone-shaped or series device towed behind a boat to slow it down and maintain stern-to-wave orientation in heavy weather.", pillar: "safety", linkedEntry: "sea-anchors-and-drogues");
        yield return T("sea-anchor-term", "Sea anchor", "A large parachute-like device deployed from the bow to hold the boat head-to-wind and nearly stationary in heavy weather.", pillar: "safety", linkedEntry: "sea-anchors-and-drogues");
        yield return T("trysail-term", "Trysail", "A small, heavy, triangular sail set on the mast (without the boom) in storm conditions as a substitute for the reefed mainsail.", pillar: "safety", linkedEntry: "heavy-weather-tactics-overview");
        yield return T("storm-jib-term", "Storm jib", "A very small, heavily built headsail (typically 3-5% of the boat's sail area) set in gale-force and above winds.", pillar: "safety", linkedEntry: "heavy-weather-tactics-overview");
        yield return T("lying-ahull", "Lying ahull", "A heavy weather tactic where all sail is dropped and the boat is left to drift beam-on to the waves; risky due to capsize potential.", rarity: GlossaryRarity.Uncommon, pillar: "safety", linkedEntry: "heavy-weather-tactics-overview");
        yield return T("running-off", "Running off", "A heavy weather tactic of sailing or motoring directly downwind, often towing a drogue to maintain control.", pillar: "safety", linkedEntry: "running-off-downwind-storm-tactic");
        yield return T("fore-reaching", "Fore-reaching", "Sailing very slowly to weather under minimal canvas; the boat makes slow forward progress while maintaining control.", rarity: GlossaryRarity.Uncommon, pillar: "safety", linkedEntry: "heavy-weather-tactics-overview");
        yield return T("beam-on", "Beam-on", "Oriented with the beam (side) of the boat facing the waves; generally the most dangerous orientation in heavy seas.", pillar: "safety");
        yield return T("breaking-sea", "Breaking sea", "A wave whose crest topples forward; far more dangerous than a non-breaking wave of the same height.", pillar: "safety");
        yield return T("pooping", "Pooping", "A following sea breaking over the stern, flooding the cockpit; one of the hazards of running off in a storm.", rarity: GlossaryRarity.Uncommon, pillar: "safety");

        // ── Docking terms ──
        yield return T("spring-line-term", "Spring line", "A dock line running diagonally from the boat to prevent fore-and-aft surging; forward springs prevent the boat moving forward, after springs prevent it moving aft.", pillar: "seamanship", linkedEntry: "docking-in-wind-and-current");
        yield return T("breast-line", "Breast line", "A dock line running roughly perpendicular from the boat to the dock, holding the boat close alongside.", pillar: "seamanship", linkedEntry: "docking-in-wind-and-current");
        yield return T("bow-line-dock", "Bow line (dock)", "A dock line running from the bow forward to a cleat or piling on the dock.", pillar: "seamanship", linkedEntry: "docking-in-wind-and-current");
        yield return T("stern-line-term", "Stern line", "A dock line running from the stern aft to a cleat or piling on the dock.", pillar: "seamanship", linkedEntry: "docking-in-wind-and-current");
        yield return T("fender-term", "Fender", "An inflatable or foam bumper hung between the boat and the dock (or another boat) to prevent damage.", pillar: "seamanship", linkedEntry: "docking-in-wind-and-current");
        yield return T("cleat-term", "Cleat", "A T-shaped or horn-shaped deck fitting to which lines are secured using a cleat hitch.", pillar: "seamanship");
        yield return T("bollard-term", "Bollard", "A heavy post on a dock or pier to which mooring lines are secured.", pillar: "seamanship");
        yield return T("piling-term", "Piling", "A vertical post driven into the seabed alongside a dock, used for tying off lines.", pillar: "seamanship");
        yield return T("mooring-ball", "Mooring ball", "A buoy connected to a permanently anchored chain on the seabed; boats tie to the mooring pennant instead of anchoring.", pillar: "seamanship");
        yield return T("pennant-mooring", "Pennant", "The line attached to a mooring ball that the boat picks up and cleats to the bow.", pron: "PEN-ant", pillar: "seamanship");
        yield return T("prop-walk", "Prop walk", "The tendency of a propeller to push the stern sideways (typically to port in reverse for right-hand props) due to asymmetric blade thrust.", pillar: "seamanship", linkedEntry: "docking-in-wind-and-current");
        yield return T("riding-turn-term", "Riding turn", "An overlapping turn on a winch drum where the upper turn traps the lower, jamming the line immovably.", pillar: "seamanship");

        // ── Sail handling terms ──
        yield return T("reef-cringle", "Reef cringle", "A reinforced eye sewn into the sail at each reef point, through which a reef line or hook passes.", pillar: "seamanship", linkedEntry: "reefing-the-mainsail");
        yield return T("reef-point", "Reef point", "A short line sewn through the sail at the reef level, used to tie the excess sail to the boom after reefing.", pillar: "seamanship", linkedEntry: "reefing-the-mainsail");
        yield return T("reef-line", "Reef line", "A line running from the boom, through the reef cringle at the leech, and back to the cockpit, used to secure the clew when reefing.", pillar: "seamanship", linkedEntry: "reefing-the-mainsail");
        yield return T("telltale-term", "Telltale", "A short ribbon of yarn or tape attached to a sail to indicate airflow and help with trim; windward and leeward telltales streaming aft means the sail is trimmed correctly.", pillar: "seamanship", linkedEntry: "telltales-and-sail-trim");
        yield return T("draft-sail", "Draft (sail)", "The depth of curvature in a sail; deeper draft means more power but more drag.", pillar: "seamanship", linkedEntry: "sail-trim-upwind");
        yield return T("twist-sail", "Twist", "The difference in the angle of attack between the top and bottom of a sail; controlled by sheet tension and lead position.", pillar: "seamanship", linkedEntry: "sail-trim-upwind");
        yield return T("slot-effect", "Slot effect", "The acceleration of airflow between the jib leech and the leeward side of the mainsail, increasing drive.", pillar: "seamanship", linkedEntry: "sail-trim-upwind");
        yield return T("backwind-term", "Backwind", "Air deflected from the jib hitting the leeward side of the mainsail, causing the main to luff near the mast.", pillar: "seamanship", linkedEntry: "sail-trim-upwind");
        yield return T("leech-line", "Leech line", "A thin cord running inside the trailing edge of a sail, tensioned to prevent the leech from fluttering (motorboating).", pillar: "seamanship");
        yield return T("outhaul-term", "Outhaul", "A line or tackle that controls the tension along the foot of the mainsail; tighter outhaul flattens the lower sail.", pillar: "seamanship", linkedEntry: "sail-trim-upwind");
        yield return T("cunningham-term", "Cunningham", "A line attached to a cringle above the tack of the mainsail, used to tension the luff and move the draft forward.", pillar: "seamanship", linkedEntry: "sail-trim-upwind");
    }

    // ───────────────────────────── QUIZZES ─────────────────────────────

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // Quiz 1: Reefing the Mainsail
        yield return new QuizSeedStub
        {
            Slug = "reefing-mainsail-quiz",
            Title = "Reefing the Mainsail — Mastery Check",
            TargetEntrySlug = "reefing-the-mainsail",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the golden rule of reefing?",
                    Choices = new() { "Reef only after the boat broaches", "Reef early — if you are thinking about it, you are already late", "Wait until the wind exceeds 25 knots", "Reef only at the start of a passage" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Annapolis Book of Seamanship and Chapman both teach: reef early. The penalty for reefing too early is minor; the penalty for reefing too late can be dangerous."
                },
                new() {
                    Prompt = "In slab reefing, after lowering the halyard and hooking the tack cringle, what is the next step?",
                    Choices = new() { "Tie the reef points", "Tension the reef line to pull the clew cringle down", "Re-tension the halyard", "Roll the excess sail" },
                    CorrectChoiceIndex = 2,
                    Explanation = "After securing the new tack, you must re-tension the halyard to establish a taut luff before tensioning the reef line at the leech."
                },
                new() {
                    Prompt = "What is the primary disadvantage of in-mast furling compared to slab reefing?",
                    Choices = new() { "It costs less", "The sail must be flat-cut without battens or roach, reducing power", "It can only be operated from the bow", "It works only in calm conditions" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In-mast furling requires a flat-cut sail (no full-length battens, no roach) because the sail must roll into the mast slot. This produces less efficient sail shape than a fully battened main with slab reefing."
                },
                new() {
                    Prompt = "At what approximate sustained apparent wind speed should a typical 38-42 ft cruiser take the first reef?",
                    Choices = new() { "5-8 knots", "10-12 knots", "15-18 knots", "25-30 knots" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Most cruising manuals recommend a first reef around 15-18 knots apparent for a typical cruising sailboat. Racing boats push higher, but for a cruiser, this is the sweet spot."
                },
                new() {
                    Prompt = "Which of the following best describes a reef cringle?",
                    Choices = new() { "A line running through the boom", "A reinforced eye sewn into the sail at the reef level", "A clutch on the mast", "A type of sail batten" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A reef cringle is a reinforced eye (grommet) sewn into the sail at each reef point. The tack cringle hooks onto the reef horn; the clew cringle is tensioned by the reef line."
                },
                new() {
                    Prompt = "In-boom furling offers what advantage over in-mast furling?",
                    Choices = new() { "It is simpler mechanically", "It allows fully battened sails with roach", "It is lighter than slab reefing", "It requires no maintenance" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In-boom furling rolls the sail into the boom around a mandrel, allowing full-length battens and a roach — producing better sail shape than in-mast furling."
                },
            }
        };

        // Quiz 2: Anchoring Scope and Technique
        yield return new QuizSeedStub
        {
            Slug = "anchoring-scope-quiz",
            Title = "Anchoring: Scope & Technique — Mastery Check",
            TargetEntrySlug = "anchoring-scope-and-technique",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Scope is the ratio of rode paid out to what measurement?",
                    Choices = new() { "Water depth only", "Water depth plus height of bow roller above the water", "Water depth minus tidal range", "Distance to the nearest boat" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Scope is measured from the bow roller to the seabed, which is water depth PLUS the height of the bow roller above the waterline (Chapman Piloting, ch. 8)."
                },
                new() {
                    Prompt = "What scope ratio is considered the standard for overnight anchoring with a rope rode?",
                    Choices = new() { "3:1", "5:1", "7:1", "12:1" },
                    CorrectChoiceIndex = 2,
                    Explanation = "7:1 is the standard overnight scope ratio for rope rode (Annapolis Book of Seamanship). This produces a rode angle of approximately 8 degrees at the seabed."
                },
                new() {
                    Prompt = "You are anchoring in 10 feet of water. Your bow roller is 5 feet above the waterline. At 7:1 scope, how much rode should you pay out?",
                    Choices = new() { "70 feet", "75 feet", "105 feet", "140 feet" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Rode = 7 x (10 + 5) = 7 x 15 = 105 feet. Always include bow height in the calculation."
                },
                new() {
                    Prompt = "Why does an all-chain rode hold at shorter scope than a rope rode?",
                    Choices = new() { "Chain is stronger", "Chain is more elastic", "Chain is heavy and hangs in a catenary, keeping the pull angle low", "Chain does not need a snubber" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Chain is heavy and hangs in a downward curve (catenary) between the bow and the seabed. This catenary ensures the pull at the anchor is nearly horizontal even at shorter scopes."
                },
                new() {
                    Prompt = "What is the purpose of a snubber on an all-chain rode?",
                    Choices = new() { "To keep the chain from rusting", "To absorb shock loads and unload the windlass", "To increase the scope ratio", "To trip the anchor if fouled" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A snubber is a length of nylon line that absorbs shock loads from gusts and waves. Chain has no elasticity, so without a snubber, those loads go directly to the windlass."
                },
                new() {
                    Prompt = "How do you set an anchor after paying out rode?",
                    Choices = new() { "Drop all the rode in a pile and wait", "Motor forward at full speed", "Back down under power at increasing RPM while watching transits on shore", "Let the tide do the work overnight" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Setting the anchor means backing down under power (starting gently, increasing to 1500-2000 RPM) while watching transits or the GPS to confirm the anchor is not dragging."
                },
                new() {
                    Prompt = "Which anchor type is generally considered best for grass or weed-covered bottoms?",
                    Choices = new() { "CQR (plow)", "Danforth/Fortress", "New-generation (Rocna, Mantus) with a roll-bar", "Bruce/claw" },
                    CorrectChoiceIndex = 2,
                    Explanation = "New-generation anchors with a roll-bar (Rocna, Mantus) are designed to cut through grass and weed to reach the substrate below, where other anchor types tend to skip over the surface."
                },
            }
        };

        // Quiz 3: Crew Overboard Under Sail
        yield return new QuizSeedStub
        {
            Slug = "crew-overboard-recovery-quiz",
            Title = "Crew Overboard Under Sail — Mastery Check",
            TargetEntrySlug = "crew-overboard-under-sail",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "In the quick-stop method, what do you do with the jib sheet when you tack?",
                    Choices = new() { "Release it immediately", "Leave it cleated — do NOT release it", "Furl the jib completely", "Ease it halfway" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The quick-stop method relies on leaving the jib sheet cleated during the tack. The backed jib slows the boat dramatically and helps the boat circle tightly back to the MOB (US Sailing Crew Overboard Rescue Symposium, 2005)."
                },
                new() {
                    Prompt = "Why is the quick-stop method preferred over the figure-eight for most situations?",
                    Choices = new() { "It requires more crew", "It keeps the boat close to the victim throughout the maneuver", "It is faster downwind", "It works only in light air" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The quick-stop keeps the boat within 2-3 boat lengths of the victim at all times. The figure-eight takes the boat further away, increasing the risk of losing visual contact."
                },
                new() {
                    Prompt = "From which side should you approach the MOB for the final pickup?",
                    Choices = new() { "Windward — so the boat blows toward the person", "Leeward — to create a lee and drift toward the person", "Either side is equally effective", "Always from dead downwind" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Approach on the leeward side so the boat drifts toward the MOB and creates a sheltered lee. Approaching from windward risks drifting onto and over the person."
                },
                new() {
                    Prompt = "A Lifesling is used by:",
                    Choices = new() { "Throwing it directly at the person", "Towing it in a circle around the MOB so they can grab it", "Deploying it from a liferaft", "Attaching it to the anchor" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A Lifesling is deployed by trailing it on a long line and circling the MOB. The person grabs the floating collar and puts it under their arms. Then they can be hoisted aboard."
                },
                new() {
                    Prompt = "How often should a crew practice MOB recovery drills?",
                    Choices = new() { "Once when they first learn to sail", "Only before an offshore passage", "At least twice per season, under sail", "Only after an actual MOB event" },
                    CorrectChoiceIndex = 2,
                    Explanation = "US Sailing recommends MOB drills at least twice per season. Every crew member — not just the skipper — must be able to perform the maneuver. Practice with a fender as the MOB."
                },
            }
        };

        // Quiz 4: PFD Types and Selection
        yield return new QuizSeedStub
        {
            Slug = "pfd-types-quiz",
            Title = "PFD Types & Selection — Mastery Check",
            TargetEntrySlug = "pfd-types-and-selection",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Which USCG PFD type is designed to turn an unconscious wearer face-up in rough, open water?",
                    Choices = new() { "Type II", "Type I", "Type III", "Type V" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Type I (Offshore) PFDs provide 22 lbs of buoyancy and are designed to turn most unconscious wearers face-up, even in rough water (USCG PFD Selection Guide)."
                },
                new() {
                    Prompt = "What is the minimum buoyancy of an adult Type III PFD?",
                    Choices = new() { "11 lbs", "15.5 lbs", "22 lbs", "33 lbs" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Both Type II and Type III PFDs provide a minimum of 15.5 lbs of buoyancy for adults. The difference is that Type III will NOT reliably turn an unconscious wearer face-up."
                },
                new() {
                    Prompt = "What must be true for a Type V PFD to count toward USCG carriage requirements?",
                    Choices = new() { "It must be stored in a waterproof bag", "It must be worn — it does not count if stowed in a locker", "It must be orange in color", "It must be less than 5 years old" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Type V PFDs must be worn to count as meeting USCG requirements. They do not satisfy the carriage requirement if stowed in a locker."
                },
                new() {
                    Prompt = "What is the primary maintenance concern with inflatable PFDs?",
                    Choices = new() { "They must be washed after every use", "The CO2 cartridge must be checked, the auto-inflate mechanism armed, and the oral tube functional", "They must be re-certified annually by the manufacturer", "They cannot be used in salt water" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Inflatable PFDs depend on a CO2 cartridge and an inflation mechanism. If the cartridge is spent, corroded, or the mechanism is not armed, the PFD will not inflate when needed."
                },
                new() {
                    Prompt = "In over 80% of recreational boating drowning fatalities, the victim was:",
                    Choices = new() { "Wearing a foam PFD", "Wearing an inflatable PFD that failed", "Not wearing a PFD at all", "Wearing an expired PFD" },
                    CorrectChoiceIndex = 2,
                    Explanation = "USCG boating safety statistics consistently show that the vast majority of drowning victims were not wearing any PFD. The best PFD is the one you wear."
                },
                new() {
                    Prompt = "According to World Sailing OSR and US Sailing Safety at Sea, when should PFDs be worn on an offshore sailing vessel?",
                    Choices = new() { "Only during storms", "Only at night", "At all times on deck", "Only when the skipper orders it" },
                    CorrectChoiceIndex = 2,
                    Explanation = "World Sailing OSR 5.01 requires PFDs to be worn at all times on deck during Category 1-4 offshore races. US Sailing teaches the same principle for all offshore passages."
                },
            }
        };

        // Quiz 5: Knots survey
        yield return new QuizSeedStub
        {
            Slug = "knots-survey-quiz",
            Title = "Essential Knots — Identification & Usage",
            TargetEntrySlug = "figure-eight-stopper",
            QuestionsPerAttempt = 6,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Which knot is the standard stopper knot used at the end of sheets and halyards?",
                    Choices = new() { "Overhand knot", "Figure-eight knot", "Bowline", "Clove hitch" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The figure-eight (ABoK #520) is the universal stopper knot on sailboats. It is bulkier than an overhand knot and easier to untie after loading."
                },
                new() {
                    Prompt = "The reef knot (square knot) should NEVER be used to:",
                    Choices = new() { "Tie sail ties around a furled sail", "Tie a bandage", "Join two separate lines under load", "Secure reef points" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Ashley wrote that the reef knot used as a bend (to join two separate lines) has 'probably cost more lives than any other cause.' It capsizes under uneven load. Use a sheet bend instead (ABoK #1431)."
                },
                new() {
                    Prompt = "What is the primary use of a rolling hitch on a sailboat?",
                    Choices = new() { "Attaching fenders to lifelines", "Transferring load off a jammed winch to a separate line", "Tying the anchor rode to the anchor", "Connecting two halyards" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The rolling hitch (ABoK #1734) is the rescue knot for jammed winches. Tie it onto the loaded sheet, take the new line to another winch, transfer the load, and free the jam."
                },
                new() {
                    Prompt = "A sheet bend is structurally most similar to which other knot?",
                    Choices = new() { "Clove hitch", "Reef knot", "Bowline", "Figure-eight" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The sheet bend and the bowline are structurally identical — both form the same interlocking loop. The difference is that the sheet bend is formed in the bight of one line, while the bowline is formed in a single line (ABoK #1431)."
                },
                new() {
                    Prompt = "What distinguishes the anchor bend from a simple round turn and two half hitches?",
                    Choices = new() { "It uses three round turns instead of one", "The working end is tucked under the round turns before the half hitch", "It requires a shackle", "It can only be tied in chain" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In the anchor bend (ABoK #1723), the working end passes under both turns of the round turn before finishing with a half hitch. This traps the working end under tension, making it tighter and more secure under cyclic loading."
                },
                new() {
                    Prompt = "When tying a clove hitch to a lifeline for a fender, what should you always add for security?",
                    Choices = new() { "A second clove hitch", "A half hitch around the standing part", "A figure-eight stopper", "A splice" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A clove hitch alone is a temporary knot that can slip under intermittent loading. Adding a half hitch around the standing part locks the knot. This is standard practice recommended by Ashley (ABoK #1245)."
                },
                new() {
                    Prompt = "In a sheet bend, both free ends must exit on:",
                    Choices = new() { "Opposite sides of the knot", "The same side of the knot", "The top of the knot", "It does not matter" },
                    CorrectChoiceIndex = 1,
                    Explanation = "If the free ends exit on opposite sides, you have a left-handed sheet bend, which is significantly weaker and can slip. Both tails on the same side is the correct form."
                },
            }
        };
    }
}
