<script lang="ts">
  /**
   * Marine Electrical System Diagram
   *
   * Simplified wiring schematic showing charging sources (alternator,
   * solar, shore power), battery banks (house + start), distribution
   * (bus bar, panel, inverter), and the battery switch. Color-coded:
   * DC = blue, AC = red, charging = green. Hover to highlight sections.
   *
   * INTERACTIVE: Clickable circuit components with amp draw calculations.
   * Toggle circuits on/off, see running total of amp hours, and wire
   * sizing alerts. Overloaded circuits highlighted in red.
   */

  type SectionKey = 'charging' | 'batteries' | 'dc-distribution' | 'ac';

  interface SectionInfo {
    key: SectionKey;
    label: string;
    color: string;
    fill: string;
    desc: string;
  }

  const SECTIONS: SectionInfo[] = [
    {
      key: 'charging',
      label: 'Charging Sources',
      color: '#22c55e',
      fill: 'rgba(34,197,94,0.12)',
      desc: 'Multiple sources keep batteries topped up: the engine alternator (primary when motoring), solar panels via MPPT controller (passive/always-on), and shore power charger when plugged in at a marina.'
    },
    {
      key: 'batteries',
      label: 'Battery Banks',
      color: '#f59e0b',
      fill: 'rgba(245,158,11,0.12)',
      desc: 'Separate house bank (deep-cycle, runs lights/instruments/fridge) and start battery (cranking amps for the engine). A battery switch isolates or combines them. Lithium (LiFePO4) is increasingly popular for house banks due to higher usable capacity.'
    },
    {
      key: 'dc-distribution',
      label: 'DC Distribution (12V/24V)',
      color: '#3b82f6',
      fill: 'rgba(59,130,246,0.12)',
      desc: 'From the main bus bar, DC power is distributed through a fused panel to individual circuits: navigation instruments, VHF radio, cabin lights, bilge pump, refrigeration, autopilot, and anchor windlass.'
    },
    {
      key: 'ac',
      label: 'AC Power (120V/240V)',
      color: '#ef4444',
      fill: 'rgba(239,68,68,0.12)',
      desc: 'An inverter converts 12V DC to 120V AC for household appliances (microwave, chargers, watermaker). Shore power also provides AC directly. An AC panel distributes to outlets. Proper grounding and GFI protection are critical for safety.'
    }
  ];

  interface ElecComponent {
    id: string;
    name: string;
    section: SectionKey;
    x: number;
    y: number;
    w: number;
    h: number;
    desc: string;
  }

  const ELEC_COMPONENTS: ElecComponent[] = [
    // Charging sources
    { id: 'alternator',     name: 'Alternator',       section: 'charging', x: 20,  y: 30,  w: 72, h: 26, desc: 'Engine-driven generator. Typical output 60-120A. Primary charging source when motoring.' },
    { id: 'charge-ctrl',    name: 'Ext. Regulator',   section: 'charging', x: 20,  y: 72,  w: 72, h: 26, desc: 'External smart regulator replaces internal regulator for multi-stage (bulk/absorb/float) charging profiles.' },
    { id: 'solar',          name: 'Solar Panels',     section: 'charging', x: 120, y: 30,  w: 72, h: 26, desc: 'Photovoltaic panels on bimini or davits. Typical 200-600W total on a cruising boat.' },
    { id: 'mppt',           name: 'MPPT Controller',  section: 'charging', x: 120, y: 72,  w: 72, h: 26, desc: 'Maximum Power Point Tracking controller optimizes solar panel output. More efficient than PWM controllers.' },
    { id: 'shore-plug',     name: 'Shore Power Inlet', section: 'charging', x: 220, y: 30,  w: 76, h: 26, desc: '30A or 50A inlet connection to marina power pedestal. Provides AC directly and charges batteries.' },
    { id: 'charger',        name: 'Battery Charger',  section: 'charging', x: 220, y: 72,  w: 76, h: 26, desc: 'Converts shore AC to DC for battery charging. Smart chargers provide multi-stage profiles. Typical 40-60A output.' },

    // Batteries
    { id: 'batt-switch',    name: 'Battery Switch',   section: 'batteries', x: 155, y: 130, w: 76, h: 26, desc: 'Master switch: Off / 1 (house) / 2 (start) / Both. Isolates banks for maintenance or emergency combining.' },
    { id: 'house-bank',     name: 'House Bank',       section: 'batteries', x: 55,  y: 130, w: 76, h: 26, desc: 'Deep-cycle batteries (AGM or LiFePO4). Runs all DC loads. Typical 400-800Ah on a cruising boat.' },
    { id: 'start-batt',     name: 'Start Battery',    section: 'batteries', x: 268, y: 130, w: 76, h: 26, desc: 'Cranking battery dedicated to engine starting. Keep isolated from house loads so you can always start the engine.' },

    // DC distribution
    { id: 'main-fuse',      name: 'Main Fuse/Breaker', section: 'dc-distribution', x: 120, y: 168, w: 78, h: 16, desc: 'ABYC E-11 requires overcurrent protection within 7 inches (18 cm) of the battery positive terminal. This ANL or MRBF fuse protects the entire DC bus from a short circuit. Size to the wire ampacity, not the load.' },
    { id: 'bus-bar',        name: 'Main Bus Bar',     section: 'dc-distribution', x: 120, y: 188, w: 78, h: 24, desc: 'Central connection point where battery output is distributed to all DC circuits. Heavy copper bar with multiple studs.' },
    { id: 'dc-panel',       name: 'DC Panel',         section: 'dc-distribution', x: 50,  y: 228, w: 78, h: 26, desc: 'Fused distribution panel with circuit breakers for each DC load: nav lights, instruments, VHF, bilge pump, fridge, etc.' },
    { id: 'dc-loads',       name: 'DC Loads',         section: 'dc-distribution', x: 50,  y: 270, w: 78, h: 22, desc: 'All 12V/24V equipment: navigation instruments, autopilot, VHF radio, cabin lights, bilge pump, refrigeration, windlass.' },

    // AC
    { id: 'inverter',       name: 'Inverter',         section: 'ac', x: 230, y: 188, w: 78, h: 24, desc: 'Converts 12V DC to 120V AC. Pure sine wave type required for sensitive electronics. Typical 2000-3000W for cruising.' },
    { id: 'ac-panel',       name: 'AC Panel',         section: 'ac', x: 300, y: 228, w: 72, h: 26, desc: 'AC breaker panel distributes 120V to outlets with GFI protection. Separate bus for shore power and inverter power.' },
    { id: 'ac-loads',       name: 'AC Loads',         section: 'ac', x: 300, y: 270, w: 72, h: 22, desc: 'Household appliances: microwave, battery chargers, watermaker, air conditioning, washing machine, power tools.' },
  ];

  // DC Circuit load calculator
  interface DCCircuit {
    name: string;
    amps: number;
    enabled: boolean;
    wireGauge: string;
    category: string;
  }

  let circuits: DCCircuit[] = $state([
    { name: 'GPS / Chartplotter', amps: 1.5, enabled: true, wireGauge: '16 AWG', category: 'Navigation' },
    { name: 'Autopilot', amps: 5, enabled: false, wireGauge: '12 AWG', category: 'Navigation' },
    { name: 'Refrigeration', amps: 8, enabled: true, wireGauge: '10 AWG', category: 'Galley' },
    { name: 'Nav Lights', amps: 2, enabled: true, wireGauge: '14 AWG', category: 'Lighting' },
    { name: 'Cabin Lights', amps: 3, enabled: true, wireGauge: '14 AWG', category: 'Lighting' },
    { name: 'VHF Radio (receive)', amps: 1, enabled: true, wireGauge: '16 AWG', category: 'Communication' },
    { name: 'VHF Radio (transmit)', amps: 6, enabled: false, wireGauge: '12 AWG', category: 'Communication' },
    { name: 'Bilge Pump', amps: 4, enabled: false, wireGauge: '12 AWG', category: 'Safety' },
    { name: 'Anchor Windlass', amps: 80, enabled: false, wireGauge: '4 AWG', category: 'Deck' },
    { name: 'Watermaker', amps: 15, enabled: false, wireGauge: '8 AWG', category: 'Systems' },
    { name: 'SSB Radio', amps: 25, enabled: false, wireGauge: '8 AWG', category: 'Communication' },
    { name: 'Instrument Displays', amps: 0.5, enabled: true, wireGauge: '16 AWG', category: 'Navigation' },
  ]);

  const totalAmps = $derived(circuits.filter(c => c.enabled).reduce((sum, c) => sum + c.amps, 0));
  const dailyAmpHours = $derived(totalAmps * 24);
  const HOUSE_BANK_AH = 400;
  const isOverloaded = $derived(totalAmps > 50);
  const hoursToFlat = $derived(totalAmps > 0 ? Math.round((HOUSE_BANK_AH * 0.5) / totalAmps) : Infinity);

  let activeSection = $state<SectionKey | null>(null);
  let activeComp = $state<string | null>(null);
  let showLoadCalc = $state(false);

  const BG = '#0c1425';

  function compSection(id: string): SectionKey {
    return ELEC_COMPONENTS.find(c => c.id === id)!.section;
  }

  function sectionInfo(key: SectionKey): SectionInfo {
    return SECTIONS.find(s => s.key === key)!;
  }

  function isHighlighted(comp: ElecComponent): boolean {
    if (activeComp === comp.id) return true;
    if (activeSection && comp.section === activeSection) return true;
    if (activeComp && comp.section === compSection(activeComp)) return true;
    return false;
  }

  function handleCompEnter(id: string) {
    activeComp = id;
    activeSection = compSection(id);
  }

  function handleCompLeave() {
    activeComp = null;
    activeSection = null;
  }

  function toggleCircuit(idx: number) {
    circuits[idx].enabled = !circuits[idx].enabled;
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Marine Electrical System — Wiring Schematic
  </h3>

  <!-- Mode toggle -->
  <div class="flex items-center gap-3 mb-4">
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {!showLoadCalc
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => (showLoadCalc = false)}
    >
      System Diagram
    </button>
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {showLoadCalc
        ? 'text-white bg-ocean-600 border-ocean-600 shadow-md'
        : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400'}"
      onclick={() => (showLoadCalc = true)}
    >
      Load Calculator
    </button>
  </div>

  {#if !showLoadCalc}
    <!-- Section filter pills -->
    <div class="flex flex-wrap gap-2 mb-5">
      <button type="button"
        class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {!activeSection
          ? 'text-white bg-neutral-600 border-neutral-600 shadow-md'
          : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
        onclick={() => { activeSection = null; activeComp = null; }}
      >
        All Systems
      </button>
      {#each SECTIONS as sec}
        <button type="button"
          class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeSection === sec.key
            ? 'text-white shadow-md'
            : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
          style={activeSection === sec.key ? `background: ${sec.color}; border-color: ${sec.color};` : ''}
          onclick={() => { activeSection = sec.key; activeComp = null; }}
        >
          {sec.label}
        </button>
      {/each}
    </div>

    <div class="flex flex-col lg:flex-row gap-5">
      <svg viewBox="0 0 420 305" class="w-full max-w-[540px] mx-auto flex-shrink-0" role="img" aria-label="Marine electrical system schematic showing charging sources, batteries, DC distribution, and AC power">
        <defs>
          <marker id="elec-arr-green" markerWidth="6" markerHeight="5" refX="6" refY="2.5" orient="auto">
            <polygon points="0 0, 6 2.5, 0 5" fill="#22c55e" />
          </marker>
          <marker id="elec-arr-amber" markerWidth="6" markerHeight="5" refX="6" refY="2.5" orient="auto">
            <polygon points="0 0, 6 2.5, 0 5" fill="#f59e0b" />
          </marker>
          <marker id="elec-arr-blue" markerWidth="6" markerHeight="5" refX="6" refY="2.5" orient="auto">
            <polygon points="0 0, 6 2.5, 0 5" fill="#3b82f6" />
          </marker>
          <marker id="elec-arr-red" markerWidth="6" markerHeight="5" refX="6" refY="2.5" orient="auto">
            <polygon points="0 0, 6 2.5, 0 5" fill="#ef4444" />
          </marker>
        </defs>

        <!-- Background -->
        <rect width="420" height="305" rx="12" fill={BG} />

        <!-- Section background highlights -->
        <rect x="12" y="18" width="296" height="92" rx="6" fill="none" stroke="#22c55e" stroke-width={activeSection === 'charging' ? 1.5 : 0.5} stroke-dasharray="4 3" opacity={activeSection === 'charging' ? 0.6 : 0.2} />
        <text x="18" y="14" fill="#22c55e" font-size="7" font-weight="600" opacity="0.6">CHARGING SOURCES</text>

        <rect x="42" y="120" width="314" height="46" rx="6" fill="none" stroke="#f59e0b" stroke-width={activeSection === 'batteries' ? 1.5 : 0.5} stroke-dasharray="4 3" opacity={activeSection === 'batteries' ? 0.6 : 0.2} />
        <text x="48" y="117" fill="#f59e0b" font-size="7" font-weight="600" opacity="0.6">BATTERY BANKS</text>

        <rect x="38" y="162" width="170" height="138" rx="6" fill="none" stroke="#3b82f6" stroke-width={activeSection === 'dc-distribution' ? 1.5 : 0.5} stroke-dasharray="4 3" opacity={activeSection === 'dc-distribution' ? 0.6 : 0.2} />
        <text x="44" y="159" fill="#3b82f6" font-size="7" font-weight="600" opacity="0.6">DC DISTRIBUTION</text>

        <rect x="218" y="178" width="168" height="122" rx="6" fill="none" stroke="#ef4444" stroke-width={activeSection === 'ac' ? 1.5 : 0.5} stroke-dasharray="4 3" opacity={activeSection === 'ac' ? 0.6 : 0.2} />
        <text x="224" y="175" fill="#ef4444" font-size="7" font-weight="600" opacity="0.6">AC POWER</text>

        <!-- Connection lines -->
        <line x1="56" y1="56" x2="56" y2="72" stroke="#22c55e" stroke-width="1.2" marker-end="url(#elec-arr-green)" />
        <line x1="56" y1="98" x2="56" y2="115" stroke="#22c55e" stroke-width="1.2" />
        <line x1="56" y1="115" x2="93" y2="130" stroke="#22c55e" stroke-width="1.2" marker-end="url(#elec-arr-green)" />
        <line x1="156" y1="56" x2="156" y2="72" stroke="#22c55e" stroke-width="1.2" marker-end="url(#elec-arr-green)" />
        <line x1="156" y1="98" x2="156" y2="115" stroke="#22c55e" stroke-width="1.2" />
        <line x1="156" y1="115" x2="120" y2="130" stroke="#22c55e" stroke-width="1.2" marker-end="url(#elec-arr-green)" />
        <line x1="258" y1="56" x2="258" y2="72" stroke="#22c55e" stroke-width="1.2" marker-end="url(#elec-arr-green)" />
        <line x1="258" y1="98" x2="258" y2="115" stroke="#22c55e" stroke-width="1.2" />
        <line x1="258" y1="115" x2="130" y2="130" stroke="#22c55e" stroke-width="1.2" marker-end="url(#elec-arr-green)" />
        <line x1="131" y1="143" x2="155" y2="143" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#elec-arr-amber)" />
        <line x1="231" y1="143" x2="268" y2="143" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#elec-arr-amber)" stroke-dasharray="4 2" />
        <line x1="193" y1="156" x2="159" y2="168" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#elec-arr-blue)" />
        <line x1="159" y1="184" x2="159" y2="188" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#elec-arr-blue)" />
        <!-- ABYC E-11 annotation: fuse within 7" of battery -->
        <text x="75" y="179" fill="#ef4444" font-size="5.5" font-weight="600" opacity="0.8">ABYC E-11: Fuse within 7" of battery</text>
        <line x1="130" y1="212" x2="105" y2="228" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#elec-arr-blue)" />
        <line x1="89" y1="254" x2="89" y2="270" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#elec-arr-blue)" />
        <line x1="198" y1="200" x2="230" y2="200" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#elec-arr-blue)" />
        <text x="214" y="196" fill="#94a3b8" font-size="6" text-anchor="middle">DC-AC</text>
        <line x1="308" y1="200" x2="336" y2="228" stroke="#ef4444" stroke-width="1.5" marker-end="url(#elec-arr-red)" />
        <polyline points="296,56 380,56 380,241 372,241" fill="none" stroke="#ef4444" stroke-width="1.2" stroke-dasharray="3 2" marker-end="url(#elec-arr-red)" />
        <text x="385" y="150" fill="#ef4444" font-size="6" transform="rotate(90, 385, 150)">Shore AC</text>
        <line x1="336" y1="254" x2="336" y2="270" stroke="#ef4444" stroke-width="1.5" marker-end="url(#elec-arr-red)" />

        <!-- Component boxes -->
        {#each ELEC_COMPONENTS as comp}
          {@const sec = sectionInfo(comp.section)}
          {@const active = activeComp === comp.id}
          {@const hl = isHighlighted(comp)}
          <!-- svelte-ignore a11y_no_static_element_interactions -->
          <g
            class="cursor-pointer"
            onmouseenter={() => handleCompEnter(comp.id)}
            onmouseleave={handleCompLeave}
          >
            <rect
              x={comp.x}
              y={comp.y}
              width={comp.w}
              height={comp.h}
              rx="4"
              fill={active ? sec.fill : (hl ? sec.fill : '#0f172a')}
              stroke={active ? sec.color : (hl ? sec.color : '#1e3a5f')}
              stroke-width={active ? 2 : 1}
              opacity={active ? 1 : (hl ? 0.85 : 0.7)}
            />
            <text
              x={comp.x + comp.w / 2}
              y={comp.y + comp.h / 2 + 1}
              text-anchor="middle"
              dominant-baseline="central"
              fill={active ? sec.color : (hl ? sec.color : '#cbd5e1')}
              font-size={comp.name.length > 14 ? '7' : '8'}
              font-weight={active ? '700' : '600'}
            >{comp.name}</text>
          </g>
        {/each}
      </svg>

      <!-- Info panel -->
      <div class="flex-1 min-w-[180px] space-y-3">
        {#if activeComp}
          {@const comp = ELEC_COMPONENTS.find(c => c.id === activeComp)!}
          {@const sec = sectionInfo(comp.section)}
          <div class="p-3 rounded-xl border" style="border-color: {sec.color}; background: {sec.fill};">
            <div class="flex items-center gap-2 mb-1">
              <span class="w-2.5 h-2.5 rounded-full" style="background: {sec.color};"></span>
              <span class="text-sm font-bold text-neutral-900 dark:text-white">{comp.name}</span>
            </div>
            <span class="text-[10px] uppercase tracking-wider font-medium" style="color: {sec.color};">{sec.label}</span>
            <p class="text-xs text-neutral-600 dark:text-neutral-300 mt-2 leading-relaxed">{comp.desc}</p>
          </div>
        {:else if activeSection}
          {@const sec = sectionInfo(activeSection)}
          <div class="p-3 rounded-xl border" style="border-color: {sec.color}; background: {sec.fill};">
            <h4 class="text-sm font-bold text-neutral-900 dark:text-white flex items-center gap-2">
              <span class="w-2.5 h-2.5 rounded-full" style="background: {sec.color};"></span>
              {sec.label}
            </h4>
            <p class="text-xs text-neutral-600 dark:text-neutral-300 mt-2 leading-relaxed">{sec.desc}</p>
          </div>
        {:else}
          <div class="p-3 rounded-xl border border-neutral-700 bg-neutral-900/50">
            <p class="text-xs text-neutral-400 italic">Hover a component or select a system above to explore the electrical schematic. Use Load Calculator mode to size your electrical system.</p>
          </div>
        {/if}

        <!-- Legend -->
        <div class="space-y-1.5 pt-2">
          <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">Color Key</h4>
          {#each SECTIONS as sec}
            <div class="flex items-center gap-2 text-xs">
              <span class="w-3 h-1.5 rounded-sm" style="background: {sec.color};"></span>
              <span class="text-neutral-600 dark:text-neutral-300">{sec.label}</span>
            </div>
          {/each}
        </div>
      </div>
    </div>
  {:else}
    <!-- Load Calculator mode -->
    <div class="space-y-4">
      <!-- Summary bar -->
      <div class="grid grid-cols-2 sm:grid-cols-4 gap-3">
        <div class="p-3 rounded-xl bg-neutral-100 dark:bg-neutral-900 text-center">
          <div class="text-lg font-bold {isOverloaded ? 'text-red-500' : 'text-blue-400'}">{totalAmps.toFixed(1)}A</div>
          <div class="text-[10px] text-neutral-500 uppercase tracking-wider">Total Draw</div>
        </div>
        <div class="p-3 rounded-xl bg-neutral-100 dark:bg-neutral-900 text-center">
          <div class="text-lg font-bold text-amber-400">{dailyAmpHours.toFixed(0)} Ah</div>
          <div class="text-[10px] text-neutral-500 uppercase tracking-wider">Ah / 24hr</div>
        </div>
        <div class="p-3 rounded-xl bg-neutral-100 dark:bg-neutral-900 text-center">
          <div class="text-lg font-bold text-emerald-400">{hoursToFlat === Infinity ? '--' : hoursToFlat}h</div>
          <div class="text-[10px] text-neutral-500 uppercase tracking-wider">To 50% SOC</div>
        </div>
        <div class="p-3 rounded-xl bg-neutral-100 dark:bg-neutral-900 text-center">
          <div class="text-lg font-bold text-neutral-400">{HOUSE_BANK_AH} Ah</div>
          <div class="text-[10px] text-neutral-500 uppercase tracking-wider">Bank Size</div>
        </div>
      </div>

      {#if isOverloaded}
        <div class="p-2 rounded-lg bg-red-500/10 border border-red-500/30 text-xs text-red-400 flex items-center gap-2">
          <span class="font-bold">WARNING:</span> Total load exceeds 50A — check wire sizing and breaker ratings. Consider staggering high-draw devices.
        </div>
      {/if}

      <div class="p-2 rounded-lg bg-blue-500/10 border border-blue-500/30 text-xs text-blue-300 space-y-1">
        <div class="flex items-center gap-2"><span class="font-bold text-blue-400">ABYC E-11:</span> Wire sizing must limit voltage drop to 3% for critical circuits (navigation, bilge pumps) and 10% for non-critical circuits.</div>
        <div class="text-[10px] text-neutral-500">Overcurrent protection (fuse/breaker) must be within 7 inches (18 cm) of the battery positive terminal.</div>
      </div>

      <!-- Circuit toggles -->
      <div class="space-y-1">
        {#each circuits as circuit, idx}
          {@const overloaded = circuit.enabled && circuit.amps > 30}
          <button type="button"
            class="w-full flex items-center gap-3 p-2 rounded-lg border transition-all duration-200 text-left
              {circuit.enabled
                ? (overloaded ? 'border-red-500/50 bg-red-500/5' : 'border-blue-500/30 bg-blue-500/5')
                : 'border-neutral-200 dark:border-neutral-800 opacity-60'}"
            onclick={() => toggleCircuit(idx)}
          >
            <!-- Toggle indicator -->
            <div class="w-8 h-4 rounded-full transition-colors duration-200 {circuit.enabled ? (overloaded ? 'bg-red-500' : 'bg-blue-500') : 'bg-neutral-300 dark:bg-neutral-700'} relative shrink-0">
              <div class="absolute top-0.5 w-3 h-3 rounded-full bg-white shadow transition-all duration-200 {circuit.enabled ? 'left-4' : 'left-0.5'}"></div>
            </div>

            <div class="flex-1 min-w-0">
              <div class="text-xs font-semibold text-neutral-700 dark:text-neutral-300 truncate">{circuit.name}</div>
              <div class="text-[10px] text-neutral-400">{circuit.category}</div>
            </div>

            <div class="text-right shrink-0">
              <div class="text-xs font-mono font-bold {circuit.enabled ? (overloaded ? 'text-red-400' : 'text-blue-400') : 'text-neutral-500'}">
                {circuit.amps}A
              </div>
              <div class="text-[9px] text-neutral-400">{circuit.wireGauge}</div>
            </div>
          </button>
        {/each}
      </div>

      <!-- Amperage bar visualization -->
      <div class="p-3 rounded-xl bg-neutral-100 dark:bg-neutral-900">
        <h4 class="text-[10px] font-bold text-neutral-500 uppercase tracking-wider mb-2">Active Load Breakdown</h4>
        <div class="h-6 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden flex">
          {#each circuits.filter(c => c.enabled) as circuit}
            {@const pct = (circuit.amps / Math.max(totalAmps, 1)) * 100}
            <div
              class="h-full transition-all duration-300 first:rounded-l-full last:rounded-r-full"
              style="width: {pct}%; background: {circuit.amps > 30 ? '#ef4444' : '#3b82f6'};"
              title="{circuit.name}: {circuit.amps}A"
            ></div>
          {/each}
        </div>
        <div class="flex flex-wrap gap-x-3 gap-y-0.5 mt-1.5">
          {#each circuits.filter(c => c.enabled) as circuit}
            <span class="text-[9px] text-neutral-500">{circuit.name} ({circuit.amps}A)</span>
          {/each}
        </div>
      </div>
    </div>
  {/if}

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Marine electrical system schematic — explore the wiring or use the load calculator to plan your power budget
  </figcaption>
</figure>
