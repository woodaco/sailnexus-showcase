<script lang="ts">
  /**
   * Sail Trim Reference — Labeled Sloop Diagram
   *
   * Side-view SVG of a sloop (main + jib) with all major sail trim
   * controls labeled and color-coded. Telltale indicators on both sails.
   * Adjustment lines in one color, sail shape in another.
   */

  interface Control {
    name: string;
    label: string;
    effect: string;
    x: number;
    y: number;
    anchorX: number;
    anchorY: number;
    side: 'left' | 'right';
  }

  const CONTROLS: Control[] = [
    {
      name: 'Halyard',
      label: 'Halyard',
      effect: 'Controls luff tension and draft position',
      x: 78, y: 42,
      anchorX: 105, anchorY: 55,
      side: 'left'
    },
    {
      name: 'Backstay',
      label: 'Backstay',
      effect: 'Tighter = flatter sails, less power',
      x: 322, y: 50,
      anchorX: 268, anchorY: 70,
      side: 'right'
    },
    {
      name: 'Cunningham',
      label: 'Cunningham',
      effect: 'Moves draft forward in heavy air',
      x: 78, y: 160,
      anchorX: 140, anchorY: 168,
      side: 'left'
    },
    {
      name: 'Outhaul',
      label: 'Outhaul',
      effect: 'Tighter = flatter foot, less power',
      x: 322, y: 188,
      anchorX: 264, anchorY: 188,
      side: 'right'
    },
    {
      name: 'Mainsheet',
      label: 'Mainsheet',
      effect: 'Tighter = more power, more heel',
      x: 322, y: 225,
      anchorX: 240, anchorY: 215,
      side: 'right'
    },
    {
      name: 'Traveler',
      label: 'Traveler',
      effect: 'Shifts boom angle without changing twist',
      x: 322, y: 258,
      anchorX: 235, anchorY: 248,
      side: 'right'
    },
    {
      name: 'JibLead',
      label: 'Jib Sheet Lead',
      effect: 'Forward = tighter leech; aft = looser leech',
      x: 78, y: 225,
      anchorX: 148, anchorY: 218,
      side: 'left'
    },
    {
      name: 'Vang',
      label: 'Vang (Kicker)',
      effect: 'Controls leech tension off the wind',
      x: 78, y: 192,
      anchorX: 185, anchorY: 210,
      side: 'left'
    }
  ];

  let activeControl = $state<string | null>(null);

  const SAIL_COLOR = '#e2e8f0';
  const CONTROL_COLOR = '#f59e0b';
  const HULL_COLOR = '#cbd5e1';
  const TELLTALE_COLOR = '#ef4444';
  const TELLTALE_OK = '#22c55e';
  const BG = '#0c1425';
  const RIGGING = '#64748b';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Sail Trim Controls — Sloop Reference
  </h3>

  <div class="flex flex-col lg:flex-row gap-4">
    <!-- SVG Diagram -->
    <svg viewBox="0 0 400 320" class="w-full max-w-[480px] mx-auto flex-shrink-0" role="img" aria-label="Sloop sail trim reference diagram with labeled control points">
      <defs>
        <filter id="trim-shadow">
          <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
        </filter>
        <linearGradient id="trim-water" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#0c4a6e" stop-opacity="0.3" />
          <stop offset="100%" stop-color="#164e63" stop-opacity="0.5" />
        </linearGradient>
      </defs>

      <!-- Background -->
      <rect width="400" height="320" rx="12" fill={BG} />

      <!-- Water -->
      <rect x="0" y="260" width="400" height="60" rx="0" fill="url(#trim-water)" />
      <path d="M0,262 Q30,258 60,262 Q90,266 120,262 Q150,258 180,262 Q210,266 240,262 Q270,258 300,262 Q330,266 360,262 Q390,258 400,262" stroke="#38bdf8" stroke-width="1.5" fill="none" opacity="0.4" />

      <!-- Hull (side view) -->
      <g filter="url(#trim-shadow)">
        <path d="M130,260 L145,250 L270,250 L275,260 Q200,275 130,260 Z" fill={HULL_COLOR} stroke="#94a3b8" stroke-width="1.5" />
        <!-- Keel -->
        <path d="M190,270 L195,300 L210,300 L215,270" fill="#94a3b8" stroke="#78716c" stroke-width="1" />
        <!-- Cabin -->
        <path d="M175,250 L180,238 L240,238 L245,250" fill="#d6d3d1" stroke="#a8a29e" stroke-width="1" />
      </g>

      <!-- Mast -->
      <line x1="170" y1="250" x2="170" y2="42" stroke="#94a3b8" stroke-width="3" />

      <!-- Boom -->
      <line x1="170" y1="195" x2="265" y2="188" stroke="#78716c" stroke-width="2.5" />

      <!-- Backstay -->
      <line x1="170" y1="42" x2="268" y2="250" stroke={RIGGING} stroke-width="1.2" stroke-dasharray="4 2" />

      <!-- Forestay -->
      <line x1="170" y1="42" x2="145" y2="250" stroke={RIGGING} stroke-width="1.2" />

      <!-- Mainsail -->
      <path d="M172,50 Q225,110 265,188 L170,195 Z" fill={SAIL_COLOR} fill-opacity="0.15" stroke={SAIL_COLOR} stroke-width="1.5" />

      <!-- Mainsail battens (horizontal stiffeners) -->
      <line x1="175" y1="90" x2="210" y2="95" stroke={SAIL_COLOR} stroke-width="0.6" opacity="0.4" />
      <line x1="175" y1="125" x2="225" y2="130" stroke={SAIL_COLOR} stroke-width="0.6" opacity="0.4" />
      <line x1="175" y1="160" x2="245" y2="165" stroke={SAIL_COLOR} stroke-width="0.6" opacity="0.4" />

      <!-- Jib / Genoa -->
      <path d="M168,50 Q130,130 148,218 L145,250 L168,195 Z" fill={SAIL_COLOR} fill-opacity="0.12" stroke={SAIL_COLOR} stroke-width="1.5" />

      <!-- Telltales on mainsail (leech) -->
      <line x1="242" y1="155" x2="252" y2="152" stroke={TELLTALE_OK} stroke-width="1.5" stroke-linecap="round" />
      <line x1="228" y1="120" x2="238" y2="117" stroke={TELLTALE_OK} stroke-width="1.5" stroke-linecap="round" />
      <text x="256" y="148" fill={TELLTALE_OK} font-size="7" opacity="0.8">Leech telltales</text>

      <!-- Telltales on jib (luff) -->
      <line x1="155" y1="110" x2="145" y2="108" stroke={TELLTALE_COLOR} stroke-width="1.5" stroke-linecap="round" />
      <line x1="150" y1="140" x2="140" y2="138" stroke={TELLTALE_OK} stroke-width="1.5" stroke-linecap="round" />
      <line x1="148" y1="170" x2="138" y2="168" stroke={TELLTALE_OK} stroke-width="1.5" stroke-linecap="round" />
      <text x="115" y="106" fill={TELLTALE_COLOR} font-size="7" text-anchor="end" opacity="0.8">Luff telltales</text>

      <!-- Mainsheet line (from boom to deck) -->
      <line x1="240" y1="190" x2="235" y2="248" stroke={CONTROL_COLOR} stroke-width="1.5" stroke-dasharray="3 2" />

      <!-- Traveler track on deck -->
      <line x1="210" y1="248" x2="260" y2="248" stroke={CONTROL_COLOR} stroke-width="2" />
      <circle cx="235" cy="248" r="3" fill={CONTROL_COLOR} />

      <!-- Jib sheet to lead -->
      <line x1="148" y1="218" x2="170" y2="248" stroke={CONTROL_COLOR} stroke-width="1.5" stroke-dasharray="3 2" />

      <!-- Vang (kicker) — from boom to mast base -->
      <line x1="185" y1="195" x2="172" y2="245" stroke={CONTROL_COLOR} stroke-width="1.5" stroke-dasharray="3 2" />
      <!-- Vang attachment point on boom -->
      <circle cx="185" cy="195" r="3" fill={CONTROL_COLOR} />

      <!-- Cunningham eye near tack -->
      <circle cx="170" cy="192" r="3" fill={CONTROL_COLOR} />

      <!-- Outhaul at clew -->
      <circle cx="264" cy="188" r="3" fill={CONTROL_COLOR} />

      <!-- Halyard at head -->
      <circle cx="170" cy="45" r="3" fill={CONTROL_COLOR} />

      <!-- Control label lines and dots -->
      {#each CONTROLS as ctrl}
        {@const isActive = activeControl === ctrl.name}
        <!-- Connecting line -->
        <line
          x1={ctrl.x + (ctrl.side === 'left' ? 60 : -60)}
          y1={ctrl.y}
          x2={ctrl.anchorX}
          y2={ctrl.anchorY}
          stroke={isActive ? '#38bdf8' : CONTROL_COLOR}
          stroke-width={isActive ? 1.5 : 0.8}
          opacity={isActive ? 1 : 0.5}
          stroke-dasharray="2 2"
        />
        <!-- Label background + text -->
        <!-- svelte-ignore a11y_no_static_element_interactions -->
        <g
          class="cursor-pointer"
          onmouseenter={() => (activeControl = ctrl.name)}
          onmouseleave={() => (activeControl = null)}
        >
          <rect
            x={ctrl.side === 'left' ? ctrl.x - 5 : ctrl.x - 5}
            y={ctrl.y - 10}
            width={ctrl.side === 'left' ? 68 : 78}
            height="16"
            rx="3"
            fill={isActive ? '#1e3a5f' : '#0f172a'}
            stroke={isActive ? '#38bdf8' : '#1e3a5f'}
            stroke-width="1"
            opacity="0.9"
          />
          <text
            x={ctrl.x}
            y={ctrl.y}
            fill={isActive ? '#38bdf8' : CONTROL_COLOR}
            font-size="9"
            font-weight="600"
          >{ctrl.label}</text>
        </g>
      {/each}

      <!-- Wind direction -->
      <text x="20" y="28" fill={RIGGING} font-size="9" font-weight="600">WIND</text>
      <line x1="48" y1="23" x2="78" y2="23" stroke={RIGGING} stroke-width="1.5" />
      <polygon points="78,20 85,23 78,26" fill={RIGGING} />
    </svg>

    <!-- Control details panel -->
    <div class="flex-1 min-w-[200px] space-y-2">
      <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">
        {activeControl ? 'Control Detail' : 'Hover a control for details'}
      </h4>
      {#each CONTROLS as ctrl}
        <div
          class="p-2.5 rounded-lg border transition-all duration-200 cursor-pointer {activeControl === ctrl.name
            ? 'border-ocean-400 bg-ocean-50 dark:bg-ocean-950/30'
            : 'border-transparent hover:border-neutral-200 dark:hover:border-neutral-800'}"
          role="button"
          tabindex="0"
          onmouseenter={() => (activeControl = ctrl.name)}
          onmouseleave={() => (activeControl = null)}
          onfocus={() => (activeControl = ctrl.name)}
          onblur={() => (activeControl = null)}
        >
          <div class="flex items-center gap-2">
            <div class="w-2 h-2 rounded-full" style="background: {CONTROL_COLOR}"></div>
            <span class="text-sm font-semibold text-neutral-900 dark:text-white">{ctrl.label}</span>
          </div>
          <p class="text-xs text-neutral-600 dark:text-neutral-400 mt-0.5 pl-4">{ctrl.effect}</p>
        </div>
      {/each}
    </div>
  </div>

  <!-- Telltale legend -->
  <div class="flex items-center gap-4 mt-4 pt-3 border-t border-neutral-200 dark:border-neutral-800 text-xs text-neutral-600 dark:text-neutral-400">
    <span class="flex items-center gap-1.5">
      <span class="inline-block w-4 h-0.5 rounded" style="background: {TELLTALE_OK}"></span>
      Streaming (good trim)
    </span>
    <span class="flex items-center gap-1.5">
      <span class="inline-block w-4 h-0.5 rounded" style="background: {TELLTALE_COLOR}"></span>
      Stalled (needs adjustment)
    </span>
    <span class="flex items-center gap-1.5">
      <span class="inline-block w-3 h-3 rounded-full border" style="border-color: {CONTROL_COLOR}; background: {CONTROL_COLOR}"></span>
      Adjustment point
    </span>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-3 italic">
    Sail trim controls on a sloop rig — hover each label for a description of its effect
  </figcaption>
</figure>
