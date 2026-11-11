<script lang="ts">
  /**
   * Production Cruiser Brand Comparison
   *
   * Interactive radar/spider chart and spec cards for seven iconic
   * production cruiser brands. Toggle between brands to see a
   * representative model silhouette, price tier, build quality,
   * bluewater badge, country flag, and philosophy summary.
   * A five-axis radar chart compares Build Quality, Performance,
   * Comfort, Value, and Bluewater Capability.
   */

  type PriceTier = 'budget' | 'mid' | 'premium' | 'luxury';

  interface CruiserBrand {
    key: string;
    name: string;
    model: string;
    color: string;
    colorFaint: string;
    country: string;
    flag: string;
    priceTier: PriceTier;
    priceRange: string;
    buildQuality: number;
    bluewater: boolean;
    philosophy: string;
    description: string;
    // Radar axes (1-5)
    radar: {
      buildQuality: number;
      performance: number;
      comfort: number;
      value: number;
      bluewater: number;
    };
  }

  const BRANDS: CruiserBrand[] = [
    {
      key: 'catalina',
      name: 'Catalina',
      model: 'Catalina 42',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      country: 'USA',
      flag: '\uD83C\uDDFA\uD83C\uDDF8',
      priceTier: 'budget',
      priceRange: '$150k - $300k',
      buildQuality: 3,
      bluewater: false,
      philosophy: 'Volume affordable \u2014 maximum boat per dollar for American coastal cruisers',
      description: 'America\'s best-selling sailboat brand. Catalinas deliver comfortable interiors and reliable systems at accessible prices. The 42 is the quintessential liveaboard cruiser.',
      radar: { buildQuality: 2.5, performance: 2.5, comfort: 4, value: 5, bluewater: 2 }
    },
    {
      key: 'hinckley',
      name: 'Hinckley',
      model: 'Hinckley Bermuda 40',
      color: '#1e3a5f',
      colorFaint: 'rgba(30,58,95,0.15)',
      country: 'USA',
      flag: '\uD83C\uDDFA\uD83C\uDDF8',
      priceTier: 'luxury',
      priceRange: '$800k - $2M+',
      buildQuality: 5,
      bluewater: true,
      philosophy: 'Handcrafted heirloom \u2014 museum-grade joinery, JetDrive innovation, and timeless lines',
      description: 'The Rolls-Royce of American yacht builders. Founded 1928 in Maine, Hinckley pioneered the JetDrive propulsion system. Every yacht is a custom work of art.',
      radar: { buildQuality: 5, performance: 3.5, comfort: 4.5, value: 1.5, bluewater: 4 }
    },
    {
      key: 'hallberg-rassy',
      name: 'Hallberg-Rassy',
      model: 'HR-40',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      country: 'Sweden',
      flag: '\uD83C\uDDF8\uD83C\uDDEA',
      priceTier: 'premium',
      priceRange: '$400k - $800k',
      buildQuality: 5,
      bluewater: true,
      philosophy: 'Scandinavian bluewater excellence \u2014 windscreen, center cockpit, go-anywhere build',
      description: 'The Swedish gold standard for offshore cruising. Distinctive windscreens, bulletproof build quality, and center cockpit layouts make them the bluewater cruiser\'s first choice.',
      radar: { buildQuality: 5, performance: 3, comfort: 4.5, value: 3, bluewater: 5 }
    },
    {
      key: 'island-packet',
      name: 'Island Packet',
      model: 'IP 420',
      color: '#10b981',
      colorFaint: 'rgba(16,185,129,0.12)',
      country: 'USA',
      flag: '\uD83C\uDDFA\uD83C\uDDF8',
      priceTier: 'mid',
      priceRange: '$250k - $500k',
      buildQuality: 4,
      bluewater: true,
      philosophy: 'Full-keel cruising comfort \u2014 built to cross oceans with a living-room below',
      description: 'Florida-built full-keel cruisers with spacious interiors and a loyal following. The trademark full keel with integral rudder offers unmatched directional stability offshore.',
      radar: { buildQuality: 4, performance: 2, comfort: 4.5, value: 3.5, bluewater: 4.5 }
    },
    {
      key: 'jboats',
      name: 'J/Boats',
      model: 'J/42',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      country: 'USA',
      flag: '\uD83C\uDDFA\uD83C\uDDF8',
      priceTier: 'mid',
      priceRange: '$200k - $450k',
      buildQuality: 3.5,
      bluewater: false,
      philosophy: 'Performance + comfort \u2014 race on Saturday, cruise on Sunday',
      description: 'The brand that proved cruising boats could also win races. J/Boats blend knife-edge hull design with livable interiors. From the J/24 to the J/45, they set the cruiser-racer standard.',
      radar: { buildQuality: 3.5, performance: 5, comfort: 3, value: 4, bluewater: 2.5 }
    },
    {
      key: 'beneteau',
      name: 'B\u00E9n\u00E9teau',
      model: 'Oc\u00E9anis 46.1',
      color: '#8b5cf6',
      colorFaint: 'rgba(139,92,246,0.12)',
      country: 'France',
      flag: '\uD83C\uDDEB\uD83C\uDDF7',
      priceTier: 'budget',
      priceRange: '$250k - $450k',
      buildQuality: 3,
      bluewater: false,
      philosophy: 'French volume production \u2014 modern design, charter-proven, worldwide availability',
      description: 'The world\'s largest sailboat manufacturer. B\u00E9n\u00E9teau\'s Oc\u00E9anis line dominates the charter fleet and entry-level cruising market with modern styling and practical layouts.',
      radar: { buildQuality: 2.5, performance: 3.5, comfort: 4, value: 4.5, bluewater: 2 }
    },
    {
      key: 'swan',
      name: 'Swan (Nautor)',
      model: 'Swan 48',
      color: '#eab308',
      colorFaint: 'rgba(234,179,8,0.12)',
      country: 'Finland',
      flag: '\uD83C\uDDEB\uD83C\uDDEE',
      priceTier: 'luxury',
      priceRange: '$700k - $1.5M+',
      buildQuality: 5,
      bluewater: true,
      philosophy: 'Finnish luxury performance \u2014 race-winning speed with superyacht-grade finish',
      description: 'Finland\'s crown jewel of yacht building. Nautor\'s Swan yachts combine Frers-designed performance hulls with impeccable Scandinavian craftsmanship. Raced and cruised by connoisseurs worldwide.',
      radar: { buildQuality: 5, performance: 4.5, comfort: 4, value: 2, bluewater: 4.5 }
    }
  ];

  let activeKey = $state('hallberg-rassy');
  let filterTier = $state<PriceTier | 'all'>('all');
  let filterBluewater = $state<boolean | null>(null);
  let sortByAxis = $state<keyof CruiserBrand['radar'] | 'none'>('none');

  const activeBrand = $derived(BRANDS.find(b => b.key === activeKey)!);

  const filteredBrands = $derived.by(() => {
    let result = [...BRANDS];
    if (filterTier !== 'all') {
      result = result.filter(b => b.priceTier === filterTier);
    }
    if (filterBluewater !== null) {
      result = result.filter(b => b.bluewater === filterBluewater);
    }
    if (sortByAxis !== 'none') {
      const axis = sortByAxis as keyof CruiserBrand['radar'];
      result.sort((a, b) => b.radar[axis] - a.radar[axis]);
    }
    return result;
  });

  function priceTierLabel(tier: PriceTier): { label: string; color: string } {
    switch (tier) {
      case 'budget': return { label: 'Budget', color: '#10b981' };
      case 'mid': return { label: 'Mid-Range', color: '#0ea5e9' };
      case 'premium': return { label: 'Premium', color: '#f97316' };
      case 'luxury': return { label: 'Luxury', color: '#eab308' };
    }
  }

  // Radar chart geometry
  const RADAR_AXES = ['Build Quality', 'Performance', 'Comfort', 'Value', 'Bluewater'] as const;
  const RADAR_KEYS: (keyof CruiserBrand['radar'])[] = ['buildQuality', 'performance', 'comfort', 'value', 'bluewater'];
  const RADAR_CX = 130;
  const RADAR_CY = 110;
  const RADAR_R = 80;

  function radarPoint(axisIndex: number, value: number): { x: number; y: number } {
    const angle = (Math.PI * 2 * axisIndex) / 5 - Math.PI / 2;
    const r = (value / 5) * RADAR_R;
    return { x: RADAR_CX + r * Math.cos(angle), y: RADAR_CY + r * Math.sin(angle) };
  }

  function radarPolygonPoints(brand: CruiserBrand): string {
    return RADAR_KEYS.map((k, i) => {
      const p = radarPoint(i, brand.radar[k]);
      return `${p.x},${p.y}`;
    }).join(' ');
  }

  function gridPolygon(level: number): string {
    return Array.from({ length: 5 }, (_, i) => {
      const p = radarPoint(i, level);
      return `${p.x},${p.y}`;
    }).join(' ');
  }

  const BG = '#0c1425';
  const HULL = '#cbd5e1';
  const WATER = '#0c4a6e';
  const MAST = '#94a3b8';
  const RUDDER = '#78716c';

  function hullLength(key: string): number {
    switch (key) {
      case 'catalina': return 70;
      case 'hinckley': return 68;
      case 'hallberg-rassy': return 66;
      case 'island-packet': return 72;
      case 'jboats': return 68;
      case 'beneteau': return 72;
      case 'swan': return 74;
      default: return 68;
    }
  }

  function hasWindscreen(key: string): boolean {
    return key === 'hallberg-rassy';
  }

  function hasCenterCockpit(key: string): boolean {
    return key === 'hallberg-rassy' || key === 'island-packet';
  }

  function keelType(key: string): 'full' | 'fin' | 'modified' {
    switch (key) {
      case 'island-packet': return 'full';
      case 'hinckley': return 'modified';
      default: return 'fin';
    }
  }

  // Hull length and x-offset for the side-profile SVG (reactive on active brand)
  const hl = $derived(hullLength(activeBrand.key));
  const hx = $derived(130 - hl / 2);

  // Price tier label (reactive on active brand)
  const pt = $derived(priceTierLabel(activeBrand.priceTier));
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Production Cruiser Comparison
  </h3>

  <!-- Filter controls -->
  <div class="flex flex-wrap items-center gap-3 mb-3 pb-3 border-b border-neutral-200 dark:border-neutral-800">
    <div class="flex items-center gap-1.5">
      <span class="text-xs text-neutral-500 dark:text-neutral-400 font-medium">Price:</span>
      {#each [
        { value: 'all', label: 'All' },
        { value: 'budget', label: 'Budget' },
        { value: 'mid', label: 'Mid' },
        { value: 'premium', label: 'Premium' },
        { value: 'luxury', label: 'Luxury' }
      ] as opt}
        <button type="button"
          class="px-2 py-0.5 rounded text-[10px] font-medium transition-colors
            {filterTier === opt.value
              ? 'bg-ocean-100 dark:bg-ocean-950/40 text-ocean-700 dark:text-ocean-300'
              : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-500 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
          onclick={() => filterTier = opt.value as PriceTier | 'all'}
        >{opt.label}</button>
      {/each}
    </div>
    <div class="flex items-center gap-1.5">
      <span class="text-xs text-neutral-500 dark:text-neutral-400 font-medium">Bluewater:</span>
      {#each [
        { value: null, label: 'All' },
        { value: true, label: 'Yes' },
        { value: false, label: 'No' }
      ] as opt}
        <button type="button"
          class="px-2 py-0.5 rounded text-[10px] font-medium transition-colors
            {filterBluewater === opt.value
              ? 'bg-ocean-100 dark:bg-ocean-950/40 text-ocean-700 dark:text-ocean-300'
              : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-500 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
          onclick={() => filterBluewater = opt.value}
        >{opt.label}</button>
      {/each}
    </div>
    <div class="flex items-center gap-1.5">
      <span class="text-xs text-neutral-500 dark:text-neutral-400 font-medium">Sort:</span>
      {#each [
        { value: 'none', label: 'Default' },
        { value: 'buildQuality', label: 'Build' },
        { value: 'performance', label: 'Perf.' },
        { value: 'comfort', label: 'Comfort' },
        { value: 'value', label: 'Value' },
        { value: 'bluewater', label: 'Bluewater' }
      ] as opt}
        <button type="button"
          class="px-2 py-0.5 rounded text-[10px] font-medium transition-colors
            {sortByAxis === opt.value
              ? 'bg-ocean-100 dark:bg-ocean-950/40 text-ocean-700 dark:text-ocean-300'
              : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-500 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
          onclick={() => sortByAxis = opt.value as keyof CruiserBrand['radar'] | 'none'}
        >{opt.label}</button>
      {/each}
    </div>
  </div>

  <!-- Brand selector pills -->
  <div class="flex flex-wrap gap-2 mb-5">
    {#each filteredBrands as brand}
      <button type="button"
        class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border
          {activeKey === brand.key
            ? 'text-white shadow-md'
            : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
        style={activeKey === brand.key ? `background: ${brand.color}; border-color: ${brand.color};` : ''}
        onclick={() => (activeKey = brand.key)}
      >
        {brand.flag} {brand.name}
      </button>
    {/each}
  </div>

  <div class="flex flex-col lg:flex-row gap-5">
    <!-- LEFT: Silhouette + details -->
    <div class="flex-1 min-w-0">
      <!-- Silhouette SVG -->
      <svg viewBox="0 0 260 140" class="w-full max-w-[400px] mx-auto mb-4" role="img" aria-label="{activeBrand.model} side profile">
        <rect width="260" height="140" rx="10" fill={BG} />
        <!-- Water -->
        <rect x="0" y="90" width="260" height="50" fill={WATER} fill-opacity="0.3" />
        <path d="M0,92 Q32,88 65,92 Q97,96 130,92 Q162,88 195,92 Q227,96 260,92" stroke="#38bdf8" stroke-width="0.7" fill="none" opacity="0.4" />

        <!-- Hull -->
        <path d="M{hx},88 L{hx+8},72 L{hx+hl-6},72 L{hx+hl},88 Q{130},{88+8} {hx},88 Z"
          fill={HULL} stroke="#94a3b8" stroke-width="0.8" />

        <!-- Cabin / coach roof -->
        <path d="M{hx+12},72 L{hx+16},58 L{hx+hl-16},58 L{hx+hl-10},72"
          fill="#94a3b8" stroke="#78716c" stroke-width="0.6" fill-opacity="0.5" />

        {#if hasWindscreen(activeBrand.key)}
          <!-- Windscreen arc (HR signature) -->
          <path d="M{hx+hl-16},58 Q{hx+hl-10},52 {hx+hl-8},58" fill="none" stroke={activeBrand.color} stroke-width="1" />
        {/if}

        {#if hasCenterCockpit(activeBrand.key)}
          <!-- Center cockpit depression -->
          <path d="M{130-8},72 L{130-6},68 L{130+6},68 L{130+8},72" fill={BG} fill-opacity="0.3" stroke="#78716c" stroke-width="0.5" />
        {:else}
          <!-- Aft cockpit depression -->
          <path d="M{hx+hl-20},72 L{hx+hl-18},68 L{hx+hl-8},68 L{hx+hl-6},72" fill={BG} fill-opacity="0.3" stroke="#78716c" stroke-width="0.5" />
        {/if}

        <!-- Keel -->
        {#if keelType(activeBrand.key) === 'full'}
          <path d="M{hx+5},90 L{hx+5},110 Q{130},116 {hx+hl-8},90" fill="#94a3b8" stroke={RUDDER} stroke-width="0.6" />
        {:else if keelType(activeBrand.key) === 'modified'}
          <path d="M{130-4},90 L{130-3},112 L{130+3},112 L{130+4},90" fill="#94a3b8" stroke={RUDDER} stroke-width="0.6" />
          <ellipse cx="130" cy="112" rx="6" ry="2.5" fill={RUDDER} />
          <!-- Skeg -->
          <path d="M{hx+hl-14},90 L{hx+hl-14},104 L{hx+hl-12},104 L{hx+hl-12},90" fill={RUDDER} stroke={RUDDER} stroke-width="0.4" />
        {:else}
          <path d="M{130-3},90 L{130-2},112 L{130+2},112 L{130+3},90" fill="#94a3b8" stroke={RUDDER} stroke-width="0.6" />
          <ellipse cx="130" cy="112" rx="5" ry="2" fill={RUDDER} />
        {/if}

        <!-- Rudder -->
        {#if keelType(activeBrand.key) !== 'full'}
          <path d="M{hx+hl-6},90 L{hx+hl-6},105 L{hx+hl-4},105 L{hx+hl-4},90" fill={RUDDER} stroke={RUDDER} stroke-width="0.4" />
        {/if}

        <!-- Mast -->
        <line x1={hx+18} y1="72" x2={hx+18} y2="18" stroke={MAST} stroke-width="2" />
        <!-- Boom -->
        <line x1={hx+18} y1="56" x2={hx+hl-12} y2="54" stroke={RUDDER} stroke-width="1.5" />
        <!-- Mainsail -->
        <path d="M{hx+20},22 Q{hx+hl/2+10},36 {hx+hl-12},54 L{hx+18},56 Z"
          fill={activeBrand.color} fill-opacity="0.18" stroke={activeBrand.color} stroke-width="1" />
        <!-- Headsail -->
        <path d="M{hx+16},22 Q{hx-5},45 {hx+2},72 L{hx+16},52 Z"
          fill={activeBrand.color} fill-opacity="0.1" stroke={activeBrand.color} stroke-width="0.8" />
        <!-- Forestay -->
        <line x1={hx+18} y1="18" x2={hx+2} y2="72" stroke={MAST} stroke-width="0.6" />

        <!-- Model label -->
        <text x="130" y="134" text-anchor="middle" fill={activeBrand.color} font-size="9" font-weight="700">{activeBrand.model.toUpperCase()}</text>
      </svg>

      <!-- Detail card -->
      <div class="p-4 rounded-xl border transition-all duration-200" style="border-color: {activeBrand.color}; background: {activeBrand.colorFaint};">
        <div class="flex items-center gap-2 flex-wrap mb-2">
          <h4 class="text-base font-bold text-neutral-900 dark:text-white flex items-center gap-2">
            <span class="w-3 h-3 rounded-full" style="background: {activeBrand.color};"></span>
            {activeBrand.name}
          </h4>
          <span class="text-sm text-neutral-500 dark:text-neutral-400">{activeBrand.flag} {activeBrand.country}</span>
          {#if activeBrand.bluewater}
            <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold bg-ocean-100 dark:bg-ocean-950/40 text-ocean-700 dark:text-ocean-300">
              Bluewater Capable
            </span>
          {/if}
        </div>

        <p class="text-xs italic text-neutral-500 dark:text-neutral-400 mb-2">"{activeBrand.philosophy}"</p>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 leading-relaxed mb-3">{activeBrand.description}</p>

        <!-- Specs row -->
        <div class="grid grid-cols-3 gap-2 text-xs">
          <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
            <div class="text-neutral-500 dark:text-neutral-400">Price Tier</div>
            <div class="font-semibold" style="color: {pt.color}">{pt.label}</div>
          </div>
          <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
            <div class="text-neutral-500 dark:text-neutral-400">Price Range</div>
            <div class="font-semibold text-neutral-900 dark:text-white">{activeBrand.priceRange}</div>
          </div>
          <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
            <div class="text-neutral-500 dark:text-neutral-400">Build Quality</div>
            <div class="font-semibold text-neutral-900 dark:text-white">
              {#each Array(5) as _, i}
                <span style="color: {i < activeBrand.buildQuality ? activeBrand.color : '#4b5563'};">{i < activeBrand.buildQuality ? '\u2605' : '\u2606'}</span>
              {/each}
            </div>
          </div>
        </div>

        <p class="text-xs text-neutral-500 dark:text-neutral-400 mt-2">
          Representative model: <span class="font-medium text-neutral-700 dark:text-neutral-300">{activeBrand.model}</span>
        </p>
      </div>
    </div>

    <!-- RIGHT: Radar chart -->
    <div class="flex-shrink-0">
      <svg viewBox="0 0 260 230" class="w-full max-w-[300px] mx-auto" role="img" aria-label="Radar chart comparing {activeBrand.name} across five axes">
        <rect width="260" height="230" rx="10" fill={BG} />

        <!-- Grid rings -->
        {#each [1, 2, 3, 4, 5] as level}
          <polygon points={gridPolygon(level)} fill="none" stroke="#334155" stroke-width="0.5" opacity={level === 5 ? 0.6 : 0.3} />
        {/each}

        <!-- Axis lines -->
        {#each Array(5) as _, i}
          {@const tip = radarPoint(i, 5)}
          <line x1={RADAR_CX} y1={RADAR_CY} x2={tip.x} y2={tip.y} stroke="#334155" stroke-width="0.5" opacity="0.4" />
        {/each}

        <!-- Data polygon -->
        <polygon
          points={radarPolygonPoints(activeBrand)}
          fill={activeBrand.color}
          fill-opacity="0.2"
          stroke={activeBrand.color}
          stroke-width="1.5"
        />

        <!-- Data points -->
        {#each RADAR_KEYS as k, i}
          {@const p = radarPoint(i, activeBrand.radar[k])}
          <circle cx={p.x} cy={p.y} r="3" fill={activeBrand.color} stroke="#fff" stroke-width="0.8" />
        {/each}

        <!-- Axis labels -->
        {#each RADAR_AXES as label, i}
          {@const lp = radarPoint(i, 5.8)}
          <text
            x={lp.x}
            y={lp.y}
            text-anchor={i === 0 ? 'middle' : i < 3 ? 'start' : 'end'}
            dominant-baseline={i === 0 ? 'auto' : 'middle'}
            fill="#94a3b8"
            font-size="8"
            font-weight="600"
          >
            {label}
          </text>
        {/each}

        <!-- Scale labels (1-5 along top axis) -->
        {#each [1, 3, 5] as val}
          {@const sp = radarPoint(0, val)}
          <text x={sp.x + 6} y={sp.y + 2} fill="#475569" font-size="6">{val}</text>
        {/each}

        <!-- Brand name in chart -->
        <text x={RADAR_CX} y="218" text-anchor="middle" fill={activeBrand.color} font-size="10" font-weight="700">
          {activeBrand.name.toUpperCase()}
        </text>
      </svg>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Select a brand above to view specs and radar comparison \u2014 axes rated 1 (center) to 5 (edge)
  </figcaption>
</figure>
