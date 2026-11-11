<script lang="ts">
  /**
   * Chart Symbols Reference
   *
   * Grid of common nautical chart symbols rendered as inline SVGs, each with
   * a label and brief description. Organized into categories with filter tabs
   * and a search input. Clickable cards expand to show INT1 number and
   * "why it matters" note.
   */

  type Category = 'dangers' | 'buoys' | 'lights' | 'soundings' | 'other';

  interface ChartSymbol {
    name: string;
    description: string;
    category: Category;
    int1?: string;
    whyItMatters?: string;
  }

  const SYMBOLS: ChartSymbol[] = [
    // Dangers
    { name: 'Rock (submerged)', description: 'Submerged rock, depth unknown or specified on chart', category: 'dangers', int1: 'K11', whyItMatters: 'A submerged rock can hole your hull instantly. Always check surrounding depth contours and give uncharted rocks extra clearance, especially in areas with large tidal range.' },
    { name: 'Rock (awash)', description: 'Rock awash at chart datum (covers and uncovers)', category: 'dangers', int1: 'K12', whyItMatters: 'These rocks are invisible at high water and exposed at low. They are among the most dangerous hazards because they lurk just below the surface at certain states of the tide.' },
    { name: 'Rock (above water)', description: 'Rock that does not cover; always visible', category: 'dangers', int1: 'K10', whyItMatters: 'Visible rocks are useful as navigation landmarks but may have underwater extensions. Stay well clear, especially in swell or surge conditions.' },
    { name: 'Wreck (dangerous)', description: 'Dangerous wreck, depth unknown; navigate with extreme caution', category: 'dangers', int1: 'K28', whyItMatters: 'A wreck with unknown depth could snag your keel, rudder, or prop at any time. The dashed danger circle means do not enter the area.' },
    { name: 'Wreck (non-dangerous)', description: 'Non-dangerous wreck with known safe clearance', category: 'dangers', int1: 'K29', whyItMatters: 'While officially safe to pass over, wrecks can shift or deteriorate. Use caution in shallow areas and check the charted clearance depth.' },
    { name: 'Obstruction', description: 'General obstruction; nature may be specified nearby', category: 'dangers', int1: 'K40', whyItMatters: 'Could be anything from a sunken container to an old pier. Always give obstructions a wide berth, as their exact extent may be poorly surveyed.' },

    // Buoys
    { name: 'Lateral (Port)', description: 'Port-hand buoy (red in Region A, green in Region B)', category: 'buoys', int1: 'Q1', whyItMatters: 'The most common buoy you will encounter. Getting port and starboard marks confused is the number one cause of groundings in marked channels.' },
    { name: 'Lateral (Starboard)', description: 'Starboard-hand buoy (green in Region A, red in Region B)', category: 'buoys', int1: 'Q2', whyItMatters: 'Always confirm your IALA region. In the Americas (Region B) the colors are swapped, which can confuse sailors crossing between regions.' },
    { name: 'Cardinal (North)', description: 'Pass to the north of this mark', category: 'buoys', int1: 'Q130.1', whyItMatters: 'Cardinal marks tell you where the danger is relative to the mark. North cardinal = hazard is to the south. Remember the topmark: both triangles point UP.' },
    { name: 'Cardinal (East)', description: 'Pass to the east of this mark', category: 'buoys', int1: 'Q130.2', whyItMatters: 'Topmark triangles point away from each other (forming a diamond shape). The danger is to the west.' },
    { name: 'Cardinal (South)', description: 'Pass to the south of this mark', category: 'buoys', int1: 'Q130.3', whyItMatters: 'Both topmark triangles point DOWN. The danger is to the north. At night, south cardinals show VQ(6)+LFl every 10 seconds.' },
    { name: 'Cardinal (West)', description: 'Pass to the west of this mark', category: 'buoys', int1: 'Q130.4', whyItMatters: 'Topmark triangles point toward each other (forming a wineglass shape). The danger is to the east.' },
    { name: 'Isolated Danger', description: 'Marks an isolated danger with navigable water all around', category: 'buoys', int1: 'Q130.5', whyItMatters: 'Safe to pass on any side but do not approach too closely. The two black spheres topmark is distinctive. At night: Fl(2) white.' },
    { name: 'Safe Water', description: 'Safe water all around; often marks fairway or mid-channel', category: 'buoys', int1: 'Q130.6', whyItMatters: 'Your first buoy when making landfall. Red-and-white vertical stripes are unmistakable. Safe to pass on either side.' },
    { name: 'Special Mark', description: 'Marks special areas (anchorage, cable, pipeline, etc.)', category: 'buoys', int1: 'Q130.7', whyItMatters: 'Yellow marks with X topmarks. They do not indicate lateral direction but mark special features like exclusion zones, cable areas, or military ranges.' },

    // Lights
    { name: 'Lighthouse', description: 'Major light; prominent structure visible from distance', category: 'lights', int1: 'P1', whyItMatters: 'Lighthouses are your primary coastal navigation aids. Note the light character, range, and sector colors on the chart for night approaches.' },
    { name: 'Fl (Flashing)', description: 'Light flashes at regular intervals; dark > light', category: 'lights', int1: 'P10.1', whyItMatters: 'The most common light character. Always note the period (time for one complete cycle) to identify the light correctly. Misidentifying lights at night is dangerous.' },
    { name: 'Oc (Occulting)', description: 'Light steady with regular eclipses; light > dark', category: 'lights', int1: 'P10.2', whyItMatters: 'The opposite of flashing - the light is ON more than OFF. Useful for positive identification at a distance.' },
    { name: 'Iso (Isophase)', description: 'Equal periods of light and darkness', category: 'lights', int1: 'P10.4', whyItMatters: 'Equal light and dark periods make these distinctive. Often used on leading lights or range marks for channel entry.' },
    { name: 'LFl (Long Flash)', description: 'Flash duration 2+ seconds', category: 'lights', int1: 'P10.5', whyItMatters: 'The extended flash duration makes these easy to identify. Often used on safe water marks (LFl 10s) for landfall approaches.' },
    { name: 'F (Fixed)', description: 'Continuous steady light', category: 'lights', int1: 'P10.6', whyItMatters: 'A continuous unblinking light. Often used in sector lights to mark safe channels. Watch for color changes (white/red/green) indicating sector boundaries.' },
    { name: 'Q (Quick)', description: 'Rapid flashing (50-80 per minute)', category: 'lights', int1: 'P10.7', whyItMatters: 'Quick-flashing lights are used on cardinal marks. North cardinal = continuous Q, East = Q(3), South = Q(6)+LFl, West = Q(9).' },
    { name: 'VQ (Very Quick)', description: 'Very rapid flashing (80-160 per minute)', category: 'lights', int1: 'P10.8', whyItMatters: 'Even faster than Quick. Used on cardinal marks in some regions for greater visibility and distinction from adjacent marks.' },

    // Soundings & Bottom
    { name: 'Depth Sounding', description: 'Spot depth in meters (or fathoms) at chart datum', category: 'soundings', int1: 'I10', whyItMatters: 'Soundings are your direct measurement of water depth. Always check what datum is used (LAT, MLLW) and add tidal height for actual depth at your time of passage.' },
    { name: 'Depth Contour', description: 'Line connecting points of equal depth', category: 'soundings', int1: 'I30', whyItMatters: 'Contour lines show the underwater terrain. Close contours mean steep drop-offs. Use them to stay in safe water and identify anchorage shelves.' },
    { name: 'Drying Height', description: 'Height above chart datum that dries at low water (underlined)', category: 'soundings', int1: 'I15', whyItMatters: 'Underlined numbers are above water at chart datum. Critical for anchoring in tidal areas - what looks like deep water at high tide may be dry at low.' },
    { name: 'M (Mud)', description: 'Bottom type: Mud', category: 'soundings', int1: 'J1', whyItMatters: 'Mud provides good anchor holding but can be thick and difficult to break out of. Some mud bottoms are soft enough for a keel to sink in at low tide.' },
    { name: 'S (Sand)', description: 'Bottom type: Sand', category: 'soundings', int1: 'J2', whyItMatters: 'Sand varies widely in holding quality. Firm sand holds well; soft sand can allow an anchor to drag in strong winds. Look for sand/mud mix for best holding.' },
    { name: 'Cl (Clay)', description: 'Bottom type: Clay', category: 'soundings', int1: 'J4', whyItMatters: 'Clay can be very difficult to get an anchor to set in but once set provides excellent holding. Use extra scope and set with engine power.' },
    { name: 'G (Gravel)', description: 'Bottom type: Gravel', category: 'soundings', int1: 'J6', whyItMatters: 'Gravel provides variable holding. The anchor may bounce before setting. Consider using a heavier anchor or extra scope in gravel bottoms.' },
    { name: 'Rk (Rock)', description: 'Bottom type: Rocky', category: 'soundings', int1: 'J8', whyItMatters: 'Rock bottom is generally poor for anchoring as the anchor cannot dig in. Use a kellet or look for crevices. Risk of losing the anchor is high.' },
    { name: 'Co (Coral)', description: 'Bottom type: Coral', category: 'soundings', int1: 'J9', whyItMatters: 'Never anchor on live coral - it is illegal in many areas and causes lasting damage. Coral also damages anchor chain. Look for sand patches between coral heads.' },
    { name: 'Sh (Shells)', description: 'Bottom type: Shells', category: 'soundings', int1: 'J10', whyItMatters: 'Shell bottom typically provides decent holding. An anchor can often hook into shell hash. Common in estuaries and river mouths.' },

    // Other
    { name: 'Anchorage Area', description: 'Designated anchorage area; often restricted to certain vessels', category: 'other', int1: 'N10', whyItMatters: 'Designated anchorages often have specific regulations, time limits, and vessel size restrictions. Check local notices to mariners before anchoring.' },
    { name: 'Prohibited Area', description: 'Entry prohibited; usually military or environmental', category: 'other', int1: 'N2', whyItMatters: 'Entering a prohibited area can result in arrest, fines, or even being fired upon. These areas are strictly enforced and often monitored by radar.' },
    { name: 'Cable / Pipeline', description: 'Submarine cable or pipeline; anchoring prohibited', category: 'other', int1: 'L30', whyItMatters: 'Anchoring on a submarine cable or pipeline is extremely dangerous (high voltage, high pressure gas/oil) and carries massive financial liability for damage.' },
    { name: 'Tide Gauge', description: 'Instrument measuring tidal height; often at a pier or jetty', category: 'other', int1: 'T32', whyItMatters: 'Tide gauges provide real-time water level data. If approaching an unfamiliar harbour with tidal constraints, a tide gauge confirms your clearance calculations.' },
  ];

  const CATEGORIES: { key: Category; label: string; color: string }[] = [
    { key: 'dangers',   label: 'Rocks & Obstructions', color: 'coral' },
    { key: 'buoys',     label: 'Buoys & Marks',         color: 'ocean' },
    { key: 'lights',    label: 'Lights',                 color: 'sunset' },
    { key: 'soundings', label: 'Depths & Bottom',        color: 'aqua' },
    { key: 'other',     label: 'Other',                  color: 'neutral' },
  ];

  let activeCategory = $state<Category | null>(null);
  let searchQuery = $state('');
  let expandedSymbol = $state<string | null>(null);

  const filteredSymbols = $derived.by(() => {
    let result = SYMBOLS;
    if (activeCategory) {
      result = result.filter((s) => s.category === activeCategory);
    }
    if (searchQuery.trim()) {
      const q = searchQuery.trim().toLowerCase();
      result = result.filter((s) =>
        s.name.toLowerCase().includes(q) ||
        s.description.toLowerCase().includes(q) ||
        (s.int1 && s.int1.toLowerCase().includes(q)) ||
        (s.whyItMatters && s.whyItMatters.toLowerCase().includes(q))
      );
    }
    return result;
  });
