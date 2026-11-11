<script lang="ts">
  /**
   * Harness & Tether Diagram
   *
   * Side-view SVG showing a figure wearing a sailing harness with D-ring,
   * tether connected to jackline, tether length options, and clipping zones.
   * Interactive: toggle tether length, elastic vs non-elastic, highlight zones.
   */

  let tetherLength = $state<'short' | 'long'>('short');
  let tetherType = $state<'non-elastic' | 'elastic'>('non-elastic');
  let showZones = $state(true);
  let selectedAttachPoint = $state<string | null>(null);
  let showDangerZones = $state(true);

  interface ClipZone {
    label: string;
    x1: number;
    x2: number;
    y: number;
    description: string;
    color: string;
    recommendedTether: 'short' | 'long';
    routing: string;
  }

  const CLIP_ZONES: ClipZone[] = [
    { label: 'Cockpit', x1: 340, x2: 460, y: 200, description: 'Primary sailing zone — short tether recommended', color: '#22c55e', recommendedTether: 'short', routing: 'Clip to cockpit strong point or aft jackline section' },
    { label: 'Mast Base', x1: 230, x2: 290, y: 200, description: 'Strong point at mast step — clip before going forward', color: '#f59e0b', recommendedTether: 'short', routing: 'Transfer clip from cockpit jackline to mast base padeye' },
    { label: 'Foredeck', x1: 80, x2: 200, y: 200, description: 'High risk zone — always clipped, long tether on jackline', color: '#ef4444', recommendedTether: 'long', routing: 'Slide carabiner along port or starboard jackline' },
  ];

  interface AttachPoint {
    id: string;
    x: number;
    label: string;
    description: string;
  }

  const ATTACH_POINTS: AttachPoint[] = [
    { id: 'bow', x: 95, label: 'Bow Padeye', description: 'Strong bow fitting. Clip here for anchor work or sail changes on the foredeck.' },
    { id: 'mast', x: 260, label: 'Mast Base', description: 'Strongest point on deck. Use when reefing, hoisting sails, or transitioning forward.' },
    { id: 'cockpit', x: 420, label: 'Cockpit Padeye', description: 'Primary working attachment. Short tether keeps you in the cockpit.' },
    { id: 'stern', x: 475, label: 'Stern Padeye', description: 'Use for stern work, MOB recovery, or dinghy operations.' },
  ];

  const selectedPoint = $derived(selectedAttachPoint ? ATTACH_POINTS.find(p => p.id === selectedAttachPoint) : null);

  const tetherLengthFt = $derived(tetherLength === 'short' ? 3 : 6);
  const tetherDesc = $derived(
    tetherLength === 'short'
      ? 'Short tether (3 ft / 1 m) — keeps you close to the boat. Best in the cockpit and at strong points.'
      : 'Long tether (6 ft / 2 m) — more freedom of movement. Use on jacklines when going forward.'
  );
  const elasticDesc = $derived(
    tetherType === 'elastic'
      ? 'Elastic tether absorbs shock loads and stays out of the way when slack. Can stretch beyond rated length under load.'
      : 'Non-elastic (webbing) tether has a fixed length and predictable behavior. More durable but can snag.'
  );

  // Person figure position constants
  const personX = 400;
  const personY = 100;

  // Tether endpoint and midpoint (reactive on tether length)
  const tetherEndX = $derived(tetherLength === 'short' ? personX - 10 : personX - 50);
  const tetherMidY = personY + 42;
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — toggle tether length, type, and clipping zone highlights
  </div>

  <svg viewBox="0 0 560 320" class="w-full max-w-[640px] mx-auto" role="img" aria-label="Harness and tether diagram showing jackline configuration, D-ring attachment, tether options, and clipping zones on a sailboat deck">
    <defs>
      <!-- Water -->
      <linearGradient id="ht-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#1e3a5f" stop-opacity="0.5" />
        <stop offset="100%" stop-color="#0c1a2e" />
      </linearGradient>
      <!-- Deck -->
      <linearGradient id="ht-deck" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#3b3020" />
        <stop offset="100%" stop-color="#2a2218" />
      </linearGradient>
    </defs>

    <!-- Background (sky + water) -->
    <rect x="0" y="0" width="560" height="320" rx="8" fill="#0f172a" />
    <!-- Water below hull -->
    <rect x="0" y="220" width="560" height="100" rx="0" fill="url(#ht-water)" />
    <!-- Water surface wave -->
    <path d="M0,220 Q30,216 60,220 Q90,224 120,220 Q150,216 180,220 Q210,224 240,220 Q270,216 300,220 Q330,224 360,220 Q390,216 420,220 Q450,224 480,220 Q510,216 540,220 L560,220" fill="none" stroke="#2563eb" stroke-width="1" opacity="0.4" />

    <!-- Boat hull (side view) -->
    <path d="M40,218 Q20,210 30,200 L80,190 L480,188 Q510,190 520,200 Q530,210 510,218 Z" fill="#1e293b" stroke="#334155" stroke-width="1.5" />
    <!-- Deck surface -->
    <rect x="75" y="178" width="410" height="12" rx="2" fill="url(#ht-deck)" stroke="#5a4a32" stroke-width="0.8" />
    <!-- Topsides -->
    <line x1="80" y1="190" x2="480" y2="188" stroke="#475569" stroke-width="0.5" />

    <!-- Bow -->
    <text x="55" y="175" fill="#94a3b8" font-size="7" text-anchor="middle">Bow</text>
    <!-- Stern -->
    <text x="500" y="175" fill="#94a3b8" font-size="7" text-anchor="middle">Stern</text>

    <!-- Mast -->
    <line x1="260" y1="50" x2="260" y2="178" stroke="#94a3b8" stroke-width="3" />
    <text x="260" y="44" fill="#94a3b8" font-size="7" text-anchor="middle">Mast</text>

    <!-- Jackline (runs bow to stern along deck) -->
    <line x1="90" y1="183" x2="475" y2="182" stroke="#fbbf24" stroke-width="2" stroke-dasharray="6 3" />
    <!-- Jackline label -->
    <text x="200" y="173" fill="#fbbf24" font-size="7" font-weight="600">JACKLINE (webbing, bow to stern)</text>

    <!-- Danger zones: outside lifelines -->
    {#if showDangerZones}
      <!-- Port side danger (below hull in this side view = overboard) -->
      <rect x="75" y="220" width="410" height="14" rx="2" fill="#ef4444" fill-opacity="0.08" stroke="#ef4444" stroke-width="0.5" stroke-dasharray="4 3" />
      <text x="280" y="230" fill="#ef4444" font-size="5" text-anchor="middle" font-weight="600">DANGER: Outside lifelines = overboard risk</text>
    {/if}

    <!-- Strong points (clickable) -->
    {#each ATTACH_POINTS as pt}
      <!-- svelte-ignore a11y_no_static_element_interactions -->
      <g
        onclick={() => selectedAttachPoint = selectedAttachPoint === pt.id ? null : pt.id}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); selectedAttachPoint = selectedAttachPoint === pt.id ? null : pt.id; } }}
        style="cursor: pointer;"
        role="button"
        tabindex="0"
      >
        <circle
          cx={pt.x} cy="183"
          r={selectedAttachPoint === pt.id ? 7 : 4}
          fill={selectedAttachPoint === pt.id ? '#f97316' : '#fbbf24'}
          stroke={selectedAttachPoint === pt.id ? '#fff' : '#0f172a'}
          stroke-width={selectedAttachPoint === pt.id ? 2 : 1.5}
        />
        {#if selectedAttachPoint === pt.id}
          <circle cx={pt.x} cy="183" r="12" fill="none" stroke="#f97316" stroke-width="1" stroke-dasharray="3 2" opacity="0.6">
            <animate attributeName="r" values="10;14;10" dur="1.5s" repeatCount="indefinite" />
          </circle>
        {/if}
        <text x={pt.x} y="198" fill={selectedAttachPoint === pt.id ? '#f97316' : '#fbbf24'} font-size="5.5" text-anchor="middle" font-weight={selectedAttachPoint === pt.id ? '700' : '400'}>{pt.label}</text>
      </g>
    {/each}

    <!-- Tether routing lines (show when point selected) -->
    {#if selectedAttachPoint}
      {@const sp = ATTACH_POINTS.find(p => p.id === selectedAttachPoint)!}
      <!-- Line from person to attachment point -->
      <path d="M{personX},{personY + 26} Q{(personX + sp.x) / 2},{personY + 55} {sp.x},{183}" fill="none" stroke="#f97316" stroke-width="1.5" stroke-dasharray="4 2" opacity="0.7" />
    {/if}

    <!-- Clipping zones (highlight areas on deck) -->
    {#if showZones}
      {#each CLIP_ZONES as zone}
        <rect x={zone.x1} y="176" width={zone.x2 - zone.x1} height="16" rx="2" fill={zone.color} fill-opacity="0.15" stroke={zone.color} stroke-width="0.8" stroke-dasharray="3 2" />
        <text x={(zone.x1 + zone.x2) / 2} y="209" fill={zone.color} font-size="6" font-weight="600" text-anchor="middle">{zone.label}</text>
      {/each}
    {/if}

    <!-- Human figure (standing at cockpit, side view) -->
    <g>
      <!-- Head -->
      <circle cx={personX} cy={personY} r="10" fill="#1e293b" stroke="#64748b" stroke-width="1.2" />
      <!-- Eye -->
      <circle cx={personX + 4} cy={personY - 2} r="1.2" fill="#94a3b8" />

      <!-- Torso -->
      <line x1={personX} y1={personY + 10} x2={personX} y2={personY + 48} stroke="#64748b" stroke-width="3" />

      <!-- Arms -->
      <line x1={personX} y1={personY + 18} x2={personX + 16} y2={personY + 38} stroke="#64748b" stroke-width="2.2" />
      <line x1={personX} y1={personY + 18} x2={personX - 14} y2={personY + 36} stroke="#64748b" stroke-width="2.2" />

      <!-- Legs -->
      <line x1={personX} y1={personY + 48} x2={personX + 8} y2={personY + 76} stroke="#64748b" stroke-width="2.5" />
      <line x1={personX} y1={personY + 48} x2={personX - 6} y2={personY + 76} stroke="#64748b" stroke-width="2.5" />

      <!-- Harness straps (over shoulders and around chest) -->
      <!-- Shoulder straps -->
      <line x1={personX - 6} y1={personY + 8} x2={personX - 4} y2={personY + 30} stroke="#f97316" stroke-width="2.5" />
      <line x1={personX + 6} y1={personY + 8} x2={personX + 4} y2={personY + 30} stroke="#f97316" stroke-width="2.5" />
      <!-- Chest strap -->
      <line x1={personX - 5} y1={personY + 22} x2={personX + 5} y2={personY + 22} stroke="#f97316" stroke-width="2" />

      <!-- D-ring (at chest, front of harness) -->
      <circle cx={personX + 8} cy={personY + 22} r="4" fill="none" stroke="#e2e8f0" stroke-width="2" />
      <circle cx={personX + 8} cy={personY + 22} r="1.5" fill="#e2e8f0" />

      <!-- D-ring label -->
      <line x1={personX + 14} y1={personY + 22} x2={personX + 32} y2={personY + 12} stroke="#94a3b8" stroke-width="0.6" stroke-dasharray="2 1" />
      <text x={personX + 34} y={personY + 10} fill="#e2e8f0" font-size="7" font-weight="600">D-ring</text>
      <text x={personX + 34} y={personY + 18} fill="#94a3b8" font-size="5.5">(chest level)</text>

      <!-- Harness label -->
      <line x1={personX - 10} y1={personY + 14} x2={personX - 28} y2={personY + 4} stroke="#94a3b8" stroke-width="0.6" stroke-dasharray="2 1" />
      <text x={personX - 30} y={personY + 2} fill="#f97316" font-size="7" font-weight="600" text-anchor="end">Harness</text>
    </g>

    <!-- Tether from D-ring to jackline -->
    {#if tetherType === 'elastic'}
      <!-- Elastic tether: wavy line -->
      <path
        d="M{personX + 8},{personY + 26} Q{personX},{tetherMidY} {(personX + 8 + tetherEndX) / 2},{tetherMidY + 8} Q{tetherEndX},{tetherMidY} {tetherEndX},{183}"
        fill="none" stroke="#38bdf8" stroke-width="2.5" stroke-linecap="round"
      />
      <!-- Elastic indicator squiggles -->
      <path
        d="M{(personX + 8 + tetherEndX) / 2 - 8},{tetherMidY + 2} q3,-5 6,0 q3,5 6,0 q3,-5 6,0"
        fill="none" stroke="#38bdf8" stroke-width="1.5" opacity="0.5"
      />
    {:else}
      <!-- Non-elastic tether: straight webbing with slight droop -->
      <path
        d="M{personX + 8},{personY + 26} Q{(personX + 8 + tetherEndX) / 2},{tetherMidY + 12} {tetherEndX},{183}"
        fill="none" stroke="#38bdf8" stroke-width="2.5" stroke-linecap="round"
      />
    {/if}

    <!-- Carabiner at jackline end -->
    <g transform="translate({tetherEndX}, 178)">
      <rect x="-4" y="-2" width="8" height="10" rx="2" fill="none" stroke="#e2e8f0" stroke-width="1.5" />
      <line x1="-2" y1="-2" x2="-2" y2="2" stroke="#e2e8f0" stroke-width="1" />
    </g>

    <!-- Tether length label -->
    <text x={(personX + 8 + tetherEndX) / 2} y={tetherMidY + 24} fill="#38bdf8" font-size="7" text-anchor="middle" font-weight="600">
      {tetherLengthFt} ft tether
    </text>

    <!-- Cow hitch detail callout (small) -->
    <g transform="translate(80, 60)">
      <rect x="0" y="0" width="90" height="50" rx="4" fill="#1e293b" stroke="#334155" stroke-width="0.8" />
      <text x="45" y="14" fill="#e2e8f0" font-size="7" font-weight="600" text-anchor="middle">Cow Hitch</text>
      <text x="45" y="24" fill="#94a3b8" font-size="5.5" text-anchor="middle">Tether to harness</text>
      <!-- Simple cow hitch illustration -->
      <path d="M25,32 L35,32 Q40,32 40,37 Q40,42 35,42 L25,42" fill="none" stroke="#38bdf8" stroke-width="2" stroke-linecap="round" />
      <path d="M35,32 Q30,37 35,42" fill="none" stroke="#d4a574" stroke-width="2" stroke-linecap="round" />
      <line x1="35" y1="42" x2="65" y2="42" stroke="#d4a574" stroke-width="2" />
      <text x="45" y="50" fill="#94a3b8" font-size="4.5" text-anchor="middle">quick release</text>
    </g>

    <!-- Rule callout -->
    <g transform="translate(80, 120)">
      <rect x="0" y="0" width="120" height="34" rx="4" fill="#ef4444" fill-opacity="0.1" stroke="#ef4444" stroke-width="0.8" />
      <text x="60" y="14" fill="#f87171" font-size="7" font-weight="700" text-anchor="middle">RULE: Clip in BEFORE</text>
      <text x="60" y="24" fill="#f87171" font-size="7" font-weight="700" text-anchor="middle">leaving the cockpit</text>
    </g>
  </svg>

  <!-- Controls -->
  <div class="flex flex-col sm:flex-row items-center justify-center gap-3 max-w-[640px] mx-auto">
    <!-- Tether length toggle -->
    <div class="flex rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-800">
      <button
        type="button"
        onclick={() => tetherLength = 'short'}
        class="px-3 py-1.5 text-sm font-medium transition-colors duration-150
          {tetherLength === 'short'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        3 ft (Short)
      </button>
      <button
        type="button"
        onclick={() => tetherLength = 'long'}
        class="px-3 py-1.5 text-sm font-medium transition-colors duration-150
          {tetherLength === 'long'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        6 ft (Long)
      </button>
    </div>

    <!-- Tether type toggle -->
    <div class="flex rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-800">
      <button
        type="button"
        onclick={() => tetherType = 'non-elastic'}
        class="px-3 py-1.5 text-sm font-medium transition-colors duration-150
          {tetherType === 'non-elastic'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        Non-elastic
      </button>
      <button
        type="button"
        onclick={() => tetherType = 'elastic'}
        class="px-3 py-1.5 text-sm font-medium transition-colors duration-150
          {tetherType === 'elastic'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        Elastic
      </button>
    </div>

    <!-- Zones toggle -->
    <button
      type="button"
      onclick={() => showZones = !showZones}
      class="px-3 py-1.5 text-sm font-medium rounded-lg border transition-colors duration-150
        {showZones
          ? 'border-ocean-500 bg-ocean-600 text-white'
          : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
    >
      {showZones ? 'Zones: ON' : 'Zones: OFF'}
    </button>

    <!-- Danger zones toggle -->
    <button
      type="button"
      onclick={() => showDangerZones = !showDangerZones}
      class="px-3 py-1.5 text-sm font-medium rounded-lg border transition-colors duration-150
        {showDangerZones
          ? 'border-red-500 bg-red-500/10 text-red-400'
          : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
    >
      {showDangerZones ? 'Danger: ON' : 'Danger: OFF'}
    </button>
  </div>

  <!-- Selected attachment point detail -->
  {#if selectedPoint}
    {@const zone = CLIP_ZONES.find(z => selectedPoint!.x >= z.x1 && selectedPoint!.x <= z.x2)}
    <div class="max-w-[640px] mx-auto rounded-lg border border-orange-200 dark:border-orange-900 bg-orange-50 dark:bg-orange-950/20 p-3">
      <div class="text-sm font-semibold text-orange-700 dark:text-orange-300 mb-1">{selectedPoint.label}</div>
      <div class="text-sm text-neutral-700 dark:text-neutral-300">{selectedPoint.description}</div>
      {#if zone}
        <div class="mt-2 text-xs text-neutral-500 dark:text-neutral-400">
          <span class="font-medium" style="color: {zone.color}">Zone: {zone.label}</span> --
          Recommended: <span class="font-bold">{zone.recommendedTether === 'short' ? '3 ft (short)' : '6 ft (long)'}</span> tether.
          {zone.routing}
        </div>
      {/if}
    </div>
  {/if}

  <!-- Info panels -->
  <div class="max-w-[640px] mx-auto grid grid-cols-1 sm:grid-cols-2 gap-3">
    <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
      <div class="text-xs font-medium text-sky-400 uppercase tracking-wider mb-1">Tether Length</div>
      <div class="text-sm text-neutral-700 dark:text-neutral-300">{tetherDesc}</div>
    </div>
    <div class="rounded-lg bg-neutral-50 dark:bg-neutral-900 p-3">
      <div class="text-xs font-medium text-sky-400 uppercase tracking-wider mb-1">Tether Type</div>
      <div class="text-sm text-neutral-700 dark:text-neutral-300">{elasticDesc}</div>
    </div>
  </div>

  <!-- Clipping zone legend -->
  {#if showZones}
    <div class="max-w-[640px] mx-auto">
      <div class="text-xs font-medium text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-2">Clipping Zones</div>
      <div class="grid grid-cols-1 sm:grid-cols-3 gap-2">
        {#each CLIP_ZONES as zone}
          <div class="flex items-start gap-2 rounded-lg bg-neutral-50 dark:bg-neutral-900 p-2.5">
            <span class="flex-shrink-0 w-2.5 h-2.5 rounded-full mt-0.5" style="background-color: {zone.color}"></span>
            <div>
              <div class="text-xs font-semibold text-neutral-900 dark:text-white">{zone.label}</div>
              <div class="text-xs text-neutral-600 dark:text-neutral-400">{zone.description}</div>
            </div>
          </div>
        {/each}
      </div>
    </div>
  {/if}

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    Side view of harness, tether, and jackline system. Always clip your tether to a strong point or jackline before leaving the cockpit. Use the short tether in the cockpit and the long tether when going forward.
  </figcaption>
</figure>
