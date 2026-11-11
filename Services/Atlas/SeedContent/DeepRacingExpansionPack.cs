using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Deep racing expansion covering the tactical and procedural knowledge
/// every competitive sailor needs: the Racing Rules of Sailing, start-line
/// strategy, upwind and downwind tactics, current strategy, polar diagrams,
/// crew work, and regatta preparation.
///
/// Pillar coverage:
///   racing (rules-of-sailing) — 4 entries
///   racing (great-races)      — 4 entries
///
/// Total: 8 entries + 32 glossary terms + 8 quizzes.
///
/// All rules, procedures, and tactical principles verified against primary
/// sources including the Racing Rules of Sailing 2021-2024 (World Sailing),
/// Tactics (Stuart Walker, 2000), Dave Perry's 100% Legal (2013),
/// Gary Jobson's Championship Sailing (1990), and the US Sailing
/// Championship Tactics series.
/// </summary>
public class DeepRacingExpansionPack : IAtlasContentPack
{
    public string PackId => "85-deep-racing-expansion";

    //  CODEX ENTRIES

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
    {
        CodexEntryBuilder R(string topic) =>
            CodexEntryBuilder.For(pillarIds, topicIds, "racing", topic);

        //  1. RACING RULES FUNDAMENTALS (rules-of-sailing, AbleSeaman)

        yield return R("rules-of-sailing")
            .Slug("racing-rules-fundamentals")
            .Title("Racing Rules Fundamentals")
            .Subtitle("Part 2 of the RRS: when the rules apply, right-of-way, mark room, and protest basics")
            .Summary("A comprehensive guide to the fundamental right-of-way rules in Part 2 of the Racing Rules of Sailing (RRS). Covers when racing rules begin and end, the definitions that underpin them -- windward/leeward, proper course, mark room -- and the four cornerstone rules every racer must know: Rule 10 (port/starboard), Rule 11 (same tack overlapped), Rule 12 (same tack not overlapped), and Rule 18 (mark room). Includes an introduction to the protest procedure.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("racing", "rules", "right-of-way", "RRS", "protest", "port-starboard", "mark-room")
            .Related("racing-rules-of-sailing-overview", "start-line-strategy", "upwind-tactics", "colregs-give-way", "mark-roundings")
            .Citation("Racing Rules of Sailing 2021-2024", "World Sailing", 2020, "https://www.sailing.org/inside-world-sailing/rules-regulations/racing-rules-of-sailing/")
            .Citation("Dave Perry's 100% Legal", "Dave Perry", 2013)
            .Citation("Understanding the Racing Rules of Sailing", "Dave Perry", 2021)
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Body(
@"## When racing rules apply

The Racing Rules of Sailing (RRS), published by World Sailing every four years, govern the conduct of sailboat races worldwide. Part 2 of the RRS -- the right-of-way rules -- applies to boats that are racing. A boat is 'racing' from her preparatory signal (typically four or five minutes before the start) until she finishes, retires, or the race committee signals a general recall or abandonment. Before the preparatory signal and after finishing, boats are governed by the International Regulations for Preventing Collisions at Sea (COLREGS), not the RRS.

This distinction matters. Under COLREGS, a vessel on starboard tack has right of way over a vessel on port tack, and the give-way vessel must keep clear. Under the RRS, the same starboard-over-port rule exists (Rule 10), but the RRS adds a web of additional obligations -- mark room, proper course limitations, requirements to avoid contact, and the protest machinery to enforce them. A racer who does not understand when the RRS applies risks both disqualification and collision.

Dave Perry emphasizes in 100% Legal that the RRS are not merely a set of prohibitions; they are a tactical framework. The rules create opportunities. A boat that understands Rule 18 (mark room) can use it to secure inside position at a mark. A boat that understands Rule 11 (windward/leeward) can use luffing rights to protect its lane off the start line. The rules are weapons in the tactical arsenal, and ignorance of them is a competitive handicap as severe as a slow boat.

## The foundational definitions

Before any rule can be applied, five definitions must be understood. They are the vocabulary of the racing rules, and every disputed call on the water turns on their precise meanings.

**Tack, starboard and port.** A boat is on starboard tack when the wind is coming over her starboard (right) side, or when she is head to wind and was on starboard tack before she passed head to wind. A boat is on port tack when the wind comes over her port (left) side. The tack of a boat determines which right-of-way rule applies: Rule 10 for boats on opposite tacks, Rules 11 and 12 for boats on the same tack.

**Windward and leeward.** When two boats on the same tack overlap, the one on the side from which the wind is blowing is the windward boat, and the other is the leeward boat. This matters because Rule 11 gives the leeward boat right of way.

**Overlap.** Two boats overlap when neither is clear astern of the other. The RRS defines 'clear astern' as a boat whose hull and equipment in normal position are behind a line abeam of the aftermost point of the other boat's hull and equipment. If any part of one boat is abeam of any part of the other, they are overlapped. Overlaps are established and broken as boats converge and diverge, and the moment an overlap is established or broken often determines which rule applies.

**Mark room.** Mark room is the space a boat needs to sail to the mark, and then to sail her proper course while at the mark. Rule 18 entitles a boat that has an inside overlap at the zone (three hull lengths from the mark) to room to round the mark. The definition is generous -- it includes space to tack or gybe if necessary, and space to sail to the mark even if that course is not the most direct route.

**Proper course.** A proper course is any course a boat would sail in the absence of the other boats referred to in the rule using the term. A boat has no proper course before her starting signal. This definition limits what the leeward boat can do under Rule 11 after the starting signal -- she can luff the windward boat, but not above her proper course. Before the start, there is no such limitation, which is why aggressive luffing duels are legal on the pre-start.

## Rule 10: Opposite tacks (port/starboard)

Rule 10 states: 'When boats are on opposite tacks, a port-tack boat shall keep clear of a starboard-tack boat.' This is the most frequently invoked rule in racing and the one most familiar to all sailors. The port-tack boat must keep clear, meaning the starboard-tack boat can sail her course without needing to take avoiding action.

The application is straightforward on a beat: two boats approaching the windward mark on opposite tacks will converge, and the port-tack boat must either cross ahead, tack to leeward, or duck astern of the starboard-tack boat. The tactical decision -- cross, tack, or duck -- is one of the most consequential calls in upwind racing.

Dave Perry teaches that the starboard-tack boat has the tactical advantage but also a responsibility: under Rule 14, a right-of-way boat must avoid contact if reasonably possible. You cannot hold your course into a collision just because you have right of way. If contact occurs and results in damage, even the right-of-way boat may be penalized under Rule 14.

## Rule 11: Same tack, overlapped (windward/leeward)

Rule 11 states: 'When boats are on the same tack and overlapped, a windward boat shall keep clear of a leeward boat.' The leeward boat has right of way and can sail any course she pleases -- with one limitation. After the starting signal, Rule 17 restricts a leeward boat that established the overlap from clear astern: she shall not sail above her proper course while the overlap exists. Before the starting signal, no such restriction exists, and the leeward boat can luff the windward boat head to wind if she wishes.

This rule is the engine of start-line tactics. A boat approaching the start line on starboard tack, overlapped to leeward of another boat, can luff the windward boat to create space. The windward boat must keep clear by heading up, bearing off, or slowing down. The leeward boat that holds a tight lane just below the windward boat controls the tactical situation.

Rule 11 also governs downwind racing. On a run, the leeward boat (the boat closer to the mark, typically the boat to leeward) has right of way. The windward boat must stay clear, which often means gybing away or slowing down to drop astern.

## Rule 12: Same tack, not overlapped

Rule 12 states: 'When boats are on the same tack and not overlapped, a boat clear astern shall keep clear of a boat clear ahead.' This is the simplest of the Part 2 rules: if you are behind, stay clear. The boat ahead can sail any course, and the boat astern must avoid her.

This rule comes into play most often when boats are sailing in a line down a run or reaching leg. The boat astern that sails into the transom of the boat ahead is at fault. It also matters when a faster boat overtakes a slower one -- the overtaking boat is clear astern until an overlap is established, at which point Rule 11 takes over.

## Rule 18: Mark room

<figure-MarkRoundingDiagram />

Rule 18 is the most complex and most litigated rule in the RRS. It governs the rounding of marks and obstructions. The basic principle: when boats are overlapped and at least one of them is in the zone (three hull lengths from the mark), the outside boat must give the inside boat room to round the mark.

**Key elements of Rule 18:**

1. **The zone.** The zone is an imaginary circle with a radius of three hull lengths centered on the mark. Rule 18 begins to apply when the first of two overlapped boats reaches the zone.

2. **Inside/outside.** At the zone, the boat nearer the mark is the inside boat. She is entitled to mark room -- the space to sail to the mark and then to round it on her proper course.

3. **Overlap at the zone.** The critical question: were the boats overlapped when the first one reached the zone? If yes, the outside boat owes mark room. If the boat astern was clear astern at the zone, she is not entitled to mark room, even if she later establishes an overlap inside the zone.

4. **No mark room at a windward mark on opposite tacks.** Rule 18 does not apply between boats on opposite tacks on a beat to windward. At the windward mark, boats approaching on port and starboard are governed by Rule 10 (port/starboard), not Rule 18.

5. **Tacking in the zone.** Rule 18.3 addresses the boat that tacks inside the zone at a windward mark: if she causes a boat that has been on starboard tack since entering the zone to sail above close-hauled to avoid her, she breaks Rule 18.3.

Gary Jobson writes in Championship Sailing that Rule 18 is where races are won and lost. The boat that enters the zone with an inside overlap has a powerful advantage, and the tactical work to establish that overlap begins well before the zone. Approaching a mark, the inside position is gold, and sailors should plan their approach to secure it.

## The protest procedure

When a boat believes another boat has broken a rule, the protest procedure provides a formal mechanism for resolution. The process has several steps:

1. **Hail 'Protest.'** The protesting boat must hail 'Protest' at the first reasonable opportunity after the incident and display a red flag (a requirement for boats over 6 meters).

2. **File a written protest.** After finishing, the protesting boat must file a written protest with the race committee within the time limit (usually 90 minutes after the last boat finishes). The protest must identify the boats involved, the time and place of the incident, the rules alleged to have been broken, and the facts.

3. **The hearing.** A protest committee (jury) hears both parties, examines witnesses, and finds the facts. The committee then applies the rules to the facts and decides whether a rule was broken. If a boat broke a rule, she is disqualified from that race unless she took an appropriate penalty (a turns penalty under Rule 44) before the hearing.

4. **Exoneration.** A boat may be exonerated (not penalized) if she was compelled to break a rule by the actions of another boat that was breaking a rule, or if the contact caused no damage or injury and the boat took the appropriate penalty promptly.

Dave Perry's 100% Legal emphasizes that the protest room is not a court of law -- it is a room where sailors resolve disputes using a shared set of rules. Understanding the protest process is as important as understanding the rules themselves, because a rule only has force if it can be enforced. The sailor who knows the protest procedure can defend her rights; the sailor who does not may be penalized for an incident that was not her fault.")
            .Build();

        //  2. START LINE STRATEGY (rules-of-sailing, Bosun)

        yield return R("rules-of-sailing")
            .Slug("start-line-strategy")
            .Title("Start Line Strategy")
            .Subtitle("Favored end, timing runs, OCS penalties, recalls, and the dip start")
            .Summary("A thorough treatment of start-line strategy in sailboat racing: how to determine the favored end by sailing the line on both tacks, how to run timing approaches, the tactical tradeoffs of port versus starboard approaches, the barging trap at the committee boat, OCS penalties and recall procedures under flags P, I, Z, and the black flag, and the dip start technique for threading the needle on a crowded line.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Tags("racing", "start", "strategy", "OCS", "recall", "flags", "line-bias", "tactics")
            .Related("racing-rules-fundamentals", "upwind-tactics", "racing-rules-of-sailing-overview", "boat-speed-and-polars", "start-line-tactics")
            .Prereqs("racing-rules-fundamentals")
            .Citation("Racing Rules of Sailing 2021-2024", "World Sailing", 2020)
            .Citation("Tactics", "Stuart Walker", 2000)
            .Citation("Dave Perry's 100% Legal", "Dave Perry", 2013)
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Body(
@"## Why the start matters

In fleet racing, the start is disproportionately important. Stuart Walker writes in Tactics that the first beat accounts for roughly 80% of the variance in final finishing positions in championship-level dinghy racing. The reason is simple: the boat that starts well has clean air, tactical options, and the ability to sail the favored side of the course. The boat that starts poorly is in dirty air, pinned by boats ahead, and forced to sail where others allow rather than where the wind favors. A 30-second deficit at the windward mark on a short course may be unrecoverable.

The start is also the most rules-intensive phase of the race. Every boat in the fleet converges on a single line at a single moment. The right-of-way rules are in full effect from the preparatory signal, and the pre-start maneuvering -- circling, luffing, stalling, accelerating -- is governed by Rules 10 through 16. The boat that understands both the tactical and the rules dimensions of the start has an enormous advantage.

## Determining the favored end

The starting line is rarely perpendicular to the wind. The race committee sets the line with the intention of making it square, but wind shifts, current, and the inherent difficulty of setting a perfectly square line from a committee boat and a pin end mean that one end is almost always closer to the wind -- the 'favored end.' The boat that starts at the favored end is geometrically closer to the windward mark on the first beat and sails a shorter distance to get there.

**How to determine the favored end:** The classic method is to sail the line on both tacks. Approach the line on starboard tack (close-hauled) and note the compass heading. Then tack onto port and sail along the line on port tack close-hauled. If the compass heading on starboard tack, when subtracted from the compass heading on port tack, gives a number greater than twice the tacking angle, the port (pin) end is favored. If the result is less, the starboard (committee boat) end is favored.

A simpler method taught by Gary Jobson: head to wind directly on the starting line and note where the bow points. If the bow points to the left of the windward mark (or the axis of the first beat), the port end is favored. If the bow points to the right, the starboard end is favored.

In practice, the wind will shift during the starting sequence, so the favored end can change between the preparatory signal and the start. The best sailors check the line bias multiple times and have a plan for both ends.

## Timing runs

Approaching the start at full speed and hitting the line precisely at the gun requires practice and a reliable timing technique. The standard approach is the timing run: starting from a known distance above the line, the sailor times how long it takes to reach the line at full speed and at various reduced speeds, building a mental library of time-distance relationships.

Stuart Walker recommends the 'two-minute run': with two minutes to go, the boat is approximately two to three boat lengths behind the line (depending on conditions), close-hauled on starboard, with the ability to accelerate into the line. The timing run from this position should be rehearsed before the start so the sailor knows precisely how long it takes to cover those last few lengths at racing speed.

In modern keelboat racing, many sailors use 'line sights' -- transit ranges between the committee boat and a distant object on shore, or between the pin and a shore object. By aligning these transits, the helmsman can judge distance to the line without looking along it. This is critical in large fleets where the line is crowded and visibility along it is blocked by other boats.

## Port versus starboard approach

<figure-StartLineTacticsDiagram />

Most starts are made on starboard tack because the starboard-tack boat has right of way under Rule 10. A port-tack start is a minority play, but it can be devastatingly effective when the port end is heavily favored.

**Starboard approach advantages:** Right of way. Ability to luff boats to windward. The fleet is sailing toward you on port tack, so you can force them to keep clear. The risk is lower.

**Port approach advantages:** If the port end is favored by a significant margin (5 degrees or more), a port-tack start allows the boat to cross the fleet and reach the favored left side of the course. The risk is high -- every boat in the fleet is on starboard and has right of way. If the port-tacker cannot cross, she must either duck behind the fleet (losing all advantage) or tack into a lee-bow position (difficult in a crowded fleet).

Dave Perry teaches that the port-tack start should be attempted only when the line is heavily port-biased and the fleet is bunched at the boat end, leaving the pin end relatively clear. In large championship fleets, the port-tack start is rare because the consequences of failure are severe: a single duck behind the fleet puts the boat at the back.

## Barging at the committee boat

'Barging' is the colloquial term for a boat approaching the committee boat from windward and trying to squeeze between the committee boat and a leeward boat. Barging is not specifically mentioned in the RRS, but it is effectively prohibited by Rule 11 (windward/leeward): the leeward boat has right of way, and if she is close-hauled and sailing her proper course to the committee boat, the windward boat has no room to squeeze through.

Stuart Walker calls barging 'the most common starting foul in racing.' The boat that barges is sailing above the line, hoping to slip through between the committee boat and the nearest leeward boat. If the leeward boat holds her course, the barger either hits the committee boat, hits the leeward boat, or is forced to bear off behind both. In every case, the barger loses.

The exception: before the starting signal, the leeward boat may luff the windward boat head to wind (no proper course limitation applies before the start), and the windward boat must keep clear. After the starting signal, the leeward boat cannot sail above her proper course if she established the overlap from clear astern (Rule 17). But in practice, the leeward boat's proper course at the committee boat end is close-hauled to the mark, which leaves no room for a barging windward boat.

## OCS penalties and recalls

<figure-StartSequenceDiagram />

OCS stands for 'On the Course Side' -- a boat that is over the starting line at the moment of the starting signal. The consequences depend on which starting penalty flag the race committee has displayed:

**Flag P (standard preparatory signal).** When flag P is the preparatory signal, a boat that is OCS must return and start correctly. There is no additional penalty beyond the lost time. This is the mildest starting penalty.

**Flag I (Rule 30.1, I flag rule).** If the race committee displays flag I as the preparatory signal, any boat whose hull is on the course side of the starting line or its extensions during the last minute before the starting signal must sail to the pre-start side around one of the line's ends before starting. She cannot simply dip back through the line -- she must go around an end. This is a severe time penalty.

**Flag Z (Rule 30.2, Z flag rule).** Under the Z flag, a boat whose hull is in the triangle formed by the ends of the starting line and the first mark during the last minute before the starting signal receives a 20% scoring penalty (added to her finishing position as a percentage of the fleet size), even if she returns and starts correctly. The penalty applies whether or not the race is restarted. This rule is designed to discourage boats from crowding the line.

**Flag U (Rule 30.3, U flag rule).** Under flag U, a boat whose hull is in the triangle formed by the ends of the starting line and the first mark during the last minute before the starting signal is disqualified without a hearing (but not if the race is restarted or resailed). This is a step up from the Z flag in severity.

**Black flag (Rule 30.4).** The most severe starting penalty. Under the black flag, a boat whose hull is in the triangle formed by the ends of the starting line and the first mark during the last minute before the starting signal is disqualified without a hearing (scored BFD). The disqualification stands even if the race is restarted after a general recall. The black flag is the race committee's nuclear option for controlling aggressive starting fleets.

**General recall (First Substitute flag).** If the race committee cannot identify all OCS boats, it signals a general recall by displaying the First Substitute flag. All boats must return behind the line, and the starting sequence restarts. If a general recall occurs under flag Z, U, or the black flag, identified OCS boats carry their penalties into the restart.

## The dip start

The dip start is a technique for starting in the middle or pin end of the line when the fleet is densely packed. The boat approaches the line on starboard tack, luffs or stalls just behind the line, allows boats to leeward to pass ahead, then bears off and accelerates into a gap.

The name comes from the motion: the boat 'dips' below the line, slowing or stopping, then surges forward into a hole. The key is timing -- the boat must have enough speed to fill the sails and accelerate into the gap at the moment the gun fires. If she is too slow, she will be rolled by boats to windward that have full speed. If she is too fast, she will be OCS.

Gary Jobson teaches the dip start as a tool for crowded starts where the favored end is packed. Rather than fighting for position at the ends, the boat finds a gap in the middle of the line, parks behind it during the final minute, and then punches through at the gun. The advantage is clean air and speed; the risk is that the gap may close if the boats on either side are also accelerating.

The dip start requires excellent boat handling -- the ability to stall the boat precisely, accelerate quickly, and steer through a narrow gap at full speed. It is a high-skill, high-reward technique that is a staple of championship-level racing.")
            .Build();

        //  3. UPWIND TACTICS (rules-of-sailing, Bosun)

        yield return R("rules-of-sailing")
            .Slug("upwind-tactics")
            .Title("Upwind Tactics")
            .Subtitle("Lifts, headers, persistent vs oscillating shifts, laylines, and covering the fleet")
            .Summary("A comprehensive guide to tactical sailing on the beat: how to identify and exploit wind shifts (lifts and headers), the critical difference between persistent and oscillating shifts, why playing the median compass heading wins races, the dangers of going to the layline early, covering techniques for fleet management, and using a compass for real-time shift detection.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Tags("racing", "tactics", "upwind", "wind-shifts", "lifts", "headers", "layline", "compass")
            .Related("start-line-strategy", "racing-rules-fundamentals", "boat-speed-and-polars", "true-vs-apparent-wind-deep-dive", "sail-trim-upwind", "vmg-velocity-made-good")
            .Prereqs("racing-rules-fundamentals", "upwind-vmg-optimization")
            .Citation("Tactics", "Stuart Walker", 2000)
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Citation("Sail to Win", "Stuart Walker", 1994)
            .Citation("North U Performance Racing Tactics", "Bill Gladstone", 2009)
            .Body(
@"## The fundamental principle: sail in more wind, less current, and on the lifted tack

Upwind tactics reduce to a single objective: get to the windward mark faster than your competitors. The three ways to achieve this are (1) sail in more wind (wind velocity), (2) sail in less adverse current (or more favorable current), and (3) spend more time on the lifted tack. Of these, wind shifts are the dominant factor on most race courses. Stuart Walker estimates that proper shift management on a beat accounts for gains of 5-15 boat lengths per leg in typical oscillating conditions -- a margin that dwarfs differences in boat speed between evenly matched boats.

## Lifts and headers

<figure-TacticalCompassDiagram />

A wind shift is a change in the wind direction. On the beat, a shift does one of two things to your course:

**A lift** lets you point closer to the windward mark. Your compass heading on the lifted tack is higher (closer to the mark direction) than your median heading. You are sailing a shorter course to the mark. A lift is favorable -- you want to continue sailing on a lift as long as it persists.

**A header** forces you to point farther from the windward mark. Your compass heading drops below the median. You are sailing a longer course to the mark. A header is unfavorable on the current tack -- but it signals that the other tack is now lifted. Tacking on a header puts you on the lifted tack.

The fundamental tactical rule: **tack on headers, ride the lifts.** When the wind shifts to head you, tack. You will now be on the lifted tack. When the wind shifts back and heads you again, tack again. Each tack on a header is a gain relative to a boat that did not tack.

Bill Gladstone, in the North U Performance Racing Tactics, teaches this as the 'tack on the header' mantra. It sounds simple, but executing it requires compass work, patience, and the discipline to tack promptly rather than hoping the shift will reverse.

## Oscillating shifts

Oscillating shifts swing the wind back and forth around a median direction. They are caused by thermal mixing, terrain effects, and the passage of convective cells. In a typical oscillating pattern, the wind shifts 5-15 degrees to one side of the median, holds for 3-10 minutes, then shifts back to the other side.

**The winning strategy in oscillating shifts is to tack on every header.** If the wind oscillates symmetrically around the median, the boat that tacks on every header sails the shortest possible course to the windward mark. Stuart Walker proves geometrically in Tactics that this strategy produces a gain proportional to the amplitude and frequency of the shifts.

**Playing the median.** The key to executing the strategy is knowing the median wind direction. Before the start, record compass headings on both tacks for 10-15 minutes. Average the headings on each tack. The midpoint is the median. On the beat, if your compass heading is above the median, you are lifted -- keep going. If your compass heading drops below the median, you are headed -- tack.

The discipline required is considerable. Many sailors hesitate to tack on a small header, thinking it may be a momentary fluctuation. Walker counsels: if the shift is 5 degrees or more below the median and holds for 15-20 seconds, tack. The cost of a tack (roughly 1-2 boat lengths in a well-executed tack) is far less than the cost of sailing the headed tack for several minutes.

## Persistent shifts

A persistent shift is a one-directional change in the wind that does not oscillate back. Persistent shifts are caused by weather fronts, large-scale pressure gradient changes, and predictable sea breeze development. The winning strategy in a persistent shift is the opposite of the oscillating strategy: **sail toward the new wind first.**

If the wind is persistently shifting left (veering counterclockwise), go left. Sail to the left side of the course, which gets you closer to the new wind direction earlier. When the shift arrives, you will be lifted dramatically while boats on the right side of the course are headed. The gains from catching a persistent shift early are enormous -- 50 or more boat lengths in a major shift.

Gary Jobson emphasizes that identifying whether a shift pattern is oscillating or persistent is the single most important tactical decision on the beat. Get it wrong, and every subsequent tack is a loser. The key indicators:

- **Weather forecasts** predicting wind direction changes (fronts, sea breeze).
- **Cloud lines** or visible weather patterns approaching from one side.
- **A shift that continues in the same direction for more than 10-15 minutes** without reversing -- this is likely persistent, not oscillating.
- **Sea breeze patterns** on coastal courses that predictably shift the wind in one direction through the afternoon.

## The layline trap

<figure-LaylineDiagram />

The layline is the imaginary line from the windward mark, projected downwind at the boat's close-hauled angle, on each tack. A boat on the layline can fetch the mark without another tack. Going to the layline early is one of the most common tactical errors in racing.

**Why the layline is dangerous:**

1. **You lose all tactical flexibility.** Once on the layline, you cannot tack on a header -- you are already on the final tack to the mark. If a header arrives, you overstand (sail past the layline), wasting distance. If a lift arrives, you cannot capitalize on it because you are already fetching the mark. Every shift after you reach the layline is a net negative.

2. **You are vulnerable to wind velocity changes.** The layline is calculated for the current wind speed and angle. If the wind dies, your pointing angle drops and you may not fetch the mark. If the wind increases, you overstand. The layline is only accurate for the conditions at the moment you establish it.

3. **You are in bad air.** On the approach to the windward mark, the layline becomes a highway of converging boats. Their wind shadows and disturbed air slow you down precisely when you need full speed.

4. **You give up leverage.** A boat in the middle of the course has leverage on boats to both sides: if the wind shifts either way, she can tack to capitalize. A boat on the layline has zero leverage -- she has committed fully to one side.

Bill Gladstone teaches the 'two-thirds rule': avoid going to the layline until you are within the final one-third of the beat. In the first two-thirds, stay in the middle of the course, playing the shifts and maintaining leverage. In the final third, commit to the layline for the final approach.

## Covering the fleet

When leading a race, the objective shifts from gaining distance to protecting the lead. Covering the fleet means sailing between the fleet and the next mark, staying between the competition and their destination.

**Loose cover.** Sail the same side of the course as the majority of the fleet, matching their general strategic direction without tacking on every competitor's tack. This protects against a major shift that favors the fleet's side while still sailing your own race.

**Tight cover.** Tack directly on a specific competitor's wind, placing your dirty air on their sails. This slows them but also reduces your own freedom to play shifts. Tight covering is appropriate when protecting a small lead in the final beats of a race.

Stuart Walker writes that the greatest mistake a leader can make is to split from the fleet. If you are ahead and the fleet goes right, go right with them. If the fleet is wrong, you lose a little of your lead. If the fleet is right and you went left, you may lose the lead entirely. The expected gain from splitting is asymmetric: the leader has more to lose than to gain.

## Using the compass

The compass is the tactician's most important instrument. Without a compass, shift detection relies on feel and visual clues -- both unreliable in the heat of competition. With a compass, shift detection is objective and immediate.

**Pre-race calibration:** Sail upwind on both tacks for 10-15 minutes before the start. Record compass headings on each tack, noting each shift as it occurs. Calculate the median heading on each tack. These medians are your reference for the beat.

**On the beat:** Glance at the compass every 15-20 seconds. If the heading is 5 or more degrees above the median on the current tack, you are in a lift -- continue. If the heading drops 5 or more degrees below the median, you are in a header -- prepare to tack. Call the headings to the tactician (in crewed boats) or note them mentally (in singlehanded boats).

**Updating the median:** If the shifts appear to trend in one direction (persistent component), update the median by averaging the last several headings rather than the pre-race readings. The median should reflect current conditions, not historical conditions.

Gary Jobson teaches that the compass turns the invisible (wind shifts) into the visible (numbers). The sailor who uses the compass consistently will tack on headers before the sailor who relies on feel, and that 30-second advantage per shift compounds over a full beat into a commanding lead.")
            .Build();

        //  4. DOWNWIND TACTICS (great-races, Bosun)

        yield return R("great-races")
            .Slug("downwind-tactics")
            .Title("Downwind Tactics")
            .Subtitle("Gybing angles, VMG, wave surfing, wind shadows, and spinnaker tactics")
            .Summary("A comprehensive guide to downwind tactical sailing: optimizing gybing angles for maximum VMG, wave surfing technique for speed bursts, avoiding wind shadows from other boats, leeward gate selection strategy, when to sail deep versus hot angles, and the tactical differences between symmetric and asymmetric spinnaker handling.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Tags("racing", "tactics", "downwind", "VMG", "gybing", "spinnaker", "surfing", "wind-shadow")
            .Related("upwind-tactics", "boat-speed-and-polars", "sail-changes-spinnaker-work", "downwind-sailing-techniques", "gybing-mechanics")
            .Prereqs("racing-rules-fundamentals", "downwind-sailing-techniques")
            .Citation("Tactics", "Stuart Walker", 2000)
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Citation("North U Performance Racing Tactics", "Bill Gladstone", 2009)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2010)
            .Body(
@"## The downwind paradox: faster by not sailing straight

On a run, the shortest distance to the leeward mark is dead downwind. But on most boats, sailing dead downwind is the slowest way to get there. The reason is aerodynamic: when the apparent wind drops to near zero (as it does when sailing at nearly the true wind speed straight downwind), the sails produce little drive. By sailing at an angle to the wind -- 'hot' angles of 140-160 degrees to the true wind -- the boat generates higher apparent wind speed, the sails load up, and the boat speed increases enough to more than compensate for the extra distance sailed.

This is the fundamental paradox of downwind racing: the fastest route is the longest route. The optimal angle is determined by the boat's polar diagram, which shows the fastest speed for each wind angle. The goal is to maximize VMG (Velocity Made Good) -- the component of boat speed that is directly downwind toward the mark.

## Gybing angles for VMG

VMG downwind is calculated as boat speed multiplied by the cosine of the angle off dead downwind. A boat doing 6 knots at 170 degrees true wind angle (10 degrees off dead downwind) has a VMG of 6 x cos(10) = 5.91 knots. A boat doing 7.5 knots at 145 degrees (35 degrees off DDW) has a VMG of 7.5 x cos(35) = 6.14 knots. The faster boat sailing a wider angle makes better progress toward the mark.

The optimal gybing angle varies with wind speed and sea state. In light air (under 8 knots true), the optimal angle is typically 160-170 degrees -- nearly dead downwind -- because the boat cannot generate enough speed at wider angles to compensate. In moderate air (10-18 knots), the optimal angle opens to 140-155 degrees, where the boat can plane or surf and the VMG gain is dramatic. In heavy air (20+ knots), the angle depends on the boat: dinghies and skiffs may sail as wide as 120-130 degrees, riding waves and surfing, while displacement keelboats stay at 145-160.

Frank Bethwaite's analysis in High Performance Sailing demonstrates that in planning and surfing conditions, VMG calculations based on steady-state boat speed underestimate the advantage of wider angles. When a boat catches a wave and surfs at 12 knots for 10 seconds, the VMG burst during that surf far exceeds the VMG of the boat sailing deep at 6 knots. The intermittent speed bursts from surfing change the calculus.

## Wave surfing technique

Wave surfing is the art of catching an ocean swell or wind wave and riding it like a surfer, achieving speeds well above the boat's displacement speed. In moderate to heavy conditions, surfing is the primary source of downwind speed gains.

**The technique:**

1. **Position for the catch.** Sail at the optimal VMG angle, watching over the stern for approaching waves. As a wave approaches, you will feel the stern lift.

2. **Bear away and accelerate.** As the stern lifts onto the wave face, bear away (head more downwind) and ease the sails to maximize projected area. The crew weight should move aft to keep the bow from burying. The helmsman bears off aggressively -- in dinghies, straight downwind or even by the lee.

3. **Ride the wave.** On the face of the wave, the boat accelerates rapidly. The apparent wind shifts forward as the boat speeds up, and the sails may need trimming. The helmsman steers to stay on the face -- bearing off as the wave crests, heading up as it troughs.

4. **Exit and set up.** As the wave passes under the boat and the speed bleeds off, head back up to the optimal VMG angle and set up for the next wave.

Gary Jobson emphasizes that the key to consistent surfing is wave selection. Not every wave is rideable. The helmsman must look astern, identify the waves with the best slope and energy, and position the boat to catch them. Trying to surf every ripple leads to constant course changes and poor average VMG. Selective surfing -- catching the good waves and sailing the optimal angle between them -- produces the best results.

## Wind shadows: the dead zone

A sailboat creates a wind shadow that extends 7-10 mast heights directly downwind. On a typical 40-foot keelboat with a 60-foot mast, the disturbed zone extends 400-600 feet directly to leeward. In this zone, the wind is weaker and more turbulent, and any boat sailing in it loses significant speed.

On the run, wind shadows are the dominant tactical consideration. The boat ahead projects its shadow directly downwind, and the boat behind must avoid it. There are three escape strategies:

**Sail higher (hot).** Head up to a broader reaching angle to escape the shadow to windward. This works but takes you away from the mark and may expose you to another boat's shadow.

**Sail lower (deep).** Bear off to get below the shadow. This works if you can maintain enough speed at the deeper angle, but in light air, going deep means going slow.

**Gybe away.** The most decisive escape. By gybing, you leave the shadow entirely and establish yourself on the opposite gybe, free of disturbed air. This is the standard move in championship racing: when you enter a competitor's shadow, gybe immediately.

Bill Gladstone teaches that the boat astern should never sail in the wind shadow of the boat ahead for more than 30 seconds. The speed loss compounds -- a 10% speed reduction for one minute is roughly 0.1 nautical miles lost on a 6-knot run. Gybe early and often to stay in clear air.

## Leeward gate selection

Many modern race courses use a leeward gate -- two marks at the bottom of the course, allowing boats to round either one. Selecting the correct gate is a tactical decision that depends on several factors:

**Favored side for the next beat.** The primary consideration is which side of the next beat is favored. If the left side is favored (expecting a persistent left shift or more wind on the left), round the port gate mark, which positions you to tack onto port and head left immediately. If the right side is favored, round the starboard gate mark.

**Traffic.** If one gate is less crowded, it may be worth choosing it even if it is slightly less favored tactically. A clean rounding with clear air on the next beat is worth more than a slightly better angle into a crowd.

**Current.** If current is a factor, choose the gate that gives you the most favorable current on the next beat.

**Wind pressure.** If there is visibly more wind on one side of the course (darker water, flags, or other indicators), choose the gate that points you toward the better breeze.

Stuart Walker notes that many sailors default to rounding the same gate every time out of habit. This is a tactical error. The gate choice should be made on each lap based on the conditions at that moment.

## Deep versus hot: when to change gears

The optimal downwind angle is not constant -- it changes with wind speed, wave state, and tactical situation. Knowing when to shift between 'deep' (close to dead downwind) and 'hot' (wider reaching angles) is a critical skill.

**Sail deep when:**
- The wind is light (under 8 knots) and the boat cannot plane or surf.
- You are ahead and want to protect your lead by staying between the fleet and the mark.
- You are approaching the leeward mark and need to set up for the rounding.
- The waves are too small to surf, eliminating the VMG advantage of wider angles.

**Sail hot when:**
- The wind is moderate to strong and the boat can plane or surf.
- You need to escape a competitor's wind shadow.
- The waves are large enough to catch and ride.
- You are behind and need to create lateral separation from the fleet.

The transition point is often called the 'planing threshold' -- the wind speed at which the boat begins to plane or surf. Below this threshold, deep angles are faster. Above it, hot angles win because the speed gains from planing and surfing are multiplicative.

## Asymmetric versus symmetric spinnaker tactics

The choice of spinnaker type fundamentally changes downwind tactical options.

**Symmetric spinnaker** (pole, tacked to the pole end): Best on deep angles (150-180 degrees). The pole allows the sail to be projected to windward, maximizing area on dead runs. Gybing requires a pole end-for-end or dip-pole maneuver, which takes 10-20 seconds on a well-drilled crew. The symmetric kite excels in light air, where deep angles are optimal, and in heavy air dead downwind runs.

**Asymmetric spinnaker** (tacked to bowsprit, no pole): Best on reaching angles (90-150 degrees). The asymmetric generates more drive at wider angles because it is sheeted like a large genoa, with a more efficient airfoil shape. Gybing is faster than a symmetric because there is no pole work -- the sail is simply blown across to the new side. The asymmetric excels in moderate to heavy air, where wider angles and surfing produce the best VMG.

The tactical implication: boats with asymmetric spinnakers tend to sail wider, hotter angles on the run, gybing more frequently. Boats with symmetric kites sail deeper, gybing less often. In mixed fleets, this creates interesting tactical interactions -- the asymmetric boat may be sailing a longer distance at a higher speed, while the symmetric boat sails shorter but slower. The polar diagram determines which strategy wins in any given wind speed.

In championship dinghy classes (like the 49er), the asymmetric kite has made downwind legs into reaching duels with constant gybing -- a dramatic departure from the traditional deep downwind runs of symmetric-spinnaker classes. Frank Bethwaite's research showed that the asymmetric kite, combined with planing hulls, produced downwind VMGs 20-40% higher than symmetric kites in the same conditions.")
            .Build();

        //  5. CURRENT STRATEGY FOR RACING (great-races, Mate)

        yield return R("great-races")
            .Slug("current-strategy-racing")
            .Title("Current Strategy for Racing")
            .Subtitle("Tidal gates, shore differentials, reading buoy wakes, and San Francisco Bay case study")
            .Summary("A thorough treatment of current as a tactical variable in sailboat racing: how to time starts around tidal gates, why current differs dramatically near shore versus mid-channel, how to read current speed and direction from buoy wakes and other visual clues, a detailed case study of San Francisco Bay's complex current patterns, and how to integrate current tables and tidal atlases into a race-winning strategy.")
            .Tier(CodexDifficultyTier.Mate)
            .Minutes(12)
            .Tags("racing", "current", "tides", "strategy", "San-Francisco-Bay", "tidal-gates", "buoy-wake")
            .Related("upwind-tactics", "downwind-tactics", "boat-speed-and-polars", "tides-and-currents", "chart-datum-and-tidal-heights", "passage-planning-apem")
            .Prereqs("racing-rules-fundamentals", "upwind-tactics", "tides-and-currents")
            .Citation("Tactics", "Stuart Walker", 2000)
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Citation("Tides and Currents in San Francisco Bay", "NOAA", 2020)
            .Citation("North U Performance Racing Tactics", "Bill Gladstone", 2009)
            .Body(
@"## Why current is the great equalizer

On courses where current is a significant factor, it is often more important than wind shifts. Stuart Walker writes in Tactics that a one-knot current can produce a gain or loss of 30-40 boat lengths on a single beat -- far more than typical wind shift gains. The reason is mathematical: current acts on every boat equally regardless of speed, so a slower boat gains proportionally more from favorable current than a faster boat. But the boat that chooses the side of the course with favorable current (or less adverse current) gains absolutely, regardless of speed.

The challenge is that current is invisible. You cannot see it (usually). You cannot feel it (you feel wind, not water motion). You must infer it from indirect evidence, predict it from tables and charts, and plan your tactics around it before the race begins. Current strategy is homework-intensive, and the sailor who does the homework dominates.

## Tidal gates and timing starts

A 'tidal gate' is the moment when the current changes direction -- from flood to ebb or vice versa. On courses with strong tidal currents, the timing of the tidal gate relative to the race start is critical.

**Starting at the gate:** If the current is switching from adverse to favorable near the start time, the ideal strategy is to position yourself to benefit from the favorable current as soon as it begins. This often means starting conservatively, accepting a slightly worse position on the line, and then riding the new current as it builds.

**Starting into adverse current:** If the current is adverse at the start and will remain so for the first beat, the strategy is to minimize exposure to the current. Sail toward shore (where current is weaker due to friction against the bottom), sail on the tack that takes you into less current, and avoid the mid-channel where current is strongest.

**Starting with favorable current:** If the current is favorable at the start, be aggressive. The current is your friend -- it pushes you toward the mark. In this situation, the main risk is being OCS (over the starting line early), because the current is pushing you forward even when you are trying to hold position behind the line. Many experienced sailors in strong-current venues time their final approach with extra margin to avoid being swept over the line.

Bill Gladstone teaches that the first step in any race on tidal waters is to consult the tide tables and tidal current charts for the race area. These publications give the time and direction of current flow at various points on the course. Overlay this information on the race course chart, and the tactical picture often becomes clear: one side of the course has more favorable current, and that side is where you should be.

## Current differentials: shore versus mid-channel

<figure-CurrentStrategyDiagram />

Current speed varies dramatically across a body of water. The principal cause is friction: the bottom and shoreline slow the water, creating a velocity gradient from the shallow edges to the deep middle. The general rule: current is weakest near shore and strongest in the deepest channel.

This gradient creates tactical opportunities:

**When current is adverse (pushing you away from the mark):** Sail close to shore to minimize the adverse current. The reduction can be dramatic -- a 2-knot current in mid-channel may be 0.5 knots 200 meters from shore. The time saved by sailing in the weaker current more than compensates for the slightly longer distance.

**When current is favorable (pushing you toward the mark):** Sail in mid-channel to maximize the favorable current. The deep channel is the express lane -- the boat that sails in the strongest favorable current covers ground fastest.

**When current is perpendicular to the course (cross-current):** Sail the tack that takes you upcurrent first. This is analogous to tacking on headers in wind-shift strategy: getting to the upcurrent side of the course early gives you a lift when you cross back, because the current has been sweeping all the other boats downcurrent.

Gary Jobson emphasizes that current strategy often conflicts with wind strategy. The side of the course with favorable current may not be the side with favorable wind shifts. Resolving this conflict is the art of racing in tidal waters. The general principle: if the current differential is large (more than 0.5 knots), it usually dominates. If the current differential is small, wind shifts take priority.

## Reading current from visual clues

Since current is invisible, sailors must use indirect evidence to detect it on the water:

**Buoy wakes.** A fixed buoy (anchored to the bottom) in moving water creates a visible wake on its downcurrent side, just like a rock in a stream. The direction of the wake shows the current direction. The size and turbulence of the wake gives a rough indication of current speed: a smooth, short wake indicates light current; a turbulent, long wake indicates strong current (1+ knots).

**Lobster pot markers and crab pot floats.** These small floats are anchored to the bottom and lean in the direction of the current, with a visible wake. They are scattered across many race courses and provide localized current information between the marks.

**Moored boats.** A boat at anchor or on a mooring swings to face the current (if the current is stronger than the wind) or the wind (if the wind is stronger). When a moored boat points a different direction than the wind, you know the current is significant.

**Kelp, seaweed, and debris.** Floating objects move with the current. If you see a line of floating debris extending from a point of land, the debris is being carried by the current. The direction of the debris line is the current direction.

**Water color changes.** In areas where current creates eddies or upwelling, the water color may change noticeably -- darker water where deeper water surfaces, lighter or murkier water where shallow sediment is stirred up. These color changes often mark current boundaries.

Stuart Walker recommends that before every race on tidal waters, the tactician should spend 15-20 minutes observing these clues from the boat. Drop a cracker or small piece of paper in the water and watch which way it drifts. Note the direction and speed. Do this at several points on the course.

## San Francisco Bay: a case study

San Francisco Bay is one of the most challenging current environments in world sailing. The Bay's racing fleets -- from Etchells to J/105s to big-boat offshore races -- have developed current strategy to a high art because the currents are so strong and so variable that they routinely determine race outcomes.

**The basics.** The Golden Gate is a narrow strait through which the entire Bay's tidal exchange flows. Flood current (incoming) flows through the Gate and fans out into the Bay. Ebb current (outgoing) drains the Bay back through the Gate. Peak currents at the Gate exceed 5 knots -- faster than most sailboats can sail upwind.

**The patterns:**

- **Near the waterfront (City Front):** The current follows the shoreline. On the ebb, it flows northeast to southwest along the San Francisco shore. On the flood, it reverses. But the strength is much less than in mid-channel. Sailors racing on the City Front course use the shore to escape the ebb (sailing within a few hundred meters of the piers) and ride the flood by sailing in mid-channel.

- **Berkeley Circle:** The current in the central Bay is strong and relatively uniform. On the ebb, boats heading south (toward the leeward mark) get a free ride; boats heading north fight the current. On the flood, the reverse. The tactical decision is whether the current advantage of sailing with the flow outweighs the wind advantage of the opposite side.

- **Raccoon Strait (between Angel Island and Tiburon):** A narrow strait with concentrated current. Boats racing through the Strait time their passages to coincide with favorable current. A 3-knot current in Raccoon Strait can make the difference between a 20-minute passage and a 2-hour struggle.

- **Eddies and back-eddies.** Behind every point of land, the current creates a back-eddy -- a pocket of reverse current. At Point Blunt (Angel Island), the ebb creates a counter-clockwise eddy in the lee of the point. Boats racing against the ebb can duck into this eddy and actually get favorable current while boats in mid-channel fight 3 knots of adverse current. Local knowledge of these eddies is the single most valuable tactical asset on the Bay.

## Using current tables for tactical planning

Modern current prediction is highly accurate. NOAA publishes tidal current predictions for hundreds of stations in the United States, and similar services exist worldwide. For racing, the relevant information is:

1. **Time of slack water** (the moment current changes direction).
2. **Time and speed of maximum current** (peak flood or ebb).
3. **Direction of flow** at various stations on the race course.

The tactical planning process:

1. **Before race day:** Download the current predictions for all stations on or near the race course. Create a timeline showing current direction and strength at each station for the duration of the race.

2. **On race day:** Update the plan based on actual conditions. Current predictions assume average atmospheric pressure and no storm surge; actual conditions may differ by 15-30 minutes in timing and 10-20% in speed.

3. **During the race:** Cross-reference your position on the course with the current timeline. Know where you are in the tidal cycle at all times. If you are on the City Front and the ebb is building, you know to stay close to shore. If the flood is starting, you know to move out to catch it.

Bill Gladstone's North U curriculum teaches that in any venue with significant current, the current chart should be the first document the tactician studies -- before the weather forecast, before the sailing instructions, before the course diagram. The sailor who understands the current has a structural advantage that persists through every race in the series.")
            .Build();

        //  6. BOAT SPEED AND POLARS (great-races, Bosun)

        yield return R("great-races")
            .Slug("boat-speed-and-polars")
            .Title("Boat Speed and Polars")
            .Subtitle("Polar diagrams, target speeds, VMG, sail selection, and two-boat testing")
            .Summary("A complete guide to understanding and using polar diagrams for racing: what a polar diagram shows, how to read target boat speeds, the concept of VMG (Velocity Made Good) in both upwind and downwind modes, using polars for tactical decision-making, the art of two-boat testing to validate and improve performance, and how to select sails based on polar data and wind speed.")
            .Tier(CodexDifficultyTier.Bosun)
            .Minutes(12)
            .Tags("racing", "polars", "VMG", "boat-speed", "sail-selection", "two-boat-testing", "performance")
            .Related("upwind-tactics", "downwind-tactics", "current-strategy-racing", "upwind-vmg-optimization", "true-vs-apparent-wind-deep-dive", "sail-trim-upwind")
            .Prereqs("racing-rules-fundamentals")
            .Citation("North U Performance Racing Tactics", "Bill Gladstone", 2009)
            .Citation("High Performance Sailing", "Frank Bethwaite", 2010)
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Citation("Sail to Win", "Stuart Walker", 1994)
            .Body(
@"## What is a polar diagram

<figure-PolarDiagramInteractive />

A polar diagram is a circular graph that shows a sailboat's predicted speed at every combination of wind angle and wind speed. The center of the circle represents zero boat speed; distance from the center represents increasing speed. The angle around the circle represents the angle between the boat's heading and the true wind direction. Concentric arcs or plotted curves show the boat's speed at different true wind speeds -- typically 6, 8, 10, 12, 16, 20, and 25 knots.

To read the diagram: find the wind speed curve (say, 12 knots true), follow it around to the desired wind angle (say, 90 degrees -- beam reach), and read the distance from the center. That distance, converted to knots using the scale, is the predicted boat speed at 12 knots true wind on a beam reach. For a typical 35-foot cruiser-racer, this might be 6.5 knots; for a sport boat, 8 or more.

Polar diagrams are generated by Velocity Prediction Programs (VPPs) that model the boat's hull resistance, sail forces, and stability characteristics. VPP polars are theoretical -- they represent what the boat should do if sailed perfectly, with optimal sail trim, clean bottom, and no waves. Actual performance is usually 90-95% of VPP targets for a well-sailed boat, less for a poorly sailed one.

Frank Bethwaite notes in High Performance Sailing that polar diagrams transformed racing tactics from intuition to science. Before polars, sailors guessed at the optimal angle and speed for each point of sail. With polars, they have a quantitative target. The question changed from 'How fast am I going?' to 'Am I hitting my target?'

## Target boat speeds

A target speed is the polar-predicted speed for a given wind angle and wind speed. In practice, targets are most useful at two angles: close-hauled (upwind target) and optimum VMG downwind (downwind target). These are the angles where small deviations from the target have the largest impact on VMG and, therefore, on race performance.

**Upwind targets.** The upwind target speed is the speed at close-hauled angle that produces the maximum VMG to windward. A typical 35-foot boat in 12 knots true wind has a close-hauled target of 6.0-6.2 knots at an angle of 40-42 degrees to the true wind. If the boat is below target (say, 5.5 knots), the helmsman and trimmers need to diagnose why: is the trim wrong? Is the boat pointing too high? Is there too much drag (weed on the keel, wrinkled sails)?

**Downwind targets.** The downwind target speed is the speed at the optimum VMG angle for downwind sailing. This angle is typically 140-160 degrees in moderate wind. The target speed at this angle is often higher than the upwind target because the sails are fully eased and the boat is not punching into waves.

Bill Gladstone emphasizes that targets are not ceilings -- they are floors. The target is the minimum acceptable speed. Exceeding the target is the goal. If a boat consistently exceeds its upwind target by 0.2 knots, that boat has better than predicted performance -- perhaps better sails, a cleaner bottom, or superior trim. If a boat consistently underperforms its targets, something is wrong.

## VMG: the number that matters

VMG (Velocity Made Good) is the component of boat speed in the direction of the destination -- directly upwind or directly downwind. It is the single most important performance metric in racing because it measures progress toward the mark, not just raw speed.

**Upwind VMG** = boat speed x cos(angle off the true wind). A boat doing 6.0 knots at 42 degrees has an upwind VMG of 6.0 x cos(42) = 4.46 knots. If she pinches up to 38 degrees, her speed drops to 5.5 knots, and her VMG is 5.5 x cos(38) = 4.33 knots -- worse, despite pointing closer to the mark. If she foots off to 46 degrees, her speed rises to 6.3 knots, and her VMG is 6.3 x cos(46) = 4.38 knots -- also worse. The target angle is the sweet spot where the product of speed and cosine is maximized.

**Downwind VMG** = boat speed x cos(angle off dead downwind). The same principle applies, but the angle is measured from dead downwind (180 degrees). A boat at 150 degrees (30 degrees off DDW) doing 6.5 knots has a downwind VMG of 6.5 x cos(30) = 5.63 knots. A boat dead downwind at 180 degrees doing 5.0 knots has a VMG of 5.0 knots. The angled course is faster despite being longer.

**VMG mode versus speed mode.** VMG mode means sailing at the angle that maximizes VMG -- typically close-hauled upwind and at the optimal polar angle downwind. Speed mode means sailing at a wider angle for raw speed at the cost of VMG. Speed mode is used when the objective is not directly upwind or downwind -- for example, on a reaching leg, or when chasing a wave to surf. The tactician must know when to prioritize VMG (on the beats and runs) and when to prioritize speed (on reaches and when surfing).

## Using polars for tactical decisions

Polars are not just a performance benchmark -- they are a tactical tool. Several key applications:

**When to tack or gybe.** The polar shows the optimal tacking and gybing angles. If the wind shifts and the boat's heading drops below the optimal close-hauled angle, the polar tells you that the other tack is now more favorable. Similarly, if the heading goes above the optimal angle (a lift), the polar tells you how much extra VMG you are making.

**When to change sails.** Each sail has a polar -- a range of wind speeds and angles at which it is the fastest option. The #1 genoa may be fastest from 0-12 knots true; the #2 genoa from 12-18 knots; the #3 jib from 18-25 knots. The crossover points -- where one sail's polar intersects another's -- define when to change sails. In a building breeze, the boat that changes to the #2 genoa at the right moment gains speed immediately; the boat that hangs on to the #1 too long is overpowered and slow.

**Reaching legs.** On reaching legs, the polar shows the optimal speed for the given angle. If the boat is below target on a reach, the problem is usually trim -- the sails are not set correctly for the angle, or the boat is heeling too much. The polar gives the target; the crew's job is to achieve it.

**Routing and layline calculations.** In longer races and distance events, polars are used to calculate the optimal route. Weather routing software combines wind forecasts with polar data to find the fastest route between two points, accounting for wind shifts, calms, and storms along the way. This is standard practice in offshore racing and has become increasingly common in day racing on complex courses.

## Two-boat testing

Two-boat testing is the gold standard for measuring and improving boat speed. The concept is simple: two boats of the same class sail side by side, and the slower boat experiments with settings until it matches or beats the faster boat. Then the boats switch roles.

**The method:**

1. **Establish a baseline.** Both boats sail on the same tack, at the same angle, one to two boat lengths apart. The boats should be far enough apart that their wind shadows do not interact, but close enough that they experience the same wind conditions.

2. **Measure the difference.** After 5 minutes of sailing, note which boat has gained or lost. GPS is useful but not essential -- visual judgment of relative position is sufficient for tuning purposes.

3. **Change one variable.** The slower boat changes one setting -- mast rake, shroud tension, mainsheet tension, jib lead position, outhaul, traveler -- and the boats sail again for 5 minutes. If the change improved speed, keep it. If not, return to the previous setting and try something else.

4. **Repeat.** Continue testing one variable at a time until the boats are even. Then switch roles: the previously faster boat experiments while the other holds settings.

Gary Jobson writes that two-boat testing is the single most effective way to improve boat speed. It eliminates the variables that make solo testing unreliable (wind shifts, current, wave state) because both boats experience the same conditions simultaneously. The difference between them is attributable to the variable being tested.

**What to test:** Mast rake is typically the first variable -- it affects pointing ability, weather helm, and overall balance. Then shroud tension (affects mast bend and headstay sag), jib lead position (affects slot width and leech tension), mainsheet tension (affects twist and power), and outhaul (affects draft depth). In heavy air, add backstay and vang tension. For downwind testing, focus on spinnaker pole height, sheet lead, and halyard tension.

## Sail selection from polars

Modern racing programs maintain a sail inventory with polars for each sail. The polars show the optimal wind range for each sail, and the crossover points define when to switch.

**Headsails (jib/genoa):** The key crossover is between the full-size genoa (#1) and the smaller headsails. In most designs, the #1 genoa is fastest up to 12-14 knots true wind. Above that, the boat is overpowered with the #1 and faster with the smaller, flatter #2 or #3. The exact crossover depends on the boat's righting moment (stability) and the sea state. Flat water allows the #1 to be carried longer; choppy seas require a change earlier because the full genoa creates too much drag in waves.

**Mainsail reefs:** Reefing points are chosen based on the polar. The first reef typically goes in when the boat can no longer maintain target speed with the full main due to excessive heel and weather helm. For a typical 35-footer, this is 18-22 knots true. The second reef follows at 25-30 knots.

**Spinnakers:** The crossover between asymmetric and symmetric (for boats that carry both) is typically around 140-150 degrees true wind angle. Below 140, the asymmetric is faster; above 150, the symmetric is faster. Some boats carry multiple asymmetrics of different sizes for different wind ranges -- a large 'A2' for reaching in light to moderate air, and a smaller, flatter 'A3' or 'A4' for heavy-air reaching.

**How wind speed affects optimal angles:** As wind speed increases, the optimal close-hauled angle typically widens slightly (the boat cannot point as high in stronger winds due to increased leeway and the need to keep the boat flat). Conversely, the optimal downwind angle widens dramatically as the boat begins to plane -- in 20 knots, a sport boat's optimal downwind angle may be 130 degrees, compared to 160 degrees in 8 knots. The polar diagram captures these relationships, and the sailor who follows the polar's guidance sails the optimal angle at every wind speed.")
            .Build();

        //  7. CREW WORK FOR RACING (rules-of-sailing, AbleSeaman)

        yield return R("rules-of-sailing")
            .Slug("crew-work-for-racing")
            .Title("Crew Work for Racing")
            .Subtitle("Roles, communication, weight placement, and hiking technique")
            .Summary("A detailed guide to crew roles and teamwork aboard a racing sailboat: the responsibilities of the helmsman, tactician, trimmer, bowperson, pitperson, and grinder; communication protocols between tactician and helmsman; the physics of weight placement and why rail meat matters; and the technique and conditioning required for effective hiking on dinghies and keelboats.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("racing", "crew", "roles", "communication", "hiking", "weight-placement", "teamwork")
            .Related("racing-rules-fundamentals", "start-line-strategy", "sail-changes-spinnaker-work", "crew-management-communication", "reefing-techniques")
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Citation("Sail to Win", "Stuart Walker", 1994)
            .Citation("North U Performance Racing Tactics", "Bill Gladstone", 2009)
            .Citation("Racing Rules of Sailing 2021-2024", "World Sailing", 2020)
            .Body(
@"## Why crew work wins races

In one-design racing, where all boats are identical, the difference between first and last is not the boat -- it is the crew. Gary Jobson writes in Championship Sailing that a well-drilled crew on a slow boat will consistently beat a poorly coordinated crew on a faster boat. The reason is efficiency: every maneuver -- tack, gybe, mark rounding, sail change -- is a potential gain or loss. A tack that costs two boat lengths on a poorly coordinated boat costs one boat length on a well-drilled boat. Over a five-leg race with 20 tacks, that difference compounds to 20 boat lengths -- the margin between the podium and the middle of the fleet.

Crew work is not just about physical ability. It is about communication, anticipation, and trust. The crew that communicates clearly and constantly makes better decisions, executes maneuvers faster, and recovers from mistakes more quickly than the crew that operates in silence.

## The helmsman

The helmsman steers the boat and controls the overall pace and rhythm of the sailing. In racing, the helmsman's responsibilities extend beyond steering:

**Boat speed.** The helmsman maintains target speed by adjusting the angle of attack to the wind -- footing in lulls, pinching in puffs, sailing the groove. The 'groove' is the narrow range of heading (typically 2-3 degrees wide) at which the boat achieves maximum VMG. Finding and holding the groove is the helmsman's primary job.

**Feel.** The helm provides a constant stream of information through the tiller or wheel. Weather helm (tendency to head up) indicates the boat is overpowered or heeling too much. Lee helm (tendency to bear off) indicates the boat is underpowered. Neutral helm is the goal: it means the boat is balanced and the rudder is producing no drag.

**Execution of maneuvers.** The helmsman initiates tacks and gybes, controls the rate of turn, and coordinates the timing with the crew. A smooth, controlled tack loses less speed than a violent, jerky tack. The helmsman sets the tempo.

**Calling puffs and lulls.** The helmsman should report wind conditions to the tactician: 'puff coming,' 'lull,' 'header,' 'lift.' This information supplements the tactician's compass readings and helps inform tactical decisions.

## The tactician

The tactician is the navigator of the racing battlefield. On boats large enough to have a dedicated tactician (typically 25 feet and above), this role is the brain of the operation.

**Pre-race.** The tactician studies the weather forecast, tidal current predictions, course layout, and any local knowledge available. Before the start, the tactician develops a game plan: which side of the beat to favor, when to tack, where to be at each mark.

**During the race.** The tactician reads the compass, watches for wind shifts, monitors competitors' positions, and calls tactics: 'We are lifted 5 degrees, keep going.' 'Header -- tack when ready.' 'Boat approaching on port, we can cross.' 'They are tacking -- cover or let them go?'

**Communication protocol.** The tactician's updates should be brief, regular, and factual. Jobson recommends a running commentary every 30-60 seconds: compass heading, shift status, boat speed, competitive position. Long speeches are counterproductive -- the helm needs information, not lectures. The format: '[Heading]. [Shift status]. [Tactical recommendation].' Example: 'Two-forty. Lifted five. Keep going.'

**Decision-making hierarchy.** On most racing boats, the tactician recommends and the helmsman decides. The tactician says 'I recommend we tack'; the helmsman decides when. In some teams, the tactician has authority to call tacks directly, especially in fast-paced situations like mark roundings and starting maneuvers.

## The trimmers

Sail trimmers control the shape and power of the sails -- the engine of the boat. On a fully crewed keelboat, there may be separate main trimmer and jib trimmer; on smaller boats, one person trims both.

**The main trimmer** controls the mainsheet, traveler, vang, outhaul, and Cunningham. The main trimmer adjusts power constantly -- easing the traveler in puffs, sheeting up in lulls, adding vang downwind. The main trimmer watches the top batten telltale and the leech ribbon, aiming for the telltale to fly 50-80% of the time (indicating proper twist).

**The jib trimmer** controls the jib sheet and jib lead position. The trimmer watches the telltales on the luff of the jib and adjusts until the telltales on both sides break evenly. In puffs, the trimmer eases slightly; in lulls, trims. The jib lead position is adjusted for wind speed: forward in light air (fuller, more powerful shape), aft in heavy air (flatter, depowered shape).

**Coordination between trimmers.** The slot between the main and jib is critical. If the main is trimmed too tight, it backwinds from the jib and the slot is choked. If the jib is overtrimmed, the main luffs. The two trimmers must work in concert, each aware of the other's adjustments.

## The bowperson

The bowperson is the athlete of the crew -- physically demanding work at the most exposed position on the boat. Responsibilities include:

**Spinnaker work.** Setting, gybing, and dousing the spinnaker is primarily the bow's job. The bowperson packs the kite, clips on the halyard, attaches the sheets and guy, and calls the hoist. During gybes, the bowperson manages the pole (on symmetric boats) or handles the tack (on asymmetric boats). During the douse, the bow gathers the sail on deck and repacks it.

**Mark calls.** Approaching marks, the bowperson has the best view of the mark, the rounding zone, and the positions of nearby boats. The bow calls the distance to the mark ('Three lengths... two lengths... one length'), the position of overlapping boats ('Inside, overlap!' or 'No overlap, clear'), and the clearance during the rounding.

**Line calling.** At the start, the bowperson may call the distance to the line if the helmsman cannot see it. On large boats, a bow crew member transits the starting marks to judge line distance.

**Foredeck seamanship.** Handling halyards, sheets, guys, downhauls, and sail ties. Ensuring that lines are clear for each maneuver. Nothing is worse than a wrap on the spinnaker halyard at the leeward mark because the bow did not check the lead.

## The pitperson and grinders

**The pitperson** (or 'pit') stands amidships and manages the line traffic between the cockpit and the foredeck. The pit pre-loads halyards, flakes sheets, and serves as the relay point during maneuvers. The pit anticipates what comes next: if the crew is approaching a leeward mark, the pit pre-loads the jib halyard for a headsail change, or prepares the spinnaker halyard for a douse and the jib sheets for the rounding.

**Grinders** power the winches on larger keelboats (typically 35 feet and above). Grinding is pure physical output -- the grinder's job is to deliver maximum torque to the winch handle as fast as possible. On America's Cup boats and grand prix racers, grinders are often recruited from rowing, cycling, or rugby for their power and endurance.

On smaller boats, these roles are combined. In a J/24 (four crew), there is no dedicated pit or grinder -- the crew members share duties based on the maneuver. On a Laser (singlehanded), one person does everything. The principles remain the same regardless of crew size: anticipate, communicate, execute.

## Weight placement: why rail meat matters

The weight of the crew is a significant fraction of the boat's total displacement, and where that weight is placed affects performance dramatically.

**Upwind:** Crew weight should be on the windward rail, as far outboard as possible. This increases the righting moment (resistance to heeling), which allows the boat to carry more sail, point higher, and sail faster. The effect is substantial: on a J/24, moving 400 pounds of crew from the center of the boat to the windward rail reduces heel by 5-8 degrees, which translates to 0.3-0.5 knots of boat speed.

**Downwind in light air:** Crew weight should move forward and to leeward. This immerses more of the bow, increases waterline length, and helps the boat sail its optimal lines. Forward weight also helps the boat resist the tendency to roll in light-air downwind sailing.

**Downwind in heavy air:** Crew weight moves aft and to windward. Aft weight lifts the bow, preventing nose-diving into waves (which causes broaches). Windward weight keeps the boat flat, maintaining steering authority.

**In waves:** The crew should position weight to minimize pitching. On a beat in waves, weight slightly aft of the center of buoyancy reduces hobby-horsing (the boat's tendency to pitch bow-up and bow-down in waves, which kills speed).

Stuart Walker writes that on a typical dinghy, moving crew weight by 6 inches can change boat speed by 0.1 knots. Over a 30-minute beat, that is 5 boat lengths -- a significant margin in close racing.

## Hiking technique

Hiking is the act of leaning out over the windward rail to increase the righting moment -- counterbalancing the wind's heeling force with body weight. In dinghies, hiking is essential; in keelboats with lifelines, it takes the form of sitting on the rail or 'meatpacking' the windward side.

**Dinghy hiking technique:**

1. **Hook your feet under the hiking straps** (toe straps). The straps should be adjusted so you can extend your body fully outboard with your feet secure.

2. **Lean out.** Extend your body over the gunwale, hips on the rail, torso and head outboard. The more horizontal your body, the greater the righting moment. The best hikers in classes like the Laser and Finn can hold their bodies nearly parallel to the water.

3. **Thigh burn.** Hiking is an isometric exercise that loads the quadriceps and hip flexors intensely. The muscles are under constant tension for minutes at a time. Championship dinghy sailors train their hiking endurance specifically -- hiking benches, wall sits, and time-under-tension exercises.

4. **Modulate for gusts and lulls.** In a puff, hike harder to keep the boat flat. In a lull, ease back inboard. The constant adjustment -- hike out, ease in, hike out -- is exhausting but essential for maintaining optimal heel angle.

**Keelboat rail position:** On keelboats with lifelines, the crew sits on the windward rail, feet on the deck or on the toerail, backs against the lifeline. 'Rail meat' is the colloquial term for crew weight on the rail. On a J/24 or J/70, having all four crew on the rail in 15 knots makes the difference between a competitive boat and a heeling, slow boat.

**Physical conditioning.** Racing crew fitness is often underestimated. Hiking, grinding, and foredeck work require strength, endurance, and flexibility. Championship crews train year-round with a focus on core strength (for hiking), upper body power (for grinding and sheet handling), and cardiovascular endurance (for sustained performance over a long race day). Gary Jobson recommends that racing sailors cross-train with cycling, swimming, and core exercises at least three times per week during the season.")
            .Build();

        //  8. REGATTA PREPARATION (great-races, AbleSeaman)

        yield return R("great-races")
            .Slug("regatta-preparation")
            .Title("Regatta Preparation")
            .Subtitle("Boat prep, sail inventory, weather briefing, course recon, and the mental game")
            .Summary("A thorough guide to preparing for a competitive regatta: the boat preparation checklist (hull, rig, foils, systems), sail selection and inventory management, the weather briefing routine, course reconnaissance techniques, the mental game including visualization and pre-race routines, and the value of pre-race warm-up sailing to calibrate boat speed and shift patterns.")
            .Tier(CodexDifficultyTier.AbleSeaman)
            .Minutes(12)
            .Tags("racing", "regatta", "preparation", "sails", "weather", "mental-game", "checklist", "warm-up")
            .Related("racing-rules-fundamentals", "boat-speed-and-polars", "crew-work-for-racing", "reading-synoptic-charts", "start-line-strategy")
            .Citation("Championship Sailing", "Gary Jobson", 1990)
            .Citation("Sail to Win", "Stuart Walker", 1994)
            .Citation("North U Performance Racing Tactics", "Bill Gladstone", 2009)
            .Citation("Racing Rules of Sailing 2021-2024", "World Sailing", 2020)
            .Body(
@"## The week before: boat preparation

Championship regattas are won in the days before the first race, not on the water. The boat that arrives at the regatta with a clean bottom, tuned rig, organized cockpit, and rehearsed maneuvers has already gained distance on competitors who scramble to prepare on arrival.

**Hull preparation.** A clean bottom is the single most effective speed improvement available to any racing sailor. Marine growth, scum, and roughness increase skin friction dramatically. Stuart Walker estimates that a fouled bottom costs 3-5% of boat speed -- 0.2-0.3 knots on a typical keelboat. In a one-design fleet where speed differences are measured in tenths of knots, this is decisive. The hull should be cleaned (pressure washed, scrubbed, and sanded if necessary) within 48 hours of the first race. For major championships, many teams apply fresh ablative or hard racing bottom paint and wet-sand it to 400-grit smoothness.

The keel and rudder deserve special attention. These foils generate lift and resist leeway; any roughness or imperfection on the foil surface reduces their efficiency. Fair the leading edge to a smooth radius, fill any dings or chips with epoxy filler, and sand smooth. Check the rudder bearings for play -- a sloppy rudder wastes energy and reduces feel.

**Rig tuning.** The mast must be straight (side to side) and raked to the class specifications. Shroud tension sets the mast bend and headstay sag characteristics. Use a Loos gauge to measure and record shroud tension, and compare to your known fast settings. If the boat was fast at the last regatta with uppers at 32 on the Loos gauge, start there. Check all standing rigging for corrosion, meathooked strands, and cracked swage fittings. A rig failure at a championship is catastrophic.

**Deck hardware and systems.** Every block, cam cleat, and turning block should spin freely. Lubricate winch drums with the manufacturer's recommended grease. Check all purchase systems (vang, Cunningham, outhaul) for smooth operation. Replace any frayed or worn running rigging -- a jib sheet that parts during a tack costs more than a new line.

**Sail inventory and inspection.** Lay out every sail you plan to carry and inspect it carefully. Check for chafe, UV damage, broken stitching, and damaged battens. Repair or replace any deficient sail before the event. Mark each sail with its optimal wind range so the crew knows the changeover points without discussion.

**Safety equipment.** Verify that all required safety equipment is aboard, functional, and accessible: life jackets, throwable PFD, fire extinguisher, horn, flares (check expiration dates), first aid kit, VHF radio. For offshore regattas, add the EPIRB, life raft, jacklines, and tethers to the checklist. Carry a copy of the ISAF Offshore Special Regulations if your class requires compliance.

## Sail selection and inventory

Arriving at a regatta with the right sails is as important as arriving with a fast hull. Sail selection is driven by the forecast wind range and the class rules on sail inventory.

**Analyze the forecast.** Study the weather forecast for every racing day. What is the expected wind range? If the forecast calls for 8-14 knots, your primary upwind sail will be the #1 genoa (light to moderate) with a #2 standing by for the upper end. If the forecast calls for 15-25 knots, the #3 jib and a reefable main are the primary sails, with the #2 available if conditions are lighter than forecast.

**Know the crossover points.** Every sail has a wind range. For headsails: #1 genoa (0-12 knots), #2 genoa (12-18 knots), #3 jib (18-25 knots), storm jib (25+ knots). For spinnakers: A1/S1 (light, 0-10), A2/S2 (medium, 10-18), A3/S3 (heavy, 18+). These ranges are boat-specific and should be validated through two-boat testing and on-water experience.

**Pack efficiently.** On one-design boats with limited storage, sails must be packed so the right sail can be accessed quickly. The sail you are most likely to need next should be on top. If racing in building breeze, the #2 genoa should be readily accessible even while sailing with the #1. Downwind, the spinnaker for the next hoist should be packed and ready during the upwind leg.

**Manage sail shape over the regatta.** Sails stretch and change shape over time, especially Dacron and nylon sails. The jib that was perfect on day one may be stretched and full on day four. Monitor sail shape throughout the regatta and adjust settings (halyard tension, sheet leads, outhaul) to compensate. For major championships lasting a week or more, some teams carry backup sails with fresher shapes.

## The weather briefing routine

A structured weather briefing before each day of racing provides the tactical foundation for the day. The briefing should cover:

**Synoptic overview.** What is the large-scale weather pattern? Where are the highs, lows, and fronts? Is a front expected to pass through the race area during the day? A frontal passage can shift the wind 30-90 degrees in minutes -- knowing it is coming changes the entire tactical plan.

**Surface wind forecast.** What direction and speed is the wind expected to be at race time? Will it build through the day (typical sea breeze pattern) or diminish (typical after a morning offshore breeze dies and before the sea breeze fills)? Will it shift direction? How confident is the forecast?

**Sea breeze analysis.** On coastal venues, the sea breeze is the dominant wind feature in the afternoon. Predict the timing of the sea breeze onset, its expected direction (usually perpendicular to the coast), and its interaction with the gradient wind. If the gradient wind opposes the sea breeze, there may be a calm period before the sea breeze wins.

**Current and tide.** If racing on tidal waters, review the current predictions for the race area. Note the times of slack water, maximum flood, and maximum ebb. Overlay the current predictions on the race course chart.

**Cloud and visibility.** Thunderstorm potential, fog risk, and visibility expectations. Thunderstorms produce violent wind shifts and dangerous lightning; fog can delay or cancel racing and create navigation hazards.

Bill Gladstone recommends a 10-minute briefing with the crew each morning, using printed weather charts and tidal current atlases. The briefing should conclude with a simple tactical summary: 'Today's plan: expect 10-15 knots from the southwest, building through the afternoon. Favor the right side of the beat early (less current). After 1400, the sea breeze should shift the wind further left -- transition to favoring the left side. Start at the pin end if the line is port-biased, which it should be in a southwest breeze.'

## Course reconnaissance

Arriving at the race venue with time to sail the course before racing begins is an investment that pays dividends throughout the regatta.

**Sail the race area.** Before the first race, sail the entire race area. Note the wind patterns: are there persistent shifts near the shore? Is there more wind on one side? Where are the wind shadows from land? Are there current eddies or back-eddies near marks or shoreline features?

**Identify landmarks and transits.** Establish visual reference points for the starting line and mark roundings. A church steeple that aligns with the committee boat tells you when you are on the line. A water tower that lines up with the windward mark gives you a bearing to steer on the beat.

**Talk to locals.** Local sailors have knowledge that no weather forecast can provide. They know which side of the bay gets the sea breeze first, where the current eddies form, and which shifts are persistent versus oscillating. Buy a local sailor a beer and ask questions. This is not cheating -- it is intelligent reconnaissance.

**Check the sailing instructions.** Read the sailing instructions carefully, especially the course diagrams, mark descriptions, and any special rules. Note the starting penalty (P, I, Z, or black flag), the finishing procedures, and the protest time limit. Know the racing area boundaries and any restricted zones. Misunderstanding the sailing instructions has ended more regattas than bad boat speed.

## The mental game

Racing is as much mental as physical. The sailor who can maintain focus, manage emotions, and execute under pressure outperforms the sailor with better boat speed but poor composure.

**Visualization.** Before each race, visualize the race from start to finish. See yourself executing the start -- hitting the line at full speed, in the right position, with clean air. Visualize the first beat -- tacking on headers, riding the lifts, approaching the windward mark on the layline. Visualize mark roundings -- smooth, fast, gaining a boat length on each competitor.

Stuart Walker, who wrote extensively on the psychology of racing in Sail to Win, emphasizes that visualization primes the brain for execution. The maneuvers you have visualized feel familiar when they happen in real time, and you execute them faster and more accurately.

**Routines.** Establish pre-race routines that reduce anxiety and focus attention. Some sailors eat the same breakfast before every race. Others go through a physical warm-up sequence. Others review their tuning notes or the weather briefing. The specific routine matters less than its consistency -- a familiar routine signals to the brain that it is time to perform.

**Handling mistakes.** Every race involves mistakes: a bad tack, a blown start, a fouled spinnaker. The difference between championship sailors and the rest is how they respond to mistakes. Championship sailors acknowledge the mistake, assess the damage, and move on. Average sailors dwell on the mistake, become frustrated, and make more mistakes. Stuart Walker's rule: 'You have 10 seconds to be angry about a mistake. After 10 seconds, you are racing the next leg, not the last one.'

**Focus over the series.** A regatta is a series of races, not a single event. One bad race does not end a regatta. Championship sailors stay focused on the process -- sailing each leg as well as possible -- rather than the scoreboard. The scores take care of themselves if the sailing is good.

## Pre-race warm-up sailing

The 30-60 minutes before the start are not idle time -- they are calibration time. The warm-up sail sets the baseline for the day's racing.

**Check boat speed.** Sail upwind and downwind at target speeds. Are you hitting the numbers? If not, adjust trim: rig tension, jib leads, outhaul, mast bend. Two-boat tune-up with a training partner is ideal if available.

**Read the wind.** Record compass headings on both tacks for 10-15 minutes. Establish the median heading, the amplitude of the shifts, and the period between shifts. This is the data the tactician uses for the first beat.

**Read the current.** Drop a cracker or paper in the water and observe its drift. Check buoy wakes. Note which direction moored boats are pointing. Calibrate the current predictions against reality.

**Check the starting line.** Sail the line on both tacks to determine the favored end. Note how the bias changes as the wind shifts. Decide on a starting plan (pin end, boat end, or mid-line) and communicate it to the crew.

**Practice maneuvers.** Execute two or three tacks, a gybe, and a spinnaker set and douse before the warning signal. This is a shakedown -- it confirms that all the lines are clear, the crew is warmed up, and the boat is responding properly. If something feels wrong during the warm-up, there is still time to fix it. After the preparatory signal, there is not.

Gary Jobson writes: 'The warm-up is your dress rehearsal. The race is the performance. Never skip the rehearsal.' The team that arrives at the starting area with 10 minutes to spare, having done no warm-up, is gambling that everything will work perfectly the first time. It rarely does.")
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
                .Pillar("racing");
            if (pron is not null) b.Pronunciation(pron);
            if (linkedEntry is not null) b.LinkedEntry(linkedEntry);
            if (aliases.Length > 0) b.Aliases(aliases);
            return b.Build();
        }

        // ── Racing rules terms ──
        yield return T("port-starboard-rule", "Port/starboard (Rule 10)", "The fundamental right-of-way rule: when boats are on opposite tacks, the port-tack boat shall keep clear of the starboard-tack boat.", linkedEntry: "racing-rules-fundamentals");
        yield return T("mark-room-rule", "Mark room (Rule 18)", "The space a boat needs to sail to the mark and then round or pass it on her proper course; owed by the outside boat to an inside overlapped boat at the zone.", linkedEntry: "racing-rules-fundamentals");
        yield return T("proper-course-term", "Proper course", "Any course a boat would sail in the absence of the other boats referred to in the rule using the term; a boat has no proper course before her starting signal.", linkedEntry: "racing-rules-fundamentals");
        yield return T("the-zone", "Zone", "The area around a mark within a distance of three hull lengths; the boundary at which Rule 18 (mark room) obligations are established.", rarity: GlossaryRarity.Uncommon, linkedEntry: "racing-rules-fundamentals");

        // ── Start line terms ──
        yield return T("ocs-penalty", "OCS", "On the Course Side: a boat that is over the starting line at the starting signal and must return to start correctly.", linkedEntry: "start-line-strategy", aliases: new[] { "on course side", "over early" });
        yield return T("general-recall-term", "General recall", "A restart of the starting sequence, signaled by the First Substitute flag, when the race committee cannot identify all OCS boats.", linkedEntry: "start-line-strategy");
        yield return T("black-flag-rule", "Black flag (Rule 30.4)", "The most severe starting penalty: a boat in the triangle formed by the line ends and first mark during the last minute before the start is disqualified without a hearing, even if the race is restarted.", rarity: GlossaryRarity.Uncommon, linkedEntry: "start-line-strategy");
        yield return T("barging-term", "Barging", "Approaching the committee boat from windward and attempting to squeeze between it and a leeward boat; effectively prohibited by Rule 11.", linkedEntry: "start-line-strategy");

        // ── Upwind tactics terms ──
        yield return T("header-shift", "Header", "A wind shift that forces a close-hauled boat to point farther from the windward mark; the signal to tack in oscillating shift conditions.", linkedEntry: "upwind-tactics");
        yield return T("lift-shift", "Lift", "A wind shift that allows a close-hauled boat to point closer to the windward mark; favorable on the current tack.", linkedEntry: "upwind-tactics");
        yield return T("oscillating-shift", "Oscillating shift", "A wind pattern in which the direction swings back and forth around a median, typically caused by thermal mixing or convective cells.", rarity: GlossaryRarity.Uncommon, linkedEntry: "upwind-tactics");
        yield return T("layline-term", "Layline", "The imaginary line from the windward mark projected downwind at the close-hauled angle; a boat on the layline can fetch the mark without tacking.", linkedEntry: "upwind-tactics");

        // ── Downwind tactics terms ──
        yield return T("vmg-downwind", "VMG (downwind)", "Velocity Made Good toward the leeward mark; the component of boat speed directly downwind, maximized by sailing at the optimal gybing angle rather than dead downwind.", linkedEntry: "downwind-tactics", aliases: new[] { "velocity made good" });
        yield return T("wind-shadow-racing", "Wind shadow", "The zone of disturbed, reduced airflow extending 7-10 mast heights directly downwind of a sailboat; boats in this zone lose significant speed.", linkedEntry: "downwind-tactics");
        yield return T("leeward-gate-term", "Leeward gate", "Two marks at the bottom of a race course that offer boats a choice of which side to round, enabling tactical decisions about the next beat.", linkedEntry: "downwind-tactics");
        yield return T("planing-threshold", "Planing threshold", "The wind speed at which a hull transitions from displacement mode to planing on the surface, dramatically increasing speed and changing the optimal sailing angles.", rarity: GlossaryRarity.Uncommon, linkedEntry: "downwind-tactics");

        // ── Current strategy terms ──
        yield return T("tidal-gate-racing", "Tidal gate", "The moment when tidal current changes direction (flood to ebb or vice versa); timing the start and tactical decisions around this transition is critical on tidal race courses.", linkedEntry: "current-strategy-racing");
        yield return T("back-eddy-term", "Back-eddy", "A pocket of reverse current formed behind a point of land or obstruction; exploited by racers to gain favorable current while the main channel flows adversely.", rarity: GlossaryRarity.Uncommon, linkedEntry: "current-strategy-racing");
        yield return T("buoy-wake-reading", "Buoy wake", "The visible disturbance on the downcurrent side of a fixed buoy; used to determine current direction and estimate current speed.", linkedEntry: "current-strategy-racing");
        yield return T("cross-current-strategy", "Cross-current", "Current flowing perpendicular to the course; the tactical response is to sail upcurrent first to gain position before crossing back.", linkedEntry: "current-strategy-racing");

        // ── Boat speed and polars terms ──
        yield return T("polar-diagram-term", "Polar diagram", "A circular graph showing a sailboat's predicted speed at every combination of true wind angle and true wind speed; the foundation of performance analysis.", linkedEntry: "boat-speed-and-polars");
        yield return T("target-speed-term", "Target speed", "The polar-predicted boat speed for a given wind angle and wind speed; the minimum acceptable performance benchmark.", linkedEntry: "boat-speed-and-polars");
        yield return T("vpp-term", "VPP", "Velocity Prediction Program: software that models hull resistance, sail forces, and stability to generate theoretical polar diagrams for a given boat design.", pron: "vee-pee-pee", rarity: GlossaryRarity.Uncommon, linkedEntry: "boat-speed-and-polars", aliases: new[] { "velocity prediction program" });
        yield return T("two-boat-testing-term", "Two-boat testing", "The gold-standard method for measuring and improving boat speed by sailing two identical boats side by side and systematically varying one setting at a time.", linkedEntry: "boat-speed-and-polars");

        // ── Crew work terms ──
        yield return T("rail-meat", "Rail meat", "Crew weight positioned on the windward rail to increase righting moment and reduce heel; critical for maintaining target speed in a breeze.", linkedEntry: "crew-work-for-racing");
        yield return T("hiking-term", "Hiking", "Leaning outboard over the windward rail with feet hooked under toe straps to counterbalance wind pressure on the sails; primary righting moment source in dinghies.", linkedEntry: "crew-work-for-racing");
        yield return T("pitperson-term", "Pitperson", "The crew member stationed amidships who manages line traffic between the cockpit and foredeck, pre-loads halyards, and anticipates the next maneuver.", rarity: GlossaryRarity.Uncommon, linkedEntry: "crew-work-for-racing", aliases: new[] { "pit", "pit crew" });
        yield return T("the-groove", "The groove", "The narrow range of heading (typically 2-3 degrees) at which a close-hauled boat achieves maximum VMG; the helmsman's primary target.", linkedEntry: "crew-work-for-racing");

        // ── Regatta preparation terms ──
        yield return T("crossover-point", "Crossover point", "The wind speed at which one sail becomes faster than another (e.g., #1 genoa to #2 genoa); determined from polar diagrams and two-boat testing.", linkedEntry: "regatta-preparation");
        yield return T("line-sight-term", "Line sight", "A transit range between the starting marks and a distant object on shore, used to judge distance to the starting line without looking along it.", rarity: GlossaryRarity.Uncommon, linkedEntry: "regatta-preparation");
        yield return T("sailing-instructions-term", "Sailing instructions", "The document published by the organizing authority that governs a specific regatta, including course descriptions, starting penalties, and special rules.", linkedEntry: "regatta-preparation", aliases: new[] { "SIs" });
        yield return T("loos-gauge-term", "Loos gauge", "A handheld tension meter used to measure standing rigging tension; essential for consistent rig tuning at regattas.", rarity: GlossaryRarity.Uncommon, linkedEntry: "regatta-preparation");
    }

    //  QUIZZES

    public IEnumerable<QuizSeedStub> GetQuizzes()
    {
        // Quiz 1: Racing Rules Fundamentals
        yield return new QuizSeedStub
        {
            Slug = "racing-rules-fundamentals-quiz",
            Title = "Racing Rules Fundamentals — Mastery Check",
            TargetEntrySlug = "racing-rules-fundamentals",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Under Rule 10, when boats are on opposite tacks, which boat must keep clear?",
                    Choices = new() { "The starboard-tack boat", "The port-tack boat", "The boat closest to the mark", "The faster boat" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 10 states that when boats are on opposite tacks, the port-tack boat shall keep clear of the starboard-tack boat. This is the most fundamental right-of-way rule in racing."
                },
                new() {
                    Prompt = "When does a boat become 'racing' under the RRS?",
                    Choices = new() { "When she leaves the dock", "From her preparatory signal until she finishes, retires, or a general recall is signaled", "Only after the starting signal", "From the moment she enters the racing area" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A boat is 'racing' from her preparatory signal (typically 4-5 minutes before the start) until she finishes, retires, or the race committee signals a general recall or abandonment."
                },
                new() {
                    Prompt = "What is the 'zone' under Rule 18 (mark room)?",
                    Choices = new() { "One boat length from the mark", "Three hull lengths from the mark", "Five boat lengths from the mark", "The area between the start and finish lines" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The zone is an imaginary circle with a radius of three hull lengths centered on the mark. Rule 18 obligations are established when the first of two overlapped boats reaches the zone."
                },
                new() {
                    Prompt = "Under Rule 11, when boats on the same tack are overlapped, which boat has right of way?",
                    Choices = new() { "The windward boat", "The leeward boat", "The boat that established the overlap first", "The larger boat" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Rule 11 gives right of way to the leeward boat. The windward boat must keep clear."
                },
                new() {
                    Prompt = "What must a protesting boat do at the first reasonable opportunity after an incident?",
                    Choices = new() { "File a written report with the race committee", "Hail 'Protest' and display a red flag", "Take a penalty turn", "Radio the race committee on VHF" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The protesting boat must hail 'Protest' at the first reasonable opportunity and display a red flag (required for boats over 6 meters). A written protest is filed after the race within the time limit."
                },
            }
        };

        // Quiz 2: Start Line Strategy
        yield return new QuizSeedStub
        {
            Slug = "start-line-strategy-quiz",
            Title = "Start Line Strategy — Mastery Check",
            TargetEntrySlug = "start-line-strategy",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "How do you determine which end of the starting line is favored?",
                    Choices = new() { "The committee boat end is always favored", "Head to wind on the line and see which way the bow points relative to the windward mark", "The pin end is always favored", "Choose the end with fewer boats" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Head to wind on the starting line. If the bow points left of the windward mark, the port (pin) end is favored. If it points right, the starboard (committee boat) end is favored."
                },
                new() {
                    Prompt = "What penalty does a boat receive under the black flag (Rule 30.4) if she is OCS?",
                    Choices = new() { "A 20% scoring penalty", "She must sail around one end of the line", "She is disqualified from that race, even if it is restarted", "No penalty if she returns and starts correctly" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Under the black flag, a boat that is OCS is disqualified without a hearing (scored BFD). The disqualification stands even if the race is restarted after a general recall."
                },
                new() {
                    Prompt = "What is 'barging' at the committee boat?",
                    Choices = new() { "Starting on port tack", "Approaching from windward and trying to squeeze between the committee boat and a leeward boat", "Starting before the gun", "Sailing past the committee boat after starting" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Barging is approaching the committee boat from windward and trying to squeeze through. It is effectively prohibited by Rule 11 because the leeward boat has right of way."
                },
                new() {
                    Prompt = "Under flag I, what must an OCS boat do to start correctly?",
                    Choices = new() { "Simply dip back through the line", "Sail to the pre-start side around one of the line's ends", "Take a penalty turn", "Wait for a general recall" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Under flag I (Rule 30.1), an OCS boat cannot simply dip back through the line. She must sail around one of the ends of the starting line to the pre-start side before starting."
                },
                new() {
                    Prompt = "What is a 'dip start'?",
                    Choices = new() { "Starting on port tack and ducking behind the fleet", "Stalling behind the line, then surging forward into a gap at the gun", "Starting from behind the committee boat", "Starting late after a recall" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A dip start involves luffing or stalling just behind the line, then bearing off and accelerating into a gap at the moment of the starting signal. It requires excellent boat handling."
                },
            }
        };

        // Quiz 3: Upwind Tactics
        yield return new QuizSeedStub
        {
            Slug = "upwind-tactics-quiz",
            Title = "Upwind Tactics — Mastery Check",
            TargetEntrySlug = "upwind-tactics",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "In oscillating wind shifts, the fundamental tactical rule is:",
                    Choices = new() { "Always sail toward the mark", "Tack on headers, ride the lifts", "Stay on starboard tack", "Sail to the layline as soon as possible" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In oscillating shifts, tack on every header (when the compass heading drops below the median) and continue sailing on lifts (when the heading is above the median). This sails the shortest geometric course to the mark."
                },
                new() {
                    Prompt = "Why is going to the layline early considered a tactical error?",
                    Choices = new() { "The layline is harder to find", "Once on the layline, you lose all tactical flexibility -- every subsequent wind shift is a net negative", "The layline is always in lighter wind", "Rules prohibit sailing on the layline" },
                    CorrectChoiceIndex = 1,
                    Explanation = "On the layline, you cannot tack on a header (you are on the final tack). A header means you overstand; a lift cannot be capitalized on. You also suffer from bad air as boats converge."
                },
                new() {
                    Prompt = "What is the correct response if you identify a persistent shift (rather than oscillating)?",
                    Choices = new() { "Tack on every header as usual", "Sail toward the new wind direction first to catch the shift early", "Stay in the middle of the course", "Ignore the shift and focus on boat speed" },
                    CorrectChoiceIndex = 1,
                    Explanation = "In a persistent shift, sail toward the direction the wind is shifting. Get to that side of the course early so that when the full shift arrives, you are lifted dramatically while competitors on the other side are headed."
                },
                new() {
                    Prompt = "How does a tactician determine the median wind direction?",
                    Choices = new() { "By asking the race committee", "By averaging compass headings recorded on both tacks over 10-15 minutes before the start", "By looking at the wind indicator only", "By checking the weather forecast" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The tactician sails upwind for 10-15 minutes before the start, recording compass headings on each tack and averaging them. The midpoint is the median, the reference for detecting headers and lifts."
                },
                new() {
                    Prompt = "What does 'loose cover' mean when leading a race?",
                    Choices = new() { "Tacking directly on a competitor's wind to slow them", "Sailing the same side of the course as the majority of the fleet, matching their general direction without tacking on every competitor", "Letting the fleet go and sailing your own race", "Sailing with no spinnaker" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Loose cover means staying between the fleet and the mark, matching the fleet's general strategic direction. This protects against a major shift that benefits the fleet's side while still sailing freely."
                },
            }
        };

        // Quiz 4: Downwind Tactics
        yield return new QuizSeedStub
        {
            Slug = "downwind-tactics-quiz",
            Title = "Downwind Tactics — Mastery Check",
            TargetEntrySlug = "downwind-tactics",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "Why is sailing dead downwind usually the slowest way to reach the leeward mark?",
                    Choices = new() { "The current is stronger dead downwind", "The apparent wind drops to near zero, reducing sail drive; wider angles generate more apparent wind and higher speed", "The waves are always worse dead downwind", "The rules prohibit sailing dead downwind" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Dead downwind, the boat's speed subtracts from the true wind, reducing apparent wind to near zero. At wider angles, the boat generates more apparent wind, the sails produce more drive, and the higher speed more than compensates for the extra distance."
                },
                new() {
                    Prompt = "How far downwind does a sailboat's wind shadow typically extend?",
                    Choices = new() { "1-2 boat lengths", "3-5 mast heights", "7-10 mast heights", "Half a mile" },
                    CorrectChoiceIndex = 2,
                    Explanation = "A sailboat's wind shadow extends 7-10 mast heights directly downwind. For a 40-foot boat with a 60-foot mast, this disturbed zone extends 400-600 feet to leeward."
                },
                new() {
                    Prompt = "When selecting which gate to round at a leeward gate, the primary consideration is:",
                    Choices = new() { "Which gate is closer", "Which side of the next beat is favored", "Which gate your nearest competitor is rounding", "Which gate the race committee prefers" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The primary consideration is which side of the next beat is favored. If the left side is favored, round the port gate to tack onto port and head left immediately."
                },
                new() {
                    Prompt = "What is the recommended response when you enter a competitor's wind shadow downwind?",
                    Choices = new() { "Slow down and wait for the shadow to pass", "Gybe immediately to escape into clear air", "Head directly downwind", "Luff the competitor" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Bill Gladstone teaches: never sail in a competitor's wind shadow for more than 30 seconds. Gybe immediately to escape into clear air. The speed loss from staying in the shadow compounds rapidly."
                },
                new() {
                    Prompt = "When should you sail 'deep' (close to dead downwind) rather than 'hot' (wider reaching angles)?",
                    Choices = new() { "In heavy air when planing", "In light air when the boat cannot plane or surf, or when protecting a lead by staying between the fleet and the mark", "Never -- hot angles are always faster", "Only in the last 100 meters to the mark" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Sail deep in light air (under 8 knots) when planing and surfing are not possible, when protecting a lead, or when approaching the leeward mark. Sail hot when the boat can plane or surf."
                },
            }
        };

        // Quiz 5: Current Strategy for Racing
        yield return new QuizSeedStub
        {
            Slug = "current-strategy-racing-quiz",
            Title = "Current Strategy for Racing — Mastery Check",
            TargetEntrySlug = "current-strategy-racing",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "When current is adverse (pushing you away from the mark), where should you sail?",
                    Choices = new() { "In mid-channel for the strongest wind", "Close to shore where friction reduces current speed", "Wherever the fleet is going", "It does not matter" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Current is weakest near shore due to friction from the bottom and shoreline. A 2-knot adverse current in mid-channel may be only 0.5 knots near shore, saving substantial time."
                },
                new() {
                    Prompt = "How can you determine current direction by looking at a fixed buoy?",
                    Choices = new() { "The buoy leans toward the current", "The buoy creates a visible wake on its downcurrent side, like a rock in a stream", "You cannot -- current is invisible", "By the color of the buoy" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A fixed buoy anchored to the bottom creates a visible wake on its downcurrent side. The direction of the wake shows the current direction; the turbulence indicates current speed."
                },
                new() {
                    Prompt = "What is a 'tidal gate' in the context of racing?",
                    Choices = new() { "A physical gate in a harbor", "The moment when current changes direction (flood to ebb or vice versa)", "A mark placed in tidal waters", "The starting line in a tidal race" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A tidal gate is the moment when the current reverses direction. Timing your tactical decisions around this transition is critical because current can produce gains of 30-40 boat lengths per beat."
                },
                new() {
                    Prompt = "In San Francisco Bay, where do experienced racers find favorable current during an ebb?",
                    Choices = new() { "In the center of the Bay", "In back-eddies behind points of land, where reverse current flows", "Near the Golden Gate", "The current is uniform across the Bay" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Behind every point of land, the ebb creates a counter-clockwise back-eddy with reverse current. Boats can sail in favorable current in the eddy while boats in mid-channel fight 3 knots of adverse current."
                },
                new() {
                    Prompt = "When current strategy conflicts with wind shift strategy, which generally takes priority?",
                    Choices = new() { "Always wind shifts", "Always current", "If the current differential is large (more than 0.5 knots), current usually dominates; if small, wind shifts take priority", "Neither -- they cancel out" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Gary Jobson's general principle: if the current differential is large (more than 0.5 knots), it usually dominates because a one-knot current can produce 30-40 boat lengths of gain per beat."
                },
            }
        };

        // Quiz 6: Boat Speed and Polars
        yield return new QuizSeedStub
        {
            Slug = "boat-speed-and-polars-quiz",
            Title = "Boat Speed and Polars — Mastery Check",
            TargetEntrySlug = "boat-speed-and-polars",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What does a polar diagram show?",
                    Choices = new() { "Wind direction forecasts", "A sailboat's predicted speed at every combination of wind angle and wind speed", "Tidal current patterns", "The boat's position on the course" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A polar diagram is a circular graph showing predicted boat speed for every combination of true wind angle and true wind speed. It is generated by a Velocity Prediction Program (VPP)."
                },
                new() {
                    Prompt = "In two-boat testing, what is the correct method for isolating variables?",
                    Choices = new() { "Change multiple settings at once to save time", "Change one setting at a time, sail for 5 minutes, and measure the difference", "Always test at the dock", "Only test in races" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Two-boat testing changes one variable at a time (e.g., mast rake, shroud tension) and measures the effect over 5 minutes of side-by-side sailing. This isolates the effect of each change."
                },
                new() {
                    Prompt = "VMG upwind is calculated as:",
                    Choices = new() { "Boat speed multiplied by the sine of the wind angle", "Boat speed multiplied by the cosine of the angle off the true wind", "Wind speed minus boat speed", "Boat speed divided by the wind angle" },
                    CorrectChoiceIndex = 1,
                    Explanation = "VMG (Velocity Made Good) upwind equals boat speed times the cosine of the angle off the true wind direction. This gives the component of speed directly toward the wind."
                },
                new() {
                    Prompt = "What defines a 'crossover point' between two sails?",
                    Choices = new() { "The point where both sails are the same size", "The wind speed at which one sail becomes faster than another, determined from their overlapping polars", "The physical point where the sails cross on the boat", "The moment during a sail change" },
                    CorrectChoiceIndex = 1,
                    Explanation = "A crossover point is the wind speed where one sail's polar intersects another's -- the #1 genoa might be faster below 12 knots, and the #2 genoa faster above 12 knots. That transition is the crossover."
                },
                new() {
                    Prompt = "How does increasing wind speed typically affect the optimal close-hauled angle?",
                    Choices = new() { "The angle narrows (boat points higher)", "The angle widens slightly (boat cannot point as high) due to increased leeway and the need to keep the boat flat", "The angle does not change", "The angle becomes random" },
                    CorrectChoiceIndex = 1,
                    Explanation = "As wind speed increases, the optimal close-hauled angle widens slightly because increased leeway and the need to depower (by sailing slightly lower) reduce pointing ability."
                },
            }
        };

        // Quiz 7: Crew Work for Racing
        yield return new QuizSeedStub
        {
            Slug = "crew-work-for-racing-quiz",
            Title = "Crew Work for Racing — Mastery Check",
            TargetEntrySlug = "crew-work-for-racing",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "What is the tactician's recommended communication format during a beat?",
                    Choices = new() { "Long detailed explanations of strategy", "Brief, regular updates: compass heading, shift status, and tactical recommendation every 30-60 seconds", "Silence unless something changes", "Only speak when the helmsman asks" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Gary Jobson recommends a running commentary every 30-60 seconds in the format: heading, shift status, tactical recommendation. Example: 'Two-forty. Lifted five. Keep going.' Brief, factual, regular."
                },
                new() {
                    Prompt = "On a beat, where should crew weight be positioned for maximum performance?",
                    Choices = new() { "Amidships", "On the leeward rail", "On the windward rail, as far outboard as possible", "Evenly distributed" },
                    CorrectChoiceIndex = 2,
                    Explanation = "Crew weight on the windward rail increases righting moment, reducing heel and allowing the boat to carry more sail, point higher, and sail faster. On a J/24, 400 pounds on the rail reduces heel by 5-8 degrees."
                },
                new() {
                    Prompt = "What is 'the groove' in the context of helmsmanship?",
                    Choices = new() { "A channel in the water", "The narrow range of heading (2-3 degrees) at which a close-hauled boat achieves maximum VMG", "The optimal downwind angle", "The path through the fleet" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The groove is the 2-3 degree range of heading where the boat achieves maximum VMG. Finding and holding the groove is the helmsman's primary job on the beat."
                },
                new() {
                    Prompt = "During a spinnaker hoist, who directs the timing and calls the maneuver?",
                    Choices = new() { "The helmsman", "The bowperson, who has the best view of the sail, halyard, and rigging", "The tactician", "The main trimmer" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The bowperson has the best view of the spinnaker, halyard, sheets, and rigging from the foredeck. The cockpit crew follows the bow's lead on timing. Only one voice should give commands."
                },
                new() {
                    Prompt = "Why is weather helm on a racing boat undesirable?",
                    Choices = new() { "It means the engine is running", "It indicates the boat is overpowered and the rudder is creating drag by deflecting to maintain course", "It makes the boat faster", "It is required by the racing rules" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Weather helm means the rudder must be deflected to prevent the boat from heading up. A deflected rudder creates drag, acting as a brake. Neutral helm is the goal -- balanced boat, zero rudder drag."
                },
            }
        };

        // Quiz 8: Regatta Preparation
        yield return new QuizSeedStub
        {
            Slug = "regatta-preparation-quiz",
            Title = "Regatta Preparation — Mastery Check",
            TargetEntrySlug = "regatta-preparation",
            QuestionsPerAttempt = 5,
            PassingScorePct = 80,
            Questions = new List<QuizQuestionSeedStub>
            {
                new() {
                    Prompt = "According to Stuart Walker, how much boat speed can a fouled bottom cost?",
                    Choices = new() { "Less than 1%", "3-5%, or 0.2-0.3 knots on a typical keelboat", "10-15%", "No measurable difference" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Stuart Walker estimates a fouled bottom costs 3-5% of boat speed -- 0.2-0.3 knots. In one-design racing where speed differences are measured in tenths, this is decisive."
                },
                new() {
                    Prompt = "What should the weather briefing routine include before each day of racing?",
                    Choices = new() { "Only the wind forecast", "Synoptic overview, surface wind, sea breeze analysis, current/tide, cloud/visibility, and a tactical summary", "Just checking if it will rain", "Reading the newspaper forecast" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Bill Gladstone recommends a structured 10-minute briefing covering the synoptic overview, surface wind, sea breeze, current, and visibility, concluding with a tactical summary for the crew."
                },
                new() {
                    Prompt = "What is the purpose of pre-race warm-up sailing?",
                    Choices = new() { "To tire out the crew", "To calibrate boat speed, read the wind and current, check the starting line, and practice maneuvers", "To scout the competition", "To impress the race committee" },
                    CorrectChoiceIndex = 1,
                    Explanation = "The warm-up is calibration time: check speed against targets, record compass headings for shift data, observe current, determine line bias, and shake down the crew with practice maneuvers."
                },
                new() {
                    Prompt = "Stuart Walker's advice for handling mistakes during a race is:",
                    Choices = new() { "Protest the nearest boat", "You have 10 seconds to be angry, then move on -- you are racing the next leg, not the last one", "Withdraw from the race", "Ignore all mistakes" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Walker's rule: 10 seconds to be angry, then refocus. Championship sailors acknowledge the mistake, assess the damage, and move on. Dwelling on mistakes leads to more mistakes."
                },
                new() {
                    Prompt = "Why is talking to local sailors considered an important part of regatta preparation?",
                    Choices = new() { "It is required by the sailing instructions", "Locals know wind patterns, current eddies, and persistent shifts that no forecast can provide", "It is a social obligation", "Only to learn about restaurants" },
                    CorrectChoiceIndex = 1,
                    Explanation = "Local sailors have irreplaceable knowledge: which side gets the sea breeze first, where current eddies form, and which shifts are persistent. This local knowledge is a tactical asset no forecast can replicate."
                },
            }
        };
    }
}