</script>

<div class="space-y-4">
  <div>
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Chart Symbols Reference
    </h3>
    <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-0.5">
      Common symbols found on nautical charts. Based on INT 1 / Chart No. 1 standards. Click any symbol for details.
    </p>
  </div>

  <!-- Search input -->
  <div class="relative">
    <input
      type="search"
      bind:value={searchQuery}
      placeholder="Search symbols by name, type, or keyword..."
      aria-label="Search chart symbols"
      class="w-full px-4 py-2.5 pl-10 rounded-xl border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 text-sm text-neutral-900 dark:text-white placeholder:text-neutral-400 dark:placeholder:text-neutral-500 focus:outline-none focus:border-ocean-400 dark:focus:border-ocean-600 focus:ring-1 focus:ring-ocean-400 dark:focus:ring-ocean-600 transition-colors"
    />
    <svg class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" viewBox="0 0 20 20" fill="currentColor">
      <path fill-rule="evenodd" d="M9 3.5a5.5 5.5 0 100 11 5.5 5.5 0 000-11zM2 9a7 7 0 1112.452 4.391l3.328 3.329a.75.75 0 11-1.06 1.06l-3.329-3.328A7 7 0 012 9z" clip-rule="evenodd" />
    </svg>
    {#if searchQuery}
      <button
        type="button"
        onclick={() => searchQuery = ''}
        aria-label="Clear search"
        class="absolute right-3 top-1/2 -translate-y-1/2 text-neutral-400 hover:text-neutral-600 dark:hover:text-neutral-300"
      >
        <svg class="w-4 h-4" viewBox="0 0 20 20" fill="currentColor"><path d="M6.28 5.22a.75.75 0 00-1.06 1.06L8.94 10l-3.72 3.72a.75.75 0 101.06 1.06L10 11.06l3.72 3.72a.75.75 0 101.06-1.06L11.06 10l3.72-3.72a.75.75 0 00-1.06-1.06L10 8.94 6.28 5.22z" /></svg>
      </button>
    {/if}
  </div>

  <!-- Category filter tabs -->
  <div class="flex flex-wrap gap-2">
    <button
      type="button"
      onclick={() => (activeCategory = null)}
      class="px-3 py-1.5 rounded-lg text-xs font-medium transition-colors
        {activeCategory === null
          ? 'bg-neutral-900 dark:bg-white text-white dark:text-neutral-900'
          : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
    >
      All ({SYMBOLS.length})
    </button>
    {#each CATEGORIES as cat}
      {@const count = SYMBOLS.filter(s => s.category === cat.key).length}
      <button
        type="button"
        onclick={() => (activeCategory = activeCategory === cat.key ? null : cat.key)}
        aria-pressed={activeCategory === cat.key}
        class="px-3 py-1.5 rounded-lg text-xs font-medium transition-colors
          {activeCategory === cat.key
            ? `bg-${cat.color}-100 dark:bg-${cat.color}-950/40 text-${cat.color}-700 dark:text-${cat.color}-300 border border-${cat.color}-300 dark:border-${cat.color}-800`
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
      >
        {cat.label} ({count})
      </button>
    {/each}
  </div>

  {#if searchQuery && filteredSymbols.length === 0}
    <div class="text-center py-8 text-neutral-500 dark:text-neutral-400">
      <p class="text-sm">No symbols match "{searchQuery}"</p>
      <p class="text-xs mt-1">Try a different keyword or clear the search</p>
    </div>
  {/if}

  <!-- Symbol grid -->
  <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3">
    {#each filteredSymbols as symbol (symbol.name)}
      {@const isExpanded = expandedSymbol === symbol.name}
      <button
        type="button"
        onclick={() => expandedSymbol = isExpanded ? null : symbol.name}
        aria-expanded={isExpanded}
        class="text-left rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-3 hover:border-ocean-300 dark:hover:border-ocean-700 transition-all duration-200 {isExpanded ? 'ring-2 ring-ocean-400 dark:ring-ocean-600 border-ocean-400 dark:border-ocean-600' : ''}"
      >
          <div class="flex gap-3 items-start">
            <!-- Symbol SVG -->
            <div class="w-12 h-12 flex-shrink-0 flex items-center justify-center rounded-lg bg-neutral-50 dark:bg-neutral-950/50">
              <svg viewBox="0 0 40 40" class="w-10 h-10">
                {#if symbol.name === 'Rock (submerged)'}
                  <line x1="14" y1="20" x2="26" y2="20" stroke="#ef4444" stroke-width="2.5" />
                  <line x1="20" y1="14" x2="20" y2="26" stroke="#ef4444" stroke-width="2.5" />
                {:else if symbol.name === 'Rock (awash)'}
                  <line x1="14" y1="14" x2="26" y2="26" stroke="#ef4444" stroke-width="2" />
                  <line x1="26" y1="14" x2="14" y2="26" stroke="#ef4444" stroke-width="2" />
                  <line x1="14" y1="20" x2="26" y2="20" stroke="#ef4444" stroke-width="2" />
                  <line x1="20" y1="14" x2="20" y2="26" stroke="#ef4444" stroke-width="2" />
                {:else if symbol.name === 'Rock (above water)'}
                  <circle cx="20" cy="20" r="6" fill="none" stroke="#78716c" stroke-width="2" />
                  <circle cx="20" cy="20" r="2" fill="#78716c" />
                {:else if symbol.name === 'Wreck (dangerous)'}
                  <line x1="12" y1="14" x2="28" y2="14" stroke="#ef4444" stroke-width="1.5" />
                  <line x1="14" y1="14" x2="14" y2="28" stroke="#ef4444" stroke-width="1.5" />
                  <line x1="26" y1="14" x2="26" y2="28" stroke="#ef4444" stroke-width="1.5" />
                  <line x1="12" y1="28" x2="28" y2="28" stroke="#ef4444" stroke-width="1.5" />
                  <line x1="20" y1="10" x2="20" y2="14" stroke="#ef4444" stroke-width="1.5" />
                  <circle cx="20" cy="9" r="1.5" fill="#ef4444" />
                  <circle cx="20" cy="20" r="12" fill="none" stroke="#ef4444" stroke-width="0.8" stroke-dasharray="2,2" />
                {:else if symbol.name === 'Wreck (non-dangerous)'}
                  <line x1="12" y1="16" x2="28" y2="16" stroke="#64748b" stroke-width="1.5" />
                  <line x1="14" y1="16" x2="14" y2="28" stroke="#64748b" stroke-width="1.5" />
                  <line x1="26" y1="16" x2="26" y2="28" stroke="#64748b" stroke-width="1.5" />
                  <line x1="12" y1="28" x2="28" y2="28" stroke="#64748b" stroke-width="1.5" />
                {:else if symbol.name === 'Obstruction'}
                  <circle cx="20" cy="20" r="7" fill="none" stroke="#ef4444" stroke-width="1.5" />
                  <line x1="15" y1="15" x2="25" y2="25" stroke="#ef4444" stroke-width="1.5" />
                  <line x1="25" y1="15" x2="15" y2="25" stroke="#ef4444" stroke-width="1.5" />
                {:else if symbol.name === 'Lateral (Port)'}
                  <rect x="14" y="12" width="12" height="18" rx="1" fill="#ef4444" stroke="#b91c1c" stroke-width="1" />
                  <rect x="16" y="8" width="8" height="5" rx="1" fill="#ef4444" />
                {:else if symbol.name === 'Lateral (Starboard)'}
                  <rect x="14" y="14" width="12" height="18" rx="1" fill="#22c55e" stroke="#15803d" stroke-width="1" />
                  <polygon points="20,8 14,14 26,14" fill="#22c55e" />
                {:else if symbol.name === 'Cardinal (North)'}
                  <rect x="16" y="16" width="8" height="14" rx="1" fill="#fbbf24" stroke="#000" stroke-width="1" />
                  <polygon points="20,8 16,14 24,14" fill="#000" />
                  <polygon points="20,4 16,10 24,10" fill="#000" />
                {:else if symbol.name === 'Cardinal (East)'}
                  <rect x="16" y="16" width="8" height="14" rx="1" fill="#000" stroke="#fbbf24" stroke-width="1" />
                  <polygon points="20,6 16,12 24,12" fill="#000" />
                  <polygon points="20,18 16,12 24,12" fill="#000" />
                {:else if symbol.name === 'Cardinal (South)'}
                  <rect x="16" y="16" width="8" height="14" rx="1" fill="#fbbf24" stroke="#000" stroke-width="1" />
                  <polygon points="20,14 16,8 24,8" fill="#000" />
                  <polygon points="20,8 16,2 24,2" fill="#000" />
                {:else if symbol.name === 'Cardinal (West)'}
                  <rect x="16" y="16" width="8" height="14" rx="1" fill="#fbbf24" stroke="#000" stroke-width="1" />
                  <polygon points="20,12 16,6 24,6" fill="#000" />
                  <polygon points="20,12 16,18 24,18" fill="#000" />
                {:else if symbol.name === 'Isolated Danger'}
                  <circle cx="20" cy="22" r="7" fill="#000" stroke="#ef4444" stroke-width="2" />
                  <circle cx="17" cy="13" r="2.5" fill="#000" stroke="#ef4444" stroke-width="1" />
                  <circle cx="23" cy="13" r="2.5" fill="#000" stroke="#ef4444" stroke-width="1" />
                {:else if symbol.name === 'Safe Water'}
                  <circle cx="20" cy="20" r="8" fill="none" stroke="#ef4444" stroke-width="2" />
                  <line x1="20" y1="12" x2="20" y2="28" stroke="#ef4444" stroke-width="2" />
                  <circle cx="20" cy="10" r="3" fill="#ef4444" />
                {:else if symbol.name === 'Special Mark'}
                  <rect x="14" y="12" width="12" height="18" rx="1" fill="#eab308" stroke="#a16207" stroke-width="1" />
                  <line x1="20" y1="8" x2="20" y2="12" stroke="#eab308" stroke-width="1.5" />
                  <line x1="17" y1="8" x2="23" y2="8" stroke="#eab308" stroke-width="1.5" />
                {:else if symbol.name === 'Lighthouse'}
                  <polygon points="20,6 14,30 26,30" fill="none" stroke="#fbbf24" stroke-width="1.5" />
                  {#each [-40, -20, 0, 20, 40] as a}
                    {@const rad = ((a - 90) * Math.PI) / 180}
                    <line x1={20 + 5 * Math.cos(rad)} y1={8 + 5 * Math.sin(rad)}
                          x2={20 + 12 * Math.cos(rad)} y2={8 + 12 * Math.sin(rad)}
                          stroke="#fbbf24" stroke-width="1" />
                  {/each}
                  <circle cx="20" cy="8" r="3" fill="#fbbf24" />
                {:else if symbol.name === 'Fl (Flashing)'}
                  {#each [0, 45, 90, 135, 180, 225, 270, 315] as a}
                    {@const rad = (a * Math.PI) / 180}
                    <line x1={20 + 4 * Math.cos(rad)} y1={20 + 4 * Math.sin(rad)}
                          x2={20 + 10 * Math.cos(rad)} y2={20 + 10 * Math.sin(rad)}
                          stroke="#fbbf24" stroke-width="1.5" />
                  {/each}
                  <circle cx="20" cy="20" r="4" fill="#fbbf24" />
                  <text x="20" y="37" text-anchor="middle" fill="#94a3b8" font-size="7" font-weight="600">Fl</text>
                {:else if symbol.name === 'Oc (Occulting)'}
                  <circle cx="20" cy="18" r="6" fill="#fbbf24" opacity="0.8" />
                  <circle cx="20" cy="18" r="3" fill="#0f172a" />
                  <text x="20" y="35" text-anchor="middle" fill="#94a3b8" font-size="7" font-weight="600">Oc</text>
                {:else if symbol.name === 'Iso (Isophase)'}
                  <rect x="8" y="16" width="8" height="8" fill="#fbbf24" />
                  <rect x="24" y="16" width="8" height="8" fill="#fbbf24" />
                  <rect x="16" y="16" width="8" height="8" fill="#1e293b" stroke="#64748b" stroke-width="0.5" />
                  <text x="20" y="35" text-anchor="middle" fill="#94a3b8" font-size="7" font-weight="600">Iso</text>
                {:else if symbol.name === 'LFl (Long Flash)'}
                  <rect x="6" y="16" width="28" height="6" rx="3" fill="#fbbf24" opacity="0.9" />
                  <text x="20" y="35" text-anchor="middle" fill="#94a3b8" font-size="7" font-weight="600">LFl</text>
                {:else if symbol.name === 'F (Fixed)'}
                  <circle cx="20" cy="18" r="7" fill="#fbbf24" opacity="0.6" />
                  <circle cx="20" cy="18" r="4" fill="#fbbf24" />
                  <text x="20" y="35" text-anchor="middle" fill="#94a3b8" font-size="7" font-weight="600">F</text>
                {:else if symbol.name === 'Q (Quick)'}
                  {#each [0, 1, 2, 3, 4] as i}
                    <circle cx={10 + i * 5} cy="18" r="2" fill="#fbbf24" />
                  {/each}
                  <text x="20" y="35" text-anchor="middle" fill="#94a3b8" font-size="7" font-weight="600">Q</text>
                {:else if symbol.name === 'VQ (Very Quick)'}
                  {#each [0, 1, 2, 3, 4, 5, 6] as i}
                    <circle cx={8 + i * 3.5} cy="18" r="1.5" fill="#fbbf24" />
                  {/each}
                  <text x="20" y="35" text-anchor="middle" fill="#94a3b8" font-size="7" font-weight="600">VQ</text>
                {:else if symbol.name === 'Depth Sounding'}
                  <text x="20" y="24" text-anchor="middle" fill="#0ea5e9" font-size="16" font-weight="600" font-style="italic">
                    4.2
                  </text>
                {:else if symbol.name === 'Depth Contour'}
                  <path d="M6,20 Q13,12 20,20 Q27,28 34,20" fill="none" stroke="#0ea5e9" stroke-width="1.5" />
                  <text x="36" y="18" fill="#0ea5e9" font-size="7">10</text>
                {:else if symbol.name === 'Drying Height'}
                  <text x="20" y="22" text-anchor="middle" fill="#0ea5e9" font-size="14" font-weight="600" font-style="italic">
                    1.4
                  </text>
                  <line x1="10" y1="27" x2="30" y2="27" stroke="#0ea5e9" stroke-width="1.5" />
                {:else if symbol.name === 'Anchorage Area'}
                  <circle cx="20" cy="12" r="4" fill="none" stroke="#a855f7" stroke-width="1.5" />
                  <line x1="20" y1="16" x2="20" y2="30" stroke="#a855f7" stroke-width="1.5" />
                  <path d="M13,26 Q20,32 27,26" fill="none" stroke="#a855f7" stroke-width="1.5" />
                  <line x1="16" y1="20" x2="24" y2="20" stroke="#a855f7" stroke-width="1.5" />
                {:else if symbol.name === 'Prohibited Area'}
                  <circle cx="20" cy="20" r="10" fill="none" stroke="#ef4444" stroke-width="1.5" />
                  <line x1="13" y1="13" x2="27" y2="27" stroke="#ef4444" stroke-width="1.5" />
                {:else if symbol.name === 'Cable / Pipeline'}
                  <line x1="6" y1="20" x2="34" y2="20" stroke="#a855f7" stroke-width="1.5" />
                  <polygon points="14,20 17,16 20,20 17,24" fill="#a855f7" />
                  <polygon points="20,20 23,16 26,20 23,24" fill="#a855f7" />
                {:else if symbol.name === 'Tide Gauge'}
                  <rect x="18" y="8" width="4" height="24" fill="none" stroke="#64748b" stroke-width="1.5" />
                  <line x1="16" y1="12" x2="18" y2="12" stroke="#64748b" stroke-width="1" />
                  <line x1="16" y1="18" x2="18" y2="18" stroke="#64748b" stroke-width="1" />
                  <line x1="16" y1="24" x2="18" y2="24" stroke="#64748b" stroke-width="1" />
                  <path d="M8,28 Q14,24 20,28 Q26,32 32,28" fill="none" stroke="#0ea5e9" stroke-width="1" opacity="0.6" />
                {:else}
                  <!-- Generic bottom type abbreviation -->
                  {@const abbr = symbol.name.split(' ')[0]}
                  <text x="20" y="25" text-anchor="middle" fill="#94a3b8" font-size="14" font-weight="700" font-style="italic">
                    {abbr}
                  </text>
                  <line x1="8" y1="30" x2="32" y2="30" stroke="#475569" stroke-width="0.5" stroke-dasharray="2,2" />
                {/if}
              </svg>
            </div>

            <!-- Label + description -->
            <div class="min-w-0 flex-1">
              <div class="flex items-center gap-2">
                <span class="text-sm font-semibold text-neutral-900 dark:text-white leading-tight">
                  {symbol.name}
                </span>
                {#if symbol.int1}
                  <span class="text-[10px] px-1.5 py-0.5 rounded bg-neutral-100 dark:bg-neutral-800 text-neutral-500 dark:text-neutral-400 font-mono font-medium flex-shrink-0">
                    {symbol.int1}
                  </span>
                {/if}
              </div>
              <div class="text-xs text-neutral-500 dark:text-neutral-400 mt-0.5 leading-relaxed">
                {symbol.description}
              </div>
            </div>

            <!-- Expand indicator -->
            <div class="flex-shrink-0 text-neutral-400 dark:text-neutral-600 mt-1">
              <svg class="w-4 h-4 transition-transform duration-200 {isExpanded ? 'rotate-180' : ''}" viewBox="0 0 20 20" fill="currentColor">
                <path fill-rule="evenodd" d="M5.23 7.21a.75.75 0 011.06.02L10 11.168l3.71-3.938a.75.75 0 111.08 1.04l-4.25 4.5a.75.75 0 01-1.08 0l-4.25-4.5a.75.75 0 01.02-1.06z" clip-rule="evenodd" />
              </svg>
            </div>
          </div>

          <!-- Expanded detail -->
          {#if isExpanded && symbol.whyItMatters}
            <div class="mt-3 pt-3 border-t border-neutral-100 dark:border-neutral-800 space-y-2">
              <div class="flex items-center gap-2">
                {#if symbol.int1}
                  <span class="text-xs text-neutral-500 dark:text-neutral-400">
                    INT1 Chart Number: <span class="font-mono font-semibold text-neutral-700 dark:text-neutral-300">{symbol.int1}</span>
                  </span>
                {/if}
              </div>
              <div>
                <h5 class="text-xs font-semibold text-ocean-600 dark:text-ocean-400 uppercase tracking-wider mb-1">Why it matters to a sailor</h5>
                <p class="text-xs text-neutral-600 dark:text-neutral-300 leading-relaxed">{symbol.whyItMatters}</p>
              </div>
            </div>
          {/if}
        </button>
    {/each}
  </div>

  <div class="text-xs text-neutral-500 dark:text-neutral-400 italic">
    Symbols follow INT 1 / NOAA Chart No. 1 conventions. Actual chart symbols may vary slightly by hydrographic office.
  </div>
</div>
