<script lang="ts">
  /**
   * Cold Front Passage Diagram
   *
   * Interactive cross-section SVG showing a cold front approaching with
   * a time slider over ~12 hours. Shows evolving cloud types, wind shift
   * animation, temperature drop, precipitation changes, and phase labels.
   */
  import { onMount } from 'svelte';

  // Time slider: 0 = 12 hours before, 6 = frontal passage, 8 = 6 hours after
  let timeStep = $state(3); // default: 6 hours before

  const TIME_LABELS = [
    '12hr before', '10hr before', '8hr before', '6hr before',
    '4hr before', '2hr before', 'Frontal passage',
    '2hr after', '6hr after'
  ];

  // Front position: moves from right to left across diagram
  // At timeStep=0, front is far right. At timeStep=6, it's at center. At timeStep=8, it's left.
  const frontX = $derived(550 - timeStep * 50);

  // Phase determination
  const phase = $derived.by(() => {
    if (timeStep <= 2) return 'well-before';
    if (timeStep <= 4) return 'approaching';
    if (timeStep <= 5) return 'imminent';
    if (timeStep === 6) return 'passage';
    return 'after';
  });

  interface PhaseData {
    label: string;
    wind: string;
    windAngle: number; // degrees, 0=N, 90=E, 180=S, 270=W
    temp: number;
    pressure: number;
    pressureTrend: string;
    clouds: string;
    precip: string;
    conditions: string;
    color: string;
    visibility: string;
  }

  const phaseData = $derived.by((): PhaseData => {
    if (timeStep <= 1) return {
      label: '12-10 hours before',
      wind: 'S to SSW, 10-15 kt',
      windAngle: 200,
      temp: 22,
      pressure: 1015,
      pressureTrend: 'Steady, beginning to fall',
      clouds: 'Cirrus mares\' tails and hooks',
      precip: 'None',
      conditions: 'Warm, hazy, humid',
      color: '#f59e0b',
      visibility: 'Good, hazy'
    };
    if (timeStep <= 3) return {
      label: '8-6 hours before',
      wind: 'SSW to SW, 15-20 kt',
      windAngle: 215,
      temp: 21,
      pressure: 1012,
      pressureTrend: 'Falling steadily',
      clouds: 'Cirrostratus lowering to altostratus',
      precip: 'None yet, overcast thickening',
      conditions: 'Warm sector, humidity rising',
      color: '#f59e0b',
      visibility: 'Moderate, lowering'
    };
    if (timeStep <= 5) return {
      label: '4-2 hours before',
      wind: 'SW, 20-25 kt, gusty',
      windAngle: 230,
      temp: 20,
      pressure: 1008,
      pressureTrend: 'Falling rapidly',
      clouds: 'Cumulonimbus building, dark sky ahead',
      precip: 'Light rain beginning, heavier ahead',
      conditions: 'Deteriorating rapidly',
      color: '#ef4444',
      visibility: 'Poor in rain'
    };
    if (timeStep === 6) return {
      label: 'Frontal passage',
      wind: 'Gusty shift W to NW, 25-35 kt',
      windAngle: 290,
      temp: 14,
      pressure: 1006,
      pressureTrend: 'Bottoming then rapid rise',
      clouds: 'Cumulonimbus, heavy precip',
      precip: 'Heavy rain, possible hail, squally',
      conditions: 'Worst conditions. Squalls.',
      color: '#ef4444',
      visibility: 'Very poor'
    };
    return {
      label: '2-6 hours after',
      wind: 'NW, 15-20 kt, veering, steady',
      windAngle: 320,
      temp: 10,
      pressure: 1014,
      pressureTrend: 'Rising steadily',
      clouds: 'Clearing, scattered cumulus',
      precip: 'Showers ending, clearing',
      conditions: 'Cold, clear, excellent visibility',
      color: '#3b82f6',
      visibility: 'Excellent'
    };
  });

  // Cloud visibility based on timeStep
  const cirrusOpacity = $derived(timeStep <= 3 ? 0.6 : timeStep <= 5 ? 0.3 : 0);
  const cirrostratusOpacity = $derived(timeStep >= 1 && timeStep <= 4 ? 0.5 : 0);
  const altostratusOpacity = $derived(timeStep >= 2 && timeStep <= 5 ? 0.5 : 0);
  const cbOpacity = $derived(timeStep >= 4 && timeStep <= 7 ? 0.6 + (timeStep === 6 ? 0.2 : 0) : 0);
  const clearingOpacity = $derived(timeStep >= 7 ? 0.5 : 0);

  // Rain intensity
  const rainIntensity = $derived.by(() => {
    if (timeStep <= 3) return 0;
    if (timeStep <= 5) return (timeStep - 3) / 3;
    if (timeStep === 6) return 1;
    if (timeStep === 7) return 0.3;
    return 0;
  });

  // Temperature bar
  const tempColor = $derived(phaseData.temp > 18 ? '#f97316' : phaseData.temp > 14 ? '#eab308' : '#3b82f6');

  // Wind arrow animation
  let windPulse = $state(0);
  let animFrame: number;

  onMount(() => {
    let lastTime = 0;
    function tick(time: number) {
      const dt = time - lastTime;
      lastTime = time;
      windPulse += (dt / 1000) * 2;
      animFrame = requestAnimationFrame(tick);
    }
    animFrame = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(animFrame);
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — drag the time slider to watch a cold front approach and pass over 12 hours
  </div>

  <svg viewBox="0 0 600 340" class="w-full max-w-[640px] mx-auto" role="img" aria-label="Cross-section of cold front passage at {TIME_LABELS[timeStep]}, showing cloud evolution and wind shifts">
    <defs>
      <linearGradient id="cf-cold" x1="0" y1="0" x2="1" y2="0">
        <stop offset="0%" stop-color="#1e3a8a" stop-opacity="0.8" />
        <stop offset="100%" stop-color="#3b82f6" stop-opacity="0.4" />
      </linearGradient>
      <linearGradient id="cf-warm" x1="0" y1="1" x2="0" y2="0">
        <stop offset="0%" stop-color="#f59e0b" stop-opacity="0.5" />
        <stop offset="100%" stop-color="#fbbf24" stop-opacity="0.15" />
      </linearGradient>
      <linearGradient id="cf-ground" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#334155" />
        <stop offset="100%" stop-color="#1e293b" />
      </linearGradient>
      <marker id="cf-arrow-warm" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#f59e0b" />
      </marker>
      <marker id="cf-arrow-cold" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#60a5fa" />
      </marker>
      <marker id="cf-arrow-wind" markerWidth="7" markerHeight="5" refX="6" refY="2.5" orient="auto">
        <polygon points="0 0, 7 2.5, 0 5" fill="#94a3b8" />
      </marker>
    </defs>

    <!-- Sky background -->
    <rect x="0" y="0" width="600" height="280" rx="8" fill="#0f172a" />

    <!-- Altitude scale on right -->
    <text x="588" y="40" fill="#475569" font-size="8" text-anchor="end">40,000 ft</text>
    <text x="588" y="100" fill="#475569" font-size="8" text-anchor="end">25,000 ft</text>
    <text x="588" y="160" fill="#475569" font-size="8" text-anchor="end">10,000 ft</text>
    <text x="588" y="230" fill="#475569" font-size="8" text-anchor="end">Surface</text>
    <line x1="570" y1="35" x2="570" y2="235" stroke="#1e293b" stroke-width="0.5" stroke-dasharray="3 3" />

    <!-- Ground -->
    <rect x="0" y="240" width="600" height="40" fill="url(#cf-ground)" />
    <line x1="0" y1="240" x2="600" y2="240" stroke="#475569" stroke-width="1.5" />

    <!-- Warm air mass (ahead of front) -->
    {#if frontX < 580}
      <path d="M{frontX},240 Q{frontX + 40},{200} {frontX + 80},{140} Q{frontX + 120},{80} {frontX + 180},{50} L600,50 L600,240 Z" fill="url(#cf-warm)" />
      <text x={Math.min(frontX + 120, 540)} y="150" fill="#fbbf24" font-size="12" font-weight="700" text-anchor="middle" opacity={timeStep <= 6 ? 0.8 : 0.3}>WARM AIR</text>
      {#if timeStep <= 6}
        <text x={Math.min(frontX + 120, 540)} y="164" fill="#fbbf24" font-size="9" text-anchor="middle" opacity="0.5">rising, unstable</text>
      {/if}
    {/if}

    <!-- Cold air mass (behind front, wedge) -->
    {#if frontX > 20}
      <path d="M0,{Math.max(170, 240 - (frontX * 0.25))} L{frontX},240 L0,240 Z" fill="url(#cf-cold)" />
      <text x={Math.max(70, frontX / 2 - 20)} y="225" fill="#93c5fd" font-size="12" font-weight="700" text-anchor="middle" opacity={timeStep >= 3 ? 0.8 : 0.5}>COLD AIR</text>
      {#if timeStep >= 4}
        <text x={Math.max(70, frontX / 2 - 20)} y="237" fill="#93c5fd" font-size="9" text-anchor="middle" opacity="0.5">dense, advancing</text>
      {/if}
    {/if}

    <!-- Frontal boundary -->
    {#if frontX > 0 && frontX < 600}
      <path d="M{frontX},240 Q{frontX + 40},{200} {frontX + 80},{140} Q{frontX + 120},{80} {frontX + 180},{50}" fill="none" stroke="#3b82f6" stroke-width="3" />
      {#each [0, 1, 2, 3, 4, 5] as i}
        {@const frac = i / 5}
        {@const fx = frontX + frac * 180}
        {@const fy = 240 - frac * 190}
        <polygon
          points="{fx},{fy} {fx + 6},{fy - 10} {fx + 12},{fy}"
          fill="#3b82f6"
          transform="rotate({-50 + i * 2}, {fx + 6}, {fy - 5})"
        />
      {/each}
    {/if}

    <!-- Cirrus clouds (well ahead of front) -->
    {#if cirrusOpacity > 0}
      <g transform="translate({Math.min(frontX + 140, 520)}, 35)" opacity={cirrusOpacity}>
        <path d="M0,10 Q8,2 18,8 Q26,0 38,6 Q46,2 52,10" fill="none" stroke="#e2e8f0" stroke-width="1.5" />
        <path d="M10,14 Q18,6 28,12 Q36,4 46,10" fill="none" stroke="#e2e8f0" stroke-width="1" opacity="0.6" />
        <text x="26" y="28" fill="#94a3b8" font-size="7" text-anchor="middle">Cirrus</text>
      </g>
    {/if}

    <!-- Cirrostratus (ahead of front) -->
    {#if cirrostratusOpacity > 0}
      <g transform="translate({Math.min(frontX + 100, 460)}, 55)" opacity={cirrostratusOpacity}>
        <path d="M0,8 Q10,0 22,6 Q32,-2 44,4 Q52,0 58,8" fill="#cbd5e1" fill-opacity="0.15" stroke="#cbd5e1" stroke-width="1" />
        <text x="29" y="22" fill="#94a3b8" font-size="7" text-anchor="middle">Cirrostratus</text>
      </g>
    {/if}

    <!-- Altostratus (closer to front) -->
    {#if altostratusOpacity > 0}
      <g transform="translate({Math.min(frontX + 60, 400)}, 90)" opacity={altostratusOpacity}>
        <ellipse cx="25" cy="8" rx="28" ry="10" fill="#94a3b8" fill-opacity="0.25" stroke="#94a3b8" stroke-width="0.8" />
        <text x="25" y="28" fill="#94a3b8" font-size="7" text-anchor="middle">Altostratus</text>
      </g>
    {/if}

    <!-- Cumulonimbus (at frontal boundary) -->
    {#if cbOpacity > 0}
      <g transform="translate({Math.max(frontX - 20, 20)}, 40)" opacity={cbOpacity}>
        <path d="M0,180 L0,80 Q5,30 15,20 Q25,5 35,8 Q50,0 55,15 Q65,5 70,18 Q80,10 80,30 L80,180" fill="#64748b" fill-opacity="0.5" stroke="#94a3b8" stroke-width="1.2" />
        <path d="M55,15 Q70,8 90,18 Q95,22 90,28" fill="#64748b" fill-opacity="0.3" stroke="#94a3b8" stroke-width="0.8" />
        <text x="40" y="110" fill="#e2e8f0" font-size="8" font-weight="700" text-anchor="middle">Cb</text>

        <!-- Rain lines (intensity varies) -->
        {#if rainIntensity > 0}
          {#each [20, 35, 50, 65] as rx}
            <line x1={rx} y1="160" x2={rx - 5} y2="180" stroke="#60a5fa" stroke-width={0.5 + rainIntensity} opacity={0.3 + rainIntensity * 0.3} />
            <line x1={rx - 2} y1="150" x2={rx - 7} y2="170" stroke="#60a5fa" stroke-width={0.4 + rainIntensity * 0.5} opacity={0.2 + rainIntensity * 0.2} />
          {/each}
          <!-- Extra heavy rain at passage -->
          {#if rainIntensity > 0.7}
            {#each [28, 42, 58] as rx}
              <line x1={rx} y1="155" x2={rx - 6} y2="180" stroke="#60a5fa" stroke-width="1.2" opacity="0.5" />
            {/each}
          {/if}
        {/if}

        <text x="40" y="198" fill="#94a3b8" font-size="7" text-anchor="middle">Cumulonimbus</text>
      </g>
    {/if}

    <!-- Clearing cumulus (after passage) -->
    {#if clearingOpacity > 0}
      {#each [[80, 180], [180, 175], [280, 185]] as [cx, cy], i}
        <g opacity={clearingOpacity * (1 - i * 0.2)}>
          <path d="M{cx - 12},{cy + 8} Q{cx - 14},{cy - 2} {cx - 4},{cy - 6} Q{cx},{cy - 12} {cx + 6},{cy - 4} Q{cx + 14},{cy - 2} {cx + 12},{cy + 8} Z" fill="#94a3b8" fill-opacity="0.12" stroke="#94a3b8" stroke-width="0.8" />
        </g>
      {/each}
      <text x="180" y="205" fill="#94a3b8" font-size="7" text-anchor="middle" opacity={clearingOpacity}>Clearing cumulus</text>
    {/if}

    <!-- Wind arrows showing direction shift -->
    {#if true}
    {@const windRad = (phaseData.windAngle - 90) * (Math.PI / 180)}
    {@const pulse = Math.sin(windPulse) * 3}
    <!-- Surface wind arrows -->
    {#each [
      { x: frontX + 80, y: 218 },
      { x: frontX + 140, y: 210 },
      { x: frontX - 60, y: 218 },
    ] as arrow}
      {#if arrow.x > 20 && arrow.x < 580}
        {@const isAhead = arrow.x > frontX}
        {@const aAngle = isAhead ? phaseData.windAngle : (timeStep >= 6 ? 320 : phaseData.windAngle)}
        {@const aRad = (aAngle - 90) * (Math.PI / 180)}
        <g transform="translate({arrow.x + pulse * Math.cos(aRad)}, {arrow.y})" opacity="0.8">
          <line
            x1={-Math.cos(aRad) * 15}
            y1={-Math.sin(aRad) * 15}
            x2={Math.cos(aRad) * 15}
            y2={Math.sin(aRad) * 15}
            stroke={isAhead ? '#94a3b8' : '#60a5fa'}
            stroke-width="1.8"
            marker-end={isAhead ? 'url(#cf-arrow-wind)' : 'url(#cf-arrow-cold)'}
          />
          <text
            x={Math.cos(aRad) * 20}
            y={Math.sin(aRad) * 20 + 4}
            fill={isAhead ? '#64748b' : '#60a5fa'}
            font-size="7"
            text-anchor="middle"
          >
            {isAhead ? (timeStep <= 3 ? 'SSW' : 'SW') : 'NW'}
          </text>
        </g>
      {/if}
    {/each}

    <!-- Cold air advance arrow -->
    {#if frontX > 50}
      <line x1={Math.max(30, frontX - 200)} y1="232" x2={frontX - 30} y2="232" stroke="#3b82f6" stroke-width="2.5" marker-end="url(#cf-arrow-cold)" />
      <text x={(Math.max(30, frontX - 200) + frontX - 30) / 2} y="255" fill="#60a5fa" font-size="8" font-weight="600" text-anchor="middle">Direction of movement</text>
    {/if}

    <!-- Temperature annotations -->
    <g>
      <!-- Cold side temp -->
      {#if frontX > 80}
        <rect x={Math.max(40, frontX / 2 - 30)} y="258" width="45" height="16" rx="3" fill="#1e3a8a" fill-opacity="0.3" stroke="#60a5fa" stroke-width="0.5" />
        <text x={Math.max(62, frontX / 2 - 8)} y="270" fill="#60a5fa" font-size="9" font-weight="600" text-anchor="middle">{Math.round(phaseData.temp - 8)}\u00b0C</text>
      {/if}
      <!-- Warm side temp -->
      {#if frontX < 520}
        <rect x={Math.min(460, frontX + 100)} y="258" width="45" height="16" rx="3" fill="#422006" fill-opacity="0.3" stroke="#fbbf24" stroke-width="0.5" />
        <text x={Math.min(482, frontX + 122)} y="270" fill="#fbbf24" font-size="9" font-weight="600" text-anchor="middle">{phaseData.temp}\u00b0C</text>
      {/if}
    </g>

    <!-- Phase label badge -->
    <rect x="4" y="4" width="120" height="20" rx="4" fill="#0f172a" stroke={phaseData.color} stroke-width="0.8" />
    <text x="64" y="17" fill={phaseData.color} font-size="8" font-weight="700" text-anchor="middle">{TIME_LABELS[timeStep]}</text>

    <!-- Front label -->
    <text x="300" y="16" fill="#3b82f6" font-size="10" font-weight="700" text-anchor="middle">COLD FRONT</text>
    {/if}
  </svg>

  <!-- Time slider -->
  <div class="max-w-[640px] mx-auto space-y-3">
    <div class="px-4">
      <label class="block text-xs text-neutral-500 dark:text-neutral-400 mb-1 text-center">
        <span>Timeline: <strong class="text-neutral-900 dark:text-neutral-100">{TIME_LABELS[timeStep]}</strong></span>
        <input
          type="range"
          min="0"
          max="8"
          bind:value={timeStep}
          aria-label="Cold front timeline"
          class="w-full h-2 rounded-lg appearance-none cursor-pointer bg-neutral-200 dark:bg-neutral-800 accent-ocean-500"
        />
      </label>
      <div class="flex justify-between text-[10px] text-neutral-500 mt-1">
        <span>12hr before</span>
        <span class="text-red-400 font-bold">Passage</span>
        <span>6hr after</span>
      </div>
    </div>

    <!-- Phase details -->
    <div class="grid grid-cols-2 sm:grid-cols-3 gap-3 text-sm">
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
        <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Wind</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium">{phaseData.wind}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
        <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Temperature</div>
        <div class="font-medium" style="color: {tempColor}">{phaseData.temp}\u00b0C — {phaseData.temp > 18 ? 'Warm' : phaseData.temp > 14 ? 'Cooling' : 'Cold'}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
        <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Pressure</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium">{phaseData.pressure} hPa — {phaseData.pressureTrend}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
        <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Clouds</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium">{phaseData.clouds}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
        <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Precipitation</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium">{phaseData.precip}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
        <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Visibility</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium">{phaseData.visibility}</div>
      </div>
    </div>

    <!-- Conditions summary -->
    <div class="rounded-lg p-3 border" style="background-color: {phaseData.color}08; border-color: {phaseData.color}30">
      <div class="text-sm text-neutral-900 dark:text-neutral-100 font-medium">{phaseData.conditions}</div>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Cross-section of an advancing cold front. Drag the slider to watch the cloud sequence evolve, wind veer from SW to NW, and temperature drop as the front passes.
  </figcaption>
</figure>
