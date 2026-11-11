<script lang="ts">
  /**
   * MOB Recovery Diagram
   *
   * Top-down view of water with MOB marker. Two recovery approaches
   * toggleable: Quick-stop and Figure-eight, each with animated path
   * showing the boat's course through the maneuver. Step labels,
   * wind direction arrow, and current MOB position.
   */

  let maneuver = $state<'quick-stop' | 'figure-eight'>('quick-stop');
  let animating = $state(false);
  let pathProgress = $state(1); // 0-1, 1 = fully shown
  let animFrame = $state(0);
  let showCrewPositions = $state(true);
  let drillTimerRunning = $state(false);
  let drillElapsed = $state(0); // seconds
  let drillTimerRef: ReturnType<typeof setInterval> | undefined;

  import { onDestroy } from 'svelte';

  function startDrillTimer() {
    if (drillTimerRunning) return;
    drillTimerRunning = true;
    drillElapsed = 0;
    replay(); // auto-start animation
    drillTimerRef = setInterval(() => {
      drillElapsed += 1;
    }, 1000);
  }

  function stopDrillTimer() {
    drillTimerRunning = false;
    clearInterval(drillTimerRef);
  }

  function resetDrillTimer() {
    stopDrillTimer();
    drillElapsed = 0;
  }

  onDestroy(() => clearInterval(drillTimerRef));

  const drillTimeFormatted = $derived.by(() => {
    const m = Math.floor(drillElapsed / 60);
    const s = drillElapsed % 60;
    return `${m}:${String(s).padStart(2, '0')}`;
  });

  // Quick-Stop path: tack immediately, circle back
  // Coordinates in a 500x400 viewBox, MOB at center-right
  const QUICK_STOP_PATH = 'M 150,320 L 150,260 Q 150,200 200,180 Q 260,155 310,180 Q 360,210 340,260 Q 320,310 280,320 L 260,310';
  const QUICK_STOP_STEPS = [
    { x: 150, y: 320, label: '1. MOB! Alert crew', anchor: 'end' as const, crew: 'Helmsman: shout MOB', time: '0 sec' },
    { x: 155, y: 240, label: '2. Tack immediately', anchor: 'end' as const, crew: 'Spotter: point at MOB', time: '~10 sec' },
    { x: 240, y: 155, label: '3. Head to wind', anchor: 'middle' as const, crew: 'Thrower: deploy cushion/ring', time: '~20 sec' },
    { x: 355, y: 230, label: '4. Bear away', anchor: 'start' as const, crew: 'Helmsman: controlled turn', time: '~40 sec' },
    { x: 310, y: 320, label: '5. Approach on close reach', anchor: 'start' as const, crew: 'All: prepare recovery gear', time: '~60 sec' },
    { x: 260, y: 305, label: '6. Stop alongside', anchor: 'start' as const, crew: 'Thrower: heaving line to MOB', time: '~90 sec' },
  ];

  // Figure-eight path: reach off, jibe, return on reciprocal
  const FIGURE_EIGHT_PATH = 'M 150,320 L 150,200 L 250,140 Q 310,110 360,140 Q 400,170 380,220 Q 360,270 310,290 L 260,310';
  const FIGURE_EIGHT_STEPS = [
    { x: 150, y: 320, label: '1. MOB! Alert crew', anchor: 'end' as const, crew: 'Helmsman: shout MOB', time: '0 sec' },
    { x: 150, y: 200, label: '2. Reach off (beam reach)', anchor: 'end' as const, crew: 'Spotter: point at MOB continuously', time: '~15 sec' },
    { x: 250, y: 132, label: '3. Jibe', anchor: 'middle' as const, crew: 'Thrower: deploy marker/cushion', time: '~30 sec' },
    { x: 375, y: 155, label: '4. Broad reach back', anchor: 'start' as const, crew: 'Helmsman: controlled jibe', time: '~60 sec' },
    { x: 370, y: 250, label: '5. Close reach to MOB', anchor: 'start' as const, crew: 'All: prepare recovery gear', time: '~90 sec' },
    { x: 260, y: 305, label: '6. Stop alongside', anchor: 'start' as const, crew: 'Thrower: heaving line to MOB', time: '~120 sec' },
  ];

  const activePath = $derived(maneuver === 'quick-stop' ? QUICK_STOP_PATH : FIGURE_EIGHT_PATH);
  const activeSteps = $derived(maneuver === 'quick-stop' ? QUICK_STOP_STEPS : FIGURE_EIGHT_STEPS);

  function replay() {
    if (animating) return;
    animating = true;
    pathProgress = 0;
    const start = performance.now();
    const duration = 2000;

    function tick(now: number) {
      const elapsed = now - start;
      pathProgress = Math.min(1, elapsed / duration);
      animFrame = animFrame; // keep reactive
      if (pathProgress < 1) {
        requestAnimationFrame(tick);
      } else {
        animating = false;
      }
    }
    requestAnimationFrame(tick);
  }

  // MOB position
  const MOB_X = 250;
  const MOB_Y = 300;
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — toggle between Quick-Stop and Figure-Eight recovery maneuvers
  </div>

  <svg viewBox="0 0 500 400" class="w-full max-w-[560px] mx-auto" role="img" aria-label="Man overboard recovery diagram showing boat maneuver path and step labels">
    <defs>
      <!-- Water pattern -->
      <pattern id="mob-water" x="0" y="0" width="40" height="40" patternUnits="userSpaceOnUse">
        <path d="M0,20 Q10,15 20,20 Q30,25 40,20" fill="none" stroke="#1e3a5f" stroke-width="0.8" opacity="0.4" />
        <path d="M0,35 Q10,30 20,35 Q30,40 40,35" fill="none" stroke="#1e3a5f" stroke-width="0.6" opacity="0.3" />
      </pattern>
      <!-- Path arrow -->
      <marker id="mob-path-arrow" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#fbbf24" />
      </marker>
      <!-- Wind arrow -->
      <marker id="mob-wind-arrow" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#94a3b8" />
      </marker>
    </defs>

    <!-- Water background -->
    <rect x="0" y="0" width="500" height="400" rx="8" fill="#0c1a2e" />
    <rect x="0" y="0" width="500" height="400" rx="8" fill="url(#mob-water)" />

    <!-- Wind direction indicator -->
    <g>
      <line x1="60" y1="50" x2="60" y2="110" stroke="#94a3b8" stroke-width="2" marker-end="url(#mob-wind-arrow)" />
      <text x="60" y="38" fill="#cbd5e1" font-size="10" font-weight="700" text-anchor="middle">WIND</text>
    </g>

    <!-- Maneuver path -->
    <path
      d={activePath}
      fill="none"
      stroke="#fbbf24"
      stroke-width="3"
      stroke-dasharray="8 4"
      stroke-linecap="round"
      stroke-linejoin="round"
      marker-end="url(#mob-path-arrow)"
      opacity={pathProgress < 1 ? 0.3 : 0.9}
    />

    <!-- Animated path overlay (solid, reveals with progress) -->
    {#if pathProgress < 1}
      <path
        d={activePath}
        fill="none"
        stroke="#fbbf24"
        stroke-width="3"
        stroke-linecap="round"
        stroke-linejoin="round"
        pathLength="1"
        stroke-dasharray="{pathProgress} {1 - pathProgress}"
        opacity="0.9"
      />
    {/if}

    <!-- Step labels with crew positions and time estimates -->
    {#each activeSteps as step, i}
      <g opacity={pathProgress >= (i / (activeSteps.length - 1)) ? 1 : 0.3}>
        <!-- Step dot -->
        <circle cx={step.x} cy={step.y} r="4" fill="#fbbf24" stroke="#0c1a2e" stroke-width="1.5" />
        <!-- Step label -->
        <text
          x={step.anchor === 'end' ? step.x - 10 : step.anchor === 'start' ? step.x + 10 : step.x}
          y={step.y - 10}
          fill="#e2e8f0"
          font-size="8"
          font-weight="600"
          text-anchor={step.anchor}
        >{step.label}</text>
        <!-- Time estimate badge -->
        <text
          x={step.anchor === 'end' ? step.x - 10 : step.anchor === 'start' ? step.x + 10 : step.x}
          y={step.y - 20}
          fill="#94a3b8"
          font-size="6"
          font-weight="500"
          text-anchor={step.anchor}
        >{step.time}</text>
        <!-- Crew position annotation -->
        {#if showCrewPositions}
          <text
            x={step.anchor === 'end' ? step.x - 10 : step.anchor === 'start' ? step.x + 10 : step.x}
            y={step.y + 6}
            fill="#06b6d4"
            font-size="6"
            font-weight="500"
            text-anchor={step.anchor}
            font-style="italic"
          >{step.crew}</text>
        {/if}
      </g>
    {/each}

    <!-- Boat icon at start position -->
    <g transform="translate(150, 340) scale(1.2)">
      <path d="M0,-12 L5,7 L3,10 L-3,10 L-5,7 Z" fill="#f8fafc" stroke="#94a3b8" stroke-width="0.7" />
      <line x1="0" y1="-10" x2="0" y2="7" stroke="#e2e8f0" stroke-width="1" />
      <path d="M0,-10 Q7,-2 0,5" fill="none" stroke="#38bdf8" stroke-width="1.4" stroke-linecap="round" />
    </g>
    <text x="150" y="370" fill="#94a3b8" font-size="8" text-anchor="middle">Start position</text>

    <!-- MOB marker -->
    <g>
      <!-- Pulsing ring -->
      <circle cx={MOB_X} cy={MOB_Y} r="18" fill="none" stroke="#ef4444" stroke-width="1.5" opacity="0.3">
        <animate attributeName="r" values="14;22;14" dur="2s" repeatCount="indefinite" />
        <animate attributeName="opacity" values="0.5;0.1;0.5" dur="2s" repeatCount="indefinite" />
      </circle>
      <!-- Inner ring -->
      <circle cx={MOB_X} cy={MOB_Y} r="10" fill="#ef4444" fill-opacity="0.2" stroke="#ef4444" stroke-width="2" />
      <!-- Person icon -->
      <circle cx={MOB_X} cy={MOB_Y - 3} r="3" fill="#ef4444" />
      <line x1={MOB_X} y1={MOB_Y} x2={MOB_X} y2={MOB_Y + 5} stroke="#ef4444" stroke-width="1.5" />
      <text x={MOB_X} y={MOB_Y + 24} fill="#f87171" font-size="9" font-weight="700" text-anchor="middle">MOB</text>
    </g>

    <!-- Compass rose (small, bottom right) -->
    <g transform="translate(450, 360)">
      <circle cx="0" cy="0" r="18" fill="#0f172a" stroke="#334155" stroke-width="1" />
      <line x1="0" y1="-14" x2="0" y2="14" stroke="#475569" stroke-width="0.8" />
      <line x1="-14" y1="0" x2="14" y2="0" stroke="#475569" stroke-width="0.8" />
      <text x="0" y="-17" fill="#e2e8f0" font-size="7" font-weight="700" text-anchor="middle">N</text>
      <text x="0" y="22" fill="#94a3b8" font-size="6" text-anchor="middle">S</text>
      <text x="19" y="3" fill="#94a3b8" font-size="6" text-anchor="start">E</text>
      <text x="-19" y="3" fill="#94a3b8" font-size="6" text-anchor="end">W</text>
    </g>
  </svg>

  <!-- Controls -->
  <div class="flex flex-col sm:flex-row items-center justify-center gap-3 max-w-[560px] mx-auto flex-wrap">
    <div class="flex rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-800">
      <button
        type="button"
        onclick={() => { maneuver = 'quick-stop'; pathProgress = 1; }}
        class="px-4 py-2 text-sm font-medium transition-colors duration-150
          {maneuver === 'quick-stop'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        Quick-Stop
      </button>
      <button
        type="button"
        onclick={() => { maneuver = 'figure-eight'; pathProgress = 1; }}
        class="px-4 py-2 text-sm font-medium transition-colors duration-150
          {maneuver === 'figure-eight'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        Figure-Eight
      </button>
    </div>
    <button
      type="button"
      onclick={replay}
      disabled={animating}
      class="px-4 py-2 text-sm font-medium rounded-lg border border-neutral-200 dark:border-neutral-800 text-neutral-700 dark:text-neutral-300 hover:bg-neutral-50 dark:hover:bg-neutral-900 transition-colors disabled:opacity-50 disabled:cursor-not-allowed"
    >
      {animating ? 'Animating...' : 'Replay Animation'}
    </button>
    <button
      type="button"
      onclick={() => showCrewPositions = !showCrewPositions}
      class="px-3 py-2 text-sm font-medium rounded-lg border transition-colors
        {showCrewPositions ? 'border-cyan-500 bg-cyan-500/10 text-cyan-400' : 'border-neutral-300 dark:border-neutral-700 text-neutral-500'}"
    >
      {showCrewPositions ? 'Crew: ON' : 'Crew: OFF'}
    </button>
  </div>

  <!-- Drill timer -->
  <div class="max-w-[560px] mx-auto">
    <div class="flex items-center justify-between rounded-lg border border-neutral-200 dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-900 p-3">
      <div>
        <div class="text-xs uppercase tracking-wider text-neutral-500 font-medium">MOB Drill Timer</div>
        <div class="text-2xl font-bold font-mono {drillTimerRunning ? 'text-red-500' : 'text-neutral-700 dark:text-neutral-300'}">{drillTimeFormatted}</div>
      </div>
      <div class="flex gap-2">
        {#if !drillTimerRunning}
          <button
            type="button"
            onclick={startDrillTimer}
            class="px-3 py-1.5 text-sm font-medium rounded-lg bg-red-500 text-white hover:bg-red-600 transition-colors"
          >Start Drill</button>
        {:else}
          <button
            type="button"
            onclick={stopDrillTimer}
            class="px-3 py-1.5 text-sm font-medium rounded-lg bg-amber-500 text-white hover:bg-amber-600 transition-colors"
          >Stop</button>
        {/if}
        <button
          type="button"
          onclick={resetDrillTimer}
          class="px-3 py-1.5 text-sm font-medium rounded-lg border border-neutral-300 dark:border-neutral-700 text-neutral-600 dark:text-neutral-400"
        >Reset</button>
      </div>
    </div>
    <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-1 italic">Target: recover MOB within 3 minutes in calm conditions</p>
  </div>

  <!-- Maneuver description -->
  <div class="max-w-[560px] mx-auto rounded-lg bg-neutral-50 dark:bg-neutral-900 p-4">
    {#if maneuver === 'quick-stop'}
      <div class="text-sm text-neutral-700 dark:text-neutral-300">
        <span class="font-semibold text-neutral-900 dark:text-white">Quick-Stop:</span>
        Tack immediately when the alarm is raised, keeping the boat close to the MOB. Circle back under control and approach on a close reach.
        Best for short-handed crews and moderate conditions.
      </div>
    {:else}
      <div class="text-sm text-neutral-700 dark:text-neutral-300">
        <span class="font-semibold text-neutral-900 dark:text-white">Figure-Eight:</span>
        Reach off on a beam reach to create separation, then jibe and return on the reciprocal course.
        Provides more time to prepare and is reliable in heavy weather, but takes the boat further from the MOB initially.
      </div>
    {/if}
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Top-down view of two standard man-overboard recovery maneuvers. Wind is from the north. Always assign a spotter to point at the MOB continuously.
  </figcaption>
</figure>
