<script lang="ts">
  /**
   * Watch Schedule Diagram — Passage-Making Watch Systems
   *
   * Circular 24-hour clock visualization showing watch periods.
   * Crew size slider (2-6) dynamically adjusts the watch rotation.
   * Toggle between traditional and Swedish systems. Color-coded
   * segments per crew member with interactive controls.
   */

  type WatchSystem = 'traditional' | 'swedish' | 'dog-watches';
  let activeSystem = $state<WatchSystem>('traditional');
  let crewSize = $state(2);

  const CX = 200;
  const CY = 200;
  const OUTER_R = 170;
  const INNER_R = 90;
  const LABEL_R = 135;

  interface WatchPeriod {
    startHour: number;
    endHour: number;
    crew: string;
    label: string;
  }

  interface SystemData {
    title: string;
    subtitle: string;
    description: string;
    pros: string;
    cons: string;
    periods: WatchPeriod[];
    crewCount: number;
    minCrew: number;
    maxCrew: number;
  }

  const CREW_COLORS: Record<string, { fill: string; fillLight: string; stroke: string; text: string }> = {
    A: { fill: '#0ea5e9', fillLight: 'rgba(14, 165, 233, 0.35)', stroke: '#38bdf8', text: '#7dd3fc' },
    B: { fill: '#f97316', fillLight: 'rgba(249, 115, 22, 0.35)', stroke: '#fb923c', text: '#fdba74' },
    C: { fill: '#eab308', fillLight: 'rgba(234, 179, 8, 0.35)', stroke: '#facc15', text: '#fde68a' },
    D: { fill: '#a855f7', fillLight: 'rgba(168, 85, 247, 0.35)', stroke: '#c084fc', text: '#d8b4fe' },
    E: { fill: '#ef4444', fillLight: 'rgba(239, 68, 68, 0.35)', stroke: '#f87171', text: '#fca5a5' },
    F: { fill: '#10b981', fillLight: 'rgba(16, 185, 129, 0.35)', stroke: '#34d399', text: '#6ee7b7' },
  };

  const CREW_LETTERS = ['A', 'B', 'C', 'D', 'E', 'F'];

  function generateTraditionalPeriods(crew: number): WatchPeriod[] {
    // 4-on / 4-off for 2 crew. With more crew, rotate through them.
    const watchHours = 4;
    const periods: WatchPeriod[] = [];
    let hour = 0;
    let crewIdx = 0;
    while (hour < 24) {
      const endHour = Math.min(hour + watchHours, 24);
      const letter = CREW_LETTERS[crewIdx % crew];
      periods.push({
        startHour: hour,
        endHour,
        crew: letter,
        label: `${String(hour).padStart(2, '0')}00-${String(endHour % 24).padStart(2, '0')}00`,
      });
      hour = endHour;
      crewIdx++;
    }
    return periods;
  }

  function generateSwedishPeriods(crew: number): WatchPeriod[] {
    // Swedish: shorter watches, rotating. 3 hours for 3+ crew, 2 hours for 5+ crew
    const watchHours = crew >= 5 ? 2 : 3;
    const periods: WatchPeriod[] = [];
    let hour = 0;
    let crewIdx = 0;
    while (hour < 24) {
      const endHour = Math.min(hour + watchHours, 24);
      const letter = CREW_LETTERS[crewIdx % crew];
      periods.push({
        startHour: hour,
        endHour,
        crew: letter,
        label: `${String(hour).padStart(2, '0')}00-${String(endHour % 24).padStart(2, '0')}00`,
      });
      hour = endHour;
      crewIdx++;
    }
    return periods;
  }

  function generateDogWatchPeriods(crew: number): WatchPeriod[] {
    // Dog watches split 1600-2000 into two 2-hour watches
    const baseHours = [
      { start: 0, end: 4, name: 'Middle Watch' },
      { start: 4, end: 8, name: 'Morning Watch' },
      { start: 8, end: 12, name: 'Forenoon Watch' },
      { start: 12, end: 16, name: 'Afternoon Watch' },
      { start: 16, end: 18, name: 'First Dog' },
      { start: 18, end: 20, name: 'Last Dog' },
      { start: 20, end: 24, name: 'First Watch' },
    ];
    return baseHours.map((h, i) => ({
      startHour: h.start,
      endHour: h.end,
      crew: CREW_LETTERS[i % crew],
      label: h.name,
    }));
  }

  const active = $derived.by((): SystemData => {
    switch (activeSystem) {
      case 'traditional': {
        const periods = generateTraditionalPeriods(crewSize);
        return {
          title: '4-on, 4-off',
          subtitle: `${crewSize}-Crew Traditional`,
          description: `${crewSize === 2 ? 'Two crews alternate in 4-hour blocks. Simple to manage but the same crew always gets the difficult 0000-0400 watch.' : `${crewSize} crew members rotate through 4-hour watch blocks. Watch assignments shift naturally as the number of watches is not evenly divisible by crew size.`}`,
          pros: 'Simple, works well with small crews. Long enough to get meaningful rest.',
          cons: crewSize === 2 ? 'Same crew always gets the worst watches. Fatigue can accumulate over long passages.' : `With ${crewSize} crew rotating through 4-hour watches, assignments shift each day, providing variety.`,
          periods,
          crewCount: crewSize,
          minCrew: 2,
          maxCrew: 6,
        };
      }
      case 'swedish': {
        const watchLen = crewSize >= 5 ? 2 : 3;
        const periods = generateSwedishPeriods(crewSize);
        return {
          title: `${watchLen}-on, ${watchLen * (crewSize - 1)}-off`,
          subtitle: `${crewSize}-Crew Swedish System`,
          description: `${crewSize} crew rotate with ${watchLen} hours on watch and ${watchLen * (crewSize - 1)} hours off. ${crewSize >= 4 ? 'With a larger crew, watch times are shorter (2 hours) for better rest distribution.' : 'Each person gets a generous rest period between watches.'}`,
          pros: `${watchLen * (crewSize - 1)} hours off provides excellent rest. Watch times rotate naturally.`,
          cons: `Requires at least ${crewSize} crew. ${watchLen}-hour watches ${watchLen <= 2 ? 'are very short' : 'may feel short'} in complex conditions.`,
          periods,
          crewCount: crewSize,
          minCrew: 2,
          maxCrew: 6,
        };
      }
      case 'dog-watches': {
        const periods = generateDogWatchPeriods(crewSize);
        return {
          title: 'Dog Watch System',
          subtitle: `${crewSize}-Crew with Dog Watches`,
          description: `The traditional Royal Navy system adapted for ${crewSize} crew. Two dog watches (1600-1800 and 1800-2000) create an odd number of watches per day, so assignments rotate.`,
          pros: 'Rotates watch times daily so no crew is permanently on the worst schedule. Time-tested system.',
          cons: 'Dog watches are short (2 hours). The schedule is more complex to remember.',
          periods,
          crewCount: crewSize,
          minCrew: 2,
          maxCrew: 6,
        };
      }
    }
  });

  function hourToAngle(hour: number): number {
    return (hour / 24) * 360 - 90; // -90 so 0000 is at top
  }

  function polarToXY(angleDeg: number, radius: number): [number, number] {
    const rad = (angleDeg * Math.PI) / 180;
    return [CX + radius * Math.cos(rad), CY + radius * Math.sin(rad)];
  }

  function arcPath(startHour: number, endHour: number, outerR: number, innerR: number): string {
    const startAngle = hourToAngle(startHour);
    const endAngle = hourToAngle(endHour);
    const [sx1, sy1] = polarToXY(startAngle, outerR);
    const [ex1, ey1] = polarToXY(endAngle, outerR);
    const [sx2, sy2] = polarToXY(endAngle, innerR);
    const [ex2, ey2] = polarToXY(startAngle, innerR);
    const hours = endHour - startHour;
    const largeArc = hours > 12 ? 1 : 0;
    return `M ${sx1} ${sy1} A ${outerR} ${outerR} 0 ${largeArc} 1 ${ex1} ${ey1} L ${sx2} ${sy2} A ${innerR} ${innerR} 0 ${largeArc} 0 ${ex2} ${ey2} Z`;
  }

  // Current time indicator — uses real local time, fractional hours for accuracy
  const now = new Date();
  const currentHour = now.getHours() + now.getMinutes() / 60;
  const currentAngle = hourToAngle(currentHour);
  const [currentX, currentY] = polarToXY(currentAngle, OUTER_R + 8);
  const [cLineX, cLineY] = polarToXY(currentAngle, INNER_R + 5);

  // Night arc indicator positions (2000 to 0600)
  const nightStartAngle = hourToAngle(20);
  const nightEndAngle = hourToAngle(6);
  const [ns1x, ns1y] = polarToXY(nightStartAngle, OUTER_R + 12);
  const [ne1x, ne1y] = polarToXY(nightEndAngle, OUTER_R + 12);
  const [nlx, nly] = polarToXY(hourToAngle(1), OUTER_R + 26);

  let hoveredPeriod = $state<number | null>(null);

  const systemPills: { key: WatchSystem; label: string }[] = [
    { key: 'traditional', label: '4-on / 4-off' },
    { key: 'swedish', label: 'Swedish' },
    { key: 'dog-watches', label: 'Dog Watches' },
  ];

  // Hour marks for the clock face
  const HOUR_MARKS = [0, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20, 22];
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- System selector -->
  <div class="flex flex-wrap gap-2 justify-center">
    {#each systemPills as pill}
      <button
        type="button"
        onclick={() => (activeSystem = pill.key)}
        class="px-3 py-1.5 rounded-full text-xs font-medium transition-all duration-200
          {activeSystem === pill.key
            ? 'bg-ocean-600 text-white shadow-md'
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
      >
        {pill.label}
      </button>
    {/each}
  </div>

  <!-- Crew size slider -->
  <div class="flex items-center justify-center gap-4 px-4">
    <label for="crew-slider" class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider flex-shrink-0">
      Crew Size
    </label>
    <input
      id="crew-slider"
      type="range"
      min="2"
      max="6"
      bind:value={crewSize}
      class="w-32 h-2 bg-neutral-200 dark:bg-neutral-800 rounded-full appearance-none cursor-pointer accent-ocean-500"
    />
    <div class="flex items-center gap-1.5">
      {#each Array(crewSize) as _, i}
        {#if true}
          {@const letter = CREW_LETTERS[i]}
          {@const colors = CREW_COLORS[letter]}
          <span
            class="w-6 h-6 rounded-full flex items-center justify-center text-[10px] font-bold"
            style="background: {colors.fillLight}; color: {colors.text}; border: 1.5px solid {colors.stroke};"
          >{letter}</span>
        {/if}
      {/each}
    </div>
    <span class="text-sm font-bold text-neutral-900 dark:text-white">{crewSize}</span>
  </div>

  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400 justify-center">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Select a watch system and adjust crew size to see how the rotation changes
  </div>

  <svg viewBox="0 0 400 420" class="w-full max-w-[480px] mx-auto" role="img" aria-label="Watch schedule: {active.title}">
    <defs>
      <radialGradient id="ws-bg" cx="50%" cy="48%" r="50%">
        <stop offset="0%" stop-color="#0f172a" />
        <stop offset="100%" stop-color="#020617" />
      </radialGradient>
      <filter id="ws-glow">
        <feGaussianBlur stdDeviation="2" result="blur" />
        <feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
    </defs>

    <!-- Background -->
    <circle cx={CX} cy={CY} r={OUTER_R + 16} fill="url(#ws-bg)" stroke="#1e3a5f" stroke-width="1.5" />

    <!-- Watch period arcs -->
    {#each active.periods as period, idx}
      {@const colors = CREW_COLORS[period.crew]}
      {@const midHour = (period.startHour + period.endHour) / 2}
      {@const midAngle = hourToAngle(midHour)}
      {@const [lx, ly] = polarToXY(midAngle, LABEL_R)}
      {@const isHovered = hoveredPeriod === idx}
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <path
        d={arcPath(period.startHour, period.endHour, OUTER_R, INNER_R)}
        fill={isHovered ? colors.fill : colors.fillLight}
        fill-opacity={isHovered ? 0.55 : 1}
        stroke={colors.stroke}
        stroke-width={isHovered ? 2.5 : 1.5}
        class="cursor-pointer transition-all duration-150"
        role="img"
        aria-label="Watch {period.crew}: {period.label}"
        onpointerenter={() => (hoveredPeriod = idx)}
        onpointerleave={() => (hoveredPeriod = null)}
      />
      <!-- Period label -->
      <text
        x={lx}
        y={ly - 4}
        text-anchor="middle"
        dominant-baseline="central"
        fill={colors.text}
        font-size={isHovered ? '9' : '8'}
        font-weight="700"
        class="pointer-events-none"
      >{period.label}</text>
      <text
        x={lx}
        y={ly + 8}
        text-anchor="middle"
        dominant-baseline="central"
        fill={colors.text}
        font-size="7"
        font-weight="600"
        opacity={isHovered ? 1 : 0.8}
        class="pointer-events-none"
      >Watch {period.crew}</text>
    {/each}

    <!-- Hour tick marks and labels -->
    {#each HOUR_MARKS as hour}
      {@const angle = hourToAngle(hour)}
      {@const [tx1, ty1] = polarToXY(angle, OUTER_R)}
      {@const [tx2, ty2] = polarToXY(angle, OUTER_R + 10)}
      {@const [lx, ly] = polarToXY(angle, OUTER_R + 20)}
      <line x1={tx1} y1={ty1} x2={tx2} y2={ty2} stroke="#475569" stroke-width="1.5" />
      <text
        x={lx}
        y={ly}
        text-anchor="middle"
        dominant-baseline="central"
        fill="#94a3b8"
        font-size="9"
        font-weight="600"
      >{String(hour).padStart(2, '0')}00</text>
    {/each}

    <!-- Minor ticks for every hour -->
    {#each Array(24) as _, h}
      {#if !HOUR_MARKS.includes(h)}
        {@const angle = hourToAngle(h)}
        {@const [tx1, ty1] = polarToXY(angle, OUTER_R)}
        {@const [tx2, ty2] = polarToXY(angle, OUTER_R + 5)}
        <line x1={tx1} y1={ty1} x2={tx2} y2={ty2} stroke="#334155" stroke-width="1" />
      {/if}
    {/each}

    <!-- Center info -->
    <circle cx={CX} cy={CY} r={INNER_R - 4} fill="#0f172a" stroke="#1e3a5f" stroke-width="1" />
    <text x={CX} y={CY - 20} text-anchor="middle" fill="#e2e8f0" font-size="13" font-weight="700">{active.title}</text>
    <text x={CX} y={CY} text-anchor="middle" fill="#94a3b8" font-size="9">{active.subtitle}</text>
    <text x={CX} y={CY + 18} text-anchor="middle" fill="#64748b" font-size="8">
      {crewSize} crew &bull; {active.periods.length} watches/day
    </text>

    <!-- Current time indicator -->
    <circle cx={currentX} cy={currentY} r="5" fill="#22c55e" stroke="#0f172a" stroke-width="2" filter="url(#ws-glow)" />
    <line x1={currentX} y1={currentY} x2={cLineX} y2={cLineY} stroke="#22c55e" stroke-width="1.5" opacity="0.5" />

    <!-- Night arc indicator (subtle) — 2000 to 0600 -->
    <path
      d="M {ns1x} {ns1y} A {OUTER_R + 12} {OUTER_R + 12} 0 0 1 {ne1x} {ne1y}"
      fill="none"
      stroke="#334155"
      stroke-width="3"
      opacity="0.4"
    />
    <!-- Night label -->
    <text x={nlx} y={nly} text-anchor="middle" fill="#475569" font-size="7" font-weight="600">NIGHT</text>

    <!-- Crew legend (bottom) -->
    <g transform="translate({CX - (crewSize * 40) / 2}, 400)">
      {#each Array(crewSize) as _, i}
        {#if true}
          {@const letter = CREW_LETTERS[i]}
          {@const colors = CREW_COLORS[letter]}
          <circle cx={i * 40} cy="0" r="5" fill={colors.fill} />
          <text x={i * 40 + 10} y="3" fill={colors.text} font-size="9" font-weight="600">Watch {letter}</text>
        {/if}
      {/each}
    </g>
  </svg>

  <!-- Hovered period detail -->
  {#if hoveredPeriod !== null}
    {@const period = active.periods[hoveredPeriod]}
    {@const colors = CREW_COLORS[period.crew]}
    {@const duration = period.endHour - period.startHour}
    <div class="max-w-[480px] mx-auto p-3 rounded-lg border transition-all duration-150" style="border-color: {colors.stroke}40; background: {colors.fillLight};">
      <div class="flex items-center gap-2">
        <span class="w-3 h-3 rounded-full flex-shrink-0" style="background: {colors.fill};"></span>
        <span class="text-sm font-bold text-neutral-900 dark:text-white">Watch {period.crew}</span>
        <span class="text-xs text-neutral-500 dark:text-neutral-400">{period.label}</span>
        <span class="text-xs ml-auto px-2 py-0.5 rounded-full" style="color: {colors.text}; background: {colors.fill}20;">{duration}h on deck</span>
      </div>
    </div>
  {/if}

  <!-- Description panel -->
  <div class="max-w-[480px] mx-auto space-y-3">
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{active.description}</p>
    <div class="grid grid-cols-1 sm:grid-cols-2 gap-2">
      <div class="flex items-start gap-2 p-3 rounded-lg bg-emerald-50 dark:bg-emerald-950/20 border border-emerald-200 dark:border-emerald-900">
        <span class="text-emerald-600 dark:text-emerald-400 font-bold text-sm flex-shrink-0">Pros:</span>
        <span class="text-sm text-emerald-800 dark:text-emerald-300">{active.pros}</span>
      </div>
      <div class="flex items-start gap-2 p-3 rounded-lg bg-amber-50 dark:bg-amber-950/20 border border-amber-200 dark:border-amber-900">
        <span class="text-amber-600 dark:text-amber-400 font-bold text-sm flex-shrink-0">Cons:</span>
        <span class="text-sm text-amber-800 dark:text-amber-300">{active.cons}</span>
      </div>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Choose a watch system based on crew size, passage length, and crew preferences. The best system is one everyone can sustain.
  </figcaption>
</figure>
