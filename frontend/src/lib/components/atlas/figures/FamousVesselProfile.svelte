<script lang="ts">
  /**
   * Famous Vessel Profile
   *
   * Detailed side-profile SVG of a historic sailing vessel with labeled
   * parts and key specifications. Switches between Spray, Gipsy Moth IV,
   * Joshua, and Suhaili based on the `vessel` slug prop.
   */

  interface VesselSpec {
    name: string;
    skipper: string;
    year: string;
    loa: string;
    beam: string;
    draft: string;
    rig: string;
    displacement: string;
    color: string;
    colorFaint: string;
    features: { label: string; desc: string }[];
    story: string;
  }

  interface Props {
    vessel: string;
  }

  let { vessel }: Props = $props();

  const VESSELS: Record<string, VesselSpec> = {
    'joshua-slocum-spray': {
      name: 'Spray',
      skipper: 'Joshua Slocum',
      year: '1895-1898',
      loa: '36\' 9"',
      beam: '14\' 2"',
      draft: '4\' 2"',
      rig: 'Gaff yawl',
      displacement: '9 tons',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      features: [
        { label: 'Self-steering', desc: 'Could hold course for days with lashed tiller — extraordinary directional stability' },
        { label: 'Full keel', desc: 'Extremely long keel with attached rudder gave legendary tracking ability' },
        { label: 'Gaff rig', desc: 'Originally a sloop, re-rigged as yawl with small mizzen for balance' },
        { label: 'Heavy displacement', desc: 'Beamy, heavy hull — slow but incredibly seaworthy for a solo circumnavigation' }
      ],
      story: 'First solo circumnavigation of the globe (1895-1898). Slocum rebuilt Spray from a derelict oyster boat and sailed 46,000 miles alone.'
    },
    'francis-chichester-gipsy-moth': {
      name: 'Gipsy Moth IV',
      skipper: 'Sir Francis Chichester',
      year: '1966-1967',
      loa: '54\' 0"',
      beam: '10\' 6"',
      draft: '7\' 9"',
      rig: 'Bermuda ketch',
      displacement: '11.5 tons',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      features: [
        { label: 'Self-steering vane', desc: 'Hasler pendulum servo wind-vane — critical for solo sailing' },
        { label: 'Narrow beam', desc: 'Fast but tender; Chichester struggled with her in heavy weather' },
        { label: 'Ketch rig', desc: 'Two masts for easier sail handling by one person' },
        { label: 'Deep fin keel', desc: '7\'9" draft with lead ballast for speed; made her fast but less forgiving' }
      ],
      story: 'Fastest solo circumnavigation of its era (1966-67) via the clipper route with only one stop (Sydney). Chichester was knighted at Greenwich by the Queen.'
    },
    'bernard-moitessier-the-long-way': {
      name: 'Joshua',
      skipper: 'Bernard Moitessier',
      year: '1968-1969',
      loa: '39\' 6"',
      beam: '12\' 0"',
      draft: '5\' 3"',
      rig: 'Bermuda ketch',
      displacement: '12 tons',
      color: '#ef4444',
      colorFaint: 'rgba(239,68,68,0.12)',
      features: [
        { label: 'Steel construction', desc: 'All-steel hull and deck — virtually indestructible for ocean sailing' },
        { label: 'Watertight cockpit', desc: 'Enclosed cockpit with companionway gave protection in Southern Ocean storms' },
        { label: 'Twin tillers', desc: 'Emergency steering with paired tillers accessible from below' },
        { label: 'Heavy displacement', desc: 'Stiff, powerful hull carried sail well in gale conditions' }
      ],
      story: 'During the 1968 Golden Globe Race, Moitessier was leading but chose to keep sailing past the finish — continuing around the world again to Tahiti, choosing the sea over the prize.'
    },
    'robin-knox-johnston-suhaili-1968': {
      name: 'Suhaili',
      skipper: 'Sir Robin Knox-Johnston',
      year: '1968-1969',
      loa: '32\' 5"',
      beam: '11\' 0"',
      draft: '5\' 0"',
      rig: 'Bermuda ketch',
      displacement: '6 tons',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      features: [
        { label: 'Teak construction', desc: 'Indian teak planking on frames — traditional but tough' },
        { label: 'Bilge keels', desc: 'Twin bilge keels allowed drying out for hull maintenance in remote locations' },
        { label: 'Self-steering', desc: 'Improvised self-steering from spare parts after gear failures' },
        { label: 'Modest size', desc: 'At 32 feet, the smallest boat in the Golden Globe — compact and manageable' }
      ],
      story: 'Winner of the 1968-69 Sunday Times Golden Globe Race — the first person to sail solo non-stop around the world. 313 days at sea.'
    }
  };

  // Determine active vessel or default
  const activeKey = $derived(VESSELS[vessel] ? vessel : 'joshua-slocum-spray');
  const v = $derived(VESSELS[activeKey]);

  // Which tab to show
  type TabKey = 'features' | 'specs';
  let activeTab = $state<TabKey>('features');

  // SVG dimensions
  const W = 640;
  const H = 320;
  const WATER_Y = 220;

  // Ship profile paths per vessel
  function hullPath(): string {
    switch (activeKey) {
      case 'joshua-slocum-spray':
        // Spray: beamy gaff yawl, full keel, high freeboard
        return `M80,${WATER_Y} L90,190 L110,170 L140,162 L480,162 L510,170 L530,190 L540,${WATER_Y}
                Q310,${WATER_Y + 20} 80,${WATER_Y} Z`;
      case 'francis-chichester-gipsy-moth':
        // Gipsy Moth IV: narrow, deep, modern lines
        return `M60,${WATER_Y} L80,188 L110,168 L150,156 L500,156 L530,168 L555,188 L565,${WATER_Y}
                Q310,${WATER_Y + 16} 60,${WATER_Y} Z`;
      case 'bernard-moitessier-the-long-way':
        // Joshua: moderate beam, steel hull, workmanlike
        return `M70,${WATER_Y} L85,190 L115,168 L150,158 L490,158 L520,168 L545,190 L555,${WATER_Y}
                Q310,${WATER_Y + 18} 70,${WATER_Y} Z`;
      case 'robin-knox-johnston-suhaili-1968':
        // Suhaili: compact, moderate freeboard, bilge keels
        return `M100,${WATER_Y} L110,192 L130,174 L160,166 L460,166 L490,174 L510,192 L520,${WATER_Y}
                Q310,${WATER_Y + 16} 100,${WATER_Y} Z`;
      default:
        return `M80,${WATER_Y} L100,190 L140,165 L480,165 L520,190 L540,${WATER_Y} Q310,${WATER_Y + 18} 80,${WATER_Y} Z`;
    }
  }

  function keelPath(): string {
    switch (activeKey) {
      case 'joshua-slocum-spray':
        // Full keel running most of hull length
        return `M140,${WATER_Y} L150,${WATER_Y + 26} L180,${WATER_Y + 30} L420,${WATER_Y + 30} L460,${WATER_Y + 26} L480,${WATER_Y}`;
      case 'francis-chichester-gipsy-moth':
        // Deep fin keel
        return `M260,${WATER_Y} L270,${WATER_Y + 44} L320,${WATER_Y + 44} L330,${WATER_Y}`;
      case 'bernard-moitessier-the-long-way':
        // Long fin with skeg
        return `M200,${WATER_Y} L220,${WATER_Y + 34} L340,${WATER_Y + 34} L360,${WATER_Y} M450,${WATER_Y} L455,${WATER_Y + 18} L475,${WATER_Y + 18} L480,${WATER_Y}`;
      case 'robin-knox-johnston-suhaili-1968':
        // Bilge keels (twin)
        return `M220,${WATER_Y} L230,${WATER_Y + 28} L280,${WATER_Y + 28} L290,${WATER_Y} M370,${WATER_Y} L380,${WATER_Y + 28} L430,${WATER_Y + 28} L440,${WATER_Y}`;
      default:
        return `M250,${WATER_Y} L260,${WATER_Y + 30} L350,${WATER_Y + 30} L360,${WATER_Y}`;
    }
  }

  function rudderPath(): string {
    const rx = activeKey === 'joshua-slocum-spray' ? 490 : activeKey === 'robin-knox-johnston-suhaili-1968' ? 480 : 510;
    return `M${rx},${WATER_Y - 4} L${rx - 2},${WATER_Y + 22} L${rx + 8},${WATER_Y + 22} L${rx + 6},${WATER_Y - 4}`;
  }

  // Mast positions and heights vary per vessel
  interface MastDef {
    x: number;
    topY: number;
    label: string;
  }

  function masts(): MastDef[] {
    switch (activeKey) {
      case 'joshua-slocum-spray':
        return [
          { x: 240, topY: 40, label: 'Main' },
          { x: 490, topY: 120, label: 'Mizzen' }
        ];
      case 'francis-chichester-gipsy-moth':
        return [
          { x: 230, topY: 30, label: 'Main' },
          { x: 480, topY: 100, label: 'Mizzen' }
        ];
      case 'bernard-moitessier-the-long-way':
        return [
          { x: 240, topY: 32, label: 'Main' },
          { x: 470, topY: 105, label: 'Mizzen' }
        ];
      case 'robin-knox-johnston-suhaili-1968':
        return [
          { x: 250, topY: 40, label: 'Main' },
          { x: 440, topY: 110, label: 'Mizzen' }
        ];
      default:
        return [{ x: 260, topY: 40, label: 'Main' }];
    }
  }

  // Labels positioned on the SVG
  interface LabelDef {
    x: number;
    y: number;
    text: string;
    lineToX: number;
    lineToY: number;
  }

  function labels(): LabelDef[] {
    const m = masts();
    const mainMast = m[0];
    const result: LabelDef[] = [];

    // Self-steering label (all four had it)
    const sternX = activeKey === 'robin-knox-johnston-suhaili-1968' ? 500 : 530;
    result.push({
      x: sternX + 30, y: WATER_Y - 20,
      text: 'Self-steering',
      lineToX: sternX, lineToY: WATER_Y - 10
    });

    // Keel label
    if (activeKey === 'joshua-slocum-spray') {
      result.push({ x: 310, y: WATER_Y + 48, text: 'Full keel', lineToX: 310, lineToY: WATER_Y + 30 });
    } else if (activeKey === 'francis-chichester-gipsy-moth') {
      result.push({ x: 295, y: WATER_Y + 60, text: 'Deep fin keel', lineToX: 295, lineToY: WATER_Y + 44 });
    } else if (activeKey === 'bernard-moitessier-the-long-way') {
      result.push({ x: 280, y: WATER_Y + 52, text: 'Fin + skeg', lineToX: 280, lineToY: WATER_Y + 34 });
    } else {
      result.push({ x: 330, y: WATER_Y + 48, text: 'Bilge keels', lineToX: 330, lineToY: WATER_Y + 28 });
    }

    // Rig label at masthead
    result.push({
      x: mainMast.x - 60, y: mainMast.topY - 6,
      text: activeKey === 'joshua-slocum-spray' ? 'Gaff rig' : 'Bermuda rig',
      lineToX: mainMast.x, lineToY: mainMast.topY + 10
    });

    // Hull material
    if (activeKey === 'bernard-moitessier-the-long-way') {
      result.push({ x: 120, y: 195, text: 'Steel hull', lineToX: 160, lineToY: 185 });
    } else if (activeKey === 'robin-knox-johnston-suhaili-1968') {
      result.push({ x: 120, y: 195, text: 'Teak planking', lineToX: 170, lineToY: 185 });
    }

    return result;
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-1">
    {v.name}
    <span class="text-sm font-normal text-neutral-500 dark:text-neutral-400 ml-2">({v.skipper}, {v.year})</span>
  </h3>

  <!-- Tab pills -->
  <div class="flex gap-2 mb-4">
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeTab === 'features'
        ? 'text-white shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
      style={activeTab === 'features' ? `background: ${v.color}; border-color: ${v.color};` : ''}
      onclick={() => (activeTab = 'features')}
    >
      Key Features
    </button>
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeTab === 'specs'
        ? 'text-white shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
      style={activeTab === 'specs' ? `background: ${v.color}; border-color: ${v.color};` : ''}
      onclick={() => (activeTab = 'specs')}
    >
      Specifications
    </button>
  </div>

  <div class="flex flex-col lg:flex-row gap-5">
    <!-- SVG vessel profile -->
    <svg viewBox="0 0 {W} {H}" class="w-full max-w-[640px] mx-auto flex-shrink-0" role="img" aria-label="Side profile of {v.name}">
      <defs>
        <linearGradient id="fvp-water" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stop-color="#0c4a6e" stop-opacity="0.3" />
          <stop offset="100%" stop-color="#164e63" stop-opacity="0.5" />
        </linearGradient>
      </defs>

      <!-- Background -->
      <rect width={W} height={H} rx="12" fill="#0c1425" />

      <!-- Water -->
      <rect x="0" y={WATER_Y} width={W} height={H - WATER_Y} fill="url(#fvp-water)" />
      <path d="M0,{WATER_Y + 2} Q40,{WATER_Y - 2} 80,{WATER_Y + 2} Q120,{WATER_Y + 6} 160,{WATER_Y + 2} Q200,{WATER_Y - 2} 240,{WATER_Y + 2} Q280,{WATER_Y + 6} 320,{WATER_Y + 2} Q360,{WATER_Y - 2} 400,{WATER_Y + 2} Q440,{WATER_Y + 6} 480,{WATER_Y + 2} Q520,{WATER_Y - 2} 560,{WATER_Y + 2} Q600,{WATER_Y + 6} 640,{WATER_Y + 2}" stroke="#38bdf8" stroke-width="1" fill="none" opacity="0.25" />

      <!-- Waterline -->
      <line x1="40" y1={WATER_Y} x2={W - 40} y2={WATER_Y} stroke="#38bdf8" stroke-width="0.5" stroke-dasharray="4 4" opacity="0.4" />

      <!-- Hull -->
      <path d={hullPath()} fill="#cbd5e1" stroke="#94a3b8" stroke-width="1.2" />

      <!-- Keel(s) -->
      <path d={keelPath()} fill="#94a3b8" stroke="#78716c" stroke-width="1" />

      <!-- Rudder -->
      <path d={rudderPath()} fill="#78716c" stroke="#78716c" stroke-width="0.8" />

      <!-- Masts, sails, rigging -->
      {#each masts() as mast, i}
        {@const deckY = activeKey === 'joshua-slocum-spray' ? 162 : activeKey === 'robin-knox-johnston-suhaili-1968' ? 166 : activeKey === 'francis-chichester-gipsy-moth' ? 156 : 158}
        {@const boomEndX = mast.x + (i === 0 ? 140 : 80)}

        <!-- Mast -->
        <line x1={mast.x} y1={deckY} x2={mast.x} y2={mast.topY} stroke="#94a3b8" stroke-width={i === 0 ? 3 : 2} />

        <!-- Boom -->
        <line x1={mast.x} y1={deckY - 20} x2={boomEndX} y2={deckY - 18} stroke="#78716c" stroke-width="2" />

        {#if activeKey === 'joshua-slocum-spray' && i === 0}
          <!-- Gaff for Spray's main -->
          <line x1={mast.x} y1={mast.topY + 30} x2={mast.x + 100} y2={mast.topY + 10} stroke="#78716c" stroke-width="2" />
          <!-- Gaff mainsail -->
          <path
            d="M{mast.x + 2},{mast.topY + 30} L{mast.x + 100},{mast.topY + 10} L{boomEndX},{deckY - 18} L{mast.x},{deckY - 20} Z"
            fill={v.color} fill-opacity="0.15" stroke={v.color} stroke-width="1.2"
          />
        {:else}
          <!-- Bermuda mainsail (triangle) -->
          <path
            d="M{mast.x + 2},{mast.topY + 5} Q{mast.x + (boomEndX - mast.x) * 0.6},{(mast.topY + deckY) / 2} {boomEndX},{deckY - 18} L{mast.x},{deckY - 20} Z"
            fill={v.color} fill-opacity="0.15" stroke={v.color} stroke-width="1.2"
          />
        {/if}

        <!-- Forestay (only for first mast) -->
        {#if i === 0}
          {@const bowX = activeKey === 'robin-knox-johnston-suhaili-1968' ? 120 : activeKey === 'joshua-slocum-spray' ? 100 : 80}
          <line x1={mast.x} y1={mast.topY} x2={bowX} y2={deckY} stroke="#94a3b8" stroke-width="0.8" />
          <!-- Headsail -->
          <path
            d="M{mast.x},{mast.topY + 10} Q{(mast.x + bowX) / 2 - 10},{(mast.topY + deckY) / 2} {bowX},{deckY} L{mast.x},{deckY - 30} Z"
            fill={v.color} fill-opacity="0.10" stroke={v.color} stroke-width="1"
          />
        {/if}

        <!-- Mast label -->
        <text x={mast.x} y={mast.topY - 6} text-anchor="middle" fill={v.color} font-size="9" font-weight="600">{mast.label}</text>
      {/each}

      <!-- Feature labels with leader lines -->
      {#each labels() as lbl}
        <line x1={lbl.lineToX} y1={lbl.lineToY} x2={lbl.x} y2={lbl.y} stroke={v.color} stroke-width="0.8" stroke-dasharray="2 2" opacity="0.6" />
        <circle cx={lbl.lineToX} cy={lbl.lineToY} r="2" fill={v.color} />
        <text x={lbl.x} y={lbl.y - 4} text-anchor="middle" fill={v.color} font-size="9" font-weight="600">{lbl.text}</text>
      {/each}

      <!-- Boat name -->
      <text x={W / 2} y={H - 10} text-anchor="middle" fill="#64748b" font-size="12" font-weight="700" font-style="italic">{v.name}</text>
    </svg>

    <!-- Detail panel -->
    <div class="flex-1 min-w-[200px] space-y-3">
      {#if activeTab === 'features'}
        {#each v.features as feat}
          <div class="p-3 rounded-lg border" style="border-color: {v.color}30; background: {v.colorFaint};">
            <h5 class="text-sm font-bold text-neutral-900 dark:text-white flex items-center gap-2">
              <span class="w-2 h-2 rounded-full" style="background: {v.color};"></span>
              {feat.label}
            </h5>
            <p class="text-xs text-neutral-600 dark:text-neutral-300 mt-1 leading-relaxed">{feat.desc}</p>
          </div>
        {/each}
      {:else}
        <div class="p-4 rounded-xl border" style="border-color: {v.color}30; background: {v.colorFaint};">
          <div class="grid grid-cols-2 gap-3">
            {#each [
              ['LOA', v.loa],
              ['Beam', v.beam],
              ['Draft', v.draft],
              ['Rig', v.rig],
              ['Displacement', v.displacement],
              ['Voyage', v.year]
            ] as [label, value]}
              <div>
                <div class="text-xs text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">{label}</div>
                <div class="text-sm font-semibold text-neutral-900 dark:text-white mt-0.5">{value}</div>
              </div>
            {/each}
          </div>
        </div>
        <p class="text-sm text-neutral-600 dark:text-neutral-300 leading-relaxed px-1">{v.story}</p>
      {/if}
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    {v.name} — {v.skipper}'s vessel for one of sailing's greatest voyages
  </figcaption>
</figure>
