<script lang="ts">
  /**
   * Sail Trim Lab
   *
   * A side-view sailing boat where the user adjusts sheet tension for
   * different wind angles. Telltales on the luff provide real-time
   * visual feedback on whether trim is correct, over-trimmed (stalled),
   * or under-trimmed (luffing). The user must achieve optimal trim on
   * all six points of sail to complete the lab.
   *
   * Pure SVG with GSAP animations for telltale ribbons, heel, and
   * speed effects. Physics model follows real sailing trim principles.
   */
  import { onMount, onDestroy } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    Wind,
    CheckCircle2,
    RotateCcw,
    Sparkles,
    Info,
    Anchor
  } from '@lucide/svelte';
  import SailTrimGauges from './sail-trim/SailTrimGauges.svelte';
  import SailTrimGuide from './sail-trim/SailTrimGuide.svelte';
  import SailTrimChecklist from './sail-trim/SailTrimChecklist.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  // Types

  interface PointOfSail {
    name: string;
    label: string;
    windAngle: number;
    optimalSheetMin: number;
    optimalSheetMax: number;
    maxSpeed: number;
    baseHeel: number;
    color: string;
  }

  type TrimState = 'optimal' | 'under-trimmed' | 'over-trimmed' | 'stalled';

  // Points of sail with optimal trim ranges

  const POINTS: PointOfSail[] = [
    { name: 'close-hauled',  label: 'Close-Hauled',  windAngle: 45,  optimalSheetMin: 5,  optimalSheetMax: 15, maxSpeed: 5.8, baseHeel: 22, color: '#f59e0b' },
    { name: 'close-reach',   label: 'Close Reach',   windAngle: 60,  optimalSheetMin: 15, optimalSheetMax: 25, maxSpeed: 6.5, baseHeel: 18, color: '#22d3ee' },
    { name: 'beam-reach',    label: 'Beam Reach',     windAngle: 90,  optimalSheetMin: 30, optimalSheetMax: 45, maxSpeed: 7.2, baseHeel: 14, color: '#06b6d4' },
    { name: 'broad-reach',   label: 'Broad Reach',    windAngle: 120, optimalSheetMin: 50, optimalSheetMax: 65, maxSpeed: 6.0, baseHeel: 8,  color: '#8b5cf6' },
    { name: 'run',           label: 'Run (Downwind)', windAngle: 170, optimalSheetMin: 75, optimalSheetMax: 85, maxSpeed: 4.5, baseHeel: 3,  color: '#a855f7' },
    { name: 'no-go',         label: 'No-Go Zone',     windAngle: 20,  optimalSheetMin: 0,  optimalSheetMax: 0,  maxSpeed: 0,   baseHeel: 0,  color: '#ef4444' },
  ];

  const COMPLETABLE_POINTS = POINTS.filter(p => p.name !== 'no-go');
  const TOTAL_POINTS = POINTS.length;
  const GREEN_TOLERANCE = 5;

  // State

  let activePointIndex = $state(0);
  let sheetAngle = $state(10);
  let completedPoints = $state<Set<string>>(new Set());
  let complete = $state(false);
  let optimalTimer = $state<ReturnType<typeof setTimeout> | null>(null);
  let inOptimalZone = $state(false);
  let optimalHoldProgress = $state(0);
  let optimalHoldInterval = $state<ReturnType<typeof setInterval> | null>(null);

  let svgEl: SVGSVGElement | undefined = $state();
  let animFrame = $state(0);
  let justCompleted = $state<string | null>(null);
  let completionTimeout: ReturnType<typeof setTimeout> | null = null;

  const activePoint = $derived(POINTS[activePointIndex]);
  const isNoGo = $derived(activePoint.name === 'no-go');

  // Trim state calculation

  const trimState = $derived.by((): TrimState => {
    if (isNoGo) return 'stalled';
    const optMid = (activePoint.optimalSheetMin + activePoint.optimalSheetMax) / 2;
    const diff = sheetAngle - optMid;
    const halfRange = (activePoint.optimalSheetMax - activePoint.optimalSheetMin) / 2;

    if (Math.abs(diff) <= halfRange + GREEN_TOLERANCE) return 'optimal';
    if (diff > 0) return 'under-trimmed';
    if (diff < -(halfRange + GREEN_TOLERANCE + 15)) return 'stalled';
    return 'over-trimmed';
  });

  const trimLabel = $derived.by(() => {
    switch (trimState) {
      case 'optimal': return 'OPTIMAL';
      case 'under-trimmed': return 'UNDER-TRIMMED';
      case 'over-trimmed': return 'OVER-TRIMMED';
      case 'stalled': return 'STALLED';
    }
  });

  const trimColor = $derived.by(() => {
    switch (trimState) {
      case 'optimal': return '#22c55e';
      case 'under-trimmed': return '#eab308';
      case 'over-trimmed': return '#eab308';
      case 'stalled': return '#ef4444';
    }
  });

  const trimAdvice = $derived.by(() => {
    if (isNoGo) return 'Cannot sail into the wind. Fall off to at least 45 degrees.';
    switch (trimState) {
      case 'optimal': return 'Both telltales streaming. Hold this trim!';
      case 'under-trimmed': return 'Windward telltale lifting - sheet in (pull tighter).';
      case 'over-trimmed': return 'Leeward telltale stalling - ease out (let it out).';
      case 'stalled': return 'Both telltales stalled. Ease the sheet significantly.';
    }
  });

  // Speed & heel derived from trim

  const speedFraction = $derived.by(() => {
    if (isNoGo) return 0;
    const optMid = (activePoint.optimalSheetMin + activePoint.optimalSheetMax) / 2;
    const halfRange = (activePoint.optimalSheetMax - activePoint.optimalSheetMin) / 2;
    const diff = Math.abs(sheetAngle - optMid);
    const normalizedError = diff / (halfRange + GREEN_TOLERANCE);
    return Math.max(0, 1 - normalizedError * 0.7);
  });

  const currentSpeed = $derived(Math.round(activePoint.maxSpeed * speedFraction * 10) / 10);

  const heelDegrees = $derived.by(() => {
    if (isNoGo) return 0;
    const optMid = (activePoint.optimalSheetMin + activePoint.optimalSheetMax) / 2;
    const tooTight = optMid - sheetAngle;
    const extraHeel = Math.max(0, tooTight) * 0.4;
    return Math.round(activePoint.baseHeel + extraHeel);
  });

  // Optimal zone tracking

  $effect(() => {
    const isOpt = trimState === 'optimal' && !isNoGo;

    if (isOpt && !inOptimalZone) {
      inOptimalZone = true;
      optimalHoldProgress = 0;
      optimalHoldInterval = setInterval(() => {
        optimalHoldProgress += 5;
        if (optimalHoldProgress >= 100) {
          markCompleted();
        }
      }, 100);
    } else if (!isOpt && inOptimalZone) {
      inOptimalZone = false;
      optimalHoldProgress = 0;
      if (optimalHoldInterval) {
        clearInterval(optimalHoldInterval);
        optimalHoldInterval = null;
      }
    }
  });

  function markCompleted() {
    if (optimalHoldInterval) {
      clearInterval(optimalHoldInterval);
      optimalHoldInterval = null;
    }
    const name = activePoint.name;
    if (!completedPoints.has(name)) {
      completedPoints = new Set([...completedPoints, name]);

      // Flash a brief congratulatory notification
      justCompleted = activePoint.label;
      if (completionTimeout) clearTimeout(completionTimeout);
      completionTimeout = setTimeout(() => { justCompleted = null; }, 2000);

      if (COMPLETABLE_POINTS.every(p => completedPoints.has(p.name))) {
        // Also mark no-go as visited since user explored it
        completedPoints = new Set([...completedPoints, 'no-go']);
        complete = true;
        onComplete?.(100);
      } else {
        // Auto-advance to the next uncompleted point after a brief pause
        const nextUncompleted = POINTS.findIndex((p, i) => i > activePointIndex && p.name !== 'no-go' && !completedPoints.has(p.name));
        const target = nextUncompleted >= 0
          ? nextUncompleted
          : POINTS.findIndex(p => p.name !== 'no-go' && !completedPoints.has(p.name));
        if (target >= 0) {
          setTimeout(() => selectPoint(target), 1200);
        }
      }
    }
  }

  // Select point of sail

  function selectPoint(index: number) {
    activePointIndex = index;
    const point = POINTS[index];
    if (point.name === 'no-go') {
      sheetAngle = 45;
      // Auto-mark no-go as "understood" when visited
      if (!completedPoints.has('no-go')) {
        completedPoints = new Set([...completedPoints, 'no-go']);
      }
    } else {
      sheetAngle = Math.round((point.optimalSheetMin + point.optimalSheetMax) / 2 + 20);
    }
    optimalHoldProgress = 0;
    inOptimalZone = false;
    if (optimalHoldInterval) {
      clearInterval(optimalHoldInterval);
      optimalHoldInterval = null;
    }
  }

  function reset() {
    completedPoints = new Set();
    complete = false;
    activePointIndex = 0;
    sheetAngle = 10;
    optimalHoldProgress = 0;
    inOptimalZone = false;
    if (optimalHoldInterval) {
      clearInterval(optimalHoldInterval);
      optimalHoldInterval = null;
    }
  }

  // Animation loop for telltales

  let animationId: number;
  let time = $state(0);

  onMount(() => {
    function tick() {
      time = performance.now() / 1000;
      animationId = requestAnimationFrame(tick);
    }
    animationId = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(animationId);
  });

  // SVG constants

  const SVG_W = 600;
  const SVG_H = 400;
  const BOAT_CX = 260;
  const BOAT_CY = 220;
  const WATER_Y = 290;

  // Sail geometry

  const sailTopX = $derived(BOAT_CX);
  const sailTopY = $derived(BOAT_CY - 140);
  const sailBottomX = $derived(BOAT_CX);
  const sailBottomY = $derived(BOAT_CY - 10);

  // Boom geometry

  const boomAngle = $derived(isNoGo ? 45 + Math.sin(time * 3) * 15 : sheetAngle);
  const boomLen = 55;
  const boomEndX = $derived(BOAT_CX + Math.sin(boomAngle * Math.PI / 180) * boomLen);
  const boomEndY = $derived(BOAT_CY - 10 + Math.cos(boomAngle * Math.PI / 180) * 5);

  const sailCurve = $derived.by(() => {
    const angle = isNoGo ? 45 + Math.sin(time * 3) * 15 : sheetAngle;
    const bulge = Math.sin(angle * Math.PI / 180) * 60;
    const midY = (sailTopY + sailBottomY) / 2;
    return `M ${sailTopX} ${sailTopY} Q ${sailTopX + bulge} ${midY} ${sailBottomX} ${sailBottomY}`;
  });

  const sailFill = $derived.by(() => {
    const angle = isNoGo ? 45 : sheetAngle;
    const bulge = Math.sin(angle * Math.PI / 180) * 60;
    const midY = (sailTopY + sailBottomY) / 2;
    return `M ${sailTopX} ${sailTopY} Q ${sailTopX + bulge} ${midY} ${sailBottomX} ${sailBottomY} L ${sailTopX} ${sailBottomY} Z`;
  });

  // Telltale paths (animated SVG ribbons)

  function telltaleWindward(yOffset: number): string {
    const attachX = sailTopX;
    const attachY = sailTopY + yOffset;
    const len = 22;

    if (isNoGo) {
      // Flapping wildly
      const a1 = Math.sin(time * 8 + yOffset) * 12;
      const a2 = Math.cos(time * 6 + yOffset * 0.5) * 10;
      return `M ${attachX} ${attachY} q ${8} ${a1} ${len * 0.5} ${a1 * 0.8} q ${6} ${a2} ${len * 0.5} ${a2 * 0.5}`;
    }

    switch (trimState) {
      case 'optimal': {
        // Streaming aft smoothly - gentle wave
        const wave = Math.sin(time * 3 + yOffset * 0.1) * 2;
        return `M ${attachX} ${attachY} q ${10} ${wave} ${len * 0.6} ${wave * 0.5} q ${8} ${-wave * 0.3} ${len * 0.4} ${0}`;
      }
      case 'under-trimmed': {
        // Windward telltale LIFTS UP and flutters
        const lift = -8 - Math.sin(time * 7 + yOffset) * 6;
        const flutter = Math.cos(time * 9 + yOffset * 0.3) * 4;
        return `M ${attachX} ${attachY} q ${6} ${lift} ${len * 0.5} ${lift + flutter} q ${5} ${flutter * 0.5} ${len * 0.5} ${flutter}`;
      }
      case 'over-trimmed': {
        // Windward streams normally (leeward is the problem)
        const wave = Math.sin(time * 3 + yOffset * 0.1) * 2;
        return `M ${attachX} ${attachY} q ${10} ${wave} ${len * 0.6} ${wave * 0.5} q ${8} ${-wave * 0.3} ${len * 0.4} ${0}`;
      }
      case 'stalled': {
        // Both stalled - windward droops and flaps erratically
        const droop = 6 + Math.sin(time * 5 + yOffset) * 5;
        const jitter = Math.cos(time * 11 + yOffset) * 3;
        return `M ${attachX} ${attachY} q ${4} ${droop} ${len * 0.4} ${droop + jitter} q ${3} ${jitter} ${len * 0.6} ${droop * 0.5}`;
      }
    }
  }

  function telltaleLeeward(yOffset: number): string {
    const bulge = Math.sin((isNoGo ? 45 : sheetAngle) * Math.PI / 180) * 60;
    const frac = yOffset / (sailBottomY - sailTopY);
    const attachX = sailTopX + bulge * frac * 0.7;
    const attachY = sailTopY + yOffset;
    const len = 22;

    if (isNoGo) {
      const a1 = Math.cos(time * 7 + yOffset * 1.3) * 11;
      const a2 = Math.sin(time * 9 + yOffset) * 8;
      return `M ${attachX} ${attachY} q ${8} ${a1} ${len * 0.5} ${a1 * 0.6} q ${5} ${a2} ${len * 0.5} ${a2 * 0.4}`;
    }

    switch (trimState) {
      case 'optimal': {
        const wave = Math.sin(time * 3.2 + yOffset * 0.15) * 2;
        return `M ${attachX} ${attachY} q ${10} ${wave} ${len * 0.6} ${wave * 0.5} q ${8} ${-wave * 0.3} ${len * 0.4} ${0}`;
      }
      case 'under-trimmed': {
        // Leeward streams normally (windward is the problem)
        const wave = Math.sin(time * 3 + yOffset * 0.12) * 2.5;
        return `M ${attachX} ${attachY} q ${10} ${wave} ${len * 0.6} ${wave * 0.5} q ${8} ${-wave * 0.3} ${len * 0.4} ${0}`;
      }
      case 'over-trimmed': {
        // Leeward STALLS - droops downward with sluggish motion
        const droop = 8 + Math.sin(time * 2 + yOffset * 0.2) * 3;
        const sag = Math.cos(time * 1.5 + yOffset * 0.1) * 2;
        return `M ${attachX} ${attachY} q ${5} ${droop} ${len * 0.5} ${droop + sag} q ${4} ${sag * 0.5} ${len * 0.5} ${droop * 0.6}`;
      }
      case 'stalled': {
        // Both stalled - leeward also droops and stalls
        const droop = 10 + Math.sin(time * 4 + yOffset * 0.5) * 4;
        const jitter = Math.cos(time * 8 + yOffset * 0.7) * 3;
        return `M ${attachX} ${attachY} q ${3} ${droop} ${len * 0.4} ${droop + jitter} q ${4} ${jitter * 0.5} ${len * 0.6} ${droop * 0.4}`;
      }
    }
  }

  // Derived telltale paths (recomputed each frame via time dependency)
  const windwardTelltale1 = $derived(telltaleWindward(30));
  const windwardTelltale2 = $derived(telltaleWindward(60));
  const leewardTelltale1 = $derived(telltaleLeeward(30));
  const leewardTelltale2 = $derived(telltaleLeeward(60));

  // Wind arrows

  const windArrows = $derived.by(() => {
    const angle = activePoint.windAngle;
    const rad = (angle - 90) * Math.PI / 180;
    const arrows: Array<{ x1: number; y1: number; x2: number; y2: number }> = [];
    for (let i = 0; i < 4; i++) {
      const baseX = 80 + i * 40;
      const baseY = 60 + i * 15;
      const dx = Math.cos(rad) * 35;
      const dy = Math.sin(rad) * 35;
      arrows.push({ x1: baseX, y1: baseY, x2: baseX + dx, y2: baseY + dy });
    }
    return arrows;
  });

  // Hull heel transform

  const hullTransform = $derived(`rotate(${isNoGo ? 0 : -heelDegrees * 0.3}, ${BOAT_CX}, ${WATER_Y - 20})`);

  // Wave pattern

  const wavePath = $derived.by(() => {
    const speed = speedFraction;
    const amp = 3 + speed * 4;
    const freq = 0.02;
    let d = `M 0 ${WATER_Y}`;
    for (let x = 0; x <= SVG_W; x += 5) {
      const y = WATER_Y + Math.sin(x * freq + time * (1 + speed * 2)) * amp
                + Math.sin(x * freq * 2.3 + time * 1.5) * amp * 0.4;
      d += ` L ${x} ${y}`;
    }
    d += ` L ${SVG_W} ${SVG_H} L 0 ${SVG_H} Z`;
    return d;
  });

  // Wake pattern

  const wakePath = $derived.by(() => {
    if (speedFraction < 0.1) return '';
    const intensity = speedFraction;
    const wakeStartX = BOAT_CX - 20;
    const wakeY = WATER_Y - 5;
    let d = `M ${wakeStartX} ${wakeY}`;
    for (let i = 1; i <= 8; i++) {
      const x = wakeStartX - i * 15;
      const spread = i * 3 * intensity;
      const wave = Math.sin(time * 4 + i * 1.2) * 2 * intensity;
      d += ` Q ${x + 8} ${wakeY - spread + wave} ${x} ${wakeY + wave}`;
    }
    return d;
  });

  // Cleanup

  onDestroy(() => {
    if (optimalHoldInterval) clearInterval(optimalHoldInterval);
  });
