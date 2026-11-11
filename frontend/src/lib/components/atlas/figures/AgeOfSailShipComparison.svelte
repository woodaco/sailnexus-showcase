<script lang="ts">
  /**
   * Age of Sail Ship Comparison
   *
   * Side-by-side SVG comparison of Age of Sail ship types drawn to the
   * same scale so the viewer can see relative size differences. Toggle
   * between Caravel, Carrack, Galleon, East Indiaman, Clipper Ship, and
   * Ship of the Line. Each shows a profile silhouette, dimensions, crew,
   * cargo, speed, armament, and key innovation.
   */

  type ShipKey = 'caravel' | 'carrack' | 'galleon' | 'fluyt' | 'frigate' | 'indiaman' | 'clipper' | 'sotl';

  interface ShipType {
    key: ShipKey;
    name: string;
    color: string;
    colorFaint: string;
    era: string;
    lengthFt: number;
    beamFt: number;
    crew: string;
    cargo: string;
    speed: string;
    armament: string;
    innovation: string;
    desc: string;
  }

  const SHIPS: ShipType[] = [
    {
      key: 'caravel',
      name: 'Caravel',
      color: '#eab308',
      colorFaint: 'rgba(234,179,8,0.12)',
      era: '1450s',
      lengthFt: 70,
      beamFt: 20,
      crew: '20-30',
      cargo: '50-60 tons',
      speed: '~8 knots',
      armament: 'Light: 4-6 small cannon',
      innovation: 'Lateen rig enabled windward sailing; the vessel of exploration that opened the Age of Discovery',
      desc: 'Small, fast, maneuverable — ideal for coastal exploration and beating upwind along unknown coasts.'
    },
    {
      key: 'carrack',
      name: 'Carrack',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      era: '1480s-1550s',
      lengthFt: 100,
      beamFt: 33,
      crew: '100-200',
      cargo: '400-600 tons',
      speed: '~5-6 knots',
      armament: '20-40 cannon',
      innovation: 'First true ocean-going cargo ship; high fore/aftcastles for defense; mixed square and lateen rig',
      desc: 'Large, round-hulled trader that could carry heavy cargo and defend itself. The workhorse of early Atlantic trade.'
    },
    {
      key: 'galleon',
      name: 'Galleon',
      color: '#ef4444',
      colorFaint: 'rgba(239,68,68,0.12)',
      era: '1550s-1700s',
      lengthFt: 130,
      beamFt: 35,
      crew: '200-400',
      cargo: '500-800 tons',
      speed: '~8 knots',
      armament: '30-60 cannon on two gun decks',
      innovation: 'Lower forecastle improved sailing ability; purpose-built gun decks created a true warship-trader hybrid',
      desc: 'Refined from the carrack with lower forecastle, longer hull, and dedicated gun decks. Dominated the Spanish treasure fleets.'
    },
    {
      key: 'fluyt',
      name: 'Dutch Fluyt',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      era: '1590s-1700s',
      lengthFt: 110,
      beamFt: 28,
      crew: '20-30',
      cargo: '300-400 tons',
      speed: '~6 knots',
      armament: 'Minimal: 4-8 light cannon',
      innovation: 'Wide hull with narrow deck minimized tolls; small crew via block-and-tackle innovation; the merchant ship that built Dutch maritime supremacy',
      desc: 'Purpose-built for cargo, not war. The fluyt needed a tiny crew for its size, slashing shipping costs and making the Dutch Republic the dominant trading power of the 17th century.'
    },
    {
      key: 'frigate',
      name: 'French Frigate',
      color: '#6366f1',
      colorFaint: 'rgba(99,102,241,0.12)',
      era: '1740s-1860s',
      lengthFt: 150,
      beamFt: 40,
      crew: '250-350',
      cargo: '200 tons (stores)',
      speed: '~12 knots',
      armament: '28-44 cannon on one gun deck',
      innovation: 'Fast single gun deck warship; excellent sailer for scouting, commerce raiding, and independent cruising',
      desc: 'The "eyes of the fleet" — faster than anything they could not fight, and more powerful than anything they could not outrun. The most versatile warship of the Age of Sail.'
    },
    {
      key: 'indiaman',
      name: 'East Indiaman',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      era: '1700s-1830s',
      lengthFt: 170,
      beamFt: 42,
      crew: '300-400',
      cargo: '1,000-1,200 tons',
      speed: '~6-8 knots',
      armament: '30-50 cannon',
      innovation: 'Largest armed trading vessels; carried goods, passengers, and soldiers between Europe and Asia',
      desc: 'Operated by chartered companies (EIC, VOC). Built like warships, armed like frigates, carried cargo like merchantmen.'
    },
    {
      key: 'clipper',
      name: 'Clipper Ship',
      color: '#10b981',
      colorFaint: 'rgba(16,185,129,0.12)',
      era: '1840s-1870s',
      lengthFt: 220,
      beamFt: 40,
      crew: '30-50',
      cargo: '1,000-1,500 tons',
      speed: '~15-20 knots',
      armament: 'None (commercial vessel)',
      innovation: 'Extreme sail area to hull ratio; sharp bow and long waterline for maximum speed; fastest commercial ships ever',
      desc: 'Built for speed over cargo capacity. Raced tea from China and wool from Australia. Cutty Sark could make 17 knots sustained.'
    },
    {
      key: 'sotl',
      name: 'Ship of the Line',
      color: '#a855f7',
      colorFaint: 'rgba(168,85,247,0.12)',
      era: '1650s-1850s',
      lengthFt: 200,
      beamFt: 52,
      crew: '800-900',
      cargo: '300 tons (stores)',
      speed: '~8-10 knots',
      armament: '74-120 cannon on 2-3 gun decks',
      innovation: 'Line-of-battle tactics; massive broadside firepower with 2-3 gun decks; the capital ship of the Age of Sail',
      desc: 'Purpose-built warship. A first-rate like HMS Victory carried 104 guns and over 800 men. Dominated naval warfare for 200 years.'
    }
  ];

  let activeShip = $state<ShipKey>('caravel');
  let compareShip = $state<ShipKey | null>(null);

  const active = $derived(SHIPS.find(s => s.key === activeShip)!);
  const compare = $derived(compareShip ? SHIPS.find(s => s.key === compareShip) ?? null : null);

  // SVG scale: 1 ft = 2 px. Max ship ~220 ft = 440 px
  const SVG_W = 640;
  const SVG_H = 340;
  const WATER_Y = 240;
  const SCALE = 2; // pixels per foot

  function shipWidth(key: ShipKey): number {
    return SHIPS.find(s => s.key === key)!.lengthFt * SCALE;
  }

  // Center the ship horizontally
  function shipX(key: ShipKey): number {
    return (SVG_W - shipWidth(key)) / 2;
  }

  // Ship profile SVG path (all drawn to scale)
  function profilePath(key: ShipKey): string {
    const w = shipWidth(key);
    const x = shipX(key);
    const ship = SHIPS.find(s => s.key === key)!;
    const beamH = ship.beamFt * 0.7; // visual beam height
    const deckY = WATER_Y - beamH;
    const castleH = beamH * 0.4;

    switch (key) {
      case 'caravel':
        return `M${x},${WATER_Y} L${x + 10},${deckY + 10} L${x + 25},${deckY}
                L${x + w - 20},${deckY} L${x + w - 10},${deckY - castleH * 0.8}
                L${x + w},${deckY - castleH * 0.8} L${x + w},${deckY}
                L${x + w + 8},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 12} ${x},${WATER_Y} Z`;
      case 'carrack':
        return `M${x},${WATER_Y} L${x + 10},${deckY + 5} L${x + 15},${deckY - castleH}
                L${x + 40},${deckY - castleH} L${x + 45},${deckY}
                L${x + w - 35},${deckY} L${x + w - 30},${deckY - castleH * 1.2}
                L${x + w},${deckY - castleH * 1.2} L${x + w},${deckY}
                L${x + w + 8},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 14} ${x},${WATER_Y} Z`;
      case 'galleon':
        return `M${x},${WATER_Y} L${x + 12},${deckY + 5} L${x + 20},${deckY - castleH * 0.5}
                L${x + 50},${deckY - castleH * 0.5} L${x + 55},${deckY}
                L${x + w - 40},${deckY} L${x + w - 35},${deckY - castleH * 1.1}
                L${x + w},${deckY - castleH * 1.1} L${x + w + 5},${deckY}
                L${x + w + 10},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 14} ${x},${WATER_Y} Z`;
      case 'fluyt':
        return `M${x},${WATER_Y} L${x + 8},${deckY + 5} L${x + 15},${deckY}
                L${x + w - 15},${deckY} L${x + w - 8},${deckY - castleH * 0.4}
                L${x + w},${deckY - castleH * 0.4} L${x + w + 5},${deckY}
                L${x + w + 10},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 16} ${x},${WATER_Y} Z`;
      case 'frigate':
        return `M${x - 5},${WATER_Y} L${x + 10},${deckY + 5} L${x + 18},${deckY}
                L${x + w - 12},${deckY} L${x + w - 8},${deckY - castleH * 0.5}
                L${x + w},${deckY - castleH * 0.5} L${x + w + 5},${deckY}
                L${x + w + 10},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 14} ${x - 5},${WATER_Y} Z`;
      case 'indiaman':
        return `M${x},${WATER_Y} L${x + 15},${deckY + 5} L${x + 25},${deckY - castleH * 0.3}
                L${x + 60},${deckY - castleH * 0.3} L${x + 65},${deckY}
                L${x + w - 45},${deckY} L${x + w - 40},${deckY - castleH * 0.9}
                L${x + w},${deckY - castleH * 0.9} L${x + w + 5},${deckY}
                L${x + w + 12},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 16} ${x},${WATER_Y} Z`;
      case 'clipper':
        return `M${x - 10},${WATER_Y} L${x + 8},${deckY + 8} L${x + 20},${deckY}
                L${x + w - 10},${deckY} L${x + w},${deckY + 5}
                L${x + w + 10},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 10} ${x - 10},${WATER_Y} Z`;
      case 'sotl':
        return `M${x},${WATER_Y} L${x + 15},${deckY + 5}
                L${x + 20},${deckY - castleH * 0.4} L${x + 55},${deckY - castleH * 0.4}
                L${x + 60},${deckY}
                L${x + w - 50},${deckY} L${x + w - 45},${deckY - castleH * 0.8}
                L${x + w},${deckY - castleH * 0.8} L${x + w + 5},${deckY}
                L${x + w + 12},${WATER_Y}
                Q${x + w / 2},${WATER_Y + 16} ${x},${WATER_Y} Z`;
      default:
        return '';
    }
  }

  // Mast positions (relative to ship start)
  function mastPositions(key: ShipKey): { rx: number; h: number }[] {
    const w = shipWidth(key);
    switch (key) {
      case 'caravel':
        return [{ rx: 0.30, h: 90 }, { rx: 0.60, h: 80 }];
      case 'carrack':
        return [{ rx: 0.25, h: 110 }, { rx: 0.50, h: 120 }, { rx: 0.75, h: 80 }];
      case 'galleon':
        return [{ rx: 0.22, h: 100 }, { rx: 0.42, h: 130 }, { rx: 0.62, h: 120 }, { rx: 0.82, h: 80 }];
      case 'fluyt':
        return [{ rx: 0.22, h: 100 }, { rx: 0.48, h: 115 }, { rx: 0.75, h: 80 }];
      case 'frigate':
        return [{ rx: 0.20, h: 115 }, { rx: 0.45, h: 140 }, { rx: 0.70, h: 130 }, { rx: 0.88, h: 85 }];
      case 'indiaman':
        return [{ rx: 0.20, h: 110 }, { rx: 0.42, h: 140 }, { rx: 0.65, h: 130 }, { rx: 0.85, h: 90 }];
      case 'clipper':
        return [{ rx: 0.18, h: 130 }, { rx: 0.40, h: 160 }, { rx: 0.62, h: 155 }, { rx: 0.82, h: 110 }];
      case 'sotl':
        return [{ rx: 0.20, h: 120 }, { rx: 0.45, h: 150 }, { rx: 0.70, h: 140 }, { rx: 0.88, h: 90 }];
      default:
        return [];
    }
  }

  // Dimension line helper
  function dimLineY(): number {
    return WATER_Y + 28;
  }

  // Derived layout values for the active ship (used in SVG)
  const ax = $derived(shipX(activeShip));
  const aw = $derived(shipWidth(activeShip));
  const tallestMast = $derived(mastPositions(activeShip).reduce((m, p) => Math.max(m, p.h), 0));
  const activeDeckY = $derived(WATER_Y - active.beamFt * 0.7);
  const scaleRefW = 100 * SCALE;

  // Speed bar chart
  function speedKnots(key: ShipKey): number {
    switch (key) {
      case 'caravel':  return 8;
      case 'carrack':  return 5.5;
      case 'galleon':  return 8;
      case 'fluyt':    return 6;
      case 'frigate':  return 12;
      case 'indiaman': return 7;
      case 'clipper':  return 17;
      case 'sotl':     return 9;
      default:         return 5;
    }
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Age of Sail Ship Comparison
  </h3>

  <!-- Ship toggle pills -->
  <div class="flex flex-wrap gap-2 mb-2">
    {#each SHIPS as ship}
      <button type="button"
        class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeShip === ship.key
          ? 'text-white shadow-md'
          : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
        style={activeShip === ship.key ? `background: ${ship.color}; border-color: ${ship.color};` : ''}
        onclick={() => { activeShip = ship.key; compareShip = null; }}
      >
        {ship.name}
      </button>
    {/each}
  </div>

  <!-- Compare toggle -->
  <div class="flex flex-wrap gap-2 mb-5">
    <span class="text-xs text-neutral-500 dark:text-neutral-400 self-center mr-1">Compare with:</span>
    {#each SHIPS.filter(s => s.key !== activeShip) as ship}
      <button type="button"
        class="px-2 py-1 rounded-full text-[10px] font-medium transition-all duration-200 border {compareShip === ship.key
          ? 'text-white'
          : 'text-neutral-400 border-neutral-700 hover:border-neutral-500'}"
        style={compareShip === ship.key ? `background: ${ship.color}; border-color: ${ship.color};` : ''}
        onclick={() => (compareShip = compareShip === ship.key ? null : ship.key)}
      >
        {ship.name}
      </button>
    {/each}
  </div>

  <!-- SVG Profile -->
  <svg viewBox="0 0 {SVG_W} {SVG_H}" class="w-full max-w-[640px] mx-auto" role="img" aria-label="Scale comparison of Age of Sail ship types">
    <defs>
      <linearGradient id="aos-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0c4a6e" stop-opacity="0.25" />
        <stop offset="100%" stop-color="#164e63" stop-opacity="0.45" />
      </linearGradient>
    </defs>

    <!-- Background -->
    <rect width={SVG_W} height={SVG_H} rx="12" fill="#0c1425" />

    <!-- Water -->
    <rect x="0" y={WATER_Y} width={SVG_W} height={SVG_H - WATER_Y} fill="url(#aos-water)" />
    <path d="M0,{WATER_Y + 2} Q40,{WATER_Y - 2} 80,{WATER_Y + 2} Q120,{WATER_Y + 6} 160,{WATER_Y + 2} Q200,{WATER_Y - 2} 240,{WATER_Y + 2} Q280,{WATER_Y + 6} 320,{WATER_Y + 2} Q360,{WATER_Y - 2} 400,{WATER_Y + 2} Q440,{WATER_Y + 6} 480,{WATER_Y + 2} Q520,{WATER_Y - 2} 560,{WATER_Y + 2} Q600,{WATER_Y + 6} 640,{WATER_Y + 2}" stroke="#38bdf8" stroke-width="0.8" fill="none" opacity="0.2" />

    <!-- Compare ship (ghost) -->
    {#if compare}
      {@const ckey = compare.key}
      <path d={profilePath(ckey)} fill={compare.color} fill-opacity="0.08" stroke={compare.color} stroke-width="1" stroke-dasharray="4 3" opacity="0.5" />
      {#each mastPositions(ckey) as mast}
        {@const mx = shipX(ckey) + mast.rx * shipWidth(ckey)}
        {@const deckY = WATER_Y - SHIPS.find(s => s.key === ckey)!.beamFt * 0.7}
        <line x1={mx} y1={deckY} x2={mx} y2={deckY - mast.h} stroke={compare.color} stroke-width="1" opacity="0.3" />
      {/each}
      <!-- Ghost label -->
      <text x={shipX(ckey) + shipWidth(ckey) / 2} y={WATER_Y - SHIPS.find(s => s.key === ckey)!.beamFt * 0.7 - mastPositions(ckey).reduce((m, p) => Math.max(m, p.h), 0) - 8}
        text-anchor="middle" fill={compare.color} font-size="10" font-weight="600" opacity="0.5">{compare.name}</text>
    {/if}

    <!-- Active ship hull -->
    <path d={profilePath(activeShip)} fill="#cbd5e1" stroke={active.color} stroke-width="1.5" />

    <!-- Masts and sails -->
    {#each mastPositions(activeShip) as mast, i}
      {@const mx = shipX(activeShip) + mast.rx * shipWidth(activeShip)}
      {@const deckY = WATER_Y - active.beamFt * 0.7}
      {@const mastTop = deckY - mast.h}
      {@const sailW = mast.h * 0.45}

      <!-- Mast -->
      <line x1={mx} y1={deckY} x2={mx} y2={mastTop} stroke="#94a3b8" stroke-width="2" />

      <!-- Square sail(s) on each mast -->
      <rect x={mx - sailW / 2} y={mastTop + 8} width={sailW} height={mast.h * 0.35}
        fill={active.color} fill-opacity="0.12" stroke={active.color} stroke-width="0.8" rx="2" />
      {#if mast.h > 100}
        <rect x={mx - sailW * 0.45} y={mastTop + 8 + mast.h * 0.38} width={sailW * 0.9} height={mast.h * 0.30}
          fill={active.color} fill-opacity="0.08" stroke={active.color} stroke-width="0.6" rx="2" />
      {/if}

      <!-- Yard arms -->
      <line x1={mx - sailW / 2} y1={mastTop + 8} x2={mx + sailW / 2} y2={mastTop + 8} stroke="#78716c" stroke-width="1.5" />
    {/each}

    <!-- Dimension line (LOA) -->
    <line x1={ax} y1={dimLineY()} x2={ax + aw} y2={dimLineY()} stroke={active.color} stroke-width="1" />
    <line x1={ax} y1={dimLineY() - 4} x2={ax} y2={dimLineY() + 4} stroke={active.color} stroke-width="1" />
    <line x1={ax + aw} y1={dimLineY() - 4} x2={ax + aw} y2={dimLineY() + 4} stroke={active.color} stroke-width="1" />
    <text x={ax + aw / 2} y={dimLineY() + 16} text-anchor="middle" fill={active.color} font-size="10" font-weight="600">
      {active.lengthFt} ft
    </text>

    <!-- Ship name at top -->
    <text
      x={ax + aw / 2}
      y={activeDeckY - tallestMast - 12}
      text-anchor="middle"
      fill={active.color}
      font-size="13"
      font-weight="700"
    >{active.name}</text>
    <text
      x={ax + aw / 2}
      y={activeDeckY - tallestMast + 2}
      text-anchor="middle"
      fill="#64748b"
      font-size="9"
    >{active.era}</text>

    <!-- Scale reference -->
    <line x1={20} y1={SVG_H - 16} x2={20 + scaleRefW} y2={SVG_H - 16} stroke="#475569" stroke-width="1" />
    <line x1={20} y1={SVG_H - 20} x2={20} y2={SVG_H - 12} stroke="#475569" stroke-width="1" />
    <line x1={20 + scaleRefW} y1={SVG_H - 20} x2={20 + scaleRefW} y2={SVG_H - 12} stroke="#475569" stroke-width="1" />
    <text x={20 + scaleRefW / 2} y={SVG_H - 6} text-anchor="middle" fill="#475569" font-size="8">100 ft scale</text>
  </svg>

  <!-- Detail panel -->
  <div class="mt-5 flex flex-col lg:flex-row gap-5">
    <!-- Stats grid -->
    <div class="flex-1 p-4 rounded-xl border" style="border-color: {active.color}30; background: {active.colorFaint};">
      <h4 class="text-base font-bold text-neutral-900 dark:text-white flex items-center gap-2 mb-3">
        <span class="w-3 h-3 rounded-full" style="background: {active.color};"></span>
        {active.name}
      </h4>
      <div class="grid grid-cols-2 sm:grid-cols-3 gap-3 text-sm">
        {#each [
          ['Length', `${active.lengthFt} ft`],
          ['Beam', `${active.beamFt} ft`],
          ['Crew', active.crew],
          ['Cargo', active.cargo],
          ['Speed', active.speed],
          ['Armament', active.armament]
        ] as [label, value]}
          <div>
            <div class="text-xs text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">{label}</div>
            <div class="font-medium text-neutral-900 dark:text-white mt-0.5">{value}</div>
          </div>
        {/each}
      </div>
    </div>

    <!-- Innovation callout -->
    <div class="flex-1 space-y-3">
      <div class="p-4 rounded-xl border border-neutral-200 dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-900">
        <h5 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-2">Key Innovation</h5>
        <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">{active.innovation}</p>
      </div>
      <p class="text-sm text-neutral-600 dark:text-neutral-300 leading-relaxed px-1">{active.desc}</p>

      <!-- Speed comparison mini bar chart -->
      <div class="px-1">
        <h5 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-2">Speed Comparison</h5>
        <div class="space-y-1.5">
          {#each SHIPS as ship}
            {@const barW = (speedKnots(ship.key) / 20) * 100}
            <div class="flex items-center gap-2">
              <span class="text-[10px] w-24 text-right text-neutral-500 dark:text-neutral-400 flex-shrink-0">{ship.name}</span>
              <div class="flex-1 h-3 bg-neutral-800 rounded-full overflow-hidden">
                <div
                  class="h-full rounded-full transition-all duration-300"
                  style="width: {barW}%; background: {ship.key === activeShip ? ship.color : '#475569'};"
                ></div>
              </div>
              <span class="text-[10px] text-neutral-500 dark:text-neutral-400 w-10">{speedKnots(ship.key)} kt</span>
            </div>
          {/each}
        </div>
      </div>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    All ships drawn to the same scale — select a type to compare dimensions, capabilities, and innovations
  </figcaption>
</figure>
