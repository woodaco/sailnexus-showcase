<script lang="ts">
  /**
   * Keel Type Comparison Diagram
   *
   * Cross-section SVG showing five keel types: full keel, modified full,
   * fin keel, bulb keel, and centerboard/daggerboard. Toggle between
   * types to see hull profile, keel shape, rudder position, waterline,
   * and draft dimension with pros/cons labels.
   *
   * INTERACTIVE: Spider/radar chart comparing two keel types across
   * five performance axes, animated with GSAP.
   */

  import gsap from 'gsap';

  type KeelKey = 'full' | 'modified' | 'fin' | 'bulb' | 'centerboard' | 'bilge';

  interface KeelType {
    key: KeelKey;
    name: string;
    color: string;
    colorFaint: string;
    draft: string;
    pros: string[];
    cons: string[];
    desc: string;
    /** Performance 0-100 for spider chart */
    radar: { draft: number; stability: number; speed: number; shoalAccess: number; groundability: number };
  }

  const KEELS: KeelType[] = [
    {
      key: 'full',
      name: 'Full Keel',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      draft: '4-6 ft',
      pros: ['Directional stability', 'Grounding protection', 'Strong rudder mount'],
      cons: ['Slow to tack', 'More wetted surface', 'Less maneuverable'],
      desc: 'Runs most of the hull length. Rudder attached to trailing edge. Classic bluewater choice for tracking and stability.',
      radar: { draft: 50, stability: 85, speed: 35, shoalAccess: 40, groundability: 90 }
    },
    {
      key: 'modified',
      name: 'Modified Full',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      draft: '4-6 ft',
      pros: ['Good tracking', 'Skeg protects rudder', 'Less drag than full'],
      cons: ['More complex build', 'Moderate maneuverability'],
      desc: 'Cut-away forefoot with a separate skeg-hung rudder. Balances tracking and agility. Popular cruiser-racer choice.',
      radar: { draft: 50, stability: 75, speed: 55, shoalAccess: 40, groundability: 70 }
    },
    {
      key: 'fin',
      name: 'Fin Keel',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      draft: '5-8 ft',
      pros: ['Excellent upwind', 'Quick to tack', 'Low drag'],
      cons: ['Deep draft', 'Vulnerable spade rudder', 'Less grounding protection'],
      desc: 'Narrow, deep blade with a separate spade rudder. Maximum upwind efficiency and maneuverability. Standard on modern performance boats.',
      radar: { draft: 25, stability: 65, speed: 90, shoalAccess: 20, groundability: 15 }
    },
    {
      key: 'bulb',
      name: 'Bulb / Wing',
      color: '#a855f7',
      colorFaint: 'rgba(168,85,247,0.12)',
      draft: '6-9 ft',
      pros: ['Low center of gravity', 'Powerful righting moment', 'Good upwind'],
      cons: ['Very deep draft', 'Bulb catches debris', 'Expensive to build'],
      desc: 'Fin keel with a torpedo-shaped lead bulb at the bottom. Concentrates ballast low for maximum stability per pound of lead.',
      radar: { draft: 15, stability: 95, speed: 85, shoalAccess: 10, groundability: 10 }
    },
    {
      key: 'centerboard',
      name: 'Centerboard',
      color: '#f59e0b',
      colorFaint: 'rgba(245,158,11,0.12)',
      draft: '2-3 ft (up)',
      pros: ['Shallow draft when up', 'Beachable', 'Versatile cruising'],
      cons: ['Trunk takes cabin space', 'Mechanical complexity', 'Less stability'],
      desc: 'Retractable board inside the hull. Raises for shallow water; lowers for upwind performance. Ideal for gunkholing and shoal waters.',
      radar: { draft: 85, stability: 30, speed: 50, shoalAccess: 95, groundability: 80 }
    },
    {
      key: 'bilge',
      name: 'Bilge Keel',
      color: '#ec4899',
      colorFaint: 'rgba(236,72,153,0.12)',
      draft: '3-5 ft',
      pros: ['Sits upright on the bottom', 'Twin keels give stability', 'Moderate draft'],
      cons: ['More drag than fin', 'Slower upwind', 'Complex construction'],
      desc: 'Two smaller keels angled outward from the hull bottom. Boat stands upright when dried out. Popular in tidal waters like the UK.',
      radar: { draft: 65, stability: 60, speed: 40, shoalAccess: 75, groundability: 95 }
    }
  ];

  let activeKeel = $state<KeelKey>('full');
  let compareMode = $state(false);
  let compareA = $state<KeelKey>('fin');
  let compareB = $state<KeelKey>('full');
  let animKey = $state(0);

  const RADAR_AXES: { key: keyof KeelType['radar']; label: string }[] = [
    { key: 'draft', label: 'Shallow Draft' },
    { key: 'stability', label: 'Stability' },
    { key: 'speed', label: 'Speed' },
    { key: 'shoalAccess', label: 'Shoal Access' },
    { key: 'groundability', label: 'Groundability' },
  ];

  const BG = '#0c1425';
  const HULL = '#cbd5e1';
  const WATER_TOP = '#0c4a6e';

  function activeData(): KeelType {
    return KEELS.find(k => k.key === activeKeel)!;
  }

  function keelData(key: KeelKey): KeelType {
    return KEELS.find(k => k.key === key)!;
  }

  // Spider chart geometry
  const SPIDER_CX = 160;
  const SPIDER_CY = 140;
  const SPIDER_R = 110;
  const NUM_AXES = 5;

  function spiderPoint(axisIdx: number, value: number): { x: number; y: number } {
    const angle = (Math.PI * 2 * axisIdx) / NUM_AXES - Math.PI / 2;
    const r = (value / 100) * SPIDER_R;
    return {
      x: SPIDER_CX + r * Math.cos(angle),
      y: SPIDER_CY + r * Math.sin(angle)
    };
  }

  function spiderPath(data: KeelType['radar']): string {
    const keys: (keyof KeelType['radar'])[] = ['draft', 'stability', 'speed', 'shoalAccess', 'groundability'];
    return keys.map((k, i) => {
      const p = spiderPoint(i, data[k]);
      return `${i === 0 ? 'M' : 'L'} ${p.x} ${p.y}`;
    }).join(' ') + ' Z';
  }

  // GSAP animation for spider paths
  let spiderSvg: SVGSVGElement | undefined = $state();
  $effect(() => {
    const _a = compareA;
    const _b = compareB;
    const _k = animKey;
    if (spiderSvg) {
      const paths = spiderSvg.querySelectorAll('.spider-fill');
      gsap.fromTo(paths,
        { opacity: 0, scale: 0.3, transformOrigin: `${SPIDER_CX}px ${SPIDER_CY}px` },
        { opacity: 1, scale: 1, duration: 0.7, stagger: 0.15, ease: 'back.out(1.2)' }
      );
    }
  });
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Keel Type Comparison
  </h3>

  <!-- Mode toggle -->
  <div class="flex items-center gap-3 mb-4">
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {!compareMode
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => (compareMode = false)}
    >
      Explore Keels
    </button>
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {compareMode
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => { compareMode = true; animKey++; }}
    >
      Spider Chart
    </button>
  </div>

  {#if !compareMode}
    <!-- Toggle pills -->
    <div class="flex flex-wrap gap-2 mb-5">
      {#each KEELS as keel}
        <button type="button"
          class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeKeel === keel.key
            ? 'text-white shadow-md'
            : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
          style={activeKeel === keel.key ? `background: ${keel.color}; border-color: ${keel.color};` : ''}
          onclick={() => (activeKeel = keel.key)}
        >
          {keel.name}
        </button>
      {/each}
    </div>

    <div class="flex flex-col lg:flex-row gap-5">
      <!-- SVG cross-section view -->
      <svg viewBox="0 0 400 340" class="w-full max-w-[480px] mx-auto flex-shrink-0" role="img" aria-label="Cross-section diagram comparing keel types">
        <defs>
          <linearGradient id="keel-water" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color={WATER_TOP} stop-opacity="0.2" />
            <stop offset="100%" stop-color="#164e63" stop-opacity="0.5" />
          </linearGradient>
          <clipPath id="keel-water-clip">
            <rect x="0" y="110" width="400" height="230" />
          </clipPath>
        </defs>

        <!-- Background -->
        <rect width="400" height="340" rx="12" fill={BG} />

        <!-- Sky region (above waterline) -->
        <rect x="0" y="0" width="400" height="110" fill={BG} />

        <!-- Water region -->
        <rect x="0" y="110" width="400" height="230" fill="url(#keel-water)" />

        <!-- Waterline -->
        <line x1="20" y1="110" x2="380" y2="110" stroke="#38bdf8" stroke-width="1.5" stroke-dasharray="6 3" opacity="0.6" />
        <text x="385" y="113" fill="#38bdf8" font-size="8" font-weight="600" opacity="0.7">WL</text>

        <!-- Full Keel -->
        {#if activeKeel === 'full'}
          <path d="M100,110 Q95,90 120,75 L280,75 Q305,90 300,110 Z" fill={HULL} stroke="#94a3b8" stroke-width="1.2" />
          <path d="M160,75 L170,55 L230,55 L240,75" fill="#a8a29e" stroke="#94a3b8" stroke-width="0.8" />
          <path d="M115,112 L120,185 L125,195 L275,195 L280,185 L285,112" fill={activeData().color} fill-opacity="0.3" stroke={activeData().color} stroke-width="1.5" />
          <path d="M275,180 L278,210 L285,210 L282,180" fill={activeData().color} fill-opacity="0.5" stroke={activeData().color} stroke-width="1" />
          <line x1="330" y1="112" x2="330" y2="195" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="112" x2="335" y2="112" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="195" x2="335" y2="195" stroke={activeData().color} stroke-width="0.8" />
          <text x="340" y="158" fill={activeData().color} font-size="9" font-weight="600">{activeData().draft}</text>
          <text x="200" y="170" text-anchor="middle" fill={activeData().color} font-size="9" font-weight="600">Long keel</text>
          <text x="290" y="225" fill="#94a3b8" font-size="8">Keel-hung rudder</text>
        {/if}

        <!-- Modified Full Keel -->
        {#if activeKeel === 'modified'}
          <path d="M100,110 Q95,90 120,75 L280,75 Q305,90 300,110 Z" fill={HULL} stroke="#94a3b8" stroke-width="1.2" />
          <path d="M160,75 L170,55 L230,55 L240,75" fill="#a8a29e" stroke="#94a3b8" stroke-width="0.8" />
          <path d="M160,112 L165,180 L170,195 L250,195 L255,180 L260,112" fill={activeData().color} fill-opacity="0.3" stroke={activeData().color} stroke-width="1.5" />
          <path d="M280,112 L278,160 L286,160 L284,112" fill={activeData().color} fill-opacity="0.4" stroke={activeData().color} stroke-width="1" />
          <path d="M278,160 L276,200 L286,200 L286,160" fill={activeData().color} fill-opacity="0.25" stroke={activeData().color} stroke-width="1" />
          <line x1="330" y1="112" x2="330" y2="200" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="112" x2="335" y2="112" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="200" x2="335" y2="200" stroke={activeData().color} stroke-width="0.8" />
          <text x="340" y="160" fill={activeData().color} font-size="9" font-weight="600">{activeData().draft}</text>
          <text x="210" y="170" text-anchor="middle" fill={activeData().color} font-size="9" font-weight="600">Cut-away keel</text>
          <text x="282" y="220" text-anchor="middle" fill="#94a3b8" font-size="8">Skeg rudder</text>
          <path d="M130,112 Q140,130 160,112" fill="none" stroke={activeData().color} stroke-width="0.8" stroke-dasharray="2 2" opacity="0.5" />
          <text x="130" y="140" fill={activeData().color} font-size="7" opacity="0.7">cutaway</text>
        {/if}

        <!-- Fin Keel -->
        {#if activeKeel === 'fin'}
          <path d="M100,110 Q95,90 120,75 L280,75 Q305,90 300,110 Z" fill={HULL} stroke="#94a3b8" stroke-width="1.2" />
          <path d="M160,75 L170,55 L230,55 L240,75" fill="#a8a29e" stroke="#94a3b8" stroke-width="0.8" />
          <path d="M185,112 L182,240 L218,240 L215,112" fill={activeData().color} fill-opacity="0.3" stroke={activeData().color} stroke-width="1.5" />
          <path d="M280,112 L277,200 L287,200 L284,112" fill={activeData().color} fill-opacity="0.25" stroke={activeData().color} stroke-width="1" />
          <line x1="330" y1="112" x2="330" y2="240" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="112" x2="335" y2="112" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="240" x2="335" y2="240" stroke={activeData().color} stroke-width="0.8" />
          <text x="340" y="180" fill={activeData().color} font-size="9" font-weight="600">{activeData().draft}</text>
          <text x="200" y="190" text-anchor="middle" fill={activeData().color} font-size="9" font-weight="600">Fin keel</text>
          <text x="282" y="215" text-anchor="middle" fill="#94a3b8" font-size="8">Spade rudder</text>
        {/if}

        <!-- Bulb Keel -->
        {#if activeKeel === 'bulb'}
          <path d="M100,110 Q95,90 120,75 L280,75 Q305,90 300,110 Z" fill={HULL} stroke="#94a3b8" stroke-width="1.2" />
          <path d="M160,75 L170,55 L230,55 L240,75" fill="#a8a29e" stroke="#94a3b8" stroke-width="0.8" />
          <path d="M188,112 L186,230 L214,230 L212,112" fill={activeData().color} fill-opacity="0.25" stroke={activeData().color} stroke-width="1.5" />
          <ellipse cx="200" cy="240" rx="25" ry="10" fill={activeData().color} fill-opacity="0.4" stroke={activeData().color} stroke-width="1.5" />
          <path d="M280,112 L277,200 L287,200 L284,112" fill={activeData().color} fill-opacity="0.25" stroke={activeData().color} stroke-width="1" />
          <line x1="340" y1="112" x2="340" y2="250" stroke={activeData().color} stroke-width="0.8" />
          <line x1="335" y1="112" x2="345" y2="112" stroke={activeData().color} stroke-width="0.8" />
          <line x1="335" y1="250" x2="345" y2="250" stroke={activeData().color} stroke-width="0.8" />
          <text x="350" y="185" fill={activeData().color} font-size="9" font-weight="600">{activeData().draft}</text>
          <text x="200" y="180" text-anchor="middle" fill={activeData().color} font-size="9" font-weight="600">Fin</text>
          <text x="200" y="265" text-anchor="middle" fill={activeData().color} font-size="9" font-weight="600">Lead bulb</text>
          <text x="282" y="215" text-anchor="middle" fill="#94a3b8" font-size="8">Spade rudder</text>
        {/if}

        <!-- Centerboard / Daggerboard -->
        {#if activeKeel === 'centerboard'}
          <path d="M100,110 Q95,90 120,75 L280,75 Q305,90 300,110 Z" fill={HULL} stroke="#94a3b8" stroke-width="1.2" />
          <path d="M160,75 L170,55 L230,55 L240,75" fill="#a8a29e" stroke="#94a3b8" stroke-width="0.8" />
          <rect x="185" y="88" width="30" height="24" rx="2" fill="none" stroke="#94a3b8" stroke-width="0.8" stroke-dasharray="2 2" opacity="0.5" />
          <text x="200" y="100" text-anchor="middle" fill="#94a3b8" font-size="6" opacity="0.6">trunk</text>
          <path d="M195,112 L192,210 L208,210 L205,112" fill={activeData().color} fill-opacity="0.25" stroke={activeData().color} stroke-width="1.5" stroke-dasharray="4 2" />
          <path d="M195,88 L195,112 L205,112 L205,88" fill={activeData().color} fill-opacity="0.1" stroke={activeData().color} stroke-width="0.8" stroke-dasharray="2 2" />
          <line x1="215" y1="180" x2="215" y2="130" stroke={activeData().color} stroke-width="1" />
          <polygon points="212,132 215,122 218,132" fill={activeData().color} />
          <text x="222" y="155" fill={activeData().color} font-size="7" font-weight="600">retracts</text>
          <path d="M280,112 L278,175 L286,175 L284,112" fill={activeData().color} fill-opacity="0.25" stroke={activeData().color} stroke-width="1" />
          <line x1="330" y1="112" x2="330" y2="210" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="112" x2="335" y2="112" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="210" x2="335" y2="210" stroke={activeData().color} stroke-width="0.8" />
          <text x="340" y="155" fill={activeData().color} font-size="8" font-weight="600">down</text>
          <text x="340" y="165" fill={activeData().color} font-size="8">{activeData().draft}</text>
          <text x="340" y="175" fill="#94a3b8" font-size="7">(board up)</text>
          <text x="200" y="230" text-anchor="middle" fill={activeData().color} font-size="9" font-weight="600">Centerboard</text>
        {/if}

        <!-- Bilge Keel -->
        {#if activeKeel === 'bilge'}
          <path d="M100,110 Q95,90 120,75 L280,75 Q305,90 300,110 Z" fill={HULL} stroke="#94a3b8" stroke-width="1.2" />
          <path d="M160,75 L170,55 L230,55 L240,75" fill="#a8a29e" stroke="#94a3b8" stroke-width="0.8" />
          <!-- Twin keels angled outward -->
          <path d="M165,112 L148,210 L162,210 L175,112" fill={activeData().color} fill-opacity="0.3" stroke={activeData().color} stroke-width="1.5" />
          <path d="M225,112 L238,210 L252,210 L235,112" fill={activeData().color} fill-opacity="0.3" stroke={activeData().color} stroke-width="1.5" />
          <!-- Rudder -->
          <path d="M280,112 L277,190 L287,190 L284,112" fill={activeData().color} fill-opacity="0.25" stroke={activeData().color} stroke-width="1" />
          <!-- Draft -->
          <line x1="330" y1="112" x2="330" y2="210" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="112" x2="335" y2="112" stroke={activeData().color} stroke-width="0.8" />
          <line x1="325" y1="210" x2="335" y2="210" stroke={activeData().color} stroke-width="0.8" />
          <text x="340" y="165" fill={activeData().color} font-size="9" font-weight="600">{activeData().draft}</text>
          <text x="155" y="225" text-anchor="middle" fill={activeData().color} font-size="8" font-weight="600">Port keel</text>
          <text x="245" y="225" text-anchor="middle" fill={activeData().color} font-size="8" font-weight="600">Stbd keel</text>
          <!-- Standing upright indicator -->
          <line x1="148" y1="212" x2="252" y2="212" stroke="#94a3b8" stroke-width="1" stroke-dasharray="3 2" opacity="0.5" />
          <text x="200" y="240" text-anchor="middle" fill="#94a3b8" font-size="7">Stands upright on bottom</text>
        {/if}
      </svg>

      <!-- Detail panel -->
      <div class="flex-1 min-w-[200px]">
        {#each KEELS as keel}
          {#if activeKeel === keel.key}
            <div class="p-4 rounded-xl border transition-all duration-200" style="border-color: {keel.color}; background: {keel.colorFaint};">
              <h4 class="text-base font-bold text-neutral-900 dark:text-white flex items-center gap-2">
                <span class="w-3 h-3 rounded-full" style="background: {keel.color};"></span>
                {keel.name}
              </h4>
              <p class="text-sm text-neutral-600 dark:text-neutral-300 mt-2 leading-relaxed">{keel.desc}</p>

              <div class="mt-3 flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
                <span class="font-semibold" style="color: {keel.color};">Draft:</span>
                {keel.draft}
              </div>

              <div class="grid grid-cols-2 gap-3 mt-3">
                <div>
                  <h5 class="text-xs font-semibold text-emerald-500 mb-1">Pros</h5>
                  <ul class="space-y-0.5">
                    {#each keel.pros as pro}
                      <li class="text-xs text-neutral-500 dark:text-neutral-400 flex items-start gap-1">
                        <span class="text-emerald-400 mt-0.5">+</span>
                        {pro}
                      </li>
                    {/each}
                  </ul>
                </div>
                <div>
                  <h5 class="text-xs font-semibold text-coral-500 mb-1">Cons</h5>
                  <ul class="space-y-0.5">
                    {#each keel.cons as con}
                      <li class="text-xs text-neutral-500 dark:text-neutral-400 flex items-start gap-1">
                        <span class="text-coral-400 mt-0.5">-</span>
                        {con}
                      </li>
                    {/each}
                  </ul>
                </div>
              </div>
            </div>
          {/if}
        {/each}
      </div>
    </div>
  {:else}
    <!-- Spider chart comparison mode -->
    <div class="grid grid-cols-1 md:grid-cols-2 gap-4 mb-5">
      <label class="block">
        <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1.5 block">Keel A</span>
        <div class="flex flex-wrap gap-1.5">
          {#each KEELS as keel}
            <button type="button"
              class="px-2.5 py-1 rounded-full text-[10px] font-semibold transition-all duration-200 border {compareA === keel.key
                ? 'text-white shadow-md'
                : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
              style={compareA === keel.key ? `background: ${keel.color}; border-color: ${keel.color};` : ''}
              onclick={() => { compareA = keel.key; animKey++; }}
            >
              {keel.name}
            </button>
          {/each}
        </div>
      </label>
      <label class="block">
        <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1.5 block">Keel B</span>
        <div class="flex flex-wrap gap-1.5">
          {#each KEELS as keel}
            <button type="button"
              class="px-2.5 py-1 rounded-full text-[10px] font-semibold transition-all duration-200 border {compareB === keel.key
                ? 'text-white shadow-md'
                : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
              style={compareB === keel.key ? `background: ${keel.color}; border-color: ${keel.color};` : ''}
              onclick={() => { compareB = keel.key; animKey++; }}
            >
              {keel.name}
            </button>
          {/each}
        </div>
      </label>
    </div>

    <div class="flex flex-col lg:flex-row gap-5">
      <!-- Spider chart SVG -->
      <svg bind:this={spiderSvg} viewBox="0 0 320 290" class="w-full max-w-[400px] mx-auto flex-shrink-0" role="img" aria-label="Spider chart comparing two keel types across five performance axes">
        <rect width="320" height="290" rx="12" fill={BG} />

        <!-- Grid rings -->
        {#each [20, 40, 60, 80, 100] as ring}
          <polygon
            points={Array.from({ length: NUM_AXES }, (_, i) => {
              const p = spiderPoint(i, ring);
              return `${p.x},${p.y}`;
            }).join(' ')}
            fill="none"
            stroke="#1e3a5f"
            stroke-width="0.6"
            opacity="0.6"
          />
        {/each}

        <!-- Axis lines -->
        {#each RADAR_AXES as axis, i}
          {@const p = spiderPoint(i, 100)}
          <line x1={SPIDER_CX} y1={SPIDER_CY} x2={p.x} y2={p.y} stroke="#1e3a5f" stroke-width="0.6" opacity="0.6" />
          <!-- Axis labels -->
          {@const lp = spiderPoint(i, 120)}
          <text
            x={lp.x}
            y={lp.y}
            text-anchor="middle"
            dominant-baseline="central"
            fill="#94a3b8"
            font-size="8"
            font-weight="600"
          >{axis.label}</text>
        {/each}

        <!-- Keel A polygon -->
        <path
          class="spider-fill"
          d={spiderPath(keelData(compareA).radar)}
          fill={keelData(compareA).color}
          fill-opacity="0.2"
          stroke={keelData(compareA).color}
          stroke-width="2"
        />
        <!-- Keel A dots -->
        {#each RADAR_AXES as axis, i}
          {@const p = spiderPoint(i, keelData(compareA).radar[axis.key])}
          <circle cx={p.x} cy={p.y} r="3" fill={keelData(compareA).color} />
        {/each}

        <!-- Keel B polygon -->
        <path
          class="spider-fill"
          d={spiderPath(keelData(compareB).radar)}
          fill={keelData(compareB).color}
          fill-opacity="0.15"
          stroke={keelData(compareB).color}
          stroke-width="2"
          stroke-dasharray="4 2"
        />
        <!-- Keel B dots -->
        {#each RADAR_AXES as axis, i}
          {@const p = spiderPoint(i, keelData(compareB).radar[axis.key])}
          <circle cx={p.x} cy={p.y} r="3" fill={keelData(compareB).color} />
        {/each}

        <!-- Legend -->
        <line x1="20" y1="275" x2="40" y2="275" stroke={keelData(compareA).color} stroke-width="2.5" />
        <text x="46" y="278" fill={keelData(compareA).color} font-size="9" font-weight="600">{keelData(compareA).name}</text>
        <line x1="160" y1="275" x2="180" y2="275" stroke={keelData(compareB).color} stroke-width="2.5" stroke-dasharray="4 2" />
        <text x="186" y="278" fill={keelData(compareB).color} font-size="9" font-weight="600">{keelData(compareB).name}</text>
      </svg>

      <!-- Score comparison panel -->
      <div class="flex-1 min-w-[200px] space-y-2">
        {#each RADAR_AXES as axis}
          {@const valA = keelData(compareA).radar[axis.key]}
          {@const valB = keelData(compareB).radar[axis.key]}
          {@const winner = valA > valB ? compareA : (valB > valA ? compareB : null)}
          <div class="p-2 rounded-lg bg-neutral-50 dark:bg-neutral-900">
            <div class="text-[10px] font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">{axis.label}</div>
            <div class="flex items-center gap-2 text-xs">
              <span class="font-bold" style="color: {keelData(compareA).color};">{valA}</span>
              <span class="text-neutral-400">vs</span>
              <span class="font-bold" style="color: {keelData(compareB).color};">{valB}</span>
              {#if winner}
                <span class="ml-auto text-[10px] font-bold" style="color: {keelData(winner).color};">{keelData(winner).name} wins</span>
              {:else}
                <span class="ml-auto text-[10px] text-neutral-400">Tied</span>
              {/if}
            </div>
          </div>
        {/each}
      </div>
    </div>
  {/if}

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Six keel configurations — explore cross-sections or compare on the spider chart
  </figcaption>
</figure>