</script>

<div class="space-y-5">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Anchor class="w-6 h-6 text-ocean-500" />
        Sail Trim Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Adjust the sheet tension to find optimal trim for each point of sail. Hold for 2 seconds to lock it in.
      </p>
    </div>
    <div class="flex items-center gap-2">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {completedPoints.size} / {TOTAL_POINTS} points
      </span>
      <button
        type="button"
        onclick={reset}
        class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
      >
        <RotateCcw class="w-3 h-3" />
        Reset
      </button>
    </div>
  </div>

  <!-- Point of Sail Selector -->
  <div class="flex flex-wrap gap-2">
    {#each POINTS as point, i}
      {@const done = completedPoints.has(point.name)}
      <button
        type="button"
        onclick={() => selectPoint(i)}
        class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs font-medium rounded-lg border transition-all
          {activePointIndex === i
            ? 'ring-2 ring-offset-1 dark:ring-offset-neutral-950'
            : 'opacity-70 hover:opacity-100'}"
        style="border-color: {point.color}; color: {point.color};
               {activePointIndex === i ? `background: ${point.color}18; ring-color: ${point.color}` : ''}"
      >
        {#if done}
          <CheckCircle2 class="w-3 h-3" />
        {/if}
        {point.label}
      </button>
    {/each}
  </div>

  <!-- Main SVG Scene -->
  <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 overflow-hidden bg-[#0a1628]">
    <svg
      bind:this={svgEl}
      viewBox="0 0 {SVG_W} {SVG_H}"
      class="w-full max-w-[600px] mx-auto block"
      role="img"
      aria-label="Side view of a sailing boat with adjustable sail trim and telltales"
    >
      <defs>
        <linearGradient id="skyGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#0c1a33" />
          <stop offset="100%" stop-color="#132744" />
        </linearGradient>
        <linearGradient id="waterGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#0e3460" />
          <stop offset="100%" stop-color="#071a30" />
        </linearGradient>
        <linearGradient id="hullGrad" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#e2e8f0" />
          <stop offset="100%" stop-color="#94a3b8" />
        </linearGradient>
        <linearGradient id="sailGrad" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0%" stop-color="#f8fafc" stop-opacity="0.95" />
          <stop offset="100%" stop-color="#cbd5e1" stop-opacity="0.8" />
        </linearGradient>
      </defs>

      <!-- Sky -->
      <rect width={SVG_W} height={SVG_H} fill="url(#skyGrad)" />

      <!-- Wind direction arrows -->
      {#each windArrows as arrow, i}
        {@const angle = Math.atan2(arrow.y2 - arrow.y1, arrow.x2 - arrow.x1)}
        <g opacity={0.4 + Math.sin(time * 2 + i) * 0.15}>
          <line
            x1={arrow.x1} y1={arrow.y1}
            x2={arrow.x2} y2={arrow.y2}
            stroke="#f59e0b" stroke-width="2" stroke-linecap="round"
          />
          <!-- Arrowhead -->
          <polygon
            points="{arrow.x2},{arrow.y2} {arrow.x2 - 6 * Math.cos(angle - 0.4)},{arrow.y2 - 6 * Math.sin(angle - 0.4)} {arrow.x2 - 6 * Math.cos(angle + 0.4)},{arrow.y2 - 6 * Math.sin(angle + 0.4)}"
            fill="#f59e0b"
          />
        </g>
      {/each}

      <!-- Wind label -->
      <text x="100" y="30" text-anchor="middle" fill="#fbbf24" font-size="13" font-weight="700" opacity="0.8">
        WIND {activePoint.windAngle}°
      </text>

      <!-- Boat group with heel -->
      <g transform={hullTransform}>
        <!-- Mast -->
        <line
          x1={BOAT_CX} y1={BOAT_CY - 145}
          x2={BOAT_CX} y2={BOAT_CY - 5}
          stroke="#cbd5e1" stroke-width="3" stroke-linecap="round"
        />

        <!-- Sail (filled shape) -->
        <path d={sailFill} fill="url(#sailGrad)" opacity="0.7" />
        <path d={sailCurve} fill="none" stroke="#e2e8f0" stroke-width="2" />

        <!-- Telltales — windward (red yarn, on the mast-side of sail) -->
        <path d={windwardTelltale1} fill="none" stroke="#ef4444" stroke-width="2.5" stroke-linecap="round" opacity="0.9" />
        <path d={windwardTelltale2} fill="none" stroke="#ef4444" stroke-width="2.5" stroke-linecap="round" opacity="0.9" />

        <!-- Telltales — leeward (green yarn, on the curved-side of sail) -->
        <path d={leewardTelltale1} fill="none" stroke="#22c55e" stroke-width="2.5" stroke-linecap="round" opacity="0.9" />
        <path d={leewardTelltale2} fill="none" stroke="#22c55e" stroke-width="2.5" stroke-linecap="round" opacity="0.9" />

        <!-- Hull -->
        <path
          d="M {BOAT_CX - 60} {WATER_Y - 25}
             Q {BOAT_CX - 70} {WATER_Y - 15} {BOAT_CX - 55} {WATER_Y - 5}
             L {BOAT_CX + 65} {WATER_Y - 5}
             Q {BOAT_CX + 80} {WATER_Y - 15} {BOAT_CX + 70} {WATER_Y - 25}
             Z"
          fill="url(#hullGrad)" stroke="#64748b" stroke-width="1"
        />

        <!-- Deck line -->
        <line
          x1={BOAT_CX - 58} y1={WATER_Y - 25}
          x2={BOAT_CX + 68} y2={WATER_Y - 25}
          stroke="#94a3b8" stroke-width="1" opacity="0.5"
        />

        <!-- Keel -->
        <path
          d="M {BOAT_CX - 5} {WATER_Y - 5}
             L {BOAT_CX - 8} {WATER_Y + 30}
             L {BOAT_CX + 8} {WATER_Y + 30}
             L {BOAT_CX + 5} {WATER_Y - 5}"
          fill="#475569" stroke="#334155" stroke-width="1"
        />

        <!-- Rudder -->
        <path
          d="M {BOAT_CX - 52} {WATER_Y - 8}
             L {BOAT_CX - 55} {WATER_Y + 18}
             L {BOAT_CX - 48} {WATER_Y + 18}
             L {BOAT_CX - 47} {WATER_Y - 8}"
          fill="#475569" stroke="#334155" stroke-width="0.8"
        />

        <!-- Boom (connects to mast at sail foot) -->
        <line
          x1={BOAT_CX} y1={BOAT_CY - 10}
          x2={boomEndX} y2={boomEndY}
          stroke="#94a3b8" stroke-width="2.5" stroke-linecap="round"
        />
      </g>

      <!-- Water surface -->
      <path d={wavePath} fill="url(#waterGrad)" opacity="0.95" />

      <!-- Wake -->
      {#if wakePath}
        <path d={wakePath} fill="none" stroke="#38bdf8" stroke-width="1.5" opacity={speedFraction * 0.4} />
      {/if}

      <!-- Trim status indicator (top right) -->
      <g transform="translate({SVG_W - 130}, 20)">
        <rect x="0" y="0" width="120" height="30" rx="6" fill="#0f172a" opacity="0.8" stroke={trimColor} stroke-width="1.5" />
        <circle cx="14" cy="15" r="5" fill={trimColor} opacity="0.9" />
        <text x="26" y="20" fill={trimColor} font-size="11" font-weight="700">{trimLabel}</text>
      </g>

      <!-- Point completed flash -->
      {#if justCompleted}
        <g transition:fade={{ duration: 400 }}>
          <rect x={BOAT_CX - 70} y={BOAT_CY - 175} width="140" height="28" rx="14" fill="rgba(34,197,94,0.25)" stroke="rgba(34,197,94,0.6)" stroke-width="1" />
          <text x={BOAT_CX} y={BOAT_CY - 157} text-anchor="middle" fill="#22c55e" font-size="11" font-weight="700">
            {justCompleted} Trimmed!
          </text>
        </g>
      {/if}

      <!-- Optimal hold progress (if in optimal zone) -->
      {#if inOptimalZone && !completedPoints.has(activePoint.name) && !isNoGo}
        <g transform="translate({BOAT_CX - 40}, {BOAT_CY - 170})">
          <rect x="0" y="0" width="80" height="8" rx="4" fill="#1e293b" opacity="0.8" />
          <rect x="0" y="0" width={80 * optimalHoldProgress / 100} height="8" rx="4" fill="#22c55e" opacity="0.9" />
          <text x="40" y="22" text-anchor="middle" fill="#22c55e" font-size="9" font-weight="600" opacity="0.9">
            Hold steady...
          </text>
        </g>
      {/if}
    </svg>
  </div>

  <!-- Sheet Tension Slider -->
  <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
    <div class="flex items-center justify-between mb-2">
      <label for="sheet-slider" class="text-sm font-medium text-neutral-700 dark:text-neutral-300">
        Sheet Tension
      </label>
      <span class="text-sm font-mono text-neutral-500 dark:text-neutral-400">
        Sail angle: {Math.round(sheetAngle)}°
      </span>
    </div>
    <div class="flex items-center gap-3">
      <span class="text-xs text-neutral-500 dark:text-neutral-400 whitespace-nowrap">Sheeted in</span>
      <input
        id="sheet-slider"
        type="range"
        min="0"
        max="90"
        step="1"
        bind:value={sheetAngle}
        disabled={isNoGo}
        class="flex-1 h-2 rounded-lg appearance-none cursor-pointer
               bg-neutral-200 dark:bg-neutral-700
               accent-ocean-500
               disabled:opacity-40 disabled:cursor-not-allowed"
      />
      <span class="text-xs text-neutral-500 dark:text-neutral-400 whitespace-nowrap">Eased out</span>
    </div>
    {#if !isNoGo}
      <!-- Optimal range indicator -->
      <div class="relative mt-2 h-2 rounded-full bg-neutral-100 dark:bg-neutral-800 overflow-hidden">
        <!-- Red zone (too tight) -->
        <div
          class="absolute top-0 h-full bg-red-500/20"
          style="left: 0; width: {(activePoint.optimalSheetMin - GREEN_TOLERANCE) / 90 * 100}%"
        ></div>
        <!-- Green zone -->
        <div
          class="absolute top-0 h-full bg-green-500/40 border-x border-green-500/60"
          style="left: {Math.max(0, activePoint.optimalSheetMin - GREEN_TOLERANCE) / 90 * 100}%;
                 width: {(activePoint.optimalSheetMax - activePoint.optimalSheetMin + GREEN_TOLERANCE * 2) / 90 * 100}%"
        ></div>
        <!-- Yellow zone (too loose) -->
        <div
          class="absolute top-0 h-full bg-yellow-500/20"
          style="left: {(activePoint.optimalSheetMax + GREEN_TOLERANCE) / 90 * 100}%;
                 width: {Math.max(0, 100 - (activePoint.optimalSheetMax + GREEN_TOLERANCE) / 90 * 100)}%"
        ></div>
        <!-- Current position marker -->
        <div
          class="absolute top-[-2px] w-1.5 h-3 rounded-full bg-white border border-neutral-400"
          style="left: calc({sheetAngle / 90 * 100}% - 3px)"
        ></div>
      </div>
    {/if}
  </div>

  <SailTrimGauges {currentSpeed} {speedFraction} {heelDegrees} />

  <!-- Trim advice & current point info -->
  <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
    <!-- Current status -->
    <div
      class="rounded-xl border-2 p-4 transition-all duration-300"
      style="border-color: {activePoint.color}; background: {activePoint.color}10;"
    >
      <div class="flex items-center gap-2 mb-1">
        <Wind class="w-4 h-4" style="color: {activePoint.color}" />
        <span class="text-sm font-bold" style="color: {activePoint.color}">{activePoint.label}</span>
        {#if completedPoints.has(activePoint.name)}
          <CheckCircle2 class="w-4 h-4 text-green-500 ml-auto" />
        {/if}
      </div>
      <p class="text-xs text-neutral-600 dark:text-neutral-400">
        {isNoGo ? 'Sails luff - cannot generate forward drive.' : `Optimal sheet: ${activePoint.optimalSheetMin}°-${activePoint.optimalSheetMax}°`}
      </p>
    </div>

    <!-- Trim advice -->
    <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
      <div class="flex items-center gap-2 mb-1">
        <div class="w-2.5 h-2.5 rounded-full" style="background: {trimColor}"></div>
        <span class="text-xs uppercase tracking-wider font-medium" style="color: {trimColor}">
          {trimLabel}
        </span>
      </div>
      <p class="text-xs text-neutral-600 dark:text-neutral-400">
        {trimAdvice}
      </p>
    </div>
  </div>

  <SailTrimGuide />

  <SailTrimChecklist points={POINTS} {completedPoints} />

  <!-- Completion state -->
  {#if complete}
    <div
      class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
      in:fly={{ y: 8, duration: 400 }}
    >
      <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
        Lab Complete!
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        You've mastered sail trim across all points of sail. +100 XP
      </p>
    </div>
  {/if}

  <!-- Hint -->
  {#if !complete && completedPoints.size === 0}
    <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
      <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
      <span>
        Select a point of sail above, then use the sheet tension slider to find the green zone.
        Watch the telltales on the sail: red yarn is windward, green yarn is leeward -- just like real racing telltales.
        Hold optimal trim for 2 seconds to complete each point.
      </span>
    </div>
  {/if}
</div>
