using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep expansion of the Fundamentals pillar with 8 codex entries covering
/// wind vector geometry, sail shape control, helm balance, tacking, gybing,
/// heeling and stability, upwind VMG optimization, and downwind technique.
/// Each entry is grounded in real sailing physics and references authoritative
/// sources (Marchaj, Larsson, North Sails, RYA, ASA, Coles).
///
/// Pillar coverage:
///   fundamentals (wind-and-physics) — 4 entries
///   fundamentals (points-of-sail)   — 4 entries
///
/// Total: 8 entries + ~30 glossary terms + 8 quizzes (5 questions each).
/// </summary>
public class DeepFundamentalsExpansionPack : IAtlasContentPack
{
    public string PackId => "80-deep-fundamentals-expansion";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "fundamentals", topic);

        //  WIND-AND-PHYSICS ENTRIES (4)

        // ── 1. True vs Apparent Wind Deep Dive ───────────────────────────
        yield return E("wind-and-physics")
            .Slug("true-vs-apparent-wind-deep-dive")
            .Title("True vs Apparent Wind — The Vector Geometry")
            .Subtitle("Why the wind you feel is never the wind that blows")
            .Summary("Apparent wind is the vector sum of true wind and the boat's own motion through the air. As boat speed increases, apparent wind shifts forward and strengthens on upwind courses but can weaken on deep downwind angles. Understanding this vector triangle is fundamental to every sail trim decision.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("wind", "apparent-wind", "vectors", "true-wind", "sail-trim")
            .Prereqs("apparent-vs-true-wind", "points-of-sail")
            .Related("sail-shape-and-twist", "upwind-vmg-optimization", "sail-force-basics", "sail-trim-upwind", "boat-speed-vs-wind-speed", "vmg-velocity-made-good")
            .Citation("Sail Performance: Techniques to Maximise Sail Power", "C.A. Marchaj", 2003)
            .Citation("Aero-Hydrodynamics of Sailing", "C.A. Marchaj", 1979)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2010)
            .Body(
@"## The vector triangle

<figure-WindVectorDiagram />

Every sailor feels the wind on their face, but the wind they feel — the apparent wind — is not the true wind. Apparent wind is the vector sum of two velocities: the true wind (the air's motion relative to the ground) and the boat wind (an equal-and-opposite vector created by the boat's own motion through the air). If you stand still, the two are identical. The moment you move, they diverge.

Imagine you are sailing on a beam reach in 12 knots of true wind. Your boat is making 6 knots through the water. The boat wind vector is 6 knots, pointing directly aft along your course line. The true wind vector is 12 knots, coming from abeam at 90 degrees to your heading. To find the apparent wind, place the tail of the boat wind vector at the tip of the true wind vector. The resulting diagonal — from the origin to the tip of the combined vector — is the apparent wind. In this example, basic trigonometry gives an apparent wind speed of about 13.4 knots at an angle of roughly 63 degrees off the bow. The apparent wind is both stronger than the true wind and shifted forward.

## Why apparent wind shifts forward with speed

This forward shift is the key insight. On any point of sail from close-hauled to a broad reach, increasing boat speed pulls the apparent wind forward and increases its magnitude. A fast boat on a beam reach may experience apparent wind 25 to 30 degrees forward of the true wind direction. This is why high-performance boats like skiffs and foilers sheet their sails in progressively tighter as they accelerate — they are not pointing higher into the true wind, they are responding to an apparent wind that has rotated forward.

The mathematics are straightforward. If the true wind speed is V_T at angle theta_T to the boat's heading, and the boat speed is V_B, then the apparent wind speed V_A and apparent wind angle theta_A satisfy:

V_A = sqrt(V_T^2 + V_B^2 + 2 * V_T * V_B * cos(theta_T))

theta_A = arctan(V_T * sin(theta_T) / (V_B + V_T * cos(theta_T)))

These equations describe the vector triangle that every performance sailor internalizes. The key takeaway: as V_B increases relative to V_T, theta_A shrinks — apparent wind moves forward.

## The downwind paradox

On deep downwind courses, the relationship inverts. When sailing dead downwind, the boat wind subtracts from the true wind because both vectors are roughly aligned. If the true wind is 15 knots and the boat makes 6 knots dead downwind, the apparent wind is only 9 knots — and it comes from directly astern. This is why downwind sails feel light and lazy on deep runs: you are literally running away from the wind.

This paradox is why modern racing boats rarely sail dead downwind. By sailing at a hot angle — say 150 degrees to the true wind rather than 180 — the boat speeds up significantly and the apparent wind angle moves forward enough to allow more efficient sail shapes. The boat covers more distance through the water but arrives at the downwind mark faster because the higher speed more than compensates for the longer path. This is the foundation of downwind VMG sailing.

## Apparent wind in gusts and lulls

When a gust hits, the true wind speed increases but the boat has not yet accelerated. For a brief moment, the apparent wind swings aft and strengthens — closer to the true wind direction. As the boat accelerates into the gust, the apparent wind rotates forward again. This oscillation explains why good sailors ease sheets momentarily as a gust arrives (the apparent wind has shifted aft, so the sail needs to open to match) and then trim back in as the boat finds its new speed.

In a lull, the reverse happens. True wind drops, but the boat maintains speed from momentum. The apparent wind swings sharply forward and weakens. On a close-hauled course, a sudden lull can make the sails luff even though the helmsman hasn't changed course — the apparent wind has simply rotated forward past the sail's angle of attack.

## Why this matters for sail trim

Every sail trim adjustment responds to apparent wind, not true wind. The sheet leads, traveler position, halyard tension, and backstay tension are all set to shape the sails for the apparent wind angle and speed. A crew that thinks in terms of true wind will always be reacting late. A crew that thinks in terms of apparent wind can anticipate: they know that a speed increase demands flatter sails and tighter trim, and that a deceleration (from a wave, a lull, or a tack) demands fuller sails and eased sheets.

The vector triangle also explains why instrument calibration matters on racing boats. A masthead anemometer measures apparent wind. To calculate true wind (which tactical decisions depend on), the instrument system must know boat speed and heading precisely. A 5% error in boat speed propagates into a 3- to 5-degree error in computed true wind direction — enough to make the wrong call on which tack to favor.

## The foiling extreme

On modern foiling boats — the America's Cup AC75, the SailGP F50, or even a foiling Moth — the boat speed can exceed the true wind speed. When V_B > V_T, the apparent wind angle drops below 45 degrees regardless of the true wind angle, and the apparent wind speed can be double or triple the true wind. These boats are effectively creating their own wind. An AC75 sailing downwind in 12 knots of breeze at 40+ knots of boat speed experiences apparent wind of nearly 35 knots from roughly 20 degrees off the bow — a close-hauled apparent angle on what is actually a downwind leg. This is the most dramatic demonstration of the vector triangle in all of sailing, and it is why foiling boats carry hard-wing or rigid mainsails designed for upwind apparent angles even when sailing every leg of the course.")
            .Build();

        // ── 2. Sail Shape and Twist ──────────────────────────────────────
        yield return E("wind-and-physics")
            .Slug("sail-shape-and-twist")
            .Title("Sail Shape and Twist")
            .Subtitle("Draft, camber, leech tension, and the controls that shape them")
            .Summary("A sail generates power through aerodynamic lift, and its shape — draft position, camber depth, entry angle, and twist — determines how much lift it produces and at what cost in drag. Sailors control shape with the halyard, cunningham, outhaul, vang, and backstay.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Tags("sail-trim", "draft", "camber", "twist", "leech", "halyard", "cunningham", "outhaul", "vang")
            .Prereqs("sail-force-basics", "apparent-vs-true-wind", "points-of-sail")
            .Related("true-vs-apparent-wind-deep-dive", "balance-and-weather-helm", "telltales-and-sail-trim", "sail-trim-upwind", "reefing-techniques", "sail-care-and-repair")
            .Citation("North Sails Tuning Guide", "North Sails", 2022, "https://www.northsails.com/sailing/en/resources")
            .Citation("Sail Performance: Techniques to Maximise Sail Power", "C.A. Marchaj", 2003)
            .Citation("The Art and Science of Sails", "Tom Whidden and Michael Levitt", 1990)
            .Body(
@"## The sail as an airfoil

<figure-SailForceDiagram />

A sail works on the same aerodynamic principle as an aircraft wing. When air flows over a curved surface, it accelerates on the convex (leeward) side and decelerates on the concave (windward) side. By Bernoulli's principle, faster airflow creates lower pressure. The pressure differential between leeward and windward surfaces produces a net aerodynamic force. The component of this force perpendicular to the apparent wind is lift; the component parallel is drag. Efficient sailing maximizes the lift-to-drag ratio.

Unlike a rigid wing, a sail's shape is not fixed. It changes with wind speed, sheet tension, halyard tension, and a dozen other controls. This flexibility is both the challenge and the art of sail trim: the same piece of cloth must work in 5 knots and 25 knots, upwind and downwind, flat water and steep chop.

## Draft position

The draft, or point of maximum camber, is where the sail is deepest. Its fore-and-aft position profoundly affects performance. Draft forward (near the luff, around 35-40% aft from the leading edge) creates a wide, forgiving entry angle — air attaches to the sail easily, and the boat accelerates quickly out of tacks or through chop. Draft aft (near 50% or beyond) creates more power but a narrower groove — the sail is less forgiving of steering errors, and airflow separates more easily.

In light air, sailmakers and trimmers want draft forward to maximize the range of angles at which the sail generates lift. In heavy air, they want draft slightly aft (or at least fixed at 40-45%) and the overall depth reduced to prevent overpowering.

## Camber depth

Camber depth is the ratio of maximum draft to chord length, typically expressed as a percentage. A full sail might have 15-18% camber; a flat sail, 8-10%. More camber means more power (lift) but also more drag. In light to moderate winds, a fuller sail accelerates the boat and points reasonably well. As wind increases, excess camber heels the boat without adding forward drive — at some point, flattening the sail to reduce camber and drag becomes critical.

## Entry angle

The entry angle is the angle at which the leading edge (luff) of the sail meets the airflow. A fine (narrow) entry allows close pointing but is intolerant of waves and steering variations — if the helmsman bears away even slightly, the airflow detaches and the sail stalls. A wider entry is more forgiving and better for rough conditions, but the boat cannot point as high.

## Twist

Twist is the progressive change in the angle of attack from the foot of the sail to the head. Because wind speed increases with height above the water (the wind gradient), the apparent wind angle is different at the masthead than at the boom. The bottom of the sail sees a wider apparent wind angle (more aft) because the wind speed is lower relative to boat speed, while the top of the sail sees a narrower angle (more forward) because the wind speed is higher. Twist allows the sail to match the apparent wind at every height.

A properly twisted mainsail has the upper battens falling off to leeward by 5 to 15 degrees relative to the boom. Too little twist (a closed leech) stalls the top of the sail and creates excessive weather helm. Too much twist (an open leech) spills power from the top and reduces pointing ability. The boom vang and mainsheet work together to control twist.

## The controls

<figure-SailTrimReference />

### Halyard tension
Tightening the halyard stretches the luff of the sail, pulling draft forward. Easing the halyard allows the draft to migrate aft. In increasing wind, tightening the halyard flattens the entry and moves draft forward — both of which depower the rig.

### Cunningham
The cunningham is a control line attached to a cringle just above the tack. It works like a secondary halyard, adding luff tension without affecting the head of the sail. On a Laser, the cunningham is the primary draft-position control. On keelboats, it augments the halyard. Pulling the cunningham in heavy air flattens the lower part of the sail and opens the leech slightly, depowering the rig.

### Outhaul
The outhaul tensions the foot of the mainsail along the boom. A tight outhaul flattens the lower third of the sail, reducing camber where it contributes most to heeling force (because the lower part of the sail has the longest lever arm to the center of lateral resistance). In light air, easing the outhaul creates a deeper, more powerful foot; in heavy air, pulling the outhaul flat reduces heel and improves balance.

### Boom vang (kicker)
The vang controls leech tension and twist when the mainsheet is eased (off the wind). Without the vang, easing the mainsheet allows the boom to rise and the leech to open, spilling wind from the top of the sail. Tensioning the vang holds the boom down and maintains leech tension, preserving twist control. On upwind legs, the mainsheet itself controls twist; the vang becomes critical on reaches and runs.

### Backstay
On fractional rigs, backstay tension bends the mast, which flattens the mainsail by pulling the middle of the luff away from the leech. It also tensions the forestay, which flattens the jib by reducing forestay sag. In heavy air, pulling on backstay is the most powerful depowering control available — it simultaneously flattens both sails and opens the upper leech of the main.

## Reading the shape

Horizontal stripes on racing mainsails (and draft stripes on jibs) allow the crew to visually assess draft position and camber depth while sailing. Telltales on the leech of the mainsail indicate twist: if the top telltale stalls (curls to leeward), the leech is too closed; if it streams freely all the time, the leech may be too open. The goal is a top telltale that streams about 80% of the time and just flicks behind the leech periodically.

Understanding these controls and their interactions is what separates a sailor who 'puts the sails up' from one who trims to extract maximum performance in every condition.")
            .Build();

        // ── 3. Balance and Weather Helm ──────────────────────────────────
        yield return E("wind-and-physics")
            .Slug("balance-and-weather-helm")
            .Title("Balance and Weather Helm")
            .Subtitle("Center of Effort, Center of Lateral Resistance, and the quest for 3 degrees of helm")
            .Summary("A sailboat's helm balance depends on the relationship between the Center of Effort (CE) of the sails and the Center of Lateral Resistance (CLR) of the underwater body. When CE is aft of CLR, the boat develops weather helm — a tendency to round up into the wind. Moderate weather helm (3-5 degrees) is desirable; excessive helm is slow and tiring.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("weather-helm", "lee-helm", "center-of-effort", "center-of-lateral-resistance", "balance", "mast-rake")
            .Prereqs("sail-force-basics", "center-of-effort-and-lateral-resistance")
            .Related("sail-shape-and-twist", "heeling-force-and-leeway", "righting-moment-and-stability", "center-of-effort-and-lateral-resistance", "rudder-types-spade-skeg-keel-hung")
            .Citation("Sail Performance: Techniques to Maximise Sail Power", "C.A. Marchaj", 2003)
            .Citation("Principles of Yacht Design", "Lars Larsson and Rolf Eliasson", 2014)
            .Citation("Skene's Elements of Yacht Design", "Francis Kinney", 1981)
            .Body(
@"## Two invisible points

<figure-SailForceDiagram />

Every sailboat's handling depends on the relationship between two points that no one can see: the Center of Effort (CE) of the sail plan and the Center of Lateral Resistance (CLR) of the hull's underwater profile. The CE is the geometric centroid of the total sail area — the single point where all aerodynamic forces can be considered to act. The CLR is the geometric centroid of the underwater lateral plane — keel, rudder, and hull profile — where all hydrodynamic side forces can be considered to act.

When these two points are vertically aligned, the boat is perfectly balanced and sails with no helm pressure at all. But this theoretical ideal is neither achievable nor desirable. In practice, the CE almost always sits slightly aft of the CLR, creating a turning moment that pushes the bow toward the wind. This is weather helm.

## Why weather helm is desirable — up to a point

A boat with moderate weather helm has a natural tendency to round up if the tiller is released. This is a safety feature: in a gust, if the helmsman loses control, the boat heads into the wind, the sails luff, and heeling force diminishes. A boat with lee helm — where the CE is forward of CLR — does the opposite: it bears away in gusts, the sails fill further, heeling increases, and the situation gets worse. Lee helm is universally considered dangerous.

The ideal amount of weather helm is generally agreed to be 3 to 5 degrees of rudder angle. At this setting, the rudder generates a small amount of lift to windward, which supplements the keel's side force and actually reduces leeway. The helmsman feels a gentle, consistent pull on the tiller, which provides tactile feedback about wind strength and sail trim. Above 5 degrees, the rudder becomes a brake: it is angled far enough into the flow that its drag increases sharply, slowing the boat. Competitive sailors can feel the difference between 3 and 8 degrees of helm — and the speed difference is measurable.

## What determines the CE-CLR relationship

### Sail plan position and size
The fore-and-aft distribution of sail area directly affects CE location. A large mainsail relative to the headsail pushes CE aft and increases weather helm. A large genoa relative to the main pushes CE forward. This is why reefing the mainsail first (rather than changing to a smaller headsail) is the standard heavy-air technique for reducing weather helm.

### Mast rake
Raking the mast aft moves the CE aft, increasing weather helm. Raking it forward moves CE forward, reducing weather helm. On many boats, mast rake is the primary tuning tool for helm balance. A Laser sailor adjusting the rudder stock angle is effectively modifying the rake-balance relationship. On a keelboat, shroud tension and forestay length control rake.

### Heeling angle
As a boat heels, the geometry of the sail plan and hull change. The sails, now inclined to leeward, project their CE further outboard and aft. The immersed hull shape becomes asymmetric — the leeward bow buries deeper, presenting more lateral area forward, which shifts the CLR forward. Both effects increase weather helm. This is the primary reason boats develop excessive weather helm in heavy air: they are heeling too much. The cure is to flatten the boat — through traveler, mainsheet, backstay, or reefing — not to fight the helm with the rudder.

### Hull shape
Wide, flat-sterned modern boats tend to develop more weather helm when heeled because the asymmetry of their immersed hull shape changes dramatically with heel angle. Narrow, canoe-body hulls are more neutral. This is one reason traditional double-enders and long-keeled boats are often praised for their easy helm: their hull forms change less with heel.

## Tuning for balance on the water

A systematic approach to balance tuning goes from coarse to fine:

1. **Mast rake**: Set shroud length and forestay to establish baseline rake. Start with the builder's recommended settings and adjust from there. More aft rake increases weather helm; more upright reduces it.

2. **Sail selection**: Match headsail size to wind strength. If the boat has excessive weather helm, switch to a smaller headsail or reef the main. If it has lee helm (rare except in very light air), carry a larger headsail or ease the backstay to increase mainsail power.

3. **Traveler**: On upwind legs, dropping the traveler to leeward reduces the effective aft moment of the mainsail without completely depowering it. This is the fastest adjustment for reducing weather helm in a gust.

4. **Mainsheet and twist**: Easing the mainsheet opens the leech, allowing the top of the mainsail to twist off. Because the top of the sail has the longest moment arm (it is highest above the CLR), depowering the top section has an outsized effect on balance.

5. **Backstay**: On fractional rigs, backstay tension bends the mast and flattens the main, reducing its drive and thus weather helm. It simultaneously tightens the forestay and flattens the jib, but the net effect is almost always a reduction in helm.

6. **Weight placement**: Moving crew weight forward reduces the boat's tendency to squat at the stern, which changes the immersed hull shape and can reduce weather helm. This effect is most significant on dinghies and light sport boats, less so on heavy cruisers.

## The measurement

On well-instrumented racing boats, helm angle is measured directly by a sensor on the rudder stock. On cruising boats, the helmsman's hands are the sensor. One way to quantify it: on a close-hauled course in moderate conditions, let go of the tiller briefly. If the boat rounds up gently and predictably, weather helm is in the right range. If it rounds up violently, weather helm is excessive. If it bears away or holds course with no tendency to turn, the boat has neutral or lee helm — and the rig needs adjustment.

The great designers — Olin Stephens, German Frers, Bruce Farr — all considered helm balance to be the single most important indicator of a well-designed sailboat. A boat with perfect balance inspires confidence: it tracks straight, responds crisply to small tiller movements, and feels alive in the helmsman's hand. A boat out of balance is tiring to sail, slow through the water, and difficult to steer accurately in close-quarters racing.")
            .Build();

        // ── 4. Heeling and Righting Moment ───────────────────────────────
        yield return E("wind-and-physics")
            .Slug("heeling-and-righting-moment")
            .Title("Heeling and the Righting Moment")
            .Subtitle("Stability curves, vanishing angles, and why ballast keeps you upright")
            .Summary("Heeling is the lateral tilt caused by wind force acting on the sails above the water while lateral resistance acts below. The righting moment — generated by ballast weight and hull form — resists capsize. The GZ curve plots righting arm against heel angle, and the Angle of Vanishing Stability (AVS) marks where the boat can no longer recover.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Tags("heeling", "stability", "GZ-curve", "righting-moment", "AVS", "ballast", "capsize")
            .Prereqs("sail-force-basics", "righting-moment-and-stability")
            .Related("balance-and-weather-helm", "hull-speed-formula", "heeling-force-and-leeway", "righting-moment-and-stability", "monohull-vs-catamaran", "full-keel-vs-fin-keel")
            .Citation("Sail Performance: Techniques to Maximise Sail Power", "C.A. Marchaj", 2003)
            .Citation("Principles of Yacht Design", "Lars Larsson and Rolf Eliasson", 2014)
            .Citation("Seaworthiness: The Forgotten Factor", "C.A. Marchaj", 1986)
            .Body(
@"## Why boats heel

<figure-HullSpeedGraph />

When wind pushes on the sails, it generates a lateral force high above the waterline. The underwater foils — keel, centerboard, rudder — generate an equal and opposite lateral force below the waterline. These two forces, separated by a vertical distance, create a couple: a heeling moment that tips the boat to leeward. The boat heels until the heeling moment is balanced by the righting moment — the boat's inherent resistance to being tipped over.

On a dinghy, the righting moment comes primarily from crew weight placed on the windward rail or trapeze. On a ballasted keelboat, it comes from the heavy keel hanging below the hull. In both cases, the physics are the same: as the boat heels, the center of gravity (G) and the center of buoyancy (B) shift relative to each other, creating a lever arm that resists further heeling.

## The GZ curve explained

Naval architects quantify stability with the GZ curve — a plot of the righting arm (GZ) against heel angle. GZ is the horizontal distance between the vertical lines passing through G (center of gravity) and B (center of buoyancy) at any given heel angle. The righting moment is the boat's displacement multiplied by GZ:

Righting Moment = Displacement x GZ

At zero degrees of heel, GZ is zero — the boat is upright, G and B are vertically aligned, and there is no righting force. As the boat heels, GZ increases: B moves to leeward (because the immersed hull shape changes), and G moves to windward (on a keelboat, because the ballast keel swings outboard). The GZ curve rises, reaches a maximum (typically between 50 and 70 degrees on a cruising sailboat), and then falls.

## The angle of vanishing stability

The Angle of Vanishing Stability (AVS) is the heel angle at which the GZ curve returns to zero. Beyond this angle, the righting moment becomes negative — the boat actively wants to invert. For offshore sailing, an AVS of at least 120 degrees is the minimum widely accepted standard. The ISO 12217 stability standard for Category A (ocean) yachts requires approximately this figure. The best bluewater designs — heavily ballasted, deep-keeled cruisers like the Hallberg-Rassy 40 or the Valiant 42 — have AVS values of 130 to 140 degrees.

A boat knocked down to 90 degrees is lying on its beam ends. If the AVS is 130 degrees, it still has 40 degrees of positive stability — it will come back upright if the knockdown force is removed (if the wave passes, if the sails are released). If the AVS is only 100 degrees, the margin at 90 degrees is thin — only 10 degrees separate the boat from a capsize that it cannot self-recover from.

## Form stability vs ballast stability

Two mechanisms contribute to the righting moment, and their relative importance shapes a boat's character:

### Form stability
Wide, flat-bottomed hulls resist initial heeling strongly because as they heel, the leeward side immerses rapidly and the windward side rises, shifting the center of buoyancy far to leeward. This provides a large GZ at low heel angles (0-30 degrees). But form stability diminishes rapidly beyond 60-70 degrees — when the wide hull is on its side, its shape provides little restoring force. Beamy modern designs like the Beneteau Oceanis series have high initial stability (they feel stiff at the dock) but moderate AVS values.

### Ballast stability
A heavy keel hung deep below the waterline provides relatively modest initial stability (the GZ curve rises slowly at first) but sustains positive GZ to very high angles. The deeper and heavier the keel, the higher the AVS. This is why dedicated bluewater boats like the Westsail 32 or the Vancouver 34 feel tender at first — they heel readily to 15-20 degrees — but have outstanding ultimate stability. The weight of the keel, now far outboard at high angles, generates a powerful restoring force.

Most modern cruiser-racers blend both: moderate beam for form stability in normal sailing, plus a reasonably deep fin keel with a heavy bulb for ultimate stability. The design compromise is explicit in the GZ curve.

## The capsize screening ratio

In 1985, after the deadly 1979 Fastnet Race prompted a reexamination of yacht safety, the United States Sailing Association introduced the Capsize Screening Formula (CSF):

CSF = Beam / (Displacement / 64.2)^(1/3)

where Beam is in feet and Displacement is in pounds (using 64.2 lb/ft^3 for seawater density). A CSF below 2.0 indicates the boat is unlikely to remain inverted after a capsize in breaking waves. Values above 2.0 suggest the boat is too wide relative to its displacement and may be prone to sustained inversion. This formula is a rough screening tool, not a precise stability calculation, but it serves as a useful first filter when evaluating boats for offshore passages.

## Practical implications for sailors

### Reducing heel
Excessive heel is slow. A boat heeled beyond 20-25 degrees has its rudder at an angle to the flow, its keel at reduced efficiency, and its waterline shape distorted. Speed suffers, leeway increases, and the helmsman must fight weather helm. Reducing heel — through reefing, traveler adjustment, easing sheets, or moving crew weight — nearly always makes the boat faster and easier to handle.

### Knockdown recovery
In a knockdown (heel beyond 60-70 degrees), the rig may touch the water and the cockpit may flood. If the boat has adequate positive stability at these angles, it will right itself when the wave or gust passes — provided the sails can spill wind. This is why storm tactics emphasize freeing sheets, streaming drogues, or lying ahull: the goal is to remove the heeling force so the righting moment can do its work.

### Choosing a boat for offshore work
When evaluating a cruising boat for ocean passages, the GZ curve tells more than any marketing brochure. Look for: AVS above 120 degrees, maximum GZ occurring above 55 degrees, positive stability beyond 90 degrees, and a low capsize screening ratio. These numbers are available in the boat's stability booklet (required by ISO standards for CE-marked yachts) or can be calculated by a naval architect from the hull lines.

The righting moment is not something most sailors think about on a sunny afternoon sail. But it is the single most important factor in whether a boat and her crew survive the worst night of an ocean passage.")
            .Build();

        //  POINTS-OF-SAIL ENTRIES (4)

        // ── 5. Tacking Mechanics ─────────────────────────────────────────
        yield return E("points-of-sail")
            .Slug("tacking-mechanics")
            .Title("Tacking Mechanics")
            .Subtitle("Step-by-step through the wind, from standard tacks to racing roll tacks")
            .Summary("Tacking is the maneuver of turning the bow through the wind to change the side from which the wind fills the sails. Executed well, a tack costs minimal speed. Executed poorly, the boat stalls in the no-go zone. Technique varies significantly between cruising tacks, racing tacks, and the roll tack used in dinghies.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("tacking", "maneuver", "close-hauled", "no-go-zone", "roll-tack", "sheet-handling")
            .Prereqs("points-of-sail", "apparent-vs-true-wind")
            .Related("gybing-mechanics", "upwind-vmg-optimization", "telltales-and-sail-trim", "crew-management-communication", "points-of-sail")
            .Citation("RYA Go Sailing", "Royal Yachting Association", 2019)
            .Citation("ASA Sailing Made Easy", "American Sailing Association", 2010)
            .Citation("Sail Trim and Rig Tuning", "Bill Gladstone", 2006)
            .Body(
@"## What happens in a tack

<figure-PointsOfSailDiagram />

A tack takes the boat from one close-hauled course to the other, passing the bow through the eye of the wind. During this maneuver, the sails cross from one side to the other, and the boat decelerates as it passes through the no-go zone — the sector roughly 35-45 degrees either side of the true wind where sails cannot generate drive. The goal of every tack is to spend as little time as possible in the no-go zone and exit on the new course with maximum speed.

## The standard keelboat tack

On a cruising keelboat, a standard tack proceeds in five phases:

**1. Preparation.** The helmsman calls 'Ready about' and the crew prepares: the working jib sheet is held in one hand (ready to release), the lazy sheet on the other side is taken up with minimal slack, and the crew checks the new course is clear.

**2. Initiation.** The helmsman calls 'Helm's a-lee' (or simply 'Tacking') and pushes the tiller to leeward (or turns the wheel to windward). The bow begins to swing toward the wind. The mainsail begins to luff as the boat enters the no-go zone.

**3. Jib release.** As the bow passes through head-to-wind, the jib backs — wind pushes it against the old leeward shroud. The crew releases the working sheet. On a well-timed tack, the release happens just as the jib begins to back, not before (premature release loses drive) and not too late (a backed jib pushes the bow away from the wind, stalling the tack).

**4. Jib trim on the new side.** The crew pulls in the new sheet, trimming the jib onto the new leeward side. On boats with overlapping genoas, this requires careful handling to avoid the sail catching on spreaders or shrouds. Winch work should begin before the sail fills completely — it is much easier to sheet in a luffing sail than one loaded with wind.

**5. Course settling.** The helmsman steadies on the new close-hauled course. In the first few seconds after a tack, the boat is below target speed, so the helmsman bears away slightly (footing) to accelerate before hardening up to the final close-hauled angle. Premature pointing after a tack — trying to sail too close to the wind before the boat has regained speed — is the most common tacking error. It is called 'pinching out of the tack.'

## The racing tack

In competitive sailing, every tack costs 0.5 to 1.5 boat lengths of distance compared to a boat that didn't tack. Minimizing this loss is critical. Racing tacks differ from cruising tacks in several ways:

- **Speed into the tack**: Racers build speed before tacking, bearing away 3-5 degrees to accelerate. More speed entering the tack means more momentum to carry through the no-go zone.
- **Rudder movement**: The helm turn is smooth and progressive, not abrupt. A jerky tiller movement creates turbulence over the rudder blade, adding drag at the worst possible moment.
- **Body movement**: On keelboats, crew crosses to the new windward rail during the tack, using their weight shift to minimize heel oscillation. The goal is to be fully hiked on the new side as the sails fill.
- **Jib trim speed**: The jib is sheeted in rapidly, often with predetermined marks on the sheet so the crew knows exactly where to cleat without trial and error.
- **Mainsail traveler**: The traveler may be eased during the tack and re-centered progressively as the boat accelerates.

## The roll tack in dinghies

The roll tack is a technique used in small boats (Lasers, 420s, Optimists, and similar) to accelerate through and out of a tack by using the boat's kinetic energy stored in a heel. It is legal in most one-design classes provided the rolling motion does not propel the boat forward — a distinction governed by Rule 42 (Propulsion) in the Racing Rules of Sailing.

The sequence:

1. **Initiate from flat or slight windward heel.** Unlike a keelboat, the dinghy sailor begins the tack with the boat relatively flat.
2. **Push the tiller and heel to windward.** As the turn begins, the sailor leans inboard (to windward) and pushes the boat into a windward roll. The hull rotates, presenting the bottom to the wind.
3. **Cross the boat as it passes head-to-wind.** The sailor crosses to the new windward side while the boat is rolling through head-to-wind.
4. **Flatten aggressively on the new tack.** As the sails fill on the new side, the sailor hikes hard to flatten the boat. This flattening motion — converting the windward heel into a flat attitude — drives water off the transom and scoots the boat forward. The result is that a well-executed roll tack actually exits with more speed than a standard tack.

Top dinghy sailors in classes like the Laser/ILCA can roll-tack with almost no speed loss in moderate conditions. In light air, a good roll tack can produce a measurable acceleration.

## Common tacking errors

### Tacking too slowly
Spending excessive time head-to-wind allows the boat to decelerate below steerage speed. The sails flog, the rudder loses authority, and the boat may stall or fall back onto the original tack. The cure is more decisive helm movement through the wind.

### Tacking without enough speed
Starting a tack from a slow, pinching angle leaves insufficient momentum to carry through the no-go zone. Always build speed before tacking — bear away slightly for a few seconds to accelerate.

### Over-sheeting the jib
Pulling the jib in too hard on the new tack when the boat is still slow creates excessive drag. The jib should be trimmed progressively — roughly sheeted initially and then fine-tuned as boat speed builds.

### Not bearing away after the tack
The instinct to point as high as possible on the new tack is counterproductive. The boat needs to foot (sail slightly below close-hauled) for 3-5 boat lengths to rebuild speed before hardening up. Instruments or a GPS showing target speed help quantify when to start pointing.

## When to tack

Beyond the mechanics, deciding when to tack is a tactical skill. Racing sailors tack on wind shifts, at laylines, to cover competitors, and to position for favorable current. Cruising sailors tack when the boat can no longer make progress toward the destination on the current board, or when conditions change (a shift, a change in current, an obstruction). In both cases, the tack itself should be executed crisply — a sloppy tack wastes the advantage of even the best tactical decision.")
            .Build();

        // ── 6. Gybing Mechanics ──────────────────────────────────────────
        yield return E("points-of-sail")
            .Slug("gybing-mechanics")
            .Title("Gybing Mechanics")
            .Subtitle("Controlled gybes, accidental gybes, and surviving a boom crossing at speed")
            .Summary("Gybing is the maneuver of turning the stern through the wind so that the boom and mainsail swing from one side to the other. Unlike tacking, the sails remain loaded throughout — and the boom crosses with speed and force. Controlled gybing is an essential skill; accidental gybing is one of sailing's most dangerous events.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Tags("gybing", "jibing", "maneuver", "preventer", "boom", "downwind", "accidental-gybe")
            .Prereqs("points-of-sail", "apparent-vs-true-wind")
            .Related("tacking-mechanics", "downwind-sailing-techniques", "balance-and-weather-helm", "heavy-weather-tactics-overview")
            .Citation("Heavy Weather Sailing", "K. Adlard Coles", 2008)
            .Citation("RYA Go Sailing", "Royal Yachting Association", 2019)
            .Citation("ASA Bareboat Cruising", "American Sailing Association", 2016)
            .Body(
@"## Why gybing is different from tacking

<figure-PointsOfSailDiagram />

In a tack, the bow passes through the wind. The sails luff, lose power, and refill gently on the other side. The boat decelerates through the maneuver. In a gybe, the stern passes through the wind. The sails never luff — they remain full of wind throughout the turn. When the wind catches the back of the mainsail and flips the boom to the other side, the boom swings across the cockpit with considerable force and speed, limited only by the mainsheet length and any preventer rigging.

This difference makes gybing inherently more dynamic and potentially more dangerous than tacking. On a small dinghy in light air, a gybe is routine. On a 40-foot keelboat in 25 knots of breeze, an uncontrolled gybe can injure crew, break gear, or broach the boat. Understanding the mechanics and practicing controlled gybes is essential for safe sailing.

## The controlled gybe — keelboat technique

**1. Preparation.** The helmsman announces the gybe. The crew centers the mainsheet traveler and begins pulling the mainsheet in, bringing the boom toward the centerline. On boats with a boom preventer rigged, the preventer must be released before gybing — this is critical and often forgotten.

**2. Sheet the main to center.** Before the turn begins, the mainsail should be sheeted as close to the centerline as possible. This minimizes the distance the boom must travel during the gybe. On a boat with a long boom and powerful rig, the difference between gybing with the boom centered versus gybing with the boom out at 80 degrees is the difference between a controlled maneuver and a potential disaster.

**3. Initiate the turn.** The helmsman bears away, turning the stern through the wind. The turn should be smooth and steady — not so fast that the boat rounds up on the new side (a broach), and not so slow that the crew loses track of the wind angle.

**4. The boom crosses.** As the stern passes through dead downwind, the wind catches the leeward side of the mainsail and throws the boom to the new side. If the mainsheet was pulled to center, the boom crosses quickly but with limited energy — the arc is short and controlled. The crew ducks the boom and adjusts their weight to the new windward side.

**5. Ease the main and settle.** After the boom crosses, the helmsman steadies on the new course and the crew eases the mainsheet to the appropriate trim for the new point of sail. The jib (or spinnaker) is adjusted for the new side.

## Accidental gybes

An accidental gybe occurs when the helmsman allows the boat to sail by-the-lee (with the wind crossing the stern from the same side the boom is on) far enough that the wind catches the back of the mainsail and throws the boom across without warning. This is most likely to happen in the following conditions:

- **Rolling seas**: Following waves can push the stern through the wind momentarily.
- **Inattentive helming**: On long downwind legs, it is easy to let concentration lapse.
- **Oscillating wind**: Shifting breezes can change the wind angle rapidly.
- **Current**: Tidal current can change the boat's heading relative to the wind without the helmsman noticing a change in rudder pressure.

The danger of an accidental gybe is that no one is prepared. The boom crashes across at full speed, the mainsheet is fully out (maximum boom arc), and crew in the cockpit may be struck. On larger boats, the loads involved can break the gooseneck, tear the mainsail, snap the boom vang, or even dismast the boat.

## The preventer

A preventer (also called a boom brake or foreguy) is a line or system that holds the boom forward and prevents it from swinging to the other side inadvertently. On a cruising boat sailing downwind, rigging a preventer is a fundamental safety practice.

The simplest preventer is a line from the end of the boom, led forward to a block at the bow, and back to the cockpit. This arrangement holds the boom out and forward, preventing an accidental gybe. Critically, the preventer must be releasable from the cockpit — if the boat rounds up suddenly and the preventer cannot be released, the boom is trapped to leeward and the boat may be pinned in a dangerous position.

More sophisticated systems include boom brakes (friction devices that slow the boom's swing rather than stopping it completely) and hydraulic vangs with gybe-check functions. On racing boats, preventers are rarely used because they slow maneuvers; on cruising boats, they should be considered mandatory on any extended downwind leg.

## Heavy weather gybing

Gybing in strong winds requires additional precautions:

- **Reduce sail first.** A reefed mainsail has less area and generates less force when the boom crosses. Many cruising sailors reef before a heavy-weather gybe even if they plan to shake the reef out afterward.
- **Wait for a lull.** If conditions allow, time the gybe for a lull in the wind. The loads during the boom crossing are proportional to the square of the wind speed.
- **Use a strong crew member on the mainsheet.** The mainsheet must be pulled to center before the gybe and eased in a controlled manner after. In heavy air, this requires significant strength and winch work.
- **Consider two-person helming.** In severe conditions, some boats use one person on the tiller and another calling the wind angle to ensure the helmsman does not turn too quickly or too slowly.

## Boom trajectory and loads

The force on the mainsheet during an uncontrolled gybe is enormous. A 45-foot boat in 25 knots of wind can generate peak loads exceeding 2,000 pounds on the mainsheet and boom vang during a crash gybe. The boom itself, weighing 30-50 pounds on a midsize cruiser, crosses the cockpit at speeds that can exceed 30 mph. The risk of serious head injury is real and well-documented in sailing accident reports.

This is why the fundamental rule of gybing — on any boat, in any conditions — is: sheet the main to center before you turn the stern through the wind. This single action converts a potentially violent event into a controlled maneuver.

## The dinghy gybe

In small boats, gybing is less dangerous but still requires skill. The mainsail area is small, the boom is light, and the cockpit is low. The primary risk is capsize from the weight shift. Dinghy sailors often use a technique called the 'S-gybe': bear away to dead downwind, reach across to grab the mainsheet parts above the boom, flick the boom across, and immediately hike on the new windward side to prevent a leeward capsize. In dinghies with asymmetric spinnakers, the gybe also involves releasing and re-setting the spinnaker sheet — a busy few seconds that rewards practice and coordination.")
            .Build();

        // ── 7. Upwind VMG Optimization ───────────────────────────────────
        yield return E("points-of-sail")
            .Slug("upwind-vmg-optimization")
            .Title("Upwind VMG Optimization")
            .Subtitle("Finding the angle that gets you to windward fastest")
            .Summary("Velocity Made Good (VMG) is the component of boat speed directly toward the wind. It equals boat speed multiplied by the cosine of the angle to the wind. Because pointing higher reduces speed and bearing away reduces the cosine term, there is an optimal VMG angle for every boat in every condition — and it is almost never the closest angle you can sail.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(9)
            .Tags("VMG", "upwind", "polar-diagram", "pinching", "footing", "close-hauled", "performance")
            .Prereqs("points-of-sail", "apparent-vs-true-wind", "true-vs-apparent-wind-deep-dive")
            .Related("true-vs-apparent-wind-deep-dive", "downwind-sailing-techniques", "tacking-mechanics", "upwind-tactics", "boat-speed-and-polars", "start-line-strategy")
            .Citation("Sail Performance: Techniques to Maximise Sail Power", "C.A. Marchaj", 2003)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2010)
            .Citation("North U Performance Race Trim", "Bill Gladstone and North Sails", 2013)
            .Body(
@"## The VMG equation

Velocity Made Good toward the wind is defined as:

VMG = V_boat x cos(angle_to_wind)

where V_boat is the boat's speed through the water and angle_to_wind is the angle between the boat's heading and the true wind direction. This simple formula reveals a fundamental tension: pointing higher into the wind (reducing the angle) increases the cosine term but decreases boat speed. Bearing away (increasing the angle) increases boat speed but decreases the cosine term. Somewhere between these extremes lies the angle that maximizes VMG — the angle that gets you to the windward mark fastest.

## Why 45 degrees is not always optimal

Sailing folklore holds that a close-hauled boat sails at 45 degrees to the true wind, tacks through 90 degrees, and makes ground to windward at 0.707 times its boat speed (cos 45 degrees = 0.707). In reality, the optimal VMG angle varies by boat type, wind speed, and sea state — and it is rarely exactly 45 degrees.

A heavy displacement cruiser might achieve best VMG at 42-44 degrees in moderate winds, because it has enough power to maintain good speed while pointing relatively high. A fast dinghy or sport boat might find best VMG at 38-40 degrees, because its speed is so high that even a small cosine advantage from pointing higher yields a large VMG gain. A catamaran, which sails faster than the true wind upwind, might optimize at 35-38 degrees.

In light air, best VMG angle for most boats moves wider — 48-52 degrees — because boat speed drops off so sharply when pinching that the cosine gain from pointing high cannot compensate. In heavy air and flat water, best VMG angle typically narrows because the boat can maintain speed even when pointed high.

## Polar diagrams

<figure-PolarDiagramInteractive />

A polar diagram is the definitive tool for VMG analysis. It plots boat speed as a function of true wind angle for a given true wind speed, producing a curve that looks like a distorted circle (hence 'polar'). The VMG to windward at any angle is the projection of the speed vector onto the wind axis. The optimal VMG angle is the point where a horizontal line tangent to the polar curve touches the curve — the angle at which the windward projection is maximized.

Every serious racing boat has a set of polars computed from its velocity prediction program (VPP). These polars specify target boat speeds and target angles for every wind speed. The tactician uses them to determine: are we sailing at optimal VMG, or can we gain by pinching or footing?

On cruising boats, polars may not be available, but the concept still applies. A sailor who experiments — sailing 5 degrees higher and checking the GPS-derived VMG, then 5 degrees lower — can find the optimal angle empirically. Many modern chartplotters display real-time VMG to a waypoint, making this optimization accessible to any sailor.

## Pinching vs footing

### Pinching
Pinching means sailing closer to the wind than the optimal VMG angle. The boat points high but moves slowly. Telltales on the jib luff flutter intermittently, indicating marginal airflow attachment. The boat makes little leeway but also little forward progress. Pinching is a losing strategy in the long run because the VMG loss from reduced speed outweighs the VMG gain from the narrower angle.

There are tactical exceptions: a sailor may pinch briefly to clear a layline, to squeeze past an obstruction, or to defend a lane of clear air against a competitor. But sustained pinching is slow.

### Footing
Footing means sailing wider than the optimal VMG angle. The boat moves fast — telltales stream perfectly, the hull hums, and the speed instrument reads impressively. But the direction of travel is not as close to the windward mark. The cosine penalty means that despite the higher speed, VMG to windward is lower than at the optimal angle.

Like pinching, footing has tactical uses: a boat in disturbed air from a competitor ahead may foot to build speed and escape the dirty air. In chop, footing is often faster overall because the boat maintains momentum through waves rather than stalling in each trough.

## Optimal VMG in waves

Sea state dramatically affects optimal VMG angle. In flat water, boats can point high and maintain speed — the VMG optimum narrows. In steep chop, pointing high causes the boat to decelerate in every wave trough and stall periodically as waves hit the bow. The effective VMG angle widens by 5-8 degrees in rough conditions.

Experienced sailors adjust instinctively: they foot in the chop, building speed to punch through waves, and point higher in the smooth patches between wave sets. This 'gearing' — alternating between footing and pointing — produces a higher average VMG than either pure footing or pure pointing in rough conditions.

## Using instruments

Modern racing boats display several key numbers for upwind VMG optimization:

- **Boat speed**: Current speed through the water (knotmeter or paddlewheel).
- **True wind angle (TWA)**: The angle between the boat's heading and the true wind, computed from apparent wind instruments and boat speed.
- **VMG**: Computed from boat speed and TWA. This is the number to maximize.
- **Target speed**: From the polar diagram for the current TWS, the expected boat speed at optimal VMG angle.
- **Target TWA**: From the polar diagram, the optimal angle for current conditions.

When the boat speed equals target speed and the TWA equals target TWA, the boat is at optimal VMG. When boat speed is below target, the solution is almost always to bear away (foot) to rebuild speed. When the TWA is wider than target with full speed, the solution is to point up.

## The human factor

Even with perfect instruments and known polars, upwind VMG optimization remains partly an art. The helmsman must feel the boat — the pressure on the tiller, the sound of the water, the luff of the sail at the edge of trim — and make constant micro-adjustments. The best upwind helmsmen describe sailing in a groove: a narrow band of angle and speed where the boat is at its most efficient, where every gust is used and every wave is steered through.

This groove is not a fixed angle. It shifts with every puff and lull, every wave set, every change in current. Finding it requires attention, practice, and a willingness to experiment — to try pointing a degree higher, to try easing a half-inch of sheet, to try moving weight forward by six inches. Each small change either improves or degrades the VMG, and the sum of hundreds of small correct decisions over a windward leg is what separates a fast boat from a slow one.")
            .Build();

        // ── 8. Downwind Sailing Techniques ───────────────────────────────
        yield return E("points-of-sail")
            .Slug("downwind-sailing-techniques")
            .Title("Downwind Sailing Techniques")
            .Subtitle("Wing-on-wing, hot angles, gybing strategy, and the art of sailing away from the wind")
            .Summary("Downwind sailing presents unique challenges: reduced apparent wind, risk of accidental gybes, rolling, and the strategic question of whether to sail dead downwind or at hot angles. Techniques range from wing-on-wing with a whisker pole to aggressive VMG gybing on performance boats.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Tags("downwind", "wing-on-wing", "whisker-pole", "dead-run", "by-the-lee", "VMG-downwind", "spinnaker")
            .Prereqs("points-of-sail", "apparent-vs-true-wind")
            .Related("gybing-mechanics", "upwind-vmg-optimization", "true-vs-apparent-wind-deep-dive", "downwind-tactics", "sail-changes-spinnaker-work")
            .Citation("RYA Competent Crew", "Royal Yachting Association", 2018)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2010)
            .Citation("Sail Performance: Techniques to Maximise Sail Power", "C.A. Marchaj", 2003)
            .Body(
@"## The dead run and its limitations

<figure-PointsOfSailDiagram />

Sailing dead downwind — with the wind directly behind the boat at a true wind angle of 180 degrees — is the most intuitive downwind course but rarely the most efficient. On a dead run, the sails act as drag devices rather than airfoils: the mainsail is eased fully out to one side, catching wind like a parachute. There is no aerodynamic lift, only pressure drag. The apparent wind is reduced by the boat's own speed (V_apparent = V_true - V_boat on a dead run), so the sails feel light and the boat ambles.

The dead run also presents control challenges. With the wind directly astern, small heading changes can cause the wind to cross the stern and trigger an accidental gybe. The boat may roll rhythmically as it surfs down waves, building into a dangerous rolling oscillation where each roll brings the boom closer to the water on alternating sides. This phenomenon — called rhythmic rolling or death rolling — is the downwind equivalent of broaching and can result in capsize in dinghies or a crash gybe in keelboats.

## Wing-on-wing sailing

Wing-on-wing (sometimes called goose-wing or butterfly) is the technique of setting the mainsail on one side and the jib on the opposite side while sailing on a run or broad reach. This doubles the frontal sail area presented to the wind and significantly increases drive compared to having both sails on the same side, where the main blankets the jib.

On most cruising boats, the jib will not hold its shape on the opposite side without support because the wind is pushing it back toward the centerline. A whisker pole — a lightweight aluminum or carbon pole — is used to hold the jib clew out to windward, keeping the sail spread and filled.

### Setting up wing-on-wing with a whisker pole

1. **Bear away to a deep broad reach or run** (true wind angle 150-180 degrees).
2. **Ease the mainsail fully** to one side, with the boom vang snugged to prevent the boom from rising.
3. **Attach the whisker pole** to the mast fitting (a ring or track on the forward face of the mast) and to the jib sheet or clew.
4. **Push the pole out to windward**, holding the jib open on the opposite side from the main.
5. **Adjust pole height** so the pole is roughly horizontal. If the tack of the jib is at deck level, the outboard end of the pole should be at the same height as the clew.
6. **Trim the topping lift** (if the pole has one) to support the pole's weight, and the foreguy/downhaul to prevent the pole from skying.

Wing-on-wing sailing is stable in moderate conditions and excellent for ocean passages where the wind is consistently aft. The tradewinds of the Atlantic — typically 15-20 knots from the northeast on the classic ARC route — are ideal for poled-out genoas.

## Downwind VMG and hot angles

<figure-PolarDiagramInteractive />

Just as there is an optimal VMG angle upwind, there is one downwind. Downwind VMG equals:

VMG_downwind = V_boat x cos(180 - TWA)

For a dead run (TWA = 180), cos(0) = 1.0, so VMG equals boat speed. But boat speed on a dead run is often so low that sailing at a hot angle — say 150 degrees TWA — produces much higher boat speed. If the boat does 5.0 knots dead downwind but 7.2 knots at 150 degrees TWA, the VMGs are:

- Dead run: 5.0 x cos(0) = 5.0 knots
- Hot angle: 7.2 x cos(30) = 6.2 knots

Despite covering more distance through the water, the boat at the hot angle arrives at the downwind mark 24% sooner. On performance boats with asymmetric spinnakers — J/70s, Melges 24s, sport boats — the advantage of hot-angle sailing is so large that dead runs are almost never the right strategy. These boats gybe downwind aggressively, sailing pairs of hot angles connected by gybes, just as upwind boats tack pairs of close-hauled legs.

## By-the-lee sailing

Sailing by-the-lee means the true wind is crossing the stern from the same side the boom is on — the wind is coming over the 'wrong' side. In conventional sailing, this is dangerous because any further heading change will trigger an accidental gybe. But skilled dinghy sailors — particularly in classes like the Laser/ILCA, 49er, and skiffs — deliberately sail by-the-lee to gain a downwind advantage.

When sailing by-the-lee, the mainsail fills on its forward face (the side that is normally the windward side). If the sail is twisted properly, it generates lift in this configuration, and the boat can sail deeper than dead downwind while maintaining speed. The technique requires constant attention to the sail's luff — if the sail collapses or the wind shifts, a violent crash gybe follows instantly.

By-the-lee sailing is primarily a racing technique in dinghies. On keelboats, the risk-reward ratio makes it inadvisable for most sailors.

## When to gybe downwind

The decision to gybe on a downwind leg mirrors the decision to tack upwind: you gybe when the other angle produces better VMG to the target, when a wind shift favors the new gybe, or when you need to position yourself relative to competitors or obstacles.

In ocean cruising, gybing is usually infrequent — sailors set up wing-on-wing and hold the course for days. But on coastal passages with changing wind angles, and especially in racing, gybing downwind is a constant tactical decision. The key inputs are:

- **Current VMG vs target VMG**: If the polars say you should be at 145 degrees TWA and you are at 160, it may be time to gybe.
- **Wind shifts**: A persistent wind shift that improves VMG on the other gybe warrants gybing immediately.
- **Waves**: In following seas, it may pay to sail on the gybe that aligns the boat most favorably with the dominant wave train.
- **Strategic position**: In racing, gybing to get between a competitor and the leeward mark is a standard covering maneuver.

## Managing the spinnaker downwind

On boats with symmetric spinnakers, downwind sailing involves a pole set on the windward side and careful trimming of three controls: the guy (attached to the tack of the spinnaker via the pole), the sheet (attached to the clew), and the pole height (topping lift and foreguy). Gybing a symmetric spinnaker requires an end-for-end pole pass or a dip-pole maneuver — both demanding crew coordination.

On boats with asymmetric spinnakers (gennakers), the sail flies from a fixed or retractable bowsprit with only a sheet and optional tack line. Gybing is simpler — the sheet is released, the sail flies through the foretriangle to the other side, and a new sheet is trimmed. This ease of handling is why most modern sport boats and many cruisers have adopted asymmetric spinnakers.

## Preventing downwind capsize

The two primary downwind capsize modes are the death roll (rhythmic rolling that builds until the boom catches the water or the boat rolls past the point of no return) and the broach (where the boat rounds up violently onto a beam reach, heeling dramatically under spinnaker load). Prevention strategies include:

- **Sail smaller**: Reduce sail area in building winds. A reefed main and no spinnaker is slower but infinitely safer than a full main and flogging kite.
- **Active steering**: Steer to counteract each roll with a small tiller correction. Anticipate the wave, don't react to the heel.
- **Proper vang tension**: A snugged vang prevents the boom from rising and reduces the mainsail's tendency to pump rhythmically.
- **Weight aft**: In dinghies, crew weight aft raises the bow and improves directional stability on a run.
- **Rig a preventer**: On keelboats, a preventer eliminates the risk of accidental gybes and damps rolling by resisting boom movement.")
            .Build();
    }

    //  GLOSSARY TERMS (~30)

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds)
    {
        GlossaryTerm Term(string slug, string term, string def, string? pron = null, string? pillar = null, string? linkedEntry = null, GlossaryRarity rarity = GlossaryRarity.Common, string[]? aliases = null)
        {
            var b = GlossaryTermBuilder.New(pillarIds).Slug(slug).Term(term).ShortDef(def).Rarity(rarity);
            if (pron != null) b.Pronunciation(pron);
            if (pillar != null) b.Pillar(pillar);
            if (linkedEntry != null) b.LinkedEntry(linkedEntry);
            if (aliases != null) foreach (var a in aliases) b.Aliases(a);
            return b.Build();
        }

        // ── True vs Apparent Wind ────────────────────────────────────────
        yield return Term("velocity-made-good", "VMG", "The component of boat speed directly toward or away from the wind — the measure of upwind or downwind efficiency.", pillar: "fundamentals", linkedEntry: "upwind-vmg-optimization");
        yield return Term("apparent-wind-angle", "Apparent Wind Angle (AWA)", "The angle between the apparent wind direction and the boat's heading, measured from the bow.", pron: "ah-PAIR-ent", pillar: "fundamentals", linkedEntry: "true-vs-apparent-wind-deep-dive");
        yield return Term("true-wind-speed", "True Wind Speed (TWS)", "The speed of the wind relative to the ground or water surface, independent of boat motion.", pillar: "fundamentals", linkedEntry: "true-vs-apparent-wind-deep-dive");
        yield return Term("boat-wind", "Boat Wind", "The headwind created by the boat's own forward motion; its magnitude equals boat speed and its direction is directly opposite to the boat's heading.", pillar: "fundamentals", linkedEntry: "true-vs-apparent-wind-deep-dive", rarity: GlossaryRarity.Uncommon);

        // ── Sail Shape and Twist ─────────────────────────────────────────
        yield return Term("draft-sail", "Draft", "The point of maximum depth (camber) in a sail's cross-sectional shape; its fore-and-aft position affects power and pointing ability.", pillar: "fundamentals", linkedEntry: "sail-shape-and-twist");
        yield return Term("camber-depth", "Camber", "The depth of curvature in a sail, expressed as a percentage of chord length. More camber produces more power but also more drag.", pron: "KAM-ber", pillar: "fundamentals", linkedEntry: "sail-shape-and-twist");
        yield return Term("sail-twist", "Twist", "The progressive change in the angle of attack of a sail from foot to head, allowing the sail to match the wind gradient at every height.", pillar: "fundamentals", linkedEntry: "sail-shape-and-twist");
        yield return Term("cunningham-control", "Cunningham", "A control line attached to a cringle above the tack of the mainsail used to tension the luff and control draft position.", pron: "KUN-ing-ham", pillar: "fundamentals", linkedEntry: "sail-shape-and-twist");
        yield return Term("outhaul-control", "Outhaul", "A line that tensions the foot of the mainsail along the boom, controlling camber depth in the lower third of the sail.", pillar: "fundamentals", linkedEntry: "sail-shape-and-twist");
        yield return Term("boom-vang-control", "Boom Vang", "A tackle or rigid strut between the boom and the base of the mast that controls boom height and mainsail leech tension off the wind.", pillar: "fundamentals", linkedEntry: "sail-shape-and-twist", aliases: new[] { "Kicker" });
        yield return Term("leech-tension", "Leech", "The trailing edge of a sail, from head to clew. Leech tension determines how open or closed the exit of the sail is.", pron: "LEECH", pillar: "fundamentals", linkedEntry: "sail-shape-and-twist");

        // ── Balance and Weather Helm ─────────────────────────────────────
        yield return Term("weather-helm-term", "Weather Helm", "A boat's tendency to turn its bow toward the wind when the tiller is released, caused by the Center of Effort being aft of the Center of Lateral Resistance.", pillar: "fundamentals", linkedEntry: "balance-and-weather-helm");
        yield return Term("lee-helm-term", "Lee Helm", "A boat's tendency to turn its bow away from the wind when the tiller is released — generally undesirable because it increases danger in gusts.", pillar: "fundamentals", linkedEntry: "balance-and-weather-helm", rarity: GlossaryRarity.Uncommon);
        yield return Term("mast-rake-term", "Mast Rake", "The fore-and-aft tilt of the mast from vertical. Raking the mast aft moves the Center of Effort aft, increasing weather helm.", pillar: "fundamentals", linkedEntry: "balance-and-weather-helm");
        yield return Term("center-of-effort-term", "Center of Effort (CE)", "The geometric centroid of the sail plan; the single point where all aerodynamic forces can be considered to act.", pillar: "fundamentals", linkedEntry: "balance-and-weather-helm", rarity: GlossaryRarity.Uncommon);

        // ── Tacking ──────────────────────────────────────────────────────
        yield return Term("roll-tack-term", "Roll Tack", "A dinghy tacking technique that uses a deliberate windward heel and aggressive flattening to accelerate through and out of the tack.", pillar: "fundamentals", linkedEntry: "tacking-mechanics");
        yield return Term("no-go-zone-term", "No-Go Zone", "The sector roughly 35-45 degrees either side of the true wind direction where a sailboat cannot generate forward drive.", pillar: "fundamentals", linkedEntry: "tacking-mechanics");
        yield return Term("helms-alee-term", "Helm's A-Lee", "The traditional verbal command announcing that a tack is being initiated — the tiller has been pushed to leeward.", pron: "helmz uh-LEE", pillar: "fundamentals", linkedEntry: "tacking-mechanics", rarity: GlossaryRarity.Uncommon);

        // ── Gybing ───────────────────────────────────────────────────────
        yield return Term("preventer-term", "Preventer", "A line rigged from the boom to the bow (and back to the cockpit) to prevent an accidental gybe by holding the boom forward on one side.", pillar: "fundamentals", linkedEntry: "gybing-mechanics");
        yield return Term("accidental-gybe-term", "Accidental Gybe", "An unintended gybe caused by the wind crossing the stern and catching the back of the mainsail, throwing the boom across with uncontrolled force.", pillar: "fundamentals", linkedEntry: "gybing-mechanics");
        yield return Term("crash-gybe-term", "Crash Gybe", "A violent, uncontrolled gybe where the boom crosses the cockpit at full speed — dangerous to crew and capable of damaging gear.", pillar: "fundamentals", linkedEntry: "gybing-mechanics", rarity: GlossaryRarity.Uncommon);

        // ── Heeling and Righting Moment ───────────────────────────────────
        yield return Term("gz-curve-term", "GZ Curve", "A plot of the righting arm (GZ) against heel angle that defines a vessel's stability characteristics at every angle of heel.", pillar: "fundamentals", linkedEntry: "heeling-and-righting-moment", rarity: GlossaryRarity.Rare);
        yield return Term("avs-term", "Angle of Vanishing Stability (AVS)", "The heel angle at which the righting arm returns to zero; beyond this angle the boat will invert rather than recover.", pillar: "fundamentals", linkedEntry: "heeling-and-righting-moment", rarity: GlossaryRarity.Rare, aliases: new[] { "AVS" });
        yield return Term("form-stability-term", "Form Stability", "Resistance to heeling provided by hull shape (beam and cross-section), dominant at low heel angles on wide boats.", pillar: "fundamentals", linkedEntry: "heeling-and-righting-moment", rarity: GlossaryRarity.Uncommon);
        yield return Term("capsize-screening-ratio", "Capsize Screening Ratio", "A formula (beam / cube-root-of-displacement) used to estimate a boat's resistance to sustained inversion; values below 2.0 are considered safer for offshore work.", pillar: "fundamentals", linkedEntry: "heeling-and-righting-moment", rarity: GlossaryRarity.Rare, aliases: new[] { "CSF" });

        // ── Upwind VMG ───────────────────────────────────────────────────
        yield return Term("pinching-term", "Pinching", "Sailing closer to the wind than the optimal VMG angle, sacrificing speed for a higher pointing angle — a losing trade in most conditions.", pillar: "fundamentals", linkedEntry: "upwind-vmg-optimization");
        yield return Term("footing-term", "Footing", "Sailing wider than the optimal VMG angle, trading pointing ability for higher speed — useful tactically but suboptimal for sustained upwind progress.", pillar: "fundamentals", linkedEntry: "upwind-vmg-optimization");
        yield return Term("polar-diagram-term", "Polar Diagram", "A graph plotting boat speed as a function of true wind angle for a given wind speed, used to determine optimal VMG angles and target speeds.", pillar: "fundamentals", linkedEntry: "upwind-vmg-optimization", rarity: GlossaryRarity.Uncommon, aliases: new[] { "Polars", "Speed Polar" });

        // ── Downwind Sailing ─────────────────────────────────────────────
        yield return Term("wing-on-wing-term", "Wing-on-Wing", "A downwind sail configuration with the mainsail on one side and the jib poled out on the opposite side, maximizing the sail area presented to the wind.", pillar: "fundamentals", linkedEntry: "downwind-sailing-techniques", aliases: new[] { "Goose-Wing", "Butterfly" });
        yield return Term("whisker-pole-term", "Whisker Pole", "A lightweight pole used to hold the jib clew out to windward when sailing wing-on-wing, preventing the sail from collapsing.", pillar: "fundamentals", linkedEntry: "downwind-sailing-techniques");
        yield return Term("by-the-lee-term", "By-the-Lee", "Sailing on a run with the wind crossing the stern from the same side the boom is on — a condition that risks an accidental gybe.", pillar: "fundamentals", linkedEntry: "downwind-sailing-techniques", rarity: GlossaryRarity.Uncommon);
        yield return Term("death-roll-term", "Death Roll", "A rhythmic rolling oscillation that builds on a dead downwind run, each roll amplifying the next until the boat capsizes or crash-gybes.", pillar: "fundamentals", linkedEntry: "downwind-sailing-techniques", rarity: GlossaryRarity.Uncommon, aliases: new[] { "Rhythmic Rolling" });
    }

    //  QUIZZES (8 — one per entry, 5 questions each)

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // ── Quiz 1: True vs Apparent Wind ────────────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-true-vs-apparent-wind",
            Title = "True vs Apparent Wind",
            TargetEntrySlug = "true-vs-apparent-wind-deep-dive",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "What is apparent wind?", Choices = new() { "The wind speed forecast by weather services", "The vector sum of true wind and boat wind (the boat's own motion)", "The wind measured at the top of the mast only", "The wind on the leeward side of the sails" }, CorrectChoiceIndex = 1, Explanation = "Apparent wind is the combination (vector sum) of the true wind blowing across the water and the headwind created by the boat's own forward motion." },
                new() { Prompt = "As a boat accelerates on a beam reach, what happens to the apparent wind?", Choices = new() { "It shifts aft and weakens", "It stays the same", "It shifts forward and strengthens", "It shifts forward but weakens" }, CorrectChoiceIndex = 2, Explanation = "Increasing boat speed adds a larger boat-wind vector from ahead, which rotates the apparent wind forward and increases its magnitude on reaching and upwind courses." },
                new() { Prompt = "On a dead downwind run, how does the apparent wind speed compare to the true wind speed?", Choices = new() { "Apparent wind equals true wind", "Apparent wind is greater than true wind", "Apparent wind is less than true wind", "They are unrelated" }, CorrectChoiceIndex = 2, Explanation = "On a dead run, the boat is moving in the same direction as the wind, so V_apparent = V_true - V_boat. The apparent wind is always less than the true wind." },
                new() { Prompt = "When a gust hits, the apparent wind temporarily shifts which direction before the boat accelerates?", Choices = new() { "Forward", "Aft (toward the true wind direction)", "It does not shift", "It shifts 90 degrees" }, CorrectChoiceIndex = 1, Explanation = "A gust increases true wind speed before the boat responds. The apparent wind temporarily shifts aft (closer to the true wind angle) and strengthens. As the boat accelerates, it shifts forward again." },
                new() { Prompt = "On a modern foiling boat sailing downwind faster than the true wind, the apparent wind comes from:", Choices = new() { "Directly behind the boat", "Nearly abeam", "Well forward of the beam, similar to an upwind angle", "There is no apparent wind on a foiler" }, CorrectChoiceIndex = 2, Explanation = "When boat speed exceeds true wind speed, the boat-wind vector dominates, pulling the apparent wind far forward. An AC75 going 40 knots in 12 knots of breeze experiences apparent wind from roughly 20 degrees off the bow even on a downwind leg." },
            }
        };

        // ── Quiz 2: Sail Shape and Twist ─────────────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-sail-shape-twist",
            Title = "Sail Shape and Twist",
            TargetEntrySlug = "sail-shape-and-twist",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "What does the cunningham control on a mainsail?", Choices = new() { "Boom height and vang tension", "Luff tension and draft position", "Leech tension and twist", "Foot depth and outhaul" }, CorrectChoiceIndex = 1, Explanation = "The cunningham tensions the luff of the mainsail, pulling the draft forward and flattening the entry — especially useful for depowering in heavy air." },
                new() { Prompt = "Why do sails need twist?", Choices = new() { "To match the changing apparent wind angle at different heights above the water", "To look aesthetically pleasing", "To increase drag for better pointing", "To compensate for mast bend" }, CorrectChoiceIndex = 0, Explanation = "Wind speed increases with height (the wind gradient), which changes the apparent wind angle at different heights. Twist allows the sail to match the correct angle of attack from foot to head." },
                new() { Prompt = "What happens when the outhaul is eased in light air?", Choices = new() { "The foot of the mainsail flattens", "The foot of the mainsail becomes deeper and fuller, creating more power", "The leech opens", "The draft moves aft" }, CorrectChoiceIndex = 1, Explanation = "Easing the outhaul allows the foot of the mainsail to bag out, creating a deeper, more powerful shape in the lower third of the sail — ideal for generating drive in light conditions." },
                new() { Prompt = "If the top leech telltale on a mainsail is consistently stalling (curling to leeward), what does this indicate?", Choices = new() { "The leech is too open — not enough vang or mainsheet tension", "The leech is too closed — too much vang or mainsheet tension, creating excessive drag", "The draft is too far forward", "The boat is sailing too fast" }, CorrectChoiceIndex = 1, Explanation = "A stalling top telltale means air is not flowing cleanly off the leech — the leech is too tight (closed), causing flow separation and increased drag. Easing the mainsheet or vang opens the leech and restores flow." },
                new() { Prompt = "On a fractional rig, which single control most powerfully flattens both the mainsail and the jib simultaneously?", Choices = new() { "The cunningham", "The outhaul", "The backstay", "The boom vang" }, CorrectChoiceIndex = 2, Explanation = "Backstay tension bends the mast (flattening the main) and tightens the forestay (reducing sag and flattening the jib). It is the most powerful depowering control on a fractional rig." },
            }
        };

        // ── Quiz 3: Balance and Weather Helm ─────────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-balance-weather-helm",
            Title = "Balance and Weather Helm",
            TargetEntrySlug = "balance-and-weather-helm",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "What is the ideal amount of weather helm for most sailboats?", Choices = new() { "Zero degrees — perfectly neutral", "3 to 5 degrees of rudder angle", "10 to 15 degrees of rudder angle", "As much as possible for safety" }, CorrectChoiceIndex = 1, Explanation = "3-5 degrees of weather helm provides safety (the boat rounds up if the tiller is released), tactile feedback, and a small lift component from the rudder — without creating excessive drag." },
                new() { Prompt = "Why is lee helm considered dangerous?", Choices = new() { "It makes the boat too fast", "In a gust, the boat bears away, the sails fill further, and heeling increases — a self-reinforcing cycle", "It wears out the rudder bearings", "It only occurs on catamarans" }, CorrectChoiceIndex = 1, Explanation = "Lee helm causes the boat to bear away from the wind in gusts, loading the sails more and increasing heel — exactly the opposite of the self-correcting behavior of weather helm." },
                new() { Prompt = "What is the primary cause of excessive weather helm when a boat is overpowered?", Choices = new() { "Excessive boat speed", "Too much heel, which shifts both the CE aft and CLR forward", "A broken rudder", "Sailing too far off the wind" }, CorrectChoiceIndex = 1, Explanation = "As the boat heels, the sails project their CE further aft and outboard, while the immersed hull shape shifts the CLR forward. Both effects increase the turning moment toward the wind." },
                new() { Prompt = "How does raking the mast aft affect helm balance?", Choices = new() { "It reduces weather helm", "It increases weather helm by moving the CE aft", "It has no effect on helm balance", "It creates lee helm" }, CorrectChoiceIndex = 1, Explanation = "Raking the mast aft moves the entire sail plan — and thus the Center of Effort — aft relative to the Center of Lateral Resistance, increasing the weather helm moment." },
                new() { Prompt = "Which sail trim adjustment is the fastest way to reduce weather helm in a gust?", Choices = new() { "Tighten the backstay", "Drop the mainsheet traveler to leeward", "Ease the jib sheet", "Tighten the cunningham" }, CorrectChoiceIndex = 1, Explanation = "Dropping the traveler to leeward reduces the mainsail's aft moment without fully depowering it. This is the quickest single adjustment to reduce weather helm in a gust." },
            }
        };

        // ── Quiz 4: Tacking Mechanics ────────────────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-tacking-mechanics",
            Title = "Tacking Mechanics",
            TargetEntrySlug = "tacking-mechanics",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "What is the most common error when exiting a tack?", Choices = new() { "Bearing away too much", "Pinching — trying to point too high before the boat has regained speed", "Releasing the jib too early", "Turning too slowly" }, CorrectChoiceIndex = 1, Explanation = "After a tack, the boat is below target speed. Trying to point high immediately (pinching out of the tack) keeps the boat slow. The correct technique is to foot slightly for 3-5 boat lengths to rebuild speed before hardening up." },
                new() { Prompt = "In a roll tack, what generates the forward acceleration?", Choices = new() { "The wind pushing harder on the sails", "Converting the energy of a deliberate windward heel into a flat attitude, which drives water off the transom", "The crew jumping to the new side", "The rudder acting as a paddle" }, CorrectChoiceIndex = 1, Explanation = "The roll tack stores kinetic energy in a windward heel, then converts it to forward motion by aggressively flattening the boat as the sails fill on the new tack. The hull rotation drives water aft." },
                new() { Prompt = "When should the jib sheet be released during a tack?", Choices = new() { "Before the turn begins", "As soon as the helmsman says 'tacking'", "When the bow passes through head-to-wind and the jib begins to back", "After the boat is fully on the new tack" }, CorrectChoiceIndex = 2, Explanation = "Releasing the jib too early loses drive during the turn. The optimal release is when the jib begins to back (fill from the wrong side) as the bow crosses head-to-wind." },
                new() { Prompt = "Why should a racing sailor build speed before initiating a tack?", Choices = new() { "To create a bigger wake", "To have more momentum to carry through the no-go zone where the sails cannot generate drive", "To impress the competition", "Higher speed makes the tiller lighter" }, CorrectChoiceIndex = 1, Explanation = "In the no-go zone (roughly 35-45 degrees either side of the wind), the sails cannot generate forward drive. The boat coasts through on momentum, so more speed entering the tack means less time spent decelerating." },
                new() { Prompt = "What is Rule 42 in the Racing Rules of Sailing, and how does it relate to roll tacking?", Choices = new() { "It prohibits tacking within 5 boat lengths of another boat", "It prohibits propulsion by body movement — roll tacking is legal only if the rolling does not propel the boat forward beyond what the wind provides", "It sets the maximum number of tacks per leg", "It requires all crew to wear life jackets during tacks" }, CorrectChoiceIndex = 1, Explanation = "Rule 42 prohibits using body movement to propel the boat. Roll tacking is legal because the roll is used to minimize speed loss, not to generate net forward propulsion — but excessive rolling that clearly propels the boat will draw a penalty." },
            }
        };

        // ── Quiz 5: Gybing Mechanics ─────────────────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-gybing-mechanics",
            Title = "Gybing Mechanics",
            TargetEntrySlug = "gybing-mechanics",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "What is the single most important action to make a gybe controlled and safe?", Choices = new() { "Turn the stern through the wind as fast as possible", "Sheet the mainsail to the centerline before turning the stern through the wind", "Have all crew lie down in the cockpit", "Wait for the wind to die completely" }, CorrectChoiceIndex = 1, Explanation = "Sheeting the main to center minimizes the arc the boom must travel, converting a potentially violent crash into a short, controlled swing. This is the fundamental rule of safe gybing." },
                new() { Prompt = "Why is gybing more dangerous than tacking?", Choices = new() { "The boat travels faster during a gybe", "The sails remain loaded throughout the maneuver — the boom crosses with speed and force rather than luffing", "The rudder is on the wrong side", "Gybing can only be done in heavy wind" }, CorrectChoiceIndex = 1, Explanation = "In a tack, the sails luff (lose power) as the bow passes through the wind. In a gybe, the sails remain full — the wind catches the back of the mainsail and throws the boom across with accumulated energy." },
                new() { Prompt = "What must be done with a preventer before gybing?", Choices = new() { "Tighten it to hold the boom", "Nothing — leave it in place", "Release it so the boom can cross to the new side", "Attach a second preventer on the other side" }, CorrectChoiceIndex = 2, Explanation = "A preventer holds the boom forward and prevents it from crossing. It must be released before an intentional gybe, or the boom cannot swing to the new side and the boat may be pinned in a dangerous position." },
                new() { Prompt = "Peak mainsheet loads during an uncontrolled gybe on a 45-foot boat in 25 knots can exceed:", Choices = new() { "200 pounds", "500 pounds", "2,000 pounds", "100 pounds" }, CorrectChoiceIndex = 2, Explanation = "The dynamic forces during a crash gybe are enormous. A 45-foot boat in 25 knots can generate peak loads exceeding 2,000 pounds on the mainsheet and vang, which is why uncontrolled gybes can break gear and injure crew." },
                new() { Prompt = "Which condition most commonly leads to an accidental gybe?", Choices = new() { "Sailing close-hauled in light air", "Sailing on a run with inattentive helming, allowing the boat to sail by-the-lee", "Tacking in heavy seas", "Motoring into a headwind" }, CorrectChoiceIndex = 1, Explanation = "On a downwind run, small heading changes or wind shifts can push the wind across the stern to the same side as the boom (by-the-lee). If the helmsman does not correct in time, the wind catches the back of the mainsail and triggers an uncontrolled gybe." },
            }
        };

        // ── Quiz 6: Heeling and Righting Moment ─────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-heeling-righting-moment",
            Title = "Heeling and the Righting Moment",
            TargetEntrySlug = "heeling-and-righting-moment",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "What does the Angle of Vanishing Stability (AVS) represent?", Choices = new() { "The maximum heel angle in normal sailing", "The angle at which the righting arm returns to zero — beyond which the boat will invert", "The angle at which the mast touches the water", "The angle at which the sails luff" }, CorrectChoiceIndex = 1, Explanation = "The AVS is the heel angle where the GZ curve returns to zero. Beyond this angle, the righting moment becomes negative and the boat actively tends to invert rather than recover." },
                new() { Prompt = "What is the minimum AVS widely accepted for offshore sailing?", Choices = new() { "60 degrees", "90 degrees", "120 degrees", "180 degrees" }, CorrectChoiceIndex = 2, Explanation = "An AVS of at least 120 degrees is the widely accepted minimum for offshore work. ISO 12217 Category A (ocean) yachts require approximately this figure." },
                new() { Prompt = "What is the difference between form stability and ballast stability?", Choices = new() { "There is no difference — they are the same thing", "Form stability comes from hull width and shape (strong at low angles); ballast stability comes from keel weight (sustained to high angles)", "Form stability comes from the keel; ballast stability comes from the hull", "Form stability is only found on catamarans" }, CorrectChoiceIndex = 1, Explanation = "Form stability is provided by hull beam and shape, offering strong resistance at low heel angles. Ballast stability comes from a weighted keel, providing more modest initial resistance but sustaining positive stability to very high angles." },
                new() { Prompt = "A Capsize Screening Ratio (CSF) below what value indicates a boat is less likely to remain inverted after capsize?", Choices = new() { "1.0", "2.0", "3.0", "5.0" }, CorrectChoiceIndex = 1, Explanation = "The Capsize Screening Formula produces a value comparing beam to displacement. A CSF below 2.0 indicates the boat is unlikely to remain inverted in breaking waves — it has enough ballast stability to right itself." },
                new() { Prompt = "Why does excessive heel make a boat slower?", Choices = new() { "The sails catch more wind when heeled", "The rudder and keel work at reduced efficiency, waterline shape distorts, and the helmsman must fight weather helm", "The mast flexes and adds power", "Excessive heel has no effect on speed" }, CorrectChoiceIndex = 1, Explanation = "Beyond 20-25 degrees of heel, the rudder and keel are angled to the flow (reduced lift, more drag), the hull's waterline shape is distorted (more wetted surface, less effective length), and weather helm increases — all of which reduce speed." },
            }
        };

        // ── Quiz 7: Upwind VMG Optimization ──────────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-upwind-vmg-optimization",
            Title = "Upwind VMG Optimization",
            TargetEntrySlug = "upwind-vmg-optimization",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "VMG upwind is calculated as:", Choices = new() { "Boat speed multiplied by the sine of the wind angle", "Boat speed multiplied by the cosine of the angle to the wind", "True wind speed divided by boat speed", "Boat speed divided by the true wind angle" }, CorrectChoiceIndex = 1, Explanation = "VMG = V_boat x cos(angle_to_wind). The cosine projects the boat's speed vector onto the wind axis, giving the component of motion directly toward the wind." },
                new() { Prompt = "In rough, choppy conditions, what generally happens to the optimal VMG angle?", Choices = new() { "It narrows — you should point higher", "It widens by 5-8 degrees — you should foot more to maintain momentum through waves", "It stays exactly the same", "Rough conditions have no effect on VMG" }, CorrectChoiceIndex = 1, Explanation = "In chop, pointing high causes the boat to stall in wave troughs. Bearing away 5-8 degrees maintains momentum through waves, and the higher average speed more than compensates for the wider angle." },
                new() { Prompt = "What is a polar diagram?", Choices = new() { "A weather map showing Arctic wind patterns", "A plot of boat speed vs true wind angle for a given wind speed, used to find optimal VMG angles", "A diagram of the boat's electrical system", "A chart showing magnetic deviation" }, CorrectChoiceIndex = 1, Explanation = "A polar diagram plots boat speed as a function of true wind angle at a specific wind speed. The point where a line tangent to the curve maximizes the windward projection is the optimal VMG angle." },
                new() { Prompt = "When boat speed is below polar target after a tack, what should the helmsman do?", Choices = new() { "Point higher immediately to make up ground", "Bear away slightly (foot) to rebuild speed before hardening up", "Tack again immediately", "Reduce sail area" }, CorrectChoiceIndex = 1, Explanation = "After a tack, the boat is slow. Pointing high while slow (pinching) just keeps the boat slow. Footing briefly rebuilds speed, and the higher boat speed then allows efficient pointing." },
                new() { Prompt = "Why might a catamaran's optimal upwind VMG angle be narrower (35-38 degrees) than a displacement cruiser's (42-44 degrees)?", Choices = new() { "Catamarans have taller masts", "Catamarans sail faster relative to the wind, so the cosine advantage of each degree of pointing is worth more in absolute VMG", "Catamarans always sail closer to the wind", "It is actually wider, not narrower" }, CorrectChoiceIndex = 1, Explanation = "A catamaran's high speed means that pointing even one degree higher yields a larger absolute VMG gain (because the base speed is higher). The optimizer shifts the optimum to a narrower angle where a displacement boat would be too slow." },
            }
        };

        // ── Quiz 8: Downwind Sailing Techniques ──────────────────────────
        yield return new QuizSeedStub
        {
            Slug = "quiz-downwind-sailing-techniques",
            Title = "Downwind Sailing Techniques",
            TargetEntrySlug = "downwind-sailing-techniques",
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() { Prompt = "Why is a dead run often not the fastest downwind course?", Choices = new() { "The sails are too close to the boat", "The sails act only as drag devices with no aerodynamic lift, and apparent wind is reduced by boat speed", "The boat goes too fast and becomes unstable", "Dead runs are actually always the fastest" }, CorrectChoiceIndex = 1, Explanation = "On a dead run, the sails generate only pressure drag (no lift) and the apparent wind equals true wind minus boat speed. Sailing at a hot angle produces much higher speeds through aerodynamic lift, often resulting in better VMG." },
                new() { Prompt = "What is the purpose of a whisker pole?", Choices = new() { "To measure wind speed", "To hold the jib out on the opposite side from the mainsail when sailing wing-on-wing", "To support the spinnaker halyard", "To push other boats away at the start" }, CorrectChoiceIndex = 1, Explanation = "A whisker pole holds the jib clew out to windward when sailing wing-on-wing, keeping the sail spread and filled on the opposite side from the mainsail. Without it, the jib collapses back toward the main." },
                new() { Prompt = "What is 'death rolling'?", Choices = new() { "A capsize recovery technique", "A rhythmic rolling oscillation that builds on a dead downwind run, potentially leading to capsize or crash gybe", "A method for anchoring in heavy seas", "The motion of a boat being launched from a trailer" }, CorrectChoiceIndex = 1, Explanation = "Death rolling is a progressive rhythmic oscillation where each roll adds energy to the next. On dinghies it can lead to capsize; on keelboats it can cause a crash gybe when the boom catches the water." },
                new() { Prompt = "If a boat does 5.0 knots dead downwind and 7.2 knots at 150 degrees TWA, which produces better downwind VMG?", Choices = new() { "The dead run (5.0 knots)", "The hot angle of 150 degrees (approximately 6.2 knots VMG)", "They are exactly equal", "Cannot be determined without a spinnaker" }, CorrectChoiceIndex = 1, Explanation = "At 150 degrees TWA, VMG = 7.2 x cos(30) = 6.2 knots, which is 24% better than the dead run VMG of 5.0 knots. The longer distance through the water is more than compensated by the higher speed." },
                new() { Prompt = "What is 'sailing by-the-lee'?", Choices = new() { "Sailing with the lee rail in the water", "Sailing on a run with the wind crossing the stern from the same side the boom is on", "Sailing backward", "Sailing under the lee of a cliff" }, CorrectChoiceIndex = 1, Explanation = "By-the-lee means the true wind crosses the stern from the boom side — the 'wrong' side. It risks an accidental gybe, but skilled dinghy sailors use it deliberately to sail deeper than dead downwind while maintaining speed." },
            }
        };
    }
}
