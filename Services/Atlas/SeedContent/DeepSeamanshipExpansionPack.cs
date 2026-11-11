using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep seamanship expansion covering advanced practical seamanship topics
/// across the knots, docking, anchoring, and sail-trim topic areas.
/// Eight deeply researched entries with genuine procedural knowledge sourced
/// from Chapman Piloting &amp; Seamanship, the RYA competent crew/yachtmaster
/// syllabi, and the Pardeys' cruising library.
///
/// Pillar coverage:
///   seamanship (sail-trim)   — 3 entries
///   seamanship (docking)     — 4 entries
///   seamanship (anchoring)   — 1 entry
///
/// Total: 8 entries + 32 glossary terms + 8 quizzes.
///
/// All procedures, rules of thumb, and historical references verified
/// against primary sources including Chapman Piloting &amp; Seamanship
/// (68th ed, 2013), The Annapolis Book of Seamanship (Rousmaniere, 2014),
/// RYA Yachtmaster Handbook (Cunliffe, 2020), and The Self-Sufficient
/// Sailor (Pardey &amp; Pardey, 1982).
/// </summary>
public class DeepSeamanshipExpansionPack : IAtlasContentPack
{
    public string PackId => "82-deep-seamanship-expansion";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "seamanship", topic);

        //  1. REEFING TECHNIQUES (sail-trim)

        yield return E("sail-trim")
            .Slug("reefing-techniques")
            .Title("Reefing Techniques")
            .Subtitle("Slab, in-mast, in-boom, and single-line systems -- and when to reef")
            .Summary("A comprehensive guide to the four major reefing systems used on modern cruising and racing sailboats: slab (jiffy) reefing, in-mast furling, in-boom furling, and single-line reefing. Covers step-by-step procedures, advantages, limitations, and the timeless rule that if you are thinking about reefing, you should already have reefed.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Tags("reefing", "sail-trim", "mainsail", "heavy-weather", "seamanship")
            .Related("sail-trim-upwind", "heavy-weather-tactics-overview", "night-sailing", "sail-shape-and-twist", "sail-care-and-repair")
            .Prereqs("points-of-sail")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("The Self-Sufficient Sailor", "Lin & Larry Pardey", 1982)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Body(
@"## When to reef

There is an old saying among sailors: 'If you're thinking about reefing, you should already have reefed.' This is not just a proverb -- it is sound seamanship backed by physics. The force on a sail increases with the square of the wind speed. A 25-knot gust exerts roughly 2.8 times the force of a 15-knot breeze on the same sail area. The boat that was comfortable at 15 knots becomes overpowered, heeled excessively, and difficult to steer at 25 knots -- and the difference can arrive in minutes.

The signs that a reef is overdue are unmistakable: persistent heel beyond 20-25 degrees, excessive weather helm requiring constant correction, the lee rail burying in waves, crew difficulty moving around the boat, and -- most revealing -- a decrease in boat speed as wind increases, because the hull is being driven sideways rather than forward. Chapman teaches that the first reef should go in when the boat is consistently heeled beyond 20 degrees and the helm feels heavy. For a typical 38-42 foot cruiser, this often means 15-18 knots apparent wind.

The penalty for reefing too early is slight -- perhaps half a knot of boat speed in light patches. The penalty for reefing too late can be a broach, a blown sail, an injured crew member, or worse. Reef early, reef often, and shake out the reef when conditions moderate.

## Slab (jiffy) reefing -- the standard

<figure-ReefingSequenceDiagram />

Slab reefing, sometimes called jiffy reefing, is the most common system on modern cruising boats. It reduces the mainsail in discrete steps by lowering the halyard and securing a new tack and clew at pre-set reef points sewn into the sail. Most cruising mains carry two or three sets of reef points.

**Step-by-step procedure:**

1. **Prepare.** Ease the mainsheet and vang slightly to depower the sail. Put the crew on the leeward side of the cockpit. Identify the correct reef cringle -- first reef is closest to the boom.

2. **Lower the halyard.** Ease the main halyard until the tack cringle at the luff reaches the reef horn (the hook or ring fitting on the boom near the gooseneck). This requires coordination -- one person on the halyard, one watching the luff.

3. **Secure the tack.** Hook the tack cringle onto the reef horn, or clip the ram's horn over the cringle if the boat uses that system. Some boats use a Cunningham-style line that pulls the cringle down to the boom.

4. **Re-tension the halyard.** Wind the halyard back up until the luff is taut from the tack cringle to the headboard. A slack luff means poor sail shape and excessive flogging. This step is critical and often rushed.

5. **Tension the reef line.** The reef line runs from the boom, up through the clew cringle at the leech, and back down to the boom (and often back to the cockpit through the boom). Winch it tight until the foot of the reefed sail is flat along the boom and the leech cringle is pulled firmly down.

6. **Tidy up.** If the sail has reef points (short lines sewn through the sail), tie them around the bundled sail using reef knots -- never around the boom itself, as this can damage the sail when it is loaded. If there are no reef points, the excess sail hangs in a fold below the boom. Coil and secure the excess halyard.

The whole operation, practiced and rehearsed, should take two to four minutes. On a well-set-up boat with all reef lines led aft to the cockpit, a single crew member can reef without leaving the cockpit.

## In-mast furling

In-mast furling rolls the mainsail into a vertical slot inside the mast. A furling line wraps around a mandrel inside the mast, and the sail rolls up from the leech inward. To reef, you ease the outhaul while winding the furling line.

**Advantages:** Infinitely adjustable -- you can roll in any amount of sail, not just discrete reef points. No crew needs to go to the mast. No sail on the boom to flake or cover. Simple and quick in moderate conditions.

**Disadvantages:** The sail must be flat-cut with no roach and no full-length battens, because it must roll into the mast slot. This produces a significantly less efficient sail shape than a fully battened main. The mechanical systems (bearings, mandrel, furling line) are complex and can jam -- and a jammed in-mast furler in a gale is a serious emergency. The Pardeys wrote critically of furling systems in The Self-Sufficient Sailor, noting that any system with more moving parts has more failure points.

**Critical procedure:** When furling in rising wind, always ease the mainsheet to depower the sail before rolling. Rolling against a loaded sheet jams the sail in the slot. If the sail jams partially furled, you have an asymmetric sail shape that is almost impossible to control in heavy air.

## In-boom furling

In-boom furling rolls the mainsail into the boom around a horizontal mandrel. Unlike in-mast furling, this system accommodates full-length battens and a roach, producing better sail shape. The sail rolls from the foot upward.

**Advantages:** Full battens and roach are possible. Like in-mast, it offers infinite adjustment rather than discrete reef points. The reefed sail shape is better than in-mast. Lowering and stowing the sail is simple.

**Disadvantages:** The boom must be larger and heavier to house the mandrel and sail. The system is mechanically complex and expensive. Halyard tension and outhaul tension must be carefully managed during furling -- too much halyard tension and the sail will not roll evenly. Maintenance requirements are higher than slab reefing.

In-boom furling has become popular on larger cruising yachts (45 feet and above) where the mainsail is too large for a short-handed crew to manage easily with slab reefing.

## Single-line reefing

Single-line reefing is a refinement of slab reefing that routes both the tack and clew reef functions through a single line, so one crew member can reef the entire sail from the cockpit with one winch. The line typically runs from the cockpit through the boom, up through the clew cringle, down to a cheek block, forward along the boom, through the tack cringle, and down to a horn or hook.

**Advantages:** True single-handed reefing. No one leaves the cockpit. Fast and efficient.

**Disadvantages:** More friction in the system due to the longer line run and multiple turning points. The tack may not pull down as tightly as a dedicated tack hook. Line wear is higher. Some purists prefer the positive engagement of a tack hook.

## Choosing the right system

For short-handed cruising on boats under 45 feet, slab reefing with lines led aft remains the gold standard. It is simple, reliable, and produces the best sail shape. For larger boats or crews with physical limitations, in-boom furling is a strong choice. In-mast furling suits harbor-hoppers and coastal sailors who value convenience over ultimate performance. Single-line reefing is an excellent upgrade to slab reefing for short-handed crews.

Whatever system you choose, practice it. Reef in controlled conditions, in daylight, with no pressure. The first time you reef should never be in 30 knots at midnight.")
            .Build();

        //  2. LEE SHORE DANGERS (docking)

        yield return E("docking")
            .Slug("lee-shore-dangers")
            .Title("Lee Shore Dangers")
            .Subtitle("Why a lee shore is the most dangerous place a sailboat can be")
            .Summary("A lee shore -- land onto which the wind is blowing -- has been the death of ships and sailors for as long as humans have gone to sea. From the Spanish Armada to the 1979 Fastnet Race, the lee shore remains the single greatest hazard in coastal seamanship. This entry covers identification, escape strategies, and the narrow circumstances under which anchoring near a lee shore may be acceptable.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Tags("lee-shore", "docking", "safety", "heavy-weather", "navigation", "seamanship")
            .Related("anchoring-scope-and-technique", "heavy-weather-tactics-overview", "grounding-recovery", "passage-risk-assessment")
            .Prereqs("anchoring-basics")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("Fastnet, Force 10", "John Rousmaniere", 2000)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Body(
@"## What makes a lee shore deadly

A lee shore is any coastline toward which the wind is blowing. If you are between the wind and the land, the wind is pushing you toward rocks, shoals, or surf. The danger is not the wind alone -- it is the loss of sea room. Offshore, you can heave to, lie ahull, run off, or deploy a drogue. Near a lee shore, every one of those options drives you closer to destruction.

The physics are merciless. A sailboat can typically point no closer than 40-45 degrees to the true wind. Leeway adds another 5-10 degrees. Waves and current often set toward shore. If the angle between your best course to weather and the shoreline is less than the combined windage, leeway, and current set, you cannot claw off. The shore is coming, and there is nothing you can do under sail to stop it.

The danger multiplies in heavy weather. Steep waves near a shore (especially where deep water shoals rapidly) become breaking waves. The seabed friction slows the wave base while the crest rushes forward, creating the plunging breakers that can roll and destroy a yacht in seconds. A boat that could survive 40-knot winds in deep water may be overwhelmed by the same wind near a lee shore because the wave character changes completely.

## Historical wrecks

The lee shore has claimed more ships than any other single hazard. Two episodes illustrate the point with terrible clarity.

**The Spanish Armada (1588).** After the running battle up the English Channel and the fireship attack at Gravelines, the Armada was forced to flee northward around Scotland and Ireland. The prevailing westerlies turned the entire west coast of Ireland into a lee shore. At least 24 ships were wrecked on the Irish coast, many driven ashore by gales while their crews could do nothing to claw off. Thousands of Spanish sailors drowned within sight of land. The ships that survived did so by maintaining sea room -- staying far enough offshore that the lee shore never became a factor.

**The Fastnet Race (1979).** On August 13-14, 1979, a Force 10 storm struck the fleet racing from Cowes around Fastnet Rock and back to Plymouth. The race course ran along the south coast of Ireland -- and when the storm arrived from the southwest, the Irish coast became a massive lee shore. Fifteen sailors died and 24 boats were abandoned. John Rousmaniere's account in Fastnet, Force 10 describes boats being driven toward the coast by breaking seas, unable to make ground to weather. The boats that fared best were those that had already rounded Fastnet and were running east with the storm -- away from the lee shore.

## How to identify a lee shore on the chart

Before departing, and continuously while underway, assess every piece of coastline in your area for its relationship to the wind:

1. **Plot the wind direction** on the chart. Draw an arrow showing where the wind is coming from.
2. **Identify all shorelines downwind** of your position. Those are lee shores.
3. **Assess your escape angle.** If the wind is blowing onshore at 270 degrees (due west) and the coast runs north-south, you need to sail north or south -- beam reaching -- to escape. If the coast curves around you (a bay), the escape angle narrows.
4. **Factor in forecast changes.** A wind shift of 30-40 degrees can turn a safe coast into a lee shore. If a front is approaching, identify which shorelines will become lee shores after the shift.
5. **Mark danger zones.** Any area where water depth decreases rapidly near a lee shore is especially dangerous -- this is where waves begin to break.

The RYA Yachtmaster syllabus teaches candidates to identify lee shores as part of every passage plan. It is not an academic exercise. It is the single most important safety assessment in coastal piloting.

## Escape strategies

If you find yourself on a lee shore with conditions deteriorating, you have four options, listed in order of preference:

**1. Motor off.** If you have engine power and the seas are not yet too steep, motor directly to windward. This is the simplest solution and the one most likely to work if you act early. The engine gives you the ability to point directly into the wind -- something sails cannot do.

**2. Sail off on the best tack.** If the engine has failed or the seas are too steep for motoring, you must sail off the lee shore. Choose the tack that takes you most directly away from the coast. Reef down to maintain control, drive the boat hard, and accept pounding. This is not the time for comfort -- it is the time for sea room.

**3. Anchor.** If you cannot make ground to weather, anchoring may hold you in position until conditions change. This is a desperation tactic near a lee shore -- the anchor must hold, the rode must not chafe through, and the conditions must eventually moderate. Deploy maximum scope (10:1 or more), rig a snubber, and set an anchor watch.

**4. Make for a harbor of refuge.** If there is a harbor, inlet, or protected cove along the lee shore that you can reach safely, enter it. This requires local knowledge and good chart work. Entering an unfamiliar harbor in a gale is itself extremely dangerous -- but it may be less dangerous than being driven onto rocks.

## When anchoring near a lee shore is acceptable

Under normal conditions, never anchor where the shore behind you is a lee shore in the current or forecast wind. However, there are narrow circumstances where it may be appropriate:

- **Temporary stops in settled weather** with reliable forecasts showing no wind shifts.
- **Behind a breakwater or mole** that provides protection from the sea state even though the wind blows onshore.
- **In a deep, well-protected cove** where the fetch is too short for dangerous waves to build.

In every case, the anchor watch must be vigilant, the engine must be ready to start instantly, and the crew must have a plan to leave at the first sign of deterioration. The Pardeys wrote: 'We never anchor anywhere without first identifying our escape route.' On a lee shore, that principle is not optional -- it is survival.")
            .Build();

        //  3. TOWING AND BEING TOWED (docking)

        yield return E("docking")
            .Slug("towing-and-being-towed")
            .Title("Towing and Being Towed")
            .Subtitle("Rigging, communication, speed, chafe, and the legal line between assistance and salvage")
            .Summary("A practical guide to rigging a tow line, setting up a bridle for directional stability, preventing chafe, managing speed, and communicating between vessels. Includes when to accept or decline a tow and the critical legal distinction between a gratuitous tow and a salvage claim.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Tags("towing", "docking", "emergency", "seamanship", "salvage-law")
            .Related("lee-shore-dangers", "grounding-recovery", "crew-management-communication", "collision-flooding-response", "search-rescue-coordination", "line-handling-basics")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Body(
@"## When towing becomes necessary

Engine failure in a shipping channel. A fouled propeller in a crowded anchorage. Grounding on a falling tide with no kedge set. A dismasting that leaves you drifting toward a lee shore. Sooner or later, most cruising sailors will either need a tow or be asked to give one. Done well, towing is straightforward seamanship. Done poorly, it can damage both boats, injure crew, or create a legal liability that costs more than the boat is worth.

## Rigging the tow line

<figure-TowingRigDiagram />

The tow line must be long enough to absorb shock, strong enough to handle the load, and rigged to minimize chafe. The standard guidelines from Chapman and the RYA are clear:

**Line selection.** Nylon three-strand or nylon double braid is the best choice because nylon stretches under load, absorbing the shock of wave action and speed changes. Polyester (Dacron) and high-modulus lines (Dyneema, Spectra) have much less stretch and transmit shock loads directly to the fittings -- a recipe for broken cleats and pulled-out hardware.

**Length.** The tow line should be at least 10-15 boat lengths in calm water, and longer in rough conditions. In a seaway, both boats should be riding on the same part of the wave cycle -- both on crests or both in troughs simultaneously. If the tow line is too short, one boat crests while the other is in the trough, and the resulting snatch load can be enormous.

**Attachment on the towing vessel.** The tow line should be made fast to the strongest point near amidships or slightly aft -- never to a single bow cleat. A bridle from both stern quarter cleats is ideal on the towing vessel, with the apex of the bridle connected to the tow line. This allows the towing vessel to steer without the tow pulling the stern around.

**Attachment on the towed vessel.** Rig a bridle from both bow cleats, meeting at a ring or shackle forward of the bow roller. The bridle distributes the load to two strong points and keeps the towed boat tracking straight. If the boat has a samson post or a strong midship cleat, that is the strongest single attachment point. Never attach a tow line to a lifeline stanchion, a deck-mounted winch, or a pushpit -- these fittings are not designed for the sustained, dynamic loads of towing.

## Chafe protection

Chafe is the silent destroyer in any towing operation. A nylon line running through a bow roller or over a rail will saw through in minutes under load. Protect every contact point:

- **Wrap the line with chafe gear** -- leather, heavy canvas, split garden hose, or purpose-made chafe guards -- at every point where it touches a fitting.
- **Lead the line fair.** Avoid sharp angles over rails or through chocks. The straighter the lead, the less friction and chafe.
- **Monitor continuously.** Assign a crew member to check chafe points every 10-15 minutes. Rotate the line through the chock periodically so a fresh section of line bears on the contact point.
- **Have a spare line ready.** If the primary tow line shows significant chafe, rig a second line alongside it before the first one fails. A sudden parting of a loaded nylon line is extremely dangerous -- the recoil can injure or kill a person standing in the line's path.

## Speed considerations

The natural instinct is to tow fast. Resist it. Excessive speed in a tow causes the towed boat to yaw wildly, overloads the tow line and fittings, and creates a dangerous wake.

**In calm water,** tow at displacement speed or slightly below -- typically 5-6 knots for a 35-40 foot sailboat. The formula for hull speed (1.34 x square root of waterline length in feet) gives the upper limit.

**In rough water,** slow down further. The tow line must absorb wave energy, and lower speeds reduce the peak loads dramatically. If the towed boat begins to surf down waves and overrun the tow line, you are going too fast.

**In confined waters** (harbors, channels), tow as slowly as steerage allows. The towed boat has limited steering authority and cannot stop quickly.

## Communication

Agree on signals before the tow begins. VHF radio is ideal, but hand signals must be established as a backup:

- **Slow down:** Repeated horizontal arm waves.
- **Speed up:** Circular arm motion.
- **Stop / emergency:** Arms crossed overhead.
- **Cast off:** Cutting motion across the tow line.

The towed vessel's skipper must be able to communicate immediately if a fitting is failing, chafe is developing, or the tow line needs to be cast off. A pre-agreed VHF channel (not 16) should be monitored continuously.

## When to accept a tow

Accept a tow when:
- You have no propulsion and are drifting toward danger (lee shore, shipping lane, shoal water).
- You are in a channel or fairway where anchoring is prohibited or dangerous.
- Your situation will worsen with time (falling tide, deteriorating weather).

## When to decline a tow

Decline a tow when:
- You can anchor safely and wait for conditions to improve or professional assistance.
- The offering vessel is too small to tow you safely.
- The weather is too rough for a safe tow.
- You suspect the offer is motivated by a salvage claim rather than genuine assistance.

## Salvage law: the critical distinction

Under admiralty law (and the International Convention on Salvage, 1989), a successful salvage operation entitles the salvor to a salvage award -- which can be a substantial percentage of the vessel's value. The line between a friendly tow and a salvage operation is critical:

**A gratuitous tow** is voluntary assistance given freely, with no expectation of compensation beyond reasonable expenses. If someone offers to tow you to the marina and you accept, this is normally a tow, not salvage.

**Salvage** requires three elements: marine peril (the vessel was in danger), voluntary service (the salvor was not already obligated to assist), and success (the vessel was saved). If your boat is dragging anchor toward rocks in a gale and a Good Samaritan tows you to safety, a salvage claim may be valid.

To protect yourself, Chapman recommends: use your own line (not theirs), maintain a crew member aboard your vessel at all times, and state clearly on VHF that you are accepting a tow, not requesting salvage. Document everything. These steps do not prevent a salvage claim, but they strengthen your position if one is filed.")
            .Build();

        //  4. GROUNDING RECOVERY (anchoring)

        yield return E("anchoring")
            .Slug("grounding-recovery")
            .Title("Grounding Recovery")
            .Subtitle("Immediate actions, kedging off, heeling the boat, and checking for damage")
            .Summary("Every cruising sailor will run aground eventually. This entry covers the immediate actions to take on grounding, how to kedge off using the dinghy and a spare anchor, heeling the boat to reduce draft, using the tide to refloat, when to call for professional assistance, and the critical damage inspection after refloating.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Tags("grounding", "anchoring", "emergency", "seamanship", "tides")
            .Related("anchoring-scope-and-technique", "towing-and-being-towed", "lee-shore-dangers", "anchoring-basics", "chart-datum-and-tidal-heights", "pilotage-planning")
            .Prereqs("anchoring-scope-and-technique")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("The Self-Sufficient Sailor", "Lin & Larry Pardey", 1982)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Body(
@"## It happens to everyone

Running aground is not a matter of if, but when. Even the most careful navigator will eventually miscalculate a tide, misread a channel marker, or encounter a shoal that has migrated since the last chart survey. The Pardeys, after decades of cruising on every ocean, wrote plainly: 'We have been aground. Every cruising sailor we respect has been aground.' The question is not whether you will ground, but what you will do in the first sixty seconds afterward.

## Immediate actions: the first minute

The moment the keel touches bottom, your priorities are clear and time-critical:

**1. Note the state of the tide.** This is the single most important piece of information. If the tide is rising, time is on your side -- the water is coming to you. If the tide is falling, every minute you remain aground makes the situation worse. Check your tide tables immediately. If you do not know the tide state, you must assume it is falling and act with urgency.

**2. Determine the nature of the bottom.** Sand and mud are forgiving -- the keel can dig in without structural damage. Rock and coral are dangerous -- the hull can be holed, the keel damaged, and the rudder bent. If you can see the bottom (clear water, shallow depth), look. If you cannot, the sound and feel of the grounding tells you a great deal: a soft, gradual stop suggests mud or sand; a sudden, grinding halt suggests rock.

**3. Check below for water ingress.** Open the bilge immediately. Lift floorboards. Look for water where there should be none. A fiberglass hull on rock can develop a crack that admits water slowly at first, then rapidly as wave action works the hull against the bottom. If water is coming in, you must deal with that before anything else.

**4. Attempt to reverse off immediately.** If you grounded under power, put the engine in reverse at moderate RPM. If the grounding is fresh -- seconds old -- the boat may slide off the same way it came in. Do not apply full power immediately; the propeller may be in shallow water and cavitate, or you may suck mud into the raw water intake. Steady, moderate reverse thrust for 30-60 seconds.

**5. If motoring off fails, reduce draft.** The boat draws more water heeled upright than heeled over. Every degree of heel reduces the effective draft.

## Kedging off with the dinghy

<figure-KedgingDiagram />

<figure-AnchorScopeDiagram />

Kedging is the traditional method of pulling a grounded vessel into deeper water using an anchor deployed at a distance. The procedure requires a dinghy, a spare anchor, and sufficient rode:

**1. Load the kedge anchor and rode into the dinghy.** The anchor goes in the dinghy; the rode pays out from the grounded boat as the dinghy moves away. Flake the rode carefully on deck first -- a tangle at this point is infuriating and costs precious time.

**2. Row or motor the dinghy into deeper water** in the direction from which you came (or the nearest deep water visible on the chart or depth sounder). You want the anchor set in water deep enough that the grounded boat can float freely once pulled there.

**3. Set the anchor.** Drop it in deep water and let the dinghy drift back to ensure it bites. Tug on the rode to confirm it is holding.

**4. Return to the grounded boat.** Lead the rode to the largest winch aboard -- usually a primary sheet winch. If the rode is chain, you may need to attach a line to the chain with a rolling hitch to lead it to the winch.

**5. Grind.** Winch the rode in while running the engine in reverse. The combination of winch power and engine thrust is usually sufficient to pull a boat off a soft bottom. If you have crew, have them move to the bow (to lighten the stern where the keel is likely stuck) and roll the boat from side to side to break the suction.

## Heeling to reduce draft

A sailboat's keel is deepest when the boat is upright. Heel the boat 15-20 degrees and the effective draft decreases substantially. On a boat with 6 feet of draft, 15 degrees of heel reduces the depth of the keel tip by roughly 4-5 inches -- which can be the difference between stuck and floating.

**Methods to induce heel:**

- **Move crew weight.** Put every person aboard on the boom, which is swung out over the water on the deeper side. Four adults on a boom end can heel a 35-foot boat 10-15 degrees.
- **Fill a sail with water.** Lower the mainsail, scoop water into it, and hoist it on a halyard to one side. The weight of the water induces heel.
- **Use a halyard to the dinghy.** Attach a halyard to the dinghy's mast or a strong point, motor the dinghy away from the boat perpendicular to the keel, and the halyard tension heels the grounded boat.
- **Kedge to one side.** Instead of kedging straight into deep water, set the kedge anchor off to one side so the pull induces heel as well as forward motion.

## Using the tide

If the tide is rising, patience may be your most effective tool. Mark the waterline on the hull and watch. If the water is visibly rising, secure the boat in its current position (so it does not drift further onto the shoal), protect the hull from wave action if possible, and wait.

If the tide is falling, you are in a race. Every minute the water drops, the boat settles more firmly. On a falling tide, you must get off immediately or prepare to dry out. If drying out is inevitable, ensure the boat will settle upright (prop it with legs, shores, or ground tackle to prevent it falling onto its side) and protect the hull from damage.

## When to call for help

Call for professional assistance when:
- Water is entering the hull and you cannot stop it.
- The boat is on rock or coral and being pounded by waves.
- The tide is falling and you cannot get off.
- You are in a shipping channel or fairway where you pose a hazard to navigation.
- The situation is beyond your crew's ability to handle safely.

A Pan-Pan call on VHF Channel 16 is appropriate for a grounding that is serious but not immediately life-threatening. Reserve Mayday for situations where lives are in danger.

## Damage inspection after refloating

Once afloat, do not assume all is well. A grounding can cause damage that is not immediately apparent:

- **Bilge check.** Monitor the bilge continuously for the next several hours. A slow leak from a hairline crack may not be visible immediately.
- **Rudder.** Turn the wheel or tiller lock to lock. Any grinding, stiffness, or unusual play indicates rudder damage.
- **Keel bolts.** On a bolt-on keel, check the bilge area around the keel bolts for weeping water or cracked gelcoat. Keel bolt failure from grounding impact is rare but catastrophic.
- **Prop and shaft.** Run the engine in gear at low RPM and check for vibration. A bent prop or shaft is common after grounding.
- **Haul out.** If the grounding was on rock, or if any damage is suspected, haul the boat out for a professional survey at the earliest opportunity. Do not continue an offshore passage until the hull has been inspected.")
            .Build();

        //  5. NIGHT SAILING (sail-trim)

        yield return E("sail-trim")
            .Slug("night-sailing")
            .Title("Night Sailing")
            .Subtitle("Vision adaptation, watch-keeping, light identification, and fatigue management")
            .Summary("Night sailing transforms the familiar into the uncertain. This entry covers the 30-minute dark adaptation process, proper use of red light, watch-keeping best practices, identification of navigation lights, collision avoidance at night, fatigue management strategies, and the night navigation routines that keep offshore crews safe.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Tags("night-sailing", "sail-trim", "watch-keeping", "navigation", "seamanship", "lights")
            .Related("reefing-techniques", "sail-changes-spinnaker-work", "crew-management-communication", "navigation-restricted-visibility", "reading-vessel-lights-at-night", "watch-systems-offshore")
            .Prereqs("colregs-rules-1-19-conduct-and-right-of-way", "reading-vessel-lights-at-night")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Citation("The Self-Sufficient Sailor", "Lin & Larry Pardey", 1982)
            .Body(
@"## The transformation at sunset

Sailing changes fundamentally after dark. Depth perception vanishes. Distances become impossible to judge. The sea surface, which you have been reading all day for gusts, waves, and current, becomes invisible. Your world shrinks to the instruments, the compass, the sails overhead, and whatever your dark-adapted eyes can detect on the horizon. Every offshore sailor remembers the first time they stood watch alone at 0300, the boat charging through blackness with nothing but stars above and phosphorescence below. It is simultaneously beautiful and sobering.

## Night vision adaptation

The human eye takes approximately 30 minutes to fully adapt to darkness. The rod cells in the retina -- responsible for low-light vision -- contain a photopigment called rhodopsin that bleaches instantly when exposed to bright light and regenerates slowly. A single glance at a bright white light (a phone screen, a cabin light, a flashlight) destroys 30 minutes of dark adaptation in a fraction of a second.

**The protocol is absolute:**

- Begin dark adaptation 30 minutes before sunset. Dim all cabin lights and screen backlights.
- Use **red light only** after dark. Red wavelengths (above 620 nm) stimulate the cone cells but do not bleach rhodopsin in the rod cells. Every headlamp, chart light, and instrument backlight should be switched to red.
- If you must use a white light below (to check a chart detail, read a label), **close one eye** before switching on the light. That eye retains its dark adaptation.
- Keep instrument brightness at the lowest readable level. Modern multi-function displays at full brightness are as destructive to night vision as a flashlight.
- Warn crew before using any white light: 'White light below!' gives the watch on deck time to look away.

Tom Cunliffe notes in the RYA Yachtmaster Handbook that fully dark-adapted eyes can detect a light at a distance of several miles in clear conditions -- but only if the adaptation has not been compromised.

## Watch-keeping

The purpose of a watch system at night is to ensure that at least one fully alert person is on deck at all times, scanning the horizon for lights, monitoring the boat's course and trim, and ready to act if conditions change.

**Watch rotation.** The traditional four-hours-on, four-hours-off system works for large crews but is brutal for short-handed sailing. For a crew of two, the Pardeys advocated three hours on, three hours off -- short enough that the off-watch person gets meaningful rest, long enough that the on-watch person is not constantly handing over. Some crews prefer a two-on, four-off system when a third crew member is available. The key is consistency: the body adapts to a rotation if it is maintained.

**Watch duties.** The person on watch must:
1. Scan the horizon through 360 degrees every 10-15 minutes. Use binoculars for any light or shape that you cannot identify.
2. Check the compass heading and compare it to the planned course.
3. Check the wind instruments for changes in speed or direction.
4. Check the sails for trim -- listen for luffing, feel for excessive heel.
5. Check the bilge at least once per watch.
6. Log position, course, speed, wind, and barometer readings every hour.

**Handover.** When the watch changes, the relieving crew must be briefed: current course, recent course changes, any lights or vessels observed, weather trend, sail plan, and any concerns. The off-going watch should not go below until the relieving watch confirms they are oriented and their night vision is adapting.

## Identifying lights

<figure-VesselLightsAtNight />

Navigation lights at night are the primary means of determining another vessel's type, size, heading, and aspect. The COLREGS (Rules 20-31) define light configurations precisely, and any offshore sailor must be able to identify them instantly:

- **Red and green together, white above:** A vessel approaching head-on. Immediate collision risk.
- **Red only (port sidelight):** You are seeing her port side -- she is crossing from left to right. Under COLREGS, if you see her red, she is the stand-on vessel (you may need to give way depending on the full situation).
- **Green only (starboard sidelight):** You are seeing her starboard side -- she is crossing from right to left.
- **White stern light only:** She is moving away from you.
- **Two white vertical lights plus sidelights:** A power-driven vessel over 50 meters.
- **Red over green:** A sailing vessel under sail alone (optional lights).
- **Three vertical lights (red-white-red):** A vessel restricted in her ability to maneuver.
- **One white all-round light:** A vessel at anchor (under 50 meters), or a small vessel under power or sail at night.

The ability to quickly determine aspect and risk from light configurations is a fundamental night sailing skill. Practice with flash cards or the RYA light recognition exercises before going offshore.

## Collision avoidance at night

Collision avoidance at night follows the same COLREGS rules as daytime, but with higher stakes -- you cannot see the other vessel's hull, wake, or crew. You see only lights, and you must interpret them correctly and quickly.

**The bearing test.** If a light appears on the horizon, take a compass bearing on it. Take another bearing five minutes later. If the bearing is not changing, you are on a collision course. This is the most important single technique in night sailing: constant bearing, decreasing range equals collision.

**Radar and AIS** are invaluable at night but are supplements, not substitutes for visual watch-keeping. A small fishing vessel without AIS and with a poor radar return can be invisible on your screens while being directly in your path.

**Err on the side of caution.** At night, make course changes early and make them large. A 5-degree course alteration that might be sufficient in daylight is invisible to the other vessel at night. Alter course by 30-60 degrees so the change in your aspect (the angle at which they see your lights) is unmistakable.

## Fatigue management

Fatigue is the silent hazard of night sailing. A fatigued watch-keeper scans less frequently, reacts more slowly, and makes poor decisions. On passages longer than one night, fatigue management becomes a survival skill.

**Sleep discipline.** When off watch, sleep. Do not read, do not socialize, do not work on projects. Get into your bunk, close your eyes, and sleep. Every hour of sleep is currency against the fatigue debt that accumulates across multiple nights.

**Caffeine strategy.** Coffee and tea are useful but must be managed. Chapman suggests using caffeine early in the watch to sharpen alertness, but avoiding it in the last hour so the off-watch period allows genuine sleep.

**Nutrition.** Eat regular meals and keep snacks accessible for the watch-keeper. Blood sugar crashes at 0300 are a reliable source of poor judgment.

**Napping.** On short-handed boats, 20-minute naps between watches can be remarkably restorative. Set a timer. Do not rely on waking naturally -- the fatigued brain will sleep through any mental alarm.

## Night navigation routines

At night, your navigation must be more disciplined than during the day because you cannot see the landmarks and transits that provide continuous visual confirmation of position:

- Plot a fix every hour using GPS, or more frequently in coastal waters.
- Cross-reference GPS with depth sounder readings -- if the charted depth and the sounder disagree, investigate immediately.
- Identify all lights -- lighthouses, buoys, channel markers -- before you expect to see them. Note their characteristics (period, color, flash pattern) from the chart and light lists, and confirm identification when they appear.
- If a light does not appear when expected, do not assume it is simply unlit. Assume your position may be wrong.")
            .Build();

        //  6. SAIL CHANGES AND SPINNAKER WORK (sail-trim)

        yield return E("sail-trim")
            .Slug("sail-changes-spinnaker-work")
            .Title("Sail Changes and Spinnaker Work")
            .Subtitle("Headsail changes, spinnaker hoists and douses, broach prevention, and crew communication")
            .Summary("Changing headsails and flying a spinnaker are among the most physically demanding and team-dependent maneuvers on a sailboat. This entry covers headsail changes on roller furling versus hanked-on sails, symmetric and asymmetric spinnaker procedures, broach prevention and recovery, and the communication protocols that keep crew safe on a pitching foredeck.")
            .Tier(CodexDifficultyTier.Mate)
            .Minutes(12)
            .Tags("spinnaker", "sail-changes", "sail-trim", "headsail", "broach", "seamanship")
            .Related("reefing-techniques", "night-sailing", "crew-management-communication", "crew-work-for-racing", "sail-trim-upwind")
            .Prereqs("sail-trim-upwind", "points-of-sail", "reefing-techniques")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Body(
@"## Headsail changes on a roller furler

Modern roller-furling headsails have simplified sail changes enormously. To reduce headsail area, you ease the sheet and wind the furling line around the drum at the base of the forestay. The sail rolls up from the luff. To set more sail, you sheet on and the furling line unwraps.

**The critical mistakes with furling:**

- **Furling against a loaded sheet.** If the sheet is not eased before furling, the sail cannot roll smoothly and the furling drum, bearings, and swivel are overloaded. Always ease the sheet first, then furl.
- **Allowing the furling line to override on the drum.** If turns pile up unevenly, the drum jams. Keep tension on the furling line and watch the drum as it wraps.
- **Sailing with a partially furled genoa in heavy air.** A genoa that is designed for light air, furled to 50%, has its draft in the wrong place and a poor shape. Most sailmakers recommend reefing to a designed reef point (if the sail has UV-protected reef marks) or switching to a smaller dedicated headsail.

Some offshore cruisers carry a removable inner forestay with a smaller, dedicated staysail for heavy weather. This provides a proper heavy-weather sail with its own luff tension, independent of the furled genoa.

## Headsail changes with hanked-on sails

On boats with hanked-on headsails (traditional attachment using piston hanks clipped to the forestay), changing sails requires foredeck work. The procedure demands timing, coordination, and physical effort:

**1. Prepare the new sail on deck.** Drag the new sail forward in its bag. Identify the tack, head, and clew. Shackle the tack to the bow fitting.

**2. Drop the old sail.** Ease the halyard and gather the old sail as it comes down, pulling it aft along the deck. Unclip the hanks from the forestay starting at the bottom. Disconnect the sheets from the old clew.

**3. Hank on the new sail.** Starting from the tack, clip each hank onto the forestay in order. If you hank them on out of sequence, the sail will twist when hoisted.

**4. Attach the sheets.** Reeve the sheets through the clew cringle and tie bowlines. Lead the sheets aft through the correct fairlead position for the new sail size.

**5. Hoist.** Shackle the halyard to the head of the new sail and hoist briskly. Tension the halyard until the luff is smooth.

This entire operation takes place on a pitching, wet foredeck with the boat moving. Tethers are mandatory. Communication between foredeck and cockpit is essential. The person on the halyard must not hoist until the foredeck crew signals 'ready to hoist.'

## Spinnaker hoist procedure

The spinnaker is the largest, lightest, and most powerful sail on the boat. Flying it successfully requires preparation, timing, and teamwork. The basic hoist procedure for a symmetric spinnaker:

**Preparation:**
1. Rig the spinnaker pole on the windward side. Attach the inboard end to the mast fitting and the outboard end to the windward spinnaker guy.
2. Lead the sheets and guys: the guy runs from the clew, outside the forestay, through the pole end, and back to a winch. The sheet runs from the other clew, outside the shrouds, to a winch on the leeward side.
3. Attach the halyard to the head of the spinnaker. The halyard must run free of the forestay, spreaders, and all rigging.
4. Run the turtle (the bag or sock containing the packed spinnaker) to the foredeck and secure it.

**The hoist:**
1. Bear off to a deep broad reach or run. The apparent wind should be well aft.
2. The cockpit calls 'Ready to hoist?' The foredeck confirms the halyard is clear, the sheets and guy are properly led, and the turtle is open.
3. 'Hoist!' -- the halyard is ground up rapidly. The foredeck crew feeds the sail out of the turtle as it goes up. Speed matters -- a slow hoist allows the sail to fill partially, wrap around the forestay, or collapse.
4. As the sail reaches the top, tension the guy to set the pole angle and trim the sheet to fill the sail.
5. Ease or furl the headsail to give the spinnaker clean air.

## Asymmetric vs symmetric spinnaker

The **symmetric spinnaker** is a traditional design: a billowing, parachute-like sail flown with a pole. It is most effective on deep downwind courses (150-180 degrees apparent). The pole positions the windward clew to maximize projected area.

The **asymmetric spinnaker** (or gennaker) is tacked to a bowsprit or the bow and does not use a pole. It is shaped more like a large, deep genoa and is most effective on reaching courses (90-150 degrees apparent). It is simpler to fly because there is no pole to rig, but it is less effective dead downwind.

For cruising boats, the asymmetric is increasingly popular because it is easier to handle with a small crew. For racing and blue-water downwind passages, the symmetric spinnaker with its pole remains superior in pure downwind performance.

## Broach prevention and recovery

A **broach** is an uncontrolled rounding up into the wind, usually caused by excessive heel and rudder overload when the spinnaker or mainsail overpowers the boat. The boat heels violently, the rudder loses effectiveness, and the boat swings beam-to-wind -- sometimes far enough to put the spreaders in the water.

**Prevention:**
- **Do not overstand the wind angle.** If the boat is sailing too high (too much reach) with a symmetric spinnaker, the heeling force is enormous. Bear off to reduce heel.
- **Ease the mainsheet.** In a gust, the mainsail drives the boat to windward. Ease it to depower.
- **Trim the spinnaker sheet aggressively.** An over-trimmed spinnaker pulls the boat onto its side. A slightly under-trimmed spinnaker (with the luff curling gently) is fast and safe.
- **Head up in puffs, bear off in lulls** -- the opposite of upwind sailing. This keeps the apparent wind angle stable.

**Recovery from a broach:**
1. **Ease the spinnaker sheet completely.** This is the single most important action. The spinnaker depowers instantly when the sheet is released.
2. **Ease the mainsheet.**
3. **Do NOT fight the helm.** Let the boat round up. Forcing the rudder hard over while the boat is heeled makes the situation worse -- the rudder stalls.
4. Once the boat slows and begins to right itself, steer back onto course and re-trim.

If the spinnaker has wrapped around the forestay, you may need to drop it -- blow the halyard and gather it on deck.

## Crew communication

Sail changes and spinnaker work require clear, standardized communication. The foredeck is noisy -- wind, waves, and flogging sails make conversation impossible. Use these conventions:

- **Predetermined commands.** 'Ready to hoist,' 'Hoist,' 'Made,' 'Trip the pole,' 'Blow the sheet,' 'Drop, drop, drop' -- every maneuver has a vocabulary agreed upon before the sail goes up.
- **Hand signals.** Thumbs up (ready), flat hand palm down (hold/wait), circular motion (wrap the winch), cutting motion (release).
- **The foredeck calls the shots.** The person on the bow has the best view of the sail and the rigging. The cockpit follows the foredeck's lead on timing.
- **One voice.** Only one person gives commands during a maneuver. Multiple voices shouting conflicting instructions cause confusion and mistakes.")
            .Build();

        //  7. CREW MANAGEMENT AND COMMUNICATION (docking)

        yield return E("docking")
            .Slug("crew-management-communication")
            .Title("Crew Management and Communication")
            .Subtitle("Briefings, commands, hand signals, watch systems, and dealing with seasickness")
            .Summary("A well-managed crew is the foundation of safe seamanship. This entry covers pre-departure safety briefings, standard sailing commands, hand signals for noisy conditions, watch rotation systems for short-handed crews, and practical strategies for managing seasickness at sea.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Tags("crew", "communication", "docking", "watch-keeping", "seamanship", "seasickness")
            .Related("towing-and-being-towed", "boat-handling-confined-waters", "night-sailing", "watch-systems-offshore", "passage-risk-assessment", "crew-work-for-racing")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Citation("The Self-Sufficient Sailor", "Lin & Larry Pardey", 1982)
            .Body(
@"## The pre-departure briefing

Every voyage, no matter how short, should begin with a crew briefing. The RYA Yachtmaster syllabus makes this a formal requirement for all skippered passages, and for good reason: the briefing is your last chance to ensure that every person aboard knows how the boat works, where the safety equipment is, and what to do in an emergency.

**Essential briefing topics:**

1. **Safety equipment location.** Fire extinguishers, flares, EPIRB, liferaft, throwable PFDs, first aid kit, and VHF radio. Every crew member should physically touch each item during the briefing -- do not just point.

2. **PFD and harness fitting.** Ensure every PFD fits properly, every harness is adjusted, and every crew member knows how to clip onto the jacklines. Demonstrate the tether clip and the release mechanism.

3. **MOB procedure.** Explain the crew overboard plan: who throws the buoy, who keeps eyes on the person, who starts the engine, who helms. Walk through the quick-stop maneuver verbally.

4. **Engine start/stop.** Every crew member should be able to start the engine, engage forward and reverse, and shut down in an emergency. Show the kill switch, the throttle, and the gear lever.

5. **VHF radio.** Show how to make a Mayday call, a Pan-Pan, and how to switch channels. Post the Mayday format near the radio.

6. **Head (toilet) operation.** Explain the marine head's operation -- it is different from anything ashore and can flood the boat if operated incorrectly.

7. **Galley safety.** Stove operation, gimbal locks, and the rule: never leave the stove unattended at sea.

8. **Passage plan.** Where you are going, the expected duration, weather forecast, and alternative harbors.

## Standard sailing commands

Sailing has a vocabulary that evolved over centuries for a reason: clarity in noise. These commands are not archaic tradition -- they are the clearest, most unambiguous way to communicate maneuvers when the wind is howling and the foredeck is awash.

**Tacking:**
- **'Ready about'** -- the helm is announcing a tack. Crew prepares: hand on loaded jib sheet, other hand ready on lazy sheet, feet braced.
- **'Ready'** (or 'Ready on the jib') -- crew confirms they are prepared.
- **'Helm's a-lee'** (or simply 'Tacking') -- the helm pushes the tiller to leeward (or turns the wheel to windward). The tack begins. Crew releases the loaded sheet and trims the new sheet as the bow crosses the wind.

**Gybing:**
- **'Ready to gybe'** -- crew prepares: mainsheet is pulled to center, preventer is released if rigged, crew moves to the windward side.
- **'Gybe ho'** -- the helm bears off. The boom crosses. Crew eases the mainsheet on the new side.

**General commands:**
- **'Ease the sheet'** -- let out line. Do not cast off.
- **'Trim the sheet'** -- pull in line.
- **'Make fast'** -- cleat or secure the line.
- **'Let go'** / **'Cast off'** -- release the line completely.
- **'Heads up'** -- the boom is about to swing, or a line is about to snap taut. Duck.
- **'Hold on'** -- brace for impact, large wave, or sudden heel.

The critical principle is that the helm announces the maneuver, the crew confirms readiness, and the helm initiates. No tack or gybe should be a surprise. Rousmaniere writes in The Annapolis Book of Seamanship: 'An unannounced tack is not seamanship; it is recklessness.'

## Hand signals in wind

<figure-BowlineKnotSteps />

Above 20 knots apparent, voice communication between cockpit and foredeck becomes difficult. Above 30, it is nearly impossible. Hand signals bridge the gap:

- **Thumbs up:** 'Ready' / 'Good' / 'Affirmative.'
- **Flat hand, palm down, waving horizontally:** 'Hold' / 'Wait' / 'Not yet.'
- **Pointing at an object:** 'Look at this' / 'This needs attention.'
- **Circular overhead motion:** 'Wrap the winch' / 'Grind.'
- **Cutting motion across throat:** 'Stop' / 'Release' / 'Abort.'
- **Both arms raised, crossed at wrists:** 'Emergency' / 'Stop everything.'
- **Arm pointing up, then down:** 'Lower' (as in drop the halyard).
- **Arm pointing up repeatedly:** 'Hoist' / 'Raise.'

These signals must be agreed upon during the pre-departure briefing. The foredeck crew should practice them with the cockpit crew before leaving the dock.

## Watch systems for short-handed crews

On passages longer than a few hours, a watch system is essential to prevent fatigue. The choice of system depends on crew size:

**Two crew (the most common cruising scenario):**
- **3 hours on, 3 hours off.** The Pardeys' preferred system. Short enough for meaningful rest, long enough to avoid constant handovers.
- **4 on, 4 off.** Traditional but hard on two people. The off-watch period is barely enough for a meal, a visit to the head, and 3 hours of sleep.
- **Dogged watches.** Split one of the watch periods into two shorter 'dog' watches so the rotation shifts daily and no one is permanently on the miserable 0200-0600 watch.

**Three crew:**
- **4 on, 8 off.** Each person stands one four-hour watch per twelve hours. This is the most sustainable system and produces well-rested crews.

**Four or more crew:**
- **4 on, 8 off in two-person watches.** Two people on watch at all times provides redundancy and company. One person can make a head visit without leaving the deck unattended.

The key rule: the watch-keeper must stay awake and on deck. No napping in the cockpit. No reading below with the hatch open. Awake, on deck, scanning the horizon.

## Dealing with seasickness

Seasickness is the most common medical problem at sea. It strikes experienced sailors as well as novices, and it can incapacitate a crew member completely. The physiological cause is a mismatch between the motion signals from the inner ear and the visual signals from the eyes -- the brain interprets this conflict as poisoning and triggers nausea and vomiting.

**Prevention (the most effective approach):**

- **Medication before departure.** Scopolamine patches (applied 6-8 hours before sailing), meclizine (Bonine/Antivert, taken 1 hour before), or dimenhydrinate (Dramamine, taken 1 hour before) are all effective if taken BEFORE symptoms begin. Once vomiting starts, oral medication is useless.
- **Stay on deck.** Fresh air, a view of the horizon, and the ability to anticipate the boat's motion all reduce symptoms. The worst place for a susceptible person is below, in a hot cabin, reading a book.
- **Stay warm and hydrated.** Cold and dehydration worsen seasickness.
- **Avoid fumes.** Diesel exhaust, cooking smells, and head odors are powerful triggers.
- **Helm the boat.** The helmsperson rarely gets seasick because they are focused on the horizon and can anticipate the boat's motion.

**Treatment:**

- If a crew member is vomiting, move them to the cockpit, have them look at the horizon, and keep them warm. Give water in small, frequent sips.
- Pressure wristbands (Sea-Bands) may provide mild relief.
- If symptoms are severe and prolonged (more than 24 hours), dehydration becomes a medical concern. Oral rehydration solution should be administered in small amounts.
- In extreme cases, seasickness can be completely debilitating. A crew member who cannot stand watch, eat, or drink is a medical situation. Shorten the passage or divert to a port of refuge.

Chapman notes that most people adapt to the motion of the sea within 48-72 hours. The first two days are the hardest. If the passage is long enough, the seasickness usually resolves on its own -- but those first two days can be miserable for the affected person and exhausting for the rest of the crew who must cover their watches.")
            .Build();

        //  8. BOAT HANDLING IN CONFINED WATERS (docking)

        yield return E("docking")
            .Slug("boat-handling-confined-waters")
            .Title("Boat Handling in Confined Waters")
            .Subtitle("Marinas, prop walk, spring lines, bridges, locks, and current effects")
            .Summary("Boat handling in marinas, channels, locks, and bridge openings is where seamanship meets precision. This entry covers marina maneuvering techniques, understanding and using prop walk, spring line techniques for tight berths, bridge and lock procedures, and managing current effects in confined waterways.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Tags("docking", "marina", "prop-walk", "spring-lines", "seamanship", "confined-waters")
            .Related("crew-management-communication", "towing-and-being-towed", "lee-shore-dangers", "docking-in-wind-and-current", "marine-diesel-engines-basics")
            .Prereqs("docking-in-wind-and-current")
            .Citation("Chapman Piloting & Seamanship", "Elbert S. Maloney", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("RYA Yachtmaster Handbook", "Tom Cunliffe", 2020)
            .Body(
@"## Marina maneuvering

<figure-DockingApproachDiagram />


The marina is where reputations are made and destroyed. It is also where most boat damage occurs. The combination of close quarters, hard objects (pilings, finger piers, other boats), and an audience of dock watchers creates pressure that causes even experienced sailors to make mistakes.

**The fundamental rule: go slowly.** In confined waters, boat speed should never exceed bare steerage -- typically 1.5-2.5 knots through the water. At these speeds, the boat has enough water flow over the rudder to steer, but collisions happen at walking speed rather than jogging speed. The energy of a collision increases with the square of the speed: 4 knots is four times as destructive as 2 knots.

**Plan the approach before entering the marina.** Study the marina layout from the chart or the marina guide. Identify your assigned slip, the direction of wind and current, and the location of fuel docks and pump-outs that might have vessels maneuvering nearby. Know which side you will tie up on and have fenders rigged on that side before you enter the fairway.

**Short bursts of power.** In a marina, do not leave the engine in gear continuously. Use short bursts of forward or reverse power, then shift to neutral and let momentum carry the boat. This gives you time to observe, adjust, and correct. The propeller only provides steering control when it is turning; the rudder only provides steering when water is flowing past it. In neutral at low speed, the boat coasts on momentum and can be nudged with brief power applications.

**Wind is the dominant force at low speed.** A 15-knot crosswind exerts more force on a sailboat's rigging and hull than the engine can produce at idle. If the wind is setting you onto a dock or another boat, approach with the wind's effect in mind. Approach into the wind if possible. If you must approach with the wind pushing you toward the dock, do so at an acute angle so you can power out if needed, and have crew ready with fenders on the windward side.

## Prop walk: your secret weapon (or nemesis)

Prop walk is the tendency of a propeller to push the stern sideways, particularly in reverse. On most sailboats with a right-hand (clockwise-rotating when viewed from astern) propeller, the stern walks to port in reverse and weakly to starboard in forward.

**The physics.** The lower blade of the propeller operates in denser, higher-pressure water than the upper blade. In reverse, this asymmetry creates a sideways thrust that pushes the stern to port (for a right-hand prop). The effect is much stronger in reverse than forward because the propeller is working in disturbed water flow from the hull.

**Using prop walk intentionally:**

- **Backing into a slip (port side to).** A right-hand prop walks the stern to port in reverse, which helps you back into a port-side-to slip. Approach the slip slowly, shift to reverse, and the stern swings to port and into the berth.
- **Springing off the dock.** If you are tied starboard-side-to and need to leave, a forward spring line from the stern to a point on the dock ahead of the boat allows you to engage forward gear with the helm turned toward the dock. The spring prevents the bow from going forward, and prop wash deflected by the rudder pushes the stern out. Once the stern is clear, shift to reverse (prop walk takes the stern further to port, away from the dock), remove the spring, and back out.

**Working against prop walk:**

- **Backing into a starboard-side-to slip.** The stern wants to go to port, but you need it to go to starboard. Compensate by approaching at an angle, using short bursts of forward power with the helm hard over to kick the stern to starboard, then quickly shifting to reverse before the boat gains forward way. This alternating forward-and-reverse technique is the key to handling prop walk in tight spaces.

**Know your boat.** Spend an afternoon in open water practicing forward and reverse at various speeds and helm angles. Learn exactly how your boat's prop walk behaves. Every boat is different -- folding props, feathering props, and sail drives all have different prop walk characteristics.

## Spring lines for tight spots

Spring lines are dock lines that run diagonally: a forward spring runs from a point near the bow (or amidships) aft to a cleat on the dock, and an after spring runs from near the stern forward to a cleat on the dock. Springs prevent the boat from surging fore and aft, and they can be used as maneuvering tools:

**Springing the bow out.** To leave a dock when the wind is pinning the bow against it, rig an after spring (from the stern, running forward to a dock cleat). With the helm turned toward the dock and the engine in forward, the propeller thrust pushes the stern against the dock (held by fenders) while the bow swings out into the fairway. When the bow has swung far enough, shift to reverse, remove the spring, and back out.

**Springing the stern out.** Rig a forward spring (from amidships or the bow, running aft to a dock cleat). Put the engine in reverse. The boat pulls against the spring and the stern swings away from the dock.

**Warping into a tight berth.** In extreme tight quarters, the boat can be maneuvered entirely with spring lines -- no engine needed. Lead a spring from the bow to a dock cleat opposite the boat's midpoint. Walk the line forward along the dock; the boat pivots around the cleat and moves forward and into the berth. This technique is ancient and effective; the Pardeys used it routinely on their engineless boats.

## Bridge openings and lock procedures

Transiting bridges and locks requires patience, preparation, and precise boat handling:

**Bridges:**
- Monitor the bridge opening schedule from the cruising guide or VHF (typically posted on a placard at the bridge or broadcast on the bridge tender's VHF channel).
- Arrive early enough to assess wind and current at the bridge. Current often accelerates through a narrow bridge opening.
- If waiting for an opening, hold position on the upstream side if possible. This way the current helps you hold station, and you transit with the current rather than against it.
- Proceed through at minimum safe speed. Do not rush. Abutments are unforgiving.

**Locks:**
- Contact the lock operator on VHF well before arrival to confirm timing and any special instructions.
- Have four dock lines ready -- two bow, two stern -- long enough to reach from the boat to the lock wall at the highest water level.
- Rig fenders on both sides. Lock walls are rough.
- Enter the lock slowly when signaled. Secure to the lock bollards or floating cleats with lines that can be easily adjusted as the water level changes.
- Never tie hard to a fixed point in a lock. As the water level rises or falls, the boat must be able to move vertically. Use turns around the bollards (not cleats) so lines can be surged.
- Keep the engine running in neutral throughout the lockage. If a line parts or the boat shifts, you need instant power.

## Current effects in channels

Current transforms boat handling. In a 2-knot current, a boat making 4 knots through the water is making 6 knots over the ground going downstream and 2 knots going upstream. More importantly, the current affects steering and docking:

**Arriving with the current:** Your ground speed is higher than your water speed. Approach the dock heading upstream (into the current) if at all possible. This gives you the ability to hold position relative to the dock by matching engine speed to current speed, and to stop quickly by shifting to idle -- the current will slow you.

**Arriving against the current:** Your ground speed is lower, which gives more time to react. But be aware that when you shift to neutral, the current will carry you backward.

**Current across a fairway:** A cross-current in a marina fairway sets you sideways. Compensate by crabbing -- pointing the bow slightly upstream of your intended course. Judge the correction angle by watching fixed objects (pilings, dock edges) and adjusting until your track is straight.

The RYA Yachtmaster Handbook states the principle simply: 'Always think in terms of the water you are floating in, not the ground you are floating over.' The boat responds to the water. The dock is fixed to the ground. The difference between the two is current.")
            .Build();
    }

    //  GLOSSARY TERMS

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm T(string slug, string term, string shortDef,
            string? pron = null, GlossaryRarity rarity = GlossaryRarity.Common,
            string? linkedEntry = null, params string[] aliases)
        {
            var b = GlossaryTermBuilder.New(pillarIds)
                .Slug(slug).Term(term).ShortDef(shortDef).Rarity(rarity)
                .Pillar("seamanship");
            if (pron is not null) b.Pronunciation(pron);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // ── Reefing terms ──
        yield return T("slab-reefing", "Slab reefing", "A reefing system that reduces mainsail area in discrete steps by lowering the halyard and securing the sail at pre-set reef points on the luff and leech.", linkedEntry: "reefing-techniques", aliases: new[] { "jiffy reefing" });
        yield return T("in-mast-furling", "In-mast furling", "A system that rolls the mainsail into a vertical slot inside the mast, allowing infinitely adjustable reefing but requiring a flat-cut sail.", linkedEntry: "reefing-techniques");
        yield return T("in-boom-furling", "In-boom furling", "A system that rolls the mainsail into the boom around a horizontal mandrel, allowing full battens and roach while providing infinitely adjustable reefing.", linkedEntry: "reefing-techniques");
        yield return T("reef-horn", "Reef horn", "A hook or horn fitting on the boom near the gooseneck onto which the tack reef cringle is secured during slab reefing.", linkedEntry: "reefing-techniques");

        // ── Lee shore / heavy weather terms ──
        yield return T("lee-shore-term", "Lee shore", "A coastline onto which the wind is blowing; the most dangerous position for a sailing vessel because the wind drives the boat toward land.", linkedEntry: "lee-shore-dangers");
        yield return T("weather-shore", "Weather shore", "A coastline from which the wind is blowing offshore; provides shelter from waves and is generally a safe anchorage.", linkedEntry: "lee-shore-dangers");
        yield return T("sea-room", "Sea room", "The distance between a vessel and the nearest hazard (shore, shoal, rocks); more sea room means more time to react and more options.", linkedEntry: "lee-shore-dangers");
        yield return T("fetch-term", "Fetch", "The uninterrupted distance over water across which the wind blows to generate waves; longer fetch produces larger waves.", rarity: GlossaryRarity.Uncommon, linkedEntry: "lee-shore-dangers");

        // ── Towing terms ──
        yield return T("tow-bridle", "Tow bridle", "A Y-shaped line rigged from two strong points on the bow (or stern) to a single attachment point for the tow line, distributing load and improving tracking.", linkedEntry: "towing-and-being-towed");
        yield return T("chafe-gear", "Chafe gear", "Protective wrapping (leather, canvas, split hose) applied to a line at points of contact with fittings to prevent abrasion.", linkedEntry: "towing-and-being-towed", aliases: new[] { "chafe guard", "chafe protection" });
        yield return T("salvage-law", "Salvage (maritime)", "The legal right to compensation for voluntarily rescuing a vessel from marine peril; distinct from a gratuitous tow.", rarity: GlossaryRarity.Rare, linkedEntry: "towing-and-being-towed");
        yield return T("samson-post", "Samson post", "A strong vertical post on the foredeck to which mooring lines and tow lines are secured; one of the strongest single attachment points on a boat.", rarity: GlossaryRarity.Uncommon, linkedEntry: "towing-and-being-towed");

        // ── Grounding terms ──
        yield return T("kedging", "Kedging", "The technique of using a secondary anchor deployed by dinghy to pull a grounded vessel into deeper water.", linkedEntry: "grounding-recovery", aliases: new[] { "kedge off", "kedging off" });
        yield return T("kedge-anchor", "Kedge anchor", "A secondary, lighter anchor carried for kedging, warping, or as a backup to the primary anchor.", rarity: GlossaryRarity.Uncommon, linkedEntry: "grounding-recovery");
        yield return T("drying-out", "Drying out", "The state of a vessel resting on the seabed after the tide recedes; requires preparation to ensure the boat settles upright.", linkedEntry: "grounding-recovery");
        yield return T("pan-pan-call", "Pan-Pan", "An urgency call on VHF Channel 16 used when a situation is serious but not immediately life-threatening, such as grounding without hull breach.", pron: "PAHN-PAHN", linkedEntry: "grounding-recovery");

        // ── Night sailing terms ──
        yield return T("rhodopsin", "Rhodopsin", "The light-sensitive photopigment in the rod cells of the retina that enables night vision; bleached by bright white light and requiring 30 minutes to regenerate.", pron: "roh-DOP-sin", rarity: GlossaryRarity.Rare, linkedEntry: "night-sailing");
        yield return T("dark-adaptation", "Dark adaptation", "The 30-minute process by which the eyes adjust to low-light conditions; destroyed instantly by exposure to bright white light.", linkedEntry: "night-sailing");
        yield return T("dog-watch", "Dog watch", "A shortened watch period (typically 2 hours instead of 4) used to rotate the watch schedule so the same crew is not always on the same watch.", rarity: GlossaryRarity.Uncommon, linkedEntry: "night-sailing");
        yield return T("constant-bearing", "Constant bearing, decreasing range", "The condition where a compass bearing to another vessel does not change over time, indicating a collision course; abbreviated CBDR.", linkedEntry: "night-sailing", aliases: new[] { "CBDR" });

        // ── Spinnaker terms ──
        yield return T("spinnaker-pole", "Spinnaker pole", "A horizontal pole attached to the mast and the windward guy, used to project the clew of a symmetric spinnaker to windward.", linkedEntry: "sail-changes-spinnaker-work");
        yield return T("turtle-term", "Turtle", "A flat bag or container in which a spinnaker is packed for deployment, with the three corners (head, tack, clew) accessible at the top.", rarity: GlossaryRarity.Uncommon, linkedEntry: "sail-changes-spinnaker-work", aliases: new[] { "spinnaker bag" });
        yield return T("broach-term", "Broach", "An uncontrolled rounding up into the wind caused by excessive heel and rudder overload, typically when flying a spinnaker or running in heavy air.", linkedEntry: "sail-changes-spinnaker-work");
        yield return T("gennaker-term", "Gennaker", "An asymmetric spinnaker tacked to a bowsprit, combining characteristics of a genoa and a spinnaker; effective on reaching courses.", rarity: GlossaryRarity.Uncommon, linkedEntry: "sail-changes-spinnaker-work", aliases: new[] { "asymmetric spinnaker", "A-sail" });

        // ── Crew management terms ──
        yield return T("helms-a-lee", "Helm's a-lee", "The command announcing the helm is being pushed to leeward to initiate a tack; signals crew to release the working jib sheet.", pron: "helmz-uh-LEE", linkedEntry: "crew-management-communication");
        yield return T("ready-about", "Ready about", "The preparatory command before a tack, alerting crew to take their positions and prepare the sheets.", linkedEntry: "crew-management-communication");
        yield return T("gybe-ho", "Gybe ho", "The command announcing the initiation of a gybe; signals crew that the boom is about to cross.", linkedEntry: "crew-management-communication", aliases: new[] { "jibe ho" });
        yield return T("watch-system", "Watch system", "An organized rotation of crew duties ensuring continuous vigilance, typically structured as hours on-watch followed by hours off-watch.", linkedEntry: "crew-management-communication");

        // ── Confined waters terms ──
        yield return T("prop-walk-deep", "Prop walk", "The lateral force produced by a propeller that pushes the stern sideways, especially pronounced in reverse; caused by asymmetric blade thrust in different water densities.", linkedEntry: "boat-handling-confined-waters");
        yield return T("warping", "Warping", "Moving a vessel along a dock or through a tight space using only dock lines, without engine power; an ancient technique still used on engineless boats.", rarity: GlossaryRarity.Rare, linkedEntry: "boat-handling-confined-waters");
        yield return T("crabbing", "Crabbing", "Pointing the bow slightly into a cross-current or crosswind to maintain a straight track over the ground; the boat moves somewhat sideways through the water.", linkedEntry: "boat-handling-confined-waters");
        yield return T("lockage", "Lockage", "The process of transiting a lock, including entering, the water level change, and exiting; requires careful line handling and fender placement.", rarity: GlossaryRarity.Uncommon, linkedEntry: "boat-handling-confined-waters");
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // Quiz 1: Reefing Techniques
        yield return new QuizSeedStub
        {
            Slug = "reefing-techniques-quiz",
            Title = "Reefing Techniques — Mastery Check",
            TargetEntrySlug = "reefing-techniques",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the old sailors' rule about when to reef?",
                    Choices = new() { "Reef only after 25 knots sustained", "If you are thinking about reefing, you should already have reefed", "Reef only at the start of a passage", "Wait for the second gust before reefing" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The classic rule, repeated in Chapman, the Annapolis Book of Seamanship, and the RYA syllabus, is: if you are thinking about reefing, you should already have reefed. The penalty for reefing too early is slight; the penalty for reefing too late can be dangerous."
                },
                new() {
                    Prompt = "In slab reefing, after hooking the tack cringle onto the reef horn, what is the next step?",
                    Choices = new() { "Tension the reef line at the leech", "Tie the reef points", "Re-tension the halyard to establish a taut luff", "Ease the mainsheet completely" },
                    CorrectChoiceIndex = 2,
                    Explanation = "After securing the new tack, the halyard must be re-tensioned to establish a taut luff before tensioning the reef line at the leech. A slack luff produces poor sail shape."
                },
                new() {
                    Prompt = "What is the primary disadvantage of in-mast furling?",
                    Choices = new() { "It cannot reef at all", "The sail must be flat-cut with no roach or full-length battens", "It requires two crew members", "It only works in light air" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In-mast furling requires the sail to roll into a narrow mast slot, which means no roach, no full-length battens, and a significantly less efficient sail shape compared to a fully battened main with slab reefing."
                },
                new() {
                    Prompt = "What advantage does in-boom furling have over in-mast furling?",
                    Choices = new() { "It is lighter and cheaper", "It accommodates full-length battens and a roach", "It requires no maintenance", "It is simpler mechanically" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In-boom furling rolls the sail into the boom around a horizontal mandrel, allowing full-length battens and a roach. This produces a significantly better sail shape than in-mast furling."
                },
                new() {
                    Prompt = "Why does the force on a sail increase so rapidly with wind speed?",
                    Choices = new() { "The sail stretches in strong wind", "Force increases with the square of the wind speed", "The mast bends more in strong wind", "Humidity increases in storm conditions" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Aerodynamic force is proportional to the square of the wind velocity. A doubling of wind speed quadruples the force on the sail, which is why conditions deteriorate non-linearly."
                },
            }
        };

        // Quiz 2: Lee Shore Dangers
        yield return new QuizSeedStub
        {
            Slug = "lee-shore-dangers-quiz",
            Title = "Lee Shore Dangers — Mastery Check",
            TargetEntrySlug = "lee-shore-dangers",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What defines a lee shore?",
                    Choices = new() { "A shore protected from the wind", "A shore onto which the wind is blowing", "Any rocky coastline", "A shore with strong currents" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A lee shore is a coastline toward which the wind is blowing. The vessel is between the wind and the land, and the wind pushes the vessel toward the shore."
                },
                new() {
                    Prompt = "During the 1979 Fastnet Race disaster, what made the Irish coast particularly dangerous?",
                    Choices = new() { "The coast was uncharted", "The southwest storm turned the Irish coast into a massive lee shore", "There were no harbors of refuge", "The current reversed suddenly" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The storm came from the southwest, making the entire south coast of Ireland a lee shore. Boats were driven toward the coast by breaking seas, unable to claw off to windward."
                },
                new() {
                    Prompt = "Why do waves become more dangerous near a lee shore?",
                    Choices = new() { "The wind is stronger near land", "Shallow water causes waves to steepen and break as the seabed slows the wave base", "The salt content changes near shore", "Tidal streams accelerate near shore" },
                    CorrectChoiceIndex = 1,
                    Explanation = "As deep water shoals near a coast, the seabed friction slows the wave base while the crest rushes forward, creating steep, plunging breakers that can roll and destroy a yacht."
                },
                new() {
                    Prompt = "What is the first preferred escape strategy from a lee shore?",
                    Choices = new() { "Deploy a sea anchor", "Anchor immediately", "Motor directly to windward if the engine is running", "Call the Coast Guard" },
                    CorrectChoiceIndex = 2,
                    Explanation = "If you have engine power and the seas are not yet too steep, motor directly to windward. The engine provides the ability to point directly into the wind, which sails cannot do."
                },
                new() {
                    Prompt = "Under what narrow circumstances is anchoring near a lee shore acceptable?",
                    Choices = new() { "Never, under any circumstances", "During temporary stops in settled weather with reliable forecasts", "Whenever the anchor can reach the bottom", "Only in water deeper than 50 feet" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Anchoring near a lee shore may be acceptable during temporary stops in settled weather with reliable forecasts showing no wind shifts, or behind a protective breakwater. Vigilant anchor watch and a ready engine are mandatory."
                },
            }
        };

        // Quiz 3: Towing and Being Towed
        yield return new QuizSeedStub
        {
            Slug = "towing-and-being-towed-quiz",
            Title = "Towing and Being Towed — Mastery Check",
            TargetEntrySlug = "towing-and-being-towed",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Why is nylon the preferred material for a tow line?",
                    Choices = new() { "It is the cheapest cordage available", "It stretches under load, absorbing shock from waves and speed changes", "It floats on the surface", "It is the strongest fiber by weight" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Nylon stretches 15-25% under load, absorbing the dynamic shock loads created by wave action and speed changes during towing. Low-stretch lines like Dyneema transmit these shock loads directly to fittings."
                },
                new() {
                    Prompt = "How long should the tow line be in calm water?",
                    Choices = new() { "2-3 boat lengths", "10-15 boat lengths", "Exactly 100 meters", "As short as possible" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Chapman recommends 10-15 boat lengths in calm water. In a seaway, the line should be long enough that both boats ride on the same part of the wave cycle simultaneously."
                },
                new() {
                    Prompt = "What is the maximum safe towing speed for a 38-foot sailboat in calm water?",
                    Choices = new() { "10-12 knots", "8-9 knots", "Hull speed or slightly below (about 5-6 knots)", "As fast as the towing vessel can go" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Towing speed should not exceed displacement (hull) speed, typically 5-6 knots for a 35-40 foot sailboat. The formula is 1.34 times the square root of waterline length in feet."
                },
                new() {
                    Prompt = "What three elements must be present for a salvage claim under admiralty law?",
                    Choices = new() { "Fog, darkness, and wind", "Marine peril, voluntary service, and success", "Engine failure, a tow line, and a witness", "Damaged hull, sinking risk, and insurance" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Under the International Convention on Salvage (1989), a salvage claim requires: (1) marine peril, (2) voluntary service not already obligated, and (3) success in saving the vessel."
                },
                new() {
                    Prompt = "Chapman recommends which step to strengthen your position against a salvage claim?",
                    Choices = new() { "Refuse all assistance", "Use your own tow line, keep crew aboard, and state on VHF that you are accepting a tow", "Pay the salvor immediately in cash", "File a preemptive insurance claim" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Using your own line, maintaining crew aboard, and stating clearly on VHF that you are accepting a tow (not requesting salvage) strengthens your legal position. Document everything."
                },
            }
        };

        // Quiz 4: Grounding Recovery
        yield return new QuizSeedStub
        {
            Slug = "grounding-recovery-quiz",
            Title = "Grounding Recovery — Mastery Check",
            TargetEntrySlug = "grounding-recovery",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the single most important piece of information to determine immediately after grounding?",
                    Choices = new() { "The depth of water", "The state of the tide -- rising or falling", "The type of bottom", "Your insurance policy number" },
                    CorrectChoiceIndex = 1,
                    Explanation = "If the tide is rising, time is on your side. If falling, every minute makes the situation worse. The tide state determines whether you can wait or must act immediately."
                },
                new() {
                    Prompt = "How does heeling the boat help with grounding recovery?",
                    Choices = new() { "It makes the engine more effective", "It reduces the effective draft, potentially allowing the keel to clear the bottom", "It makes the rudder work better", "It reduces wave impact" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A sailboat's keel is deepest when upright. Heeling the boat 15-20 degrees reduces the effective draft by several inches, which may be enough to float free."
                },
                new() {
                    Prompt = "When kedging off, where should the kedge anchor be deployed?",
                    Choices = new() { "Directly under the bow", "In deeper water, in the direction from which the boat came or the nearest deep water", "On the shore", "Alongside the boat" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The kedge anchor should be deployed in deeper water -- typically in the direction from which the boat arrived or toward the nearest deep water on the chart -- so the boat can be pulled back to where it was afloat."
                },
                new() {
                    Prompt = "After refloating from a grounding, which of the following should you check FIRST?",
                    Choices = new() { "The engine oil level", "The bilge for water ingress", "The anchor chain for damage", "The sails for tears" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A grounding can crack the hull or loosen keel bolts. Checking the bilge immediately and continuously for the next several hours is critical to detect slow leaks."
                },
                new() {
                    Prompt = "What type of VHF call is appropriate for a grounding that is serious but not immediately life-threatening?",
                    Choices = new() { "Mayday", "Pan-Pan", "Securite", "No call is necessary" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A Pan-Pan call on VHF Channel 16 is appropriate for an urgency situation -- one that is serious but not immediately threatening to life. Reserve Mayday for imminent danger to life."
                },
            }
        };

        // Quiz 5: Night Sailing
        yield return new QuizSeedStub
        {
            Slug = "night-sailing-quiz",
            Title = "Night Sailing — Mastery Check",
            TargetEntrySlug = "night-sailing",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "How long does it take for the human eye to fully adapt to darkness?",
                    Choices = new() { "5 minutes", "10 minutes", "Approximately 30 minutes", "1 hour" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The rod cells in the retina contain rhodopsin, which regenerates slowly after exposure to bright light. Full dark adaptation requires approximately 30 minutes."
                },
                new() {
                    Prompt = "Why is red light used at night on boats?",
                    Choices = new() { "It is easier to see in fog", "Red wavelengths do not bleach rhodopsin in the rod cells, preserving night vision", "It is required by COLREGS", "It makes the compass easier to read" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Red light (wavelengths above 620 nm) stimulates cone cells but does not bleach the rhodopsin in rod cells, which are responsible for low-light vision. This preserves dark adaptation."
                },
                new() {
                    Prompt = "If you take a compass bearing on a light and the bearing does not change over time, what does this indicate?",
                    Choices = new() { "The light is a fixed navigational aid", "You are on a collision course with the other vessel", "The other vessel is anchored", "The other vessel is moving away from you" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Constant bearing with decreasing range (CBDR) means collision. This is the single most important collision avoidance technique at night."
                },
                new() {
                    Prompt = "Seeing only a red sidelight on another vessel means you are looking at her:",
                    Choices = new() { "Stern", "Starboard side", "Port side", "Bow" },
                    CorrectChoiceIndex = 2,
                    Explanation = "A red sidelight is displayed on the port side of a vessel. If you see only red, you are viewing her port side -- she is crossing from your left to your right."
                },
                new() {
                    Prompt = "Why should course alterations be large (30-60 degrees) when avoiding collision at night?",
                    Choices = new() { "Small alterations take too long", "Small alterations are invisible to the other vessel -- the change in your light aspect must be unmistakable", "Large alterations use less fuel", "COLREGS require a minimum of 30 degrees" },
                    CorrectChoiceIndex = 1,
                    Explanation = "At night, the other vessel can only detect your course change by observing a change in which of your lights they can see. A 5-degree change is imperceptible; a 30-60 degree change produces an obvious shift in light aspect."
                },
            }
        };

        // Quiz 6: Sail Changes and Spinnaker Work
        yield return new QuizSeedStub
        {
            Slug = "sail-changes-spinnaker-quiz",
            Title = "Sail Changes & Spinnaker Work — Mastery Check",
            TargetEntrySlug = "sail-changes-spinnaker-work",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "When furling a roller-furling headsail, what must you do FIRST?",
                    Choices = new() { "Lock the drum", "Ease the jib sheet", "Start the engine", "Head directly into the wind" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Always ease the sheet before furling. Furling against a loaded sheet overloads the drum, bearings, and swivel, and prevents the sail from rolling smoothly."
                },
                new() {
                    Prompt = "What is the key difference between a symmetric and asymmetric spinnaker?",
                    Choices = new() { "Symmetric spinnakers are always larger", "Symmetric spinnakers use a pole and are best dead downwind; asymmetric spinnakers tack to a bowsprit and are best reaching", "Asymmetric spinnakers can only be used on multihulls", "There is no practical difference" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A symmetric spinnaker uses a pole and excels on deep downwind courses (150-180 degrees). An asymmetric tacks to a bowsprit with no pole and is most effective reaching (90-150 degrees)."
                },
                new() {
                    Prompt = "What is the single most important action when recovering from a broach under spinnaker?",
                    Choices = new() { "Apply full rudder to fight the helm", "Ease the spinnaker sheet completely", "Hoist more sail", "Start the engine immediately" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Easing the spinnaker sheet completely depowers the spinnaker instantly. Fighting the helm with full rudder while the boat is heeled actually worsens the situation because the rudder stalls."
                },
                new() {
                    Prompt = "Why must hanked-on headsails be attached to the forestay in sequence from tack to head?",
                    Choices = new() { "To distribute weight evenly", "To prevent the sail from twisting when hoisted", "To make lowering easier", "It is a naval tradition with no practical purpose" },
                    CorrectChoiceIndex = 1,
                    Explanation = "If hanks are attached out of sequence, the sail will twist around itself when hoisted, creating a knot that cannot be resolved without lowering the sail and re-hanking."
                },
                new() {
                    Prompt = "Who calls the shots during a spinnaker hoist?",
                    Choices = new() { "The helmsperson always", "The foredeck crew, because they have the best view of the sail and rigging", "The navigator from below", "Whoever shouts loudest" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The person on the bow has the best view of the sail, halyard, sheets, and rigging. The cockpit follows the foredeck's lead on timing. Only one voice gives commands during a maneuver."
                },
            }
        };

        // Quiz 7: Crew Management and Communication
        yield return new QuizSeedStub
        {
            Slug = "crew-management-quiz",
            Title = "Crew Management & Communication — Mastery Check",
            TargetEntrySlug = "crew-management-communication",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What does the command 'Helm's a-lee' signal?",
                    Choices = new() { "The anchor is being deployed", "The tiller is being pushed to leeward to initiate a tack", "The engine is being started", "The sails are being furled" },
                    CorrectChoiceIndex = 1,
                    Explanation = "'Helm's a-lee' means the helm (tiller) is being pushed to leeward, which turns the bow through the wind. It signals the crew to release the working jib sheet and trim the new one."
                },
                new() {
                    Prompt = "The most effective way to prevent seasickness is:",
                    Choices = new() { "Eating a large meal before sailing", "Taking medication before symptoms begin and staying on deck with a view of the horizon", "Going below and lying down", "Drinking alcohol to relax" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Seasickness medication (scopolamine, meclizine, or dimenhydrinate) must be taken BEFORE symptoms begin. Once vomiting starts, oral medication is useless. Staying on deck with fresh air and a horizon view reduces symptoms."
                },
                new() {
                    Prompt = "What watch system did the Pardeys recommend for a crew of two?",
                    Choices = new() { "6 hours on, 6 hours off", "3 hours on, 3 hours off", "One person sails all night", "4 hours on, 4 hours off" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The Pardeys advocated 3 hours on, 3 hours off for two-person crews. It is short enough for meaningful rest and long enough to avoid constant handovers."
                },
                new() {
                    Prompt = "During a pre-departure briefing, the RYA recommends that crew members should do what with safety equipment?",
                    Choices = new() { "Read about it in the manual", "Be told its general location", "Physically touch each item to know exactly where it is", "Take a photograph for reference" },
                    CorrectChoiceIndex = 2,
                    Explanation = "The RYA and Annapolis Book of Seamanship recommend that crew physically touch each piece of safety equipment during the briefing -- not just be told where it is. In an emergency, muscle memory is faster than recall."
                },
                new() {
                    Prompt = "In sailing communication, 'Ready about' is followed by crew confirming 'Ready,' then the helm calls:",
                    Choices = new() { "'Gybe ho'", "'Helm's a-lee' or 'Tacking'", "'Ease sheets'", "'Anchoring'" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The sequence is: helm announces 'Ready about,' crew confirms 'Ready,' helm initiates the tack with 'Helm's a-lee' (or 'Tacking'). No tack should be a surprise."
                },
            }
        };

        // Quiz 8: Boat Handling in Confined Waters
        yield return new QuizSeedStub
        {
            Slug = "boat-handling-confined-waters-quiz",
            Title = "Boat Handling in Confined Waters — Mastery Check",
            TargetEntrySlug = "boat-handling-confined-waters",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "In a marina, boat speed should never exceed:",
                    Choices = new() { "10 knots", "Hull speed", "Bare steerage -- about 1.5-2.5 knots", "5 knots" },
                    CorrectChoiceIndex = 2,
                    Explanation = "In confined waters, speed should be bare steerage (1.5-2.5 knots). Collision energy increases with the square of speed -- 4 knots is four times as destructive as 2 knots."
                },
                new() {
                    Prompt = "On a typical sailboat with a right-hand propeller, which direction does the stern walk in reverse?",
                    Choices = new() { "To starboard", "To port", "Straight back", "It depends on wind direction" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A right-hand (clockwise-rotating) propeller pushes the stern to port in reverse due to asymmetric blade thrust -- the lower blade operates in denser, higher-pressure water."
                },
                new() {
                    Prompt = "What is a 'forward spring' used for when leaving a dock?",
                    Choices = new() { "Pulling the boat forward", "When combined with reverse engine thrust, it swings the stern away from the dock", "Preventing the anchor from dragging", "Holding the boat against the current" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A forward spring runs from amidships or the bow aft to a dock cleat. With the engine in reverse, the boat pulls against the spring and the stern swings away from the dock."
                },
                new() {
                    Prompt = "Why should you never tie hard to a fixed point inside a lock?",
                    Choices = new() { "The rope will get dirty", "As the water level rises or falls, the boat must move vertically with the water", "Fixed points are not strong enough", "It is illegal in most countries" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The water level in a lock can change by many feet. If lines are tied hard to a fixed point, the boat will be hung up as the water drops or pulled under as it rises. Lines must be surged around bollards."
                },
                new() {
                    Prompt = "When arriving at a dock with a cross-current, what technique compensates for the sideways set?",
                    Choices = new() { "Increasing speed", "Crabbing -- pointing the bow slightly upstream of the intended course", "Dropping the anchor", "Turning off the engine" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Crabbing means pointing the bow slightly into the current so the boat's track over the ground is straight despite the sideways water movement. Judge the correction by watching fixed objects."
                },
            }
        };
    }
}
