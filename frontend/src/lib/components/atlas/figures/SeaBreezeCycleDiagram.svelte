<script lang="ts">
  /**
   * Sea Breeze Cycle Diagram
   *
   * Interactive SVG showing the land/sea breeze thermal circulation
   * with a time-of-day slider (6am to midnight), animated circulation
   * arrows that vary in strength, temperature indicators, and cloud
   * formation over land during peak heating.
   */
  import { onMount } from 'svelte';

  // Time slider: 0=6am, 1=7am, ..., 18=midnight. 18 positions.
  let timeIndex = $state(4); // default 10am (index 4)

  const TIME_LABELS = [
    '6 AM', '7 AM', '8 AM', '9 AM', '10 AM', '11 AM', '12 PM',
    '1 PM', '2 PM', '3 PM', '4 PM', '5 PM', '6 PM',
    '7 PM', '8 PM', '9 PM', '10 PM', '11 PM', '12 AM'
  ];

  const hour = $derived(6 + timeIndex); // 6..24

  // Derived conditions based on hour
  const isDay = $derived(hour >= 6 && hour < 19);
  const sunUp = $derived(hour >= 6 && hour < 20);

  // Land temperature: rises from dawn (~15C) to peak at 14-15 (~34C), cools to ~10C by midnight
  const landTemp = $derived.by(() => {
    if (hour <= 6) return 14;
    if (hour <= 15) return 14 + (hour - 6) * 2.2; // peak ~34C at 15
    if (hour <= 24) return 34 - (hour - 15) * 2.7; // cool to ~10C
    return 10;
  });

  // Sea temperature: nearly constant 17-19C
  const seaTemp = $derived.by(() => {
    if (hour <= 12) return 17;
    if (hour <= 18) return 18;
    return 17.5;
  });

  const tempDiff = $derived(landTemp - seaTemp);

  // Wind direction and strength
  const windDirection = $derived.by(() => {
    if (hour >= 10 && hour < 19) return 'onshore'; // sea breeze
    if (hour >= 21 || hour < 7) return 'offshore'; // land breeze
    return 'calm'; // transition periods
  });

  // Sea breeze strength peaks at 14-15, land breeze peaks pre-dawn
  const windStrength = $derived.by(() => {
    if (hour >= 10 && hour < 19) {
      // Sea breeze: builds from 10am, peaks 14-15, dies by 19
      if (hour <= 14) return (hour - 10) / 4; // 0 to 1
      return Math.max(0, 1 - (hour - 14) / 5); // 1 to 0
    }
    if (hour >= 21 || hour < 7) {
      // Land breeze: lighter, peaks pre-dawn ~3-5am
      if (hour >= 21) return (hour - 21) / 6 * 0.5;
      return Math.max(0, 0.5 - (hour - 3) / 4 * 0.5);
    }
    return 0;
  });

  // Cloud development: cumulus builds over land during peak heating
  const cloudSize = $derived.by(() => {
    if (hour >= 11 && hour < 18) {
      // Clouds form late morning, peak at 14-15, dissipate evening
      if (hour <= 14) return (hour - 11) / 3;
      return Math.max(0, 1 - (hour - 14) / 4);
    }
    return 0;
  });

  // Sky gradient interpolation
  const skyColor1 = $derived.by(() => {
    if (hour < 7) return '#020617';
    if (hour < 8) return '#0c1a3a';
    if (hour < 19) return '#0c4a6e';
    if (hour < 20) return '#1e1b4b';
    return '#020617';
  });

  const skyColor2 = $derived.by(() => {
    if (hour < 7) return '#0f172a';
    if (hour < 8) return '#4c1d95';
    if (hour < 19) return '#0ea5e9';
    if (hour < 20) return '#7c2d12';
    return '#0f172a';
  });

  // Sun/moon position
  const sunX = $derived.by(() => {
    // Sun arcs from east (left) at sunrise to west (right) at sunset
    if (hour < 6 || hour > 20) return -100; // offscreen
    const frac = (hour - 6) / 14; // 0 at 6am, 1 at 8pm
    return 80 + frac * 520;
  });

  const sunY = $derived.by(() => {
    if (hour < 6 || hour > 20) return -100;
    const frac = (hour - 6) / 14;
    return 160 - 130 * Math.sin(frac * Math.PI); // arc shape, highest at noon
  });

  // Detailed info per phase
  const phaseInfo = $derived.by(() => {
    if (hour < 7) return {
      title: 'Pre-Dawn',
      windDir: 'Land \u2192 Sea (offshore)',
      timing: 'Land breeze at peak strength',
      strength: '3\u20138 knots, steady laminar flow',
      sailorTip: 'Best time for dawn departure. Hug the coast. Watch for katabatic drainage from hills.'
    };
    if (hour < 10) return {
      title: 'Morning Transition',
      windDir: 'Variable / Calm',
      timing: 'Land breeze dying, sea breeze not yet formed',
      strength: '0\u20133 knots, variable',
      sailorTip: 'Glass-off period. Good for motoring or patience. Thermal buildup just beginning.'
    };
    if (hour < 14) return {
      title: 'Sea Breeze Building',
      windDir: 'Sea \u2192 Land (onshore)',
      timing: 'Breeze established, strengthening',
      strength: '8\u201312 knots, increasing',
      sailorTip: 'Sea breeze clocking rightward. Plan tacks accordingly. Clouds building over land.'
    };
    if (hour < 17) return {
      title: 'Peak Sea Breeze',
      windDir: 'Sea \u2192 Land (onshore)',
      timing: 'Maximum thermal contrast',
      strength: '12\u201318 knots, gusty near shore',
      sailorTip: 'Best afternoon sailing. Expect gusts near thermal fronts. Watch for thunderstorm buildup.'
    };
    if (hour < 19) return {
      title: 'Dying Sea Breeze',
      windDir: 'Sea \u2192 Land (weakening)',
      timing: 'Thermal gradient reducing with sunset',
      strength: '5\u201310 knots, easing',
      sailorTip: 'Head for harbor. Wind will die with sunset. Evening calm approaching.'
    };
    if (hour < 21) return {
      title: 'Evening Transition',
      windDir: 'Variable / Calm',
      timing: 'Sea breeze has died, land not yet cooled enough',
      strength: '0\u20133 knots, variable',
      sailorTip: 'Evening calm. Motor if needed. Land cooling will establish offshore flow later.'
    };
    return {
      title: 'Land Breeze (Night)',
      windDir: 'Land \u2192 Sea (offshore)',
      timing: 'Offshore flow established',
      strength: '3\u20138 knots, gentle and steady',
      sailorTip: 'Useful for night departures. Cooler air drains from land. Stronger in hilly coastal areas.'
    };
  });

  // Animation pulse for arrows
  let animPulse = $state(0);
  let animFrame: number;

  onMount(() => {
    let lastTime = 0;
    function tick(time: number) {
      const dt = time - lastTime;
      lastTime = time;
      animPulse += (dt / 1000) * 2;
      animFrame = requestAnimationFrame(tick);
    }
    animFrame = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(animFrame);
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — drag the time slider from 6 AM to midnight to watch the thermal circulation cycle
  </div>

  <svg viewBox="0 0 680 360" class="w-full max-w-[720px] mx-auto" role="img" aria-label="Sea breeze and land breeze thermal circulation at {TIME_LABELS[timeIndex]}">
    <defs>
      <linearGradient id="sb-sky-dyn" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color={skyColor1} />
        <stop offset="100%" stop-color={skyColor2} stop-opacity="0.3" />
      </linearGradient>
      <linearGradient id="sb-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0c4a6e" />
        <stop offset="100%" stop-color="#082f49" />
      </linearGradient>
      <linearGradient id="sb-land-dyn" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color={landTemp > 25 ? '#854d0e' : '#365314'} stop-opacity={landTemp > 25 ? 0.8 : 0.6} />
        <stop offset="100%" stop-color={landTemp > 25 ? '#422006' : '#1a2e05'} />
      </linearGradient>
      <marker id="sb-arrow-warm" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#f97316" />
      </marker>
      <marker id="sb-arrow-cool" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#38bdf8" />
      </marker>
      <marker id="sb-arrow-circ" markerWidth="7" markerHeight="5" refX="6" refY="2.5" orient="auto">
        <polygon points="0 0, 7 2.5, 0 5" fill="#94a3b8" />
      </marker>
    </defs>

    <!-- Sky -->
    <rect x="0" y="0" width="680" height="220" rx="8 8 0 0" fill="url(#sb-sky-dyn)" />

    <!-- Sun (visible during day) -->
    {#if sunUp && sunX > 0 && sunX < 680}
      <circle cx={sunX} cy={sunY} r="22" fill="#fbbf24" opacity="0.9" />
      <circle cx={sunX} cy={sunY} r="30" fill="#fbbf24" opacity="0.15" />
      {#each [0, 45, 90, 135, 180, 225, 270, 315] as angle}
        {@const rad = (angle * Math.PI) / 180}
        <line
          x1={sunX + Math.cos(rad) * 35}
          y1={sunY - Math.sin(rad) * 35}
          x2={sunX + Math.cos(rad) * 45}
          y2={sunY - Math.sin(rad) * 45}
          stroke="#fbbf24" stroke-width="2" opacity="0.5" stroke-linecap="round"
        />
      {/each}
    {/if}

    <!-- Moon (visible at night) -->
    {#if !sunUp}
      <circle cx="340" cy="38" r="18" fill="#e2e8f0" opacity="0.8" />
      <circle cx="350" cy="32" r="16" fill="#020617" />
      {#each [[100, 25], [200, 45], [500, 30], [580, 50], [150, 55], [450, 20], [620, 40]] as [sx, sy]}
        <circle cx={sx} cy={sy} r="1" fill="#e2e8f0" opacity="0.6" />
      {/each}
    {/if}

    <!-- Heat shimmer over land during hot hours -->
    {#if landTemp > 28}
      {@const shimmerOpacity = Math.min(0.4, (landTemp - 28) / 15)}
      <path d="M420,195 Q440,185 460,195 Q480,205 500,195" fill="none" stroke="#f97316" stroke-width="1" opacity={shimmerOpacity} />
      <path d="M450,185 Q470,175 490,185 Q510,195 530,185" fill="none" stroke="#f97316" stroke-width="1" opacity={shimmerOpacity * 0.7} />
      <path d="M430,180 Q450,170 470,180 Q490,190 510,180" fill="none" stroke="#f97316" stroke-width="0.8" opacity={shimmerOpacity * 0.5} />
    {/if}

    <!-- Cumulus clouds over land during peak heating -->
    {#if cloudSize > 0}
      {@const cs = cloudSize}
      <!-- Cloud 1 -->
      <g transform="translate(460, {175 - cs * 40})" opacity={cs * 0.7}>
        <path d="M0,{30 * cs} Q{-15 * cs},0 0,{-10 * cs} Q{10 * cs},{-25 * cs} {20 * cs},{-5 * cs} Q{30 * cs},{-15 * cs} {30 * cs},{10 * cs} Z" fill="#e2e8f0" fill-opacity="0.3" stroke="#e2e8f0" stroke-width="0.8" opacity="0.6" />
      </g>
      <!-- Cloud 2 (smaller, offset) -->
      {#if cs > 0.3}
        <g transform="translate(530, {180 - cs * 30})" opacity={cs * 0.5}>
          <path d="M0,{20 * cs} Q{-10 * cs},0 0,{-5 * cs} Q{8 * cs},{-15 * cs} {18 * cs},{-2 * cs} Q{22 * cs},{-8 * cs} {22 * cs},{8 * cs} Z" fill="#e2e8f0" fill-opacity="0.25" stroke="#e2e8f0" stroke-width="0.6" opacity="0.5" />
        </g>
      {/if}
      <!-- Cloud 3 (large Cb if peak) -->
      {#if cs > 0.7}
        <g transform="translate(490, {120 - cs * 30})" opacity={cs * 0.4}>
          <path d="M0,{40 * cs} Q{-20 * cs},-10 0,{-20 * cs} Q{15 * cs},{-35 * cs} {25 * cs},{-10 * cs} Q{35 * cs},{-20 * cs} {35 * cs},{15 * cs} Z" fill="#cbd5e1" fill-opacity="0.2" stroke="#cbd5e1" stroke-width="0.6" />
        </g>
      {/if}
    {/if}

    <!-- Water (left side) -->
    <rect x="0" y="220" width="340" height="140" fill="url(#sb-water)" />
    {#each [230, 248, 266, 284, 302, 320] as wy}
      <path d="M0,{wy} Q40,{wy - 4} 80,{wy} Q120,{wy + 4} 160,{wy} Q200,{wy - 4} 240,{wy} Q280,{wy + 4} 340,{wy}" fill="none" stroke="#0ea5e9" stroke-width="0.5" opacity="0.2" />
    {/each}

    <!-- Land (right side) -->
    <rect x="340" y="220" width="340" height="140" fill="url(#sb-land-dyn)" />
    <line x1="340" y1="220" x2="340" y2="360" stroke="#94a3b8" stroke-width="1.5" opacity="0.5" />
    <text x="340" y="215" fill="#94a3b8" font-size="8" font-weight="600" text-anchor="middle">COASTLINE</text>

    <!-- Labels -->
    <text x="170" y="248" fill="#38bdf8" font-size="11" font-weight="700" text-anchor="middle">SEA</text>
    <text x="510" y="248" fill={landTemp > 25 ? '#f97316' : '#94a3b8'} font-size="11" font-weight="700" text-anchor="middle">LAND</text>

    <!-- Temperature indicators -->
    <g transform="translate(170, 260)">
      <rect x="-28" y="-9" width="56" height="20" rx="4" fill="#0c4a6e" stroke={seaTemp > landTemp ? '#f97316' : '#38bdf8'} stroke-width="0.8" />
      <text x="0" y="5" fill={seaTemp > landTemp ? '#f97316' : '#38bdf8'} font-size="10" font-weight="700" text-anchor="middle">{seaTemp.toFixed(0)}\u00b0C</text>
    </g>
    <g transform="translate(510, 260)">
      <rect x="-28" y="-9" width="56" height="20" rx="4" fill={landTemp > 25 ? '#422006' : '#1a2e05'} stroke={landTemp > seaTemp ? '#f97316' : '#38bdf8'} stroke-width="0.8" />
      <text x="0" y="5" fill={landTemp > seaTemp ? '#f97316' : '#38bdf8'} font-size="10" font-weight="700" text-anchor="middle">{landTemp.toFixed(0)}\u00b0C</text>
    </g>

    <!-- Pressure labels -->
    {#if tempDiff > 3}
      <text x="170" y="292" fill="#38bdf8" font-size="7" text-anchor="middle" opacity="0.7">Higher pressure</text>
      <text x="510" y="292" fill="#f97316" font-size="7" text-anchor="middle" opacity="0.7">Lower pressure (heated)</text>
    {:else if tempDiff < -3}
      <text x="170" y="292" fill="#f97316" font-size="7" text-anchor="middle" opacity="0.7">Lower pressure (warmer)</text>
      <text x="510" y="292" fill="#38bdf8" font-size="7" text-anchor="middle" opacity="0.7">Higher pressure (cooled)</text>
    {:else}
      <text x="340" y="292" fill="#64748b" font-size="7" text-anchor="middle" opacity="0.7">Pressures equalizing (transition)</text>
    {/if}

    <!-- Circulation arrows -->
    {#if windDirection === 'onshore'}
      {@const s = windStrength}
      {@const arrowOpacity = 0.3 + s * 0.6}
      {@const arrowWidth = 1.5 + s * 2}
      {@const pulseShift = Math.sin(animPulse) * 4 * s}

      <!-- Surface flow: sea -> land -->
      <line x1={120 + pulseShift} y1="225" x2={300 + pulseShift} y2="225" stroke="#38bdf8" stroke-width={arrowWidth} marker-end="url(#sb-arrow-cool)" opacity={arrowOpacity} />
      <text x="210" y="220" fill="#38bdf8" font-size="8" font-weight="600" text-anchor="middle" opacity={arrowOpacity}>Sea breeze (onshore)</text>

      <!-- Rising air over land -->
      <path d="M480,210 C480,180 480,150 475,120" fill="none" stroke="#f97316" stroke-width={1.5 + s} marker-end="url(#sb-arrow-warm)" opacity={arrowOpacity * 0.9} />
      {#if s > 0.3}
        <path d="M520,210 C520,175 518,145 510,115" fill="none" stroke="#f97316" stroke-width={1 + s * 0.5} opacity={arrowOpacity * 0.5} />
      {/if}
      <text x="535" y="165" fill="#f97316" font-size="7" opacity={arrowOpacity}>warm air</text>
      <text x="535" y="175" fill="#f97316" font-size="7" opacity={arrowOpacity}>rises</text>

      <!-- Upper return flow -->
      {#if s > 0.2}
        <path d="M460,100 C400,95 340,92 260,98 C200,104 160,110 130,118" fill="none" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#sb-arrow-circ)" opacity={arrowOpacity * 0.5} stroke-dasharray="5 3" />
        <text x="300" y="88" fill="#94a3b8" font-size="7" text-anchor="middle" opacity={arrowOpacity * 0.4}>return flow aloft</text>
      {/if}

      <!-- Sinking air over sea -->
      {#if s > 0.3}
        <path d="M140,125 C138,150 135,175 138,200" fill="none" stroke="#38bdf8" stroke-width="1.5" marker-end="url(#sb-arrow-cool)" opacity={arrowOpacity * 0.5} />
        <text x="115" y="165" fill="#38bdf8" font-size="7" opacity={arrowOpacity * 0.4}>sinks</text>
      {/if}

    {:else if windDirection === 'offshore'}
      {@const s = windStrength}
      {@const arrowOpacity = 0.3 + s * 0.6}
      {@const arrowWidth = 1.5 + s * 2}
      {@const pulseShift = Math.sin(animPulse) * 3 * s}

      <!-- Surface flow: land -> sea -->
      <line x1={560 + pulseShift} y1="225" x2={380 + pulseShift} y2="225" stroke="#38bdf8" stroke-width={arrowWidth} marker-end="url(#sb-arrow-cool)" opacity={arrowOpacity} />
      <text x="470" y="220" fill="#38bdf8" font-size="8" font-weight="600" text-anchor="middle" opacity={arrowOpacity}>Land breeze (offshore)</text>

      <!-- Rising air over water -->
      <path d="M200,210 C200,180 200,150 195,120" fill="none" stroke="#f97316" stroke-width={1.5 + s} marker-end="url(#sb-arrow-warm)" opacity={arrowOpacity * 0.9} />
      {#if s > 0.2}
        <path d="M160,210 C158,178 156,148 152,118" fill="none" stroke="#f97316" stroke-width={1 + s * 0.5} opacity={arrowOpacity * 0.5} />
      {/if}
      <text x="140" y="165" fill="#f97316" font-size="7" opacity={arrowOpacity}>warm air</text>
      <text x="140" y="175" fill="#f97316" font-size="7" opacity={arrowOpacity}>rises</text>

      <!-- Upper return flow -->
      {#if s > 0.2}
        <path d="M220,100 C280,94 350,92 420,96 C480,100 520,108 550,118" fill="none" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#sb-arrow-circ)" opacity={arrowOpacity * 0.5} stroke-dasharray="5 3" />
        <text x="380" y="88" fill="#94a3b8" font-size="7" text-anchor="middle" opacity={arrowOpacity * 0.4}>return flow aloft</text>
      {/if}

      <!-- Sinking air over land -->
      {#if s > 0.2}
        <path d="M540,125 C538,150 535,175 538,200" fill="none" stroke="#38bdf8" stroke-width="1.5" marker-end="url(#sb-arrow-cool)" opacity={arrowOpacity * 0.5} />
        <text x="558" y="165" fill="#38bdf8" font-size="7" opacity={arrowOpacity * 0.4}>sinks</text>
      {/if}
    {:else}
      <!-- Calm transition: no arrows, just a label -->
      <text x="340" y="208" fill="#64748b" font-size="9" font-weight="600" text-anchor="middle" opacity="0.6">~ Calm / Variable ~</text>
    {/if}

    <!-- Sailboat on water -->
    <g transform="translate(230, 222)">
      <path d="M-15,4 Q-12,-2 0,-3 Q12,-2 15,4 Z" fill="#334155" stroke="#94a3b8" stroke-width="0.8" />
      <line x1="0" y1="-3" x2="0" y2="-22" stroke="#94a3b8" stroke-width="1" />
      <path d="M0,-22 Q8,-14 2,-3" fill="#e2e8f0" fill-opacity="0.3" stroke="#94a3b8" stroke-width="0.6" />
    </g>

    <!-- Wind strength bar -->
    <g transform="translate(600, 224)">
      <rect x="0" y="-60" width="12" height="60" rx="3" fill="#1e293b" stroke="#334155" stroke-width="0.5" />
      <rect x="1" y={-60 + 60 * (1 - windStrength)} width="10" height={60 * windStrength} rx="2" fill={windDirection === 'onshore' ? '#38bdf8' : windDirection === 'offshore' ? '#818cf8' : '#475569'} opacity="0.7" />
      <text x="6" y="-65" fill="#64748b" font-size="6" text-anchor="middle" font-weight="600">STR</text>
    </g>

    <!-- Timeline bar at bottom -->
    <g transform="translate(0, 330)">
      <rect x="20" y="0" width="640" height="24" rx="4" fill="#0f172a" stroke="#1e293b" stroke-width="0.5" />

      <!-- Time markers -->
      {#each [
        { x: 50,  label: '6 AM',  hour: 6 },
        { x: 140, label: '10 AM', hour: 10 },
        { x: 270, label: '2 PM',  hour: 14 },
        { x: 380, label: '6 PM',  hour: 18 },
        { x: 470, label: '9 PM',  hour: 21 },
        { x: 580, label: '3 AM',  hour: 27 },
        { x: 640, label: '6 AM',  hour: 30 },
      ] as marker}
        <line x1={marker.x} y1="2" x2={marker.x} y2="22" stroke="#334155" stroke-width="0.5" />
        <text x={marker.x} y="10" fill="#64748b" font-size="6" text-anchor="middle">{marker.label}</text>
      {/each}

      <!-- Active time indicator -->
      <line x1={50 + ((hour - 6) / 18) * 590} y1="0" x2={50 + ((hour - 6) / 18) * 590} y2="24" stroke="#f8fafc" stroke-width="2" opacity="0.8" />
      <circle cx={50 + ((hour - 6) / 18) * 590} cy="12" r="3" fill="#f8fafc" />

      <!-- Sea breeze period highlight -->
      <rect x="140" y="1" width="240" height="22" rx="2" fill="#38bdf8" fill-opacity="0.06" />
      <text x="260" y="20" fill="#38bdf8" font-size="5" text-anchor="middle" opacity="0.5">SEA BREEZE</text>
      <!-- Land breeze period highlight -->
      <rect x="470" y="1" width="170" height="22" rx="2" fill="#818cf8" fill-opacity="0.06" />
      <text x="555" y="20" fill="#818cf8" font-size="5" text-anchor="middle" opacity="0.5">LAND BREEZE</text>
    </g>

    <!-- Time display on diagram -->
    <rect x="8" y="4" width="70" height="20" rx="4" fill="#0f172a" stroke="#334155" stroke-width="0.5" />
    <text x="43" y="17" fill="#e2e8f0" font-size="10" font-weight="700" text-anchor="middle">{TIME_LABELS[timeIndex]}</text>
  </svg>

  <!-- Time slider -->
  <div class="max-w-[720px] mx-auto space-y-3">
    <div class="px-4">
      <label class="block text-xs text-neutral-500 dark:text-neutral-400 mb-1 text-center">
        <span>Time of day: <strong class="text-neutral-900 dark:text-neutral-100">{TIME_LABELS[timeIndex]}</strong> — {phaseInfo.title}</span>
        <input
          type="range"
          min="0"
          max="18"
          bind:value={timeIndex}
          aria-label="Time of day"
          class="w-full h-2 rounded-lg appearance-none cursor-pointer bg-neutral-200 dark:bg-neutral-800 accent-ocean-500"
        />
      </label>
      <div class="flex justify-between text-[10px] text-neutral-500 dark:text-neutral-500 mt-1">
        <span>6 AM</span>
        <span>12 PM</span>
        <span>6 PM</span>
        <span>12 AM</span>
      </div>
    </div>

    <!-- Info cards -->
    <div class="grid grid-cols-2 sm:grid-cols-4 gap-2 text-sm">
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
        <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-0.5">Wind</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium text-xs">{phaseInfo.windDir}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
        <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-0.5">Timing</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium text-xs">{phaseInfo.timing}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
        <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-0.5">Strength</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium text-xs">{phaseInfo.strength}</div>
      </div>
      <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
        <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-0.5">Sailor Tip</div>
        <div class="text-neutral-900 dark:text-neutral-100 font-medium text-xs">{phaseInfo.sailorTip}</div>
      </div>
    </div>

    <!-- Temperature trace -->
    <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
      <div class="flex items-center justify-between">
        <div class="text-sm text-neutral-900 dark:text-neutral-100 font-medium">
          {phaseInfo.title}: {landTemp > seaTemp ? 'Land warmer than sea' : seaTemp > landTemp ? 'Sea warmer than land' : 'Temperatures equal'} (\u0394{Math.abs(tempDiff).toFixed(0)}\u00b0C)
        </div>
        <div class="flex items-center gap-3 text-xs">
          <span class="flex items-center gap-1">
            <span class="w-2 h-2 rounded-full bg-orange-500"></span>
            Land {landTemp.toFixed(0)}\u00b0C
          </span>
          <span class="flex items-center gap-1">
            <span class="w-2 h-2 rounded-full bg-sky-500"></span>
            Sea {seaTemp.toFixed(0)}\u00b0C
          </span>
        </div>
      </div>
    </div>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Thermal circulation reverses between day and night. Drag the slider to watch land temperature, wind strength, and cloud formation change through the full 18-hour cycle.
  </figcaption>
</figure>
