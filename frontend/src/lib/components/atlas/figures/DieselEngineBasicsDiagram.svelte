<script lang="ts">
  /**
   * Marine Diesel Engine Basics Diagram
   *
   * Simplified SVG schematic of a marine diesel system showing four
   * color-coded subsystems: raw water cooling (blue), closed coolant
   * loop (green), fuel system (amber), and exhaust (grey). Interactive
   * hover highlights each component with a description.
   *
   * INTERACTIVE: Clickable engine component regions open a detailed
   * info panel showing maintenance schedule, common failure modes,
   * troubleshooting steps, and replacement cost range.
   */

  type SystemKey = 'raw-water' | 'coolant' | 'fuel' | 'exhaust';

  interface MaintenanceInfo {
    schedule: string;
    failureModes: string[];
    troubleshooting: string[];
    costRange: string;
  }

  interface Component {
    id: string;
    name: string;
    system: SystemKey;
    desc: string;
    x: number;
    y: number;
    w: number;
    h: number;
    maintenance?: MaintenanceInfo;
  }

  const SYSTEM_COLORS: Record<SystemKey, { stroke: string; fill: string; label: string }> = {
    'raw-water': { stroke: '#3b82f6', fill: 'rgba(59,130,246,0.15)', label: 'Raw Water (seawater)' },
    'coolant':   { stroke: '#22c55e', fill: 'rgba(34,197,94,0.15)', label: 'Coolant (closed loop)' },
    'fuel':      { stroke: '#f59e0b', fill: 'rgba(245,158,11,0.15)', label: 'Fuel System' },
    'exhaust':   { stroke: '#94a3b8', fill: 'rgba(148,163,184,0.12)', label: 'Exhaust' }
  };

  const COMPONENTS: Component[] = [
    // Raw water system
    { id: 'thru-hull', name: 'Through-Hull', system: 'raw-water', desc: 'Seawater intake fitting below the waterline with a seacock valve.', x: 30, y: 230, w: 70, h: 28 },
    { id: 'strainer', name: 'Strainer', system: 'raw-water', desc: 'Filters debris from raw water before it reaches the pump.', x: 30, y: 185, w: 70, h: 28,
      maintenance: {
        schedule: 'Check before every engine start; clean monthly',
        failureModes: ['Clogged basket causing overheating', 'Cracked glass bowl from freeze damage', 'Failed O-ring seal causing air leak'],
        troubleshooting: ['Engine overheating? Check strainer first — most common cause', 'Air in coolant? Look for cracked bowl or loose clamp', 'Reduced water flow? Remove and clean basket'],
        costRange: '$30-$120 (basket replacement)'
      }
    },
    { id: 'raw-pump', name: 'Raw Water Pump', system: 'raw-water', desc: 'Impeller pump that draws seawater through the system. Rubber impeller wears and needs periodic replacement.', x: 30, y: 140, w: 70, h: 28,
      maintenance: {
        schedule: 'Inspect impeller every 200 hours; replace annually or every 300 hours',
        failureModes: ['Impeller vane failure — pieces can block heat exchanger', 'Shaft seal leak causing bilge water', 'Cam wear causing reduced flow'],
        troubleshooting: ['No water from exhaust? Impeller is #1 suspect', 'Chirping noise at startup? Impeller vanes may be set', 'Always carry 2 spare impellers and the gasket'],
        costRange: '$25-$60 (impeller kit); $200-$500 (complete pump)'
      }
    },
    { id: 'heat-exchanger', name: 'Heat Exchanger', system: 'raw-water', desc: 'Transfers heat from the closed coolant loop to the raw seawater. Similar to a car radiator.', x: 140, y: 140, w: 80, h: 28,
      maintenance: {
        schedule: 'Flush and clean every 2 years; replace zinc pencils every season',
        failureModes: ['Internal zinc erosion blocking tubes', 'Saltwater corrosion causing coolant contamination', 'End cap gasket failure'],
        troubleshooting: ['Coolant turning brown/salty? Internal leak in exchanger', 'Gradually increasing temps? Tubes may be scaling up', 'Rod out tubes with a brass brush during haul-out'],
        costRange: '$150-$400 (zinc + gasket service); $800-$2,500 (replacement)'
      }
    },

    // Coolant system
    { id: 'coolant-pump', name: 'Coolant Pump', system: 'coolant', desc: 'Circulates antifreeze coolant through the engine block and heat exchanger in a closed loop.', x: 250, y: 140, w: 78, h: 28 },
    { id: 'engine-block', name: 'Engine Block', system: 'coolant', desc: 'Cast iron/aluminum block containing cylinders, pistons, and water jackets for cooling.', x: 250, y: 62, w: 78, h: 55 },
    { id: 'thermostat', name: 'Thermostat', system: 'coolant', desc: 'Regulates coolant temperature by opening/closing the flow to the heat exchanger.', x: 140, y: 80, w: 80, h: 28 },

    // Fuel system
    { id: 'fuel-tank', name: 'Fuel Tank', system: 'fuel', desc: 'Stores diesel fuel. Usually stainless or aluminum. Needs periodic cleaning for algae/water.', x: 30, y: 30, w: 70, h: 28 },
    { id: 'primary-filter', name: 'Primary Filter', system: 'fuel', desc: 'Racor-type fuel/water separator. First line of defense — catches water and large particles.', x: 122, y: 30, w: 80, h: 28,
      maintenance: {
        schedule: 'Replace element every 200-300 hours; drain water bowl daily when in use',
        failureModes: ['Water in fuel causing injector damage', 'Clogged element starving engine of fuel', 'Bowl gasket leak causing air ingestion'],
        troubleshooting: ['Engine surging or dying? Check for water in the bowl', 'Losing prime? Look for air leaks at the filter head gasket', 'Keep the clear bowl visible — brown/cloudy = change now'],
        costRange: '$15-$40 (filter element); $80-$200 (complete assembly)'
      }
    },
    { id: 'lift-pump', name: 'Lift Pump', system: 'fuel', desc: 'Low-pressure pump that pulls fuel from the tank through filters to the injection pump.', x: 220, y: 30, w: 70, h: 28 },
    { id: 'secondary-filter', name: 'Secondary Filter', system: 'fuel', desc: 'Fine filter (typically 2-10 micron) protecting injection pump from microscopic contaminants.', x: 310, y: 30, w: 82, h: 28,
      maintenance: {
        schedule: 'Replace every 200 hours or annually',
        failureModes: ['Clogged element causing fuel starvation at high RPM', 'Bypass valve stuck open allowing contaminants through', 'Air leak at gasket after filter change'],
        troubleshooting: ['Engine runs fine at idle but dies under load? Secondary filter is suspect', 'Always bleed air after changing — crack injector lines until fuel flows', 'Use OEM filters — cheap knockoffs can bypass'],
        costRange: '$10-$30 (element)'
      }
    },
    { id: 'injection-pump', name: 'Injection Pump', system: 'fuel', desc: 'High-pressure pump that meters and delivers precisely timed fuel charges to each injector.', x: 350, y: 70, w: 78, h: 28,
      maintenance: {
        schedule: 'Professional service every 2,000 hours; check timing at 1,000 hours',
        failureModes: ['Internal plunger wear causing hard starting', 'Timing drift causing rough running/smoke', 'Governor malfunction causing RPM surges'],
        troubleshooting: ['Black smoke = too much fuel = timing or worn pump', 'White smoke at startup = timing too late', 'Do NOT attempt to rebuild — send to a diesel specialist'],
        costRange: '$500-$1,500 (rebuild); $1,500-$3,000 (replacement)'
      }
    },

    // Exhaust
    { id: 'exhaust-manifold', name: 'Exhaust Manifold', system: 'exhaust', desc: 'Collects hot exhaust gases from all cylinders into a single pipe.', x: 350, y: 120, w: 78, h: 28 },
    { id: 'mixing-elbow', name: 'Mixing Elbow', system: 'exhaust', desc: 'Where raw water is injected into hot exhaust gases — creates the "wet exhaust" that cools gases and silences the engine.', x: 350, y: 165, w: 78, h: 28,
      maintenance: {
        schedule: 'Inspect annually; replace every 5-8 years (CRITICAL item)',
        failureModes: ['Internal corrosion allowing water into exhaust manifold/cylinders', 'Carbon buildup restricting flow', 'Cracking from thermal cycling'],
        troubleshooting: ['Water dripping from exhaust manifold joint? STOP ENGINE — elbow may be leaking internally', 'This is the #1 engine killer on sailboats — inspect the inside annually', 'A failed elbow can hydrolock and destroy the engine in minutes'],
        costRange: '$200-$800 (replacement elbow); Engine replacement if it fails catastrophically'
      }
    },
    { id: 'muffler', name: 'Waterlock', system: 'exhaust', desc: 'Water-lift muffler that traps water, silences exhaust, and prevents back-flow into the engine.', x: 350, y: 210, w: 78, h: 28 },
    { id: 'thru-hull-out', name: 'Exhaust Exit', system: 'exhaust', desc: 'Through-hull fitting at the stern where cooled exhaust gas and water exit the boat.', x: 350, y: 250, w: 78, h: 28 },
  ];

  // Clickable engine component regions for the maintenance panel
  const ENGINE_COMPONENTS: { id: string; name: string; label: string; maintenance: MaintenanceInfo }[] = [
    {
      id: 'oil-filter',
      name: 'Oil Filter',
      label: 'Engine Oil & Filter',
      maintenance: {
        schedule: 'Change oil and filter every 100 hours or annually',
        failureModes: ['Sludge buildup from infrequent changes', 'Filter bypass valve failure allowing dirty oil through', 'Oil cooler leak contaminating oil with coolant'],
        troubleshooting: ['Check oil level before every start — dipstick is your friend', 'Milky oil = coolant leak (head gasket or oil cooler)', 'Dark black oil after 50 hours is normal for diesel — change on schedule, not color'],
        costRange: '$20-$50 (oil + filter)'
      }
    },
    {
      id: 'alternator',
      name: 'Alternator',
      label: 'Alternator',
      maintenance: {
        schedule: 'Check belt tension every 50 hours; replace belt every 500 hours',
        failureModes: ['Belt slipping or breaking', 'Internal diode failure (no charge)', 'Bearing failure (squealing noise)'],
        troubleshooting: ['Battery not charging? Check belt tension first, then voltage at terminals', 'Squealing at startup = loose belt, sustained = bearing', 'Carry a spare belt — it will break at the worst time'],
        costRange: '$20-$40 (belt); $200-$600 (alternator); $150-$400 (smart regulator)'
      }
    },
    {
      id: 'zincs',
      name: 'Zincs (Anodes)',
      label: 'Zinc Anodes',
      maintenance: {
        schedule: 'Inspect every haul-out; replace when 50% consumed. Pencil zincs in heat exchanger every season',
        failureModes: ['Galvanic corrosion destroying heat exchanger, prop shaft, or hull fittings', 'Zincs consumed too fast = stray current leak', 'Wrong anode metal for water type (zinc for salt, magnesium for fresh)'],
        troubleshooting: ['Zincs gone in 3 months? Check for stray current — disconnect shore power and test', 'Pink residue on bronze = dezincification, zincs are failing', 'Never paint zincs — paint blocks the sacrificial action'],
        costRange: '$5-$30 per anode'
      }
    },
    {
      id: 'injectors',
      name: 'Injectors',
      label: 'Fuel Injectors',
      maintenance: {
        schedule: 'Professional testing every 1,000 hours; clean/adjust as needed',
        failureModes: ['Carbon buildup causing poor spray pattern', 'Stuck open = fuel washing cylinder walls', 'Leaking return line causing air in fuel'],
        troubleshooting: ['Rough idle + one cylinder cold = bad injector on that cylinder', 'Loosen each injector line nut one at a time — RPM drop identifies the dead cylinder', 'Pop-test injectors during major service to check spray pattern and pressure'],
        costRange: '$50-$150 per injector (service); $150-$400 per injector (replacement)'
      }
    },
  ];

  let activeComponent = $state<string | null>(null);
  let selectedMaintenance = $state<string | null>(null);

  const BG = '#0c1425';

  function getComponent(id: string): Component {
    return COMPONENTS.find(c => c.id === id)!;
  }

  function sysColor(system: SystemKey): string {
    return SYSTEM_COLORS[system].stroke;
  }

  function isHighlighted(comp: Component): boolean {
    if (!activeComponent) return false;
    const active = getComponent(activeComponent);
    return comp.system === active.system;
  }

  function getMaintenanceData(id: string): MaintenanceInfo | undefined {
    const comp = COMPONENTS.find(c => c.id === id);
    if (comp?.maintenance) return comp.maintenance;
    const eng = ENGINE_COMPONENTS.find(c => c.id === id);
    return eng?.maintenance;
  }

  function getMaintenanceName(id: string): string {
    const comp = COMPONENTS.find(c => c.id === id);
    if (comp) return comp.name;
    const eng = ENGINE_COMPONENTS.find(c => c.id === id);
    return eng?.label ?? id;
  }

  function handleComponentClick(id: string) {
    const comp = COMPONENTS.find(c => c.id === id);
    if (comp?.maintenance) {
      selectedMaintenance = selectedMaintenance === id ? null : id;
    }
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    Marine Diesel Engine — System Schematic
  </h3>

  <div class="flex flex-col lg:flex-row gap-5">
    <svg viewBox="0 0 460 290" class="w-full max-w-[560px] mx-auto flex-shrink-0" role="img" aria-label="Marine diesel engine schematic showing raw water, coolant, fuel, and exhaust systems">
      <defs>
        <marker id="diesel-arrow-blue" markerWidth="7" markerHeight="5" refX="7" refY="2.5" orient="auto">
          <polygon points="0 0, 7 2.5, 0 5" fill="#3b82f6" />
        </marker>
        <marker id="diesel-arrow-green" markerWidth="7" markerHeight="5" refX="7" refY="2.5" orient="auto">
          <polygon points="0 0, 7 2.5, 0 5" fill="#22c55e" />
        </marker>
        <marker id="diesel-arrow-amber" markerWidth="7" markerHeight="5" refX="7" refY="2.5" orient="auto">
          <polygon points="0 0, 7 2.5, 0 5" fill="#f59e0b" />
        </marker>
        <marker id="diesel-arrow-grey" markerWidth="7" markerHeight="5" refX="7" refY="2.5" orient="auto">
          <polygon points="0 0, 7 2.5, 0 5" fill="#94a3b8" />
        </marker>
      </defs>

      <!-- Background -->
      <rect width="460" height="290" rx="12" fill={BG} />

      <!-- Connection lines — RAW WATER path -->
      <line x1="65" y1="230" x2="65" y2="213" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#diesel-arrow-blue)" />
      <line x1="65" y1="185" x2="65" y2="168" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#diesel-arrow-blue)" />
      <line x1="100" y1="154" x2="140" y2="154" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#diesel-arrow-blue)" />
      <polyline points="220,154 240,154 240,179 350,179" fill="none" stroke="#3b82f6" stroke-width="1.5" marker-end="url(#diesel-arrow-blue)" />

      <!-- Connection lines — COOLANT path -->
      <line x1="250" y1="94" x2="220" y2="94" stroke="#22c55e" stroke-width="1.5" marker-end="url(#diesel-arrow-green)" />
      <line x1="180" y1="108" x2="180" y2="140" stroke="#22c55e" stroke-width="1.5" marker-end="url(#diesel-arrow-green)" />
      <polyline points="220,168 235,168 235,168 250,168" fill="none" stroke="#22c55e" stroke-width="1.5" stroke-dasharray="3 2" marker-end="url(#diesel-arrow-green)" />
      <line x1="289" y1="140" x2="289" y2="117" stroke="#22c55e" stroke-width="1.5" marker-end="url(#diesel-arrow-green)" />

      <!-- Connection lines — FUEL path -->
      <line x1="100" y1="44" x2="122" y2="44" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#diesel-arrow-amber)" />
      <line x1="202" y1="44" x2="220" y2="44" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#diesel-arrow-amber)" />
      <line x1="290" y1="44" x2="310" y2="44" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#diesel-arrow-amber)" />
      <polyline points="392,58 392,70" fill="none" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#diesel-arrow-amber)" />
      <line x1="350" y1="84" x2="328" y2="84" stroke="#f59e0b" stroke-width="1.5" marker-end="url(#diesel-arrow-amber)" />

      <!-- Connection lines — EXHAUST path -->
      <line x1="328" y1="100" x2="389" y2="120" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#diesel-arrow-grey)" />
      <line x1="389" y1="148" x2="389" y2="165" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#diesel-arrow-grey)" />
      <line x1="389" y1="193" x2="389" y2="210" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#diesel-arrow-grey)" />
      <line x1="389" y1="238" x2="389" y2="250" stroke="#94a3b8" stroke-width="1.5" marker-end="url(#diesel-arrow-grey)" />

      <!-- Component boxes -->
      {#each COMPONENTS as comp}
        {@const sys = SYSTEM_COLORS[comp.system]}
        {@const active = activeComponent === comp.id}
        {@const highlighted = isHighlighted(comp)}
        {@const hasMaint = !!comp.maintenance}
        {@const isMaintSelected = selectedMaintenance === comp.id}
        <g
          class={hasMaint ? 'cursor-pointer' : 'cursor-default'}
          role="button"
          tabindex="0"
          onmouseenter={() => (activeComponent = comp.id)}
          onmouseleave={() => (activeComponent = null)}
          onclick={() => handleComponentClick(comp.id)}
          onkeydown={(e) => {
            if (e.key === 'Enter' || e.key === ' ') {
              e.preventDefault();
              handleComponentClick(comp.id);
            }
          }}
        >
          <rect
            x={comp.x}
            y={comp.y}
            width={comp.w}
            height={comp.h}
            rx="4"
            fill={active ? sys.fill : (highlighted ? sys.fill : '#0f172a')}
            stroke={isMaintSelected ? '#fbbf24' : (active ? sys.stroke : (highlighted ? sys.stroke : '#1e3a5f'))}
            stroke-width={isMaintSelected ? 2.5 : (active ? 2 : 1)}
            opacity={active ? 1 : (highlighted ? 0.85 : 0.75)}
          />
          <text
            x={comp.x + comp.w / 2}
            y={comp.y + comp.h / 2 + 1}
            text-anchor="middle"
            dominant-baseline="central"
            fill={active ? sys.stroke : (highlighted ? sys.stroke : '#cbd5e1')}
            font-size={comp.name.length > 14 ? '7' : '8'}
            font-weight={active ? '700' : '600'}
          >{comp.name}</text>
          <!-- Maintenance icon indicator -->
          {#if hasMaint}
            <circle cx={comp.x + comp.w - 5} cy={comp.y + 5} r="3" fill="#fbbf24" opacity={active ? 0.9 : 0.4} />
          {/if}
        </g>
      {/each}

      <!-- Click hint -->
      <text x="230" y="285" text-anchor="middle" fill="#64748b" font-size="7" font-style="italic">
        Click components with a gold dot for maintenance details
      </text>
    </svg>

    <!-- Description panel -->
    <div class="flex-1 min-w-[180px] space-y-3">
      {#if selectedMaintenance}
        {@const maint = getMaintenanceData(selectedMaintenance)!}
        {@const name = getMaintenanceName(selectedMaintenance)}
        {@const comp = COMPONENTS.find(c => c.id === selectedMaintenance)}
        {@const sys = comp ? SYSTEM_COLORS[comp.system] : null}
        <div class="p-3 rounded-xl border border-amber-500/50 bg-amber-500/5">
          <div class="flex items-center justify-between mb-2">
            <div class="flex items-center gap-2">
              {#if sys}
                <span class="w-2.5 h-2.5 rounded-full" style="background: {sys.stroke};"></span>
              {/if}
              <span class="text-sm font-bold text-neutral-900 dark:text-white">{name}</span>
            </div>
            <button type="button"
              class="text-xs text-neutral-400 hover:text-neutral-200 transition-colors"
              onclick={() => (selectedMaintenance = null)}
            >Close</button>
          </div>

          <!-- Maintenance schedule -->
          <div class="mb-2">
            <h5 class="text-[10px] font-bold text-amber-500 uppercase tracking-wider mb-0.5">Maintenance Schedule</h5>
            <p class="text-xs text-neutral-600 dark:text-neutral-300">{maint.schedule}</p>
          </div>

          <!-- Common failure modes -->
          <div class="mb-2">
            <h5 class="text-[10px] font-bold text-red-400 uppercase tracking-wider mb-0.5">Failure Modes</h5>
            <ul class="space-y-0.5">
              {#each maint.failureModes as mode}
                <li class="text-[11px] text-neutral-500 dark:text-neutral-400 flex items-start gap-1">
                  <span class="text-red-400 mt-0.5 shrink-0">!</span>
                  {mode}
                </li>
              {/each}
            </ul>
          </div>

          <!-- Troubleshooting -->
          <div class="mb-2">
            <h5 class="text-[10px] font-bold text-blue-400 uppercase tracking-wider mb-0.5">Troubleshooting</h5>
            <ul class="space-y-0.5">
              {#each maint.troubleshooting as step}
                <li class="text-[11px] text-neutral-500 dark:text-neutral-400 flex items-start gap-1">
                  <span class="text-blue-400 mt-0.5 shrink-0">&rarr;</span>
                  {step}
                </li>
              {/each}
            </ul>
          </div>

          <!-- Cost range -->
          <div class="pt-1 border-t border-neutral-200 dark:border-neutral-800">
            <span class="text-[10px] font-bold text-emerald-500 uppercase tracking-wider">Cost:</span>
            <span class="text-xs text-neutral-600 dark:text-neutral-300 ml-1">{maint.costRange}</span>
          </div>
        </div>
      {:else if activeComponent}
        {@const comp = getComponent(activeComponent)}
        {@const sys = SYSTEM_COLORS[comp.system]}
        <div class="p-3 rounded-xl border" style="border-color: {sys.stroke}; background: {sys.fill};">
          <div class="flex items-center gap-2 mb-1">
            <span class="w-2.5 h-2.5 rounded-full" style="background: {sys.stroke};"></span>
            <span class="text-sm font-bold text-neutral-900 dark:text-white">{comp.name}</span>
          </div>
          <span class="text-[10px] uppercase tracking-wider font-medium" style="color: {sys.stroke};">{sys.label}</span>
          <p class="text-xs text-neutral-600 dark:text-neutral-300 mt-2 leading-relaxed">{comp.desc}</p>
          {#if comp.maintenance}
            <p class="text-[10px] text-amber-400 mt-2 italic">Click for maintenance details and troubleshooting</p>
          {/if}
        </div>
      {:else}
        <div class="p-3 rounded-xl border border-neutral-700 bg-neutral-900/50">
          <p class="text-xs text-neutral-400 italic">Hover a component to see its description. Click components with a gold dot for maintenance schedules, failure modes, and troubleshooting.</p>
        </div>
      {/if}

      <!-- Quick-access maintenance buttons -->
      <div class="space-y-1.5">
        <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">Engine Maintenance Guide</h4>
        {#each ENGINE_COMPONENTS as eng}
          <button type="button"
            class="w-full text-left p-2 rounded-lg border transition-all duration-200 {selectedMaintenance === eng.id
              ? 'border-amber-500/50 bg-amber-500/5'
              : 'border-neutral-200 dark:border-neutral-800 hover:border-amber-500/30'}"
            onclick={() => (selectedMaintenance = selectedMaintenance === eng.id ? null : eng.id)}
          >
            <div class="flex items-center gap-2">
              <span class="w-2 h-2 rounded-full bg-amber-400 shrink-0"></span>
              <span class="text-xs font-semibold text-neutral-700 dark:text-neutral-300">{eng.label}</span>
            </div>
          </button>
        {/each}
      </div>

      <!-- Legend -->
      <div class="space-y-1.5 pt-2">
        <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">Systems</h4>
        {#each Object.entries(SYSTEM_COLORS) as [key, sys]}
          <div class="flex items-center gap-2 text-xs">
            <span class="w-3 h-1.5 rounded-sm" style="background: {sys.stroke};"></span>
            <span class="text-neutral-600 dark:text-neutral-300">{sys.label}</span>
          </div>
        {/each}
      </div>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    Marine diesel engine system schematic — hover components for descriptions, click for maintenance details
  </figcaption>
</figure>
