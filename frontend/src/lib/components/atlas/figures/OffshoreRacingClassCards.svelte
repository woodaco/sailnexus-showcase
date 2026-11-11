<script lang="ts">
  /**
   * Offshore Racing Class Cards
   *
   * Side-by-side comparison of four premier offshore racing classes:
   * IMOCA 60, Class 40, Mini 6.50, and Ultim trimaran. Each card
   * shows a silhouette SVG, key specs, distinctive features (foils,
   * canting keel, water ballast), associated race, and cost range.
   * A speed comparison bar chart runs along the bottom.
   */

  interface RacingClass {
    key: string;
    name: string;
    color: string;
    colorFaint: string;
    loa: string;
    loaM: number;
    beam: string;
    beamM: number;
    displacement: string;
    typicalSpeed: string;
    speedKt: number;
    costRange: string;
    foils: boolean;
    cantingKeel: boolean;
    waterBallast: boolean;
    associatedRace: string;
    description: string;
    isTrimaran: boolean;
  }

  const CLASSES: RacingClass[] = [
    {
      key: 'mini650',
      name: 'Mini 6.50',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      loa: '6.50 m (21\' 4")',
      loaM: 6.5,
      beam: '3.00 m (9\' 10")',
      beamM: 3.0,
      displacement: '1,000 kg (2,205 lb)',
      typicalSpeed: '10-15 kt',
      speedKt: 15,
      costRange: '\u20AC30k - \u20AC150k',
      foils: false,
      cantingKeel: false,
      waterBallast: true,
      associatedRace: 'Mini Transat',
      description: 'The entry-level solo offshore racer. Tiny but ferocious, these 21-footers cross the Atlantic in the biennial Mini Transat. A proving ground for future Vend\u00E9e Globe skippers.',
      isTrimaran: false
    },
    {
      key: 'class40',
      name: 'Class 40',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      loa: '12.19 m (40\' 0")',
      loaM: 12.19,
      beam: '4.50 m (14\' 9")',
      beamM: 4.5,
      displacement: '4,500 kg (9,921 lb)',
      typicalSpeed: '12-18 kt',
      speedKt: 18,
      costRange: '\u20AC150k - \u20AC400k',
      foils: false,
      cantingKeel: false,
      waterBallast: true,
      associatedRace: 'Route du Rhum',
      description: 'The sweet spot of offshore racing \u2014 fast enough to be thrilling, affordable enough for privateers. The Route du Rhum Class 40 fleet is the most competitive in ocean racing.',
      isTrimaran: false
    },
    {
      key: 'imoca60',
      name: 'IMOCA 60',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      loa: '18.29 m (60\' 0")',
      loaM: 18.29,
      beam: '5.85 m (19\' 2")',
      beamM: 5.85,
      displacement: '7,600 kg (16,755 lb)',
      typicalSpeed: '18-30 kt',
      speedKt: 30,
      costRange: '\u20AC2M - \u20AC5M+',
      foils: true,
      cantingKeel: true,
      waterBallast: true,
      associatedRace: 'Vend\u00E9e Globe',
      description: 'The ultimate solo offshore monohull. Foil-assisted IMOCA 60s now fly at 30+ knots, circling the globe non-stop in under 80 days. The Vend\u00E9e Globe is sailing\'s Everest.',
      isTrimaran: false
    },
    {
      key: 'ultim',
      name: 'Ultim Trimaran',
      color: '#a855f7',
      colorFaint: 'rgba(168,85,247,0.12)',
      loa: '32.00 m (105\' 0")',
      loaM: 32.0,
      beam: '23.00 m (75\' 5")',
      beamM: 23.0,
      displacement: '14,500 kg (31,967 lb)',
      typicalSpeed: '25-45 kt',
      speedKt: 45,
      costRange: '\u20AC8M - \u20AC15M+',
      foils: true,
      cantingKeel: false,
      waterBallast: false,
      associatedRace: 'Route du Rhum',
      description: 'The F1 cars of the sea. These 105-foot foiling trimarans are the fastest offshore boats ever built, capable of 45+ knot sustained speeds. Flying at highway speed across an ocean.',
      isTrimaran: true
    }
  ];

  let activeKey = $state<string | null>(null);
  const maxSpeed = 45;

  const BG = '#0c1425';
  const HULL = '#cbd5e1';
  const WATER = '#0c4a6e';
  const MAST = '#94a3b8';
  const RUDDER = '#78716c';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Offshore Racing Class Comparison
  </h3>

  <!-- Class selector pills -->
  <div class="flex flex-wrap gap-2 mb-5">
    {#each CLASSES as cls}
      <button type="button"
        class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border
          {activeKey === cls.key
            ? 'text-white shadow-md'
            : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
        style={activeKey === cls.key ? `background: ${cls.color}; border-color: ${cls.color};` : ''}
        onclick={() => (activeKey = activeKey === cls.key ? null : cls.key)}
      >
        {cls.name}
      </button>
    {/each}
  </div>

  <!-- Cards grid -->
  <div class="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4 mb-6">
    {#each CLASSES as cls (cls.key)}
      <div
        class="rounded-xl border p-3 transition-all duration-200 cursor-pointer {activeKey === cls.key ? 'ring-2' : ''}"
        style="border-color: {activeKey === cls.key || !activeKey ? cls.color : '#334155'};
               background: {activeKey === cls.key || !activeKey ? cls.colorFaint : 'transparent'};
               {activeKey === cls.key ? `ring-color: ${cls.color};` : ''}
               opacity: {activeKey && activeKey !== cls.key ? '0.4' : '1'};"
        onclick={() => (activeKey = activeKey === cls.key ? null : cls.key)}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); activeKey = activeKey === cls.key ? null : cls.key; } }}
        role="button"
        tabindex="0"
      >
        <!-- Silhouette -->
        <svg viewBox="0 0 160 90" class="w-full mb-3" role="img" aria-label="{cls.name} profile">
          <rect width="160" height="90" rx="6" fill={BG} />
          <rect x="0" y="62" width="160" height="28" fill={WATER} fill-opacity="0.3" />
          <path d="M0,64 Q20,60 40,64 Q60,68 80,64 Q100,60 120,64 Q140,68 160,64" stroke="#38bdf8" stroke-width="0.5" fill="none" opacity="0.3" />

          {#if cls.isTrimaran}
            <!-- Trimaran: three hulls -->
            <!-- Main hull -->
            <path d="M50,60 L55,50 L110,50 L115,60 Q80,65 50,60 Z" fill={HULL} stroke="#94a3b8" stroke-width="0.6" />
            <!-- Port ama -->
            <path d="M60,72 L64,68 L100,68 L104,72 Q82,74 60,72 Z" fill={HULL} stroke="#94a3b8" stroke-width="0.5" opacity="0.7" />
            <!-- Starboard ama -->
            <path d="M60,44 L64,40 L100,40 L104,44 Q82,46 60,44 Z" fill={HULL} stroke="#94a3b8" stroke-width="0.5" opacity="0.7" />
            <!-- Cross beams -->
            <line x1="68" y1="44" x2="68" y2="68" stroke={MAST} stroke-width="1" />
            <line x1="96" y1="44" x2="96" y2="68" stroke={MAST} stroke-width="1" />
            <!-- Mast -->
            <line x1="75" y1="50" x2="75" y2="10" stroke={MAST} stroke-width="1.5" />
            <!-- Mainsail -->
            <path d="M76,13 Q95,28 108,48 L75,50 Z" fill={cls.color} fill-opacity="0.18" stroke={cls.color} stroke-width="0.8" />
            <!-- Jib -->
            <path d="M74,13 Q60,30 55,50 L74,42 Z" fill={cls.color} fill-opacity="0.1" stroke={cls.color} stroke-width="0.6" />
            {#if cls.foils}
              <!-- Foils on amas -->
              <line x1="75" y1="44" x2="75" y2="36" stroke={cls.color} stroke-width="1" />
              <line x1="70" y1="36" x2="80" y2="36" stroke={cls.color} stroke-width="1.2" />
              <line x1="90" y1="72" x2="90" y2="78" stroke={cls.color} stroke-width="0.8" />
              <line x1="86" y1="78" x2="94" y2="78" stroke={cls.color} stroke-width="1" />
            {/if}
          {:else}
            <!-- Monohull -->
            {@const hw = 30 + cls.loaM * 2.5}
            {@const hx = 80 - hw / 2}
            <path d="M{hx},60 L{hx+5},50 L{hx+hw-4},50 L{hx+hw},60 Q{80},{60+5} {hx},60 Z"
              fill={HULL} stroke="#94a3b8" stroke-width="0.6" />

            <!-- Keel -->
            {#if cls.cantingKeel}
              <!-- Canting keel (angled) -->
              <path d="M{80-2},62 L{80-5},80 L{80+1},80 L{80+2},62" fill="#94a3b8" stroke={RUDDER} stroke-width="0.4" transform="rotate(-8, 80, 62)" />
              <ellipse cx="78" cy="80" rx="4" ry="1.5" fill={RUDDER} transform="rotate(-8, 80, 62)" />
            {:else}
              <path d="M{80-2},62 L{80-1},78 L{80+1},78 L{80+2},62" fill="#94a3b8" stroke={RUDDER} stroke-width="0.4" />
            {/if}

            <!-- Rudder -->
            <path d="M{hx+hw-4},62 L{hx+hw-4},74 L{hx+hw-2},74 L{hx+hw-2},62" fill={RUDDER} stroke={RUDDER} stroke-width="0.3" />

            <!-- Mast -->
            <line x1={hx+hw*0.3} y1="50" x2={hx+hw*0.3} y2={50-cls.loaM*2-10} stroke={MAST} stroke-width="1.5" />
            <!-- Boom -->
            <line x1={hx+hw*0.3} y1={50-8} x2={hx+hw-6} y2={50-7} stroke={RUDDER} stroke-width="1" />
            <!-- Mainsail -->
            <path d="M{hx+hw*0.3+1},{50-cls.loaM*2-8} Q{hx+hw*0.6},{50-cls.loaM-5} {hx+hw-6},{50-7} L{hx+hw*0.3},{50-8} Z"
              fill={cls.color} fill-opacity="0.18" stroke={cls.color} stroke-width="0.8" />
            <!-- Jib -->
            <path d="M{hx+hw*0.3-1},{50-cls.loaM*2-8} Q{hx+3},{50-cls.loaM} {hx+5},50 L{hx+hw*0.3},{50-10} Z"
              fill={cls.color} fill-opacity="0.1" stroke={cls.color} stroke-width="0.6" />

            {#if cls.foils}
              <!-- Foils (IMOCA style) -->
              <line x1={hx+hw*0.35} y1="60" x2={hx+hw*0.35-8} y2="52" stroke={cls.color} stroke-width="1.2" />
              <line x1={hx+hw*0.35-12} y1="52" x2={hx+hw*0.35-4} y2="50" stroke={cls.color} stroke-width="1.5" />
              <line x1={hx+hw*0.65} y1="60" x2={hx+hw*0.65+8} y2="52" stroke={cls.color} stroke-width="1.2" />
              <line x1={hx+hw*0.65+4} y1="50" x2={hx+hw*0.65+12} y2="52" stroke={cls.color} stroke-width="1.5" />
            {/if}
          {/if}

          <text x="80" y="86" text-anchor="middle" fill={cls.color} font-size="7" font-weight="700">{cls.name.toUpperCase()}</text>
        </svg>

        <!-- Specs -->
        <h4 class="text-sm font-bold text-neutral-900 dark:text-white flex items-center gap-1.5 mb-2">
          <span class="w-2.5 h-2.5 rounded-full" style="background: {cls.color};"></span>
          {cls.name}
        </h4>

        <div class="grid grid-cols-2 gap-1.5 text-[10px] mb-2">
          <div class="p-1.5 rounded bg-neutral-100 dark:bg-neutral-900">
            <div class="text-neutral-500 dark:text-neutral-400">LOA</div>
            <div class="font-semibold text-neutral-900 dark:text-white">{cls.loa}</div>
          </div>
          <div class="p-1.5 rounded bg-neutral-100 dark:bg-neutral-900">
            <div class="text-neutral-500 dark:text-neutral-400">Beam</div>
            <div class="font-semibold text-neutral-900 dark:text-white">{cls.beam}</div>
          </div>
          <div class="p-1.5 rounded bg-neutral-100 dark:bg-neutral-900">
            <div class="text-neutral-500 dark:text-neutral-400">Displacement</div>
            <div class="font-semibold text-neutral-900 dark:text-white">{cls.displacement}</div>
          </div>
          <div class="p-1.5 rounded bg-neutral-100 dark:bg-neutral-900">
            <div class="text-neutral-500 dark:text-neutral-400">Speed</div>
            <div class="font-semibold text-neutral-900 dark:text-white">{cls.typicalSpeed}</div>
          </div>
        </div>

        <!-- Feature badges -->
        <div class="flex flex-wrap gap-1 mb-2">
          {#if cls.foils}
            <span class="px-1.5 py-0.5 rounded text-[9px] font-semibold" style="color: {cls.color}; background: {cls.colorFaint};">
              Foils
            </span>
          {/if}
          {#if cls.cantingKeel}
            <span class="px-1.5 py-0.5 rounded text-[9px] font-semibold" style="color: {cls.color}; background: {cls.colorFaint};">
              Canting Keel
            </span>
          {/if}
          {#if cls.waterBallast}
            <span class="px-1.5 py-0.5 rounded text-[9px] font-semibold" style="color: {cls.color}; background: {cls.colorFaint};">
              Water Ballast
            </span>
          {/if}
        </div>

        <!-- Associated race + cost -->
        <div class="text-[10px] text-neutral-500 dark:text-neutral-400 space-y-0.5">
          <div>Race: <span class="font-medium text-neutral-700 dark:text-neutral-300">{cls.associatedRace}</span></div>
          <div>Cost: <span class="font-medium text-neutral-700 dark:text-neutral-300">{cls.costRange}</span></div>
        </div>

        {#if activeKey === cls.key}
          <p class="text-xs text-neutral-600 dark:text-neutral-300 leading-relaxed mt-2 pt-2 border-t border-neutral-200 dark:border-neutral-800">
            {cls.description}
          </p>
        {/if}
      </div>
    {/each}
  </div>

  <!-- Speed comparison bar chart -->
  <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-900/50 p-4">
    <h4 class="text-xs font-bold text-neutral-700 dark:text-neutral-300 uppercase tracking-wider mb-3">
      Typical Top Speed Comparison
    </h4>
    <div class="space-y-2.5">
      {#each CLASSES as cls}
        <div class="flex items-center gap-3">
          <span class="text-[10px] font-semibold text-neutral-600 dark:text-neutral-400 w-20 text-right shrink-0">{cls.name}</span>
          <div class="flex-1 h-5 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden relative">
            <div
              class="h-full rounded-full transition-all duration-500 ease-out flex items-center justify-end pr-2"
              style="width: {(cls.speedKt / maxSpeed) * 100}%; background: {cls.color};"
            >
              <span class="text-[9px] font-bold text-white drop-shadow-sm">{cls.speedKt} kt</span>
            </div>
          </div>
        </div>
      {/each}
    </div>
    <div class="flex justify-between text-[9px] text-neutral-400 mt-1 px-[88px]">
      <span>0 kt</span>
      <span>15 kt</span>
      <span>30 kt</span>
      <span>45 kt</span>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Select a class card above for details \u2014 speed bars show typical top speed in racing conditions
  </figcaption>
</figure>
