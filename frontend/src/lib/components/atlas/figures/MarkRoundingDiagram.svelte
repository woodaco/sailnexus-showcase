<script lang="ts">
  /**
   * Mark Rounding Diagram — Racing Rules Visualization
   *
   * Top-down SVG showing a windward mark with two boats approaching.
   * Three scenarios toggled: inside overlap, no overlap at zone,
   * and tacking at the mark. Zone circle drawn around the mark,
   * approach/exit paths with arrows, and rule citations.
   */

  type ScenarioKey = 'inside-overlap' | 'no-overlap' | 'tacking';
  let activeScenario = $state<ScenarioKey>('inside-overlap');

  interface Boat {
    x: number;
    y: number;
    rotation: number;
    color: string;
    label: string;
    /** Approach path (SVG path d) */
    approachPath: string;
    /** Exit path (SVG path d) */
    exitPath: string;
  }

  interface Scenario {
    key: ScenarioKey;
    title: string;
    rule: string;
    ruleNumber: string;
    description: string;
    outcome: string;
    boats: [Boat, Boat];
    zoneHighlight: string; // Which area to emphasize
  }

  const MARK_CX = 300;
  const MARK_CY = 140;
  const ZONE_R = 75; // 3 boat-lengths zone

  // Wind direction rotator (0=north, 90=east, etc.)
  let windAngle = $state(0);
  let markType = $state<'windward' | 'leeward'>('windward');
  let animatingPath = $state(false);
  let pathReveal = $state(1); // 0-1

  const windLabel = $derived.by(() => {
    const dirs = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'];
    return dirs[Math.round(((windAngle % 360 + 360) % 360) / 45) % 8];
  });

  const tacticalNote = $derived.by(() => {
    if (markType === 'windward') {
      return 'Windward mark: approach wide, round tight. This gives you room at the mark and a better exit angle to the next leg.';
    }
    return 'Leeward mark: approach wide, exit tight. Sail high around the mark to protect your wind and gain weather gauge.';
  });

  function replayPath() {
    if (animatingPath) return;
    animatingPath = true;
    pathReveal = 0;
    const start = performance.now();
    function tick(now: number) {
      pathReveal = Math.min(1, (now - start) / 2000);
      if (pathReveal < 1) requestAnimationFrame(tick);
      else animatingPath = false;
    }
    requestAnimationFrame(tick);
  }

  const SCENARIOS: Scenario[] = [
    {
      key: 'inside-overlap',
      title: 'Inside Overlap at the Zone',
      rule: 'Rule 18.2(b): When boats are overlapped, the outside boat shall give the inside boat mark-room.',
      ruleNumber: '18.2(b)',
      description: 'Blue (inside) established an overlap before reaching the zone circle. Green (outside) must give Blue room to round the mark.',
      outcome: 'Inside boat has rights and rounds first. Outside boat must give mark-room.',
      boats: [
        {
          x: 260, y: 260, rotation: -20, color: '#0ea5e9', label: 'Inside (rights)',
          approachPath: 'M260,310 L260,260',
          exitPath: 'M260,260 Q275,155 340,130',
        },
        {
          x: 320, y: 270, rotation: -15, color: '#22c55e', label: 'Outside (gives room)',
          approachPath: 'M320,320 L320,270',
          exitPath: 'M320,270 Q350,170 390,140',
        },
      ],
      zoneHighlight: 'overlap',
    },
    {
      key: 'no-overlap',
      title: 'No Overlap at the Zone',
      rule: 'Rule 18.2(a): If a boat is clear ahead when she reaches the zone, the boat clear astern shall keep clear.',
      ruleNumber: '18.2(a)',
      description: 'Green reached the zone clear ahead. Blue is clear astern with no overlap and must keep clear throughout the rounding.',
      outcome: 'Lead boat (Green) rounds freely. Trailing boat (Blue) must keep clear.',
      boats: [
        {
          x: 285, y: 230, rotation: -15, color: '#22c55e', label: 'Clear ahead (rights)',
          approachPath: 'M285,300 L285,230',
          exitPath: 'M285,230 Q300,155 360,130',
        },
        {
          x: 290, y: 320, rotation: -12, color: '#ef4444', label: 'Clear astern (keeps clear)',
          approachPath: 'M290,370 L290,320',
          exitPath: 'M290,320 Q310,250 290,220',
        },
      ],
      zoneHighlight: 'no-overlap',
    },
    {
      key: 'tacking',
      title: 'Tacking at the Mark',
      rule: 'Rule 18.3: If a boat tacks in the zone, she shall not cause another boat to sail above close-hauled.',
      ruleNumber: '18.3',
      description: 'Blue approaches on port layline and must tack at the mark. If Green is on starboard, Blue must tack without forcing Green above close-hauled.',
      outcome: 'The tacking boat must not interfere. Approach on the correct layline to avoid this situation.',
      boats: [
        {
          x: 220, y: 210, rotation: 25, color: '#0ea5e9', label: 'Tacking (restricted)',
          approachPath: 'M160,280 L220,210',
          exitPath: 'M220,210 Q260,160 320,145',
        },
        {
          x: 340, y: 240, rotation: -20, color: '#22c55e', label: 'Starboard (rights)',
          approachPath: 'M340,310 L340,240',
          exitPath: 'M340,240 Q350,170 380,145',
        },
      ],
      zoneHighlight: 'tacking',
    },
  ];

  const active = $derived(SCENARIOS.find((s) => s.key === activeScenario)!);

  const pills: { key: ScenarioKey; label: string }[] = [
    { key: 'inside-overlap', label: 'Inside Overlap' },
    { key: 'no-overlap', label: 'No Overlap' },
    { key: 'tacking', label: 'Tacking at Mark' },
  ];
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- Scenario selector -->
  <div class="flex flex-wrap gap-2 justify-center">
    {#each pills as pill}
      <button
        type="button"
        onclick={() => (activeScenario = pill.key)}
        class="px-3 py-1.5 rounded-full text-xs font-medium transition-all duration-200
          {activeScenario === pill.key
            ? 'bg-ocean-600 text-white shadow-md'
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
      >
        {pill.label}
      </button>
    {/each}
  </div>

  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — select a scenario to see the ruling
  </div>

  <svg viewBox="0 0 560 420" class="w-full max-w-[620px] mx-auto" role="img" aria-label="Mark rounding scenario: {active.title}">
    <defs>
      <marker id="mr-arrow-blue" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#0ea5e9" />
      </marker>
      <marker id="mr-arrow-green" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#22c55e" />
      </marker>
      <marker id="mr-arrow-red" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
      <marker id="mr-arrow-wind" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#38bdf8" />
      </marker>
      <radialGradient id="mr-water" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#0c1e3a" />
        <stop offset="100%" stop-color="#020a18" />
      </radialGradient>
      <pattern id="mr-waves" x="0" y="0" width="24" height="24" patternUnits="userSpaceOnUse">
        <path d="M0,12 Q6,10 12,12 Q18,14 24,12" stroke="#1e3a5f" stroke-width="0.5" fill="none" opacity="0.4" />
      </pattern>
      <filter id="mr-glow" x="-50%" y="-50%" width="200%" height="200%">
        <feGaussianBlur stdDeviation="3" result="blur" />
        <feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
    </defs>

    <!-- Water background -->
    <rect width="560" height="420" rx="12" fill="url(#mr-water)" />
    <rect width="560" height="420" rx="12" fill="url(#mr-waves)" />

    <!-- Wind direction (rotatable) -->
    <g transform="translate(280, 50)">
      <text x="0" y="-30" text-anchor="middle" fill="#38bdf8" font-size="12" font-weight="700">WIND ({windLabel})</text>
      {#each [-60, 0, 60] as offset}
        {@const rad = (windAngle * Math.PI) / 180}
        {@const sx = offset * Math.cos(rad)}
        {@const sy = offset * Math.sin(rad)}
        <line
          x1={sx}
          y1={sy - 20}
          x2={sx + 40 * Math.sin(rad)}
          y2={sy - 20 + 40 * Math.cos(rad)}
          stroke="#38bdf8" stroke-width="2" marker-end="url(#mr-arrow-wind)" opacity="0.6"
        />
      {/each}
    </g>

    <!-- Zone circle (3 boat-lengths) -->
    <circle
      cx={MARK_CX}
      cy={MARK_CY}
      r={ZONE_R}
      fill="#f59e0b"
      fill-opacity="0.06"
      stroke="#f59e0b"
      stroke-width="2"
      stroke-dasharray="8 5"
      stroke-opacity="0.5"
    />
    <text x={MARK_CX + ZONE_R + 6} y={MARK_CY - 5} fill="#f59e0b" font-size="9" font-weight="600" opacity="0.8">Zone</text>
    <text x={MARK_CX + ZONE_R + 6} y={MARK_CY + 6} fill="#f59e0b" font-size="8" opacity="0.7">(3 boat-lengths)</text>

    <!-- Mark (buoy) -->
    <circle cx={MARK_CX} cy={MARK_CY} r="10" fill={markType === 'windward' ? '#f59e0b' : '#22c55e'} stroke={markType === 'windward' ? '#fde68a' : '#86efac'} stroke-width="2.5" filter="url(#mr-glow)" />
    <text x={MARK_CX} y={MARK_CY + 4} text-anchor="middle" fill="#0f172a" font-size="8" font-weight="800">M</text>
    <text x={MARK_CX} y={MARK_CY - 18} text-anchor="middle" fill={markType === 'windward' ? '#fde68a' : '#86efac'} font-size="9" font-weight="700">{markType === 'windward' ? 'WINDWARD' : 'LEEWARD'} MARK</text>

    <!-- Approach paths -->
    {#each active.boats as boat}
      {@const arrowId = boat.color === '#0ea5e9' ? 'mr-arrow-blue' : boat.color === '#22c55e' ? 'mr-arrow-green' : 'mr-arrow-red'}
      <path
        d={boat.approachPath}
        fill="none"
        stroke={boat.color}
        stroke-width="2"
        stroke-dasharray="6 4"
        stroke-opacity={animatingPath ? Math.min(1, pathReveal * 2) * 0.6 : 0.6}
        marker-end="url(#{arrowId})"
      />
    {/each}

    <!-- Exit paths -->
    {#each active.boats as boat}
      {@const arrowId = boat.color === '#0ea5e9' ? 'mr-arrow-blue' : boat.color === '#22c55e' ? 'mr-arrow-green' : 'mr-arrow-red'}
      <path
        d={boat.exitPath}
        fill="none"
        stroke={boat.color}
        stroke-width="2"
        stroke-opacity={animatingPath ? Math.max(0, (pathReveal - 0.4) / 0.6) * 0.4 : 0.4}
        marker-end="url(#{arrowId})"
      />
    {/each}

    <!-- Overlap indicator (for inside-overlap scenario) -->
    {#if activeScenario === 'inside-overlap'}
      <line x1="240" y1="265" x2="340" y2="265" stroke="#fde68a" stroke-width="1" stroke-dasharray="3 3" opacity="0.6" />
      <text x="290" y="290" text-anchor="middle" fill="#fde68a" font-size="8" font-weight="600">Overlap established</text>
    {/if}

    <!-- Tacking arc indicator -->
    {#if activeScenario === 'tacking'}
      <path d="M220,210 Q240,190 260,180" fill="none" stroke="#0ea5e9" stroke-width="1.5" stroke-dasharray="3 2" opacity="0.6" />
      <text x="200" y="180" fill="#0ea5e9" font-size="8" font-weight="600">Tack</text>
    {/if}

    <!-- Boats -->
    {#each active.boats as boat}
      <g transform="translate({boat.x}, {boat.y}) rotate({boat.rotation})">
        <path d="M0,-14 L6,8 L4,12 L-4,12 L-6,8 Z" fill={boat.color} stroke="#fff" stroke-width="0.6" stroke-opacity="0.5" />
        <line x1="0" y1="-12" x2="0" y2="8" stroke="#fff" stroke-width="1" stroke-opacity="0.5" />
        <path d="M0,-12 Q8,-2 0,6" fill="none" stroke="#fff" stroke-width="1.2" stroke-opacity="0.6" stroke-linecap="round" />
      </g>
      <text
        x={boat.x}
        y={boat.y + 24}
        text-anchor="middle"
        fill={boat.color}
        font-size="9"
        font-weight="700"
      >{boat.label}</text>
    {/each}

    <!-- Legend -->
    <g transform="translate(15, 370)">
      <rect x="0" y="0" width="230" height="36" rx="6" fill="#0c1e3a" fill-opacity="0.8" stroke="#1e3a5f" stroke-width="0.5" />
      <circle cx="14" cy="12" r="5" fill="#f59e0b" />
      <text x="26" y="15" fill="#94a3b8" font-size="9">Windward mark</text>
      <circle cx="120" cy="12" r="5" fill="#f59e0b" fill-opacity="0.2" stroke="#f59e0b" stroke-width="1" stroke-dasharray="2 2" />
      <text x="132" y="15" fill="#94a3b8" font-size="9">3-length zone</text>
      <line x1="14" y1="28" x2="40" y2="28" stroke="#94a3b8" stroke-width="1.5" stroke-dasharray="4 3" />
      <text x="46" y="31" fill="#94a3b8" font-size="9">Approach / exit paths</text>
    </g>
  </svg>

  <!-- Wind & mark controls -->
  <div class="max-w-[620px] mx-auto space-y-3">
    <!-- Wind direction slider -->
    <div class="space-y-2">
      <div class="flex items-center justify-between text-sm">
        <span class="text-neutral-600 dark:text-neutral-400">Wind Direction</span>
        <span class="font-bold text-sky-400">{windAngle}° ({windLabel})</span>
      </div>
      <input
        type="range"
        min="0"
        max="359"
        step="5"
        bind:value={windAngle}
        class="w-full h-2 rounded-full appearance-none cursor-pointer bg-gradient-to-r from-sky-400 via-sky-600 to-sky-400
          [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:w-5 [&::-webkit-slider-thumb]:h-5 [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:bg-sky-400 [&::-webkit-slider-thumb]:shadow-md [&::-webkit-slider-thumb]:cursor-grab [&::-webkit-slider-thumb]:border-2 [&::-webkit-slider-thumb]:border-white
          [&::-moz-range-thumb]:w-5 [&::-moz-range-thumb]:h-5 [&::-moz-range-thumb]:rounded-full [&::-moz-range-thumb]:bg-sky-400 [&::-moz-range-thumb]:shadow-md [&::-moz-range-thumb]:cursor-grab [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-white"
        aria-label="Rotate wind direction"
      />
    </div>

    <!-- Mark type & replay -->
    <div class="flex flex-wrap items-center justify-center gap-3">
      <div class="flex rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-800">
        <button
          type="button"
          onclick={() => markType = 'windward'}
          class="px-3 py-1.5 text-xs font-medium transition-colors
            {markType === 'windward' ? 'bg-ocean-600 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
        >Windward Mark</button>
        <button
          type="button"
          onclick={() => markType = 'leeward'}
          class="px-3 py-1.5 text-xs font-medium transition-colors
            {markType === 'leeward' ? 'bg-ocean-600 text-white' : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
        >Leeward Mark</button>
      </div>
      <button
        type="button"
        onclick={replayPath}
        disabled={animatingPath}
        class="px-3 py-1.5 text-xs font-medium rounded-lg border border-neutral-200 dark:border-neutral-800 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-50 dark:hover:bg-neutral-900 transition-colors disabled:opacity-50"
      >{animatingPath ? 'Replaying...' : 'Replay Path'}</button>
    </div>

    <!-- Tactical note -->
    <div class="flex items-start gap-2 p-3 rounded-lg bg-amber-50 dark:bg-amber-950/20 border border-amber-200 dark:border-amber-900">
      <span class="text-amber-600 dark:text-amber-400 font-bold text-sm flex-shrink-0">Tactic:</span>
      <span class="text-sm text-amber-800 dark:text-amber-300">{tacticalNote}</span>
    </div>
  </div>

  <!-- Rule citation & description -->
  <div class="max-w-[620px] mx-auto space-y-3">
    <div class="text-center">
      <p class="text-sm font-semibold text-ocean-600 dark:text-ocean-400">{active.rule}</p>
      <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-1">
        Racing Rules of Sailing (RRS) -- Rule {active.ruleNumber}
      </p>
    </div>
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{active.description}</p>
    <div class="flex items-start gap-2 p-3 rounded-lg bg-ocean-50 dark:bg-ocean-950/20 border border-ocean-200 dark:border-ocean-900">
      <span class="text-ocean-600 dark:text-ocean-400 font-bold text-sm flex-shrink-0">Outcome:</span>
      <span class="text-sm text-ocean-800 dark:text-ocean-300">{active.outcome}</span>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Mark rounding rules -- understanding right-of-way at the mark is essential for clean racing
  </figcaption>
</figure>
