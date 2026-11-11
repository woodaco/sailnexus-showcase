<script lang="ts">
  /**
   * America's Cup Evolution
   *
   * Timeline of America's Cup class evolution from 1851 to 2021, with
   * simple profile silhouettes for each era, a speed comparison chart,
   * and key technological innovations labeled per era.
   */

  interface CupEra {
    key: string;
    name: string;
    years: string;
    yearStart: number;
    speed: number;
    color: string;
    colorFaint: string;
    innovation: string;
    desc: string;
    defender?: string;
    challenger?: string;
    loa?: string;
    crew?: string;
    sailArea?: string;
    result?: string;
  }

  const ERAS: CupEra[] = [
    {
      key: 'america',
      name: 'Schooner America',
      years: '1851',
      yearStart: 1851,
      speed: 10,
      color: '#78716c',
      colorFaint: 'rgba(120,113,108,0.12)',
      innovation: 'No official class — the original "100 Guinea Cup" race around the Isle of Wight',
      desc: 'The schooner America defeated the British fleet in 1851, giving the trophy its name.',
      defender: 'Royal Yacht Squadron (17 boats)',
      challenger: 'Schooner America (NYYC)',
      loa: '30.9m (101 ft)',
      crew: '20',
      sailArea: '510 m\u00B2',
      result: 'America won by 20 minutes'
    },
    {
      key: 'schooners',
      name: 'Large Schooners',
      years: '1870-1920',
      yearStart: 1870,
      speed: 12,
      color: '#a16207',
      colorFaint: 'rgba(161,98,7,0.12)',
      innovation: 'Massive gaff schooners up to 140 ft — raw size and sail area dominated',
      desc: 'The "Gilded Age" of Cup racing. Wealthy industrialists sponsored ever-larger yachts to defend and challenge.',
      defender: 'Various NYYC defenders',
      challenger: 'Various British challengers',
      loa: '27-42m (90-140 ft)',
      crew: '50-70',
      sailArea: '900+ m\u00B2',
      result: 'NYYC defended every challenge'
    },
    {
      key: 'jclass',
      name: 'J-Class',
      years: '1930-1937',
      yearStart: 1930,
      speed: 14,
      color: '#eab308',
      colorFaint: 'rgba(234,179,8,0.12)',
      innovation: 'Universal Rule formula; Bermuda rig replaced gaff; 40m+ sloops with professional crews',
      desc: 'The most glamorous era. Enterprise, Rainbow, Ranger, Endeavour — names that defined yacht racing grandeur.',
      defender: 'Enterprise / Rainbow / Ranger',
      challenger: 'Shamrock V / Endeavour I & II',
      loa: '39-42m (128-138 ft)',
      crew: '30+',
      sailArea: '720 m\u00B2',
      result: 'NYYC defended all 4 challenges'
    },
    {
      key: 'twelve',
      name: '12-Metre',
      years: '1958-1987',
      yearStart: 1958,
      speed: 12,
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      innovation: 'International Rule; winged keel (1983); smaller boats made racing more tactical and accessible',
      desc: 'The longest Cup era. Australia II\'s winged keel ended the longest winning streak in sport (132 years).',
      defender: 'Multiple NYYC / SDYC / RNZYS boats',
      challenger: 'Various international',
      loa: '~20m (65 ft)',
      crew: '11',
      sailArea: '~180 m\u00B2',
      result: 'Lost by USA in 1983 (Australia II)'
    },
    {
      key: 'iacc',
      name: 'IACC 75',
      years: '1992-2007',
      yearStart: 1992,
      speed: 15,
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      innovation: 'International America\'s Cup Class formula; carbon fiber, canting ballast, high-tech sails',
      desc: 'A design-box formula that produced beautiful, fast monohulls. The dawn of carbon fiber in Cup racing.',
      defender: 'Various defenders (NZL, SUI)',
      challenger: 'Various international syndicates',
      loa: '24m (79 ft)',
      crew: '17',
      sailArea: '300 m\u00B2',
      result: 'NZ won 1995, 2000; SUI won 2003, 2007'
    },
    {
      key: 'ac72',
      name: 'AC72 Catamaran',
      years: '2013',
      yearStart: 2013,
      speed: 44,
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      innovation: 'Multihull with rigid wing sail; hydrofoiling; 44 knots achieved — faster than the wind',
      desc: 'Oracle Team USA\'s AC72 foiled at speeds that shocked the sailing world. Also brought tragedy — Artemis capsize.',
      defender: 'Oracle Team USA',
      challenger: 'Emirates Team New Zealand',
      loa: '22m (72 ft)',
      crew: '11',
      sailArea: '260 m\u00B2 (wing)',
      result: 'Oracle won 9-8 (historic comeback from 1-8)'
    },
    {
      key: 'ac50',
      name: 'AC50',
      years: '2017',
      yearStart: 2017,
      speed: 47,
      color: '#ef4444',
      colorFaint: 'rgba(239,68,68,0.12)',
      innovation: 'Smaller foiling catamaran; one-design wingsail; crew reduced for safety',
      desc: 'Bermuda\'s Great Sound. New Zealand dominated with cycling-style grinder pedestals generating hydraulic power.',
      defender: 'Oracle Team USA',
      challenger: 'Emirates Team New Zealand',
      loa: '15m (50 ft)',
      crew: '6',
      sailArea: '200 m\u00B2 (wing)',
      result: 'New Zealand won 7-1'
    },
    {
      key: 'ac75',
      name: 'AC75 Foiling Mono',
      years: '2021-present',
      yearStart: 2021,
      speed: 50,
      color: '#10b981',
      colorFaint: 'rgba(16,185,129,0.12)',
      innovation: 'Foiling monohull; T-foil arms; flies above the water at 50+ knots — reinvented the monohull',
      desc: 'Back to monohulls, but nothing like before. AC75s fly on foils, combining monohull heritage with multihull speed.',
      defender: 'Emirates Team New Zealand (2021 & 2024)',
      challenger: 'Luna Rossa (2021) / INEOS Britannia (2024)',
      loa: '22.76m (75 ft)',
      crew: '11',
      sailArea: '200 m\u00B2 (soft sail)',
      result: 'NZ won 2021 (7-3); NZ won 2024 (7-2)'
    }
  ];

  let activeEra = $state<string>('america');
  const active = $derived(ERAS.find(e => e.key === activeEra)!);

  // Timeline geometry
  const SVG_W = 800;
  const SVG_H = 420;
  const TL_Y = 230;
  const SHIP_Y = 150;

  const YEAR_MIN = 1840;
  const YEAR_MAX = 2030;

  function yearToX(year: number): number {
    return 50 + ((year - YEAR_MIN) / (YEAR_MAX - YEAR_MIN)) * (SVG_W - 100);
  }

  // Ship silhouette paths (simple recognizable outlines)
  function shipPath(key: string): string {
    switch (key) {
      case 'america':
        // Gaff schooner — two raked masts, bowsprit
        return 'M-8,28 L0,18 L10,14 L65,14 L72,18 L76,28 Q38,34 -8,28 Z M20,14 L16,-16 L18,-16 L22,14 M18,-14 L40,6 L38,6 L16,-14 M45,14 L41,-20 L43,-20 L47,14 M43,-18 L65,6 L63,6 L41,-18 L-8,14 L-6,14 Z';
      case 'schooners':
        // Large schooner — two tall masts, bowsprit, gaff sails
        return 'M-10,30 L0,18 L12,12 L72,12 L80,18 L84,30 Q42,36 -10,30 Z M24,12 L20,-24 L22,-24 L26,12 M22,-22 L48,4 L46,4 L20,-22 M52,12 L48,-28 L50,-28 L54,12 M50,-26 L76,4 L74,4 L48,-26 L-10,12 L-8,12 Z';
      case 'jclass':
        // J-Class — tall Bermuda rig sloop, long overhangs
        return 'M-4,26 L4,16 L14,12 L72,12 L80,16 L86,26 Q42,34 -4,26 Z M28,12 L28,-36 L30,-36 L30,12 M30,-34 L72,12 L70,12 L28,-34 Z M28,10 L68,8 L68,10 Z';
      case 'twelve':
        // 12-Metre — sleek, moderate rig
        return 'M0,24 L6,16 L16,12 L62,12 L70,16 L74,24 Q38,30 0,24 Z M24,12 L24,-28 L26,-28 L26,12 M26,-26 L58,12 L56,12 L24,-26 Z M24,10 L54,8 L54,10 Z';
      case 'iacc':
        // IACC — slightly wider, taller rig, bulb keel
        return 'M-2,24 L6,16 L18,12 L66,12 L74,16 L78,24 Q38,30 -2,24 Z M26,12 L26,-32 L28,-32 L28,12 M28,-30 L64,12 L62,12 L26,-30 Z M26,10 L60,8 L60,10 Z M38,26 L38,34 L42,34 L42,26';
      case 'ac72':
        // Catamaran with wing sail
        return 'M0,22 L4,16 L14,14 L34,14 L38,16 L40,22 Q20,26 0,22 Z M42,22 L46,16 L56,14 L76,14 L80,16 L82,22 Q62,26 42,22 Z M38,14 L38,-34 L42,-34 L42,14 M42,-32 L58,6 L56,6 L40,-32 Z M10,24 L6,24 L4,26 L6,28 L10,28 L12,24 Z M70,24 L66,24 L64,26 L66,28 L70,28 L72,24 Z';
      case 'ac50':
        // Smaller foiling catamaran
        return 'M2,20 L6,14 L14,12 L30,12 L34,14 L36,20 Q18,24 2,20 Z M40,20 L44,14 L52,12 L68,12 L72,14 L74,20 Q58,24 40,20 Z M34,12 L34,-30 L38,-30 L38,12 M38,-28 L52,6 L50,6 L36,-28 Z M8,22 L4,22 L2,24 L4,26 L8,26 L10,22 Z M64,22 L60,22 L58,24 L60,26 L64,26 L66,22 Z';
      case 'ac75':
        // Foiling monohull — T-foil arms extending
        return 'M4,20 L10,14 L20,12 L58,12 L66,14 L70,20 Q38,26 4,20 Z M32,12 L32,-38 L34,-38 L34,12 M34,-36 L60,12 L58,12 L32,-36 Z M32,10 L56,8 L56,10 Z M12,22 L2,22 L0,24 L2,26 L12,26 L14,22 Z M58,22 L68,22 L70,24 L68,26 L58,26 L56,22 Z';
      default:
        return 'M0,20 L80,20 L80,30 L0,30 Z';
    }
  }

  function shipScale(key: string): number {
    switch (key) {
      case 'america':    return 0.8;
      case 'schooners':  return 1.0;
      case 'jclass':     return 1.1;
      case 'twelve':     return 0.85;
      case 'iacc':       return 0.9;
      case 'ac72':       return 1.05;
      case 'ac50':       return 0.95;
      case 'ac75':       return 0.95;
      default:           return 0.8;
    }
  }

  // Max speed for bar chart scale
  const MAX_SPEED = 55;
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font mb-4">
    America's Cup Class Evolution
  </h3>

  <!-- Era toggle pills -->
  <div class="flex flex-wrap gap-2 mb-5">
    {#each ERAS as era}
      <button type="button"
        class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border {activeEra === era.key
          ? 'text-white shadow-md'
          : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
        style={activeEra === era.key ? `background: ${era.color}; border-color: ${era.color};` : ''}
        onclick={() => (activeEra = era.key)}
      >
        {era.name}
      </button>
    {/each}
  </div>

  <!-- Main SVG with timeline and ships -->
  <div class="overflow-x-auto rounded-xl border border-neutral-200 dark:border-neutral-800" style="scrollbar-width: thin;">
    <svg viewBox="0 0 {SVG_W} {SVG_H}" class="w-full min-w-[700px]" role="img" aria-label="America's Cup class evolution timeline from 1851 to 2021">
      <!-- Background -->
      <rect width={SVG_W} height={SVG_H} rx="12" fill="#0c1425" />

      <!-- Water below timeline -->
      <rect x="0" y={TL_Y + 20} width={SVG_W} height={SVG_H - TL_Y - 20} fill="rgba(12,74,110,0.15)" rx="0" />

      <!-- Timeline bar -->
      <line x1="40" y1={TL_Y} x2={SVG_W - 40} y2={TL_Y} stroke="#334155" stroke-width="2" />

      <!-- Decade ticks -->
      {#each [1850, 1870, 1890, 1910, 1930, 1950, 1970, 1990, 2010, 2030] as year}
        {@const tx = yearToX(year)}
        <line x1={tx} y1={TL_Y - 5} x2={tx} y2={TL_Y + 5} stroke="#475569" stroke-width="1" />
        <text x={tx} y={TL_Y + 18} text-anchor="middle" fill="#64748b" font-size="9">{year}</text>
      {/each}

      <!-- Ship profiles along timeline -->
      {#each ERAS as era}
        {@const ex = yearToX(era.yearStart)}
        {@const isActive = activeEra === era.key}
        {@const sc = shipScale(era.key)}

        <!-- Connector line -->
        <line
          x1={ex} y1={SHIP_Y + 16 * sc} x2={ex} y2={TL_Y}
          stroke={isActive ? era.color : '#334155'}
          stroke-width={isActive ? 1.5 : 0.6}
          stroke-dasharray={isActive ? '0' : '3 3'}
        />

        <!-- Timeline dot -->
        <circle cx={ex} cy={TL_Y} r={isActive ? 5 : 3} fill={isActive ? era.color : '#475569'} />

        <!-- Ship silhouette -->
        <!-- svelte-ignore a11y_click_events_have_key_events -->
        <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
        <g
          transform="translate({ex - 38 * sc}, {SHIP_Y - 18 * sc}) scale({sc})"
          class="cursor-pointer transition-opacity duration-200"
          opacity={isActive ? 1 : 0.35}
          onclick={() => (activeEra = era.key)}
          onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); activeEra = era.key; } }}
          role="button"
          tabindex="0"
          aria-label="{era.name} ({era.years})"
        >
          <path
            d={shipPath(era.key)}
            fill={isActive ? era.color : '#64748b'}
            fill-opacity={isActive ? 0.3 : 0.15}
            stroke={isActive ? era.color : '#64748b'}
            stroke-width="1.2"
            stroke-linejoin="round"
          />
        </g>

        <!-- Name label above ship -->
        <text
          x={ex}
          y={SHIP_Y - 26 * sc}
          text-anchor="middle"
          fill={isActive ? era.color : '#64748b'}
          font-size={isActive ? 11 : 9}
          font-weight={isActive ? '700' : '500'}
          class="pointer-events-none"
        >{era.name}</text>

        <!-- Year label -->
        <text
          x={ex}
          y={SHIP_Y - 14 * sc}
          text-anchor="middle"
          fill={isActive ? era.color : '#64748b'}
          font-size="8"
          opacity={isActive ? 0.9 : 0.5}
          class="pointer-events-none"
        >{era.years}</text>
      {/each}

      <!-- Speed comparison bar chart below timeline -->
      <text x={50} y={TL_Y + 40} fill="#94a3b8" font-size="10" font-weight="600">Top Speed (knots)</text>
      {#each ERAS as era, i}
        {@const barX = 50}
        {@const barY = TL_Y + 52 + i * 18}
        {@const barW = (era.speed / MAX_SPEED) * (SVG_W - 200)}
        {@const isActive = activeEra === era.key}

        <text x={barX - 4} y={barY + 10} text-anchor="end" fill={isActive ? era.color : '#64748b'} font-size="8" font-weight={isActive ? '700' : '400'}>
          {era.name.length > 16 ? era.name.slice(0, 14) + '..' : era.name}
        </text>
        <rect x={barX + 100} y={barY + 1} width={barW} height={12} rx="3"
          fill={isActive ? era.color : '#334155'}
          fill-opacity={isActive ? 0.6 : 0.3}
          stroke={isActive ? era.color : 'none'}
          stroke-width="0.5"
        />
        <text x={barX + 104 + barW} y={barY + 11} fill={isActive ? era.color : '#64748b'} font-size="9" font-weight="600">
          {era.speed} kt
        </text>
      {/each}
    </svg>
  </div>

  <!-- Detail card -->
  <div class="mt-5 p-4 rounded-xl border transition-all duration-200" style="border-color: {active.color}30; background: {active.colorFaint};">
    <div class="flex items-center gap-2 mb-3">
      <span class="w-3 h-3 rounded-full" style="background: {active.color};"></span>
      <h4 class="text-base font-bold text-neutral-900 dark:text-white">{active.name}</h4>
      <span class="text-sm text-neutral-500 dark:text-neutral-400">({active.years})</span>
    </div>

    <!-- Boat specs grid -->
    {#if active.loa || active.crew || active.sailArea}
      <div class="grid grid-cols-2 sm:grid-cols-5 gap-2 mb-3">
        {#if active.loa}
          <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
            <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">LOA</div>
            <div class="text-xs font-semibold text-neutral-900 dark:text-white">{active.loa}</div>
          </div>
        {/if}
        {#if active.crew}
          <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
            <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Crew</div>
            <div class="text-xs font-semibold text-neutral-900 dark:text-white">{active.crew}</div>
          </div>
        {/if}
        {#if active.sailArea}
          <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
            <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Sail Area</div>
            <div class="text-xs font-semibold text-neutral-900 dark:text-white">{active.sailArea}</div>
          </div>
        {/if}
        <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
          <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Top Speed</div>
          <div class="text-xs font-bold" style="color: {active.color};">{active.speed} knots</div>
        </div>
        {#if active.result}
          <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
            <div class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider">Result</div>
            <div class="text-xs font-semibold text-neutral-900 dark:text-white">{active.result}</div>
          </div>
        {/if}
      </div>
    {/if}

    <!-- Defender / Challenger -->
    {#if active.defender || active.challenger}
      <div class="grid grid-cols-1 sm:grid-cols-2 gap-2 mb-3">
        {#if active.defender}
          <div class="flex items-start gap-2 p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
            <span class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider font-semibold flex-shrink-0">Defender:</span>
            <span class="text-xs text-neutral-900 dark:text-white">{active.defender}</span>
          </div>
        {/if}
        {#if active.challenger}
          <div class="flex items-start gap-2 p-2 rounded-lg bg-neutral-100 dark:bg-neutral-800/50">
            <span class="text-[10px] text-neutral-500 dark:text-neutral-400 uppercase tracking-wider font-semibold flex-shrink-0">Challenger:</span>
            <span class="text-xs text-neutral-900 dark:text-white">{active.challenger}</span>
          </div>
        {/if}
      </div>
    {/if}

    <div class="flex flex-col sm:flex-row gap-4">
      <div class="flex-1">
        <div class="text-xs text-neutral-500 dark:text-neutral-400 uppercase tracking-wider mb-1">Key Innovation</div>
        <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">{active.innovation}</p>
      </div>
      <div class="flex-1">
        <p class="text-sm text-neutral-600 dark:text-neutral-300 leading-relaxed">{active.desc}</p>
      </div>
    </div>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    170 years of America's Cup evolution — from gaff schooners to foiling monohulls at 50 knots
  </figcaption>
</figure>
