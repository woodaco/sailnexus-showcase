<script lang="ts">
  /**
   * Cloud Identification Chart
   *
   * Interactive SVG chart showing cloud types at their typical altitudes
   * across three bands (High, Middle, Low) plus vertical development.
   * Clickable clouds expand to show detail panels with altitude range,
   * associated weather, precipitation likelihood, sailor guidance,
   * and weather sequence indicators.
   */

  interface CloudType {
    name: string;
    band: 'high' | 'middle' | 'low' | 'vertical';
    x: number;
    y: number;
    threat: 'benign' | 'warning' | 'danger';
    predicts: string;
    action: string;
    altitudeRange: string;
    weather: string;
    precipChance: string;
    improving: boolean;
    sequenceGroup?: string; // group key for clouds that form a weather sequence
    sequenceOrder?: number; // order within sequence
  }

  const CLOUDS: CloudType[] = [
    // High clouds (>20,000 ft / >6,000m)
    { name: 'Cirrus',          band: 'high',   x: 100, y: 60,  threat: 'benign',  predicts: 'Fair weather, or front 24\u201348 hrs out if thickening',   action: 'Monitor for increasing coverage or lowering', altitudeRange: '20,000\u201340,000 ft (6\u201312 km)', weather: 'None directly. First sign of distant frontal system.', precipChance: '0%', improving: true, sequenceGroup: 'warm-front', sequenceOrder: 1 },
    { name: 'Cirrostratus',    band: 'high',   x: 280, y: 55,  threat: 'warning', predicts: 'Warm front or low approaching in 12\u201324 hrs',           action: 'Watch barometer. Prepare for weather change within a day', altitudeRange: '20,000\u201340,000 ft (6\u201312 km)', weather: 'Halo around sun/moon. Front within 24 hrs.', precipChance: '0% directly, 80%+ coming', improving: false, sequenceGroup: 'warm-front', sequenceOrder: 2 },
    { name: 'Cirrocumulus',    band: 'high',   x: 460, y: 65,  threat: 'benign',  predicts: 'Unstable air aloft; fair at surface, change possible',       action: 'No immediate concern. Note if persisting with other signs', altitudeRange: '20,000\u201340,000 ft (6\u201312 km)', weather: '"Mackerel sky" \u2014 instability aloft, surface may stay fair.', precipChance: '10%', improving: true },

    // Middle clouds (6,500-20,000 ft / 2,000-6,000m)
    { name: 'Altostratus',     band: 'middle', x: 100, y: 175, threat: 'warning', predicts: 'Rain likely within 6\u201312 hrs. Front approaching',       action: 'Reduce sail. Prepare foul weather gear and check position', altitudeRange: '6,500\u201320,000 ft (2\u20136 km)', weather: 'Sun visible as through frosted glass. Rain coming.', precipChance: '70%', improving: false, sequenceGroup: 'warm-front', sequenceOrder: 3 },
    { name: 'Altocumulus',     band: 'middle', x: 280, y: 180, threat: 'benign',  predicts: 'Generally fair if morning. Afternoon may mean thunderstorms', action: 'Watch for rapid vertical growth (castellanus towers)', altitudeRange: '6,500\u201320,000 ft (2\u20136 km)', weather: 'Fair if AM. PM presence warns of thunder risk.', precipChance: '20% (AM) / 60% (PM)', improving: true },
    { name: 'Ac Castellanus',  band: 'middle', x: 460, y: 170, threat: 'warning', predicts: 'Thunderstorms likely within 4\u20138 hrs',                  action: 'Prepare for squalls. Consider reefing. Monitor radar/VHF', altitudeRange: '6,500\u201320,000 ft (2\u20136 km)', weather: 'Turret-like towers. Strong instability. Storms imminent.', precipChance: '80%', improving: false },

    // Low clouds (<6,500 ft / <2,000m)
    { name: 'Stratus',         band: 'low',    x: 100, y: 295, threat: 'benign',  predicts: 'Drizzle, fog, overcast. Stable conditions',                 action: 'Watch visibility. Turn on nav lights if reduced visibility', altitudeRange: 'Surface\u20136,500 ft (0\u20132 km)', weather: 'Gray ceiling, drizzle possible. Fog risk near coast.', precipChance: '30% drizzle', improving: true },
    { name: 'Stratocumulus',   band: 'low',    x: 280, y: 290, threat: 'benign',  predicts: 'Light rain possible. Generally non-threatening',             action: 'Usually benign. May indicate clearing after frontal passage', altitudeRange: 'Surface\u20136,500 ft (0\u20132 km)', weather: 'Common post-frontal cloud. Lumpy, broken layer.', precipChance: '20% light', improving: true },
    { name: 'Nimbostratus',    band: 'low',    x: 460, y: 300, threat: 'danger',  predicts: 'Continuous moderate to heavy rain, low visibility',          action: 'Full foul weather gear. Reduce sail. Fix position while you can', altitudeRange: 'Surface\u201310,000 ft (0\u20133 km)', weather: 'Dark, featureless rain cloud. Extended precipitation.', precipChance: '100%', improving: false, sequenceGroup: 'warm-front', sequenceOrder: 4 },

    // Vertical development
    { name: 'Cumulus',         band: 'vertical', x: 590, y: 260, threat: 'benign',  predicts: 'Fair weather "cotton balls". Trade wind clouds',           action: 'Enjoy the sailing. Watch only if growing rapidly taller', altitudeRange: '2,000\u201320,000 ft (0.6\u20136 km)', weather: 'Fair weather puffs. Flat bases, rounded tops.', precipChance: '5%', improving: true },
    { name: 'Cumulonimbus',   band: 'vertical', x: 590, y: 130, threat: 'danger',  predicts: 'Thunderstorms, squalls, lightning, waterspouts, hail',     action: 'AVOID. Alter course. Reduce sail immediately. Secure crew', altitudeRange: '2,000\u201360,000 ft (0.6\u201318 km)', weather: 'Anvil-topped thunder cloud. Severe weather.', precipChance: '100% under cloud', improving: false },
  ];

  let selectedCloud = $state<string | null>(null);
  const activeCloud = $derived(CLOUDS.find((c) => c.name === selectedCloud) ?? null);

  let showSequence = $state(false);

  const warmFrontSequence = CLOUDS.filter(c => c.sequenceGroup === 'warm-front').sort((a, b) => (a.sequenceOrder ?? 0) - (b.sequenceOrder ?? 0));

  function threatColor(threat: string): string {
    switch (threat) {
      case 'benign':  return '#94a3b8';
      case 'warning': return '#f59e0b';
      case 'danger':  return '#ef4444';
      default:        return '#94a3b8';
    }
  }

  function threatBg(threat: string): string {
    switch (threat) {
      case 'benign':  return '#94a3b8';
      case 'warning': return '#f59e0b';
      case 'danger':  return '#ef4444';
      default:        return '#94a3b8';
    }
  }

  function bandLabel(band: string): string {
    switch (band) {
      case 'high': return 'High (>6,000m)';
      case 'middle': return 'Middle (2,000\u20136,000m)';
      case 'low': return 'Low (<2,000m)';
      case 'vertical': return 'Vertical Development';
      default: return '';
    }
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure \u2014 click a cloud type for detailed info, or toggle the warm front sequence overlay
  </div>

  <svg viewBox="0 0 680 420" class="w-full max-w-[720px] mx-auto" role="img" aria-label="Cloud identification chart showing cloud types at different altitudes with threat levels, altitude ranges, and sailor guidance">
    <defs>
      <linearGradient id="ci-sky" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0c1222" />
        <stop offset="50%" stop-color="#0f172a" />
        <stop offset="100%" stop-color="#1e293b" />
      </linearGradient>
    </defs>

    <rect x="0" y="0" width="680" height="420" rx="8" fill="url(#ci-sky)" />

    <!-- Altitude bands -->
    <rect x="55" y="20" width="500" height="90" rx="4" fill="#1e3a8a" fill-opacity="0.08" stroke="#1e3a8a" stroke-width="0.5" stroke-dasharray="4 3" />
    <text x="60" y="15" fill="#60a5fa" font-size="8" font-weight="600">HIGH &gt;20,000 ft (6,000m+)</text>

    <rect x="55" y="135" width="500" height="90" rx="4" fill="#1e3a8a" fill-opacity="0.05" stroke="#1e3a8a" stroke-width="0.5" stroke-dasharray="4 3" />
    <text x="60" y="130" fill="#60a5fa" font-size="8" font-weight="600">MIDDLE 6,500\u201320,000 ft (2,000\u20136,000m)</text>

    <rect x="55" y="250" width="500" height="90" rx="4" fill="#1e3a8a" fill-opacity="0.03" stroke="#1e3a8a" stroke-width="0.5" stroke-dasharray="4 3" />
    <text x="60" y="245" fill="#60a5fa" font-size="8" font-weight="600">LOW &lt;6,500 ft (below 2,000m)</text>

    <rect x="565" y="20" width="100" height="320" rx="4" fill="#1e3a8a" fill-opacity="0.05" stroke="#1e3a8a" stroke-width="0.5" stroke-dasharray="4 3" />
    <text x="615" y="15" fill="#60a5fa" font-size="7" font-weight="600" text-anchor="middle">VERTICAL</text>

    <!-- Ground -->
    <rect x="0" y="355" width="680" height="65" rx="0 0 8 8" fill="#1e293b" />
    <line x1="0" y1="355" x2="680" y2="355" stroke="#334155" stroke-width="1" />
    <text x="30" y="375" fill="#475569" font-size="8">Surface</text>

    <!-- Altitude scale -->
    <text x="12" y="68" fill="#475569" font-size="7" text-anchor="start">30,000 ft</text>
    <text x="12" y="180" fill="#475569" font-size="7" text-anchor="start">12,000 ft</text>
    <text x="12" y="295" fill="#475569" font-size="7" text-anchor="start">3,000 ft</text>
    <line x1="48" y1="25" x2="48" y2="350" stroke="#1e293b" stroke-width="0.5" stroke-dasharray="3 3" />

    <!-- Warm front sequence arrows (when toggled) -->
    {#if showSequence}
      {#each warmFrontSequence as cloud, i}
        {#if i < warmFrontSequence.length - 1}
          {@const next = warmFrontSequence[i + 1]}
          <line
            x1={cloud.x}
            y1={cloud.name === 'Cumulonimbus' ? cloud.y + 125 : cloud.y + 35}
            x2={next.x}
            y2={next.y - 25}
            stroke="#ef4444"
            stroke-width="1.5"
            stroke-dasharray="4 3"
            opacity="0.5"
          />
        {/if}
        <!-- Sequence number badge -->
        <circle cx={cloud.x + 35} cy={cloud.y - 15} r="8" fill="#ef4444" fill-opacity="0.8" />
        <text x={cloud.x + 35} y={cloud.y - 12} fill="#fff" font-size="7" font-weight="700" text-anchor="middle">{cloud.sequenceOrder}</text>
      {/each}
      <!-- Sequence label -->
      <rect x="60" y="362" width="350" height="16" rx="3" fill="#ef4444" fill-opacity="0.1" stroke="#ef4444" stroke-width="0.5" />
      <text x="235" y="373" fill="#ef4444" font-size="7" font-weight="600" text-anchor="middle">
        Warm Front Sequence: Cirrus {'\u2192'} Cirrostratus {'\u2192'} Altostratus {'\u2192'} Nimbostratus = Rain coming
      </text>
    {/if}

    <!-- Cloud illustrations -->
    {#each CLOUDS as cloud}
      {@const isSelected = selectedCloud === cloud.name}
      {@const color = threatColor(cloud.threat)}
      {@const isInSequence = showSequence && cloud.sequenceGroup === 'warm-front'}
      <g
        class="cursor-pointer"
        role="button"
        tabindex="0"
        onclick={() => (selectedCloud = selectedCloud === cloud.name ? null : cloud.name)}
        onkeydown={(e) => {
          if (e.key === 'Enter' || e.key === ' ') {
            e.preventDefault();
            selectedCloud = selectedCloud === cloud.name ? null : cloud.name;
          }
        }}
        onmouseenter={() => (selectedCloud = cloud.name)}
      >
        <!-- Selection highlight -->
        {#if isSelected}
          <rect x={cloud.x - 45} y={cloud.y - 20} width="90" height="55" rx="6" fill={color} fill-opacity="0.1" stroke={color} stroke-width="1" stroke-opacity="0.4" />
        {:else if isInSequence}
          <rect x={cloud.x - 45} y={cloud.y - 20} width="90" height="55" rx="6" fill="#ef4444" fill-opacity="0.04" stroke="#ef4444" stroke-width="0.5" stroke-opacity="0.3" stroke-dasharray="3 2" />
        {/if}

        <!-- Cloud shapes -->
        {#if cloud.name === 'Cirrus'}
          <path d="M{cloud.x - 30},{cloud.y} Q{cloud.x - 15},{cloud.y - 8} {cloud.x},{cloud.y - 3} Q{cloud.x + 10},{cloud.y - 10} {cloud.x + 25},{cloud.y - 5}" fill="none" stroke={color} stroke-width="1.5" opacity="0.7" />
          <path d="M{cloud.x - 20},{cloud.y + 8} Q{cloud.x},{cloud.y} {cloud.x + 20},{cloud.y + 4}" fill="none" stroke={color} stroke-width="1" opacity="0.5" />
          <path d="M{cloud.x + 5},{cloud.y - 5} Q{cloud.x + 15},{cloud.y + 5} {cloud.x + 30},{cloud.y + 2}" fill="none" stroke={color} stroke-width="0.8" opacity="0.4" />

        {:else if cloud.name === 'Cirrostratus'}
          <ellipse cx={cloud.x} cy={cloud.y} rx="40" ry="12" fill={color} fill-opacity="0.08" stroke={color} stroke-width="1" opacity="0.6" />
          <ellipse cx={cloud.x} cy={cloud.y} rx="28" ry="6" fill={color} fill-opacity="0.05" stroke="none" />
          <circle cx={cloud.x} cy={cloud.y} r="16" fill="none" stroke={color} stroke-width="0.5" stroke-dasharray="2 2" opacity="0.3" />

        {:else if cloud.name === 'Cirrocumulus'}
          {#each [[-20, -5], [-8, -8], [4, -4], [16, -7], [-14, 4], [-2, 6], [10, 3], [22, 5]] as [dx, dy]}
            <ellipse cx={cloud.x + dx} cy={cloud.y + dy} rx="6" ry="4" fill={color} fill-opacity="0.12" stroke={color} stroke-width="0.6" opacity="0.7" />
          {/each}

        {:else if cloud.name === 'Altostratus'}
          <ellipse cx={cloud.x} cy={cloud.y} rx="42" ry="15" fill={color} fill-opacity="0.15" stroke={color} stroke-width="1.2" opacity="0.6" />
          <ellipse cx={cloud.x - 5} cy={cloud.y + 2} rx="30" ry="8" fill={color} fill-opacity="0.08" stroke="none" />

        {:else if cloud.name === 'Altocumulus'}
          {#each [[-25, -3], [-10, -7], [5, -2], [20, -6], [-18, 6], [-3, 8], [12, 5], [25, 7]] as [dx, dy]}
            <ellipse cx={cloud.x + dx} cy={cloud.y + dy} rx="10" ry="6" fill={color} fill-opacity="0.1" stroke={color} stroke-width="0.7" opacity="0.6" />
          {/each}

        {:else if cloud.name === 'Ac Castellanus'}
          <rect x={cloud.x - 30} y={cloud.y + 4} width="60" height="10" rx="3" fill={color} fill-opacity="0.12" stroke={color} stroke-width="0.8" opacity="0.6" />
          {#each [-18, -2, 14] as dx}
            <path d="M{cloud.x + dx - 6},{cloud.y + 4} L{cloud.x + dx - 4},{cloud.y - 10} Q{cloud.x + dx},{cloud.y - 16} {cloud.x + dx + 4},{cloud.y - 10} L{cloud.x + dx + 6},{cloud.y + 4}" fill={color} fill-opacity="0.15" stroke={color} stroke-width="0.8" opacity="0.7" />
          {/each}

        {:else if cloud.name === 'Stratus'}
          <rect x={cloud.x - 38} y={cloud.y - 6} width="76" height="14" rx="7" fill={color} fill-opacity="0.12" stroke={color} stroke-width="1" opacity="0.5" />
          <rect x={cloud.x - 28} y={cloud.y - 2} width="56" height="6" rx="3" fill={color} fill-opacity="0.06" stroke="none" />

        {:else if cloud.name === 'Stratocumulus'}
          <path d="M{cloud.x - 35},{cloud.y + 5} Q{cloud.x - 25},{cloud.y - 8} {cloud.x - 12},{cloud.y + 2} Q{cloud.x},{cloud.y - 10} {cloud.x + 12},{cloud.y} Q{cloud.x + 22},{cloud.y - 7} {cloud.x + 35},{cloud.y + 5}" fill={color} fill-opacity="0.12" stroke={color} stroke-width="1" opacity="0.6" />
          <rect x={cloud.x - 32} y={cloud.y + 5} width="64" height="6" rx="3" fill={color} fill-opacity="0.08" stroke="none" />

        {:else if cloud.name === 'Nimbostratus'}
          <path d="M{cloud.x - 38},{cloud.y + 8} Q{cloud.x - 30},{cloud.y - 12} {cloud.x - 10},{cloud.y - 5} Q{cloud.x},{cloud.y - 18} {cloud.x + 15},{cloud.y - 8} Q{cloud.x + 28},{cloud.y - 14} {cloud.x + 38},{cloud.y + 8} Z" fill={color} fill-opacity="0.25" stroke={color} stroke-width="1.5" opacity="0.8" />
          {#each [-20, -8, 4, 16, 28] as rx}
            <line x1={cloud.x + rx} y1={cloud.y + 10} x2={cloud.x + rx - 3} y2={cloud.y + 22} stroke={color} stroke-width="0.8" opacity="0.4" />
          {/each}

        {:else if cloud.name === 'Cumulus'}
          <path d="M{cloud.x - 18},{cloud.y + 10} Q{cloud.x - 20},{cloud.y - 2} {cloud.x - 8},{cloud.y - 8} Q{cloud.x},{cloud.y - 18} {cloud.x + 10},{cloud.y - 6} Q{cloud.x + 20},{cloud.y - 2} {cloud.x + 18},{cloud.y + 10} Z" fill={color} fill-opacity="0.15" stroke={color} stroke-width="1" opacity="0.7" />

        {:else if cloud.name === 'Cumulonimbus'}
          <path d="M{cloud.x - 20},{cloud.y + 110} L{cloud.x - 20},{cloud.y + 30} Q{cloud.x - 18},{cloud.y - 5} {cloud.x - 8},{cloud.y - 15} Q{cloud.x},{cloud.y - 30} {cloud.x + 10},{cloud.y - 12} Q{cloud.x + 20},{cloud.y},{cloud.x + 20},{cloud.y + 30} L{cloud.x + 20},{cloud.y + 110} Z" fill={color} fill-opacity="0.2" stroke={color} stroke-width="1.5" opacity="0.8" />
          <path d="M{cloud.x - 8},{cloud.y - 15} Q{cloud.x + 5},{cloud.y - 35} {cloud.x + 30},{cloud.y - 20} Q{cloud.x + 35},{cloud.y - 15} {cloud.x + 28},{cloud.y - 10}" fill={color} fill-opacity="0.12" stroke={color} stroke-width="0.8" opacity="0.6" />
          <path d="M{cloud.x + 5},{cloud.y + 50} L{cloud.x},{cloud.y + 65} L{cloud.x + 6},{cloud.y + 65} L{cloud.x + 2},{cloud.y + 82}" fill="none" stroke="#fbbf24" stroke-width="1.5" opacity="0.7" />
          {#each [-10, 0, 10] as rx}
            <line x1={cloud.x + rx} y1={cloud.y + 90} x2={cloud.x + rx - 3} y2={cloud.y + 105} stroke={color} stroke-width="0.8" opacity="0.4" />
          {/each}
        {/if}

        <!-- Cloud name label -->
        <text x={cloud.x} y={cloud.name === 'Cumulonimbus' ? cloud.y + 125 : cloud.y + 30} fill={color} font-size="7" font-weight="600" text-anchor="middle" opacity={isSelected ? 1 : 0.8}>{cloud.name}</text>

        <!-- Threat dot -->
        <circle cx={cloud.x + 32} cy={cloud.name === 'Cumulonimbus' ? cloud.y + 120 : cloud.y + 26} r="3" fill={threatBg(cloud.threat)} opacity="0.6" />
      </g>
    {/each}

    <!-- Legend -->
    <g transform="translate(20, 390)">
      <circle cx="8" cy="0" r="4" fill="#94a3b8" opacity="0.6" />
      <text x="16" y="3" fill="#94a3b8" font-size="7">Benign</text>
      <circle cx="68" cy="0" r="4" fill="#f59e0b" opacity="0.6" />
      <text x="76" y="3" fill="#f59e0b" font-size="7">Warning</text>
      <circle cx="128" cy="0" r="4" fill="#ef4444" opacity="0.6" />
      <text x="136" y="3" fill="#ef4444" font-size="7">Danger</text>
    </g>
  </svg>

  <!-- Warm front sequence toggle -->
  <div class="max-w-[720px] mx-auto">
    <button
      type="button"
      onclick={() => (showSequence = !showSequence)}
      class="flex items-center gap-2 px-3 py-2 rounded-lg text-sm font-medium transition-all duration-200 border mb-3
        {showSequence
          ? 'bg-red-500/10 border-red-500/30 text-red-400'
          : 'bg-neutral-50 dark:bg-neutral-900 border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400'}"
    >
      <svg class="w-4 h-4" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="1.5">
        <path d="M4 8 L8 4 L12 8 L16 4" />
        <path d="M4 16 L8 12 L12 16 L16 12" />
      </svg>
      {showSequence ? 'Hide' : 'Show'} Warm Front Cloud Sequence
    </button>
  </div>

  <!-- Selected cloud info panel -->
  {#if activeCloud}
    <div class="max-w-[720px] mx-auto space-y-3">
      <!-- Header -->
      <div class="flex items-center gap-3 px-1">
        <span class="w-3 h-3 rounded-full" style="background-color: {threatColor(activeCloud.threat)}"></span>
        <span class="text-lg font-bold text-neutral-900 dark:text-neutral-100">{activeCloud.name}</span>
        <span class="text-xs px-2 py-0.5 rounded-full" style="background-color: {threatColor(activeCloud.threat)}20; color: {threatColor(activeCloud.threat)}">{activeCloud.band === 'vertical' ? 'Vertical' : activeCloud.band.charAt(0).toUpperCase() + activeCloud.band.slice(1)} Cloud</span>
        <span class="text-xs px-2 py-0.5 rounded-full" style="background-color: {activeCloud.improving ? '#22c55e' : '#ef4444'}20; color: {activeCloud.improving ? '#22c55e' : '#ef4444'}">
          {activeCloud.improving ? '\u2191 Improving' : '\u2193 Deteriorating'}
        </span>
      </div>

      <div class="grid grid-cols-2 sm:grid-cols-3 gap-3">
        <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
          <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Altitude Range</div>
          <div class="text-neutral-900 dark:text-neutral-100 text-sm font-medium">{activeCloud.altitudeRange}</div>
        </div>
        <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
          <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Precipitation</div>
          <div class="text-neutral-900 dark:text-neutral-100 text-sm font-medium">{activeCloud.precipChance}</div>
        </div>
        <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
          <div class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Associated Weather</div>
          <div class="text-neutral-900 dark:text-neutral-100 text-sm font-medium">{activeCloud.weather}</div>
        </div>
        <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
          <div class="flex items-center gap-2 mb-1">
            <span class="w-2.5 h-2.5 rounded-full" style="background-color: {threatColor(activeCloud.threat)}"></span>
            <span class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">What it predicts</span>
          </div>
          <div class="text-neutral-900 dark:text-neutral-100 text-sm font-medium">{activeCloud.predicts}</div>
        </div>
        <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3 sm:col-span-2">
          <div class="flex items-center gap-2 mb-1">
            <svg class="w-3 h-3 text-neutral-500 dark:text-neutral-400" viewBox="0 0 16 16" fill="currentColor"><path d="M8 1a7 7 0 100 14A7 7 0 008 1zm0 2a1 1 0 011 1v3.586l2.207 2.207a1 1 0 01-1.414 1.414l-2.5-2.5A1 1 0 017 8V4a1 1 0 011-1z"/></svg>
            <span class="text-[10px] font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">What to do</span>
          </div>
          <div class="text-neutral-900 dark:text-neutral-100 text-sm font-medium">{activeCloud.action}</div>
        </div>
      </div>
    </div>
  {:else}
    <div class="max-w-[720px] mx-auto rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3 text-center text-sm text-neutral-500 dark:text-neutral-400">
      Click or hover a cloud type to see detailed weather prediction, altitude range, and recommended action
    </div>
  {/if}

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Cloud types by altitude. Learning to read clouds is one of the oldest and most reliable forecasting skills a sailor can develop. The warm front sequence (Ci {'\u2192'} Cs {'\u2192'} As {'\u2192'} Ns) is the classic pattern of approaching bad weather.
  </figcaption>
</figure>
