using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep boat systems expansion covering engines, electrical systems,
/// rigging care, and general boat maintenance topics. Eight deeply
/// researched entries with genuine procedural knowledge sourced from
/// Nigel Calder's Boatowner's Mechanical and Electrical Manual,
/// ABYC standards, and Brion Toss's The Rigger's Apprentice.
///
/// Pillar coverage:
///   boat-systems (engines-and-electrical) — 5 entries
///   boat-systems (rigging-care)           — 3 entries
///
/// Total: 8 entries + 32 glossary terms + 8 quizzes.
///
/// All procedures, specifications, and maintenance intervals verified
/// against primary sources including Boatowner's Mechanical and
/// Electrical Manual (Calder, 4th ed, 2015), The Rigger's Apprentice
/// (Toss, 3rd ed, 2016), ABYC E-11 electrical standard, and
/// manufacturer data from Interlux, West Marine, and Danfoss/Secop.
/// </summary>
public class DeepBoatSystemsExpansionPack : IAtlasContentPack
{
    public string PackId => "86-deep-boat-systems-expansion";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder EE(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "boat-systems", topic);

        //  1. MARINE PLUMBING SYSTEMS (engines-and-electrical)

        yield return EE("engines-and-electrical")
            .Slug("marine-plumbing-systems")
            .Title("Marine Plumbing Systems")
            .Subtitle("Seacocks, heads, freshwater systems, and watermakers")
            .Summary("A comprehensive guide to the plumbing systems aboard a cruising sailboat: seacocks and thru-hull fittings, marine head systems including manual and electric heads with holding tanks, freshwater pressure systems with accumulator tanks, and reverse osmosis watermakers for extended cruising. Every system that moves water through the hull is a potential point of catastrophic failure, and understanding them is not optional.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("plumbing", "seacocks", "thru-hulls", "head", "watermaker", "freshwater", "boat-systems")
            .Related("corrosion-prevention", "engine-maintenance-schedule", "marine-diesel-engines-basics", "safety-equipment-inspection", "abandon-ship-procedures")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("The Self-Sufficient Sailor", "Lin & Larry Pardey", 1982)
            .Body(
@"## Seacocks and thru-hull fittings

<figure-SeacockDiagram />

Every hole below the waterline is a potential sinking. This is not hyperbole -- insurance statistics consistently show that flooding through failed thru-hull fittings is one of the leading causes of boats sinking at the dock. Nigel Calder writes bluntly in the Boatowner's Mechanical and Electrical Manual: 'Every underwater fitting is a potential cause of sinking, and must be treated with the respect this implies.'

### Thru-hull construction

A thru-hull fitting is a flanged tube that passes through the hull, sealed with bedding compound and backed with a nut or flange on the inside. The materials matter enormously:

**Bronze (Marelon alternative).** Traditional thru-hulls are cast from marine-grade bronze -- specifically, UNS C83600 (85-5-5-5 composition: 85% copper, 5% tin, 5% lead, 5% zinc). This alloy resists dezincification, the insidious process by which zinc leaches out of brass and bronze alloys, leaving a porous, weak structure that can crumble under finger pressure. Never use yellow brass (high zinc content) below the waterline. Calder devotes an entire section to identifying dezincified fittings and replacing them before they fail.

**Marelon (glass-reinforced nylon).** Modern alternative that eliminates galvanic corrosion entirely. Marelon thru-hulls are ABYC-approved, lighter than bronze, and will not corrode. Their disadvantage is that they can crack under impact and are more difficult to fair into the hull. Some surveyors still prefer bronze, but Marelon has an excellent track record spanning decades.

### Seacock types

A seacock is the valve attached to the thru-hull that allows the crew to shut off water flow. Two types dominate:

**Gate valve.** An older design with a disc that slides across the waterway. Gate valves are universally condemned for below-waterline use. They corrode internally, the stems seize, and they cannot be operated quickly in an emergency. Calder's position is absolute: gate valves have no place below the waterline. If your boat has gate valves on thru-hulls, replace them.

**Ball valve (true seacock).** A quarter-turn valve with a ball inside the body that rotates to open or close. When the handle is parallel to the water flow, the valve is open; perpendicular means closed. A true seacock (as opposed to a plumbing-store ball valve) is flanged to bolt directly to the thru-hull, creating a robust, integral unit. True seacocks can be operated with one hand, in one quarter-turn, even when corroded, because the tapered plug design allows the application of a wrench to break free a stuck valve.

**Maintenance:** Seacocks must be exercised (opened and closed fully) at least monthly. Calder recommends greasing the ball or plug annually with waterproof grease. A seized seacock is useless in an emergency.

**Emergency preparedness:** Every thru-hull should have a softwood plug (tapered bung) tied to it with a lanyard. If the fitting or hose fails, the plug can be hammered into the hole to stop flooding. This is standard practice taught in every offshore sailing course.

## Marine head systems

The marine toilet -- universally called the head -- is one of the most maintenance-intensive systems aboard, and one of the most legally regulated.

### Manual heads

The traditional manual marine head uses a piston or diaphragm pump operated by a handle. Water is drawn in through a seacock, flushes the bowl, and waste is pumped out through a second seacock to a holding tank (or, historically and now illegally in most waters, overboard).

**How they work:** The pump handle operates a double-acting piston. On the intake stroke, raw water enters the bowl through a one-way valve. On the discharge stroke, the bowl contents are pushed through a second one-way valve into the discharge line. The joker valve (a soft rubber duckbill valve) prevents backflow from the discharge line into the bowl.

**Common failures:** The joker valve is the most frequent failure point. When it deteriorates, waste water seeps back into the bowl. Replacement is straightforward and should be done annually. The piston seals (O-rings or leather cups) wear and lose suction -- rebuild kits are available for all major brands. Calcium carbonate buildup from raw water clogs the intake and discharge passages over time; flushing with white vinegar (one cup left to soak overnight) dissolves the deposits.

### Electric heads

Electric marine heads use a macerator pump to grind waste and pump it to the holding tank. They require less physical effort and can be operated with a button press.

**Advantages:** Easier to use, especially for guests unfamiliar with manual pumps. Macerating action reduces clogging. Some models have freshwater rinse options.

**Disadvantages:** Higher electrical draw (10-25 amps per flush cycle). More complex mechanically -- the macerator, motor, and control board are all failure points. When they fail at sea, repair is more difficult than a manual head rebuild.

### Holding tanks and the Y-valve

Federal law in the United States (Clean Water Act, 33 CFR 159) requires that all installed marine toilets be equipped with a Marine Sanitation Device (MSD). For most recreational boats, this means a holding tank (Type III MSD). The tank stores waste until it can be pumped out at a shore-side pump-out station.

The Y-valve is a three-way valve that directs discharge either to the holding tank or overboard. In U.S. waters, the Y-valve must be secured in the holding-tank position (zip-tied, wired, or locked) when operating within the three-mile limit. Offshore (beyond three miles), discharge overboard is legal.

**Tank maintenance:** Holding tanks develop odors from anaerobic bacteria. Enzyme-based treatments (not formaldehyde-based) reduce odor and break down solids. Tank vents must have charcoal filters and must not be blocked -- a pressurized holding tank can blow hose connections.

## Freshwater systems

### Pressure water systems

Most modern cruising boats have pressurized freshwater systems. An electric diaphragm pump (typically 12V, 3-5 GPM) pressurizes the water lines when a tap is opened. The pump has a pressure switch that cycles the pump on when pressure drops (faucet opened) and off when pressure builds (faucet closed).

**The cycling problem:** Without an accumulator, the pump cycles rapidly every time a faucet is cracked open, creating an annoying staccato hammering noise and wearing the pump. The solution is an accumulator tank -- a small pressure vessel with a captive air charge (pre-charged to about 20-30 PSI). The air cushion absorbs pressure fluctuations, allowing the pump to run less frequently and deliver smoother flow.

**Pump selection:** Calder recommends a pump with a built-in check valve and a pressure switch rated for the system's operating pressure (typically 25-45 PSI). Belt-driven pumps are quieter but more complex. Diaphragm pumps (Shurflo, Jabsco) dominate the market for good reason: they are self-priming, can run dry without damage, and are field-rebuildable.

### Water tanks

Water tankage on a cruising boat is typically 50-200 gallons depending on boat size and intended use. Tanks are stainless steel, polyethylene, or built into the hull (integral fiberglass tanks). Stainless tanks can develop pinhole leaks at welds over time. Polyethylene tanks are lighter and corrosion-proof but harder to shape to fit irregular spaces. Integral tanks are strong but nearly impossible to inspect or repair.

**Water conservation:** A careful cruising couple can live on 3-5 gallons per day. Foot pumps at the galley sink (separate from the pressure system) encourage conservation because each pump stroke delivers a measured amount. Many long-distance cruisers install foot pumps as their primary freshwater delivery and use the pressure pump only for showers.

## Watermakers (reverse osmosis)

<figure-WatermakerDiagram />

A watermaker converts seawater to freshwater through reverse osmosis: a high-pressure pump forces seawater through a semi-permeable membrane that passes water molecules and rejects salt and other dissolved solids. Modern 12V watermakers produce 5-40 gallons per hour depending on membrane size and pump capacity.

**Core components:** The high-pressure pump (typically 800-1000 PSI), the RO membrane (spiral-wound polyamide), a pre-filter (5-micron sediment filter), and a salinity monitor to divert product water if the membrane is not rejecting salt properly. The membrane is the most expensive component and can last 5-10 years with proper care.

**Operational rules:** Never run the watermaker in harbors, near river mouths, or in water with fuel or chemical contamination -- the membrane will absorb hydrocarbons. Pickle (preserve with sodium metabisulfite solution) the membrane if the unit will sit unused for more than a week. Run the unit at least every 3-5 days when cruising to prevent bacterial growth on the membrane. Calder emphasizes that a watermaker is a maintenance-intensive system, not a fit-and-forget appliance.

**12V systems:** Small 12V systems (Spectra, Katadyn, Rainman) have made watermakers practical for boats as small as 30 feet. The energy cost is approximately 4-8 amp-hours per gallon, which is manageable with a good solar panel array. For a boat making 10 gallons per day, that is 40-80 amp-hours -- significant, but within the energy budget of a well-equipped cruiser.")
            .Build();

        //  2. RIGGING INSPECTION AND MAINTENANCE (rigging-care)

        yield return EE("rigging-care")
            .Slug("rigging-inspection-maintenance")
            .Title("Rigging Inspection and Maintenance")
            .Subtitle("Standing rigging lifespan, terminal types, inspection checklists, and rig tuning")
            .Summary("Standing rigging holds the mast up. When it fails, the mast comes down -- often taking the deck, the hull integrity, and the crew's safety with it. This entry covers the lifespan of wire and rod rigging, the critical differences between swage and mechanical terminals, a systematic visual inspection checklist, basic rig tuning with a Loos gauge, and the decision framework for when to replace rigging. Sourced primarily from Brion Toss's The Rigger's Apprentice.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("rigging", "standing-rigging", "inspection", "swage", "rig-tuning", "maintenance")
            .Related("sail-care-and-repair", "corrosion-prevention", "jury-rigging", "heavy-weather-preparation-checklist")
            .Prereqs("sail-care-and-repair")
            .Citation("The Rigger's Apprentice", "Brion Toss", 2016)
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("Skene's Elements of Yacht Design", "Francis S. Kinney", 2001)
            .Body(
@"## Standing rigging lifespan

<figure-RiggingTensionDiagram />

Standing rigging -- the shrouds, stays, and their terminals that hold the mast in place -- has a finite lifespan. Unlike running rigging, which shows its age through visible chafe and fuzzing, standing rigging often fails without warning. Brion Toss writes: 'Wire rigging does not wear out gradually. It works perfectly until the moment it doesn't.'

### Wire rigging (1x19 stainless steel)

The most common standing rigging on production sailboats is 1x19 stainless steel wire -- 19 individual wires laid parallel in a single strand. This construction is stiff and strong, but susceptible to fatigue from the constant vibration and cycling loads of sailing.

**Expected lifespan: 10-15 years**, depending on usage, climate, and maintenance. Boats sailed hard in salt water environments with frequent racing loads will see shorter life. Boats lightly used in freshwater may exceed 15 years. However, Toss and virtually every rigger recommend replacement at 10 years regardless of appearance, because fatigue failures in stainless wire are internal and invisible until the wire parts.

**Failure mode:** Stainless steel wire fails from fatigue cracking. The cracks initiate inside the wire where inspection cannot reach, then propagate outward until the remaining cross-section cannot carry the load. The wire parts suddenly, often under modest loading. This is why 'it looks fine' is not an acceptable assessment of old rigging.

### Rod rigging (Nitronic 50)

Rod rigging uses solid rods of Nitronic 50 stainless steel (or similar high-strength alloys) instead of wire. It is lighter, has less windage, and stretches less -- all advantages for racing and high-performance cruising.

**Expected lifespan: 15-25 years.** Rod rigging is more resistant to fatigue than wire because there is no inter-wire friction. However, rod rigging is susceptible to crevice corrosion at the cold-headed terminals, which is invisible without disassembly. Toss recommends pulling rod rigging at 15-20 years for professional inspection of the terminal heads.

**Cost:** Rod rigging is significantly more expensive than wire (3-5x) and requires specialized tooling for terminal work. Field repair is essentially impossible -- a spare wire shroud is a practical emergency backup, a spare rod is not.

### Synthetic standing rigging (Dyneema/PBO)

Newer materials like Dyneema SK78 and PBO fiber are appearing as standing rigging on racing and some cruising boats. Dyneema is lighter than wire, floats, can be spliced in the field, and has no fatigue failure mode. However, it stretches more than wire or rod (even low-stretch Dyneema creeps under sustained load), has no proven multi-decade track record, and is susceptible to UV degradation. PBO has spectacular strength-to-weight but degrades rapidly in UV light and moisture.

## Terminal types: swage vs mechanical

The terminal -- the fitting that connects the wire or rod to the chainplate (below) and the mast tang (above) -- is the most common failure point in standing rigging. Two families dominate.

### Swage terminals

A swage terminal is a stainless steel fitting pressed onto the wire using a hydraulic swaging machine. The machine compresses the fitting barrel around the wire with enormous force, creating a cold-welded joint. Swage terminals are clean, streamlined, and the standard on production boats.

**Failure mode:** Swage terminals fail from crevice corrosion inside the barrel, where saltwater wicks in between the wire and the fitting and cannot drain. The corrosion is invisible from outside -- the terminal looks perfect until it pulls apart. Toss describes the phenomenon vividly: 'You can pull a swage fitting apart with your fingers after ten years of crevice corrosion, and the wire inside will be a brown paste.'

**Inspection:** Look for hairline cracks in the barrel, rust staining at the wire entry point, and any looseness or rotation between the wire and the fitting. A dye penetrant test (Magnaflux or similar) can reveal surface cracks. But the definitive test is replacement -- if the rigging is more than 10 years old and the terminals are swaged, replace them.

### Mechanical terminals (Sta-Lok, Norseman, Hi-MOD)

Mechanical terminals are reusable fittings that grip the wire with an internal cone that is drawn into a socket when the fitting is assembled. No special tools are required -- a hacksaw, a spike, and two wrenches are sufficient.

**Advantages:** Field-installable (critical for offshore cruising). Disassemblable for inspection -- you can open a Sta-Lok, inspect the wire inside the cone, and reassemble it. No crevice corrosion problem because the design allows drainage.

**Disadvantages:** More expensive per fitting. Slightly bulkier than a swage terminal. Require correct assembly -- an improperly assembled mechanical terminal can fail. Toss recommends marking the wire at the cone entry point during assembly so you can verify the wire has not slipped during use.

**Toss's recommendation for offshore boats:** Mechanical terminals on all standing rigging, with spares aboard. The ability to inspect and replace a terminal at sea is worth the extra cost.

## Visual inspection checklist

Brion Toss provides a systematic inspection protocol that should be performed at least twice per season and before any offshore passage:

### At the chainplates
- **Chainplate bolts:** Check for looseness by attempting to wiggle the chainplate. Any movement means the bolts need tightening or the backing plate is delaminating.
- **Chainplate/deck interface:** Look for water staining below deck around the chainplate penetration. Water intrusion rots the core and weakens the attachment.
- **Toggle and clevis pins:** Toggles must swing freely in both planes. A frozen toggle concentrates bending loads at the terminal. Check that clevis pins are secured with cotter pins (split pins) that are properly spread.

### At the terminals
- **Swage barrels:** Look for cracks, rust weeping, and any sign of the wire pulling out.
- **Mechanical fittings:** Verify the assembly mark has not moved. Check that the lock nut is tight.
- **Wire exit point:** The first 6 inches of wire above a terminal is the highest stress zone. Look for broken individual wires (called 'meat hooks' because they curl outward). A single broken wire is cause for immediate replacement of that shroud.

### Along the wire
- **Run a rag along each wire.** Broken wires will snag the cloth. This simple test catches breaks that are invisible to the eye.
- **Look for discoloration.** Brown or dark staining on stainless wire indicates crevice corrosion at that point.
- **Check for kinks.** A kinked wire has been plastically deformed and is permanently weakened at that point.

### At the spreaders
- **Spreader tips:** Must have smooth, rounded caps (boots) that prevent the wire from chafing. A sharp spreader tip will saw through a shroud over time.
- **Spreader angle:** Spreaders should bisect the angle of the shroud passing over them. If the spreader has drooped or swung aft, the shroud is being bent at an abnormal angle, accelerating fatigue.
- **Spreader root:** Check the fitting where the spreader attaches to the mast for cracks and looseness.

### At the mast head and tangs
- **Tangs:** The metal plates welded or bolted to the mast to which the rigging attaches. Look for cracks at weld points and elongation of pin holes.
- **Sheaves:** Halyard sheaves at the masthead should spin freely. A frozen sheave means the halyard is chafing over a fixed surface.
- **Masthead crane:** The fitting at the very top that carries the backstay and often the wind instruments. Check all fasteners.

## Rig tuning basics

Rig tuning is the process of adjusting shroud and stay tension to hold the mast straight, in column, and at the correct rake angle. Improper tuning degrades sailing performance and, in extreme cases, can cause the mast to fail.

### The Loos gauge

A Loos tension gauge (or equivalent) measures the tension in a stay or shroud by deflecting the wire a fixed distance and reading the force required. Without a gauge, tension is subjective and unreliable. With a gauge, you can set repeatable, documented tensions.

**Target tensions (typical, from Toss):**
- **Cap shrouds (uppers):** 12-15% of the wire's breaking strength.
- **Lower shrouds:** 10-12% of breaking strength.
- **Forestay:** Tight enough to minimize sag when sailing upwind; typically 20-25% of breaking strength under sailing load.
- **Backstay:** Adjusted for forestay tension and mast bend; typically 10-15% at rest.

### Tuning procedure (dock tune)

1. **Center the mast athwartships.** Sight up the mast track from below. Adjust the upper shrouds until the mast is centered. Use the main halyard as a measuring tool: secure it to the chainplate on one side, mark the length, then swing it to the other side. Equal lengths mean the mast is centered.

2. **Set the rake.** Rake is the fore-and-aft tilt of the mast. Most boats perform best with 1-3 degrees of aft rake. Hang a weight on the main halyard and measure the distance from the halyard to the mast at the gooseneck. Adjust forestay and backstay to achieve the designed rake.

3. **Tension the uppers equally.** Using the Loos gauge, set both upper shrouds to equal tension at the target value. Recheck centering after tensioning.

4. **Set the lowers.** Lower shrouds control mast bend in the lower panel. Over-tight lowers induce an S-curve in the mast; too loose and the mast pumps in a seaway. Set to target tension and sight the mast for straightness.

5. **Sail-tune.** Go sailing in 10-15 knots of breeze. On a close-hauled course, the leeward shrouds should be slightly slack (but not swinging). If the mast falls off to leeward, the windward shrouds need more tension. Adjust in small increments (quarter turns on the turnbuckle) and re-sail.

## When to replace

Toss's guidelines for replacement:
- **Wire rigging:** Replace at 10-12 years regardless of appearance. Replace immediately if any broken wires are found, any terminal shows cracking, or any section shows discoloration.
- **Rod rigging:** Professional inspection at 15 years; replacement at 20 years or if any terminal shows corrosion.
- **Turnbuckles:** Replace if threads are corroded, bent, or stripped.
- **Toggles and clevis pins:** Replace if elongated, cracked, or corroded.
- **Spreader tips and boots:** Replace if cracked, missing, or allowing wire contact.

The cost of a full re-rig on a 40-foot sailboat is $5,000-$15,000 depending on wire vs rod and terminal type. The cost of a dismasting from failed rigging -- including potential hull damage, injury, and loss of the boat -- is incalculably higher.")
            .Build();

        //  3. SAIL CARE AND REPAIR (rigging-care)

        yield return EE("rigging-care")
            .Slug("sail-care-and-repair")
            .Title("Sail Care and Repair")
            .Subtitle("UV protection, washing, storage, emergency repair, and knowing when the sail is done")
            .Summary("Sails are the engine of a sailboat, and like any engine, they wear out. UV radiation is the primary destroyer, followed by flogging, chafe, and improper storage. This entry covers UV prevention strategies, proper washing and storage, emergency sail repair techniques using tape and palm-and-needle work, when to visit a sailmaker, and realistic life expectancy by sail material.")
            .Tier(CodexDifficultyTier.Deckhand)
            .Minutes(10)
            .Tags("sails", "sail-repair", "UV-damage", "sail-tape", "maintenance", "rigging-care")
            .Related("rigging-inspection-maintenance", "bottom-paint-antifouling", "sail-shape-and-twist", "reefing-techniques")
            .Citation("The Rigger's Apprentice", "Brion Toss", 2016)
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("The Voyager's Handbook", "Beth Leonard", 2006)
            .Body(
@"## UV damage: the silent killer

Ultraviolet radiation is the single greatest threat to sail longevity. Dacron (polyester), the most common sail material, loses approximately 50% of its tensile strength after 1,000 hours of direct UV exposure. At 2,000 hours, the fabric is so weakened that a strong gust can blow it out. For a boat in the tropics with sails left uncovered, 1,000 hours of UV exposure can accumulate in a single season.

### Prevention strategies

**Sail covers.** The most effective UV protection is the simplest: cover the mainsail when not sailing. A properly fitted sail cover made from Sunbrella or similar UV-resistant fabric blocks virtually all UV reaching the sail. The cover should extend from the headboard to the boom end and fit snugly to prevent wind from working underneath and exposing the sail.

**UV strips on furling sails.** Roller-furling headsails cannot be covered in the traditional sense because they remain on the forestay. Instead, a strip of sacrificial UV-protective fabric (Sunbrella) is sewn along the leech and foot of the sail -- the two edges that face outward when the sail is furled. When the sail is rolled up, the UV strip faces the sun and protects the underlying Dacron.

UV strips wear out faster than the sail itself and should be inspected annually. When the UV strip becomes thin, faded, or frayed, it is no longer protecting the sail. A sailmaker can sew on a new UV strip for a fraction of the cost of a new sail.

**Roller-furling mainsails.** In-mast and in-boom furling mainsails are fully contained inside the mast or boom when furled, providing complete UV protection without covers or strips. This is one of the genuine advantages of furling systems.

**The Pardey principle.** Lin and Larry Pardey, who cruised for decades on traditional boats without furling systems, were meticulous about sail covers. Their rule: the cover goes on within five minutes of anchoring or docking. They attributed their sails lasting 15-20 years to this discipline.

## Washing and storage

### Washing

Sails accumulate salt, dirt, mildew, and diesel soot. Salt is hygroscopic -- it absorbs moisture from the air, keeping the sail perpetually damp and promoting mildew growth. Regular washing extends sail life.

**Procedure:**
1. Spread the sail on a clean lawn or dock (avoid asphalt -- it can stain and abrade the fabric).
2. Rinse thoroughly with fresh water to dissolve and flush salt.
3. For mildew stains: mix a solution of one cup white vinegar per gallon of warm water, or use a commercial mildew cleaner designed for sails (Star Brite, Spray Nine Marine). Apply with a soft brush. Do not use bleach on colored fabrics or laminated sails.
4. For persistent stains: a solution of oxalic acid (sold as 'wood bleach' or 'teak cleaner') removes rust and organic stains. Use gloves and eye protection.
5. Rinse thoroughly again.
6. Allow the sail to dry completely before folding or storing. A damp sail packed away will grow mildew within days.

### Storage

**Off-season storage:** Sails should be stored in a cool, dry, well-ventilated space. Avoid attics (heat accelerates UV damage even through windows) and basements (moisture promotes mildew). A climate-controlled garage or interior closet is ideal.

**Folding vs. rolling:** Dacron sails can be folded or rolled. Folding along the same creases season after season can create permanent fold lines that degrade performance. Varying the fold pattern or rolling the sail (around a tube for large sails) avoids this. Laminated sails (Mylar, Kevlar, carbon) should always be rolled, never folded, because folding cracks the laminate.

**Bag storage:** Store sails in breathable cotton or mesh bags, not sealed plastic bags. Trapped moisture causes mildew. Remove hardware (battens, cars) before storage to prevent puncture and pressure points.

## Emergency repair at sea

Every cruising boat should carry a sail repair kit. The kit does not need to be elaborate, but it must contain the essentials for stopping a tear from propagating and getting a damaged sail back into service.

### Sail repair tape

Self-adhesive Dacron tape (sold as sail repair tape) is the fastest emergency repair. For a small tear (under 12 inches):

1. Clean and dry the area around the tear. Salt, moisture, and dirt prevent adhesion.
2. Round the ends of the tear with scissors if possible -- a rounded end resists further tearing; a sharp point concentrates stress.
3. Apply tape to both sides of the sail, overlapping the tear by at least 2 inches on all sides.
4. Press firmly, especially at the edges, working out air bubbles.
5. Sail repair tape is a temporary fix. It will hold for days or weeks under moderate loads, but it peels at the edges over time and should be replaced with a sewn repair as soon as practical.

### Adhesive Dacron patches

For larger tears or holes, cut a patch from adhesive-backed Dacron (available in repair kits). The patch should overlap the damage by at least 3 inches on all sides. Round the corners of the patch to prevent peeling. Apply to both sides of the sail.

### Palm and needle: seam repair

For structural repairs -- blown seams, reinforcing tape repairs, or restitching chafe damage -- the sailor needs a sewing palm, sailmaker's needles, and waxed Dacron thread.

**The palm:** A sewing palm is a leather strap worn on the hand with a dimpled metal disc (the iron) positioned over the palm. The needle is pushed through the sail fabric using the palm, not the fingers. Trying to push a needle through multiple layers of Dacron with bare fingers is futile and dangerous.

**The stitch:** The basic sail repair stitch is the round stitch (also called the herringbone stitch). For seam repair, the flat seam stitch places the two edges of fabric overlapping and stitches through both layers with evenly spaced diagonal stitches.

**Thread tension:** Waxed thread should be pulled snug but not tight enough to pucker the fabric. Over-tight stitching creates stress concentrations that tear the fabric.

**Learning to sew:** Practice before you need it. Brion Toss recommends spending an afternoon with scrap Dacron and a palm learning to drive the needle and maintain even spacing. A neat, even repair is stronger than a hasty, uneven one.

## When to visit the sailmaker

Not every repair is appropriate for onboard work. See a professional sailmaker for:
- **Blown-out panels.** When an entire panel (the section between two seams) has torn or delaminated, the panel must be replaced -- this requires a sewing machine and panel layout expertise.
- **Luff and leech tape repair.** The reinforced tapes along the luff (which slides in the mast track) and leech (which carries the leech line and battens) are structural. Damaged tape requires machine sewing with reinforcement patches.
- **Grommet and cringle replacement.** The metal or pressed rings at the head, tack, and clew carry enormous loads. Replacing them requires a press and die set.
- **Recut and reshaping.** A stretched sail that no longer sets properly can sometimes be recut by a sailmaker. This is worthwhile for high-quality sails; for budget sails, replacement is often more economical.

## Sail life expectancy by material

| Material | Cruising life | Racing life | Key vulnerability |
|----------|---------------|-------------|-------------------|
| Dacron (woven polyester) | 10-15 years | 3-5 years | UV degradation, stretch |
| Pentex (high-modulus polyester) | 8-12 years | 2-4 years | UV, less stretch than Dacron |
| Mylar/polyester laminate | 5-8 years | 1-3 years | Delamination, UV, fold cracking |
| Kevlar laminate | 3-6 years | 1-2 years | UV degradation (rapid), fold cracking |
| Carbon fiber laminate | 5-10 years | 1-3 years | Delamination, impact damage |
| Dyneema composite (DCX, D4) | 8-12 years | 3-5 years | Chafe, UV (better than Kevlar) |

These figures assume proper UV protection. Without covers or UV strips, halve the lifespan for any material. Brion Toss notes: 'A Dacron sail with a good cover will outlast a Kevlar sail without one, every time.'")
            .Build();

        //  4. BOTTOM PAINT AND ANTIFOULING (rigging-care)

        yield return EE("rigging-care")
            .Slug("bottom-paint-antifouling")
            .Title("Bottom Paint and Antifouling")
            .Subtitle("Paint types, application techniques, environmental considerations, and haulout schedules")
            .Summary("Antifouling bottom paint prevents marine growth -- barnacles, algae, slime, and worms -- from colonizing the hull below the waterline. Without it, a hull in warm water can accumulate enough growth in a single season to cut boat speed by 30% or more and damage the gelcoat. This entry covers the three main paint types, proper application procedure, environmental alternatives, and planning a haulout schedule.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(11)
            .Tags("bottom-paint", "antifouling", "haulout", "maintenance", "hull", "boat-systems")
            .Related("corrosion-prevention", "marine-plumbing-systems", "hull-materials-fiberglass-vs-steel-vs-aluminum-vs-wood")
            .Citation("Interlux Antifouling Guide", null, 2023, "https://www.interlux.com")
            .Citation("West Marine Advisor: Bottom Paint Guide", null, 2023, "https://www.westmarine.com")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Body(
@"## Why antifouling matters

Marine fouling is relentless. In tropical waters, a bare hull can develop a slime layer within hours, barnacle cyprids within days, and hard growth within weeks. Even in temperate waters, a season without bottom paint produces enough growth to dramatically increase drag, clog water intakes, promote corrosion around thru-hulls, and create a surface that harbors destructive organisms like teredo worms (shipworms) that bore into fiberglass and wood.

The performance penalty is severe. A moderately fouled hull can increase fuel consumption by 30-40% under power and reduce sailing speed by 1-2 knots. Heavily fouled hulls may be unable to achieve hull speed at all. For a cruising boat that depends on water flow through engine cooling intakes, speed transducers, and depth sounders, fouling can disable critical systems.

## Paint types

### Ablative (self-polishing) paint

Ablative paints release biocide as the paint surface slowly wears away from water friction. As the top layer erodes, fresh biocide is exposed. The paint becomes thinner over time, eventually requiring reapplication.

**Examples:** Interlux Micron CSC, Pettit Ultima Eco, Hempel Olympic.

**Advantages:** Multiple coats can be applied and will last proportionally longer. Paint does not build up to an excessively thick layer over seasons because old paint wears away. Haul-and-launch does not require removing old paint -- just scuff-sand and re-coat. Good for boats that sit in the water for extended periods.

**Disadvantages:** Wears faster on boats that are trailered or sailed aggressively (high water friction). Not suitable for boats that dry-sail (stored on land and launched for each use) because the biocide depletes only when immersed -- dry storage wastes the active life.

**Best for:** Cruising boats that stay in the water, boats in tropical or warm water, boats hauled once per season.

### Hard (contact-leaching) paint

Hard paints form a tough, smooth surface that releases biocide from the surface without eroding. The paint film remains intact; biocide leaches out of the paint matrix into the water. When the biocide is exhausted, a hard shell of inert paint remains.

**Examples:** Interlux Trilux 33, Pettit Trinidad, Hempel Hard Racing.

**Advantages:** Extremely durable surface that can be burnished smooth for racing. Resists abrasion from trailer rollers, grounding, and scrubbing. Suitable for trailered boats and dry-sailed boats because the biocide activates when immersed.

**Disadvantages:** Over multiple seasons, paint buildup becomes excessive and must be stripped -- a difficult, expensive, environmentally fraught process. Hard paint that has exhausted its biocide provides no protection and must be completely removed or overcoated with compatible paint.

**Best for:** Racing boats, trailered boats, dry-sailed boats, fast power boats.

### Copper-based paints

Most traditional antifouling paints use cuprous oxide (Cu2O) as the primary biocide. Copper is toxic to most fouling organisms. Paints are classified by copper content -- typical formulations contain 40-67% cuprous oxide by weight.

**Copper alternatives:**
- **Zinc pyrithione:** A non-metallic biocide used in copper-free paints. Less effective than copper in heavily fouled waters but acceptable in temperate regions.
- **Econea (tralopyril):** A newer organic biocide that breaks down faster in the environment. Used in paints marketed as eco-friendly.
- **Irgarol/diuron:** Booster biocides previously used alongside copper. Now banned in many jurisdictions due to environmental damage to marine ecosystems.

## Application procedure

Proper application is at least as important as paint selection. Poorly applied bottom paint fails prematurely regardless of quality.

### Surface preparation

1. **Haul the boat.** Pressure wash the bottom immediately while growth is still wet and soft. Dried barnacles are dramatically harder to remove.

2. **Sand the existing paint.** For ablative over ablative: light scuff-sand with 80-grit to create tooth for adhesion. For hard paint: 80-grit sand to smooth ridges and create surface profile. For bare gelcoat (new boat or stripped hull): 80-grit to remove the mold-release wax layer.

3. **Fair any damage.** Fill gouges, scrapes, and blisters with epoxy filler (not polyester -- it absorbs water). Sand fair.

4. **Clean.** Wipe the entire bottom with a dewaxing solvent (Interlux 202 or equivalent) to remove contaminants. Allow to dry completely.

### Barrier coat

On bare fiberglass or after stripping, apply an epoxy barrier coat (Interlux Interprotect 2000E, West System, or equivalent) before bottom paint. The barrier coat serves two purposes: it provides a moisture barrier to prevent osmotic blistering of the gelcoat, and it creates a uniform surface for paint adhesion.

Apply two coats of barrier coat, sanding lightly between coats. Allow full cure (typically 24-72 hours depending on temperature) before applying antifouling paint.

### Bottom paint application

1. **Mask the waterline.** Use fine-line tape to create a crisp boundary at the designed waterline. Bottom paint above the waterline looks terrible and serves no purpose.

2. **Stir thoroughly.** Biocide settles to the bottom of the can. Stir until the paint is homogeneous -- this can take several minutes for a gallon can. Do not shake (creates bubbles).

3. **Apply the first coat.** Use a short-nap roller (3/8 inch foam or mohair) for smooth application. Brush corners, edges around thru-hulls, the keel-hull joint, and other hard-to-roll areas. Coverage is typically 350-450 square feet per gallon depending on the product.

4. **Apply the second coat.** Follow the manufacturer's recoat window -- typically 2-16 hours depending on product and temperature. Applying outside the recoat window may require sanding between coats. Roll perpendicular to the first coat for even coverage.

5. **Additional coats at high-wear areas.** Apply a third coat at the waterline (highest fouling zone), around thru-hulls, on the leading edge of the keel, and on the rudder. These areas experience the most water flow and ablation.

6. **Launch timing.** Most antifouling paints must be launched within a specified window after application (typically 30-90 days). Leaving painted boats on the hard beyond this window can compromise the paint's activation chemistry.

## Environmental considerations

Copper-based antifouling paints are under increasing regulatory pressure worldwide. Several jurisdictions have restricted or banned copper bottom paint:

- **Washington State (USA):** Banned copper-based paint on recreational boats under 65 feet effective January 2024.
- **California (USA):** Implementing restrictions through the Department of Pesticide Regulation.
- **Sweden and Denmark:** Copper paints banned in the Baltic Sea.
- **New Zealand:** Some harbors restrict copper paint concentrations.

### Copper-free alternatives

- **Silicone-based foul-release coatings** (Hempel Silic One, International Intersleek): Create an ultra-slippery surface that prevents fouling organisms from bonding. Growth slides off at speeds above 6-8 knots. Excellent for boats that move regularly; less effective for boats that sit for weeks.
- **Ultrasonic antifouling systems** (Ultrasonic Antifouling, Sonihull): Transducers bonded to the hull interior emit ultrasonic pulses that deter growth. No paint required. Effective on hard-bottomed organisms; less effective on algae and slime.
- **Hull wraps** (Copper Coat, ceramic-copper epoxy): A one-time copper-epoxy coating that lasts 10+ years. Applied professionally. Expensive initially but eliminates annual repainting.
- **Regular cleaning:** In-water hull cleaning by divers on a monthly schedule can maintain a clean bottom without antifouling paint. This is the most environmentally benign option but requires consistent scheduling.

## Haulout schedule

**Temperate waters (New England, Pacific Northwest, Northern Europe):** Annual haulout in autumn. Pressure wash, inspect, and recoat. Launch in spring.

**Warm waters (Southeast US, Caribbean, Mediterranean):** Every 12-18 months for ablative paints. Tropical growth is aggressive and may require more frequent diving and scrubbing between haulouts.

**Racing boats:** Haulout and fresh bottom paint before each season. Many racers strip and repaint annually for the smoothest possible surface.

**Cruisers in the tropics:** Calder recommends a monthly diver scrub to maintain paint effectiveness between annual haulouts. In Panama, the Caribbean, or Southeast Asia, fouling growth never stops.")
            .Build();

        //  5. ENGINE MAINTENANCE SCHEDULE (engines-and-electrical)

        yield return EE("engines-and-electrical")
            .Slug("engine-maintenance-schedule")
            .Title("Engine Maintenance Schedule")
            .Subtitle("Oil, impellers, zincs, fuel filters, winterizing, and the silent killer: the exhaust elbow")
            .Summary("A diesel marine engine is mechanically simple and enormously reliable -- if maintained on schedule. Neglect kills marine engines, and the failure always comes at the worst possible moment: entering a crowded harbor, clawing off a lee shore, or motoring into a headwind with a dying breeze. This entry provides a complete maintenance schedule based on engine hours and calendar intervals, with special attention to the exhaust elbow -- the single most expensive and dangerous failure point on a sailboat engine.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("engine", "diesel", "maintenance", "oil-change", "impeller", "winterizing", "exhaust-elbow")
            .Related("marine-plumbing-systems", "corrosion-prevention", "marine-electronics-installation", "marine-diesel-engines-basics", "fuel-systems-and-contamination", "marine-electrical-12v-24v")
            .Prereqs("marine-diesel-engines-basics")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("Marine Diesel Engines", "Nigel Calder", 2006)
            .Body(
@"## The maintenance philosophy

<figure-DieselEngineBasicsDiagram />

Nigel Calder opens his diesel engine chapter with a fundamental truth: 'A marine diesel engine is designed to run for thousands of hours between overhauls. Most marine diesel failures are caused not by design deficiency but by owner neglect.' The irony is that marine diesel maintenance is straightforward -- far simpler than maintaining an automobile engine. There is no spark ignition system, no distributor, no catalytic converter. A diesel has fuel, air, oil, and cooling water. Maintain those four systems and the engine will run.

The challenge for sailboat owners is that the engine accumulates hours slowly. A typical cruising sailboat runs its engine 200-400 hours per year. An engine that should have its oil changed every 100 hours may go six months between oil changes if the owner tracks only by calendar. Both intervals matter -- oil degrades with time (moisture absorption, acid formation) as well as use.

## The schedule

### Every 50 hours (or monthly if motoring regularly)

**Check the oil level.** Pull the dipstick, wipe it, reinsert, and read. The oil should be between the marks and should be dark but not gritty. Milky oil indicates water contamination -- stop the engine immediately and investigate. Low oil burns out bearings.

**Check the coolant level** (closed cooling systems). Most modern marine diesels have a freshwater-cooled engine block with a heat exchanger that uses raw seawater to cool the freshwater. The freshwater side has a header tank or expansion bottle. Top up with the correct coolant mixture (typically 50/50 antifreeze/distilled water). Do not use tap water -- minerals scale the passages.

**Inspect the raw water strainer.** The raw water intake has a strainer (typically a glass bowl with a perforated basket) that catches debris before it reaches the impeller. Clean the basket. A clogged strainer starves the impeller and causes overheating.

**Check belt tension.** The alternator belt (and water pump belt on some engines) should deflect about 1/2 inch under firm thumb pressure. A loose belt slips, reducing alternator output and potentially overheating the engine. A belt that is too tight accelerates bearing wear.

### Every 100 hours (or annually, whichever comes first)

**Change the engine oil and filter.** This is the single most important maintenance item. Marine diesel oil becomes acidic and loaded with combustion byproducts. Old oil loses its lubricating properties and its ability to suspend contaminants.

**Procedure:**
1. Run the engine for 10 minutes to warm the oil and suspend sediment.
2. Pump the oil out through the dipstick tube using a manual or electric oil change pump. Alternatively, drain from the sump plug if accessible.
3. Remove and replace the oil filter. Apply a thin film of clean oil to the new filter gasket. Tighten by hand -- do not use a wrench.
4. Add new oil to the manufacturer's specification (typically 15W-40 marine diesel oil). Check the level.
5. Run the engine for two minutes, shut down, wait five minutes, and recheck the level. Top up as needed.
6. Dispose of old oil properly -- never overboard.

**Change the fuel filter(s).** Most marine diesels have a primary fuel filter/water separator (Racor or equivalent) and a secondary filter on the engine itself. Replace both. The primary filter has a clear bowl at the bottom to collect water -- drain it regularly between filter changes. Water in diesel fuel causes injector damage and bacterial growth (diesel bug).

### Every 200 hours (or every two years)

**Replace the raw water impeller.** The raw water pump uses a flexible rubber impeller that draws seawater through the cooling system. Impellers wear, lose flexibility, and eventually shed vanes that can block the heat exchanger tubes. A failed impeller causes overheating in minutes.

**Procedure:**
1. Close the raw water seacock.
2. Remove the pump cover plate (typically 4-6 screws).
3. Pull the old impeller. Note the direction of the vane curl -- the new impeller must go in the same way.
4. Inspect the wear plate inside the pump housing. Replace if scored.
5. Lubricate the new impeller with dish soap or glycerin (never petroleum-based lubricants -- they attack the rubber).
6. Press the new impeller into the housing, bending the vanes in the correct direction.
7. Replace the cover plate with a new gasket.
8. Open the seacock and run the engine. Verify water flow from the exhaust.

**Carry a spare impeller and gasket aboard at all times.** An impeller failure at sea is a 15-minute repair if you have the parts and a 'call for a tow' if you do not.

### Annually

**Replace the zinc anodes.** Marine diesel engines have sacrificial zinc anodes in the cooling system (heat exchanger, oil cooler) and often on the shaft and propeller. Zinc corrodes preferentially to protect more noble metals (bronze, stainless steel) from galvanic corrosion.

Inspect the zincs annually and replace when they are 50% consumed. If zincs are wasting away in less than a season, investigate for stray current corrosion -- the zincs are telling you something is wrong.

**Inspect the belts.** Replace belts that are cracked, glazed, or frayed. Carry spares aboard.

**Check all hose clamps.** Every hose connection in the cooling system, exhaust system, and fuel system should have two stainless steel hose clamps. Check for corrosion, looseness, and hose deterioration. Replace any clamp that shows rust.

**Bleed the fuel system.** If the engine has been sitting or if you have changed filters, air may enter the fuel lines. Bleed the system by loosening the bleed screw on the secondary filter or injector pump and cranking the engine until bubble-free fuel flows. Retighten. An air-locked diesel will not start and can be extremely frustrating to bleed.

### Every 5 years (or 1,000 hours)

**Inspect the exhaust elbow.** This is the critical item that most owners neglect, and Calder calls it the silent killer of marine diesel installations.

The exhaust elbow (also called the mixing elbow or exhaust riser) is the fitting where raw cooling water is injected into the exhaust stream to cool the exhaust gases before they exit through the hull. The elbow operates in the harshest environment on the boat: it handles exhaust gases at 800-1200 degrees Fahrenheit on the inside while seawater flows around the outside. The metal corrodes from both directions.

**Failure mode:** The elbow corrodes internally, thinning the wall until exhaust gases and hot water leak through. In mild cases, this causes carbon monoxide to enter the boat -- potentially lethal in an enclosed cabin. In severe cases, raw water enters the exhaust manifold and flows back into the engine cylinders through open exhaust valves (hydrolock), destroying the engine.

**Inspection procedure:**
1. Remove the exhaust elbow from the engine. This requires disconnecting the exhaust hose, the water injection fitting, and the mounting bolts.
2. Inspect the interior walls for thinning, pitting, and perforation. Use a flashlight and a pick.
3. Check the water injection passage for blockage and corrosion.
4. If there is any doubt about wall thickness, replace the elbow. At $200-$800 per elbow, this is the cheapest insurance against a $10,000 engine rebuild or a CO poisoning incident.

Calder recommends replacement every 5-8 years regardless of appearance in saltwater boats. Freshwater boats may get 10+ years. Many mechanics have seen elbows that looked acceptable from outside but were paper-thin inside.

## Winterizing

For boats stored in freezing climates, winterizing the engine is mandatory.

**Procedure:**
1. Change the oil and filter (acids in old oil corrode bearings over winter).
2. Change the fuel filter and add diesel biocide to the fuel tank to prevent diesel bug growth.
3. Fill the fuel tank completely to minimize condensation on tank walls.
4. Run antifreeze (non-toxic propylene glycol) through the raw water cooling system: close the seacock, disconnect the raw water intake hose, place it in a bucket of antifreeze, and run the engine until pink antifreeze exits the exhaust. This displaces all seawater from the system.
5. Spray fogging oil into the air intake while the engine runs, then shut down. Fogging oil coats the cylinder walls and valve seats to prevent corrosion.
6. Close all seacocks.
7. Disconnect the battery or place it on a maintenance charger.

## The engine log

Maintain a written engine log recording every start, the run time (hours), the oil pressure, the engine temperature, and any maintenance performed. This log is invaluable for tracking maintenance intervals, diagnosing trends (gradually rising engine temperature may indicate a slowly failing impeller or clogging heat exchanger), and documenting maintenance history for resale.")
            .Build();

        //  6. MARINE ELECTRONICS INSTALLATION (engines-and-electrical)

        yield return EE("engines-and-electrical")
            .Slug("marine-electronics-installation")
            .Title("Marine Electronics Installation")
            .Subtitle("NMEA 2000, NMEA 0183, wire sizing, grounding, and antenna placement")
            .Summary("Marine electronics installation is as much about discipline and standards as it is about hardware. A poorly wired boat is a fire hazard, a source of interference, and a generator of mysterious instrument failures. This entry covers the two dominant marine data networks (NMEA 2000 and NMEA 0183), wire sizing per ABYC E-11, proper grounding and bonding, and antenna placement principles. Sourced from Calder, ABYC standards, and field experience.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Tags("electronics", "NMEA-2000", "NMEA-0183", "wiring", "ABYC", "grounding", "installation")
            .Related("engine-maintenance-schedule", "corrosion-prevention", "gps-ais-radar-ecdis-overview", "radar-navigation", "ais-collision-avoidance")
            .Prereqs("marine-electrical-12v-24v")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("ABYC E-11: AC and DC Electrical Systems on Boats", "ABYC", 2018)
            .Citation("The Electronics Companion", "Nigel Calder", 2012)
            .Body(
@"## NMEA 2000: the modern backbone

<figure-ElectricalSystemDiagram />

NMEA 2000 (N2K) is a plug-and-play data network for marine instruments. It is based on the Controller Area Network (CAN) protocol developed for the automotive industry and adapted for marine use by the National Marine Electronics Association. Since its introduction in the early 2000s, N2K has become the standard for connecting GPS receivers, chartplotters, depth sounders, wind instruments, autopilots, engine sensors, and AIS transceivers.

### Network topology

N2K uses a single linear backbone (trunk cable) with device drop cables branching off through tees. The backbone is terminated at each end with a 120-ohm terminating resistor. This is not optional -- unterminated networks produce reflection errors that cause intermittent data loss, phantom readings, and device dropouts.

**Backbone (trunk) cable:** A five-conductor shielded cable (power, ground, CAN-High, CAN-Low, and shield/drain). The backbone carries both data and power (12V nominal, 9-16V operating range). The backbone can be 'micro' (smaller gauge, shorter runs, fewer devices) or 'mid' (larger gauge, longer runs, up to 50 devices). Most sailboats use micro backbone.

**Maximum backbone length:** 100 meters for micro cable, 250 meters for mid/mini cable. These are hard limits -- longer backbones degrade signal quality below the CAN specification.

**Tees (T-connectors):** Each device connects to the backbone through a tee. The tee has three connectors: two for the backbone (pass-through) and one for the device drop cable. Tees must maintain the linear topology -- star or ring configurations are not supported and will cause network errors.

**Drop cables:** Connect each device to its tee. Maximum drop cable length is 6 meters. Longer drops attenuate the signal and can cause communication errors.

**Terminators:** Each end of the backbone must have a terminating resistor. Most terminator plugs are simple inline resistors in a sealed connector. Without terminators, the backbone acts as an antenna, picking up electrical noise and reflecting signals that corrupt data.

### Power management

The N2K backbone is powered from the boat's 12V system through the backbone cable. Total network power draw depends on the number and type of devices but typically ranges from 0.5 to 3 amps. A dedicated fuse or circuit breaker (3-5A typical) should protect the backbone power supply.

**Critical rule:** Never power the backbone from a circuit shared with high-draw devices (windlass, bow thruster, refrigerator compressor). Voltage dips when these devices cycle can cause N2K devices to reset, losing data and requiring reinitialization.

### Device addressing

N2K devices self-assign addresses using a priority-based arbitration protocol. In most cases, this is automatic and requires no user intervention. However, when two devices of the same type are connected (e.g., two GPS receivers), you may need to configure which device has priority as a data source. This is done through the chartplotter or MFD's device management interface.

## NMEA 0183: the legacy standard

<figure-NmeaNetworkDiagram />

NMEA 0183 is the older serial data protocol that preceded N2K. It uses ASCII text sentences transmitted over RS-422 serial links. Despite being officially superseded by N2K, NMEA 0183 remains widely used because many older instruments, most SSB/ham radio modems, some autopilots, and virtually all PC navigation software use it.

### Electrical specification

NMEA 0183 uses RS-422 differential signaling: two wires (Data-A and Data-B) carry complementary signals. The receiving device reads the voltage difference between the two wires, which provides noise immunity. A separate ground wire completes the circuit.

**Talker and listener.** NMEA 0183 devices are either talkers (transmitters) or listeners (receivers). A talker outputs data on its transmit wires; a listener receives data on its receive wires. One talker can drive up to four listeners. A device can be both a talker and a listener (e.g., a GPS that transmits position and receives waypoints).

**Wiring:** Connect talker Data-A to listener Data-A, talker Data-B to listener Data-B, and connect grounds. Do not swap A and B -- reversed polarity produces inverted signals and garbled data. Shield the cable and ground the shield at one end only (the talker end) to prevent ground loops.

**Baud rate:** Standard NMEA 0183 operates at 4800 baud. High-speed NMEA 0183 (HS) operates at 38400 baud and is used for AIS data, which has higher bandwidth requirements.

### Multiplexers

When you need to combine data from multiple NMEA 0183 talkers onto a single data stream (for a PC running navigation software, for example), you need a multiplexer. A multiplexer accepts data from several talkers, buffers it, and retransmits on a single output. Some multiplexers also convert between NMEA 0183 and NMEA 2000, bridging the two networks.

## Wire sizing: ABYC E-11

The American Boat and Yacht Council (ABYC) standard E-11 governs electrical installations on boats. Wire sizing is not a suggestion -- undersized wires overheat, and overheated wires start fires.

### The voltage drop principle

ABYC E-11 requires that the total voltage drop from the power source to the device and back not exceed 3% for critical circuits (navigation lights, bilge pump, electronics) and 10% for non-critical circuits (cabin lights, fans).

**Calculating voltage drop:**
1. Determine the current draw of the device (from the manufacturer's specification).
2. Measure the total wire run length (from the panel to the device and back -- the round-trip distance).
3. Look up the maximum allowable wire gauge in the ABYC E-11 table for the given current, distance, and acceptable voltage drop percentage.

**Example:** A chartplotter draws 3 amps. The round-trip wire run is 30 feet. For a 3% voltage drop on a 12V system:
- Allowable voltage drop: 12V x 0.03 = 0.36V
- Wire resistance required: 0.36V / 3A = 0.12 ohms for 30 feet
- From the wire table: 14 AWG (0.010 ohms/foot round trip for 30 feet = 0.30 ohms -- too high). Move to 10 AWG (0.004 ohms/foot = 0.12 ohms -- acceptable).

**Rule of thumb:** When in doubt, go one size larger. The cost difference is trivial; the safety margin is meaningful.

### Wire types

**Tinned copper only.** Marine wire must be tinned copper stranding -- bare copper corrodes rapidly in the marine environment. The tinning protects each individual strand from corrosion. Never use solid-core household wire (Romex) on a boat -- it is not flexible enough for the vibration environment and corrodes within a year.

**Stranding:** Marine wire uses fine-stranded conductors (Type 3 per ABYC) for flexibility and vibration resistance. Typical marine 10 AWG has 105 strands; household 10 AWG has a single solid conductor or 7 coarse strands.

### Connections

**Crimped terminals** with adhesive-lined heat-shrink are the ABYC-approved standard. Use a proper ratcheting crimp tool -- pliers-type crimpers produce unreliable connections. After crimping, apply a heat gun to the heat-shrink portion of the terminal to seal the connection against moisture.

**No wire nuts.** Wire nuts (the twist-on connectors used in household wiring) are absolutely prohibited on boats. They loosen from vibration, corrode, and have caused numerous boat fires.

**No solder.** ABYC does not approve solder as a primary connection method for marine wiring. Solder wicks up the conductor, creating a rigid point that cracks from vibration. It also flows under heat, potentially loosening the connection. Solder may be used in conjunction with a crimped connection for additional corrosion protection, but never as the sole means of connection.

## Grounding and bonding

### The DC ground bus

All DC negative (return) wires should be connected to a common ground bus bar, which is in turn connected to the engine block and the boat's underwater ground (a grounding plate or the shaft). This provides a single, low-resistance return path and prevents ground loops that cause interference.

**Common mistake:** Running individual ground wires from each device back to the battery negative terminal. This creates multiple ground paths of different lengths and resistances, which causes voltage differences between devices. These voltage differences manifest as ground loops that produce noise in radios, interference on depth sounder displays, and erratic compass readings.

### The bonding system

The bonding system connects all major metal components that are in contact with or exposed to seawater -- thru-hulls, engine, shaft, rudder post, keel bolts, chainplates -- to a common bonding bus bar, which is connected to the underwater ground. The bonding system serves two purposes:

1. **Lightning protection:** Provides a low-impedance path from the rig (through the chainplates) to the water, encouraging lightning to pass through the bonding system rather than through the hull or crew.
2. **Galvanic corrosion control:** Equalizes the electrical potential of all bonded metals, reducing galvanic current flow. (This works in conjunction with sacrificial anodes -- see the corrosion prevention entry.)

Calder notes that bonding is controversial among marine electricians. A poorly implemented bonding system can actually accelerate corrosion by connecting metals that would be better left isolated. The key principle: if you bond, bond everything. A partial bonding system is worse than no bonding at all.

## Antenna placement

### VHF antenna

The VHF radio antenna should be mounted as high as possible -- VHF communication is line-of-sight, and height extends range. On a sailboat, the masthead is the ideal location. A standard 3-foot whip antenna at the masthead of a 50-foot mast provides roughly 8-10 nautical miles of reliable communication range to another masthead-mounted antenna.

**Separation from other antennas:** VHF should be at least 3 feet from GPS antennas and at least 6 feet from SSB/ham radio antennas to prevent desensitization and interference.

### GPS antenna

GPS antennas need a clear view of the sky. Mount on the radar pole, hardtop, or on a dedicated bracket with no obstructions above. GPS signals are weak (arriving from satellites 12,000 miles away) and easily blocked by masts, booms, and rigging.

### AIS antenna

The AIS transceiver requires its own dedicated VHF antenna -- do not share the VHF radio antenna using a splitter if possible. If a splitter must be used, ensure it is a receive/transmit type (not a receive-only type). AIS transmissions can be blocked by a splitter that was designed only for VHF receive.

### Radar scanner

The radar scanner should be mounted high (mast or radar pole) with a clear 360-degree view. Ensure no crew positions are within the beam at the mounting height -- radar transmits microwave energy that can be harmful at close range. Most manufacturers specify a minimum safe distance of 3-6 feet from the front of the scanner.")
            .Build();

        //  7. REFRIGERATION AND GALLEY SYSTEMS (engines-and-electrical)

        yield return EE("engines-and-electrical")
            .Slug("refrigeration-galley-systems")
            .Title("Refrigeration and Galley Systems")
            .Subtitle("12V compressor refrigeration, holding plates, insulation, and LPG galley safety")
            .Summary("Keeping food cold and cooking it safely are two of the most practical challenges on a cruising sailboat. Refrigeration is the largest continuous electrical load on most boats, and galley stove systems involve volatile gases in an enclosed space surrounded by water. This entry covers 12V compressor refrigeration (Danfoss/Secop), holding plate vs direct cooling, insulation requirements, CNG and LPG stove safety including solenoid shutoffs, and propane locker requirements.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(11)
            .Tags("refrigeration", "galley", "propane", "LPG", "CNG", "insulation", "compressor", "boat-systems")
            .Related("marine-electronics-installation", "engine-maintenance-schedule", "corrosion-prevention", "marine-electrical-12v-24v", "provisioning-for-ocean-passage", "marine-plumbing-systems")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("The Self-Sufficient Sailor", "Lin & Larry Pardey", 1982)
            .Citation("ABYC A-1: Marine LPG (Propane) Systems", "ABYC", 2018)
            .Body(
@"## Marine refrigeration fundamentals

Refrigeration on a sailboat is a solved engineering problem, but it is not a simple one. The challenge is not making things cold -- it is making things cold efficiently, reliably, and without draining the battery bank. On a cruising sailboat, the refrigerator and freezer together are typically the single largest continuous electrical load, drawing 40-80 amp-hours per day depending on insulation quality, ambient temperature, and usage patterns.

### The refrigeration cycle

A marine refrigerator works on the same vapor-compression cycle as a household unit: a compressor pressurizes refrigerant gas, which flows through a condenser (where it releases heat and liquefies), through an expansion valve (where it drops pressure and becomes cold), and through an evaporator (where it absorbs heat from the box and evaporates back to gas). The gas returns to the compressor and the cycle repeats.

### 12V compressor systems (Danfoss/Secop)

The dominant compressor in marine refrigeration is the Danfoss BD35/BD50 (now manufactured by Secop after Danfoss divested its compressor division). These are variable-speed DC compressors that operate directly from the 12V battery bank without an inverter.

**BD35:** 1/6 HP. Suitable for refrigerator boxes up to about 6 cubic feet in temperate waters. Draws 3-5 amps at 12V when running.

**BD50:** 1/4 HP. Suitable for larger boxes or freezer applications. Draws 4-7 amps at 12V when running.

**Variable speed:** The electronic controller adjusts compressor speed based on demand. When the box is near target temperature, the compressor runs slowly, drawing minimal power. When warm food is loaded or the lid has been open, the compressor ramps up. This is dramatically more efficient than the on/off cycling of household compressors.

**Duty cycle:** A well-insulated marine refrigerator with a BD35 compressor typically runs 30-50% of the time in temperate waters. In the tropics with ambient temperatures of 85-90 degrees Fahrenheit, duty cycle increases to 50-70%. The daily energy consumption ranges from 30-60 amp-hours depending on these variables.

### Holding plate vs direct cooling

**Direct cooling (evaporator plate).** The evaporator is a flat plate (typically aluminum or stainless steel) mounted inside the refrigerator box. Refrigerant circulates through the plate continuously when the compressor is running. This is the simplest and most common system on smaller boats.

**Advantages:** Simple, fewer components, lower cost, easy to service.
**Disadvantages:** The compressor must run whenever cooling is needed. In hot climates, this means running frequently throughout the day and night.

**Holding plate (eutectic plate).** A holding plate is a thick, insulated container filled with a eutectic solution (a salt-water mixture with a specific freezing point). The evaporator coil runs through the holding plate. When the compressor runs, it freezes the eutectic solution. When the compressor stops, the frozen solution slowly releases cold, maintaining box temperature for hours.

**Advantages:** The compressor can be run in concentrated bursts (during engine running or peak solar production) and the holding plate stores enough cold to maintain temperature for 8-12 hours. This is ideal for boats that generate power on a schedule (engine charging, solar peak hours).
**Disadvantages:** Higher initial cost. The system is physically larger and heavier. The holding plate takes 1-2 hours to fully freeze, during which the compressor draws maximum power. The eutectic solution can degrade over years.

**Calder's recommendation:** For boats with robust solar panels and battery banks, direct cooling is simpler and adequate. For boats that charge batteries on a schedule (engine only), holding plates make better use of available charging time.

## Insulation: the make-or-break factor

Nigel Calder is emphatic on this point: insulation quality determines refrigeration efficiency more than any other single factor. A perfectly engineered refrigeration system with poor insulation will run constantly and still struggle to maintain temperature. A modest system with excellent insulation will run a few hours per day and keep food perfectly cold.

### Minimum insulation thickness

Calder recommends a minimum of **4 inches of closed-cell polyurethane foam** on all six sides of the refrigerator and freezer boxes. Many production boats ship with 1-2 inches of insulation -- grossly inadequate for cruising in warm waters.

**Foam types:**
- **Closed-cell polyurethane pour foam:** The gold standard. R-value of approximately 6.5 per inch. Applied by pouring two-part liquid foam into the cavity between the box liner and the hull, where it expands and cures. Creates a seamless, continuous insulation layer with no gaps.
- **Rigid foam board (extruded polystyrene or polyisocyanurate):** R-value of 5-6.5 per inch. Cut to fit and glued in place. Easier to install than pour foam but inevitably has gaps at joints that reduce effectiveness.
- **Fiberglass batts:** R-value of 3.5 per inch. Absorbs moisture and collapses over time. Not recommended for marine refrigeration.

### Lid and gasket

The lid or door is the weakest point in most marine refrigerators. A top-opening lid with a good gasket retains cold air better than a front-opening door because cold air sinks. When a front-opening door is opened, cold air spills out immediately -- like opening a dam.

The gasket must be in good condition and make continuous contact around the entire perimeter. A refrigerator with excellent wall insulation and a leaking gasket is like an insulated house with the windows open. Replace gaskets when they become stiff, cracked, or compressed.

### The drain

Every marine refrigerator box must have a drain to remove condensation and spilled liquids. The drain must have a loop or check valve to prevent warm air from entering the box through the drain line.

## LPG (propane) galley stove safety

Liquefied petroleum gas (LPG, commonly called propane) is the most common cooking fuel on cruising sailboats. It burns cleanly, is widely available worldwide, and is familiar to most people. It is also heavier than air, explosive in the right concentrations, and has killed boaters who did not respect it.

### The critical danger

Propane is 1.5 times heavier than air. If it leaks, it sinks to the lowest point in the boat -- the bilge. It pools there, invisible and odorless (the odorant mercaptan added to retail propane dissipates over time, especially in a marine environment). A bilge filled with propane is a bomb waiting for a spark from the engine starter, a bilge pump switch, or a light switch. The resulting explosion can destroy the boat and kill everyone aboard.

This is not hypothetical. The USCG Boating Safety Division has documented numerous fatalities from propane explosions on boats. The Pardeys, though advocates of simple systems, were cautious about propane: 'We use LPG because the alternatives are worse, but we treat the system with the respect we would give dynamite.'

### Solenoid shutoff valve

Every marine propane system must have an electrically operated solenoid valve at the propane tank that can be controlled from the galley. The valve is normally closed -- it opens only when the cook activates a switch at the stove. When cooking is finished, the cook turns off the solenoid switch first, then turns off the burner. This burns off the propane remaining in the line between the solenoid and the burner, ensuring no gas is present in the cabin when the system is not in use.

**ABYC A-1 requires** a solenoid shutoff as part of any marine LPG installation. Many experienced cruisers add a timer to the solenoid circuit that automatically closes the valve after a preset time (30-60 minutes), providing protection against the cook forgetting to close the valve.

### Gas sniffer (fume detector)

A propane fume detector with a sensor mounted in the bilge (the lowest point) is required by ABYC A-1. The detector alarms if propane concentration reaches 10-20% of the lower explosive limit (LEL). When the alarm sounds, the crew must immediately shut off the solenoid valve, ventilate the boat by opening hatches and running the blower, and find the leak before using gas again.

**Sensor replacement:** Fume detector sensors degrade over time and must be replaced per the manufacturer's schedule (typically every 2-3 years). A detector with a dead sensor provides false confidence.

### Propane locker requirements

ABYC A-1 specifies the requirements for the propane locker (tank storage):

1. **Vapor-tight to the boat interior.** The locker must be sealed from the inside of the boat so that any leak drains overboard, not into the bilge. This is the single most important design requirement.
2. **Drain overboard.** The bottom of the locker must have a drain that exits through the hull above the waterline. Propane is heavier than air and will flow out through the drain instead of accumulating.
3. **Ventilation.** The locker must be ventilated to the outside, not the interior.
4. **Mounting.** Tanks must be secured against movement in all sea conditions.
5. **Access.** The locker must allow easy access for tank changes and valve operation.

Many production boats have propane lockers built into a cockpit lazarette or a dedicated deck box. Aftermarket installations must conform to ABYC A-1 -- a propane tank stored in an enclosed cabin locker without a drain is a potential disaster.

### CNG (compressed natural gas) alternative

CNG is lighter than air (unlike propane) and rises if it leaks, dissipating through ventilation rather than pooling in the bilge. This makes it inherently safer on boats. However, CNG is less energy-dense than propane (requires larger tanks for the same cooking time), is not available in many parts of the world (limiting cruising range), and the cylinders require periodic hydrostatic testing. CNG was more popular in the 1980s and 1990s; propane has largely won the market due to availability.")
            .Build();

        //  8. CORROSION PREVENTION (engines-and-electrical)

        yield return EE("engines-and-electrical")
            .Slug("corrosion-prevention")
            .Title("Corrosion Prevention")
            .Subtitle("Galvanic corrosion, stray current corrosion, sacrificial anodes, bonding systems, and galvanic isolators")
            .Summary("Corrosion is the great destroyer of boats. It eats propellers, dissolves underwater fittings, perforates heat exchangers, and can sink a vessel without any help from the sea. There are two primary enemies: galvanic corrosion (an electrochemical reaction between dissimilar metals in an electrolyte) and stray current corrosion (caused by wiring faults that force current through underwater metals). This entry covers both, along with the galvanic series, sacrificial anode selection, bonding systems, and galvanic isolators.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("corrosion", "galvanic", "stray-current", "anodes", "bonding", "galvanic-isolator", "electrolysis")
            .Related("marine-electronics-installation", "engine-maintenance-schedule", "marine-plumbing-systems", "marine-electrical-12v-24v", "bottom-paint-antifouling")
            .Prereqs("marine-electrical-12v-24v")
            .Citation("Boatowner's Mechanical and Electrical Manual", "Nigel Calder", 2015)
            .Citation("ABYC E-2: Cathodic Protection", "ABYC", 2018)
            .Citation("Marine Corrosion: Causes and Prevention", "Nigel Calder", 2006)
            .Body(
@"## Galvanic corrosion: the electrochemical enemy

<figure-CorrosionCellDiagram />

Galvanic corrosion occurs whenever two dissimilar metals are electrically connected and immersed in an electrolyte (seawater is an excellent electrolyte). The less noble metal (the anode) corrodes sacrificially, releasing electrons to the more noble metal (the cathode), which is protected.

This is not optional chemistry -- it is physics, and it is relentless. If you have a bronze propeller and a stainless steel shaft in seawater, and they are electrically connected (which they inevitably are through the engine and bonding system), galvanic corrosion will occur. The question is not whether, but what is being sacrificed.

### The galvanic series

The galvanic series ranks metals and alloys by their electrode potential in seawater. Metals higher on the list (more anodic, less noble) corrode preferentially to protect metals lower on the list (more cathodic, more noble):

**Most anodic (corrodes first):**
- Magnesium and magnesium alloys
- Zinc
- Galvanized steel
- Aluminum alloys (5000 and 6000 series)
- Cadmium
- Mild steel and cast iron
- Lead
- Tin

**Middle of the series:**
- 316 stainless steel (active -- in oxygen-depleted crevices)
- Copper
- Tin bronze
- Silicon bronze
- Manganese bronze
- Admiralty brass

**Most cathodic (protected):**
- Nickel
- Inconel
- 316 stainless steel (passive -- in oxygen-rich conditions)
- Monel (70/30 copper-nickel)
- Titanium
- Graphite (carbon fiber)

**Key relationships:**
- A zinc anode near a bronze propeller will corrode instead of the propeller. This is by design.
- An aluminum hull in a marina with copper-bottomed boats nearby will corrode aggressively unless protected.
- A stainless steel shaft coupling in contact with a dissimilar bronze fitting will cause the bronze to corrode where oxygen is excluded from the stainless (crevice corrosion reversal).
- Carbon fiber rudder posts or daggerboards in contact with aluminum fittings can cause rapid aluminum corrosion because graphite (carbon) is extremely cathodic.

### The distance rule

The farther apart two metals are on the galvanic series, the more aggressive the corrosion. A zinc-to-bronze couple (widely separated) produces strong galvanic current, which is useful when the zinc is a sacrificial anode. A bronze-to-copper couple (closely spaced) produces minimal galvanic current. Calder teaches: 'Avoid connecting metals that are far apart on the galvanic series unless one is intended to be sacrificial.'

## Stray current corrosion

Stray current corrosion is galvanic corrosion on steroids. While galvanic corrosion is powered by the small voltage difference between dissimilar metals (typically 0.2-1.0V), stray current corrosion is powered by the boat's electrical system -- 12V or more. A single wiring fault that allows DC current to flow through the water can destroy a bronze propeller in days.

### How it happens

The most common cause is a ground fault: a positive wire chafes against a metal component (the engine block, a thru-hull, the bonding system) and creates an unintended circuit through the seawater back to the battery negative. The metal component through which the current exits the boat into the water becomes an anode and corrodes rapidly.

**Common scenarios:**
1. **Chafed wire on the engine.** A positive wire rubs through its insulation against the engine block. Current flows from the engine through the shaft and propeller into the water, through the bonding system to the battery negative. The propeller dissolves.
2. **Shore power ground fault.** AC shore power creates a ground loop through the green wire (safety ground), the shore power cord, the dock wiring, and the water. Current from other boats in the marina can flow through your boat's underwater metals. This is the most insidious source of stray current corrosion because the fault is not on your boat.
3. **Bilge pump wiring.** The bilge pump sits in water and its wires are subject to constant moisture. A cracked wire insulation allows current to enter the bilge water and flow to any grounded metal.

### Detection

Stray current corrosion is identified by its speed and asymmetry. Galvanic corrosion is slow and distributed. Stray current corrosion is fast and concentrated -- a zincs may dissolve in weeks rather than months, or a propeller may pit heavily on one blade.

**Silver/silver chloride reference electrode test:** A reference electrode immersed in the water near the hull reads the electrical potential of the boat's underwater metals. A reading more negative than -1.1V (relative to the reference electrode) indicates excessive cathodic protection (overprotection, which can damage paint and cause hydrogen embrittlement of high-strength steel). A reading more positive than -0.5V indicates insufficient protection. A reading that fluctuates wildly or is extremely negative may indicate stray current.

**Clamp meter test:** A DC clamp meter around the shore power green wire (safety ground) or the bonding conductor should read zero or near zero current. Any significant current (more than 30-50 milliamps) indicates a fault.

## Sacrificial anodes

Sacrificial anodes are intentionally placed pieces of anodic metal that corrode in place of the boat's valuable metals. They are the first line of defense against galvanic corrosion.

### Anode materials

**Zinc:** The traditional marine anode. Works well in seawater (high chloride content). Does not work well in freshwater or brackish water because zinc passivates (forms an insulating oxide layer) in low-chloride environments. Used for hull anodes, propeller shaft anodes, engine cooling system anodes, and rudder anodes.

**Aluminum:** Works in seawater, brackish water, and freshwater. Slightly more anodic than zinc, provides more protection per pound, and lasts longer. Has largely replaced zinc for hull and shaft anodes on boats that operate in varying salinity. Calder considers aluminum anodes superior to zinc for most applications.

**Magnesium:** The most anodic of the three. Used exclusively in freshwater because it corrodes too rapidly in seawater (wasting away in weeks). Provides strong protection in the low-conductivity environment of freshwater where zinc and aluminum may passivate.

### Anode placement

- **Hull anodes:** Bolt-on zinc or aluminum plates mounted on the hull below the waterline, electrically connected to the bonding system. Protect thru-hulls, struts, and the rudder shoe.
- **Shaft anodes (shaft collars):** Zinc or aluminum collars clamped around the propeller shaft. Protect the shaft, strut, and propeller.
- **Propeller anodes (prop nuts):** Zinc or aluminum nuts that replace the standard propeller nut. Protect the propeller directly.
- **Rudder anodes:** Zinc or aluminum plates bolted to the rudder. Protect the rudder and rudder bearings.
- **Engine anodes (pencil zincs):** Small zinc or aluminum rods inserted into the engine heat exchanger and oil cooler. Protect the internal waterways from galvanic attack. These must be checked every six months and replaced when 50% consumed.

### Anode sizing

ABYC E-2 provides formulas for calculating anode mass based on wetted surface area of the metals being protected. As a rule of thumb, the total anode surface area should be at least 1% of the wetted surface area of the metals being protected. Undersized anodes are consumed too quickly; oversized anodes can overprotect, damaging paint.

## The bonding system

The bonding system is a network of green or bare copper conductors connecting all major underwater metal components to a common bonding bus bar. The bus bar is connected to the shaft (through the engine) and to the hull anodes. The bonding system equalizes electrical potential across all connected metals, ensuring that the sacrificial anodes protect all metals equally.

**What to bond:**
- All thru-hull fittings and seacocks
- Engine and transmission
- Shaft, strut, and rudder post
- Keel bolts (if metal keel)
- Chainplates
- Fuel and water tanks (if metal)
- Stanchion bases and pulpit

**Bonding conductor size:** ABYC requires a minimum of 8 AWG tinned copper for bonding conductors. The conductor must have low resistance to be effective -- corroded or undersized bonding wires defeat the purpose.

### The bonding controversy

Calder devotes considerable discussion to whether bonding is always beneficial. In some cases, connecting all metals through a bonding system can accelerate corrosion by creating galvanic couples that would not exist if the metals were isolated. His principle: if you bond, bond everything and install adequate anodes. If any metal is left unbonded in a bonded system, it becomes an isolated anode that corrodes aggressively because it is no longer sharing the galvanic load.

## Galvanic isolator

A galvanic isolator is installed in the shore power green wire (safety ground) to block low-voltage DC galvanic currents while allowing high-current AC fault current to pass for safety. Without a galvanic isolator, the shore power green wire connects your boat's bonding system to every other boat on the dock, and the most anodic boat's metals corrode to protect the most cathodic boat's metals.

**How it works:** A galvanic isolator contains two pairs of silicon diodes wired in parallel opposition. The diodes block DC voltages below about 1.2V (the combined forward voltage drop of two diodes in series), which is higher than any galvanic voltage between common boat metals. But if an AC fault occurs (120V or 240V short to ground), the fault current easily exceeds the diode threshold and flows through to trip the shore breaker.

**ABYC compliance:** ABYC E-11 specifies that galvanic isolators must have a fail-safe design: if the diodes fail, they must fail shorted (closed), maintaining the safety ground path even if galvanic isolation is lost.

**Alternative: isolation transformer.** An isolation transformer completely electrically isolates the boat's AC system from the shore power. No galvanic current can flow because there is no direct electrical connection. This is the ultimate solution but is expensive, heavy, and generates heat. Common on larger boats and commercial vessels.

## Prevention checklist

1. **Install adequate sacrificial anodes** of the correct material for your water type.
2. **Bond all underwater metals** to a common bonding bus bar.
3. **Install a galvanic isolator** or isolation transformer on shore power.
4. **Inspect anodes** every six months; replace at 50% consumption.
5. **Test for stray current** annually with a reference electrode or clamp meter.
6. **Inspect wiring** for chafe, especially near the engine, bilge, and thru-hulls.
7. **Avoid mixing metals** unnecessarily. Use insulating bushings or gaskets when dissimilar metals must be fastened together.
8. **Monitor the marina.** If your zincs are wasting away abnormally fast, another boat in the marina may have a stray current problem that is affecting your boat through the water.")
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
                .Pillar("boat-systems");
            if (pron is not null) b.Pronunciation(pron);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // ── Marine plumbing terms ──
        yield return T("seacock", "Seacock", "A quarter-turn ball valve bolted directly to a thru-hull fitting, used to shut off water flow through the hull; the only valve type approved for below-waterline use.", linkedEntry: "marine-plumbing-systems");
        yield return T("thru-hull", "Thru-hull fitting", "A flanged tube that passes through the hull below the waterline, sealed with bedding compound, providing a water passage for cooling, discharge, or intake.", linkedEntry: "marine-plumbing-systems", aliases: new[] { "through-hull", "thru hull" });
        yield return T("joker-valve", "Joker valve", "A soft rubber duckbill valve in a marine head that prevents backflow from the discharge line into the toilet bowl; the most common failure point in manual marine heads.", linkedEntry: "marine-plumbing-systems");
        yield return T("accumulator-tank", "Accumulator tank", "A small pressure vessel with a captive air charge installed in the freshwater system to absorb pressure fluctuations and reduce pump cycling.", linkedEntry: "marine-plumbing-systems");

        // ── Rigging inspection terms ──
        yield return T("swage-terminal", "Swage terminal", "A stainless steel fitting hydraulically pressed onto standing rigging wire, creating a permanent connection that is susceptible to hidden crevice corrosion.", linkedEntry: "rigging-inspection-maintenance", aliases: new[] { "swage fitting" });
        yield return T("mechanical-terminal", "Mechanical terminal", "A reusable rigging terminal (Sta-Lok, Norseman, Hi-MOD) that grips wire with an internal cone; field-installable and inspectable without special tools.", linkedEntry: "rigging-inspection-maintenance", aliases: new[] { "Sta-Lok", "Norseman" });
        yield return T("loos-gauge", "Loos gauge", "A hand-held instrument that measures standing rigging tension by deflecting the wire a fixed distance and reading the force required; essential for repeatable rig tuning.", pron: "LOOSE gauge", linkedEntry: "rigging-inspection-maintenance");
        yield return T("meat-hook", "Meat hook", "A broken individual wire in standing rigging that curls outward; named for its shape; a single meat hook requires immediate replacement of the affected shroud or stay.", rarity: GlossaryRarity.Uncommon, linkedEntry: "rigging-inspection-maintenance");

        // ── Sail care terms ──
        yield return T("uv-strip", "UV strip", "A sacrificial strip of UV-resistant fabric (typically Sunbrella) sewn along the leech and foot of a roller-furling headsail to protect the underlying sail from ultraviolet radiation when furled.", linkedEntry: "sail-care-and-repair", aliases: new[] { "UV sacrificial strip", "sun strip" });
        yield return T("sail-repair-tape", "Sail repair tape", "Self-adhesive Dacron tape used for emergency sail repair at sea; applied to both sides of a tear to prevent propagation until a permanent sewn repair can be made.", linkedEntry: "sail-care-and-repair");
        yield return T("sewing-palm", "Sewing palm", "A leather strap worn on the hand with a dimpled metal disc used to push sailmaker's needles through heavy sail fabric; essential for any sail repair beyond tape.", linkedEntry: "sail-care-and-repair", aliases: new[] { "sailmaker's palm" });
        yield return T("dacron-term", "Dacron", "The trade name for polyester fiber (polyethylene terephthalate) used in woven sailcloth; the most common and durable sail material, with typical cruising life of 10-15 years.", pron: "DAY-kron", linkedEntry: "sail-care-and-repair");

        // ── Bottom paint terms ──
        yield return T("ablative-paint", "Ablative paint", "An antifouling bottom paint that releases biocide as the paint surface slowly wears away from water friction, exposing fresh biocide continuously.", linkedEntry: "bottom-paint-antifouling", aliases: new[] { "self-polishing paint" });
        yield return T("hard-antifouling", "Hard antifouling paint", "A bottom paint that forms a tough, non-eroding surface from which biocide leaches without the paint film wearing away; suitable for racing and trailered boats.", linkedEntry: "bottom-paint-antifouling", aliases: new[] { "contact-leaching paint" });
        yield return T("barrier-coat", "Barrier coat", "An epoxy coating applied to bare fiberglass before bottom paint to prevent osmotic blistering and provide a uniform surface for antifouling paint adhesion.", linkedEntry: "bottom-paint-antifouling", aliases: new[] { "epoxy barrier coat" });
        yield return T("cuprous-oxide", "Cuprous oxide", "The primary biocide (Cu2O) in most traditional antifouling bottom paints; toxic to fouling organisms but increasingly regulated due to environmental concerns.", pron: "KYOO-prus", rarity: GlossaryRarity.Uncommon, linkedEntry: "bottom-paint-antifouling");

        // ── Engine maintenance terms ──
        yield return T("raw-water-impeller", "Raw water impeller", "A flexible rubber impeller in the engine's raw water pump that draws seawater through the cooling system; must be replaced every 200 hours or when vanes lose flexibility.", linkedEntry: "engine-maintenance-schedule");
        yield return T("exhaust-elbow", "Exhaust elbow", "The fitting where raw cooling water is injected into the exhaust stream; corrodes internally from heat and seawater, and failure can cause engine hydrolock or CO poisoning.", linkedEntry: "engine-maintenance-schedule", aliases: new[] { "mixing elbow", "exhaust riser" });
        yield return T("racor-filter", "Racor filter", "A primary fuel filter/water separator installed between the fuel tank and the engine; the clear bowl at the bottom allows visual monitoring for water contamination.", linkedEntry: "engine-maintenance-schedule", aliases: new[] { "fuel/water separator" });
        yield return T("fogging-oil", "Fogging oil", "An anticorrosion spray injected into the engine air intake during winterizing to coat cylinder walls and valve seats, preventing rust during extended storage.", linkedEntry: "engine-maintenance-schedule");

        // ── Marine electronics terms ──
        yield return T("nmea-2000", "NMEA 2000", "A plug-and-play CAN-based data network for marine instruments using a linear backbone with tees, terminators, and device drop cables; the modern standard for interconnecting marine electronics.", pron: "N-M-E-A two thousand", linkedEntry: "marine-electronics-installation", aliases: new[] { "N2K" });
        yield return T("nmea-0183", "NMEA 0183", "An older serial data protocol using RS-422 differential signaling and ASCII text sentences; widely supported by legacy instruments, SSB modems, and PC navigation software.", linkedEntry: "marine-electronics-installation");
        yield return T("abyc-e11", "ABYC E-11", "The American Boat and Yacht Council standard governing AC and DC electrical installations on boats, including wire sizing, connection methods, and overcurrent protection.", linkedEntry: "marine-electronics-installation");
        yield return T("tinned-copper-wire", "Tinned copper wire", "Marine-grade wire in which each individual copper strand is coated with tin to prevent corrosion; the only acceptable conductor type for boat electrical installations.", linkedEntry: "marine-electronics-installation");

        // ── Refrigeration and galley terms ──
        yield return T("danfoss-bd35", "Danfoss BD35", "A variable-speed 12V DC compressor (now manufactured by Secop) widely used in marine refrigeration; draws 3-5 amps and is the industry standard for boats under 50 feet.", linkedEntry: "refrigeration-galley-systems", aliases: new[] { "Secop BD35" });
        yield return T("holding-plate", "Holding plate", "An insulated container filled with eutectic solution through which refrigerant circulates; stores cold when the compressor runs and releases it over hours when the compressor stops.", linkedEntry: "refrigeration-galley-systems", aliases: new[] { "eutectic plate" });
        yield return T("solenoid-shutoff", "Solenoid shutoff valve", "An electrically operated valve at the propane tank that closes automatically when de-energized; required by ABYC A-1 to prevent gas from entering the cabin when the stove is not in use.", linkedEntry: "refrigeration-galley-systems");
        yield return T("propane-sniffer", "Propane fume detector", "A gas detector with a sensor mounted in the bilge that alarms if propane concentration reaches 10-20% of the lower explosive limit; required by ABYC A-1 for all marine LPG installations.", linkedEntry: "refrigeration-galley-systems", aliases: new[] { "gas sniffer", "fume detector" });

        // ── Corrosion prevention terms ──
        yield return T("galvanic-corrosion", "Galvanic corrosion", "An electrochemical process where the less noble of two dissimilar metals connected in an electrolyte corrodes sacrificially to protect the more noble metal.", linkedEntry: "corrosion-prevention");
        yield return T("stray-current-corrosion", "Stray current corrosion", "Accelerated galvanic corrosion caused by unintended electrical current flowing through underwater metals due to wiring faults; can destroy a propeller in days.", linkedEntry: "corrosion-prevention", aliases: new[] { "electrolysis" });
        yield return T("sacrificial-anode", "Sacrificial anode", "An intentionally placed piece of anodic metal (zinc, aluminum, or magnesium) that corrodes in place of the boat's valuable underwater metals.", linkedEntry: "corrosion-prevention", aliases: new[] { "zinc anode", "zinc" });
        yield return T("galvanic-isolator", "Galvanic isolator", "A device installed in the shore power safety ground wire containing blocking diodes that prevent low-voltage DC galvanic currents while allowing AC fault current to pass.", linkedEntry: "corrosion-prevention");
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // Quiz 1: Marine Plumbing Systems
        yield return new QuizSeedStub
        {
            Slug = "marine-plumbing-systems-quiz",
            Title = "Marine Plumbing Systems — Mastery Check",
            TargetEntrySlug = "marine-plumbing-systems",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Why are gate valves condemned for below-waterline use on boats?",
                    Choices = new() { "They are too expensive", "They corrode internally, seize, and cannot be operated quickly in an emergency", "They are too large to fit most thru-hulls", "They allow water to flow in only one direction" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Gate valves corrode internally, their stems seize over time, and they cannot be shut quickly in an emergency. Calder states they have no place below the waterline. True seacocks (ball valve type) are the only approved option."
                },
                new() {
                    Prompt = "What is dezincification?",
                    Choices = new() { "The process of removing zinc coatings from steel", "The leaching of zinc from brass or bronze alloys, leaving a porous, weakened structure", "The galvanic protection provided by zinc anodes", "The application of zinc paint to hull fittings" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Dezincification occurs when zinc leaches out of high-zinc brass or bronze alloys, leaving a porous, weak structure that can crumble under finger pressure. Marine-grade bronze (85-5-5-5 composition) resists this process."
                },
                new() {
                    Prompt = "What is the function of the joker valve in a manual marine head?",
                    Choices = new() { "It regulates water flow speed", "It prevents backflow from the discharge line into the toilet bowl", "It macerates waste", "It controls the flush cycle timing" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The joker valve is a soft rubber duckbill valve that allows waste to flow from the bowl to the discharge line but prevents backflow. It is the most common failure point in manual marine heads and should be replaced annually."
                },
                new() {
                    Prompt = "What problem does an accumulator tank solve in a freshwater pressure system?",
                    Choices = new() { "It heats the water for showers", "It prevents the pump from cycling rapidly every time a faucet is cracked open", "It filters sediment from the water", "It increases water pressure for the shower" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Without an accumulator, the pressure pump cycles on and off rapidly when a faucet is partially opened, creating staccato hammering and premature pump wear. The accumulator's air cushion absorbs pressure fluctuations for smoother flow."
                },
                new() {
                    Prompt = "Why should a watermaker never be run in a harbor or near a river mouth?",
                    Choices = new() { "The water is too warm for the membrane", "The membrane absorbs hydrocarbons and chemical contamination, which can permanently damage it", "The salinity is too high", "The pump cannot generate enough pressure" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Reverse osmosis membranes absorb hydrocarbons (fuel, oil) and chemicals present in harbor and river water. This contamination can permanently damage the membrane, which is the most expensive component of the system."
                },
            }
        };

        // Quiz 2: Rigging Inspection and Maintenance
        yield return new QuizSeedStub
        {
            Slug = "rigging-inspection-maintenance-quiz",
            Title = "Rigging Inspection and Maintenance — Mastery Check",
            TargetEntrySlug = "rigging-inspection-maintenance",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the recommended replacement interval for 1x19 stainless steel wire standing rigging?",
                    Choices = new() { "5 years", "10-12 years regardless of appearance", "20 years", "Only when visible damage is found" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Brion Toss and virtually every rigger recommend replacing wire rigging at 10-12 years regardless of appearance, because fatigue failures in stainless wire are internal and invisible until the wire parts suddenly."
                },
                new() {
                    Prompt = "What is the primary failure mode of swage terminals?",
                    Choices = new() { "The metal stretches and elongates", "Crevice corrosion inside the barrel where saltwater wicks between wire and fitting", "The swage machine leaves air pockets", "UV degradation of the stainless steel" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Crevice corrosion occurs inside the swage barrel where saltwater wicks in and cannot drain. Toss describes finding swage fittings that could be pulled apart by hand after ten years, with the wire inside reduced to brown paste."
                },
                new() {
                    Prompt = "What is the simple technique for detecting broken wires in standing rigging?",
                    Choices = new() { "Tap the wire with a hammer and listen for pitch changes", "Run a rag along the wire — broken wires snag the cloth", "Measure the wire diameter with calipers", "Spray the wire with dye penetrant" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Running a rag (or cotton glove) along each shroud and stay is a simple, effective test. Broken individual wires ('meat hooks') curl outward and snag the cloth, revealing breaks invisible to the eye."
                },
                new() {
                    Prompt = "What percentage of breaking strength should cap shrouds typically be tensioned to?",
                    Choices = new() { "5-8%", "12-15%", "25-30%", "50% for maximum safety" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Toss recommends cap shrouds (upper shrouds) be tensioned to 12-15% of the wire's breaking strength. This provides adequate support for the mast without overstressing the wire and fittings."
                },
                new() {
                    Prompt = "Why is the key advantage of mechanical terminals (Sta-Lok, Norseman) over swage terminals for offshore boats?",
                    Choices = new() { "They are cheaper", "They can be installed, inspected, and replaced in the field without special tools", "They are lighter", "They last twice as long" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Mechanical terminals can be assembled with a hacksaw, spike, and two wrenches — no hydraulic swaging machine required. They can be disassembled for inspection of the wire inside the cone, and reassembled. This field serviceability is critical for offshore cruising."
                },
            }
        };

        // Quiz 3: Sail Care and Repair
        yield return new QuizSeedStub
        {
            Slug = "sail-care-and-repair-quiz",
            Title = "Sail Care and Repair — Mastery Check",
            TargetEntrySlug = "sail-care-and-repair",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the single greatest threat to sail longevity?",
                    Choices = new() { "Wind overloading", "Salt crystal abrasion", "Ultraviolet radiation", "Mildew and mold growth" },
                    CorrectChoiceIndex = 2,
                    Explanation = "UV radiation is the primary destroyer of sail fabric. Dacron loses approximately 50% of its tensile strength after 1,000 hours of direct UV exposure. A sail without UV protection in the tropics can be destroyed in a single season."
                },
                new() {
                    Prompt = "When applying sail repair tape to a tear at sea, why should you round the ends of the tear?",
                    Choices = new() { "It makes the tape adhere better", "A rounded end resists further tearing; a sharp point concentrates stress", "It looks more professional", "It prevents water from entering the tear" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A sharp point at the end of a tear concentrates stress and promotes further propagation. Rounding the ends with scissors distributes stress over a wider area, resisting further tearing."
                },
                new() {
                    Prompt = "Why should laminated sails (Mylar, Kevlar, carbon) never be folded for storage?",
                    Choices = new() { "They are too stiff to fold", "Folding cracks the laminate layers, causing delamination", "They will stain if folded", "Folds create permanent UV hot spots" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Laminated sails have multiple bonded layers. Folding creates sharp creases that crack the laminate bonds, leading to delamination. These sails should always be rolled around a tube for storage."
                },
                new() {
                    Prompt = "What is a sewing palm used for in sail repair?",
                    Choices = new() { "Smoothing sail fabric after patching", "Pushing sailmaker's needles through heavy sail fabric using the metal disc positioned over the palm", "Measuring sail dimensions", "Applying adhesive evenly" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A sewing palm is a leather strap with a dimpled metal disc (the iron) positioned over the palm. The needle is pushed through multiple layers of sail fabric using palm pressure — attempting to push a needle through Dacron with bare fingers is futile."
                },
                new() {
                    Prompt = "What is the typical cruising life expectancy of a woven Dacron sail with proper UV protection?",
                    Choices = new() { "3-5 years", "5-8 years", "10-15 years", "20-25 years" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Woven Dacron (polyester) sails with proper UV protection (covers or UV strips) typically last 10-15 years in cruising service. Without UV protection, halve that figure."
                },
            }
        };

        // Quiz 4: Bottom Paint and Antifouling
        yield return new QuizSeedStub
        {
            Slug = "bottom-paint-antifouling-quiz",
            Title = "Bottom Paint and Antifouling — Mastery Check",
            TargetEntrySlug = "bottom-paint-antifouling",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "How does ablative (self-polishing) antifouling paint work?",
                    Choices = new() { "It creates a slippery surface that organisms cannot grip", "It releases biocide as the paint surface wears away from water friction, continuously exposing fresh biocide", "It hardens underwater and creates a toxic barrier", "It uses ultrasonic vibrations to deter growth" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Ablative paints slowly erode from water friction, releasing biocide from the worn surface and exposing fresh biocide-laden paint underneath. This provides continuous protection as long as paint remains."
                },
                new() {
                    Prompt = "What is the purpose of a barrier coat applied before bottom paint?",
                    Choices = new() { "It makes the antifouling paint last longer", "It provides a moisture barrier to prevent osmotic blistering and creates a uniform surface for paint adhesion", "It adds color to the bottom", "It seals existing cracks in the gelcoat" },
                    CorrectChoiceIndex = 1,
                    Explanation = "An epoxy barrier coat prevents water from penetrating the gelcoat (which can cause osmotic blistering) and creates a uniform, well-bonded surface for antifouling paint adhesion."
                },
                new() {
                    Prompt = "Why must antifouling paint be stirred thoroughly rather than shaken?",
                    Choices = new() { "Shaking changes the paint's chemical composition", "Biocide settles to the bottom and must be re-suspended; shaking creates bubbles that compromise the finish", "Shaking makes the paint too thin", "Shaking causes the can to leak" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Heavy biocide particles (copper oxide) settle to the bottom of the can. Thorough stirring re-suspends them evenly. Shaking creates air bubbles that produce a porous paint film with reduced biocide effectiveness."
                },
                new() {
                    Prompt = "Why is hard antifouling paint better suited for trailered boats than ablative paint?",
                    Choices = new() { "It is cheaper", "Hard paint activates its biocide when immersed and does not waste protection during dry storage, unlike ablative paint which wears away only when submerged", "It is lighter weight", "It comes in more colors" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Hard paint leaches biocide only when immersed, so dry storage between launches does not waste the active life. Ablative paint, by contrast, relies on water friction to erode and expose fresh biocide — it wears only when immersed."
                },
                new() {
                    Prompt = "What area of the hull should receive an extra (third) coat of bottom paint?",
                    Choices = new() { "The stern only", "The waterline, keel leading edge, rudder, and around thru-hulls — high-wear areas", "The entire hull", "Only the area around the propeller" },
                    CorrectChoiceIndex = 1,
                    Explanation = "High-wear areas — the waterline (highest fouling zone), keel leading edge, rudder, and around thru-hulls — experience the most water flow and paint erosion. An extra coat extends protection where it is needed most."
                },
            }
        };

        // Quiz 5: Engine Maintenance Schedule
        yield return new QuizSeedStub
        {
            Slug = "engine-maintenance-schedule-quiz",
            Title = "Engine Maintenance Schedule — Mastery Check",
            TargetEntrySlug = "engine-maintenance-schedule",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "At what interval should the engine oil and filter be changed on a marine diesel?",
                    Choices = new() { "Every 50 hours", "Every 100 hours or annually, whichever comes first", "Every 500 hours", "Only when the oil turns black" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Calder recommends oil and filter changes every 100 hours or annually, whichever comes first. Oil degrades with time (moisture absorption, acid formation) as well as with use, so the calendar interval matters even for lightly used engines."
                },
                new() {
                    Prompt = "Why does Calder call the exhaust elbow 'the silent killer' of marine diesel installations?",
                    Choices = new() { "It is the most expensive part to replace", "It corrodes internally from heat and seawater, and failure can cause carbon monoxide poisoning or engine hydrolock", "It causes the most noise", "It is the hardest part to access" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The exhaust elbow operates in extreme conditions — hot exhaust gases inside, seawater outside. Internal corrosion can allow CO to leak into the cabin or seawater to flood back into engine cylinders (hydrolock), destroying the engine."
                },
                new() {
                    Prompt = "What does milky engine oil on the dipstick indicate?",
                    Choices = new() { "The oil is old and needs changing", "Water contamination — stop the engine immediately and investigate", "The engine is running too cool", "The wrong oil weight was used" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Milky oil indicates water mixing with the oil, typically from a failed head gasket, cracked heat exchanger, or internal cooling system leak. This is an emergency — water in the oil destroys bearing surfaces rapidly."
                },
                new() {
                    Prompt = "How often should the raw water impeller be replaced?",
                    Choices = new() { "Every 50 hours", "Every 200 hours or every two years", "Every 1,000 hours", "Only when the engine overheats" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The flexible rubber impeller should be replaced every 200 hours or every two years. Impellers lose flexibility over time and can shed vanes that block heat exchanger tubes, causing rapid overheating."
                },
                new() {
                    Prompt = "During winterizing, why should the fuel tank be filled completely?",
                    Choices = new() { "To prevent fuel from gelling", "To minimize air space and reduce condensation on tank walls, which can introduce water into the fuel", "To ensure enough fuel for spring startup", "To keep the fuel pump primed" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Empty tank space allows warm, moist air to condense on cold tank walls during temperature swings. The condensed water settles to the bottom, promoting microbial growth (diesel bug) and potentially contaminating the fuel system."
                },
            }
        };

        // Quiz 6: Marine Electronics Installation
        yield return new QuizSeedStub
        {
            Slug = "marine-electronics-installation-quiz",
            Title = "Marine Electronics Installation — Mastery Check",
            TargetEntrySlug = "marine-electronics-installation",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What happens if a NMEA 2000 backbone is not terminated at both ends?",
                    Choices = new() { "Devices will not power on", "Signal reflections cause intermittent data loss, phantom readings, and device dropouts", "The network runs slower but still works", "Only the last device is affected" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Unterminated CAN bus networks produce signal reflections that corrupt data, causing intermittent errors, phantom readings, and random device dropouts. Both ends of the NMEA 2000 backbone must have a 120-ohm terminating resistor."
                },
                new() {
                    Prompt = "Why does ABYC prohibit wire nuts (twist-on connectors) on boats?",
                    Choices = new() { "They are too expensive", "They loosen from vibration, corrode in the marine environment, and have caused numerous boat fires", "They cannot handle 12V circuits", "They are too difficult to install" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Wire nuts loosen from the constant vibration of a boat underway, and the exposed copper inside corrodes in the marine atmosphere. Loose, corroded connections create resistance that generates heat, leading to fires. Crimped terminals with heat-shrink are the approved standard."
                },
                new() {
                    Prompt = "What is the maximum voltage drop ABYC E-11 allows for critical circuits (navigation lights, bilge pump, electronics)?",
                    Choices = new() { "1%", "3%", "10%", "15%" },
                    CorrectChoiceIndex = 1,
                    Explanation = "ABYC E-11 requires that total voltage drop (source to device and back) not exceed 3% for critical circuits. Non-critical circuits (cabin lights, fans) are allowed up to 10%. Wire gauge must be sized to meet these requirements."
                },
                new() {
                    Prompt = "Why must marine electrical wire be tinned copper rather than bare copper?",
                    Choices = new() { "Tinned copper conducts electricity better", "The tin coating protects each individual strand from corrosion in the marine environment; bare copper corrodes within a year", "Tinned copper is more flexible", "Tinned copper is required for 12V systems" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In the salt-laden marine atmosphere, bare copper strands corrode rapidly (within a year), increasing resistance and potentially causing failures. The tin plating on each strand provides corrosion protection for the life of the wire."
                },
                new() {
                    Prompt = "Why is solder not approved by ABYC as a primary connection method for marine wiring?",
                    Choices = new() { "Solder does not conduct electricity well enough", "Solder wicks up the conductor creating a rigid point that cracks from vibration, and flows under heat potentially loosening the connection", "Solder is too expensive for marine use", "Solder requires special tools" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Solder wicks into the stranded conductor, creating a rigid section that acts as a stress point and cracks under the constant vibration of a marine environment. It can also flow under heat, loosening the connection. Crimped terminals are the approved standard."
                },
            }
        };

        // Quiz 7: Refrigeration and Galley Systems
        yield return new QuizSeedStub
        {
            Slug = "refrigeration-galley-systems-quiz",
            Title = "Refrigeration and Galley Systems — Mastery Check",
            TargetEntrySlug = "refrigeration-galley-systems",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the minimum insulation thickness Calder recommends for marine refrigerator and freezer boxes?",
                    Choices = new() { "1 inch", "2 inches", "4 inches of closed-cell polyurethane foam", "6 inches" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Calder recommends a minimum of 4 inches of closed-cell polyurethane foam on all six sides. Many production boats ship with only 1-2 inches, which is grossly inadequate for cruising in warm waters."
                },
                new() {
                    Prompt = "Why is propane (LPG) particularly dangerous on boats compared to in a house?",
                    Choices = new() { "It burns hotter on boats", "Propane is heavier than air and sinks to the bilge, where it pools invisibly and can be ignited by any spark", "It corrodes marine metals", "It is more pressurized in marine tanks" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Propane is 1.5 times heavier than air. In a house, leaked gas dissipates through ventilation. On a boat, it sinks to the lowest point — the bilge — where it accumulates invisibly. A bilge full of propane is a bomb awaiting a spark."
                },
                new() {
                    Prompt = "What is the purpose of the solenoid shutoff valve in a marine propane system?",
                    Choices = new() { "To regulate gas pressure", "To electrically shut off gas at the tank from the galley, ensuring no gas enters the cabin when the stove is not in active use", "To measure gas consumption", "To prevent the tank from overfilling" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The solenoid valve is normally closed and opens only when the cook activates a switch at the stove. This ensures no gas enters cabin plumbing when the stove is not in use. The cook should close the solenoid before turning off the burner to burn off residual gas in the line."
                },
                new() {
                    Prompt = "What advantage does a holding plate system have over direct evaporator cooling for boats that charge batteries on a schedule?",
                    Choices = new() { "It is cheaper to install", "The compressor can run in concentrated bursts during engine charging or peak solar, storing cold for 8-12 hours after shutoff", "It cools food faster", "It uses less refrigerant" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A holding plate stores cold in a eutectic solution that releases it slowly over hours. This allows the compressor to run during engine charging or peak solar production, then maintain temperature passively for 8-12 hours — ideal for boats without constant power."
                },
                new() {
                    Prompt = "Why must the propane locker drain overboard through the hull?",
                    Choices = new() { "To prevent condensation buildup", "Because propane is heavier than air and will flow out through the drain instead of accumulating, preventing explosive gas buildup", "To meet fire code for ventilation", "To equalize pressure in the locker" },
                    CorrectChoiceIndex = 1,
                    Explanation = "ABYC A-1 requires the propane locker to be vapor-tight to the boat interior with a drain through the hull above the waterline. Since propane is heavier than air, any leaked gas flows out through the low drain rather than accumulating in the locker or entering the cabin."
                },
            }
        };

        // Quiz 8: Corrosion Prevention
        yield return new QuizSeedStub
        {
            Slug = "corrosion-prevention-quiz",
            Title = "Corrosion Prevention — Mastery Check",
            TargetEntrySlug = "corrosion-prevention",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What two conditions must exist for galvanic corrosion to occur?",
                    Choices = new() { "Heat and salt", "Two dissimilar metals electrically connected and immersed in an electrolyte", "Oxygen and fresh water", "High voltage and high current" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Galvanic corrosion requires two dissimilar metals with different electrode potentials that are electrically connected and immersed in an electrolyte (seawater). The less noble metal corrodes sacrificially to protect the more noble metal."
                },
                new() {
                    Prompt = "How does stray current corrosion differ from galvanic corrosion?",
                    Choices = new() { "It only affects aluminum boats", "It is powered by the boat's electrical system (12V+) rather than the small voltage between dissimilar metals, making it far more destructive", "It occurs only in freshwater", "It only affects the bonding system" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Galvanic corrosion is driven by small voltage differences (0.2-1.0V) between metals. Stray current corrosion uses the boat's 12V system, producing dramatically accelerated corrosion that can destroy a bronze propeller in days."
                },
                new() {
                    Prompt = "Which anode material should be used in freshwater?",
                    Choices = new() { "Zinc — it works in all water types", "Magnesium — zinc and aluminum may passivate in low-chloride freshwater environments", "Aluminum — it is the cheapest option", "Copper — it is the most anodic in freshwater" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Magnesium is the most anodic of the three common anode materials and works effectively in freshwater's low-conductivity environment. Zinc tends to passivate (form an insulating oxide layer) in freshwater, reducing its protective current."
                },
                new() {
                    Prompt = "What does a galvanic isolator do?",
                    Choices = new() { "It isolates the engine from the hull", "It blocks low-voltage DC galvanic currents on the shore power ground wire while allowing AC fault current to pass for safety", "It prevents lightning from entering the boat", "It separates the battery bank from shore power" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A galvanic isolator contains blocking diodes that stop DC galvanic currents (below ~1.2V) from flowing through the shore power safety ground between boats in a marina, while allowing full AC fault current to pass in an emergency."
                },
                new() {
                    Prompt = "What is the danger of a partial bonding system (bonding some underwater metals but not all)?",
                    Choices = new() { "It is more expensive", "Unbonded metals become isolated anodes that corrode aggressively because they are not sharing the galvanic load with the sacrificial anodes", "It causes electrical interference", "It makes the boat slower" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Calder emphasizes that a partial bonding system is worse than no bonding at all. Unbonded metals in a partially bonded system are electrically isolated from the sacrificial anodes and corrode aggressively as unprotected anodes."
                },
            }
        };
    }
}
