<script lang="ts">
  /**
   * Ship Evolution Timeline
   *
   * Horizontal SVG timeline spanning ancient Egypt (-2500) to the AC75 (2021).
   * Ship silhouettes are positioned at their era with click/hover info cards.
   * Drag or scroll to pan along the timeline. Era colour bands provide context.
   * Clickable ships expand to show specs, innovations, and historical significance.
   */

  let containerEl = $state<HTMLDivElement | null>(null);

  // Era bands
  interface Era {
    name: string;
    start: number;
    end: number;
    color: string;
  }

  const ERAS: Era[] = [
    { name: 'Ancient',           start: -3000, end: -200,  color: 'rgba(168,85,247,0.12)' },
    { name: 'Classical',         start: -200,  end: 500,   color: 'rgba(99,102,241,0.10)' },
    { name: 'Medieval / Viking', start: 500,   end: 1200,  color: 'rgba(14,165,233,0.10)' },
    { name: 'Age of Discovery',  start: 1200,  end: 1600,  color: 'rgba(234,179,8,0.12)' },
    { name: 'Age of Sail',       start: 1600,  end: 1870,  color: 'rgba(249,115,22,0.12)' },
    { name: 'Modern Racing',     start: 1870,  end: 2030,  color: 'rgba(16,185,129,0.10)' }
  ];

  // Ship definitions
  interface Ship {
    id: string;
    name: string;
    year: number;
    innovation: string;
    era: string;
    length?: string;
    crew?: string;
    speed?: string;
    armament?: string;
    significance?: string;
  }

  const SHIPS: Ship[] = [
    { id: 'egyptian',    name: 'Egyptian Reed Boat',   year: -2500, innovation: 'Papyrus reed construction; earliest known sailed vessels on the Nile', era: 'Ancient', length: '15-20m', crew: '5-10', speed: '~3 knots', significance: 'Proved that sail power could move cargo and people. The birth of maritime trade on the Nile and Red Sea.' },
    { id: 'phoenician',  name: 'Phoenician Bireme',    year: -800,  innovation: 'Two rows of oars plus sail; dominated Mediterranean trade routes', era: 'Ancient', length: '25-30m', crew: '50-80', speed: '~5 knots', armament: 'Bronze ram', significance: 'Phoenicians became the first true seafarers, establishing trade networks across the entire Mediterranean.' },
    { id: 'trireme',     name: 'Greek Trireme',        year: -480,  innovation: 'Three oar banks with bronze ram; decisive at Salamis', era: 'Ancient', length: '37m', crew: '200', speed: '~7 knots', armament: 'Bronze ram, archers', significance: 'The warship that saved Greek democracy at Salamis (480 BC) and shaped the course of Western civilization.' },
    { id: 'corbita',     name: 'Roman Corbita',        year: -100,  innovation: 'Deep hull cargo vessel; artemon (foresail) improved maneuverability', era: 'Classical', length: '27m', crew: '15-20', speed: '~4-5 knots', significance: 'Enabled Rome to feed its million-strong population with grain shipped from Egypt and North Africa.' },
    { id: 'longship',    name: 'Viking Longship',      year: 900,   innovation: 'Clinker-built, shallow draft; could sail open ocean and navigate rivers', era: 'Medieval / Viking', length: '17-30m', crew: '25-60', speed: '~10 knots', armament: 'Crew weapons', significance: 'Reached North America 500 years before Columbus. Combined ocean-going ability with river access.' },
    { id: 'dhow',        name: 'Arab Dhow',            year: 1000,  innovation: 'Lateen rig enabled close-hauled sailing; Indian Ocean trade mastery', era: 'Medieval / Viking', length: '12-25m', crew: '12-30', speed: '~6-8 knots', significance: 'The lateen sail was a revolutionary advance, enabling ships to sail closer to the wind than square rigs.' },
    { id: 'junk',        name: 'Chinese Junk',         year: 1400,  innovation: 'Watertight compartments, balanced lug sail, stern-mounted rudder', era: 'Age of Discovery', length: '30-120m', crew: '50-300', speed: '~5-8 knots', significance: 'Chinese innovations (rudder, watertight compartments, compass) were centuries ahead of European technology.' },
    { id: 'caravel',     name: 'Portuguese Caravel',   year: 1450,  innovation: 'Lateen rig enabled windward sailing; vessel of exploration', era: 'Age of Discovery', length: '20-30m', crew: '20-30', speed: '~8 knots', armament: '4-6 small cannon', significance: 'Carried Columbus, da Gama, and Magellan. The caravel opened the Age of Discovery.' },
    { id: 'galleon',     name: 'Spanish Galleon',      year: 1550,  innovation: 'Lower forecastle, square rig for trade winds; armed merchantman', era: 'Age of Discovery', length: '30-50m', crew: '200-400', speed: '~8 knots', armament: '30-60 cannon', significance: 'Transported the wealth of the Americas to Spain, creating the first truly global economy.' },
    { id: 'indiaman',    name: 'East Indiaman',        year: 1700,  innovation: 'Large armed trader; carried goods between Europe and Asia', era: 'Age of Sail', length: '50m', crew: '300-400', speed: '~6-8 knots', armament: '30-50 cannon', significance: 'The commercial backbone of European empires. Built like warships but carried trade goods worth fortunes.' },
    { id: 'clipper',     name: 'Clipper Ship',         year: 1850,  innovation: 'Extreme sail area to hull ratio; fastest commercial sailing vessels ever', era: 'Age of Sail', length: '60-70m', crew: '30-50', speed: '~15-20 knots', significance: 'Raced tea from China and wool from Australia. Cutty Sark could sustain 17 knots. The pinnacle of commercial sail.' },
    { id: 'jclass',      name: 'J-Class Yacht',        year: 1930,  innovation: 'Universal Rule racing; 40m+ sloops with massive Bermuda rigs', era: 'Modern Racing', length: '40m+', crew: '30', speed: '~14 knots', significance: 'The most glamorous era of yacht racing. Names like Endeavour and Ranger defined yachting grandeur.' },
    { id: 'twelve',      name: '12-Metre',             year: 1960,  innovation: 'International Rule; sleek meter-class racers dominated the Cup 1958-1987', era: 'Modern Racing', length: '20m', crew: '11', speed: '~12 knots', significance: 'Australia II\'s winged keel ended America\'s 132-year winning streak, the longest in sport.' },
    { id: 'imoca',       name: 'IMOCA 60',             year: 2000,  innovation: 'Canting keel, foiling appendages; built for solo round-the-world racing', era: 'Modern Racing', length: '18.28m', crew: '1-2', speed: '~25+ knots', significance: 'Enabled solo sailors to circumnavigate the globe in under 80 days, averaging 15+ knots.' },
    { id: 'ac75',        name: 'AC75 Foiling',         year: 2021,  innovation: 'Foiling monohull; flies above the water at 50+ knots', era: 'Modern Racing', length: '22.76m', crew: '11', speed: '~50+ knots', significance: 'Reinvented the monohull. A sailing boat that literally flies, combining heritage hull form with radical foiling technology.' }
  ];

  // Timeline geometry
  const YEAR_MIN = -3000;
  const YEAR_MAX = 2050;
  const SVG_W = 3200;
  const SVG_H = 340;
  const TIMELINE_Y = 230;
  const SHIP_Y = 140;

  function yearToX(year: number): number {
    return 60 + ((year - YEAR_MIN) / (YEAR_MAX - YEAR_MIN)) * (SVG_W - 120);
  }

  // Interaction state
  let selectedShip = $state<string | null>(null);
  let hoveredShip = $state<string | null>(null);

  function toggleShip(id: string) {
    selectedShip = selectedShip === id ? null : id;
  }

  const activeShip = $derived(selectedShip ?? hoveredShip);

  // Drag-to-pan
  let isDragging = $state(false);
  let dragStartX = $state(0);
  let scrollStartX = $state(0);

  function onPointerDown(e: PointerEvent) {
    if (!containerEl) return;
    isDragging = true;
    dragStartX = e.clientX;
    scrollStartX = containerEl.scrollLeft;
    containerEl.setPointerCapture(e.pointerId);
  }

  function onPointerMove(e: PointerEvent) {
    if (!isDragging || !containerEl) return;
    const dx = e.clientX - dragStartX;
    containerEl.scrollLeft = scrollStartX - dx;
  }

  function onPointerUp() {
    isDragging = false;
  }

  // Ship silhouette paths
  function shipPath(id: string): string {
    switch (id) {
      case 'egyptian':
        return 'M0,30 Q5,10 15,8 L20,8 L20,0 L22,0 L22,8 L18,6 L24,6 L22,8 L60,8 Q72,10 80,30 Q40,36 0,30 Z M20,8 L20,-18 L22,-18 L22,8 M14,-16 L20,-16 L20,-6 L14,-6 Z';
      case 'phoenician':
        return 'M-5,28 L0,22 L8,18 L12,18 L12,0 L14,0 L14,18 L65,18 L72,22 L75,28 Q38,35 -5,28 Z M12,0 L12,-20 L14,-20 L14,0 M8,-18 L14,-18 L14,-8 L8,-8 Z M5,24 L10,24 M15,24 L20,24 M25,24 L30,24 M35,24 L40,24 M45,24 L50,24 M55,24 L60,24 M65,24 L70,24';
      case 'trireme':
        return 'M-8,26 L-2,20 L5,16 L15,14 L15,-2 L17,-2 L17,14 L68,14 L75,20 L78,26 Q38,34 -8,26 Z M15,-2 L15,-22 L17,-22 L17,-2 M10,-20 L17,-20 L17,-10 L10,-10 Z M2,20 L8,20 M12,20 L18,20 M22,20 L28,20 M32,20 L38,20 M42,20 L48,20 M52,20 L58,20 M62,20 L68,20 M2,24 L8,24 M12,24 L18,24 M22,24 L28,24 M32,24 L38,24 M42,24 L48,24 M52,24 L58,24';
      case 'corbita':
        return 'M2,30 L8,16 L18,10 L65,10 L72,16 L78,30 Q40,38 2,30 Z M35,10 L35,-22 L37,-22 L37,10 M28,-20 L37,-20 L37,-8 L28,-8 Z M15,10 L10,-6 L12,-6 L17,10 M8,-4 L14,-4 L14,2 L8,2 Z';
      case 'longship':
        return 'M-4,24 Q0,16 8,14 L10,4 L12,2 L12,14 L68,14 L72,10 Q76,8 78,4 L78,14 L80,20 Q78,28 70,28 Q40,32 -4,24 Z M38,14 L38,-16 L40,-16 L40,14 M30,-14 L40,-14 L40,-4 L30,-4 Z M10,20 L16,20 M20,20 L26,20 M30,20 L36,20 M42,20 L48,20 M52,20 L58,20 M62,20 L68,20';
      case 'dhow':
        return 'M5,28 L10,18 L20,14 L65,14 L70,10 L72,14 L75,28 Q40,35 5,28 Z M30,14 L26,-22 L28,-22 L32,14 M28,-20 L60,14 L58,14 L26,-20 Z';
      case 'junk':
        return 'M2,28 L6,18 L14,14 L60,14 L66,10 L70,6 L72,14 L75,28 Q38,35 2,28 Z M25,14 L25,-18 L27,-18 L27,14 M18,-16 L34,-16 M18,-10 L34,-10 M18,-4 L34,-4 M18,2 L34,2 M18,8 L34,8 M50,14 L50,-8 L52,-8 L52,14 M46,-6 L56,-6 M46,0 L56,0 M46,6 L56,6';
      case 'caravel':
        return 'M0,28 L6,18 L14,12 L62,12 L68,6 L72,4 L72,12 L76,28 Q38,36 0,28 Z M22,12 L22,-20 L24,-20 L24,12 M24,-18 L50,12 L48,12 L22,-18 Z M50,12 L50,-12 L52,-12 L52,12 M52,-10 L70,12 L68,12 L50,-10 Z';
      case 'galleon':
        return 'M-2,30 L4,20 L12,14 L16,12 L18,8 L20,12 L70,12 L74,6 L78,2 L80,6 L80,12 L84,30 Q42,38 -2,30 Z M24,12 L24,-20 L26,-20 L26,12 M18,-18 L32,-18 L32,-8 L18,-8 Z M48,12 L48,-24 L50,-24 L50,12 M42,-22 L56,-22 L56,-12 L42,-12 M42,-10 L56,-10 L56,0 L42,0 Z M68,12 L68,-10 L70,-10 L70,12 M64,-8 L74,-8 L74,0 L64,0 Z';
      case 'indiaman':
        return 'M-2,30 L6,18 L14,12 L20,10 L22,6 L24,10 L72,10 L76,4 L80,2 L82,4 L82,10 L86,30 Q42,38 -2,30 Z M28,10 L28,-24 L30,-24 L30,10 M22,-22 L36,-22 L36,-12 L22,-12 Z M22,-10 L36,-10 L36,0 L22,0 Z M52,10 L52,-28 L54,-28 L54,10 M46,-26 L60,-26 L60,-16 L46,-16 M46,-14 L60,-14 L60,-4 L46,-4 Z M72,10 L72,-14 L74,-14 L74,10 M68,-12 L78,-12 L78,-2 L68,-2 Z';
      case 'clipper':
        return 'M-6,28 L2,18 L10,12 L14,10 L16,8 L18,10 L76,10 L80,14 L84,28 Q40,36 -6,28 Z M22,10 L22,-30 L24,-30 L24,10 M16,-28 L30,-28 L30,-18 L16,-18 M16,-16 L30,-16 L30,-6 L16,-6 M16,-4 L30,-4 L30,4 L16,4 Z M46,10 L46,-34 L48,-34 L48,10 M40,-32 L54,-32 L54,-22 L40,-22 M40,-20 L54,-20 L54,-10 L40,-10 M40,-8 L54,-8 L54,2 L40,2 Z M68,10 L68,-22 L70,-22 L70,10 M64,-20 L74,-20 L74,-10 L64,-10 M64,-8 L74,-8 L74,2 L64,2 Z';
      case 'jclass':
        return 'M0,26 L6,18 L14,14 L70,14 L78,18 L82,26 Q42,34 0,26 Z M28,14 L28,-34 L30,-34 L30,14 M30,-32 L70,14 L68,14 L28,-32 Z M28,12 L65,10 L65,12 Z';
      case 'twelve':
        return 'M2,24 L8,18 L16,14 L64,14 L72,18 L76,24 Q40,30 2,24 Z M26,14 L26,-30 L28,-30 L28,14 M28,-28 L62,14 L60,14 L26,-28 Z M26,12 L58,10 L58,12 Z';
      case 'imoca':
        return 'M0,22 L6,16 L16,12 L68,12 L76,16 L80,22 Q40,28 0,22 Z M34,12 L34,-32 L36,-32 L36,12 M36,-30 L68,12 L66,12 L34,-30 Z M34,10 L64,8 L64,10 Z M38,24 L38,34 L40,34 L40,24 M8,22 L6,28 L8,28 L10,22 M70,22 L68,28 L70,28 L72,22';
      case 'ac75':
        return 'M6,20 L12,14 L20,12 L62,12 L70,14 L74,20 Q40,26 6,20 Z M36,12 L36,-38 L38,-38 L38,12 M38,-36 L66,12 L64,12 L36,-36 Z M36,10 L62,8 L62,10 Z M14,22 L4,22 L2,24 L4,26 L14,26 L16,22 Z M66,22 L76,22 L78,24 L76,26 L66,26 L64,22 Z';
      default:
        return 'M0,20 L80,20 L80,30 L0,30 Z';
    }
  }

  function shipScale(id: string): number {
    switch (id) {
      case 'egyptian':   return 0.70;
      case 'phoenician': return 0.75;
      case 'trireme':    return 0.80;
      case 'corbita':    return 0.80;
      case 'longship':   return 0.85;
      case 'dhow':       return 0.80;
      case 'junk':       return 0.90;
      case 'caravel':    return 0.85;
      case 'galleon':    return 1.05;
      case 'indiaman':   return 1.10;
      case 'clipper':    return 1.15;
      case 'jclass':     return 1.00;
      case 'twelve':     return 0.90;
      case 'imoca':      return 0.95;
      case 'ac75':       return 0.95;
      default:           return 0.80;
    }
  }

  function shipColor(id: string): string {
    const s = SHIPS.find(s => s.id === id);
    if (!s) return '#94a3b8';
    switch (s.era) {
      case 'Ancient':           return '#a855f7';
      case 'Classical':         return '#6366f1';
      case 'Medieval / Viking': return '#0ea5e9';
      case 'Age of Discovery':  return '#eab308';
      case 'Age of Sail':       return '#f97316';
      case 'Modern Racing':     return '#10b981';
      default:                  return '#94a3b8';
    }
  }

  function formatYear(y: number): string {
    if (y < 0) return `${Math.abs(y)} BC`;
    return `${y} AD`;
  }

  const TICK_YEARS = [-2500, -2000, -1500, -1000, -500, 0, 500, 1000, 1500, 2000];
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-2">
    Evolution of Sailing Vessels
  </h3>
  <p class="text-sm text-neutral-500 dark:text-neutral-400 mb-4">
    Drag to pan. Click a ship to learn about its specifications, innovations, and historical significance.
  </p>

  <!-- Scrollable container -->
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <div
    bind:this={containerEl}
    class="overflow-x-auto cursor-grab active:cursor-grabbing rounded-xl border border-neutral-200 dark:border-neutral-800"
    style="scrollbar-width: thin;"
    onpointerdown={onPointerDown}
    onpointermove={onPointerMove}
    onpointerup={onPointerUp}
    onpointercancel={onPointerUp}
  >
    <svg viewBox="0 0 {SVG_W} {SVG_H}" width={SVG_W} height={SVG_H} class="min-w-[3200px]" role="img" aria-label="Timeline of sailing vessel evolution from 2500 BC to 2021 AD">
      <!-- Background -->
      <rect width={SVG_W} height={SVG_H} rx="12" fill="#0c1425" />

      <!-- Era colour bands -->
      {#each ERAS as era}
        {@const x1 = yearToX(era.start)}
        {@const x2 = yearToX(era.end)}
        <rect x={x1} y="20" width={x2 - x1} height={TIMELINE_Y - 10} fill={era.color} rx="4" />
        <text
          x={(x1 + x2) / 2}
          y="36"
          text-anchor="middle"
          fill="#94a3b8"
          font-size="11"
          font-weight="600"
          opacity="0.7"
        >{era.name}</text>
      {/each}

      <!-- Timeline bar -->
      <line x1="50" y1={TIMELINE_Y} x2={SVG_W - 50} y2={TIMELINE_Y} stroke="#334155" stroke-width="2" />

      <!-- Tick marks -->
      {#each TICK_YEARS as year}
        {@const tx = yearToX(year)}
        <line x1={tx} y1={TIMELINE_Y - 6} x2={tx} y2={TIMELINE_Y + 6} stroke="#475569" stroke-width="1.5" />
        <text x={tx} y={TIMELINE_Y + 22} text-anchor="middle" fill="#64748b" font-size="11">{formatYear(year)}</text>
      {/each}

      <!-- Ships -->
      {#each SHIPS as ship}
        {@const sx = yearToX(ship.year)}
        {@const isActive = activeShip === ship.id}
        {@const sc = shipScale(ship.id)}
        {@const col = shipColor(ship.id)}

        <!-- Vertical connector line -->
        <line
          x1={sx} y1={SHIP_Y + 20 * sc} x2={sx} y2={TIMELINE_Y}
          stroke={isActive ? col : '#334155'}
          stroke-width={isActive ? 1.5 : 0.8}
          stroke-dasharray={isActive ? '0' : '3 3'}
        />

        <!-- Year dot on timeline -->
        <circle cx={sx} cy={TIMELINE_Y} r={isActive ? 5 : 3} fill={isActive ? col : '#475569'} />

        <!-- Ship silhouette group -->
        <!-- svelte-ignore a11y_click_events_have_key_events -->
        <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
        <g
          transform="translate({sx - 40 * sc}, {SHIP_Y - 20 * sc}) scale({sc})"
          class="cursor-pointer transition-opacity duration-200"
          opacity={isActive ? 1 : 0.5}
          onclick={() => toggleShip(ship.id)}
          onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); toggleShip(ship.id); } }}
          onpointerenter={() => (hoveredShip = ship.id)}
          onpointerleave={() => (hoveredShip = null)}
          role="button"
          tabindex="0"
          aria-label="{ship.name} ({formatYear(ship.year)})"
        >
          <path
            d={shipPath(ship.id)}
            fill={isActive ? col : '#64748b'}
            fill-opacity={isActive ? 0.35 : 0.2}
            stroke={isActive ? col : '#64748b'}
            stroke-width="1.2"
            stroke-linejoin="round"
          />
        </g>

        <!-- Ship name label -->
        <text
          x={sx}
          y={SHIP_Y - 28 * sc}
          text-anchor="middle"
          fill={isActive ? col : '#64748b'}
          font-size={isActive ? 12 : 10}
          font-weight={isActive ? '700' : '500'}
          class="transition-all duration-200 pointer-events-none"
        >{ship.name}</text>

        <!-- Year label below ship name -->
        <text
          x={sx}
          y={SHIP_Y - 14 * sc}
          text-anchor="middle"
          fill={isActive ? col : '#64748b'}
          font-size="9"
          opacity={isActive ? 0.9 : 0.6}
          class="pointer-events-none"
        >{formatYear(ship.year)}</text>

        <!-- Info tooltip when active -->
        {#if isActive}
          {@const tooltipW = 260}
          {@const tooltipH = 46}
          {@const tooltipX = Math.max(10, Math.min(sx - tooltipW / 2, SVG_W - tooltipW - 10))}
          {@const tooltipY = TIMELINE_Y + 36}
          <rect
            x={tooltipX}
            y={tooltipY}
            width={tooltipW}
            height={tooltipH}
            rx="8"
            fill="#1e293b"
            stroke={col}
            stroke-width="1"
          />
          <text x={tooltipX + 10} y={tooltipY + 18} fill="#e2e8f0" font-size="11" font-weight="700">{ship.name}</text>
          <text x={tooltipX + 10} y={tooltipY + 34} fill="#94a3b8" font-size="9">
            {ship.innovation.length > 60 ? ship.innovation.slice(0, 58) + '...' : ship.innovation}
          </text>
        {/if}
      {/each}
    </svg>
  </div>

  <!-- Detail card below for selected ship -->
  {#if selectedShip}
    {@const ship = SHIPS.find(s => s.id === selectedShip)}
    {#if ship}
      <div class="mt-4 p-4 rounded-xl border transition-all duration-200" style="border-color: {shipColor(ship.id)}; background: {shipColor(ship.id)}15;">
        <div class="flex items-center gap-2 mb-3">
          <span class="w-3 h-3 rounded-full" style="background: {shipColor(ship.id)};"></span>
          <h4 class="text-base font-bold text-neutral-900 dark:text-white">{ship.name}</h4>
          <span class="text-sm text-neutral-500 dark:text-neutral-400">({formatYear(ship.year)})</span>
          <span class="text-xs px-2 py-0.5 rounded-full ml-auto" style="color: {shipColor(ship.id)}; background: {shipColor(ship.id)}20;">{ship.era}</span>
        </div>

        <!-- Specs grid -->
        {#if ship.length || ship.crew || ship.speed || ship.armament}
          <div class="grid grid-cols-2 sm:grid-cols-4 gap-2 mb-3">
            {#if ship.length}
              <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
                <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Length</div>
                <div class="text-sm font-semibold text-neutral-900 dark:text-white">{ship.length}</div>
              </div>
            {/if}
            {#if ship.crew}
              <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
                <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Crew</div>
                <div class="text-sm font-semibold text-neutral-900 dark:text-white">{ship.crew}</div>
              </div>
            {/if}
            {#if ship.speed}
              <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
                <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Speed</div>
                <div class="text-sm font-semibold text-neutral-900 dark:text-white">{ship.speed}</div>
              </div>
            {/if}
            {#if ship.armament}
              <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
                <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Armament</div>
                <div class="text-sm font-semibold text-neutral-900 dark:text-white">{ship.armament}</div>
              </div>
            {/if}
          </div>
        {/if}

        <div class="space-y-2">
          <div>
            <h5 class="text-xs font-semibold uppercase tracking-wider text-neutral-500 dark:text-neutral-400 mb-1">Key Innovation</h5>
            <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">{ship.innovation}</p>
          </div>
          {#if ship.significance}
            <div>
              <h5 class="text-xs font-semibold uppercase tracking-wider mb-1" style="color: {shipColor(ship.id)}">Historical Significance</h5>
              <p class="text-sm text-neutral-600 dark:text-neutral-300 leading-relaxed">{ship.significance}</p>
            </div>
          {/if}
        </div>
      </div>
    {/if}
  {/if}

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    4,500 years of sailing innovation — from Egyptian reed boats to foiling monohulls
  </figcaption>
</figure>
