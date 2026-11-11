<script lang="ts">
  /**
   * Beaufort Scale Visual
   *
   * Interactive SVG showing all 13 Beaufort force levels (0-12)
   * with color-coded rows, wind speed ranges, names, animated wave
   * illustrations, and expandable detail panels with sea state,
   * sail plan, and sailing advice.
   */
  import { onMount } from 'svelte';

  interface BeaufortEntry {
    force: number;
    name: string;
    knotsMin: number;
    knotsMax: number;
    waveHeight: number; // visual wave amplitude in SVG units
    color: string;
    seaState: string;
    waveHeightFt: string;
    waveHeightM: string;
    sailPlan: string;
    advice: string;
  }

  const BEAUFORT: BeaufortEntry[] = [
    { force: 0,  name: 'Calm',             knotsMin: 0,  knotsMax: 0,   waveHeight: 0,  color: '#bfdbfe', seaState: 'Sea like a mirror', waveHeightFt: '0 ft', waveHeightM: '0 m', sailPlan: 'Motor or wait', advice: 'No sailing possible. Good time for maintenance and fishing.' },
    { force: 1,  name: 'Light Air',        knotsMin: 1,  knotsMax: 3,   waveHeight: 1,  color: '#93c5fd', seaState: 'Ripples without crests', waveHeightFt: '0-0.3 ft', waveHeightM: '0-0.1 m', sailPlan: 'Full sail, light genoa', advice: 'Barely steerable. Light-air sails help. Keep weight forward and low.' },
    { force: 2,  name: 'Light Breeze',     knotsMin: 4,  knotsMax: 6,   waveHeight: 2,  color: '#60a5fa', seaState: 'Small wavelets, glassy crests', waveHeightFt: '0.3-1 ft', waveHeightM: '0.1-0.3 m', sailPlan: 'Full main, large genoa', advice: 'Pleasant sailing. Wind vane visible. Good for learning.' },
    { force: 3,  name: 'Gentle Breeze',    knotsMin: 7,  knotsMax: 10,  waveHeight: 3,  color: '#3b82f6', seaState: 'Large wavelets, scattered whitecaps', waveHeightFt: '2-3.5 ft', waveHeightM: '0.6-1 m', sailPlan: 'Full main, working jib', advice: 'Ideal sailing conditions. Flags extend. Leaves move constantly.' },
    { force: 4,  name: 'Moderate Breeze',  knotsMin: 11, knotsMax: 16,  waveHeight: 5,  color: '#22d3ee', seaState: 'Small waves, frequent whitecaps', waveHeightFt: '3.5-6 ft', waveHeightM: '1-2 m', sailPlan: 'Full main, working jib (or reef in gusts)', advice: 'Good sailing breeze. Raises dust and loose paper ashore. Small branches move.' },
    { force: 5,  name: 'Fresh Breeze',     knotsMin: 17, knotsMax: 21,  waveHeight: 7,  color: '#0ea5e9', seaState: 'Moderate waves, many whitecaps, some spray', waveHeightFt: '6-10 ft', waveHeightM: '2-3 m', sailPlan: 'First reef main, small jib', advice: 'Experienced sailors thrive. Small trees sway. Whitecaps everywhere.' },
    { force: 6,  name: 'Strong Breeze',    knotsMin: 22, knotsMax: 27,  waveHeight: 9,  color: '#eab308', seaState: 'Large waves, extensive whitecaps, spray', waveHeightFt: '10-13 ft', waveHeightM: '3-4 m', sailPlan: 'Deep reef main, small jib', advice: 'Hard work. Umbrellas difficult ashore. Consider shortening sail early.' },
    { force: 7,  name: 'Near Gale',        knotsMin: 28, knotsMax: 33,  waveHeight: 11, color: '#f59e0b', seaState: 'Sea heaps up, foam blows in streaks', waveHeightFt: '13-20 ft', waveHeightM: '4-5.5 m', sailPlan: 'Triple reef or storm trysail, storm jib', advice: 'Only experienced crews. Whole trees in motion. Difficult to walk against wind.' },
    { force: 8,  name: 'Gale',             knotsMin: 34, knotsMax: 40,  waveHeight: 13, color: '#f97316', seaState: 'Moderately high waves, crests break into spindrift', waveHeightFt: '18-25 ft', waveHeightM: '5.5-7.5 m', sailPlan: 'Storm trysail and storm jib, or bare poles', advice: 'Seek shelter. Twigs break from trees. Very difficult to make progress.' },
    { force: 9,  name: 'Strong Gale',      knotsMin: 41, knotsMax: 47,  waveHeight: 15, color: '#fb923c', seaState: 'High waves, dense foam, wave crests topple', waveHeightFt: '23-32 ft', waveHeightM: '7-10 m', sailPlan: 'Bare poles, lie a-hull or heave-to', advice: 'Survival conditions. Structural damage possible ashore. Prepare sea anchor.' },
    { force: 10, name: 'Storm',            knotsMin: 48, knotsMax: 55,  waveHeight: 17, color: '#ef4444', seaState: 'Very high waves with overhanging crests, visibility reduced', waveHeightFt: '29-41 ft', waveHeightM: '9-12.5 m', sailPlan: 'Bare poles, run or heave-to with drogue', advice: 'Extreme danger. Trees uprooted ashore. Deploy drogue or sea anchor.' },
    { force: 11, name: 'Violent Storm',    knotsMin: 56, knotsMax: 63,  waveHeight: 19, color: '#dc2626', seaState: 'Exceptionally high waves, sea covered in foam', waveHeightFt: '37-52 ft', waveHeightM: '11.5-16 m', sailPlan: 'Survival tactics only', advice: 'Catastrophic conditions. Widespread damage ashore. All hands on deck.' },
    { force: 12, name: 'Hurricane',        knotsMin: 64, knotsMax: 999, waveHeight: 22, color: '#991b1b', seaState: 'Air filled with foam and spray, sea completely white', waveHeightFt: '46+ ft', waveHeightM: '14+ m', sailPlan: 'Survival — pray and bail', advice: 'Unsurvivable at sea for most vessels. Devastating damage ashore.' },
  ];

  const ROW_H = 32;
  const HEADER_H = 28;
  const DETAIL_H = 100;
  const W = 520;
  const WAVE_DISPLAY_H = 80;

  let selectedForce = $state(5);
  let hoveredForce = $state<number | null>(null);

  const activeForce = $derived(hoveredForce !== null ? hoveredForce : selectedForce);
  const activeEntry = $derived(BEAUFORT[activeForce]);

  // Compute total height: rows above selected + detail panel + rows below selected + wave display
  const TOTAL_H = $derived(HEADER_H + BEAUFORT.length * ROW_H + 8 + DETAIL_H + WAVE_DISPLAY_H);

  // Column positions
  const COL_FORCE = 32;
  const COL_NAME = 75;
  const COL_KNOTS = 260;
  const COL_WAVE = 380;

  function wavePath(amplitude: number, yCenter: number): string {
    if (amplitude === 0) {
      return `M ${COL_WAVE - 45} ${yCenter} L ${COL_WAVE + 45} ${yCenter}`;
    }
    const a = Math.min(amplitude, 12);
    const x0 = COL_WAVE - 45;
    const x1 = COL_WAVE - 22;
    const x2 = COL_WAVE;
    const x3 = COL_WAVE + 22;
    const x4 = COL_WAVE + 45;
    return `M ${x0} ${yCenter} Q ${x1 - 5} ${yCenter - a} ${x1} ${yCenter} Q ${x1 + 5} ${yCenter + a * 0.6} ${x2} ${yCenter} Q ${x3 - 5} ${yCenter - a} ${x3} ${yCenter} Q ${x3 + 5} ${yCenter + a * 0.6} ${x4} ${yCenter}`;
  }

  // Animated wave path for the detail view
  function animatedWavePath(amplitude: number, frequency: number, phase: number, yCenter: number, width: number, xStart: number): string {
    if (amplitude === 0) {
      return `M ${xStart} ${yCenter} L ${xStart + width} ${yCenter}`;
    }
    const steps = 60;
    const dx = width / steps;
    let d = `M ${xStart} ${yCenter}`;
    for (let i = 1; i <= steps; i++) {
      const x = xStart + i * dx;
      const y = yCenter - amplitude * Math.sin((i / steps) * frequency * Math.PI * 2 + phase);
      d += ` L ${x.toFixed(1)} ${y.toFixed(1)}`;
    }
    return d;
  }

  let wavePhase = $state(0);
  let animFrame: number;

  onMount(() => {
    let lastTime = 0;
    function tick(time: number) {
      const dt = time - lastTime;
      lastTime = time;
      const speed = 0.5 + activeForce * 0.15;
      wavePhase += (dt / 1000) * speed;
      animFrame = requestAnimationFrame(tick);
    }
    animFrame = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(animFrame);
  });

  const waveAmplitude = $derived(activeEntry.waveHeight * 1.5);
  const waveFrequency = $derived(1 + activeForce * 0.3);

  // Row y position: rows before selected are normal height, after detail panel offset
  function rowY(index: number): number {
    return HEADER_H + index * ROW_H;
  }

  const detailY = $derived(HEADER_H + BEAUFORT.length * ROW_H + 8);
  const waveDisplayY = $derived(detailY + DETAIL_H);
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — use the slider to select a Beaufort force and see detailed sea conditions
  </div>

  <svg viewBox="0 0 {W} {TOTAL_H}" class="w-full max-w-[580px] mx-auto" role="img" aria-label="Beaufort wind scale from Force 0 (Calm) to Force 12 (Hurricane) with interactive detail">
    <!-- Background -->
    <rect x="0" y="0" width={W} height={TOTAL_H} rx="12" fill="#0f172a" />

    <!-- Header row -->
    <text x={COL_FORCE} y={HEADER_H - 8} text-anchor="middle" fill="#94a3b8" font-size="9" font-weight="700">FORCE</text>
    <text x={COL_NAME} y={HEADER_H - 8} text-anchor="start" fill="#94a3b8" font-size="9" font-weight="700">NAME</text>
    <text x={COL_KNOTS} y={HEADER_H - 8} text-anchor="start" fill="#94a3b8" font-size="9" font-weight="700">WIND (kt)</text>
    <text x={COL_WAVE} y={HEADER_H - 8} text-anchor="middle" fill="#94a3b8" font-size="9" font-weight="700">SEA STATE</text>
    <line x1="8" y1={HEADER_H} x2={W - 8} y2={HEADER_H} stroke="#1e3a5f" stroke-width="1" />

    {#each BEAUFORT as entry, i}
      {@const y = rowY(i)}
      {@const yMid = y + ROW_H / 2 + 2}
      {@const isActive = activeForce === i}

      <g
        class="cursor-pointer"
        role="button"
        tabindex="0"
        onclick={() => (selectedForce = i)}
        onkeydown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault();
            selectedForce = i;
          }
        }}
        onmouseenter={() => (hoveredForce = i)}
        onmouseleave={() => (hoveredForce = null)}
      >
        <!-- Row background -->
        {#if isActive}
          <rect x="4" y={y + 1} width={W - 8} height={ROW_H - 1} rx="4" fill={entry.color} fill-opacity="0.15" stroke={entry.color} stroke-width="0.8" stroke-opacity="0.4" />
        {:else if i % 2 === 0}
          <rect x="4" y={y + 1} width={W - 8} height={ROW_H - 1} rx="4" fill="#0f172a" />
        {:else}
          <rect x="4" y={y + 1} width={W - 8} height={ROW_H - 1} rx="4" fill="#111827" />
        {/if}

        <!-- Color accent bar (left edge) -->
        <rect x="4" y={y + 1} width={isActive ? 6 : 4} height={ROW_H - 1} rx="2" fill={entry.color} opacity={isActive ? 1 : 0.7} />

        <!-- Force number -->
        <text x={COL_FORCE} y={yMid} text-anchor="middle" dominant-baseline="central" fill={entry.color} font-size={isActive ? '15' : '13'} font-weight="800">
          {entry.force}
        </text>

        <!-- Name -->
        <text x={COL_NAME} y={yMid} text-anchor="start" dominant-baseline="central" fill={isActive ? '#f8fafc' : '#e2e8f0'} font-size="11" font-weight={isActive ? '700' : '500'}>
          {entry.name}
        </text>

        <!-- Wind speed range -->
        <text x={COL_KNOTS} y={yMid} text-anchor="start" dominant-baseline="central" fill="#94a3b8" font-size="10">
          {entry.force === 0 ? '<1' : entry.knotsMax >= 999 ? `${entry.knotsMin}+` : `${entry.knotsMin}\u2013${entry.knotsMax}`} kt
        </text>

        <!-- Wave illustration -->
        <path
          d={wavePath(entry.waveHeight, yMid)}
          fill="none"
          stroke={entry.color}
          stroke-width={isActive ? 3 : 2}
          stroke-linecap="round"
          opacity={isActive ? 1 : 0.8}
        />
      </g>
    {/each}

    <!-- Detail Panel -->
    <rect x="8" y={detailY} width={W - 16} height={DETAIL_H - 4} rx="8" fill="#111827" stroke={activeEntry.color} stroke-width="1" stroke-opacity="0.3" />

    <!-- Detail title -->
    <text x="20" y={detailY + 18} fill={activeEntry.color} font-size="11" font-weight="800">
      Force {activeEntry.force} — {activeEntry.name}
    </text>

    <!-- Sea state description -->
    <text x="20" y={detailY + 34} fill="#cbd5e1" font-size="8" font-weight="500">
      {activeEntry.seaState}
    </text>

    <!-- Wave heights -->
    <text x="20" y={detailY + 50} fill="#94a3b8" font-size="8">
      Wave height: {activeEntry.waveHeightFt} ({activeEntry.waveHeightM})
    </text>

    <!-- Sail plan -->
    <rect x="20" y={detailY + 58} width={W - 56} height="16" rx="3" fill={activeEntry.color} fill-opacity="0.1" />
    <text x="28" y={detailY + 70} fill={activeEntry.color} font-size="8" font-weight="700">
      Sail plan: {activeEntry.sailPlan}
    </text>

    <!-- Advice -->
    <text x="20" y={detailY + 88} fill="#94a3b8" font-size="7.5">
      {activeEntry.advice}
    </text>

    <!-- Animated Wave Display -->
    <rect x="8" y={waveDisplayY} width={W - 16} height={WAVE_DISPLAY_H - 4} rx="8" fill="#0c1222" stroke="#1e3a5f" stroke-width="0.5" />
    <text x="20" y={waveDisplayY + 14} fill="#64748b" font-size="7" font-weight="600">ANIMATED SEA STATE</text>

    <!-- Animated wave -->
    <path
      d={animatedWavePath(waveAmplitude, waveFrequency, wavePhase, waveDisplayY + WAVE_DISPLAY_H / 2 + 6, W - 40, 20)}
      fill="none"
      stroke={activeEntry.color}
      stroke-width="2.5"
      stroke-linecap="round"
      opacity="0.85"
    />
    <!-- Second wave layer (offset) -->
    <path
      d={animatedWavePath(waveAmplitude * 0.6, waveFrequency * 1.2, wavePhase + 1.5, waveDisplayY + WAVE_DISPLAY_H / 2 + 12, W - 40, 20)}
      fill="none"
      stroke={activeEntry.color}
      stroke-width="1.5"
      stroke-linecap="round"
      opacity="0.4"
    />
    <!-- Spray dots for high wind forces -->
    {#if activeForce >= 7}
      {#each Array(Math.min(activeForce - 5, 8)) as _, si}
        {@const sx = 40 + (si * 60) % (W - 80)}
        {@const sy = waveDisplayY + 25 + Math.sin(wavePhase * 2 + si * 1.3) * 8}
        <circle cx={sx} cy={sy} r="1.5" fill={activeEntry.color} opacity={0.3 + Math.sin(wavePhase + si) * 0.2} />
      {/each}
    {/if}
  </svg>

  <!-- Force slider -->
  <div class="max-w-[580px] mx-auto px-4">
    <label class="block text-xs text-neutral-500 dark:text-neutral-400 mb-1 text-center">
      <span>Select Beaufort Force: <strong class="text-neutral-900 dark:text-neutral-100">Force {selectedForce} — {BEAUFORT[selectedForce].name}</strong></span>
      <input
        type="range"
        min="0"
        max="12"
        bind:value={selectedForce}
        class="w-full h-2 rounded-lg appearance-none cursor-pointer bg-neutral-200 dark:bg-neutral-800 accent-ocean-500"
      />
    </label>
    <div class="flex justify-between text-[10px] text-neutral-500 dark:text-neutral-500 mt-1">
      <span>0 (Calm)</span>
      <span>6 (Strong)</span>
      <span>12 (Hurricane)</span>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic mt-3">
    The Beaufort Scale — 13 levels of wind force used by mariners worldwide since 1805. Click a row or use the slider to explore each force level.
  </figcaption>
</figure>
