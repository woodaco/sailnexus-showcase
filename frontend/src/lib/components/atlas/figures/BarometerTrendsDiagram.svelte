<script lang="ts">
  /**
   * Barometer Trends Diagram
   *
   * Interactive SVG showing an analog barometer dial with draggable needle,
   * a trend selector, forecast panel based on pressure + trend combination,
   * a 24-hour pressure trace with annotated patterns, and GSAP-animated
   * needle movement.
   */
  import gsap from 'gsap';
  import { onMount } from 'svelte';

  let pressure = $state(1013);
  let rateIndex = $state(0);

  const MIN_P = 960;
  const MAX_P = 1050;

  interface RateInfo {
    label: string;
    range: string;
    color: string;
    description: string;
    key: string;
  }

  const RATES: RateInfo[] = [
    { label: 'Rising Rapidly',  range: '> 5 hPa/3hr',   color: '#22c55e', description: 'High pressure building quickly. Strong clearing likely. Winds may gust with pressure changes.', key: 'rising_rapidly' },
    { label: 'Rising',          range: '2\u20135 hPa/3hr',  color: '#86efac', description: 'Gradual improvement. Weather clearing within 6\u201312 hours. Winds easing.', key: 'rising' },
    { label: 'Steady',          range: '< 2 hPa/3hr',   color: '#94a3b8', description: 'Normal fluctuation. No significant weather change expected.', key: 'steady' },
    { label: 'Falling',         range: '2\u20135 hPa/3hr',  color: '#f59e0b', description: 'Front approaching. Weather change in 12\u201324 hours. Prepare.', key: 'falling' },
    { label: 'Falling Rapidly', range: '> 5 hPa/3hr',   color: '#ef4444', description: 'Storm approaching. Prepare for deteriorating conditions within 6\u201312 hours. Take immediate precautions.', key: 'falling_rapidly' },
  ];

  const activeRate = $derived(RATES[rateIndex]);

  // Forecast based on pressure + trend combination
  const forecast = $derived.by(() => {
    const p = pressure;
    const trend = activeRate.key;

    // Rising trends
    if (trend === 'rising_rapidly') {
      if (p > 1020) return { text: 'Strong high building. Fair weather, possibly windy as pressure gradient steepens.', severity: 'good', icon: '\u2600' };
      if (p > 1005) return { text: 'Rapid clearing after frontal passage. Expect improving conditions and backing winds.', severity: 'good', icon: '\u26c5' };
      return { text: 'Storm passing. Conditions improving rapidly. Remain cautious until winds settle.', severity: 'caution', icon: '\u26a0' };
    }
    if (trend === 'rising') {
      if (p > 1020) return { text: 'Fair weather, continue sailing. Stable conditions ahead.', severity: 'good', icon: '\u2600' };
      if (p > 1005) return { text: 'Gradual improvement. Clouds thinning, winds easing over 12\u201324 hours.', severity: 'good', icon: '\u26c5' };
      return { text: 'Low passing. Improving but slowly. Keep monitoring for secondary systems.', severity: 'caution', icon: '\u26a0' };
    }
    if (trend === 'steady') {
      if (p > 1025) return { text: 'Settled fair weather. Light winds. Consider motoring or seeking breeze offshore.', severity: 'good', icon: '\u2600' };
      if (p > 1010) return { text: 'Stable conditions. No significant change expected. Good sailing weather.', severity: 'good', icon: '\u2600' };
      if (p > 1000) return { text: 'Overcast or unsettled but stable. Watch for gradual deterioration signs.', severity: 'caution', icon: '\u26c5' };
      if (p > 990) return { text: 'In a low-pressure system. Steady means the center is not approaching. Stay alert.', severity: 'caution', icon: '\u26a0' };
      return { text: 'Deep low, steady. Eye of storm or stalled system. Extremely dangerous.', severity: 'danger', icon: '\u26d4' };
    }
    if (trend === 'falling') {
      if (p > 1020) return { text: 'Weather change coming. Front likely in 12\u201324 hours. Begin preparations.', severity: 'caution', icon: '\u26c5' };
      if (p > 1005) return { text: 'Frontal system approaching. Expect wind shift and rain within 12 hours.', severity: 'caution', icon: '\u26a0' };
      if (p > 990) return { text: 'Low deepening nearby. Strong winds developing. Reduce sail and secure.', severity: 'danger', icon: '\u26a0' };
      return { text: 'Severe storm intensifying. Seek shelter immediately if possible.', severity: 'danger', icon: '\u26d4' };
    }
    // falling_rapidly
    if (p > 1020) return { text: 'Dramatic pressure drop from high. Intense front approaching. Prepare for severe squalls.', severity: 'danger', icon: '\u26a0' };
    if (p > 1005) return { text: 'Rapidly deepening low. Gale imminent. Reef heavily or heave-to.', severity: 'danger', icon: '\u26d4' };
    if (p > 990) return { text: 'Storm approaching. Seek shelter. Barometric bomb in progress.', severity: 'danger', icon: '\u26d4' };
    return { text: 'Catastrophic storm. Life-threatening conditions. Activate EPIRB if at sea.', severity: 'danger', icon: '\u26d4' };
  });

  const forecastColor = $derived.by(() => {
    switch (forecast.severity) {
      case 'good': return '#22c55e';
      case 'caution': return '#f59e0b';
      case 'danger': return '#ef4444';
      default: return '#94a3b8';
    }
  });

  // Barometer dial calculations
  const DIAL_CX = 160;
  const DIAL_CY = 160;
  const DIAL_R = 120;
  const ARC_START = 225;
  const ARC_END = -45;
  const ARC_RANGE = ARC_START - ARC_END;

  function pressureToAngle(p: number): number {
    const frac = (p - MIN_P) / (MAX_P - MIN_P);
    return ARC_START - frac * ARC_RANGE;
  }

  function degToRad(deg: number): number {
    return (deg * Math.PI) / 180;
  }

  function polarToXY(cx: number, cy: number, r: number, angleDeg: number): { x: number; y: number } {
    const rad = degToRad(angleDeg);
    return { x: cx + r * Math.cos(rad), y: cy - r * Math.sin(rad) };
  }

  const needleAngle = $derived(pressureToAngle(pressure));
  const needleTip = $derived(polarToXY(DIAL_CX, DIAL_CY, DIAL_R - 15, needleAngle));

  const refAngle = pressureToAngle(1013);
  const refPoint = polarToXY(DIAL_CX, DIAL_CY, DIAL_R + 5, refAngle);

  const STD_PRESSURE_Y = 30 + ((1040 - 1013) / 80) * 120;

  const DIAL_TICKS = $derived.by(() => {
    const ticks: { p: number; angle: number; major: boolean; x1: number; y1: number; x2: number; y2: number; lx: number; ly: number }[] = [];
    for (let p = MIN_P; p <= MAX_P; p += 5) {
      const angle = pressureToAngle(p);
      const major = p % 20 === 0;
      const outerR = DIAL_R - 4;
      const innerR = major ? DIAL_R - 18 : DIAL_R - 10;
      const labelR = DIAL_R - 28;
      const outer = polarToXY(DIAL_CX, DIAL_CY, outerR, angle);
      const inner = polarToXY(DIAL_CX, DIAL_CY, innerR, angle);
      const lbl = polarToXY(DIAL_CX, DIAL_CY, labelR, angle);
      ticks.push({ p, angle, major, x1: outer.x, y1: outer.y, x2: inner.x, y2: inner.y, lx: lbl.x, ly: lbl.y });
    }
    return ticks;
  });

  // 24-hour pressure trace data points
  const TRACE_PATTERNS = [
    { label: 'Steady high',     points: [1024, 1024, 1023, 1024, 1024, 1023, 1024, 1025, 1024, 1024, 1023, 1024], color: '#22c55e', annotation: 'Fair weather, settled conditions \u2014 barometer holding steady above 1020 hPa' },
    { label: 'Slow fall',       points: [1020, 1019, 1018, 1016, 1015, 1013, 1012, 1010, 1009, 1008, 1007, 1006], color: '#eab308', annotation: 'Front approaching \u2014 steady decline warns of weather change within 12\u201324 hours' },
    { label: 'Rapid fall',      points: [1015, 1013, 1010, 1006, 1002, 998, 995, 993, 991, 990, 991, 993],        color: '#f97316', annotation: 'Storm passage \u2014 low center passing nearby. Note the recovery beginning after hour 20' },
    { label: 'Fall then rise',  points: [1018, 1016, 1012, 1008, 1004, 1000, 998, 1000, 1004, 1008, 1012, 1015], color: '#ef4444', annotation: '"V-shape" \u2014 intense low passed directly overhead. The symmetry indicates a compact, fast-moving system' },
  ];

  let traceIndex = $state(0);
  const activeTrace = $derived(TRACE_PATTERNS[traceIndex]);

  function tracePath(points: number[]): string {
    const xStep = 440 / (points.length - 1);
    const yMin = 960;
    const yMax = 1040;
    const yRange = 120;
    return points
      .map((p, i) => {
        const x = 50 + i * xStep;
        const y = 30 + ((yMax - p) / (yMax - yMin)) * yRange;
        return `${i === 0 ? 'M' : 'L'}${x.toFixed(1)},${y.toFixed(1)}`;
      })
      .join(' ');
  }

  const pressureDesc = $derived.by(() => {
    if (pressure < 970)  return 'Extremely low \u2014 major hurricane or bomb cyclone';
    if (pressure < 990)  return 'Very low \u2014 deep cyclone or tropical system';
    if (pressure < 1000) return 'Low \u2014 active weather, frontal systems';
    if (pressure < 1010) return 'Below normal \u2014 unsettled conditions likely';
    if (pressure < 1018) return 'Normal range \u2014 near standard atmosphere';
    if (pressure < 1025) return 'Above normal \u2014 fair weather, stable';
    if (pressure < 1040) return 'High pressure \u2014 clear skies, light winds';
    return 'Extremely high \u2014 strong high pressure system';
  });

  // Draggable needle logic
  let isDragging = $state(false);
  let dialSvg: SVGSVGElement | null = $state(null);

  function handleDialPointer(e: PointerEvent) {
    if (!dialSvg) return;
    const rect = dialSvg.getBoundingClientRect();
    const svgX = ((e.clientX - rect.left) / rect.width) * 320;
    const svgY = ((e.clientY - rect.top) / rect.height) * 280;

    const dx = svgX - DIAL_CX;
    const dy = DIAL_CY - svgY;
    let angle = Math.atan2(dy, dx) * (180 / Math.PI);

    // Clamp angle to dial range
    if (angle < ARC_END) angle = ARC_END;
    if (angle > ARC_START) angle = ARC_START;

    const frac = (ARC_START - angle) / ARC_RANGE;
    const newPressure = Math.round(MIN_P + frac * (MAX_P - MIN_P));
    pressure = Math.max(MIN_P, Math.min(MAX_P, newPressure));
  }

  // GSAP needle animation
  let needleEl: SVGLineElement | null = $state(null);
  let prevAngle = $state(pressureToAngle(1013));

  $effect(() => {
    if (needleEl) {
      const targetAngle = needleAngle;
      const currentRotation = prevAngle;
      gsap.to(needleEl, {
        duration: 0.4,
        ease: 'power2.out',
        attr: {
          x2: polarToXY(DIAL_CX, DIAL_CY, DIAL_R - 15, targetAngle).x,
          y2: polarToXY(DIAL_CX, DIAL_CY, DIAL_R - 15, targetAngle).y,
        },
      });
      prevAngle = targetAngle;
    }
  });
