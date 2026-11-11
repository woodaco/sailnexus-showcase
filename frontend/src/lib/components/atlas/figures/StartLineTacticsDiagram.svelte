<script lang="ts">
  /**
   * Start Line Tactics Diagram — Racing Start Visualization
   *
   * Top-down SVG showing a race start line between committee boat and
   * pin end. Three start positions toggled with pills, an animated
   * countdown timer, laylines, and color-coded boats (green=good, red=bad).
   */

  let activeScenario = $state<'pin' | 'committee' | 'mid-line'>('pin');
  let countdownState = $state<'idle' | 'running' | 'done'>('idle');
  let countdown = $state(300); // 5 minutes in seconds
  let boatProgress = $state(0);
  let animationFrame = $state(0);
  let windBias = $state(5); // -15 to +15 degrees line bias (positive = pin favored)
  let showLaylines = $state(true);

  let timer: ReturnType<typeof setInterval> | undefined;
  let animTimer: ReturnType<typeof setInterval> | undefined;

  // Formatted countdown display (M:SS)
  const countdownDisplay = $derived.by(() => {
    const m = Math.floor(countdown / 60);
    const s = countdown % 60;
    return `${m}:${String(s).padStart(2, '0')}`;
  });

  // Determine favored end based on wind bias
  const favoredEnd = $derived.by(() => {
    if (Math.abs(windBias) < 3) return 'Even line — no significant bias';
    if (windBias > 0) return 'Pin end favored (port bias)';
    return 'Committee boat end favored (starboard bias)';
  });
  const favoredColor = $derived(Math.abs(windBias) < 3 ? '#94a3b8' : windBias > 0 ? '#ef4444' : '#22c55e');

  // Layline angles from each end (simplified)
  const pinLaylineAngle = $derived(45 + windBias);
  const committeeLaylineAngle = $derived(45 - windBias);

  function startCountdown() {
    if (countdownState === 'running') return;
    countdownState = 'running';
    countdown = 300; // 5 minutes
    boatProgress = 0;

    timer = setInterval(() => {
      countdown -= 1;
      // Move boats progressively during the last 60 seconds
      if (countdown <= 60 && countdown > 0) {
        boatProgress = (60 - countdown) / 60 * 0.8; // 80% progress by gun
      }
      if (countdown <= 0) {
        countdown = 0;
        countdownState = 'done';
        clearInterval(timer);
        // Animate boats crossing the line
        let step = 0;
        animTimer = setInterval(() => {
          step += 1;
          boatProgress = 0.8 + Math.min(step / 30, 1) * 0.2;
          if (boatProgress >= 1) clearInterval(animTimer);
        }, 40);
      }
    }, 1000 / 60); // Speed up: 1 real second = 1 minute of race time
  }

  function resetCountdown() {
    clearInterval(timer);
    clearInterval(animTimer);
    countdownState = 'idle';
    countdown = 300;
    boatProgress = 0;
  }

  // Cleanup on destroy
  import { onDestroy } from 'svelte';
  onDestroy(() => {
    clearInterval(timer);
    clearInterval(animTimer);
  });

  interface Scenario {
    title: string;
    description: string;
    why: string;
    boats: {
      x: number;
      y: number;
      rotation: number;
      color: string;
      label: string;
      endX: number;
      endY: number;
    }[];
  }

  const SCENARIOS: Record<string, Scenario> = {
    pin: {
      title: 'Pin End Start',
      description: 'The pin end is favored when the line is skewed — the left side of the line is closer to the first mark.',
      why: 'A boat starting at the pin end sails a shorter distance to the windward mark when the line is biased to port.',
      boats: [
        { x: 145, y: 270, rotation: -35, color: '#22c55e', label: 'Pin starter', endX: 145, endY: 210 },
        { x: 340, y: 258, rotation: -15, color: '#94a3b8', label: 'Mid-line', endX: 340, endY: 210 },
        { x: 470, y: 250, rotation: -10, color: '#94a3b8', label: 'Committee', endX: 470, endY: 200 },
      ],
    },
    committee: {
      title: 'Committee Boat Start',
      description: 'The committee boat end is favored when the right side of the line offers a better angle to the wind.',
      why: 'Starting near the committee boat gives tactical advantage: clear air, ability to tack early, and controlling the right side of the course.',
      boats: [
        { x: 145, y: 270, rotation: -20, color: '#94a3b8', label: 'Pin end', endX: 145, endY: 220 },
        { x: 340, y: 258, rotation: -15, color: '#94a3b8', label: 'Mid-line', endX: 340, endY: 210 },
        { x: 470, y: 248, rotation: -25, color: '#22c55e', label: 'Committee', endX: 470, endY: 195 },
      ],
    },
    'mid-line': {
      title: 'Mid-Line Sag (Common Mistake)',
      description: 'Boats starting in the middle of the line almost always end up behind — they sag back in dirty air from boats on both ends.',
      why: 'The mid-line sag occurs because boats on each end can reach the line at full speed while the middle gets compressed. Avoid this position.',
      boats: [
        { x: 145, y: 260, rotation: -25, color: '#22c55e', label: 'Pin end', endX: 145, endY: 210 },
        { x: 310, y: 278, rotation: -12, color: '#ef4444', label: 'SAGGING', endX: 310, endY: 235 },
        { x: 470, y: 248, rotation: -20, color: '#22c55e', label: 'Committee', endX: 470, endY: 200 },
      ],
    },
  };

  const active = $derived(SCENARIOS[activeScenario]);

  const pills: { key: typeof activeScenario; label: string }[] = [
    { key: 'pin', label: 'Pin End' },
    { key: 'committee', label: 'Committee Boat' },
    { key: 'mid-line', label: 'Mid-Line Sag' },
  ];
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- Scenario selector -->
  <div class="flex flex-wrap gap-2 justify-center">
    {#each pills as pill}
      <button
        type="button"
        onclick={() => { activeScenario = pill.key; resetCountdown(); }}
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
    Interactive figure — select a start position and press play to animate
  </div>

  <svg viewBox="0 0 620 400" class="w-full max-w-[680px] mx-auto" role="img" aria-label="Race start line tactics: {active.title}">
    <defs>
      <marker id="sl-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#38bdf8" />
      </marker>
      <marker id="sl-arrow-gray" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#475569" />
      </marker>
      <radialGradient id="sl-water" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#0c1e3a" />
        <stop offset="100%" stop-color="#020a18" />
      </radialGradient>
      <pattern id="sl-waves" x="0" y="0" width="24" height="24" patternUnits="userSpaceOnUse">
        <path d="M0,12 Q6,10 12,12 Q18,14 24,12" stroke="#1e3a5f" stroke-width="0.5" fill="none" opacity="0.4" />
      </pattern>
      <filter id="sl-glow-green" x="-50%" y="-50%" width="200%" height="200%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="3" result="blur" />
        <feFlood flood-color="#22c55e" flood-opacity="0.5" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
      <filter id="sl-glow-red" x="-50%" y="-50%" width="200%" height="200%">
        <feGaussianBlur in="SourceGraphic" stdDeviation="3" result="blur" />
        <feFlood flood-color="#ef4444" flood-opacity="0.5" result="color" />
        <feComposite in="color" in2="blur" operator="in" result="glow" />
        <feMerge><feMergeNode in="glow" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
    </defs>

    <!-- Water background -->
    <rect width="620" height="400" rx="12" fill="url(#sl-water)" />
    <rect width="620" height="400" rx="12" fill="url(#sl-waves)" />

    <!-- Wind direction arrows -->
    <text x="310" y="22" text-anchor="middle" fill="#38bdf8" font-size="12" font-weight="700">WIND</text>
    {#each [200, 310, 420] as wx}
      <line x1={wx} y1="30" x2={wx} y2="70" stroke="#38bdf8" stroke-width="2" marker-end="url(#sl-arrow)" opacity="0.6" />
    {/each}

    <!-- Start line -->
    <line x1="100" y1="230" x2="510" y2="230" stroke="#f8fafc" stroke-width="3" stroke-dasharray="12 6" />

    <!-- Pin end mark (buoy) -->
    <circle cx="100" cy="230" r="10" fill="#ef4444" stroke="#fca5a5" stroke-width="2" />
    <text x="100" y="260" text-anchor="middle" fill="#fca5a5" font-size="10" font-weight="700">PIN</text>

    <!-- Committee boat -->
    <rect x="495" y="218" width="30" height="24" rx="3" fill="#e2e8f0" stroke="#94a3b8" stroke-width="1.5" />
    <rect x="507" y="210" width="6" height="12" fill="#94a3b8" />
    <rect x="504" y="205" width="12" height="7" rx="1" fill="#f59e0b" />
    <text x="510" y="260" text-anchor="middle" fill="#cbd5e1" font-size="10" font-weight="700">RC</text>

    <!-- Barging zone (committee boat scenario) -->
    {#if activeScenario === 'committee'}
      <path d="M510,218 L540,170 L480,170 Z" fill="#ef4444" fill-opacity="0.12" stroke="#ef4444" stroke-width="1" stroke-dasharray="4 3" stroke-opacity="0.5" />
      <text x="510" y="185" text-anchor="middle" fill="#fca5a5" font-size="8" font-weight="600">BARGING</text>
      <text x="510" y="195" text-anchor="middle" fill="#fca5a5" font-size="8">ZONE</text>
    {/if}

    <!-- Laylines (dashed, angle adjusts with wind bias) -->
    {#if showLaylines}
      {@const pinRad = (pinLaylineAngle * Math.PI) / 180}
      {@const commRad = (committeeLaylineAngle * Math.PI) / 180}
      <line x1="100" y1="230" x2={100 + 160 * Math.sin(pinRad)} y2={230 - 160 * Math.cos(pinRad)} stroke="#a78bfa" stroke-width="1.5" stroke-dasharray="6 4" opacity="0.5" />
      <line x1="510" y1="230" x2={510 - 160 * Math.sin(commRad)} y2={230 - 160 * Math.cos(commRad)} stroke="#a78bfa" stroke-width="1.5" stroke-dasharray="6 4" opacity="0.5" />
      <text x={100 + 80 * Math.sin(pinRad) - 15} y={230 - 80 * Math.cos(pinRad)} fill="#a78bfa" font-size="8" font-weight="600" opacity="0.7">{pinLaylineAngle}°</text>
      <text x={510 - 80 * Math.sin(commRad) + 5} y={230 - 80 * Math.cos(commRad)} fill="#a78bfa" font-size="8" font-weight="600" opacity="0.7">{committeeLaylineAngle}°</text>
    {/if}

    <!-- Favored end indicator -->
    {#if Math.abs(windBias) >= 3}
      {@const fx = windBias > 0 ? 100 : 510}
      <circle cx={fx} cy="230" r="16" fill={favoredColor} fill-opacity="0.15" stroke={favoredColor} stroke-width="1.5">
        <animate attributeName="r" values="14;18;14" dur="2s" repeatCount="indefinite" />
      </circle>
      <text x={fx} y={215} text-anchor="middle" fill={favoredColor} font-size="7" font-weight="700">FAVORED</text>
    {/if}

    <!-- Windward mark -->
    <circle cx="310" cy="80" r="8" fill="#f59e0b" stroke="#fde68a" stroke-width="2" />
    <text x="310" y="68" text-anchor="middle" fill="#fde68a" font-size="9" font-weight="700">WINDWARD MARK</text>

    <!-- Mid-line sag visualization -->
    {#if activeScenario === 'mid-line'}
      <!-- Show the sag curve -->
      <path d="M120,230 Q310,250 500,230" fill="none" stroke="#ef4444" stroke-width="1.5" stroke-dasharray="4 3" opacity="0.6" />
      <text x="310" y="268" text-anchor="middle" fill="#ef4444" font-size="9" font-weight="600">Boats sag behind the line</text>
    {/if}

    <!-- Boats -->
    {#each active.boats as boat}
      {@const bx = countdownState === 'done' ? boat.x + (boat.endX - boat.x) * boatProgress : boat.x}
      {@const by = countdownState === 'done' ? boat.y + (boat.endY - boat.y) * boatProgress : boat.y}
      {@const glowFilter = boat.color === '#22c55e' ? 'url(#sl-glow-green)' : boat.color === '#ef4444' ? 'url(#sl-glow-red)' : ''}
      <g transform="translate({bx}, {by}) rotate({boat.rotation})" filter={glowFilter}>
        <!-- Hull -->
        <path d="M0,-14 L6,8 L4,12 L-4,12 L-6,8 Z" fill={boat.color} stroke="#fff" stroke-width="0.6" stroke-opacity="0.5" />
        <!-- Mast -->
        <line x1="0" y1="-12" x2="0" y2="8" stroke="#fff" stroke-width="1" stroke-opacity="0.5" />
        <!-- Sail -->
        <path d="M0,-12 Q8,-2 0,6" fill="none" stroke="#fff" stroke-width="1.2" stroke-opacity="0.6" stroke-linecap="round" />
      </g>
      <text
        x={bx}
        y={by + 22}
        text-anchor="middle"
        fill={boat.color}
        font-size="9"
        font-weight="700"
      >{boat.label}</text>
    {/each}

    <!-- Countdown timer display (5:00 format) -->
    <g transform="translate(30, 340)">
      <rect x="0" y="0" width="180" height="44" rx="8" fill="#0f172a" stroke="#1e3a5f" stroke-width="1.5" />
      <text x="15" y="16" fill="#94a3b8" font-size="8" font-weight="600">COUNTDOWN TO START</text>
      <!-- Large timer display -->
      <text x="90" y="38" text-anchor="middle" fill={countdown <= 60 ? '#ef4444' : countdown <= 120 ? '#f59e0b' : '#22c55e'} font-size="18" font-weight="800" font-family="monospace">
        {countdownDisplay}
      </text>
      <!-- Progress bar -->
      <rect x="130" y="22" width="40" height="4" rx="2" fill="#1e293b" />
      <rect x="130" y="22" width={40 * (1 - countdown / 300)} height="4" rx="2" fill={countdown <= 60 ? '#ef4444' : '#22c55e'} />
      <!-- Minute markers -->
      {#each [5, 4, 3, 2, 1] as n}
        <text x={130 + (5 - n) * 8} y="36" fill={countdown <= (5 - n + 1) * 60 ? '#22c55e' : '#334155'} font-size="6" font-weight="600">{n}</text>
      {/each}
      {#if countdownState === 'done'}
        <text x="165" y="38" fill="#22c55e" font-size="11" font-weight="800">GO!</text>
      {/if}
    </g>

    <!-- Play / Reset button -->
    <g
      role="button"
      tabindex="0"
      onclick={() => countdownState === 'idle' ? startCountdown() : resetCountdown()}
      onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); countdownState === 'idle' ? startCountdown() : resetCountdown(); } }}
      style="cursor: pointer;"
    >
      <rect x="210" y="345" width="90" height="34" rx="8" fill="#22c55e" fill-opacity="0.15" stroke="#22c55e" stroke-width="1.5" />
      {#if countdownState === 'idle'}
        <!-- Play triangle -->
        <polygon points="245,355 245,373 263,364" fill="#22c55e" />
        <text x="272" y="367" fill="#22c55e" font-size="10" font-weight="700">Start</text>
      {:else}
        <!-- Reset icon -->
        <text x="255" y="367" text-anchor="middle" fill="#22c55e" font-size="10" font-weight="700">Reset</text>
      {/if}
    </g>

    <!-- Legend -->
    <g transform="translate(430, 340)">
      <rect x="0" y="0" width="170" height="44" rx="8" fill="#0f172a" stroke="#1e3a5f" stroke-width="1" />
      <circle cx="15" cy="14" r="5" fill="#22c55e" />
      <text x="26" y="17" fill="#94a3b8" font-size="9">Good position</text>
      <circle cx="15" cy="32" r="5" fill="#ef4444" />
      <text x="26" y="35" fill="#94a3b8" font-size="9">Bad position</text>
      <line x1="100" y1="10" x2="130" y2="10" stroke="#a78bfa" stroke-width="1.5" stroke-dasharray="4 3" />
      <text x="136" y="13" fill="#94a3b8" font-size="9">Layline</text>
    </g>
  </svg>

  <!-- Wind bias slider -->
  <div class="max-w-[680px] mx-auto space-y-3">
    <div class="space-y-2">
      <div class="flex items-center justify-between text-sm">
        <span class="text-neutral-600 dark:text-neutral-400">Line Bias (wind angle to line)</span>
        <span class="font-bold" style="color: {favoredColor}">{windBias > 0 ? '+' : ''}{windBias}°</span>
      </div>
      <input
        type="range"
        min="-15"
        max="15"
        step="1"
        bind:value={windBias}
        class="w-full h-2 rounded-full appearance-none cursor-pointer bg-gradient-to-r from-green-500 via-neutral-400 to-red-500
          [&::-webkit-slider-thumb]:appearance-none [&::-webkit-slider-thumb]:w-5 [&::-webkit-slider-thumb]:h-5 [&::-webkit-slider-thumb]:rounded-full [&::-webkit-slider-thumb]:bg-white [&::-webkit-slider-thumb]:shadow-md [&::-webkit-slider-thumb]:cursor-grab [&::-webkit-slider-thumb]:border-2 [&::-webkit-slider-thumb]:border-neutral-400
          [&::-moz-range-thumb]:w-5 [&::-moz-range-thumb]:h-5 [&::-moz-range-thumb]:rounded-full [&::-moz-range-thumb]:bg-white [&::-moz-range-thumb]:shadow-md [&::-moz-range-thumb]:cursor-grab [&::-moz-range-thumb]:border-2 [&::-moz-range-thumb]:border-neutral-400"
        aria-label="Adjust line bias"
      />
      <div class="flex justify-between text-xs text-neutral-500">
        <span>Committee favored</span>
        <span>Even</span>
        <span>Pin favored</span>
      </div>
    </div>
    <div class="flex items-center gap-3">
      <div class="text-sm font-medium" style="color: {favoredColor}">{favoredEnd}</div>
      <button
        type="button"
        onclick={() => showLaylines = !showLaylines}
        class="px-2 py-1 text-xs rounded border transition-colors
          {showLaylines ? 'border-purple-500 bg-purple-500/10 text-purple-400' : 'border-neutral-600 text-neutral-500'}"
      >{showLaylines ? 'Laylines: ON' : 'Laylines: OFF'}</button>
    </div>
  </div>

  <!-- Description panel -->
  <div class="max-w-[680px] mx-auto space-y-2">
    <h4 class="text-base font-bold text-neutral-900 dark:text-white">{active.title}</h4>
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{active.description}</p>
    <div class="flex items-start gap-2 p-3 rounded-lg bg-ocean-50 dark:bg-ocean-950/20 border border-ocean-200 dark:border-ocean-900">
      <span class="text-ocean-600 dark:text-ocean-400 font-bold text-sm flex-shrink-0">Why:</span>
      <span class="text-sm text-ocean-800 dark:text-ocean-300">{active.why}</span>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Race start tactics — the start is often the most decisive moment of a race
  </figcaption>
</figure>
