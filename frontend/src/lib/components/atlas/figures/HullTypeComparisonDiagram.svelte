<script lang="ts">
  /**
   * Hull Type Comparison Diagram
   *
   * Front-view cross-section showing monohull, catamaran, and trimaran.
   * Toggle between types to see stability vectors, waterline beam,
   * draft comparison, and heel angle behavior under sail.
   *
   * INTERACTIVE: Side-by-side comparison mode with performance bar charts
   * animated via GSAP for speed, stability, comfort, draft, and cost.
   */

  import gsap from 'gsap';

  type HullKey = 'monohull' | 'catamaran' | 'trimaran';

  interface HullType {
    key: HullKey;
    name: string;
    color: string;
    colorFaint: string;
    desc: string;
    stats: { label: string; value: string }[];
    performance: {
      speed: number;
      stability: number;
      comfort: number;
      draft: number;
      cost: number;
    };
  }

  const HULLS: HullType[] = [
    {
      key: 'monohull',
      name: 'Monohull',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      desc: 'Single hull with a ballast keel providing righting moment. Heels under sail — the deeper the keel and heavier the ballast, the stronger the self-righting force. The classic sailboat form.',
      stats: [
        { label: 'Beam', value: '10-14 ft' },
        { label: 'Draft', value: '4-8 ft' },
        { label: 'Stability', value: 'Ballast righting moment' },
        { label: 'Heel angle', value: '15-25 deg typical' }
      ],
      performance: { speed: 45, stability: 55, comfort: 50, draft: 70, cost: 35 }
    },
    {
      key: 'catamaran',
      name: 'Catamaran',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      desc: 'Two identical hulls connected by a bridge deck. Stability comes from wide beam rather than ballast — sails flat with minimal heel. Large deck space and shallow draft, but wider turning radius.',
      stats: [
        { label: 'Beam', value: '20-30 ft' },
        { label: 'Draft', value: '2-4 ft' },
        { label: 'Stability', value: 'Form (beam) stability' },
        { label: 'Heel angle', value: '3-5 deg typical' }
      ],
      performance: { speed: 75, stability: 85, comfort: 80, draft: 30, cost: 75 }
    },
    {
      key: 'trimaran',
      name: 'Trimaran',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      desc: 'Center hull (main hull) with two smaller outrigger amas on beams. Combines monohull-like narrow center hull speed with multihull stability. Light, fast, but complex structure.',
      stats: [
        { label: 'Beam', value: '24-36 ft' },
        { label: 'Draft', value: '2-6 ft' },
        { label: 'Stability', value: 'Ama buoyancy + beam' },
        { label: 'Heel angle', value: '5-10 deg typical' }
      ],
      performance: { speed: 90, stability: 70, comfort: 60, draft: 40, cost: 85 }
    }
  ];

  let activeHull = $state<HullKey>('monohull');

  // Comparison mode
  let compareMode = $state(false);
  let compareA = $state<HullKey>('monohull');
  let compareB = $state<HullKey>('catamaran');

  const PERF_METRICS: { key: keyof HullType['performance']; label: string; unit: string }[] = [
    { key: 'speed', label: 'Speed Potential', unit: '' },
    { key: 'stability', label: 'Stability', unit: '' },
    { key: 'comfort', label: 'Comfort', unit: '' },
    { key: 'draft', label: 'Draft Depth', unit: '' },
    { key: 'cost', label: 'Cost', unit: '' },
  ];

  function hullData(key: HullKey): HullType {
    return HULLS.find(h => h.key === key)!;
  }

  // GSAP animation for bars
  let barContainer: HTMLDivElement | undefined = $state();
  let animKey = $state(0);

  $effect(() => {
    // Track reactive deps
    const _a = compareA;
    const _b = compareB;
    const _mode = compareMode;
    const _k = animKey;
    if (barContainer) {
      const bars = barContainer.querySelectorAll('.perf-bar-fill');
      gsap.fromTo(bars, { scaleX: 0 }, { scaleX: 1, duration: 0.6, stagger: 0.05, ease: 'power2.out', transformOrigin: 'left center' });
    }
  });

  function setCompareA(key: HullKey) {
    compareA = key;
    animKey++;
  }

  function setCompareB(key: HullKey) {
    compareB = key;
    animKey++;
  }

  const BG = '#0c1425';
  const HULL_FILL = '#cbd5e1';
  const WATER_COLOR = '#0c4a6e';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Hull Type Comparison — Front View
  </h3>

  <!-- Mode toggle -->
  <div class="flex items-center gap-3 mb-4">
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {!compareMode
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => (compareMode = false)}
    >
      Explore
    </button>
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {compareMode
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => { compareMode = true; animKey++; }}
    >
      Compare Performance
    </button>
  </div>

  {#if !compareMode}
    <!-- Toggle pills -->
    <div class="flex flex-wrap gap-2 mb-5">
      {#each HULLS as hull}
        <button type="button"
          class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeHull === hull.key
            ? 'text-white shadow-md'
            : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
          style={activeHull === hull.key ? `background: ${hull.color}; border-color: ${hull.color};` : ''}
          onclick={() => (activeHull = hull.key)}
        >
          {hull.name}
        </button>
      {/each}
    </div>

    <div class="flex flex-col lg:flex-row gap-5">
      <!-- SVG front-view cross-section -->
      <svg viewBox="0 0 440 320" class="w-full max-w-[500px] mx-auto flex-shrink-0" role="img" aria-label="Front-view cross-section comparison of monohull, catamaran, and trimaran hull types">
        <defs>
          <linearGradient id="hull-water" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color={WATER_COLOR} stop-opacity="0.25" />
            <stop offset="100%" stop-color="#164e63" stop-opacity="0.5" />
          </linearGradient>
          <marker id="hull-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
            <polygon points="0 0, 8 3, 0 6" fill="#94a3b8" />
          </marker>
          <marker id="hull-arrow-color" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
            <polygon points="0 0, 8 3, 0 6" fill="#f59e0b" />
          </marker>
        </defs>

        <!-- Background -->
        <rect width="440" height="320" rx="12" fill={BG} />

        <!-- Water -->
        <rect x="0" y="140" width="440" height="180" fill="url(#hull-water)" />
        <!-- Waterline -->
        <line x1="20" y1="140" x2="420" y2="140" stroke="#38bdf8" stroke-width="1" stroke-dasharray="6 3" opacity="0.5" />
        <text x="425" y="143" fill="#38bdf8" font-size="7" opacity="0.6">WL</text>

        <!-- Monohull -->
        {#if activeHull === 'monohull'}
          {@const hx = 220}
          <!-- Hull (front cross-section, slightly heeled to show concept) -->
          <g transform="rotate(-18, {hx}, 140)">
            <!-- Hull shape -->
            <path d="M{hx-35},140 Q{hx-38},155 {hx-15},195 L{hx+15},195 Q{hx+38},155 {hx+35},140 Z" fill={HULL_FILL} stroke="#94a3b8" stroke-width="1.2" />
            <!-- Keel -->
            <path d="M{hx-8},195 L{hx-5},260 L{hx+5},260 L{hx+8},195" fill="#94a3b8" stroke="#78716c" stroke-width="1" />
            <!-- Ballast bulb at bottom -->
            <ellipse cx={hx} cy="265" rx="12" ry="6" fill="#78716c" stroke="#64748b" stroke-width="0.8" />
            <!-- Deck -->
            <line x1={hx-35} y1="140" x2={hx+35} y2="140" stroke="#e2e8f0" stroke-width="1.5" />
            <!-- Mast -->
            <line x1={hx} y1="140" x2={hx} y2="40" stroke="#94a3b8" stroke-width="2" />
            <!-- Sail (simplified triangle) -->
            <path d="M{hx+2},45 L{hx+55},130 L{hx+2},135 Z" fill={HULLS[0].color} fill-opacity="0.15" stroke={HULLS[0].color} stroke-width="1" />
          </g>

          <!-- Righting moment arrow (upward from ballast) -->
          <line x1="195" y1="275" x2="195" y2="235" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#hull-arrow-color)" />
          <text x="160" y="285" fill="#f59e0b" font-size="8" font-weight="600">Righting moment</text>

          <!-- Heel angle indicator -->
          <path d="M{hx},140 A60,60 0 0,0 {hx-18},80" fill="none" stroke={HULLS[0].color} stroke-width="1" stroke-dasharray="2 2" />
          <text x={hx-45} y="105" fill={HULLS[0].color} font-size="8" font-weight="600">~18 deg heel</text>

          <!-- Wind arrow -->
          <line x1="350" y1="80" x2="290" y2="80" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#hull-arrow)" />
          <text x="355" y="83" fill="#94a3b8" font-size="8">Wind</text>

          <!-- Beam dimension -->
          <line x1="170" y1="300" x2="270" y2="300" stroke="#64748b" stroke-width="0.8" />
          <line x1="170" y1="296" x2="170" y2="304" stroke="#64748b" stroke-width="0.8" />
          <line x1="270" y1="296" x2="270" y2="304" stroke="#64748b" stroke-width="0.8" />
          <text x="220" y="312" text-anchor="middle" fill="#94a3b8" font-size="8">Beam: 10-14 ft</text>
        {/if}

        <!-- Catamaran -->
        {#if activeHull === 'catamaran'}
          {@const spacing = 90}
          {@const lx = 220 - spacing / 2}
          {@const rx = 220 + spacing / 2}

          <!-- Left hull -->
          <path d="M{lx-18},140 Q{lx-20},160 {lx-8},200 L{lx+8},200 Q{lx+20},160 {lx+18},140 Z" fill={HULL_FILL} stroke="#94a3b8" stroke-width="1.2" />
          <!-- Right hull -->
          <path d="M{rx-18},140 Q{rx-20},160 {rx-8},200 L{rx+8},200 Q{rx+20},160 {rx+18},140 Z" fill={HULL_FILL} stroke="#94a3b8" stroke-width="1.2" />

          <!-- Bridge deck -->
          <rect x={lx+18} y="125" width={spacing - 36} height="15" rx="2" fill="#a8a29e" stroke="#94a3b8" stroke-width="0.8" />
          <!-- Cross beams -->
          <line x1={lx+10} y1="140" x2={rx-10} y2="140" stroke="#94a3b8" stroke-width="2" />
          <line x1={lx+10} y1="130" x2={rx-10} y2="130" stroke="#94a3b8" stroke-width="1" />

          <!-- Mast -->
          <line x1="220" y1="125" x2="220" y2="40" stroke="#94a3b8" stroke-width="2" />
          <!-- Sail -->
          <path d="M222,45 L275,120 L222,122 Z" fill={HULLS[1].color} fill-opacity="0.15" stroke={HULLS[1].color} stroke-width="1" />

          <!-- Stability arrows (downward on each hull — form stability) -->
          <line x1={lx} y1="210" x2={lx} y2="240" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#hull-arrow-color)" />
          <line x1={rx} y1="210" x2={rx} y2="240" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#hull-arrow-color)" />
          <text x="220" y="260" text-anchor="middle" fill="#f59e0b" font-size="8" font-weight="600">Beam stability</text>

          <!-- No-heel indicator -->
          <text x="220" y="95" text-anchor="middle" fill={HULLS[1].color} font-size="8" font-weight="600">Sails flat (3-5 deg)</text>

          <!-- Wind arrow -->
          <line x1="380" y1="80" x2="310" y2="80" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#hull-arrow)" />
          <text x="385" y="83" fill="#94a3b8" font-size="8">Wind</text>

          <!-- Beam dimension -->
          <line x1={lx-20} y1="300" x2={rx+20} y2="300" stroke="#64748b" stroke-width="0.8" />
          <line x1={lx-20} y1="296" x2={lx-20} y2="304" stroke="#64748b" stroke-width="0.8" />
          <line x1={rx+20} y1="296" x2={rx+20} y2="304" stroke="#64748b" stroke-width="0.8" />
          <text x="220" y="312" text-anchor="middle" fill="#94a3b8" font-size="8">Beam: 20-30 ft</text>
        {/if}

        <!-- Trimaran -->
        {#if activeHull === 'trimaran'}
          {@const mc = 220}
          {@const amaL = 130}
          {@const amaR = 310}

          <!-- Center hull (main, deeper) -->
          <path d="M{mc-22},140 Q{mc-25},165 {mc-10},220 L{mc+10},220 Q{mc+25},165 {mc+22},140 Z" fill={HULL_FILL} stroke="#94a3b8" stroke-width="1.2" />

          <!-- Left ama (outrigger) -->
          <path d="M{amaL-12},140 Q{amaL-14},155 {amaL-5},180 L{amaL+5},180 Q{amaL+14},155 {amaL+12},140 Z" fill={HULL_FILL} fill-opacity="0.7" stroke="#94a3b8" stroke-width="1" />
          <!-- Right ama -->
          <path d="M{amaR-12},140 Q{amaR-14},155 {amaR-5},180 L{amaR+5},180 Q{amaR+14},155 {amaR+12},140 Z" fill={HULL_FILL} fill-opacity="0.7" stroke="#94a3b8" stroke-width="1" />

          <!-- Cross beams -->
          <line x1={amaL+12} y1="135" x2={mc-22} y2="135" stroke="#94a3b8" stroke-width="2" />
          <line x1={mc+22} y1="135" x2={amaR-12} y2="135" stroke="#94a3b8" stroke-width="2" />

          <!-- Mast -->
          <line x1={mc} y1="135" x2={mc} y2="40" stroke="#94a3b8" stroke-width="2" />
          <!-- Sail -->
          <path d="M{mc+2},45 L{mc+50},125 L{mc+2},128 Z" fill={HULLS[2].color} fill-opacity="0.15" stroke={HULLS[2].color} stroke-width="1" />

          <!-- Ama buoyancy arrows -->
          <line x1={amaL} y1="190" x2={amaL} y2="215" stroke="#f59e0b" stroke-width="1.2" marker-end="url(#hull-arrow-color)" />
          <line x1={amaR} y1="190" x2={amaR} y2="215" stroke="#f59e0b" stroke-width="1.2" marker-end="url(#hull-arrow-color)" />
          <text x={amaL} y="228" text-anchor="middle" fill="#f59e0b" font-size="7">ama</text>
          <text x={amaR} y="228" text-anchor="middle" fill="#f59e0b" font-size="7">ama</text>
          <text x={mc} y="260" text-anchor="middle" fill="#f59e0b" font-size="8" font-weight="600">Ama + beam stability</text>

          <!-- Heel indicator -->
          <text x={mc} y="95" text-anchor="middle" fill={HULLS[2].color} font-size="8" font-weight="600">Low heel (5-10 deg)</text>

          <!-- Wind arrow -->
          <line x1="390" y1="80" x2="320" y2="80" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#hull-arrow)" />
          <text x="395" y="83" fill="#94a3b8" font-size="8">Wind</text>

          <!-- Beam dimension -->
          <line x1={amaL-15} y1="300" x2={amaR+15} y2="300" stroke="#64748b" stroke-width="0.8" />
          <line x1={amaL-15} y1="296" x2={amaL-15} y2="304" stroke="#64748b" stroke-width="0.8" />
          <line x1={amaR+15} y1="296" x2={amaR+15} y2="304" stroke="#64748b" stroke-width="0.8" />
          <text x="220" y="312" text-anchor="middle" fill="#94a3b8" font-size="8">Beam: 24-36 ft</text>
        {/if}
      </svg>

      <!-- Detail panel -->
      <div class="flex-1 min-w-[200px]">
        {#each HULLS as hull}
          {#if activeHull === hull.key}
            <div class="p-4 rounded-xl border transition-all duration-200" style="border-color: {hull.color}; background: {hull.colorFaint};">
              <h4 class="text-base font-bold text-neutral-900 dark:text-white flex items-center gap-2">
                <span class="w-3 h-3 rounded-full" style="background: {hull.color};"></span>
                {hull.name}
              </h4>
              <p class="text-sm text-neutral-600 dark:text-neutral-300 mt-2 leading-relaxed">{hull.desc}</p>

              <div class="mt-3 space-y-1.5">
                {#each hull.stats as stat}
                  <div class="flex items-center gap-2 text-xs">
                    <span class="font-semibold text-neutral-500 dark:text-neutral-400 w-16">{stat.label}</span>
                    <span class="text-neutral-700 dark:text-neutral-300">{stat.value}</span>
                  </div>
                {/each}
              </div>
            </div>
          {/if}
        {/each}
      </div>
    </div>
  {:else}
    <!-- Comparison mode -->
    <div class="grid grid-cols-1 md:grid-cols-2 gap-4 mb-5">
      <label class="block">
        <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1.5 block">Hull A</span>
        <div class="flex gap-2">
          {#each HULLS as hull}
            <button type="button"
              class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {compareA === hull.key
                ? 'text-white shadow-md'
                : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
              style={compareA === hull.key ? `background: ${hull.color}; border-color: ${hull.color};` : ''}
              onclick={() => setCompareA(hull.key)}
            >
              {hull.name}
            </button>
          {/each}
        </div>
      </label>
      <label class="block">
        <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1.5 block">Hull B</span>
        <div class="flex gap-2">
          {#each HULLS as hull}
            <button type="button"
              class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {compareB === hull.key
                ? 'text-white shadow-md'
                : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
              style={compareB === hull.key ? `background: ${hull.color}; border-color: ${hull.color};` : ''}
              onclick={() => setCompareB(hull.key)}
            >
              {hull.name}
            </button>
          {/each}
        </div>
      </label>
    </div>

    <!-- Performance bar chart comparison -->
    <div bind:this={barContainer} class="space-y-4">
      {#each PERF_METRICS as metric}
        {@const valA = hullData(compareA).performance[metric.key]}
        {@const valB = hullData(compareB).performance[metric.key]}
        <div>
          <div class="text-xs font-semibold text-neutral-600 dark:text-neutral-300 mb-1.5">{metric.label}</div>
          <div class="space-y-1">
            <!-- Hull A bar -->
            <div class="flex items-center gap-2">
              <span class="text-[10px] font-semibold w-20 text-right shrink-0" style="color: {hullData(compareA).color};">{hullData(compareA).name}</span>
              <div class="flex-1 h-5 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
                <div
                  class="perf-bar-fill h-full rounded-full flex items-center justify-end pr-2"
                  style="width: {valA}%; background: {hullData(compareA).color};"
                >
                  <span class="text-[9px] font-bold text-white">{valA}%</span>
                </div>
              </div>
            </div>
            <!-- Hull B bar -->
            <div class="flex items-center gap-2">
              <span class="text-[10px] font-semibold w-20 text-right shrink-0" style="color: {hullData(compareB).color};">{hullData(compareB).name}</span>
              <div class="flex-1 h-5 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
                <div
                  class="perf-bar-fill h-full rounded-full flex items-center justify-end pr-2"
                  style="width: {valB}%; background: {hullData(compareB).color};"
                >
                  <span class="text-[9px] font-bold text-white">{valB}%</span>
                </div>
              </div>
            </div>
          </div>
        </div>
      {/each}

      <!-- Winner summary -->
      {#if true}
      {@const dataA = hullData(compareA)}
      {@const dataB = hullData(compareB)}
      {@const winsA = PERF_METRICS.filter(m => dataA.performance[m.key] > dataB.performance[m.key]).length}
      {@const winsB = PERF_METRICS.filter(m => dataB.performance[m.key] > dataA.performance[m.key]).length}
      <div class="flex items-center justify-center gap-4 pt-3 border-t border-neutral-200 dark:border-neutral-800">
        <div class="text-center">
          <div class="text-2xl font-bold" style="color: {dataA.color};">{winsA}</div>
          <div class="text-[10px] text-neutral-500">{dataA.name} wins</div>
        </div>
        <div class="text-neutral-500 text-xs">vs</div>
        <div class="text-center">
          <div class="text-2xl font-bold" style="color: {dataB.color};">{winsB}</div>
          <div class="text-[10px] text-neutral-500">{dataB.name} wins</div>
        </div>
      </div>
      {/if}
    </div>
  {/if}

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Front-view cross-sections showing stability mechanisms — select a hull type to compare, or use Compare Performance mode
  </figcaption>
</figure>