</script>

<svelte:window
  onpointermove={(e) => isDragging && handleDialPointer(e)}
  onpointerup={() => (isDragging = false)}
/>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — drag the needle or slider, select a trend, and see the combined forecast
  </div>

  <div class="grid grid-cols-1 lg:grid-cols-2 gap-4 max-w-[820px] mx-auto">
    <!-- Left: Barometer dial -->
    <div class="space-y-3">
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <svg
        bind:this={dialSvg}
        viewBox="0 0 320 280"
        class="w-full max-w-[340px] mx-auto cursor-pointer select-none"
        role="img"
        aria-label="Analog barometer dial showing current pressure of {pressure} hPa"
        onpointerdown={(e) => { isDragging = true; handleDialPointer(e); }}
      >
        <defs>
          <linearGradient id="bt-dial-bg" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#0f172a" />
            <stop offset="100%" stop-color="#0c1222" />
          </linearGradient>
          <radialGradient id="bt-bezel" cx="50%" cy="50%" r="50%">
            <stop offset="85%" stop-color="#1e293b" />
            <stop offset="100%" stop-color="#334155" />
          </radialGradient>
        </defs>

        <rect x="0" y="0" width="320" height="280" rx="12" fill="url(#bt-dial-bg)" />

        <!-- Bezel ring -->
        <circle cx={DIAL_CX} cy={DIAL_CY} r={DIAL_R + 8} fill="none" stroke="#334155" stroke-width="3" />
        <circle cx={DIAL_CX} cy={DIAL_CY} r={DIAL_R + 2} fill="url(#bt-bezel)" />
        <circle cx={DIAL_CX} cy={DIAL_CY} r={DIAL_R - 2} fill="#0f172a" />

        <!-- Color arcs for pressure zones -->
        {#each [
          { startP: 960, endP: 985, color: '#ef4444', label: 'Storm' },
          { startP: 985, endP: 1000, color: '#f97316', label: 'Rain' },
          { startP: 1000, endP: 1015, color: '#eab308', label: 'Change' },
          { startP: 1015, endP: 1030, color: '#22c55e', label: 'Fair' },
          { startP: 1030, endP: 1050, color: '#3b82f6', label: 'Very Dry' },
        ] as zone}
          {@const a1 = pressureToAngle(zone.startP)}
          {@const a2 = pressureToAngle(zone.endP)}
          {@const p1 = polarToXY(DIAL_CX, DIAL_CY, DIAL_R - 4, a1)}
          {@const p2 = polarToXY(DIAL_CX, DIAL_CY, DIAL_R - 4, a2)}
          <path
            d="M{p1.x},{p1.y} A{DIAL_R - 4},{DIAL_R - 4} 0 0,1 {p2.x},{p2.y}"
            fill="none"
            stroke={zone.color}
            stroke-width="3"
            opacity="0.4"
          />
          <!-- Zone label on outer edge -->
          {@const midAngle = (a1 + a2) / 2}
          {@const labelPt = polarToXY(DIAL_CX, DIAL_CY, DIAL_R + 14, midAngle)}
          <text x={labelPt.x} y={labelPt.y + 3} fill={zone.color} font-size="5" font-weight="600" text-anchor="middle" opacity="0.6">{zone.label}</text>
        {/each}

        <!-- Tick marks -->
        {#each DIAL_TICKS as tick}
          <line x1={tick.x1} y1={tick.y1} x2={tick.x2} y2={tick.y2} stroke={tick.major ? '#94a3b8' : '#475569'} stroke-width={tick.major ? 1.5 : 0.8} />
          {#if tick.major}
            <text x={tick.lx} y={tick.ly + 3} fill="#94a3b8" font-size="8" font-weight="600" text-anchor="middle">{tick.p}</text>
          {/if}
        {/each}

        <!-- Needle (animated via GSAP) -->
        <line
          bind:this={needleEl}
          x1={DIAL_CX}
          y1={DIAL_CY}
          x2={needleTip.x}
          y2={needleTip.y}
          stroke="#ef4444"
          stroke-width="2.5"
          stroke-linecap="round"
        />
        <!-- Center pin -->
        <circle cx={DIAL_CX} cy={DIAL_CY} r="5" fill="#334155" stroke="#94a3b8" stroke-width="1" />

        <!-- Digital readout -->
        <rect x={DIAL_CX - 35} y={DIAL_CY + 30} width="70" height="28" rx="4" fill="#0f172a" stroke="#334155" stroke-width="1" />
        <text x={DIAL_CX} y={DIAL_CY + 48} fill="#e2e8f0" font-size="14" font-weight="800" text-anchor="middle" font-family="monospace">{pressure}</text>
        <text x={DIAL_CX} y={DIAL_CY + 58} fill="#64748b" font-size="6" text-anchor="middle">hPa</text>

        <!-- Label -->
        <text x={DIAL_CX} y={DIAL_CY - 45} fill="#64748b" font-size="8" text-anchor="middle" font-weight="600">BAROMETER</text>
        <text x={DIAL_CX} y={DIAL_CY - 35} fill="#475569" font-size="6" text-anchor="middle">drag needle to set pressure</text>

        <!-- 1013 reference marker -->
        <circle cx={refPoint.x} cy={refPoint.y} r="2" fill="#60a5fa" />
      </svg>

      <!-- Pressure slider -->
      <div class="px-4">
        <label class="block text-xs text-neutral-500 dark:text-neutral-400 mb-1 text-center">
          <span>Pressure: <strong class="text-neutral-900 dark:text-neutral-100">{pressure} hPa</strong></span>
          <input
            type="range"
            min={MIN_P}
            max={MAX_P}
            bind:value={pressure}
            class="w-full h-2 rounded-lg appearance-none cursor-pointer bg-neutral-200 dark:bg-neutral-800 accent-ocean-500"
          />
        </label>
        <div class="flex justify-between text-[10px] text-neutral-500 dark:text-neutral-500 mt-1">
          <span>{MIN_P}</span>
          <span class="text-ocean-500">1013 (std)</span>
          <span>{MAX_P}</span>
        </div>
        <div class="text-center text-xs text-neutral-600 dark:text-neutral-300 mt-2">{pressureDesc}</div>
      </div>

      <!-- Forecast panel -->
      <div class="rounded-lg p-3 border" style="background-color: {forecastColor}08; border-color: {forecastColor}30">
        <div class="flex items-start gap-2">
          <span class="text-lg">{forecast.icon}</span>
          <div>
            <div class="text-[10px] font-medium uppercase tracking-wider mb-0.5" style="color: {forecastColor}">
              Forecast: {pressure} hPa + {activeRate.label}
            </div>
            <div class="text-sm text-neutral-900 dark:text-neutral-100 font-medium">{forecast.text}</div>
          </div>
        </div>
      </div>
    </div>

    <!-- Right: Rate of change + timeline -->
    <div class="space-y-3">
      <!-- Trend selector -->
      <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Pressure Trend</div>
      <div class="flex flex-wrap gap-1.5">
        {#each RATES as rate, i}
          <button
            type="button"
            onclick={() => (rateIndex = i)}
            class="flex items-center gap-1.5 px-3 py-2 rounded-lg text-xs font-medium transition-all duration-150 border
              {rateIndex === i
                ? 'text-white shadow-sm'
                : 'text-neutral-600 dark:text-neutral-400 border-neutral-200 dark:border-neutral-800 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
            style={rateIndex === i ? `background-color: ${rate.color}; border-color: ${rate.color}` : ''}
          >
            <span class="w-2 h-2 rounded-full" style="background-color: {rate.color}"></span>
            {rate.label}
          </button>
        {/each}
      </div>

      <!-- Rate description -->
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
        <div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">{activeRate.range}</div>
        <div class="text-sm text-neutral-900 dark:text-neutral-100 font-medium">{activeRate.description}</div>
      </div>

      <!-- 24-hour trace -->
      <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">24-Hour Pressure Trace</div>
      <svg viewBox="0 0 500 170" class="w-full" role="img" aria-label="24-hour barometric pressure trace showing pattern: {activeTrace.label}">
        <rect x="0" y="0" width="500" height="170" rx="8" fill="#0f172a" />

        <!-- Grid -->
        {#each [30, 60, 90, 120, 150] as gy}
          <line x1="50" y1={gy} x2="490" y2={gy} stroke="#1e293b" stroke-width="0.5" />
        {/each}
        {#each [50, 94, 138, 182, 226, 270, 314, 358, 402, 446, 490] as gx}
          <line x1={gx} y1="25" x2={gx} y2="155" stroke="#1e293b" stroke-width="0.5" />
        {/each}

        <!-- Y-axis labels -->
        <text x="46" y="34" fill="#475569" font-size="7" text-anchor="end">1040</text>
        <text x="46" y="64" fill="#475569" font-size="7" text-anchor="end">1020</text>
        <text x="46" y="94" fill="#475569" font-size="7" text-anchor="end">1000</text>
        <text x="46" y="124" fill="#475569" font-size="7" text-anchor="end">980</text>
        <text x="46" y="154" fill="#475569" font-size="7" text-anchor="end">960</text>

        <!-- Standard pressure reference line -->
        <line x1="50" y1={STD_PRESSURE_Y} x2="490" y2={STD_PRESSURE_Y} stroke="#3b82f6" stroke-width="0.8" stroke-dasharray="3 3" opacity="0.4" />
        <text x="492" y={STD_PRESSURE_Y + 3} fill="#3b82f6" font-size="6" opacity="0.6">std</text>

        <!-- Current pressure reference line -->
        {#if true}
          {@const currentPY = 30 + ((1040 - pressure) / 80) * 120}
          <line x1="50" y1={currentPY} x2="490" y2={currentPY} stroke={forecastColor} stroke-width="0.5" stroke-dasharray="2 2" opacity="0.5" />
          <text x="492" y={currentPY + 3} fill={forecastColor} font-size="6" opacity="0.7">{pressure}</text>
        {/if}

        <!-- X-axis time labels -->
        {#each ['0h', '4h', '8h', '12h', '16h', '20h', '24h'] as t, i}
          {@const tx = 50 + i * (440 / 6)}
          <text x={tx} y="166" fill="#475569" font-size="7" text-anchor="middle">{t}</text>
        {/each}

        <!-- Pressure trace line -->
        <path d={tracePath(activeTrace.points)} fill="none" stroke={activeTrace.color} stroke-width="2" stroke-linecap="round" stroke-linejoin="round" />

        <!-- Dots at data points -->
        {#each activeTrace.points as p, i}
          {@const x = 50 + i * (440 / (activeTrace.points.length - 1))}
          {@const y = 30 + ((1040 - p) / 80) * 120}
          <circle cx={x} cy={y} r="2.5" fill={activeTrace.color} opacity="0.7" />
        {/each}
      </svg>

      <!-- Trace pattern selector -->
      <div class="flex flex-wrap gap-1.5">
        {#each TRACE_PATTERNS as pat, i}
          <button
            type="button"
            onclick={() => (traceIndex = i)}
            class="px-2.5 py-1 rounded-md text-xs font-medium transition-all duration-150 border
              {traceIndex === i
                ? 'text-white'
                : 'text-neutral-600 dark:text-neutral-400 border-neutral-200 dark:border-neutral-800 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
            style={traceIndex === i ? `background-color: ${pat.color}; border-color: ${pat.color}` : ''}
          >
            {pat.label}
          </button>
        {/each}
      </div>

      <!-- Trace annotation -->
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5 text-xs text-neutral-600 dark:text-neutral-300">
        {activeTrace.annotation}
      </div>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    A falling barometer warns of approaching weather. The rate of fall matters more than the absolute reading — combine both for the most accurate forecast.
  </figcaption>
</figure>
