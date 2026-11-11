<script lang="ts">
  /**
   * Rig Type Comparison Diagram
   *
   * Side-by-side SVG showing five common sailboat rig configurations:
   * Sloop, Cutter, Ketch, Yawl, and Schooner. Toggle buttons highlight
   * one at a time with labels, key stats, and color coding.
   *
   * INTERACTIVE: Comparison mode with wind condition slider showing
   * which rig type excels at each wind strength.
   */

  import gsap from 'gsap';

  type RigKey = 'sloop' | 'cutter' | 'ketch' | 'yawl' | 'schooner';

  interface RigType {
    key: RigKey;
    name: string;
    color: string;
    colorFaint: string;
    desc: string;
    stats: string[];
    /** Performance ratings 0-100 at each wind condition */
    windPerf: { light: number; moderate: number; heavy: number; storm: number };
    windNotes: { light: string; moderate: string; heavy: string; storm: string };
  }

  const RIGS: RigType[] = [
    {
      key: 'sloop',
      name: 'Sloop',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.15)',
      desc: 'One mast, one headsail. The most common modern rig — simple, efficient upwind, easy to handle shorthanded.',
      stats: ['1 mast', '1 headsail', 'Best upwind', 'Simple rigging'],
      windPerf: { light: 70, moderate: 95, heavy: 60, storm: 40 },
      windNotes: {
        light: 'Adequate with a large genoa, but limited sail options',
        moderate: 'Optimal range — efficient rig with great upwind ability',
        heavy: 'Single headsail makes reefing coarser, harder to depower',
        storm: 'Limited options — storm jib only, large main must be deeply reefed'
      }
    },
    {
      key: 'cutter',
      name: 'Cutter',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.15)',
      desc: 'One mast set further aft, two headsails (staysail + yankee jib). Versatile sail plan for offshore cruising.',
      stats: ['1 mast (aft)', '2 headsails', 'Versatile offshore', 'Inner forestay'],
      windPerf: { light: 55, moderate: 80, heavy: 90, storm: 85 },
      windNotes: {
        light: 'Two headsails add weight; less efficient in light air',
        moderate: 'Good performance with full sail plan — versatile',
        heavy: 'Excels — drop the yankee, sail under staysail alone',
        storm: 'Strong choice — staysail is perfectly sized for heavy weather'
      }
    },
    {
      key: 'ketch',
      name: 'Ketch',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.15)',
      desc: 'Two masts — the mizzen is forward of the rudder post. Splits sail area for easier handling on larger boats.',
      stats: ['2 masts', 'Mizzen fwd of rudder', 'Easier reefing', 'Good balance'],
      windPerf: { light: 65, moderate: 70, heavy: 75, storm: 80 },
      windNotes: {
        light: 'Extra sail area helps, but split rig is less efficient',
        moderate: 'Comfortable and balanced, though sloop is faster',
        heavy: 'Many sail combinations available — easy to depower gradually',
        storm: 'Can sail under jib and mizzen alone — well balanced'
      }
    },
    {
      key: 'yawl',
      name: 'Yawl',
      color: '#f59e0b',
      colorFaint: 'rgba(245,158,11,0.15)',
      desc: 'Two masts — the mizzen is aft of the rudder post and much smaller. Used as a trim sail more than a driver.',
      stats: ['2 masts', 'Mizzen aft of rudder', 'Trim / balance sail', 'Rating advantage'],
      windPerf: { light: 60, moderate: 75, heavy: 65, storm: 70 },
      windNotes: {
        light: 'Mizzen adds some area but is too small to drive',
        moderate: 'Essentially a sloop with a trim sail — good balance',
        heavy: 'Mizzen helps with helm balance but is too small to substitute for main',
        storm: 'Can use mizzen for balance but limited options vs cutter/ketch'
      }
    },
    {
      key: 'schooner',
      name: 'Schooner',
      color: '#10b981',
      colorFaint: 'rgba(16,185,129,0.15)',
      desc: 'Two or more masts — the foremast is shorter than or equal to the mainmast (aft). Large sail area spread across multiple sails for easy handling on bigger vessels.',
      stats: ['2+ masts', 'Foremast shorter', 'Fore-and-aft sails', 'Excellent off-wind'],
      windPerf: { light: 75, moderate: 70, heavy: 70, storm: 75 },
      windNotes: {
        light: 'Large total sail area with multiple sails catches light air well',
        moderate: 'Good all-round performance, though less efficient upwind than a sloop',
        heavy: 'Easy to reduce sail progressively — drop individual sails as needed',
        storm: 'Can reduce to small staysail and reefed foresail — well balanced'
      }
    }
  ];

  type WindCondition = 'light' | 'moderate' | 'heavy' | 'storm';

  const WIND_CONDITIONS: { key: WindCondition; label: string; speed: string; value: number }[] = [
    { key: 'light', label: 'Light', speed: '5 kt', value: 0 },
    { key: 'moderate', label: 'Moderate', speed: '15 kt', value: 1 },
    { key: 'heavy', label: 'Heavy', speed: '25 kt', value: 2 },
    { key: 'storm', label: 'Storm', speed: '35 kt', value: 3 },
  ];

  let activeRig = $state<RigKey>('sloop');
  let compareMode = $state(false);
  let windSlider = $state(1); // 0=light, 1=moderate, 2=heavy, 3=storm
  let animKey = $state(0);

  const currentWind = $derived<WindCondition>(WIND_CONDITIONS[windSlider].key);

  // Find best rig for current wind
  const bestRig = $derived(() => {
    let best: RigKey = 'sloop';
    let bestScore = 0;
    for (const rig of RIGS) {
      const score = rig.windPerf[currentWind];
      if (score > bestScore) {
        bestScore = score;
        best = rig.key;
      }
    }
    return best;
  });

  // GSAP animation
  let barContainer: HTMLDivElement | undefined = $state();
  $effect(() => {
    const _w = currentWind;
    const _k = animKey;
    if (barContainer) {
      const bars = barContainer.querySelectorAll('.wind-perf-bar');
      gsap.fromTo(bars, { scaleX: 0 }, { scaleX: 1, duration: 0.5, stagger: 0.08, ease: 'power2.out', transformOrigin: 'left center' });
    }
  });

  const BG = '#0c1425';
  const HULL = '#cbd5e1';
  const WATER = '#0c4a6e';
  const MAST_COLOR = '#94a3b8';
  const RUDDER_COLOR = '#78716c';

  function rigColor(key: RigKey): string {
    return RIGS.find(r => r.key === key)!.color;
  }

  function isActive(key: RigKey): boolean {
    return activeRig === key;
  }

  // Horizontal center offsets for each rig in the SVG
  const sx = 60;   // sloop
  const cx = 190;  // cutter
  const kx = 320;  // ketch
  const yx = 450;  // yawl
  const scx = 580; // schooner
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Rig Type Comparison
  </h3>

  <!-- Mode toggle -->
  <div class="flex items-center gap-3 mb-4">
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {!compareMode
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => (compareMode = false)}
    >
      Explore Rigs
    </button>
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {compareMode
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => { compareMode = true; animKey++; }}
    >
      Wind Performance
    </button>
  </div>

  {#if !compareMode}
    <!-- Toggle pills -->
    <div class="flex flex-wrap gap-2 mb-5">
      {#each RIGS as rig}
        <button type="button"
          class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeRig === rig.key
            ? 'text-white shadow-md'
            : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
          style={activeRig === rig.key ? `background: ${rig.color}; border-color: ${rig.color};` : ''}
          onclick={() => (activeRig = rig.key)}
        >
          {rig.name}
        </button>
      {/each}
    </div>

    <div class="flex flex-col lg:flex-row gap-5">
      <!-- SVG panel with all four rigs side by side -->
      <svg viewBox="0 0 700 300" class="w-full max-w-[700px] mx-auto flex-shrink-0" role="img" aria-label="Side-by-side comparison of sloop, cutter, ketch, yawl, and schooner rig types">
        <defs>
          <linearGradient id="rig-water" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color={WATER} stop-opacity="0.3" />
            <stop offset="100%" stop-color="#164e63" stop-opacity="0.5" />
          </linearGradient>
          <marker id="rig-rudder-mark" markerWidth="4" markerHeight="4" refX="2" refY="2">
            <circle cx="2" cy="2" r="1.5" fill={RUDDER_COLOR} />
          </marker>
        </defs>

        <!-- Background -->
        <rect width="700" height="300" rx="12" fill={BG} />

        <!-- Water line -->
        <rect x="0" y="220" width="700" height="80" fill="url(#rig-water)" />
        <path d="M0,222 Q35,218 70,222 Q105,226 140,222 Q175,218 210,222 Q245,226 280,222 Q315,218 350,222 Q385,226 420,222 Q455,218 490,222 Q525,226 560,222 Q595,218 630,222 Q665,226 700,222" stroke="#38bdf8" stroke-width="1" fill="none" opacity="0.3" />

        <!-- Sloop -->
        <g opacity={isActive('sloop') ? 1 : 0.25} class="transition-opacity duration-300">
          <path d="M{sx-30},218 L{sx-20},200 L{sx+50},200 L{sx+55},218 Q{sx+12},232 {sx-30},218 Z" fill={HULL} stroke="#94a3b8" stroke-width="1" />
          <path d="M{sx+5},222 L{sx+8},260 L{sx+18},260 L{sx+21},222" fill="#94a3b8" stroke={RUDDER_COLOR} stroke-width="0.8" />
          <line x1={sx+45} y1="195" x2={sx+45} y2="250" stroke={RUDDER_COLOR} stroke-width="0.5" stroke-dasharray="2 2" opacity="0.6" />
          <path d="M{sx+43},218 L{sx+42},245 L{sx+48},245 L{sx+47},218" fill={RUDDER_COLOR} stroke={RUDDER_COLOR} stroke-width="0.5" />
          <line x1={sx+15} y1="200" x2={sx+15} y2="40" stroke={MAST_COLOR} stroke-width="2.5" />
          <line x1={sx+15} y1="160" x2={sx+50} y2="155" stroke={RUDDER_COLOR} stroke-width="2" />
          <path d="M{sx+17},45 Q{sx+45},95 {sx+50},155 L{sx+15},160 Z" fill={rigColor('sloop')} fill-opacity="0.2" stroke={rigColor('sloop')} stroke-width="1.5" />
          <path d="M{sx+13},45 Q{sx-15},110 {sx-20},200 L{sx+13},160 Z" fill={rigColor('sloop')} fill-opacity="0.12" stroke={rigColor('sloop')} stroke-width="1.2" />
          <line x1={sx+15} y1="40" x2={sx-20} y2="200" stroke={MAST_COLOR} stroke-width="0.8" />
          <text x={sx+12} y="280" text-anchor="middle" fill={isActive('sloop') ? rigColor('sloop') : '#64748b'} font-size="11" font-weight="700">SLOOP</text>
        </g>

        <!-- Cutter -->
        <g opacity={isActive('cutter') ? 1 : 0.25} class="transition-opacity duration-300">
          <path d="M{cx-30},218 L{cx-20},200 L{cx+50},200 L{cx+55},218 Q{cx+12},232 {cx-30},218 Z" fill={HULL} stroke="#94a3b8" stroke-width="1" />
          <path d="M{cx+5},222 L{cx+8},260 L{cx+18},260 L{cx+21},222" fill="#94a3b8" stroke={RUDDER_COLOR} stroke-width="0.8" />
          <path d="M{cx+43},218 L{cx+42},245 L{cx+48},245 L{cx+47},218" fill={RUDDER_COLOR} stroke={RUDDER_COLOR} stroke-width="0.5" />
          <line x1={cx+22} y1="200" x2={cx+22} y2="40" stroke={MAST_COLOR} stroke-width="2.5" />
          <line x1={cx+22} y1="160" x2={cx+52} y2="155" stroke={RUDDER_COLOR} stroke-width="2" />
          <path d="M{cx+24},45 Q{cx+48},95 {cx+52},155 L{cx+22},160 Z" fill={rigColor('cutter')} fill-opacity="0.2" stroke={rigColor('cutter')} stroke-width="1.5" />
          <path d="M{cx+20},45 Q{cx-15},100 {cx-20},200 L{cx+20},145 Z" fill={rigColor('cutter')} fill-opacity="0.1" stroke={rigColor('cutter')} stroke-width="1.2" />
          <path d="M{cx+20},70 Q{cx+2},120 {cx},195 L{cx+20},155 Z" fill={rigColor('cutter')} fill-opacity="0.15" stroke={rigColor('cutter')} stroke-width="1.2" />
          <line x1={cx+22} y1="40" x2={cx-20} y2="200" stroke={MAST_COLOR} stroke-width="0.8" />
          <line x1={cx+22} y1="65" x2={cx} y2="195" stroke={MAST_COLOR} stroke-width="0.8" stroke-dasharray="3 2" />
          <text x={cx+3} y="130" fill={rigColor('cutter')} font-size="7" opacity="0.8" transform="rotate(-70, {cx+3}, 130)">staysail</text>
          <text x={cx-12} y="115" fill={rigColor('cutter')} font-size="7" opacity="0.8" transform="rotate(-75, {cx-12}, 115)">yankee</text>
          <text x={cx+12} y="280" text-anchor="middle" fill={isActive('cutter') ? rigColor('cutter') : '#64748b'} font-size="11" font-weight="700">CUTTER</text>
        </g>

        <!-- Ketch -->
        <g opacity={isActive('ketch') ? 1 : 0.25} class="transition-opacity duration-300">
          <path d="M{kx-35},218 L{kx-25},200 L{kx+55},200 L{kx+60},218 Q{kx+12},232 {kx-35},218 Z" fill={HULL} stroke="#94a3b8" stroke-width="1" />
          <path d="M{kx},222 L{kx+3},260 L{kx+13},260 L{kx+16},222" fill="#94a3b8" stroke={RUDDER_COLOR} stroke-width="0.8" />
          <line x1={kx+48} y1="195" x2={kx+48} y2="250" stroke={RUDDER_COLOR} stroke-width="0.5" stroke-dasharray="2 2" opacity="0.6" />
          <path d="M{kx+46},218 L{kx+45},245 L{kx+51},245 L{kx+50},218" fill={RUDDER_COLOR} stroke={RUDDER_COLOR} stroke-width="0.5" />
          <line x1={kx+5} y1="200" x2={kx+5} y2="40" stroke={MAST_COLOR} stroke-width="2.5" />
          <line x1={kx+5} y1="160" x2={kx+40} y2="155" stroke={RUDDER_COLOR} stroke-width="2" />
          <path d="M{kx+7},45 Q{kx+32},95 {kx+40},155 L{kx+5},160 Z" fill={rigColor('ketch')} fill-opacity="0.2" stroke={rigColor('ketch')} stroke-width="1.5" />
          <path d="M{kx+3},45 Q{kx-20},110 {kx-25},200 L{kx+3},155 Z" fill={rigColor('ketch')} fill-opacity="0.1" stroke={rigColor('ketch')} stroke-width="1.2" />
          <line x1={kx+5} y1="40" x2={kx-25} y2="200" stroke={MAST_COLOR} stroke-width="0.8" />
          <line x1={kx+40} y1="200" x2={kx+40} y2="90" stroke={MAST_COLOR} stroke-width="2" />
          <line x1={kx+40} y1="170" x2={kx+58} y2="168" stroke={RUDDER_COLOR} stroke-width="1.5" />
          <path d="M{kx+42},95 Q{kx+54},128 {kx+58},168 L{kx+40},170 Z" fill={rigColor('ketch')} fill-opacity="0.18" stroke={rigColor('ketch')} stroke-width="1.2" />
          <text x={kx+42} y="85" fill={rigColor('ketch')} font-size="7" font-weight="600" opacity="0.9">mizzen</text>
          <text x={kx+40} y="260" text-anchor="middle" fill={rigColor('ketch')} font-size="6" opacity="0.7">fwd of rudder</text>
          <text x={kx+12} y="280" text-anchor="middle" fill={isActive('ketch') ? rigColor('ketch') : '#64748b'} font-size="11" font-weight="700">KETCH</text>
        </g>

        <!-- Yawl -->
        <g opacity={isActive('yawl') ? 1 : 0.25} class="transition-opacity duration-300">
          <path d="M{yx-35},218 L{yx-25},200 L{yx+55},200 L{yx+60},218 Q{yx+12},232 {yx-35},218 Z" fill={HULL} stroke="#94a3b8" stroke-width="1" />
          <path d="M{yx},222 L{yx+3},260 L{yx+13},260 L{yx+16},222" fill="#94a3b8" stroke={RUDDER_COLOR} stroke-width="0.8" />
          <line x1={yx+42} y1="195" x2={yx+42} y2="250" stroke={RUDDER_COLOR} stroke-width="0.5" stroke-dasharray="2 2" opacity="0.6" />
          <path d="M{yx+40},218 L{yx+39},245 L{yx+45},245 L{yx+44},218" fill={RUDDER_COLOR} stroke={RUDDER_COLOR} stroke-width="0.5" />
          <line x1={yx+5} y1="200" x2={yx+5} y2="40" stroke={MAST_COLOR} stroke-width="2.5" />
          <line x1={yx+5} y1="160" x2={yx+38} y2="155" stroke={RUDDER_COLOR} stroke-width="2" />
          <path d="M{yx+7},45 Q{yx+30},95 {yx+38},155 L{yx+5},160 Z" fill={rigColor('yawl')} fill-opacity="0.2" stroke={rigColor('yawl')} stroke-width="1.5" />
          <path d="M{yx+3},45 Q{yx-20},110 {yx-25},200 L{yx+3},155 Z" fill={rigColor('yawl')} fill-opacity="0.1" stroke={rigColor('yawl')} stroke-width="1.2" />
          <line x1={yx+5} y1="40" x2={yx-25} y2="200" stroke={MAST_COLOR} stroke-width="0.8" />
          <line x1={yx+52} y1="200" x2={yx+52} y2="130" stroke={MAST_COLOR} stroke-width="1.5" />
          <line x1={yx+52} y1="180" x2={yx+62} y2="179" stroke={RUDDER_COLOR} stroke-width="1.2" />
          <path d="M{yx+53},135 Q{yx+60},155 {yx+62},179 L{yx+52},180 Z" fill={rigColor('yawl')} fill-opacity="0.18" stroke={rigColor('yawl')} stroke-width="1.2" />
          <text x={yx+52} y="125" fill={rigColor('yawl')} font-size="7" font-weight="600" opacity="0.9">mizzen</text>
          <text x={yx+52} y="260" text-anchor="middle" fill={rigColor('yawl')} font-size="6" opacity="0.7">aft of rudder</text>
          <text x={yx+12} y="280" text-anchor="middle" fill={isActive('yawl') ? rigColor('yawl') : '#64748b'} font-size="11" font-weight="700">YAWL</text>
        </g>

        <!-- Schooner -->
        <g opacity={isActive('schooner') ? 1 : 0.25} class="transition-opacity duration-300">
          <path d="M{scx-35},218 L{scx-25},200 L{scx+55},200 L{scx+60},218 Q{scx+12},232 {scx-35},218 Z" fill={HULL} stroke="#94a3b8" stroke-width="1" />
          <path d="M{scx+5},222 L{scx+8},260 L{scx+18},260 L{scx+21},222" fill="#94a3b8" stroke={RUDDER_COLOR} stroke-width="0.8" />
          <path d="M{scx+46},218 L{scx+45},245 L{scx+51},245 L{scx+50},218" fill={RUDDER_COLOR} stroke={RUDDER_COLOR} stroke-width="0.5" />
          <!-- Foremast (shorter, forward) -->
          <line x1={scx-5} y1="200" x2={scx-5} y2="70" stroke={MAST_COLOR} stroke-width="2" />
          <line x1={scx-5} y1="170" x2={scx+25} y2="168" stroke={RUDDER_COLOR} stroke-width="1.5" />
          <path d="M{scx-3},75 Q{scx+15},115 {scx+25},168 L{scx-5},170 Z" fill={rigColor('schooner')} fill-opacity="0.18" stroke={rigColor('schooner')} stroke-width="1.2" />
          <path d="M{scx-7},75 Q{scx-25},125 {scx-30},200 L{scx-7},160 Z" fill={rigColor('schooner')} fill-opacity="0.1" stroke={rigColor('schooner')} stroke-width="1" />
          <line x1={scx-5} y1="70" x2={scx-30} y2="200" stroke={MAST_COLOR} stroke-width="0.8" />
          <!-- Mainmast (taller, aft) -->
          <line x1={scx+35} y1="200" x2={scx+35} y2="45" stroke={MAST_COLOR} stroke-width="2.5" />
          <line x1={scx+35} y1="165" x2={scx+58} y2="163" stroke={RUDDER_COLOR} stroke-width="1.5" />
          <path d="M{scx+37},50 Q{scx+52},100 {scx+58},163 L{scx+35},165 Z" fill={rigColor('schooner')} fill-opacity="0.2" stroke={rigColor('schooner')} stroke-width="1.5" />
          <text x={scx-5} y="65" fill={rigColor('schooner')} font-size="7" font-weight="600" text-anchor="middle" opacity="0.9">fore</text>
          <text x={scx+35} y="40" fill={rigColor('schooner')} font-size="7" font-weight="600" text-anchor="middle" opacity="0.9">main</text>
          <text x={scx+12} y="280" text-anchor="middle" fill={isActive('schooner') ? rigColor('schooner') : '#64748b'} font-size="11" font-weight="700">SCHOONER</text>
        </g>
      </svg>

      <!-- Detail panel -->
      <div class="flex-1 min-w-[200px] space-y-3">
        {#each RIGS as rig}
          {#if activeRig === rig.key}
            <div class="p-4 rounded-xl border transition-all duration-200" style="border-color: {rig.color}; background: {rig.colorFaint};">
              <h4 class="text-base font-bold text-neutral-900 dark:text-white flex items-center gap-2">
                <span class="w-3 h-3 rounded-full" style="background: {rig.color};"></span>
                {rig.name}
              </h4>
              <p class="text-sm text-neutral-600 dark:text-neutral-300 mt-2 leading-relaxed">{rig.desc}</p>
              <ul class="mt-3 space-y-1">
                {#each rig.stats as stat}
                  <li class="text-xs text-neutral-500 dark:text-neutral-400 flex items-center gap-1.5">
                    <span class="w-1 h-1 rounded-full" style="background: {rig.color};"></span>
                    {stat}
                  </li>
                {/each}
              </ul>
            </div>
          {/if}
        {/each}
      </div>
    </div>
  {:else}
    <!-- Wind Performance comparison mode -->
    <div class="space-y-5">
      <!-- Wind condition slider -->
      <div class="space-y-2">
        <label class="block text-xs font-semibold text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">
          <span>Wind Conditions</span>
          <div class="flex items-center gap-4 mt-2">
            <input
              type="range"
              min="0"
              max="3"
              step="1"
              bind:value={windSlider}
              aria-label="Wind conditions"
              class="flex-1 h-2 rounded-full appearance-none bg-neutral-200 dark:bg-neutral-800 accent-ocean-500 cursor-pointer"
            />
          </div>
        </label>
        <div class="flex justify-between text-[10px] text-neutral-500 dark:text-neutral-400">
          {#each WIND_CONDITIONS as wc}
            <button type="button"
              class="text-center cursor-pointer transition-colors duration-200 {windSlider === wc.value ? 'font-bold text-ocean-400' : ''}"
              onclick={() => { windSlider = wc.value; animKey++; }}
            >
              <div>{wc.label}</div>
              <div>{wc.speed}</div>
            </button>
          {/each}
        </div>
      </div>

      <!-- Performance bars for current wind condition -->
      <div bind:this={barContainer} class="space-y-3">
        {#each RIGS as rig}
          {@const perf = rig.windPerf[currentWind]}
          {@const isBest = rig.key === bestRig()}
          <div class="p-3 rounded-lg border transition-all duration-200 {isBest ? 'border-emerald-500/50 bg-emerald-500/5' : 'border-neutral-200 dark:border-neutral-800'}">
            <div class="flex items-center gap-3 mb-1.5">
              <span class="w-3 h-3 rounded-full shrink-0" style="background: {rig.color};"></span>
              <span class="text-sm font-bold text-neutral-900 dark:text-white flex-1">{rig.name}</span>
              {#if isBest}
                <span class="text-[10px] font-bold text-emerald-500 uppercase tracking-wider">Best Choice</span>
              {/if}
              <span class="text-sm font-mono font-bold" style="color: {rig.color};">{perf}%</span>
            </div>
            <div class="h-4 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
              <div
                class="wind-perf-bar h-full rounded-full transition-colors duration-300"
                style="width: {perf}%; background: {rig.color}; opacity: {isBest ? 1 : 0.7};"
              ></div>
            </div>
            <p class="text-[10px] text-neutral-500 dark:text-neutral-400 mt-1 italic">{rig.windNotes[currentWind]}</p>
          </div>
        {/each}
      </div>

      <!-- Summary insight -->
      <div class="p-3 rounded-xl bg-neutral-100 dark:bg-neutral-900 border border-neutral-200 dark:border-neutral-800">
        <p class="text-xs text-neutral-600 dark:text-neutral-300">
          {#if currentWind === 'light'}
            In light air (5 kt), the <strong class="text-[#0ea5e9]">Sloop</strong> excels with its efficient single-headsail plan. Large genoa area catches every puff.
          {:else if currentWind === 'moderate'}
            In moderate winds (15 kt), the <strong class="text-[#0ea5e9]">Sloop</strong> shines brightest — its simple, efficient rig delivers maximum upwind performance.
          {:else if currentWind === 'heavy'}
            In heavy weather (25 kt), the <strong class="text-[#22d3ee]">Cutter</strong> dominates — drop the yankee and sail under staysail alone for a perfectly sized, low-center-of-effort plan.
          {:else}
            In storm conditions (35 kt), the <strong class="text-[#22d3ee]">Cutter</strong> remains the best choice. Its inner staysail is already storm-sized, requiring no sail changes during the worst conditions.
          {/if}
        </p>
      </div>
    </div>
  {/if}

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Five common sailboat rig configurations — explore each type or compare wind performance with the slider
  </figcaption>
</figure>
