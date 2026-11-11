using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Phase 2 atlas content covering the Fundamentals and Navigation pillars
/// in depth. Builds on the baseline entries in <see cref="CoreContentPack"/>
/// (points-of-sail, apparent-vs-true-wind, sail-force-basics, iala-buoyage,
/// reading-a-chart) with 22 new codex entries and ~100 glossary terms that
/// flesh out sailing physics, sail trim, piloting, celestial navigation,
/// electronic aids, tides, and light characteristics.
/// </summary>
public class FundamentalsAndNavigationContentPack : IAtlasContentPack
{
    public string PackId => "10-fundamentals-nav";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder E(string pillar, string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, pillar, topic);

        // ═══════════════════════════════════════════════════════════════
        //  FUNDAMENTALS  (11 entries)
        // ═══════════════════════════════════════════════════════════════

        // ── 1. Hull Speed Formula ─────────────────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("hull-speed-formula")
            .Title("Hull Speed and the 1.34 Rule")
            .Subtitle("Why displacement boats hit a wall, and how planing boats break through it")
            .Summary("Hull speed is the practical top speed of a displacement vessel, calculated as 1.34 times the square root of the waterline length in feet. It corresponds to a Froude number of about 0.40, the point where the bow wave wavelength equals the boat's waterline length and wave-making resistance climbs steeply.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("physics", "hull-speed", "froude-number", "displacement", "planing")
            .Prereqs("sail-force-basics")
            .Related("apparent-vs-true-wind", "vmg-velocity-made-good", "heeling-force-and-leeway")
            .Citation("Principles of Yacht Design", "Lars Larsson and Rolf Eliasson", 2014)
            .Citation("Skene's Elements of Yacht Design", "Francis Kinney", 1981)
            .Citation("Hull speed - Wikipedia", null, null, "https://en.wikipedia.org/wiki/Hull_speed")
            .Body(
@"## The formula

For a displacement hull — one that pushes through the water rather than rising on top of it — maximum practical speed in knots is:

**Hull Speed = 1.34 x sqrt(LWL)**

where LWL is the load waterline length in feet. The constant 1.34 comes from wave physics: the speed of a deep-water wave in knots equals 1.34 times the square root of its wavelength in feet, and at hull speed the bow wave wavelength equals the waterline length.

| Boat | LWL (ft) | Calculated hull speed (kn) |
|---|---|---|
| Laser dinghy | 12.5 | 4.7 |
| Catalina 27 | 22 | 6.3 |
| Contessa 32 | 24 | 6.6 |
| Hallberg-Rassy 40 | 33 | 7.7 |
| Oyster 56 | 46 | 9.1 |
| Swan 100 (100 ft yacht) | 78 | 11.8 (displacement) |

## The Froude number

Naval architects prefer the dimensionless **Froude number** (Fn) to the speed/length ratio:

Fn = V / sqrt(g x LWL)

where V is boat speed in m/s and g is gravitational acceleration (9.81 m/s squared). Hull speed corresponds to Fn of approximately 0.40. Below Fn 0.30 wave-making drag is modest; above 0.40 it rises sharply because the stern sinks into the trough of its own bow wave and the boat is literally trying to climb uphill.

## Why displacement boats stall

As a displacement boat approaches hull speed, its bow wave lengthens until the crest sits at the bow and the first trough sits at the stern. Push harder and the boat tries to climb its own bow wave — the stern squats, the angle of attack rises, and every additional tenth of a knot demands an exponential increase in power. This is why doubling the engine horsepower on a heavy cruiser barely changes the top speed.

## When the rule breaks

The 1.34 rule is an approximation for moderate-displacement, heavy-ended hulls. Exceptions include:

- **Light displacement boats** (displacement-to-length ratio below 150) can exceed hull speed in a sustained fashion. A J/105 with a D/L of 118 regularly sails at speed/length ratios of 1.5+.
- **Planing hulls** — dinghies like the 49er, sport boats like the Melges 32, and modern foiling boats — break through hull speed entirely. Once planing, the boat rides on dynamic lift and drag falls dramatically.
- **Ultra-light displacement boats (ULDBs)** like the Santa Cruz 70 were designed specifically to surf downwind swells and exceed nominal hull speed by wide margins.

Dave Gerr proposed an alternative formula that accounts for displacement by first calculating a maximum speed/length ratio: Max S/L = 8.26 / (D/L ratio)^0.311, then Hull Speed = Max S/L x sqrt(LWL). This gives a lower figure for heavy boats (high D/L ratio) and a higher one for light ones.

## Practical implications

When shopping for a cruising sailboat, hull speed sets your realistic passage time. A 28-foot boat with a 23-foot waterline will average 5-6 knots on a passage regardless of how much sail you carry or how hard you push. A 45-footer with a 37-foot waterline will average 6.5-7.5 knots. That difference compounds over a 3,000-mile Atlantic crossing into days of additional time at sea.")
            .Build();

        // ── 2. Righting Moment and Stability ──────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("righting-moment-and-stability")
            .Title("Righting Moment and Stability")
            .Subtitle("GZ curves, vanishing stability, and why knockdowns are survivable")
            .Summary("A sailboat resists capsize through its righting moment — the force generated by ballast and hull form as the boat heels. The GZ curve plots this force against heel angle. The angle of vanishing stability (AVS) is where the righting arm goes to zero. For ocean sailing, an AVS of at least 120 degrees is the widely accepted minimum.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("stability", "GZ-curve", "AVS", "capsize", "ballast", "knockdown")
            .Prereqs("sail-force-basics")
            .Related("hull-speed-formula", "heeling-force-and-leeway", "center-of-effort-and-lateral-resistance")
            .Anchors("keel:full", "keel:fin", "hull:monohull")
            .Citation("Principles of Yacht Design", "Lars Larsson and Rolf Eliasson", 2014)
            .Citation("Desirable and Undesirable Characteristics of Offshore Yachts", "Technical Committee of the Cruising Club of America", 1987)
            .Citation("ISO 12217-2:2022 — Small craft stability and buoyancy assessment", null, 2022)
            .Body(
@"## What is righting moment?

When a sailboat heels, two forces combine to push it back upright:

1. **Buoyancy shift** — the underwater hull shape changes as the boat tilts, and the center of buoyancy moves to leeward.
2. **Ballast lever** — the heavy keel swings to windward of the center of buoyancy, creating a lever arm.

The perpendicular distance between the gravity force (acting downward through the center of gravity, G) and the buoyancy force (acting upward through the center of buoyancy, B) is called the **GZ** or **righting arm**. Multiply GZ by the boat's displacement and you get the **righting moment** — the torque trying to stand the boat back up.

## The GZ curve

A GZ curve plots righting arm (vertical axis) against heel angle (horizontal axis, 0 to 180 degrees). Key features:

- **Initial slope** — steepness near 0 degrees indicates how stiff the boat feels at small angles. A steep slope means the boat resists heeling strongly.
- **Maximum GZ** — the peak of the curve. For a typical fin-keel cruiser this occurs between 50 and 70 degrees of heel.
- **Angle of vanishing stability (AVS)** — where the curve crosses zero. Beyond this angle the boat has *negative* stability and will continue to invert rather than return upright.
- **Negative area** — the area under the curve beyond the AVS. A large negative area means a capsized boat is strongly stable upside down — very bad.

## What the numbers look like

| Boat | AVS | Max GZ angle | Notes |
|---|---|---|---|
| Contessa 32 | ~155 degrees | ~55 degrees | Survived 1979 Fastnet; only Class V boat to finish |
| Grimalkin (Ron Holland half-tonner) | ~115 degrees | ~50 degrees | Capsized and lost crew in 1979 Fastnet |
| Beneteau Oceanis 40.1 | ~125 degrees | ~60 degrees | Modern production cruiser |
| Open 60 (IMOCA) | ~110-115 degrees | ~40 degrees | Wide, light; relies on canting keel |

## Why 120 degrees matters

After the 1979 Fastnet Race — which killed 15 sailors and sank 5 boats — naval architects converged on a consensus: bluewater boats under 75 feet should have an AVS of at least **120 degrees**. The reasoning is that any sea state violent enough to heel a well-designed boat past 120 degrees will also be violent enough to knock it past 180 degrees and right it again, usually within two minutes. ISO 12217-2 formalizes this in its Category A (ocean) stability index (STIX) requirements.

## Knockdown vs capsize

A **knockdown** is a heel to 90 degrees or beyond, with the mast in the water. Most modern cruisers with an AVS above 120 degrees will recover from a knockdown within seconds because the GZ is still strongly positive at 90 degrees. A full **capsize** or **inversion** (180 degrees) happens only when the wave energy is sufficient to push the boat past the AVS. With a high AVS, the boat will right itself once the wave passes.

## What determines AVS

- **Ballast ratio** — more ballast carried lower increases AVS. A ballast ratio of 40% or higher is typical for offshore cruisers.
- **Beam** — wider boats have more initial stiffness but can have a *lower* AVS because the wide deck traps water and the center of gravity is higher.
- **Freeboard** — higher freeboard helps at moderate angles but can hurt at extreme angles by adding windage and buoyancy in the wrong places.
- **Cabin structure** — a watertight cabin with small openings keeps the boat buoyant when inverted; a large open cockpit floods and reduces the negative stability area (which actually helps recovery).

## Practical advice for boat buyers

Look up the STIX value and AVS for any boat you are considering for offshore work. Sail magazine and the European CE certification both publish these. An AVS above 130 degrees with a STIX above 40 gives strong confidence for open-ocean passages.")
            .Build();

        // ── 3. Center of Effort / Center of Lateral Resistance ────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("center-of-effort-and-lateral-resistance")
            .Title("Center of Effort and Center of Lateral Resistance")
            .Subtitle("Why your boat wants to turn into the wind, and how the sail plan controls it")
            .Summary("The center of effort (CE) is where the combined sail forces act; the center of lateral resistance (CLR) is where the underwater hull resists sideways motion. When CE is aft of CLR the boat develops weather helm — a tendency to round up into the wind. Proper sail plan balance keeps weather helm between 3 and 5 degrees of rudder.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("physics", "helm-balance", "weather-helm", "lee-helm", "sail-plan")
            .Prereqs("sail-force-basics", "points-of-sail")
            .Related("righting-moment-and-stability", "telltales-and-sail-trim")
            .Anchors("rig:sloop", "rig:ketch", "rig:cutter")
            .Citation("Principles of Yacht Design", "Lars Larsson and Rolf Eliasson", 2014)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## Two invisible pivot points

Every sailboat has two theoretical points that determine its handling:

**Center of Effort (CE)** — the geometric center of the sail plan projected onto the boat's centerline. This is where the combined aerodynamic force of all sails effectively acts. Move the jib forward or the main aft and CE shifts.

**Center of Lateral Resistance (CLR)** — the geometric center of the underwater profile (hull, keel, rudder) when viewed from the side. This is where the hydrodynamic resistance to sideways motion effectively acts.

## The balance equation

If CE is directly above CLR, the boat has **neutral helm** — it tracks straight with the rudder centered. In practice, designers deliberately place CE slightly aft of CLR to produce a small amount of **weather helm**: the boat gently tries to turn into the wind.

- **Weather helm** (CE aft of CLR): the boat wants to head up. The helmsman pulls the tiller toward the wind (or turns the wheel to leeward) to hold course. 3 to 5 degrees of weather helm is considered ideal — it provides feedback to the helmsman and acts as a safety mechanism (if you let go of the tiller, the boat rounds up and stops rather than bearing away and accelerating).
- **Lee helm** (CE forward of CLR): the boat wants to bear away from the wind. This is universally considered undesirable because it provides no tactile feedback, makes the boat harder to control in gusts, and if the helm is released the boat bears off, loads up the sails, and accelerates.

## What shifts the balance

As a boat heels, CE moves outboard and aft while CLR moves forward. This is why weather helm increases with heel angle — the more the boat heels, the harder it tries to round up. Reefing the mainsail reduces CE aft and immediately reduces weather helm. Rolling in the headsail reduces CE forward and increases weather helm.

| Condition | Effect on CE-CLR balance |
|---|---|
| Excess mainsail, small jib | CE moves aft — heavy weather helm |
| Large genoa, reefed main | CE moves forward — light helm or lee helm |
| Increasing heel angle | CE moves aft — increasing weather helm |
| Mast raked aft | CE moves aft — more weather helm |
| Mast raked forward | CE moves forward — less weather helm |

## Design implications

Designers use the **lead** — the horizontal distance between CE and CLR expressed as a percentage of waterline length — as a primary tuning parameter. A typical lead for a sloop is 10-17% of LWL, with CE aft. Ketches and yawls divide CE between two masts, giving finer control: the mizzen acts as a trim tab that shifts CE aft, which is why ketches often develop heavy weather helm if the mizzen is not depowered early.

## Tuning on the water

If your boat has excessive weather helm:
- Reef the main before rolling up the jib.
- Ease the mainsheet traveler to leeward.
- Move crew weight to windward to reduce heel.
- Check mast rake — if the mast is raked too far aft, a rigging adjustment may be needed.

If you have lee helm (rare but possible on some boats with large headsails):
- Roll in some headsail or switch to a smaller jib.
- Tighten the backstay to increase mast rake.
- Ease the jib lead aft to flatten the headsail.")
            .Build();

        // ── 4. Tacking vs Gybing ─────────────────────────────────────
        yield return E("fundamentals", "points-of-sail")
            .Slug("tacking-vs-gybing-explained")
            .Title("Tacking vs Gybing")
            .Subtitle("The mechanics of turning through the wind, and why one is gentle and the other can be violent")
            .Summary("Tacking turns the bow through the wind; the sails pass through a brief luff and cross smoothly. Gybing turns the stern through the wind; the boom swings across under full load and can be dangerous in heavy air. Understanding when each is appropriate — and how to control an accidental gybe — is fundamental boat handling.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(6)
            .Visual(CodexVisualKind.Animation)
            .Tags("maneuvers", "tacking", "gybing", "boat-handling")
            .Prereqs("points-of-sail")
            .Related("apparent-vs-true-wind", "vmg-velocity-made-good", "telltales-and-sail-trim")
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("Start Sailing Right!", "Derrick Fries and Richard Jepsen (US Sailing)", 2019)
            .Body(
@"## Tacking: bow through the wind

A tack turns the bow through the no-go zone. The sequence:

1. The helmsman calls 'Ready about' and the crew prepares the jib sheets.
2. 'Helms alee' (or 'Tacking') — the helm goes to leeward and the bow swings into the wind.
3. As the boat passes through the wind, the sails luff and flap momentarily — they are unloaded and harmless.
4. The jib is released on the old side and sheeted in on the new side.
5. The boat accelerates on the new tack.

Tacking is inherently gentle because the sails depower as the boat passes through the no-go zone. The danger is in **losing momentum** — if the boat is moving too slowly or the seas are steep, it may stall head-to-wind and fall back (called being 'in irons'). To escape irons, back the jib to one side to push the bow off.

## Gybing: stern through the wind

A gybe turns the stern through the wind so the boom crosses from one side to the other while the sails are still loaded. The sequence:

1. 'Prepare to gybe' — crew gets clear of the boom's path.
2. The mainsheet is pulled in to center the boom (this limits the arc of the swing).
3. 'Gybing' — the helm turns the stern through the wind.
4. The wind catches the back of the mainsail and the boom snaps across to the opposite side.
5. The mainsheet is eased on the new side and the jib is switched.

## Why gybing is dangerous

During a tack the sails are briefly depowered. During a gybe **the mainsail is fully powered throughout the maneuver**. In heavy air the boom can cross the cockpit with tremendous force — enough to knock someone overboard or destroy the gooseneck fitting. Boom injuries are one of the most common causes of serious sailing accidents.

## The accidental gybe

An accidental gybe occurs when a boat sailing on a broad reach or run is hit by a wave or a wind shift that pushes the stern through the wind without warning. The boom swings across violently. To prevent accidental gybes:

- Use a **preventer** — a line from the end of the boom to the bow or a midships cleat that stops the boom from crossing.
- Maintain constant awareness of wind angle when sailing deep downwind.
- Assign a crew member to watch the leech of the mainsail — if it starts to curl to windward, a gybe is imminent.

## The chicken gybe

When conditions are too rough for a controlled gybe, the **chicken gybe** (also called a 'tack-around') is the safe alternative: instead of turning the stern 30 degrees through the wind, you turn the bow 330 degrees the other way — effectively tacking rather than gybing to end up on the new course. It costs time and distance but keeps the boom under control.

## When to tack, when to gybe

- Going upwind: you **tack** to change direction. There is no choice.
- Going downwind: you can gybe to change the angle, or you can sail a series of broad reaches and tack-around at each turn.
- In light to moderate air, a controlled gybe is faster and preferable.
- In heavy air (above 20 knots true), especially shorthanded, the chicken gybe is the prudent option.")
            .Build();

        // ── 5. Wind Shear and Gradient ────────────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("wind-shear-and-gradient")
            .Title("Wind Shear and Wind Gradient")
            .Subtitle("Why the wind at the masthead is not the same wind you feel in the cockpit")
            .Summary("Wind speed increases with height above the water because friction slows the lowest layers of air. This vertical gradient means the true wind angle and speed at the top of the mast can differ markedly from those at deck level — creating a twist in the apparent wind that requires twist in the sails to match.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("wind", "physics", "gradient", "shear", "sail-twist")
            .Prereqs("apparent-vs-true-wind")
            .Related("telltales-and-sail-trim", "wind-patterns-local", "reading-the-water")
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Citation("Wind Shear and Gradient Effects on Trim and Strategy", null, null, "https://sailzing.com/wind-shear-and-gradient/")
            .Body(
@"## Gradient: more wind up high

The atmosphere near the surface is a boundary layer. Friction between the moving air and the water (or land) slows the wind at low levels. The result is a **wind gradient**: wind speed increases with altitude. On a sailboat, the masthead might be 15 meters (50 feet) above the water while the cockpit is at 1.5 meters (5 feet). The difference matters.

In stable atmospheric conditions — common when the water is colder than the air, as on spring days — the gradient can be dramatic. A masthead instrument reading 10 knots can correspond to only 4-5 knots at deck level. In unstable conditions (warm water, cool air, gusty weather), vertical mixing reduces the gradient and the wind speed is more uniform with height.

## Shear: different direction up high

Wind **shear** is a change in wind *direction* with altitude. In the Northern Hemisphere, surface friction causes the wind to back (rotate counterclockwise) compared to the gradient wind aloft. The difference is typically 10 to 20 degrees over the height of a mast. This means the true wind angle at the top of the mainsail is wider (further aft) than at the foot.

Combined with the speed gradient, shear means the **apparent wind at the masthead is shifted forward and is stronger** relative to the apparent wind at the boom. The correct response is **sail twist**: the head of the sail should be more open (twisted off) than the foot to match the different apparent wind angles at different heights.

## Practical effects

### Sail trim
- A mainsail with no twist (leech pulled tight by a vang or traveler) will be overtrimmed at the top and stalled at the top telltales, wasting energy as drag.
- Proper twist is set by easing the mainsheet or vang until the top leech telltale streams 50-75% of the time. When it stalls, the sail is too flat at the top; when it always streams, there may be too much twist.

### Upwind strategy
- In a strong gradient (light, stable conditions), the wind at the masthead may come from further aft, making the boat able to point higher than the deck-level wind suggests. Instruments reading masthead wind will show a higher true wind speed and a wider true wind angle than what the lower sails experience.
- In racing, a strong gradient favors taller rigs and rewards staying in phase with the gradient — tacking on headers at deck level may not be optimal if the masthead wind tells a different story.

### Downwind implications
- Downwind, the gradient means less apparent wind at the foot of the spinnaker than at the head. A well-designed asymmetric spinnaker is cut with more luff curve at the top to handle this difference.

## Rules of thumb

- Assume a 10-20% speed increase from cockpit to masthead in moderate, stable conditions.
- Assume a 10-15 degree back (counterclockwise) in direction from masthead to deck in the Northern Hemisphere.
- In gusty, unstable conditions, the gradient flattens and the wind is more uniform — reduce sail twist accordingly.")
            .Build();

        // ── 6. VMG — Velocity Made Good ───────────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("vmg-velocity-made-good")
            .Title("VMG: Velocity Made Good")
            .Subtitle("The number that tells you how fast you are actually getting upwind")
            .Summary("Velocity made good (VMG) is the component of boat speed along the axis of the true wind. Upwind, VMG = boat speed x cos(true wind angle). The optimal VMG is rarely at the tightest pointing angle — sailing slightly freer and faster often produces better upwind progress. Polar diagrams reveal the optimal VMG angle for every wind speed.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("physics", "VMG", "polar-diagram", "racing", "performance")
            .Prereqs("points-of-sail", "apparent-vs-true-wind")
            .Related("hull-speed-formula", "telltales-and-sail-trim", "tacking-vs-gybing-explained")
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Citation("North Sails Sail Trim Guide", "North Sails", 2020)
            .Body(
@"## The formula

VMG measures how fast you are making progress directly toward (or away from) the wind:

**VMG = Boat Speed x cos(TWA)**

where TWA is the true wind angle measured from the bow. At TWA = 0 degrees (head-to-wind), cos = 1 but boat speed is zero — you are in the no-go zone. At TWA = 90 degrees (beam reach), cos = 0 and VMG toward the wind is zero — you are going sideways, not upwind.

The interesting region is between 30 and 55 degrees, where pointing ability and speed trade off.

## The VMG paradox

It seems logical that sailing as close to the wind as possible would maximize upwind progress. But pinching (pointing too high) slows the boat dramatically. A boat pinching at 38 degrees doing 4.5 knots has a VMG of 4.5 x cos(38) = 3.55 knots. The same boat sailing at 45 degrees doing 6.0 knots has a VMG of 6.0 x cos(45) = 4.24 knots. Sailing 7 degrees further off the wind produces **20% more upwind progress**.

The optimal upwind VMG angle is the sweet spot where the product of speed and cosine is maximized. For most modern cruisers in 10-15 knots of wind, this is typically 40-48 degrees of true wind angle.

## Polar diagrams

A **polar diagram** (or polar plot) shows boat speed as a function of true wind angle for several wind speeds. Each curve is a teardrop shape; the boat is fastest on a beam-to-broad reach and slowest dead downwind.

To find optimal VMG, draw a horizontal tangent line that just touches the top of the polar curve. The point of tangency gives the optimal upwind angle and target speed. Similarly, a tangent at the bottom of the curve gives optimal downwind VMG.

Example from a typical 35-foot cruiser-racer in 12 knots true:
- Optimal upwind VMG: 5.2 knots at 42 degrees TWA (boat doing 7.0 knots through the water)
- Optimal downwind VMG: 4.8 knots at 155 degrees TWA (boat doing 6.5 knots)

## Racing applications

In racing, the difference between 95% and 100% VMG over a windward leg is enormous. On a 2-mile windward leg at optimal VMG of 5.0 knots, the beat takes 24 minutes. At 95% VMG (4.75 knots), it takes 25.3 minutes — a gap of 1.3 minutes, which is multiple boat-lengths at the weather mark.

Good racers obsess over **target boat speed** — the speed from the polar diagram at the current true wind speed and optimal angle. Instruments display VMG directly, and the helmsman and trimmer work together to keep the number as close to target as possible.

## Downwind VMG

The same logic applies downwind. Sailing dead downwind (180 degrees) is rarely optimal because boat speed drops significantly. Sailing a series of broad reaches at 140-160 degrees and gybing between them (called **VMG sailing** or **hot angles**) often produces faster downwind progress. This is why ocean racers rarely sail dead downwind in anything but the lightest air.")
            .Build();

        // ── 7. Telltales and Sail Trim ────────────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("telltales-and-sail-trim")
            .Title("Telltales and Sail Trim")
            .Subtitle("The cheapest and most important instruments on any sailboat")
            .Summary("Telltales are short ribbons of yarn or fabric attached to sails that show airflow direction. Luff telltales on the jib indicate whether the sail is overtrimmed, undertrimmed, or correct. Leech telltales on both the jib and mainsail show whether the exit flow is attached or stalled. Learning to read them is the single fastest way to improve your sailing.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("sail-trim", "telltales", "jib", "mainsail", "technique")
            .Prereqs("points-of-sail", "apparent-vs-true-wind")
            .Related("wind-shear-and-gradient", "center-of-effort-and-lateral-resistance", "vmg-velocity-made-good")
            .Citation("Jib and Mainsail Trim: How Telltales Work", "US Sailing", null, "https://www.ussailing.org/news/jib-and-mainsail-trim-how-telltales-work/")
            .Citation("The Art and Science of Sails", "Tom Whidden", 2016)
            .Body(
@"## What telltales are

Telltales are short strips of yarn, ribbon, or lightweight fabric attached to the sail surface. They stream in the direction of local airflow — acting as real-time indicators of whether the wind is flowing smoothly across the sail or separating and turbulating.

They cost essentially nothing. They provide more useful trim information than any electronic instrument. Every sailor should know how to read them.

## Jib luff telltales

The most important telltales on a boat are the **luff telltales** on the jib or genoa. These are placed in pairs — one on the windward side, one on the leeward side — at three heights: lower, middle, and upper third of the luff.

### Reading them

| Windward telltale | Leeward telltale | Diagnosis | Fix |
|---|---|---|---|
| Streaming aft | Streaming aft | Perfect trim | Hold course and trim |
| Lifting / fluttering | Streaming aft | Under-trimmed or pointing too high | Sheet in the jib OR bear away |
| Streaming aft | Fluttering / drooping | Over-trimmed or pointing too low | Ease the jib sheet OR head up |
| Both lifting | Both lifting | Sail is luffing — too close to the wind | Bear away or sheet in significantly |

The key principle: **steer toward the fluttering telltale, or adjust the sheet away from it**. If the windward telltale flutters, either bear away (steer toward it) or sheet in (pull the clew toward it). If the leeward telltale flutters, either head up (steer toward it) or ease the sheet (let the clew move toward it).

## Vertical balance

If the top windward telltale flutters while the bottom ones stream, the top of the jib is undertrimmed relative to the bottom. Move the jib lead **forward** to tighten the leech and apply more tension to the upper sail. If the bottom windward telltale flutters while the top streams, move the lead **aft**.

The goal is to have all three windward telltales break (start to flutter) simultaneously when you slowly luff the boat — this indicates even twist from foot to head.

## Leech telltales

Leech telltales are placed at the trailing edge of the sail, usually at the end of each batten pocket on the mainsail and at 2-3 heights on the jib leech. They indicate whether the air exiting the sail is flowing smoothly or is being deflected too sharply.

A streaming leech telltale means the airflow is clean. A stalled (hidden behind the sail) leech telltale means the sail is trimmed too tight at that height, creating excessive drag without additional lift.

On the mainsail, the **top leech telltale** is the primary guide for mainsheet and vang tension. It should stream about 50-80% of the time. If it never stalls, the main has too much twist. If it always stalls, the leech is too tight.

## Shroud telltales

Short lengths of yarn tied to the shrouds at head height show the apparent wind direction at the cockpit. They are less precise than a masthead wind indicator but are visible without looking up — useful for the helmsman to get a quick sense of wind angle.

## Common mistakes

- Ignoring the telltales and sailing by 'feel' alone. Feel develops over years; telltales give immediate feedback.
- Placing telltales too far aft on the jib — they should be within 6-12 inches of the luff.
- Trimming for the middle telltales and ignoring the top and bottom — jib lead position matters.")
            .Build();

        // ── 8. Heeling Force and Leeway ───────────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("heeling-force-and-leeway")
            .Title("Heeling Force and Leeway")
            .Subtitle("How much your boat slides sideways, and what to do about it")
            .Summary("When the wind generates lift on the sails, the sideways component produces both heel (rotation) and leeway (sideways drift). Leeway varies from 3-5 degrees on a well-sailed modern fin-keeler close-hauled in moderate conditions to 12+ degrees on a shallow-draft boat in heavy air. Accounting for leeway is essential for accurate navigation and efficient upwind sailing.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("physics", "leeway", "heel", "keel", "navigation")
            .Prereqs("sail-force-basics", "points-of-sail")
            .Related("center-of-effort-and-lateral-resistance", "righting-moment-and-stability", "dead-reckoning-method")
            .Anchors("keel:fin", "keel:full", "keel:wing")
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("Principles of Yacht Design", "Lars Larsson and Rolf Eliasson", 2014)
            .Body(
@"## Heel and leeway are siblings

When wind fills the sails, the aerodynamic force has a forward component (drive) and a sideways component. The sideways component does two things:

1. **Heels the boat** — tilts it to leeward.
2. **Pushes it sideways through the water** — this sideways motion is **leeway**.

The keel resists both: its ballast creates a righting moment against heel, and its lateral area creates hydrodynamic lift against leeway. But no keel is perfect, so every boat makes some leeway — the bow points in one direction, but the boat actually tracks a few degrees to leeward of that.

## How much leeway?

Leeway angle is the difference between the heading (where the bow points) and the course made good (the actual track through the water). Typical values:

| Condition | Modern fin keel | Full keel | Bilge keel / centerboard up |
|---|---|---|---|
| Close-hauled, 10 kn | 3-5 degrees | 5-8 degrees | 8-15 degrees |
| Beam reach | 1-2 degrees | 2-3 degrees | 3-5 degrees |
| Heavy air, reefed | 5-8 degrees | 8-12 degrees | 12+ degrees |

Several factors increase leeway:
- **More heel** — an excessively heeled boat presents less effective keel area. Past about 25 degrees of heel, leeway increases rapidly.
- **More wind, same sail area** — higher side force with the same keel.
- **Waves** — breaking waves push the boat sideways.
- **Shallow draft** — less lateral area to resist.

## Measuring leeway

On modern boats with GPS, compare your COG (course over ground) with your heading. The difference is leeway plus any current set. If there is no current, the difference *is* your leeway.

Older methods include watching the wake — if it curves to windward rather than streaming straight aft, you are making significant leeway. Some instruments estimate leeway from heel angle using a calibrated formula.

## Correcting for leeway

When plotting a course on a chart, leeway must be subtracted from your heading to get your true course through the water. If your heading is 270 degrees and you are making 5 degrees of leeway to leeward (south), your actual track is 275 degrees if the wind is from the north. Always apply leeway toward the leeward side.

When navigating upwind near hazards, leeway is critical — it means the boat is not going where the bow is pointing. A 5-degree leeway error over a 10-mile leg puts you almost a mile off course to leeward.

## Reducing leeway

- **Reduce heel** — reef early, use the traveler, move crew to windward. A flatter boat presents maximum effective keel area.
- **Keep the boat moving** — keel lift is proportional to the square of boat speed. A slow, stalled boat makes much more leeway than a fast one.
- **Avoid pinching** — sailing too high into the wind slows the boat and increases leeway even as the heading looks good. Watch VMG, not just compass heading.")
            .Build();

        // ── 9. Reading the Water ──────────────────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("reading-the-water")
            .Title("Reading the Water")
            .Subtitle("How to see the wind before it arrives")
            .Summary("An experienced sailor constantly scans the water surface for clues about wind speed and direction. Dark patches are gusts; glossy patches are lulls. Ripple patterns show wind direction. Cat's paws reveal thermals. Lines of disturbed water mark wind shifts. This visual literacy is one of the most valuable skills in sailing.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(5)
            .Visual(CodexVisualKind.Text)
            .Tags("wind", "observation", "technique", "racing")
            .Prereqs("points-of-sail")
            .Related("wind-patterns-local", "wind-shear-and-gradient", "telltales-and-sail-trim")
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Citation("Sail Trim and Rig Tuning", "Bill Gladstone", 2005)
            .Body(
@"## What the water tells you

The surface of the water is a real-time wind map. Wind over smooth water creates ripples; stronger wind creates larger ripples; no wind leaves a glassy, mirror-like surface. By learning to read these textures, a sailor can see gusts, lulls, and shifts before they arrive — giving seconds to minutes of advance warning.

## Dark patches: gusts

A gust appears on the water as a **dark patch** — an area of rougher, steeper ripples that scatter light differently than the surrounding surface. The darker and more sharply defined the patch, the stronger the gust. In moderate conditions, a dark line advancing across the water typically represents a 3-8 knot increase in wind speed.

When you see a dark patch approaching:
- Prepare to ease the mainsheet or luff slightly to absorb the gust.
- If racing, set up to use the gust for acceleration — bear away slightly as it hits to keep the apparent wind angle constant and convert the energy into speed.

## Glossy patches: lulls

A lull appears as a **smooth, lighter patch** — a reduction in ripples. Glassy water means very little wind. When you see gloss ahead, prepare for a slowdown and adjust trim for light air.

## Ripple direction: wind direction

The wind blows roughly perpendicular to the ripple crests. On a calm day with a steady breeze, the ripple lines are remarkably uniform and clearly indicate wind direction from a distance. When ripples suddenly change orientation, a **wind shift** is arriving.

## Cat's paws

A **cat's paw** is a small, isolated patch of ripples on otherwise calm water. It marks a localized puff of wind — often a thermal bubble rising off warm land nearby. Cat's paws are especially common in light, variable conditions near shore and can guide a sailor to patches of usable breeze.

## Lines on the water

A sharp line where the water texture changes — smooth on one side, ruffled on the other — marks a **wind line**. This is the leading edge of a different air mass. Wind lines often indicate a significant shift in direction or speed, and sailing toward a wind line in light air can be the difference between moving and drifting.

## What to look for, and how far

The scan radius depends on conditions:
- **Racing in a dinghy**: 200-500 meters — that is how much time you have to react.
- **Racing in a keelboat**: 500-1000 meters — larger, slower reactions.
- **Cruising**: scan to the horizon in unstable or squally conditions; watch for the dark lines of approaching squalls.

## Developing the skill

Reading the water is a visual habit that improves with practice. Spend time on the water deliberately looking at the surface:
- Compare what you see with what you feel 30 seconds later.
- Note how dark patches correlate with instrument readings.
- Learn to distinguish wind-driven ripples from current-driven ripples (current ripples are more uniform and persist when the wind drops).")
            .Build();

        // ── 10. Wind Patterns: Local Effects ──────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("wind-patterns-local")
            .Title("Local Wind Patterns")
            .Subtitle("Sea breezes, thermals, land effects, and the gusts that come from nowhere")
            .Summary("Coastal sailing is dominated by local wind effects that override the synoptic forecast. Sea breezes build predictably through the afternoon. Land masses block, channel, and accelerate the wind. Hills create thermal updrafts. Gaps between headlands create venturi effects. Understanding these patterns is as important as checking the weather.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Map)
            .Tags("wind", "weather", "sea-breeze", "thermal", "coastal")
            .Prereqs("apparent-vs-true-wind")
            .Related("reading-the-water", "wind-shear-and-gradient", "tides-and-currents")
            .Citation("Weather at Sea", "David Houghton", 2005)
            .Citation("The Sea Breeze", "NOAA", null, "https://www.noaa.gov/jetstream/ocean/sea-breeze")
            .Body(
@"## The sea breeze

The most predictable and important local wind effect for coastal sailors is the **sea breeze** — a thermal wind caused by differential heating between land and water.

### How it forms
Land heats faster than water during the day. The air over the land warms, rises, and creates a low-pressure zone. Cooler, denser air over the water flows in to replace it, creating an onshore breeze. By late morning, the sea breeze typically begins. It peaks in the early-to-mid afternoon (1400-1600 local time) and dies at sunset.

### Characteristics
- Direction: roughly perpendicular to the coastline, blowing from sea to land.
- Strength: 8-15 knots on a typical summer day, sometimes as strong as 20 knots on coasts with a hot interior (e.g., the California coast, the Aegean, the coast of Turkey).
- Depth: the sea breeze layer is typically 500-1500 meters deep; above that, a return flow moves back out to sea.
- Reach: the sea breeze front can extend 10-30 miles offshore, depending on conditions.

### Interaction with the gradient wind
When the prevailing (synoptic) wind is already onshore, the sea breeze reinforces it — conditions build through the afternoon. When the prevailing wind is offshore, the sea breeze fights it. In the morning the offshore wind dominates; by midday a calm zone develops; by afternoon the sea breeze may win and the wind switches 180 degrees. This shift catches many coastal sailors off guard.

## The land breeze

At night the process reverses. Land cools faster than water, creating a high-pressure zone over land and a gentle offshore breeze. Land breezes are usually lighter than sea breezes (3-8 knots) and are strongest near dawn. Anchorages that are sheltered from the afternoon sea breeze may be exposed to the night land breeze.

## Land effects on wind

### Wind shadow
A landmass directly upwind creates a **wind shadow** extending downwind. The shadow extends roughly 7-10 times the height of the obstruction. A 100-foot bluff creates dead air for 700-1000 feet to leeward.

### Acceleration zones
When wind is funneled through a gap between two land masses — a harbor entrance, a strait, a gap between islands — it accelerates. Venturi effects can double the wind speed. The Strait of Gibraltar, the Dardanelles, and the gaps between Caribbean islands are famous for violent acceleration zones.

### Corner effects
Wind bending around a headland or cape accelerates and shifts. The Cape of Storms (Cape of Good Hope) and Point Conception on the California coast are classic examples. Rounding a headland, expect the wind to increase 30-50% and shift to follow the coast.

## Thermals and convective gusts

On warm days, the sun heats dark surfaces (parking lots, rock faces, plowed fields) that generate rising columns of warm air — thermals. As the warm air rises, surrounding cooler air rushes in to replace it, creating localized gusts that can be 5-10 knots stronger than the ambient breeze. Thermals are the engine behind cat's paws on the water.

## Squalls

A squall is a localized, sudden increase in wind speed, often associated with a cumulus cloud or a line of convective activity. The leading edge of a squall can bring gusts 20-30 knots above the ambient wind, along with a sharp shift in direction. The visual cue is a dark curtain of rain beneath a towering cloud. When you see one approaching, reef early and prepare for a 30-90 degree wind shift.")
            .Build();

        // ── 11. Boat Speed vs Wind Speed ──────────────────────────────
        yield return E("fundamentals", "wind-and-physics")
            .Slug("boat-speed-vs-wind-speed")
            .Title("Boat Speed vs Wind Speed")
            .Subtitle("How fast can a sailboat go relative to the wind?")
            .Summary("Most cruising sailboats achieve 50-75% of true wind speed on their fastest point of sail. Racing dinghies and skiffs can match or exceed true wind speed. Modern foiling boats routinely sail at 2-3 times the wind speed by generating their own apparent wind. The relationship between boat speed and wind speed depends on drag, sail efficiency, and the physics of apparent wind.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("physics", "performance", "speed", "foiling", "apparent-wind")
            .Prereqs("apparent-vs-true-wind", "sail-force-basics")
            .Related("hull-speed-formula", "vmg-velocity-made-good")
            .Citation("High Performance Sailing", "Frank Bethwaite", 2008)
            .Body(
@"## The spectrum of speed

Not all sailboats are created equal. The ratio of boat speed to true wind speed — sometimes called the **speed ratio** — varies enormously across boat types:

| Boat type | Typical speed ratio | Example |
|---|---|---|
| Heavy cruiser (D/L 300+) | 0.4-0.6 | Island Packet 37 doing 6 kn in 12 kn TWS |
| Performance cruiser (D/L 150-250) | 0.6-0.8 | J/109 doing 7.5 kn in 12 kn TWS |
| Racing dinghy | 0.8-1.2 | Laser doing 10 kn in 12 kn TWS (planing) |
| Sport catamaran | 1.0-1.8 | Hobie 16 doing 15 kn in 12 kn TWS |
| Foiling moth | 2.0-3.0 | International Moth at 25 kn in 10 kn TWS |
| AC75 (America's Cup) | 2.5-4.0 | Doing 40+ kn in 12 kn TWS |

## Why most boats are slow

Three forms of drag limit a displacement boat:

1. **Wave-making drag** — the energy lost creating the bow wave. This is the primary limiter and is the origin of hull speed.
2. **Skin friction** — water sliding along the hull surface. Proportional to wetted area and speed squared.
3. **Form drag** — pressure differences caused by the hull's shape pushing through the water.

For a typical 35-foot cruiser, wave-making drag at hull speed consumes about 60% of the sail's drive force. There is simply not enough power available from the sails to overcome it.

## When you can exceed wind speed

A sailboat can exceed true wind speed when the **apparent wind generation cycle** kicks in:

1. The boat accelerates to a significant fraction of the wind speed.
2. The apparent wind shifts forward and increases in strength.
3. The sails, now experiencing a stronger and more forward apparent wind, generate more drive.
4. The boat accelerates further, which shifts the apparent wind even more forward, generating more drive.

This positive feedback loop is what makes foiling boats, iceboats, and fast multihulls so extraordinarily fast. The limiting factor becomes drag — once the boat is foiling and wave-making drag drops to near zero, the only limits are aerodynamic drag and the structural limits of the rig.

An AC75 America's Cup foiling monohull in 12 knots of true wind can sail at over 40 knots — more than three times the wind speed — because it generates its own apparent wind of 45+ knots and sails in a permanent close-hauled mode relative to that apparent wind, even while tracking downwind over the ground.

## The cruiser's reality

For sailors shopping for boats on this marketplace, the practical takeaway is:

- A heavy, safe offshore cruiser will average 60% of the wind speed. In 15 knots of breeze, expect 6-8 knots of boat speed.
- A modern performance cruiser will average 70-80%. Same 15 knots might yield 8-10 knots of boat speed.
- The fastest point of sail for either boat is a beam-to-broad reach, where the sails generate maximum drive and the apparent wind is favorable.
- Going dead downwind, speed drops to 40-50% of true wind for most boats, which is why VMG sailing (broad reaching and gybing) is faster than running.")
            .Build();

        // ═══════════════════════════════════════════════════════════════
        //  NAVIGATION  (11 entries)
        // ═══════════════════════════════════════════════════════════════

        // ── 12. Coastal Piloting Basics ───────────────────────────────
        yield return E("navigation", "charts-and-piloting")
            .Slug("coastal-piloting-basics")
            .Title("Coastal Piloting Basics")
            .Subtitle("Fixes, bearings, and the art of knowing where you are without electronics")
            .Summary("Coastal piloting is the practice of determining your position using visible landmarks, compass bearings, and a paper chart. Methods include the two-bearing fix, three-bearing fix, transit lines, running fixes, and doubling the angle on the bow. These techniques remain essential because GPS can fail, and the skills develop spatial awareness that makes GPS more useful.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "piloting", "bearings", "fix", "chart")
            .Prereqs("reading-a-chart")
            .Related("dead-reckoning-method", "magnetic-variation-and-deviation", "plotting-and-the-chart-table")
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2017)
            .Body(
@"## Why piloting still matters

GPS is reliable 99.9% of the time. But coastal piloting is the 0.1% insurance — and more importantly, the process of plotting bearings on a chart builds a mental model of your surroundings that makes you a more situationally aware navigator at all times.

## The bearing

A **bearing** is the direction from your boat to a landmark, measured in degrees from north. Take a bearing using a hand-bearing compass (held to your eye) or by sighting over the ship's compass. Correct for deviation and variation (see the CADET mnemonic) to convert to a true bearing.

A single bearing gives you a **line of position (LOP)** — you are somewhere on that line. Two LOPs from different objects intersect at a point: your fix.

## The two-bearing fix

Take bearings on two identifiable charted objects simultaneously (or as close to simultaneously as possible). Plot the LOPs on the chart. Where they cross is your position. The fix is most accurate when the two objects are about 90 degrees apart — closer together and the intersection becomes ambiguous; further apart and small errors in each bearing produce large position errors.

## The three-bearing fix

Three bearings on three different objects give three LOPs. They will rarely intersect at a single point — instead they form a small triangle called the **cocked hat**. Your true position is somewhere within the triangle, so the smaller the triangle, the better the fix. If one side of the cocked hat is closer to a danger (rocks, shoals), assume your position is on that side.

## Transit lines (ranges)

A **transit** (called a **range** in the US) occurs when two charted objects are aligned — for example, a church steeple directly behind a harbor entrance light. This alignment gives an extremely precise LOP because no compass is needed and the line is defined by geometry. Many harbor entrances have official range markers: two lights or daymarks set one behind the other. When the marks are aligned, you are on the safe channel centerline.

## Running fix

When only one landmark is visible, take a bearing, sail a known course and distance, then take a second bearing on the same object. Advance the first LOP by your course and distance and intersect it with the second LOP. This is a **running fix**. It is less accurate than a simultaneous fix because errors in your dead-reckoned course and speed affect the result.

## Doubling the angle on the bow

A special case of the running fix: note the relative bearing of a landmark (say, 30 degrees off the bow). Sail on a steady course until the relative bearing doubles (60 degrees off the bow). The distance from the landmark at that second bearing equals the distance you sailed between bearings — because you have created an isosceles triangle.

The most common version is the **four-point fix** or **bow-and-beam** method: take the first bearing when the object is 45 degrees off the bow, and the second when it is 90 degrees off the bow (abeam). The distance sailed between bearings equals your distance off the object when it is abeam.

## Clearing bearings

A **clearing bearing** is a pre-plotted bearing line that keeps you clear of a danger. Before entering a tricky passage, draw a bearing on the chart that separates safe water from the hazard. As you transit, take bearings on the reference object — as long as the bearing stays on the safe side of the clearing line, you are clear.

## Accuracy

Bearing accuracy with a hand-bearing compass is typically +/- 2 degrees. At 2 miles, a 2-degree error puts you about 370 feet off — acceptable for most coastal work. At 10 miles, the error grows to 1,850 feet. Always use the closest objects available and take bearings on objects roughly 60-120 degrees apart.")
            .Build();

        // ── 13. Dead Reckoning ────────────────────────────────────────
        yield return E("navigation", "charts-and-piloting")
            .Slug("dead-reckoning-method")
            .Title("The Dead Reckoning Method")
            .Subtitle("How to plot your position when you cannot see anything")
            .Summary("Dead reckoning (DR) is navigation by extrapolating position from a known starting point using course, speed, and elapsed time. It is the backbone of all navigation — every GPS fix is essentially correcting a dead reckoning plot. Understanding DR, including how to account for current set and drift, makes every other navigation technique more reliable.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "dead-reckoning", "plotting", "course", "speed")
            .Prereqs("reading-a-chart")
            .Related("coastal-piloting-basics", "magnetic-variation-and-deviation", "tides-and-currents")
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2017)
            .Body(
@"## The principle

Dead reckoning (often abbreviated **DR**) starts from a known position — a fix — and projects forward using three inputs:

1. **Course steered** — the compass heading, corrected for variation and deviation to get a true course.
2. **Speed through the water** — from the knotmeter or estimated from the engine RPM / sail conditions.
3. **Elapsed time** — how long you have been on that course and speed.

Distance = Speed x Time. Plot the distance along the course from the last known position, and that is your **DR position**.

## The DR plot

By convention, DR positions are marked on the chart with a small circle and cross at the fix, and half-circles along the track at regular intervals (typically every hour, or at every course change). The track is labeled with the course (C 270 T) above the line and the speed (S 5.5) below.

Every time you change course, change speed, or obtain a new fix, you update the DR plot from the most recent fix.

## Accounting for current: the EP

A DR position ignores the effect of current. To account for current, apply the **set** (direction the current flows toward) and **drift** (speed of the current in knots) as a vector from the DR position. The resulting position is the **estimated position (EP)**, marked on the chart with a small triangle.

Example: your DR position after one hour is 1 mile north of the fix, based on a course of 000 degrees at 6 knots. But the current is setting 090 degrees (east) at 1.5 knots. Your EP is 1 mile north *and* 1.5 miles east of the fix.

## Sources of error

DR accuracy degrades with time because errors accumulate:

- **Compass error** — uncorrected deviation or poorly swung compass.
- **Leeway** — the boat is not tracking where it is heading (see the leeway entry).
- **Log error** — knotmeters can over-read or under-read depending on marine growth, current, and calibration.
- **Current estimation** — if your set and drift assumptions are wrong, the EP drifts with them.
- **Helmsman error** — few boats hold a course precisely; a 5-degree average wandering adds up.

A good DR plot is accurate to about 5-10% of the distance run. After 50 miles, your DR position may be 2.5-5 miles from your actual position. This is why you need regular fixes.

## When DR matters most

- **Fog**: you cannot see landmarks. DR is your only track between GPS fixes — and if the GPS fails, it is your only track period.
- **Offshore**: no landmarks in sight for days. Before GPS, ocean navigators relied on DR between celestial observations, which might be days apart in overcast weather.
- **GPS failure**: even a brief outage requires DR to fill the gap.

## Modern relevance

Every chartplotter is running a dead reckoning calculation between GPS updates (typically once per second). When you see the boat icon move smoothly on the screen, that is DR in action — the software is extrapolating between fixes. Understanding DR gives you the ability to do mentally what the computer does automatically, which is the definition of navigational self-sufficiency.")
            .Build();

        // ── 14. Magnetic Variation and Deviation ──────────────────────
        yield return E("navigation", "charts-and-piloting")
            .Slug("magnetic-variation-and-deviation")
            .Title("Magnetic Variation and Deviation")
            .Subtitle("Converting between true, magnetic, and compass bearings")
            .Summary("A magnetic compass does not point to true north — it points to magnetic north, offset by variation, and further offset by the boat's own magnetic field (deviation). The CADET mnemonic (Compass ADd East for True) keeps conversions straight. Variation is printed on every chart; deviation must be measured for your specific boat.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "compass", "variation", "deviation", "CADET")
            .Prereqs("reading-a-chart")
            .Related("coastal-piloting-basics", "dead-reckoning-method", "plotting-and-the-chart-table")
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2017)
            .Body(
@"## Three norths

Every navigator must keep three versions of north straight:

1. **True north** — the geographic North Pole. All charts are oriented to true north. All plotted courses and bearings on a chart are true.
2. **Magnetic north** — where the compass needle points in the absence of local magnetic interference. As of 2025, magnetic north is in the Canadian Arctic, about 500 km from the geographic pole, and it moves several tens of kilometers per year.
3. **Compass north** — where *your specific compass* points on *your specific boat*. It differs from magnetic north because of iron, steel, electrical wires, speakers, and electronics near the compass.

## Variation

**Variation** (also called magnetic declination) is the angular difference between true north and magnetic north at your location. It changes with location and slowly changes over time.

- In the eastern United States, variation ranges from roughly 7 degrees West (Florida) to 17 degrees West (Maine), with magnetic north west of true north.
- In the western United States, variation ranges from about 8 degrees East (Texas) to 17 degrees East (Washington state).
- The agonic line (zero variation) currently runs roughly from the western Great Lakes down through the Mississippi Valley — Illinois, Kentucky, Tennessee, Georgia — and into the Gulf of Mexico.
- In the UK, variation is currently near zero and shifting from westerly toward easterly.
- Near the magnetic poles, variation can exceed 30 degrees.

Every nautical chart prints the local variation in the compass rose, along with the annual rate of change. For example: 'Var 14 degrees 30 minutes W (2020), annual decrease 8 minutes.' To use this in 2025, subtract 5 x 8 minutes = 40 minutes, giving about 13 degrees 50 minutes W.

## Deviation

**Deviation** is the error in your compass caused by magnetic fields *on your boat* — the engine block, electrical wiring, stereo speakers, tools stored near the compass, even your phone in your pocket. Deviation changes with the boat's heading: the engine might pull the compass east when heading north but west when heading south.

To measure deviation, you **swing the compass**: motor the boat on known headings (using a transit or GPS) and record the compass reading on each heading. The difference between the known magnetic heading and the compass reading is deviation for that heading. Record it on a **deviation card** (or swing card) posted near the compass.

## The CADET mnemonic

**C**ompass **A**d**D** **E**ast for **T**rue.

When converting from compass to true, add easterly errors:

**Compass + Deviation = Magnetic**
**Magnetic + Variation = True**

If deviation is 3 degrees East and variation is 14 degrees West:
- Compass: 270 degrees
- + Deviation (+3E): Magnetic = 273 degrees
- + Variation (-14W): True = 259 degrees

Going the other way (True to Compass), reverse the signs: subtract easterly, add westerly.

Some sailors use the alternative mnemonic: **T**rue **V**irgins **M**ake **D**ull **C**ompanions (True, Variation, Magnetic, Deviation, Compass) — work left to right adding westerly errors, or right to left adding easterly.

## Practical advice

- Check your deviation card every season. Moving the chart plotter, installing new speakers, or adding an instrument pod can change deviation significantly.
- On steel and aluminum boats, deviation can be extreme — 20-30 degrees — and professional compass adjustment (with compensating magnets) is essential.
- GPS heading (COG) is true heading, so if your instruments display GPS heading you do not need to apply variation or deviation. But your steering compass still needs correction.
- When plotting bearings taken with a hand-bearing compass, apply deviation for the hand-bearing compass (which may differ from the steering compass deviation), then variation.")
            .Build();

        // ── 15. Celestial Navigation Intro ────────────────────────────
        yield return E("navigation", "celestial")
            .Slug("celestial-navigation-intro")
            .Title("Celestial Navigation: An Introduction")
            .Subtitle("Finding your position from the sun, stars, and a sextant")
            .Summary("Celestial navigation determines position by measuring the angular height of celestial bodies above the horizon with a sextant, recording the exact time, and working through sight reduction tables or formulas. The noon sight for latitude is the simplest method. Celestial navigation is the ultimate backup and remains a requirement for professional mariners.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(10)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "celestial", "sextant", "noon-sight", "stars")
            .Prereqs("reading-a-chart", "dead-reckoning-method")
            .Related("magnetic-variation-and-deviation", "coastal-piloting-basics")
            .Citation("Celestial Navigation: A Complete Home Study Course", "David Burch", 2015)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2017)
            .Citation("The Nautical Almanac", "HM Nautical Almanac Office / US Naval Observatory", 2025)
            .Body(
@"## Why learn celestial in the GPS age?

Three reasons. First, it is the only positioning system that requires no external infrastructure — no satellites, no signals, no batteries. A sextant, an accurate watch, an almanac, and sight reduction tables are self-contained and failure-proof. Second, the International Convention on Standards of Training, Certification and Watchkeeping (STCW) still requires celestial competence for professional deck officers. Third, there is deep satisfaction in finding your position from the sky — it connects you to 500 years of navigation history.

## The core concept

Every celestial body — the sun, moon, planets, and navigation stars — is directly overhead some point on Earth at every moment. That point is the body's **geographical position (GP)**. If you measure the body's altitude (angle above the horizon) from your location, you know your distance from the GP. Your position lies on a circle centered on the GP with a radius equal to your zenith distance (90 degrees minus the observed altitude).

One observation gives a circle. Two observations on different bodies give two circles that intersect at two points. A third observation (or a DR position) resolves which intersection is correct.

## The sextant

A sextant measures the angle between the horizon and a celestial body to an accuracy of about 0.2 minutes of arc (roughly 0.2 nautical miles). The basic technique: hold the sextant vertically, sight the horizon through the clear half of the horizon mirror, then adjust the index arm until the celestial body (reflected in the silvered half) appears to sit exactly on the horizon. Read the angle from the arc and vernier scale.

## The noon sight

The simplest celestial observation is the **noon sight** for latitude. At local noon, the sun crosses your meridian (reaches its highest point). Measure the sun's maximum altitude, correct for index error, dip, and refraction, then calculate:

**Latitude = 90 degrees - Observed Altitude + Declination**

(with sign adjustments depending on whether you are in the same hemisphere as the sun or opposite).

The sun's declination — its latitude on earth — is tabulated in the Nautical Almanac for every hour of every day. A noon sight with a good horizon can fix your latitude to within 1-2 nautical miles.

## Sight reduction: the full method

For any body at any time (not just the sun at noon), the process is:

1. **Observe** the body's altitude with the sextant. Note the exact time (UTC) from a chronometer or GPS-synced watch.
2. **Correct** the observed altitude for index error, dip (height of eye), refraction, semi-diameter (for the sun and moon), and parallax (for the moon).
3. **Look up** the body's Greenwich Hour Angle (GHA) and Declination from the Nautical Almanac for that time.
4. **Assume** a convenient position near your DR (the assumed position, AP).
5. **Calculate** (using sight reduction tables like HO-249 or HO-229, or the direct computation formula) the altitude and azimuth the body *would* have from the AP.
6. **Compare** the observed altitude with the calculated altitude. The difference (the **intercept**) tells you how far toward or away from the body you are from the AP.
7. **Plot** a line of position perpendicular to the azimuth at the intercept distance from the AP.

Two or more LOPs from different bodies intersect at your fix.

## What you need

- A sextant (a good used metal sextant costs $300-800; a Davis Mark 15 plastic sextant costs about $30 and is adequate for learning).
- An accurate timepiece (a quartz watch checked against GPS time is fine).
- A current Nautical Almanac (published annually by HMSO and the US Naval Observatory).
- Sight reduction tables (HO-249 Volumes 1-3, or a scientific calculator with the cosine formula).
- A universal plotting sheet.

## Accuracy expectations

A practiced navigator can achieve fixes within 1-3 nautical miles — not as precise as GPS but more than adequate for ocean navigation where the nearest hazard may be 50+ miles away.")
            .Build();

        // ── 16. GPS, AIS, Radar, ECDIS ───────────────────────────────
        yield return E("navigation", "electronics")
            .Slug("gps-ais-radar-ecdis-overview")
            .Title("GPS, AIS, Radar, and ECDIS")
            .Subtitle("What each electronic navigation tool does, what it does not, and why they are not substitutes for seamanship")
            .Summary("Modern sailboats carry GPS for position, AIS for traffic awareness, radar for collision avoidance in restricted visibility, and ECDIS (or chartplotters) for electronic charting. Each system has blind spots. GPS does not see other boats. AIS does not see kayaks. Radar does not see shallow water. Overreliance on any single system is the modern navigator's greatest hazard.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(8)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "electronics", "GPS", "AIS", "radar", "ECDIS", "chartplotter")
            .Prereqs("reading-a-chart")
            .Related("coastal-piloting-basics", "dead-reckoning-method", "depth-sounders-and-bottom")
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Body(
@"## GPS: where you are

The Global Positioning System provides position accurate to roughly 3-5 meters under normal conditions. It works worldwide, 24/7, in all weather. It is the single most transformative tool in the history of navigation.

### What GPS does well
- Continuous position, course over ground (COG), and speed over ground (SOG).
- Waypoint navigation and route planning.
- Precise time reference (critical for AIS, radar, and celestial calculations).

### What GPS does not do
- It does not tell you about other vessels, hazards, or weather.
- It does not show you the water depth.
- It does not account for the offset between chart datum and reality — charts can be off by 100+ meters in poorly surveyed areas.
- It can be **spoofed** (deliberately fed false signals) or **jammed** (overwhelmed with noise). In 2017, ships in the Black Sea reported GPS positions miles inland.

### The chartplotter fallacy
The biggest risk of GPS is the illusion of precision. A boat icon on a chartplotter screen looks perfectly positioned, but the chart underneath may have been surveyed in the 1800s with lead-line soundings. The GPS is accurate; the chart may not be. Never use GPS to navigate closer to a hazard than you would dare to navigate visually.

## AIS: who is around you

The Automatic Identification System broadcasts vessel identity, position, course, speed, and type via VHF radio. Class A transponders are mandatory on commercial vessels over 300 GT. Class B transponders are common on recreational boats.

### What AIS does well
- Shows other AIS-equipped vessels on your chartplotter with name, heading, speed, and closest point of approach (CPA).
- Works over the horizon (VHF range, typically 20-40 miles depending on antenna height).
- Provides early warning of collision risk — often 20-30 minutes before a visual sighting.

### What AIS does not do
- It does not see vessels without transponders: fishing boats, kayaks, small craft, military vessels, and sailboats without AIS.
- It depends on VHF — range is limited and dead spots exist near hilly coastlines.
- It can have data lag — position updates come every 2-10 seconds for moving vessels, but up to every 3 minutes for vessels at anchor.

## Radar: what is out there in the dark

Marine radar sends microwave pulses and listens for echoes from objects — other boats, land, rain, buoys. It is the primary tool for collision avoidance in fog, rain, and darkness.

### What radar does well
- Detects objects regardless of whether they carry electronics.
- Measures range and bearing to targets accurately.
- MARPA (Mini Automatic Radar Plotting Aid) tracks targets and calculates CPA and time to CPA (TCPA).

### What radar does not do
- Small fiberglass boats, wooden boats, and kayaks produce weak echoes and may not appear.
- Rain clutter and sea clutter can mask real targets.
- Radar requires skill to interpret — a poorly adjusted radar is worse than no radar because it breeds false confidence.

## ECDIS and chartplotters

ECDIS (Electronic Chart Display and Information System) is the professional term; chartplotters are the recreational equivalent. Both display electronic charts overlaid with GPS position, AIS targets, radar, and route information.

### The integration advantage
Modern chartplotters overlay GPS, AIS, and radar on a single screen, giving a comprehensive real-time picture of position, traffic, and hazards. Chart updates can be downloaded, eliminating the need to maintain paper chart corrections.

### The integration risk
A single screen failure takes out position, charts, and traffic awareness simultaneously. Every offshore boat should carry a backup — whether that is a second independent chartplotter, a tablet with offline charts, or the paper charts and piloting skills described in the coastal piloting entry.

## The layered approach

No single system is sufficient. Professional mariners use the **radar-AIS-visual-DR** cycle: radar and AIS provide early warning; visual lookout confirms; DR provides continuity. The recreational equivalent is the same principle scaled down: check the chartplotter, but also look out the window, take a bearing, and note the depth.")
            .Build();

        // ── 17. Tides and Currents ────────────────────────────────────
        yield return E("navigation", "charts-and-piloting")
            .Slug("tides-and-currents")
            .Title("Tides and Currents")
            .Subtitle("Why the water moves, how to predict it, and how it affects your sailing")
            .Summary("Tides are the vertical rise and fall of water caused by gravitational forces from the moon and sun. Tidal currents are the horizontal flow of water that results. Understanding tide tables, current atlases, the Rule of Twelfths, and slack water is essential for coastal navigation, anchoring, and passage timing.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(9)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "tides", "currents", "piloting", "anchoring")
            .Prereqs("reading-a-chart")
            .Related("coastal-piloting-basics", "dead-reckoning-method", "waypoints-and-route-planning")
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Citation("Tidal Current Tables", "NOAA", 2025)
            .Body(
@"## What drives the tides

The moon's gravitational pull creates two bulges of water on opposite sides of the Earth — one facing the moon, one on the far side (due to centrifugal force in the Earth-Moon system). As the Earth rotates through these bulges, the water level rises and falls. The sun contributes a smaller force in the same way.

Most locations experience **semi-diurnal tides**: two highs and two lows per day, roughly 6 hours 12.5 minutes apart (half the lunar day of 24 hours 50 minutes). Some areas (the Gulf of Mexico, parts of Southeast Asia) have **diurnal tides**: one high and one low per day. Mixed tides — two highs and two lows of unequal height — are common on the US West Coast.

## Spring and neap tides

When the sun and moon are aligned (new moon and full moon), their forces add up, producing **spring tides** — the highest highs and the lowest lows. When they are at right angles (first and third quarter), the forces partially cancel, producing **neap tides** — smaller range. The spring-neap cycle is about 14.75 days.

| Tide phase | Moon phase | Range | Current strength |
|---|---|---|---|
| Spring | New or full moon | Largest | Strongest |
| Neap | First or third quarter | Smallest | Weakest |

## Tide tables and predictions

NOAA (in the US), the UK Hydrographic Office (Admiralty Tide Tables), and national hydrographic offices worldwide publish annual tide tables for reference stations. These give predicted times and heights of high and low water. For secondary stations, corrections (time differences and height ratios) are applied to the reference station.

Modern chartplotters display tidal predictions graphically. But the paper tables remain the backup, and understanding how to read them is a core navigation skill.

## The Rule of Twelfths

Between low and high water, the tide does not rise at a constant rate. The **Rule of Twelfths** approximates the rate:

- 1st hour: 1/12 of the range
- 2nd hour: 2/12 of the range
- 3rd hour: 3/12 of the range
- 4th hour: 3/12 of the range
- 5th hour: 2/12 of the range
- 6th hour: 1/12 of the range

The tide rises fastest in the middle two hours (half the total range in 2 hours). This matters when anchoring in areas with large tidal range — you need enough chain for the high-water depth, but you might touch bottom at low water if you anchor too shallow.

## Tidal currents

Tidal currents are the horizontal water movement caused by the tide filling and emptying bays, estuaries, and straits. Current speed is typically strongest mid-tide and weakest at the turn (the **slack water** period between ebb and flood).

Current vectors must be applied to your DR to get an accurate EP. A 2-knot current running against you for 4 hours puts you 8 miles behind your DR plot — farther than you would be from a compass error of several degrees.

### Current atlases
In areas with complex currents (the English Channel, Puget Sound, the Bay of Fundy, San Francisco Bay), current atlases show hourly current direction and speed for each hour relative to high water at a reference station. NOAA publishes tidal current tables with similar data for US waters.

## Practical implications

- **Passage timing**: sailing with the current saves hours; sailing against it is miserable. In the English Channel, a 3-knot spring ebb can make a 6-knot boat go backward over the ground.
- **Anchoring**: account for tidal range when choosing scope. If the depth is 10 feet at low water and the range is 8 feet, your high-water depth is 18 feet.
- **Entering harbors**: many bar entrances are dangerous on an ebb tide when the current opposes incoming swells. Always consult local knowledge.
- **Narrow channels**: currents in narrow channels can exceed 5 knots on spring tides. Time your transit for slack water if possible.")
            .Build();

        // ── 18. Waypoints and Route Planning ──────────────────────────
        yield return E("navigation", "charts-and-piloting")
            .Slug("waypoints-and-route-planning")
            .Title("Waypoints and Route Planning")
            .Subtitle("How to plan a coastal or offshore passage from departure to arrival")
            .Summary("Route planning is the process of selecting waypoints that define a safe track from departure to destination. Good route planning accounts for traffic separation schemes, clearing distances from hazards, tidal gates, weather windows, and fuel or daylight constraints. The difference between a good plan and a bad one is often measured in crew comfort, safety, and hours.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Map)
            .Tags("navigation", "route-planning", "waypoints", "passage", "safety")
            .Prereqs("reading-a-chart")
            .Related("tides-and-currents", "coastal-piloting-basics", "gps-ais-radar-ecdis-overview")
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Body(
@"## The planning process

Route planning is done before you leave the dock, using charts (paper or electronic), tide tables, weather forecasts, and pilot books. The result is a sequence of waypoints that define your intended track.

### Step 1: Study the chart
Examine the entire route on the appropriate-scale chart. Identify:
- Hazards: rocks, shoals, wrecks, restricted areas, military exercise zones.
- Aids to navigation: buoys, lights, beacons that confirm your position en route.
- Traffic separation schemes (TSS): mandatory traffic lanes for commercial shipping.
- Harbors of refuge: ports you can divert to if weather deteriorates.

### Step 2: Choose waypoints
Place waypoints to define a track that:
- Maintains a **safe clearance** from all charted hazards. A minimum of 0.5 nautical miles from rocks and shoals in calm conditions; more in heavy weather.
- Avoids passing through traffic lanes unnecessarily. If crossing a TSS, cross at right angles as required by COLREGS Rule 10.
- Accounts for **turn anticipation** — a sailboat under sail does not turn on a dime. Place waypoints so you begin the turn early enough to avoid overshooting.
- Minimizes distance while remaining safe.

### Step 3: Check the depths
For every leg, verify the minimum charted depth along the track. Apply the tidal prediction for the time you will be there. If you draw 6 feet and the charted depth is 8 feet at low water, you have 2 feet of clearance — acceptable in calm conditions, marginal in any sea state (a boat in waves draws more than its static draft due to pitching).

### Step 4: Note tidal gates
A **tidal gate** is a time-dependent constraint — a bar, narrows, or restricted channel that is only navigable at certain tide states. Build your departure time around the tidal gate, not the other way around.

### Step 5: Calculate distances and times
Sum the distances between waypoints. Estimate speed for each leg (accounting for wind angle, current, and sea state). Calculate arrival time at each waypoint. Look for problems: will you arrive at the harbor entrance in the dark? Will you be crossing a busy shipping lane during rush hour? Adjust departure time or waypoints as needed.

### Step 6: File the plan
Write (or print) a passage plan with waypoints, courses, distances, ETAs, and contingencies. Leave a copy with someone ashore. On offshore passages, this is not optional — it is a critical safety document.

## Common mistakes

- **Waypoint on the hazard**: placing a waypoint directly on a buoy or headland. Your GPS will try to steer you to that exact point, and auto-pilot may drive you onto the rocks. Always offset waypoints to the safe side by at least 200 meters.
- **Straight-line routing**: drawing a single line from A to B that crosses shoals, passes through a military range, or ignores a headland. Always plot the route on a chart first.
- **Ignoring leeway and current**: the planned track is through the water, but the boat moves over the ground. A 2-knot cross-current requires a course adjustment of 15-20 degrees to stay on the planned track.
- **No contingencies**: what if the wind dies, a crew member gets seasick, or a piece of gear fails? Always identify at least one harbor of refuge per day of passage.")
            .Build();

        // ── 19. Pilot Charts and Routing ──────────────────────────────
        yield return E("navigation", "charts-and-piloting")
            .Slug("pilot-charts-and-routing")
            .Title("Pilot Charts and Ocean Routing")
            .Subtitle("How to plan an ocean passage using historical wind and current data")
            .Summary("Pilot charts show historical wind direction and speed, current patterns, storm tracks, and wave heights for each month of the year across every ocean. First developed by Matthew Fontaine Maury of the US Navy in the 1850s, they remain the foundation of ocean passage planning. Jimmy Cornell's World Cruising Routes (1987) and Cornell's Ocean Atlas are the modern cruiser's essential references.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(8)
            .Visual(CodexVisualKind.Map)
            .Tags("navigation", "routing", "pilot-charts", "ocean", "passage-planning")
            .Prereqs("reading-a-chart")
            .Related("waypoints-and-route-planning", "tides-and-currents", "wind-patterns-local")
            .Citation("World Cruising Routes", "Jimmy Cornell", 2021)
            .Citation("Cornell's Ocean Atlas", "Jimmy Cornell and Ivan Cornell", 2023)
            .Citation("The American Practical Navigator (Bowditch)", "Nathaniel Bowditch / NGA", 2017)
            .Body(
@"## What pilot charts show

A pilot chart is a synoptic view of an ocean basin for a specific month. The original US pilot charts (NOAA Pub. 106-109, now maintained by NGA) display:

- **Wind roses**: at each 5-degree lat/lon intersection, a wind rose shows the percentage frequency of wind from each direction and the average force. The length of each arrow indicates frequency; feathers indicate Beaufort force.
- **Ocean currents**: arrows showing predominant current direction and speed.
- **Storm tracks**: historical tracks of tropical storms and hurricanes with frequency data.
- **Wave heights**: average and extreme significant wave heights.
- **Fog and visibility**: frequency of restricted visibility.
- **Magnetic variation**: isogonic lines.

## Matthew Fontaine Maury

The concept of pilot charts was developed by **Lieutenant Matthew Fontaine Maury** of the US Navy in the 1850s. Maury collected thousands of ship's logbooks and extracted wind and current data to create charts that showed the best sailing routes for each month. His work cut passage times dramatically — the average New York-to-San Francisco voyage around Cape Horn dropped from about 183 days to 135 days, a reduction of roughly a quarter. His book, *The Physical Geography of the Sea* (1855), is considered the founding text of modern oceanography.

## How to use them

For an Atlantic crossing in November (the classic trade wind route):

1. Open the November North Atlantic pilot chart.
2. Identify the trade wind belt: steady easterly winds between roughly 10 and 25 degrees North latitude, 15-20 knots.
3. Note the Intertropical Convergence Zone (ITCZ): a band of calms and squalls near 5-10 degrees North. The route must cross this, and the pilot chart shows where it is narrowest.
4. Plot a route that stays in the trade wind belt as long as possible, avoids the ITCZ's widest section, and accounts for the North Equatorial Current (flowing west at 0.5-1.0 knots).

The resulting route is a curve, not a straight line — it bows south to catch the trades, then curves north toward the Caribbean. This adds miles but saves days because the wind is consistently favorable.

## Jimmy Cornell's contributions

Jimmy Cornell sailed over 200,000 miles and used that experience to create the modern bible of ocean routing. His *World Cruising Routes* (first published 1987, now in its 9th edition) catalogs nearly 1,000 sailing routes worldwide with:

- Optimal timing for each route.
- Waypoints for passage planning.
- Current and wind expectations by month.
- Cyclone avoidance strategies.
- Real-world passage reports from cruisers.

*Cornell's Ocean Atlas* (first edition 2011, 3rd edition 2023, co-authored with Ivan Cornell) is an atlas of 69 modern pilot charts covering the most commonly sailed transoceanic routes, based on roughly 25 years of satellite weather observations — a significant improvement over the historical charts, which relied on pre-satellite data.

## Modern routing software

Weather routing software (Expedition, PredictWind, Adrena, Squid) uses current GRIB weather files and a boat's polar diagram to compute the optimal route across an ocean. The software accounts for wind, waves, current, and the boat's performance characteristics to find the fastest or safest path.

But routing software needs a starting framework — the pilot chart. The software optimizes timing within a weather window; the pilot chart tells you which month to leave and which latitude band to target. Experienced ocean sailors use pilot charts for strategic planning (which month, which route) and routing software for tactical execution (which day, which exact track).")
            .Build();

        // ── 20. Lights and Light Characteristics ──────────────────────
        yield return E("navigation", "buoyage")
            .Slug("lights-and-light-characteristics")
            .Title("Lights and Light Characteristics")
            .Subtitle("How to identify navigation lights at night by their flash patterns")
            .Summary("Every charted navigation light has a unique characteristic: a flash pattern, color, and period that identifies it. The abbreviations Fl, Oc, Iso, LFl, Q, VQ, and group patterns like Fl(3) are printed on charts and listed in light lists. Learning to read them turns a confusing scattering of lights on a dark horizon into a precise position fix.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(7)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "lights", "buoyage", "night-sailing", "IALA")
            .Prereqs("reading-a-chart", "iala-buoyage")
            .Related("coastal-piloting-basics", "sound-signals-in-fog")
            .Citation("IALA Recommendation E-110: Rhythmic Characters of Lights", "IALA", 2016)
            .Citation("U.S. Coast Guard Light List", "USCG", 2025)
            .Body(
@"## Light characteristics on the chart

Every navigation light on a nautical chart is annotated with its **character** — the flash pattern that identifies it. The full notation includes the rhythm, color, period (in seconds), height above chart datum (in meters), and nominal range (in nautical miles).

Example: **Fl(2) W 10s 15m 12M**
- Fl(2): Group flashing, 2 flashes per cycle
- W: White
- 10s: Period is 10 seconds (one complete cycle)
- 15m: Light is 15 meters above chart datum
- 12M: Nominal range is 12 nautical miles

## Common rhythm abbreviations

| Abbreviation | Name | Description |
|---|---|---|
| F | Fixed | Continuous steady light — no flash |
| Fl | Flashing | Short flash, long dark interval |
| LFl | Long flashing | Flash lasts 2 seconds or more |
| Q | Quick flashing | 50-79 flashes per minute |
| VQ | Very quick flashing | 80-159 flashes per minute |
| Oc | Occulting | Steady light with short dark intervals (eclipse) |
| Iso | Isophase | Equal periods of light and dark |
| Fl(2), Fl(3) | Group flashing | 2 or 3 flashes in a group, then a long dark interval |
| Oc(2), Oc(3) | Group occulting | 2 or 3 eclipses in a group |

## How to identify a light

When you see a light on the horizon:

1. **Time the period**: count the seconds for one complete cycle (flash to same flash, or dark to same dark).
2. **Count the flashes**: how many flashes per cycle? A group of 3 flashes every 15 seconds is Fl(3) 15s.
3. **Note the color**: white, red, or green. Some lights alternate colors (e.g., AlWR = alternating white and red).
4. **Match to the chart**: find the light on the chart that matches the character, period, and color.

If two lights appear to have similar patterns, the period will distinguish them — chart compilers ensure no two lights in the same area share identical characteristics.

## Sector lights

Some lights show different colors in different directions. A **sector light** might show white over the safe channel, red over a shoal to port, and green over a shoal to starboard. The chart shows the bearing limits of each sector. When you see the light change from white to red, you know you have crossed from safe water into the danger sector.

## Geographic range

The distance at which you can see a light depends on the height of the light, your height of eye, and atmospheric visibility. The **geographic range** (limited by the curvature of the earth) is calculated as:

Range (NM) = 1.17 x sqrt(height of light in feet) + 1.17 x sqrt(height of eye in feet)

A light 100 feet above sea level seen from a cockpit 8 feet above the water has a geographic range of 1.17 x 10 + 1.17 x 2.83 = 11.7 + 3.3 = 15.0 nautical miles. If the nominal range (limited by the light's intensity) is only 12 miles, you will see it at 12 miles in good visibility.

## The light list

The definitive reference for light characteristics in US waters is the **USCG Light List** (7 volumes). Internationally, the **Admiralty List of Lights and Fog Signals** (Admiralty NP74-84) covers the world. These publications list every light with its position, characteristic, height, range, and structure description. Always carry the relevant volume aboard.")
            .Build();

        // ── 21. Sound Signals in Fog ──────────────────────────────────
        yield return E("navigation", "buoyage")
            .Slug("sound-signals-in-fog")
            .Title("Sound Signals in Fog")
            .Subtitle("What to sound, when to sound it, and how to interpret what you hear")
            .Summary("COLREGS Rule 35 prescribes specific sound signals for vessels in restricted visibility. A power vessel making way sounds one prolonged blast every two minutes. A sailing vessel sounds one prolonged blast followed by two short blasts. A vessel at anchor rings a bell rapidly for five seconds every minute. Knowing these patterns can mean the difference between a near-miss and a collision.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Text)
            .Tags("navigation", "fog", "sound-signals", "COLREGS", "safety")
            .Prereqs("colregs-give-way")
            .Related("lights-and-light-characteristics", "gps-ais-radar-ecdis-overview")
            .Citation("International Regulations for Preventing Collisions at Sea (COLREGS) Rule 35", "IMO", 1972)
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Body(
@"## When to sound

Sound signals are required in or near areas of **restricted visibility** — fog, heavy rain, snow, sandstorms, or any condition that limits visual range. The signals are defined by COLREGS Rule 35.

## Blast definitions

- **Short blast**: approximately 1 second.
- **Prolonged blast**: 4 to 6 seconds.

These are sounded on a whistle, horn, or foghorn. Every vessel of 12 meters or more must carry a whistle and a bell. Vessels of 100 meters or more must also carry a gong.

## The signals

### Vessels underway

| Vessel type | Signal | Interval |
|---|---|---|
| Power vessel making way | One prolonged blast | Every 2 minutes |
| Power vessel underway but stopped | Two prolonged blasts (2s gap between) | Every 2 minutes |
| Sailing vessel, vessel not under command, restricted in ability to maneuver, constrained by draft, fishing, towing | One prolonged + two short blasts | Every 2 minutes |

### Vessels at anchor

| Vessel type | Signal | Interval |
|---|---|---|
| Vessel at anchor (under 100m) | Rapid bell ringing for 5 seconds | Every 1 minute |
| Vessel at anchor (100m or more) | Bell forward + gong aft | Every 1 minute |
| Vessel at anchor (optional warning) | One short + one prolonged + one short blast | Supplementary |

A vessel at anchor may also sound three blasts in succession (short-prolonged-short) to warn an approaching vessel of its position.

### Vessel aground
A vessel aground sounds the anchor signal (bell ringing) preceded and followed by three separate, distinct strokes on the bell.

## Interpreting what you hear

In fog, sound behaves unpredictably. It refracts through temperature layers, reflects off cliffs and buildings, and can seem to come from a completely different direction than the source. Rules of thumb:

- **Never trust the apparent direction** of a fog signal absolutely. Use it as an alert, not as a bearing.
- **If you hear a signal**, slow down immediately. Sound travels roughly 1 nautical mile in 5.5 seconds in standard conditions. If the signal gets louder with each repetition, the vessel is closing.
- **Monitor radar and AIS** simultaneously. Sound tells you something is out there; radar and AIS tell you where.
- **Sound your own signal**. Many recreational sailors neglect this. In fog, you are invisible — your horn is your only advertisement.

## Equipment check

Before entering fog:
- Verify your horn works and is easily accessible.
- Start radar (if equipped) and adjust gain for the conditions.
- Post a dedicated lookout.
- Reduce speed to allow time to stop within the visible range.
- Turn on navigation lights (required in restricted visibility, day or night).

## Common mistakes

- Not sounding a signal at all — the most common failure on recreational boats.
- Using the wrong signal — a sailboat should sound one prolonged plus two short, not just one prolonged.
- Sounding too infrequently — the two-minute interval is a maximum, not a minimum.
- Assuming AIS and radar replace sound signals — they do not. COLREGS requires sound signals regardless of electronic equipment carried.")
            .Build();

        // ── 22. Depth Sounders and the Bottom ─────────────────────────
        yield return E("navigation", "electronics")
            .Slug("depth-sounders-and-bottom")
            .Title("Depth Sounders and the Bottom")
            .Subtitle("Reading the depth, reading the bottom, and navigating by contour")
            .Summary("A depth sounder (echo sounder) measures water depth by timing an ultrasonic pulse from a hull-mounted transducer. Beyond simple depth display, the sounder reveals bottom composition, underwater structure, and depth trends that can be used for navigation. Line-of-soundings navigation — matching a series of depth readings to chart contours — is a powerful piloting technique in fog or at night.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(6)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "electronics", "depth", "sounder", "bottom")
            .Prereqs("reading-a-chart")
            .Related("gps-ais-radar-ecdis-overview", "coastal-piloting-basics", "tides-and-currents")
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Body(
@"## How it works

A depth sounder transmits an ultrasonic pulse (typically 50 kHz or 200 kHz) from a transducer mounted in or on the hull. The pulse travels to the bottom, reflects, and returns. The sounder measures the round-trip time and calculates depth using the speed of sound in water (~1,500 m/s or ~4,921 ft/s).

## Transducer placement

The transducer is usually mounted through the hull near the lowest point of the vessel, or on a flat area of the hull bottom. Placement matters:
- Too far forward and it reads depth under the bow, not under the keel.
- Too close to the keel or strut and turbulence creates air bubbles that block the signal.
- Many sailboats mount the transducer just aft of the mast step, slightly to one side of the centerline.

## Reading the display

Modern sounders display depth numerically and graphically. The number tells you the depth below the transducer (or below the waterline, or below the keel — check the offset setting). The graphical display (fish-finder style) shows a scrolling cross-section of the bottom.

### Critical setting: the offset
Your sounder measures depth below the transducer. If the transducer is 1.5 feet below the waterline and your keel extends another 4.5 feet below the transducer, you need to know the depth **below the keel** to avoid grounding. Set the offset to subtract the keel depth, so the display shows clearance under the keel.

## Bottom composition

The sounder's return signal reveals information about the bottom:
- **Hard bottom** (rock, packed sand): strong, sharp echo — a bright, thin line on the display.
- **Soft bottom** (mud, silt): weaker echo — a thicker, fuzzier line.
- **Weed or kelp**: scattered returns above the main bottom echo.

This information matters for anchoring: sand and mud provide good holding; rock and weed do not.

## Line-of-soundings navigation

When visibility is poor and you cannot take visual bearings, you can navigate by **matching a series of depth readings to the chart's depth contours**:

1. Record depth readings at regular intervals (every minute or every tenth of a mile).
2. Note the course and speed.
3. On a piece of tracing paper, mark the depths at the correct spacing (using the chart scale).
4. Slide the tracing paper over the chart along your estimated track until the depth sequence matches the charted contours.

This technique works best where the bottom has distinctive contours — a steep dropoff, a pronounced ridge, or a well-defined channel. It is less useful over a flat, featureless bottom.

## Shallow-water alarms

Every modern sounder has a shallow-water alarm that sounds when depth drops below a preset threshold. Set this at least 3 feet (1 meter) below your keel depth for routine sailing, and increase the margin when entering unfamiliar waters or sailing at night.

## Limitations

- Air bubbles under the hull (from heavy seas or high speed) can block the signal and produce erratic readings or dropouts.
- The sounder reads depth at the transducer location, not ahead of the boat. At 6 knots, you cover 10 feet per second — by the time the display shows a shoal, you may be on it.
- In very deep water (over 300 feet / 100 meters), a 50 kHz transducer may lose the bottom. Offshore boats benefit from a dual-frequency sounder (50/200 kHz).
- The sounder cannot see *ahead*. Forward-looking sonar exists but is rare and expensive on recreational boats.")
            .Build();

        // ── 23. Plotting and the Chart Table ──────────────────────────
        yield return E("navigation", "charts-and-piloting")
            .Slug("plotting-and-the-chart-table")
            .Title("Plotting and the Chart Table")
            .Subtitle("Dividers, parallel rules, pencils, and the lost art of working on paper")
            .Summary("Plotting is the physical act of drawing courses, bearings, and positions on a paper chart. The tools are simple — dividers for measuring distance, parallel rules or a Portland plotter for transferring bearings, and a soft pencil. The chart table is the navigator's workstation below deck. Paper plotting develops an understanding of spatial relationships that no screen can replace.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(5)
            .Visual(CodexVisualKind.Diagram)
            .Tags("navigation", "plotting", "chart-table", "tools", "technique")
            .Prereqs("reading-a-chart")
            .Related("coastal-piloting-basics", "dead-reckoning-method", "magnetic-variation-and-deviation")
            .Citation("Chapman Piloting and Seamanship", "Elbert Maloney (68th edition)", 2013)
            .Citation("The Annapolis Book of Seamanship", "John Rousmaniere", 2014)
            .Body(
@"## The tools

### Dividers
Single-handed dividers (the type you can open and close with one hand) are the primary distance-measuring tool. Spread them between two points on the chart, then transfer to the latitude scale on the side of the chart to read the distance in nautical miles. (Always use the latitude scale, never the longitude scale, because one minute of latitude equals one nautical mile everywhere.)

### Parallel rules
A pair of hinged rulers that 'walk' across the chart. Place one edge on your course line, then walk the rulers to the nearest compass rose. Read the course from the outer ring (true) or the inner ring (magnetic). The Portland plotter (a single transparent ruler with a rotating protractor) is a popular alternative that does not require walking.

### Pencils and erasers
Use a **soft pencil** (2B or softer) — it marks clearly, erases cleanly, and does not damage the chart. Never use pen on a chart. Erase old work regularly to keep the chart legible.

### Chart table
On a cruising boat, the chart table is typically a flat surface with a lifting lid (stowage underneath for folded charts), a chart light (red to preserve night vision), and stowage for dividers, plotters, pencils, the logbook, tide tables, and the almanac. A good chart table is large enough to spread a folded chart and use parallel rules comfortably — at least 24 x 30 inches.

## How to plot a course

1. Identify your departure point and destination on the chart.
2. Draw a straight line (or a series of lines around hazards) with a pencil.
3. Place the parallel rules along the line and walk them to the compass rose.
4. Read the true course from the outer ring.
5. Apply variation (from the compass rose) to get the magnetic course.
6. Apply deviation (from your deviation card) to get the compass course — this is what you steer.
7. Measure the distance with dividers using the latitude scale.
8. Label the course line: course above the line (e.g., C 245 T), speed below the line (S 5.5).

## How to plot a fix

1. Take bearings on two or more objects.
2. Convert each bearing to true (apply deviation and variation).
3. Place the parallel rules on the compass rose at the bearing angle, walk them to the charted object, and draw the LOP through the object.
4. The intersection of two or more LOPs is your fix, marked with a small circle and the time.

## Keeping the log

The **ship's log** (or deck log) is a chronological record of navigation data: time, heading, speed, position, weather, barometric pressure, and any notable events. A logbook entry every hour is standard on a passage. The log is both a safety record (evidence of your track if anything goes wrong) and a navigation tool (the raw data for DR plotting).

## Why bother?

Electronic charts are faster, more convenient, and auto-update your position. But the act of plotting on paper forces you to:
- Think about where you are relative to hazards, instead of zooming in on a pixel.
- Notice depth contours, current arrows, and chart notes that a zoomed-in screen hides.
- Maintain a paper backup that works when the batteries die, the screen cracks, or the chartplotter reboots in the middle of a critical approach.")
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

        // ═══════════════════════════════════════════════════════════════
        //  BOAT ANATOMY — additional terms
        // ═══════════════════════════════════════════════════════════════

        yield return Term("gunwale", "Gunwale", "The upper edge of a boat's side where the hull meets the deck.", pron: "GUN-nel", pillar: "fundamentals");
        yield return Term("toe-rail", "Toe rail", "A low rail along the outer edge of the deck that prevents feet and gear from sliding overboard.", pillar: "fundamentals");
        yield return Term("chainplate", "Chainplate", "A metal fitting bolted to the hull structure to which the shrouds or stays attach.", pillar: "fundamentals");
        yield return Term("pulpit", "Pulpit", "A stainless steel guardrail structure at the bow of the boat.", pillar: "fundamentals");
        yield return Term("pushpit", "Pushpit", "A stainless steel guardrail structure at the stern of the boat.", pillar: "fundamentals");
        yield return Term("stanchion", "Stanchion", "A vertical post supporting the lifelines along the side of the deck.", pillar: "fundamentals");
        yield return Term("lifeline", "Lifeline", "Wire or synthetic line running between stanchions around the deck edge to prevent crew from falling overboard.", pillar: "fundamentals");
        yield return Term("cleat", "Cleat", "A T-shaped or horn-shaped fitting on the deck or dock used to secure a line.", pillar: "fundamentals", linkedEntry: "cleat-hitch");
        yield return Term("winch", "Winch", "A mechanical drum used to haul and tension lines, providing mechanical advantage for sail trim.", pillar: "fundamentals", linkedEntry: "line-handling-basics");
        yield return Term("traveler", "Traveler", "A track mounted athwartships that controls the lateral position of the mainsheet block, adjusting the mainsail's angle of attack.", pillar: "fundamentals", linkedEntry: "sail-trim-upwind", aliases: new[] { "traveller" });
        yield return Term("vang", "Vang", "A line or hydraulic ram running from the boom to the base of the mast that controls boom lift and mainsail leech tension.", pillar: "fundamentals", linkedEntry: "sail-trim-upwind", aliases: new[] { "kicker", "boom vang" });
        yield return Term("cunningham", "Cunningham", "A line attached to a cringle in the luff of the mainsail, used to tension the luff and move the draft forward.", pillar: "fundamentals", linkedEntry: "sail-trim-upwind");
        yield return Term("outhaul", "Outhaul", "A line that tensions the foot of the mainsail by pulling the clew toward the end of the boom.", pillar: "fundamentals", linkedEntry: "sail-trim-upwind");
        yield return Term("downhaul", "Downhaul", "A line used to pull a sail or spar downward, often to tension the luff of a headsail.", pillar: "fundamentals");
        yield return Term("topping-lift", "Topping lift", "A line from the masthead to the end of the boom that supports the boom when the mainsail is lowered.", pillar: "fundamentals");
        yield return Term("preventer", "Preventer", "A line rigged from the boom to the bow or a midships cleat to prevent an accidental gybe.", pillar: "fundamentals", linkedEntry: "tacking-vs-gybing-explained");
        yield return Term("jackline", "Jackline", "A strong webbing or wire running fore-and-aft on deck to which crew attach their safety tethers.", pillar: "fundamentals", linkedEntry: "harnesses-and-tethers", aliases: new[] { "jackstay" });
        yield return Term("fairlead", "Fairlead", "A fitting that guides a line in a desired direction, reducing chafe and friction.", pillar: "fundamentals");
        yield return Term("block", "Block", "A pulley used to change the direction of a line or provide mechanical advantage.", pillar: "fundamentals", aliases: new[] { "pulley" });
        yield return Term("snatch-block", "Snatch block", "A block with an opening side plate that allows a line to be inserted without threading the end through.", pillar: "fundamentals");
        yield return Term("cam-cleat", "Cam cleat", "A cleat with two spring-loaded cams that grip a line when loaded and release when pulled upward.", pillar: "fundamentals");
        yield return Term("clutch", "Clutch", "A deck-mounted rope stopper that holds a line under load, allowing it to be led from the winch to the clutch and freed.", pillar: "fundamentals", aliases: new[] { "rope clutch", "line stopper" });
        yield return Term("boom-gallows", "Boom gallows", "A fixed frame over the cockpit that supports the boom when the mainsail is lowered, common on cruising boats.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("cockpit-coaming", "Cockpit coaming", "The raised lip or wall around the cockpit that keeps water from flowing onto the cockpit sole.", pillar: "fundamentals");
        yield return Term("companionway", "Companionway", "The main entrance from the cockpit down into the cabin.", pillar: "fundamentals", linkedEntry: "deck-layouts-and-cockpit-arrangements");
        yield return Term("saloon", "Saloon", "The main living area below deck, typically containing settees, a dining table, and the chart table.", pillar: "fundamentals", linkedEntry: "deck-layouts-and-cockpit-arrangements", aliases: new[] { "salon" });
        yield return Term("galley", "Galley", "The boat's kitchen, usually equipped with a gimbaled stove, sink, and icebox or refrigerator.", pillar: "fundamentals", linkedEntry: "deck-layouts-and-cockpit-arrangements");
        yield return Term("head-toilet", "Head", "The boat's toilet and associated compartment. Named because on old ships the toilet was at the head (bow) of the vessel.", pillar: "fundamentals", linkedEntry: "head-sanitation-black-water");
        yield return Term("v-berth", "V-berth", "A sleeping area in the bow of the boat where the hull narrows to a V shape.", pillar: "fundamentals");
        yield return Term("quarter-berth", "Quarter berth", "A sleeping berth extending aft under the cockpit, accessed from the main cabin.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("pilot-berth", "Pilot berth", "An upper berth in the saloon, narrow and enclosed, good for sleeping underway because the occupant is wedged in.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("settee", "Settee", "A bench seat in the saloon that typically converts to a berth.", pillar: "fundamentals");
        yield return Term("chart-table", "Chart table", "A flat work surface below deck used for navigation, chart plotting, and electronics.", pillar: "fundamentals", linkedEntry: "plotting-and-the-chart-table", aliases: new[] { "nav station" });

        // ═══════════════════════════════════════════════════════════════
        //  NAVIGATION — additional terms
        // ═══════════════════════════════════════════════════════════════

        yield return Term("leeway-term", "Leeway", "The sideways drift of a boat to leeward of its heading, caused by the lateral component of sail force.", pillar: "navigation", linkedEntry: "heeling-force-and-leeway");
        yield return Term("set-current", "Set", "The direction toward which a current flows, measured in degrees true.", pillar: "navigation", linkedEntry: "tides-and-currents");
        yield return Term("drift-current", "Drift", "The speed of a current, measured in knots.", pillar: "navigation", linkedEntry: "tides-and-currents");
        yield return Term("great-circle", "Great circle", "The shortest distance between two points on the surface of a sphere, lying on a circle whose center is the Earth's center.", pillar: "navigation", linkedEntry: "waypoints-and-route-planning");
        yield return Term("rhumb-line", "Rhumb line", "A line of constant compass bearing; it appears straight on a Mercator chart but is not the shortest path on the globe.", pillar: "navigation", linkedEntry: "waypoints-and-route-planning", aliases: new[] { "loxodrome" });
        yield return Term("meridian", "Meridian", "A line of longitude — a great circle passing through both geographic poles.", pillar: "navigation", linkedEntry: "celestial-navigation-intro");
        yield return Term("parallel", "Parallel", "A line of latitude — a circle on the globe parallel to the equator.", pillar: "navigation", linkedEntry: "celestial-navigation-intro");
        yield return Term("ephemeris", "Ephemeris", "A table of predicted positions of celestial bodies at regular intervals, used in celestial navigation.", rarity: GlossaryRarity.Rare, pillar: "navigation", linkedEntry: "celestial-navigation-intro");
        yield return Term("almanac", "Almanac", "An annual publication containing the positions of celestial bodies, tide predictions, and other navigation data; the Nautical Almanac is the standard reference.", pillar: "navigation", linkedEntry: "celestial-navigation-intro");
        yield return Term("chronometer", "Chronometer", "A precision timepiece used in celestial navigation; accurate time is essential for determining longitude.", rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "celestial-navigation-intro");
        yield return Term("lunar-distance", "Lunar distance", "The angular distance between the moon and a star or the sun, used historically to determine longitude before accurate chronometers.", rarity: GlossaryRarity.Rare, pillar: "navigation", linkedEntry: "celestial-navigation-intro");
        yield return Term("running-fix", "Running fix", "A position fix obtained from two bearings on the same object taken at different times, with the first LOP advanced along the course.", pillar: "navigation", linkedEntry: "coastal-piloting-basics");
        yield return Term("haven", "Haven", "A sheltered anchorage or harbor; a port of refuge.", rarity: GlossaryRarity.Uncommon, pillar: "navigation");
        yield return Term("transit-range", "Transit", "The alignment of two charted objects that defines a precise line of position; called a range in the United States.", pillar: "navigation", linkedEntry: "coastal-piloting-basics", aliases: new[] { "range" });
        yield return Term("clearing-bearing", "Clearing bearing", "A pre-plotted bearing line that separates safe water from a danger, used to ensure the boat stays in safe water.", pillar: "navigation", linkedEntry: "coastal-piloting-basics");
        yield return Term("lop", "LOP", "Line of Position — a line on a chart along which the observer's position lies, derived from a single bearing, depth, or celestial observation.", pillar: "navigation", linkedEntry: "coastal-piloting-basics");
        yield return Term("ep", "EP", "Estimated Position — a DR position corrected for estimated current set and drift.", pillar: "navigation", linkedEntry: "dead-reckoning-method");
        yield return Term("dr-abbrev", "DR", "Dead Reckoning — also the abbreviation used to label a dead-reckoned position on a chart.", pillar: "navigation", linkedEntry: "dead-reckoning-method");
        yield return Term("cocked-hat", "Cocked hat", "The triangle formed when three lines of position do not intersect at a single point; the true position lies within or near the triangle.", rarity: GlossaryRarity.Uncommon, pillar: "navigation", linkedEntry: "coastal-piloting-basics");

        // ═══════════════════════════════════════════════════════════════
        //  FUNDAMENTALS — additional terms
        // ═══════════════════════════════════════════════════════════════

        yield return Term("fetch-wind", "Fetch", "The unobstructed distance over water that the wind blows, which determines wave height and period. Also, to sail a course that clears a mark or hazard without tacking.", pillar: "fundamentals");
        yield return Term("lee", "Lee", "The side sheltered from the wind; the downwind side of a boat, island, or headland.", pillar: "fundamentals");
        yield return Term("weather-side", "Weather side", "The side from which the wind blows; the windward side of a boat or obstruction.", pillar: "fundamentals");
        yield return Term("weather-helm-term", "Weather helm", "A tendency of the boat to turn toward the wind, requiring the helmsman to hold the tiller to windward (or the wheel to leeward) to maintain course.", pillar: "fundamentals");
        yield return Term("lee-helm-term", "Lee helm", "A tendency of the boat to turn away from the wind, requiring correction at the helm; generally considered undesirable.", pillar: "fundamentals");
        yield return Term("stall", "Stall", "The loss of laminar airflow over a sail, causing it to stop generating lift and produce only drag — analogous to an airplane wing stall.", pillar: "fundamentals");
        yield return Term("pinching", "Pinching", "Sailing too close to the wind, causing the sails to partially luff and the boat to slow down.", pillar: "fundamentals");
        yield return Term("footing", "Footing", "Sailing a few degrees below the closest possible angle to the wind to increase boat speed at the expense of pointing ability.", pillar: "fundamentals");
        yield return Term("sailing-by-the-lee", "Sailing by the lee", "Running with the wind coming slightly over the same side as the boom, creating risk of an accidental gybe.", pillar: "fundamentals");
        yield return Term("goose-winged", "Goose-winged", "Sailing downwind with the mainsail on one side and the jib poled out on the opposite side.", pillar: "fundamentals", aliases: new[] { "wing-on-wing", "wing-and-wing" });
        yield return Term("death-roll", "Death roll", "A rhythmic, escalating roll from side to side when running downwind, often leading to a broach or capsize in dinghies.", pillar: "fundamentals");
        yield return Term("broach", "Broach", "An uncontrolled rounding up into the wind, usually caused by excessive heel or wave action while reaching or running; the boat heels sharply and the rudder loses effectiveness.", pillar: "fundamentals");
        yield return Term("round-up", "Round up", "To turn the bow toward the wind, either deliberately or involuntarily.", pillar: "fundamentals");
        yield return Term("round-down", "Round down", "To turn the bow away from the wind, either deliberately or involuntarily; also called bearing away.", pillar: "fundamentals", aliases: new[] { "bear away" });
        yield return Term("pound", "Pound", "The slamming impact of the bow on waves when sailing upwind in steep seas.", pillar: "fundamentals", aliases: new[] { "slamming" });
        yield return Term("point-of-sail", "Point of sail", "The boat's heading relative to the wind direction; the six primary points of sail are close-hauled, close reach, beam reach, broad reach, run, and the no-go zone.", pillar: "fundamentals");

        // ═══════════════════════════════════════════════════════════════
        //  ADDITIONAL TERMS — deeper coverage
        // ═══════════════════════════════════════════════════════════════

        // Rigging and hardware
        yield return Term("spreader", "Spreader", "A horizontal strut attached to the mast that deflects the shrouds outward, improving the angle of support.", pillar: "fundamentals");
        yield return Term("turnbuckle", "Turnbuckle", "A threaded fitting used to adjust the tension of shrouds and stays.", pillar: "fundamentals", aliases: new[] { "rigging screw", "bottlescrew" });
        yield return Term("gooseneck", "Gooseneck", "The universal joint fitting that attaches the boom to the mast, allowing the boom to swing and pivot.", pillar: "fundamentals");
        yield return Term("shackle", "Shackle", "A U-shaped metal connector closed by a pin, used throughout the rigging to attach lines, blocks, and fittings.", pillar: "fundamentals");
        yield return Term("thimble", "Thimble", "A grooved metal or plastic fitting around which a rope eye splice is formed, preventing chafe and maintaining the eye shape.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("swage", "Swage", "A permanently compressed metal fitting used to attach standing rigging wire to a turnbuckle or toggle.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals", aliases: new[] { "swaged terminal" });
        yield return Term("tang", "Tang", "A flat metal strap on the mast to which a stay or shroud attaches.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("battens", "Battens", "Thin, flexible strips inserted into pockets in the leech of a sail to support the roach and maintain shape.", pillar: "fundamentals");
        yield return Term("roach", "Roach", "The convex curve of the leech of a sail beyond a straight line from head to clew; supported by battens.", pillar: "fundamentals");

        // Sail types and features
        yield return Term("code-zero", "Code Zero", "A large, flat-cut headsail designed for close reaching and light-air sailing, flown from a bowsprit or the forestay.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("storm-jib", "Storm jib", "A very small, heavily built headsail set in storm conditions, typically bright orange for visibility.", pillar: "fundamentals");
        yield return Term("trysail", "Trysail", "A small, loose-footed sail set on the mast in place of the mainsail during storm conditions.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("whisker-pole", "Whisker pole", "A pole used to hold out the clew of a jib or genoa when sailing downwind, keeping the sail from collapsing.", pillar: "fundamentals");

        // Performance and physics
        yield return Term("displacement-length-ratio", "Displacement-length ratio", "D/L ratio: a dimensionless number comparing displacement to waterline length; below 200 is light, above 300 is heavy.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("sail-area-displacement-ratio", "Sail-area-displacement ratio", "SA/D ratio: a dimensionless measure of how much sail area a boat carries relative to its weight; higher means more power per ton.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("wetted-surface", "Wetted surface", "The total area of hull, keel, and rudder submerged below the waterline; a major component of frictional drag.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("froude-number", "Froude number", "A dimensionless ratio of boat speed to the square root of waterline length times gravitational acceleration; hull speed corresponds to Fn of approximately 0.40.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("polar-diagram", "Polar diagram", "A graph showing a boat's speed as a function of true wind angle for several wind speeds, used for performance analysis and routing.", pillar: "fundamentals");

        // Navigation electronics
        yield return Term("ais-transponder", "AIS transponder", "A device that broadcasts and receives vessel identification, position, speed, and course via VHF radio for traffic awareness.", pillar: "navigation");
        yield return Term("ecdis", "ECDIS", "Electronic Chart Display and Information System — the professional-grade electronic chart system required on SOLAS vessels.", pron: "ECK-dis", rarity: GlossaryRarity.Uncommon, pillar: "navigation");
        yield return Term("chartplotter", "Chartplotter", "A consumer navigation device that displays electronic charts overlaid with GPS position, AIS, and radar data.", pillar: "navigation");
        yield return Term("cog", "COG", "Course Over Ground — the actual track of the vessel as measured by GPS, as opposed to the compass heading.", pillar: "navigation");
        yield return Term("sog", "SOG", "Speed Over Ground — the vessel's speed as measured by GPS, including the effect of current.", pillar: "navigation");
        yield return Term("cpa", "CPA", "Closest Point of Approach — the minimum distance at which a target vessel will pass if both maintain their current course and speed.", pillar: "navigation");
        yield return Term("tcpa", "TCPA", "Time to Closest Point of Approach — the time remaining before CPA is reached.", pillar: "navigation");
        yield return Term("marpa", "MARPA", "Mini Automatic Radar Plotting Aid — radar software that tracks targets and calculates CPA and TCPA.", rarity: GlossaryRarity.Uncommon, pillar: "navigation");
        yield return Term("waypoint", "Waypoint", "A defined geographic position (latitude/longitude) used as a turning point or destination in route planning.", pillar: "navigation");
        yield return Term("tss", "TSS", "Traffic Separation Scheme — a designated routing system of one-way lanes for commercial shipping, established by the IMO.", rarity: GlossaryRarity.Uncommon, pillar: "navigation");

        // Tides and currents
        yield return Term("flood-tide", "Flood", "A tidal current flowing toward the shore or up an estuary; the rising tide.", pillar: "navigation");
        yield return Term("ebb-tide", "Ebb", "A tidal current flowing away from the shore or down an estuary; the falling tide.", pillar: "navigation");
        yield return Term("slack-water", "Slack water", "The brief period between flood and ebb (or ebb and flood) when tidal current is near zero.", pillar: "navigation");
        yield return Term("spring-tide", "Spring tide", "A tide with the greatest range between high and low water, occurring at new and full moon when sun and moon forces align.", pillar: "navigation");
        yield return Term("neap-tide", "Neap tide", "A tide with the smallest range between high and low water, occurring at first and third quarter moon.", pillar: "navigation");
        yield return Term("chart-datum", "Chart datum", "The reference level from which depths on a chart are measured, usually the lowest astronomical tide (LAT) in tidal waters.", pillar: "navigation");
        yield return Term("rule-of-twelfths", "Rule of Twelfths", "A rule of thumb for estimating tidal rise: 1/12, 2/12, 3/12, 3/12, 2/12, 1/12 of the range over six equal time intervals.", rarity: GlossaryRarity.Uncommon, pillar: "navigation");

        // Lights and buoyage
        yield return Term("sector-light", "Sector light", "A navigation light that shows different colors over different arcs, marking safe channels and danger areas.", pillar: "navigation");
        yield return Term("nominal-range", "Nominal range", "The distance at which a light can be seen in standard visibility (10 nautical miles), based on its intensity.", rarity: GlossaryRarity.Uncommon, pillar: "navigation");
        yield return Term("geographic-range", "Geographic range", "The maximum distance at which a light can be seen based on the curvature of the earth, the height of the light, and the height of the observer.", rarity: GlossaryRarity.Uncommon, pillar: "navigation");

        // Additional sailing maneuver terms
        yield return Term("heave-to", "Heave to", "To stop the boat's forward motion by backing the jib, lashing the tiller to leeward, and easing the main — the boat drifts slowly and steadily to leeward.", pillar: "fundamentals");
        yield return Term("in-irons", "In irons", "Stuck head-to-wind with sails luffing and no forward speed; usually caused by a failed tack.", pillar: "fundamentals", aliases: new[] { "in stays" });
        yield return Term("leeshore", "Lee shore", "A shore onto which the wind is blowing — dangerous because the wind pushes the boat toward it.", pillar: "fundamentals");
        yield return Term("offing", "Offing", "The area of sea visible from shore but well offshore; to gain an offing means to put safe distance between the boat and a lee shore.", rarity: GlossaryRarity.Uncommon, pillar: "fundamentals");
        yield return Term("windage", "Windage", "The area of a boat above the waterline that catches the wind, creating drag and affecting handling.", pillar: "fundamentals");
        yield return Term("scope", "Scope", "The ratio of anchor rode length to water depth; a scope of 7:1 is recommended for overnight anchoring.", pillar: "fundamentals");
        yield return Term("rode", "Rode", "The line or chain connecting the anchor to the boat.", pillar: "fundamentals", aliases: new[] { "anchor rode" });
    }

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        yield break;
    }
}
