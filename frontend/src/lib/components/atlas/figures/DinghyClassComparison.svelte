<script lang="ts">
  /**
   * Dinghy / One-Design Class Comparison
   *
   * Interactive spec-card grid for eight iconic dinghy classes.
   * Toggle individual classes to view specs, or select two for
   * side-by-side comparison mode. Each card includes a simple
   * side-profile silhouette SVG, key specs, Olympic badge,
   * designer credit, and a "best for" tag.
   */

  type OlympicStatus = 'current' | 'former' | 'never';
  type BestFor = 'youth' | 'solo' | 'double' | 'foiling' | 'keelboat' | 'multihull';
  type SortKey = 'name' | 'speed' | 'stability' | 'ease' | 'crew' | 'popularity';
  type Difficulty = 'beginner' | 'intermediate' | 'advanced' | 'expert';

  interface DinghyClass {
    key: string;
    name: string;
    color: string;
    colorFaint: string;
    loa: string;
    beam: string;
    sailArea: string;
    crew: number;
    weight: string;
    olympic: OlympicStatus;
    yearDesigned: number;
    designer: string;
    numberBuilt: string;
    bestFor: BestFor;
    bestForLabel: string;
    description: string;
    topSpeed: number; // knots
    stability: number; // 1-5
    easeOfLearning: number; // 1-5
    popularity: number; // 1-5
    difficulty: Difficulty;
    typicalCrewWeight?: string;
    hullMaterial: string;
    classAssociation?: string;
  }

  const CLASSES: DinghyClass[] = [
    {
      key: 'optimist',
      name: 'Optimist',
      color: '#22d3ee',
      colorFaint: 'rgba(34,211,238,0.12)',
      loa: '2.31 m (7\' 7")',
      beam: '1.13 m (3\' 8")',
      sailArea: '3.25 m\u00B2 (35 ft\u00B2)',
      crew: 1,
      weight: '35 kg (77 lb)',
      olympic: 'never',
      yearDesigned: 1947,
      designer: 'Clark Mills',
      numberBuilt: '500,000+',
      bestFor: 'youth',
      bestForLabel: 'Youth Sailing',
      description: 'The world\'s most popular single-handed dinghy for young sailors. A flat-bottomed pram with a spritsail rig, it has launched more racing careers than any other class.',
      topSpeed: 6, stability: 5, easeOfLearning: 5, popularity: 5, difficulty: 'beginner',
      typicalCrewWeight: '30-55 kg', hullMaterial: 'Fibreglass / Rotomould', classAssociation: 'IODA'
    },
    {
      key: 'laser',
      name: 'Laser / ILCA',
      color: '#0ea5e9',
      colorFaint: 'rgba(14,165,233,0.12)',
      loa: '4.23 m (13\' 10")',
      beam: '1.37 m (4\' 6")',
      sailArea: '7.06 m\u00B2 (76 ft\u00B2)',
      crew: 1,
      weight: '58.97 kg (130 lb)',
      olympic: 'current',
      yearDesigned: 1970,
      designer: 'Bruce Kirby',
      numberBuilt: '225,000+',
      bestFor: 'solo',
      bestForLabel: 'Solo Racing',
      description: 'The definitive one-design singlehander. Strict class rules mean identical boats — pure sailor skill decides. Three rig sizes (4.7, Radial, Standard) serve all weights.',
      topSpeed: 14, stability: 3, easeOfLearning: 3, popularity: 5, difficulty: 'intermediate',
      typicalCrewWeight: '55-85 kg', hullMaterial: 'Fibreglass', classAssociation: 'ILCA'
    },
    {
      key: '420',
      name: '420',
      color: '#10b981',
      colorFaint: 'rgba(16,185,129,0.12)',
      loa: '4.20 m (13\' 9")',
      beam: '1.63 m (5\' 4")',
      sailArea: '10.25 m\u00B2 (110 ft\u00B2)',
      crew: 2,
      weight: '100 kg (220 lb)',
      olympic: 'never',
      yearDesigned: 1960,
      designer: 'Christian Maury',
      numberBuilt: '56,000+',
      bestFor: 'double',
      bestForLabel: 'Youth Double',
      description: 'The go-to double-handed trainer for youth and college sailors worldwide. Features a trapeze, spinnaker, and responsive handling that teaches advanced racing skills.',
      topSpeed: 12, stability: 3, easeOfLearning: 3, popularity: 4, difficulty: 'intermediate',
      typicalCrewWeight: '100-140 kg combined', hullMaterial: 'Fibreglass', classAssociation: 'International 420 Class'
    },
    {
      key: '49er',
      name: '49er',
      color: '#f97316',
      colorFaint: 'rgba(249,115,22,0.12)',
      loa: '4.99 m (16\' 4")',
      beam: '2.90 m (9\' 6")',
      sailArea: '21.2 m\u00B2 (228 ft\u00B2)',
      crew: 2,
      weight: '125 kg (276 lb)',
      olympic: 'current',
      yearDesigned: 1995,
      designer: 'Julian Bethwaite',
      numberBuilt: '3,500+',
      bestFor: 'double',
      bestForLabel: 'Double Skiff',
      description: 'An asymmetric-spinnaker skiff that demands elite athleticism. Both crew fly on twin trapezes, planing at 20+ knots in moderate breeze. The pinnacle of Olympic dinghy racing.',
      topSpeed: 22, stability: 1, easeOfLearning: 1, popularity: 3, difficulty: 'expert',
      typicalCrewWeight: '140-155 kg combined', hullMaterial: 'Carbon/fibreglass composite', classAssociation: 'International 49er Class'
    },
    {
      key: 'moth',
      name: 'International Moth',
      color: '#a855f7',
      colorFaint: 'rgba(168,85,247,0.12)',
      loa: '3.35 m (11\' 0")',
      beam: '2.25 m (7\' 5")',
      sailArea: '8.0 m\u00B2 (86 ft\u00B2)',
      crew: 1,
      weight: '30 kg (66 lb)',
      olympic: 'never',
      yearDesigned: 1928,
      designer: 'Development class',
      numberBuilt: '4,000+',
      bestFor: 'foiling',
      bestForLabel: 'Foiling',
      description: 'The original development class, reborn as a hydrofoiling marvel. Modern Moths fly above the water on T-foils at 30+ knots. A testing ground for cutting-edge sailing technology.',
      topSpeed: 33, stability: 1, easeOfLearning: 1, popularity: 2, difficulty: 'expert',
      typicalCrewWeight: '65-85 kg', hullMaterial: 'Carbon fibre', classAssociation: 'IMCA'
    },
    {
      key: 'star',
      name: 'Star',
      color: '#eab308',
      colorFaint: 'rgba(234,179,8,0.12)',
      loa: '6.92 m (22\' 8")',
      beam: '1.73 m (5\' 8")',
      sailArea: '26.5 m\u00B2 (285 ft\u00B2)',
      crew: 2,
      weight: '671 kg (1,479 lb)',
      olympic: 'former',
      yearDesigned: 1911,
      designer: 'Francis Sweisguth',
      numberBuilt: '8,600+',
      bestFor: 'keelboat',
      bestForLabel: 'Keelboat',
      description: 'The oldest Olympic class (1932-2012). A heavy, ballasted keelboat with a powerful rig that rewards tactical mastery and smooth boat handling over raw athleticism.',
      topSpeed: 10, stability: 5, easeOfLearning: 4, popularity: 3, difficulty: 'advanced',
      typicalCrewWeight: '150-190 kg combined', hullMaterial: 'Fibreglass', classAssociation: 'ISCYRA'
    },
    {
      key: 'dragon',
      name: 'Dragon',
      color: '#ef4444',
      colorFaint: 'rgba(239,68,68,0.12)',
      loa: '8.90 m (29\' 2")',
      beam: '1.95 m (6\' 5")',
      sailArea: '27.7 m\u00B2 (298 ft\u00B2)',
      crew: 3,
      weight: '1,700 kg (3,748 lb)',
      olympic: 'former',
      yearDesigned: 1929,
      designer: 'Johan Anker',
      numberBuilt: '5,500+',
      bestFor: 'keelboat',
      bestForLabel: 'Classic Keelboat',
      description: 'An elegant one-design keelboat with Olympic heritage (1948-1972). Still fiercely raced worldwide with a dedicated Corinthian fleet. Known for graceful lines and close fleet racing.',
      topSpeed: 9, stability: 5, easeOfLearning: 4, popularity: 3, difficulty: 'advanced',
      typicalCrewWeight: '240-280 kg combined', hullMaterial: 'Fibreglass / Cold-moulded wood', classAssociation: 'IDA'
    },
    {
      key: 'hobie16',
      name: 'Hobie 16',
      color: '#f59e0b',
      colorFaint: 'rgba(245,158,11,0.12)',
      loa: '5.05 m (16\' 7")',
      beam: '2.41 m (7\' 11")',
      sailArea: '20.25 m\u00B2 (218 ft\u00B2)',
      crew: 2,
      weight: '145 kg (320 lb)',
      olympic: 'never',
      yearDesigned: 1969,
      designer: 'Hobie Alter',
      numberBuilt: '130,000+',
      bestFor: 'multihull',
      bestForLabel: 'Beach Cat',
      description: 'The boat that launched the beach catamaran revolution. Asymmetric hulls, no centerboards, and a beloved tendency to fly a hull. Sailed on every beach from Maui to the Mediterranean.',
      topSpeed: 18, stability: 2, easeOfLearning: 3, popularity: 5, difficulty: 'intermediate',
      typicalCrewWeight: '120-170 kg combined', hullMaterial: 'Rotomould polyethylene', classAssociation: 'Hobie Class Association'
    }
  ];

  let selectedKeys = $state<string[]>(['laser']);
  let compareMode = $state(false);
  let sortBy = $state<SortKey>('name');

  const SORT_OPTIONS: { key: SortKey; label: string }[] = [
    { key: 'name', label: 'Name' },
    { key: 'speed', label: 'Top Speed' },
    { key: 'stability', label: 'Stability' },
    { key: 'ease', label: 'Ease of Learning' },
    { key: 'crew', label: 'Crew Size' },
    { key: 'popularity', label: 'Popularity' },
  ];

  const sortedClasses = $derived.by(() => {
    const arr = [...CLASSES];
    switch (sortBy) {
      case 'speed': return arr.sort((a, b) => b.topSpeed - a.topSpeed);
      case 'stability': return arr.sort((a, b) => b.stability - a.stability);
      case 'ease': return arr.sort((a, b) => b.easeOfLearning - a.easeOfLearning);
      case 'crew': return arr.sort((a, b) => a.crew - b.crew);
      case 'popularity': return arr.sort((a, b) => b.popularity - a.popularity);
      default: return arr.sort((a, b) => a.name.localeCompare(b.name));
    }
  });

  function difficultyColor(d: Difficulty): { color: string; bg: string } {
    switch (d) {
      case 'beginner': return { color: '#22c55e', bg: 'rgba(34,197,94,0.12)' };
      case 'intermediate': return { color: '#0ea5e9', bg: 'rgba(14,165,233,0.12)' };
      case 'advanced': return { color: '#f97316', bg: 'rgba(249,115,22,0.12)' };
      case 'expert': return { color: '#ef4444', bg: 'rgba(239,68,68,0.12)' };
    }
  }

  function ratingDots(value: number, max: number = 5): string {
    return Array.from({length: max}, (_, i) => i < value ? '\u2B24' : '\u25CB').join(' ');
  }

  function toggleClass(key: string) {
    if (compareMode) {
      const idx = selectedKeys.indexOf(key);
      if (idx >= 0) {
        selectedKeys = selectedKeys.filter(k => k !== key);
      } else if (selectedKeys.length < 2) {
        selectedKeys = [...selectedKeys, key];
      } else {
        // Replace oldest selection
        selectedKeys = [selectedKeys[1], key];
      }
    } else {
      selectedKeys = [key];
    }
  }

  function toggleCompareMode() {
    compareMode = !compareMode;
    if (!compareMode && selectedKeys.length > 1) {
      selectedKeys = [selectedKeys[0]];
    }
  }

  function olympicBadge(status: OlympicStatus): { label: string; color: string; bg: string } {
    switch (status) {
      case 'current':
        return { label: 'Olympic Class', color: '#fbbf24', bg: 'rgba(251,191,36,0.15)' };
      case 'former':
        return { label: 'Former Olympic', color: '#94a3b8', bg: 'rgba(148,163,184,0.12)' };
      case 'never':
        return { label: 'Non-Olympic', color: '#64748b', bg: 'rgba(100,116,139,0.08)' };
    }
  }

  function bestForColor(bf: BestFor): string {
    switch (bf) {
      case 'youth': return '#22d3ee';
      case 'solo': return '#0ea5e9';
      case 'double': return '#10b981';
      case 'foiling': return '#a855f7';
      case 'keelboat': return '#eab308';
      case 'multihull': return '#f59e0b';
    }
  }

  const selectedClasses = $derived(CLASSES.filter(c => selectedKeys.includes(c.key)));

  const BG = '#0c1425';
  const HULL = '#cbd5e1';
  const WATER = '#0c4a6e';
  const MAST = '#94a3b8';

  /**
   * Draws a simplified side-profile dinghy silhouette in the
   * given SVG coordinate system (cx, cy = center bottom of hull).
   * Returns path + rig elements as an SVG string.
   */
  function silhouetteParams(key: string): {
    hullW: number;
    hullH: number;
    mastH: number;
    hasTrap: boolean;
    hasSpi: boolean;
    hasFoils: boolean;
    isCat: boolean;
    isKeelboat: boolean;
  } {
    switch (key) {
      case 'optimist':
        return { hullW: 36, hullH: 10, mastH: 50, hasTrap: false, hasSpi: false, hasFoils: false, isCat: false, isKeelboat: false };
      case 'laser':
        return { hullW: 50, hullH: 10, mastH: 65, hasTrap: false, hasSpi: false, hasFoils: false, isCat: false, isKeelboat: false };
      case '420':
        return { hullW: 50, hullH: 10, mastH: 62, hasTrap: true, hasSpi: true, hasFoils: false, isCat: false, isKeelboat: false };
      case '49er':
        return { hullW: 55, hullH: 9, mastH: 70, hasTrap: true, hasSpi: true, hasFoils: false, isCat: false, isKeelboat: false };
      case 'moth':
        return { hullW: 40, hullH: 7, mastH: 60, hasTrap: false, hasSpi: false, hasFoils: true, isCat: false, isKeelboat: false };
      case 'star':
        return { hullW: 65, hullH: 14, mastH: 72, hasTrap: false, hasSpi: false, hasFoils: false, isCat: false, isKeelboat: true };
      case 'dragon':
        return { hullW: 75, hullH: 16, mastH: 78, hasTrap: false, hasSpi: false, hasFoils: false, isCat: false, isKeelboat: true };
      case 'hobie16':
        return { hullW: 55, hullH: 8, mastH: 68, hasTrap: true, hasSpi: false, hasFoils: false, isCat: true, isKeelboat: false };
      default:
        return { hullW: 50, hullH: 10, mastH: 60, hasTrap: false, hasSpi: false, hasFoils: false, isCat: false, isKeelboat: false };
    }
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex flex-wrap items-center justify-between gap-3 mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Dinghy &amp; One-Design Class Comparison
    </h3>
    <button type="button"
      class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border
        {compareMode
          ? 'bg-ocean-600 text-white border-ocean-600 shadow-md'
          : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-ocean-500 hover:text-ocean-400'}"
      onclick={toggleCompareMode}
    >
      {compareMode ? 'Exit Compare' : 'Compare Two'}
    </button>
  </div>

  {#if compareMode}
    <p class="text-xs text-neutral-500 dark:text-neutral-400 mb-3">
      Select two classes below to compare side by side.
    </p>
  {/if}

  <!-- Sort controls -->
  <div class="flex flex-wrap items-center gap-2 mb-3">
    <span class="text-xs text-neutral-500 dark:text-neutral-400 font-medium">Sort by:</span>
    {#each SORT_OPTIONS as opt}
      <button type="button"
        class="px-2 py-1 rounded-lg text-[10px] font-medium transition-colors
          {sortBy === opt.key
            ? 'bg-ocean-100 dark:bg-ocean-950/40 text-ocean-700 dark:text-ocean-300 border border-ocean-300 dark:border-ocean-800'
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-500 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
        onclick={() => sortBy = opt.key}
      >
        {opt.label}
      </button>
    {/each}
  </div>

  <!-- Class selector pills -->
  <div class="flex flex-wrap gap-2 mb-5">
    {#each sortedClasses as cls}
      <button type="button"
        class="px-3 py-1.5 rounded-full text-xs font-semibold transition-all duration-200 border
          {selectedKeys.includes(cls.key)
            ? 'text-white shadow-md'
            : 'text-neutral-400 border-neutral-300 dark:border-neutral-700 hover:border-neutral-400 dark:hover:border-neutral-500'}"
        style={selectedKeys.includes(cls.key) ? `background: ${cls.color}; border-color: ${cls.color};` : ''}
        onclick={() => toggleClass(cls.key)}
      >
        {cls.name}
      </button>
    {/each}
  </div>

  <!-- Cards -->
  <div class="grid {compareMode && selectedClasses.length === 2 ? 'grid-cols-1 md:grid-cols-2' : 'grid-cols-1'} gap-5">
    {#each selectedClasses as cls (cls.key)}
      {@const params = silhouetteParams(cls.key)}
      {@const badge = olympicBadge(cls.olympic)}
      <div class="rounded-xl border p-4 transition-all duration-200" style="border-color: {cls.color}; background: {cls.colorFaint};">
        <!-- Silhouette SVG -->
        <svg viewBox="0 0 200 120" class="w-full max-w-[280px] mx-auto mb-4" role="img" aria-label="{cls.name} side profile silhouette">
          <rect width="200" height="120" rx="8" fill={BG} />
          <!-- Water -->
          <rect x="0" y="82" width="200" height="38" rx="0" fill={WATER} fill-opacity="0.3" />
          <path d="M0,84 Q25,80 50,84 Q75,88 100,84 Q125,80 150,84 Q175,88 200,84" stroke="#38bdf8" stroke-width="0.7" fill="none" opacity="0.4" />

          {#if params.isCat}
            <!-- Catamaran twin hulls -->
            <path d="M{100-params.hullW/2},80 L{100-params.hullW/2+5},75 L{100-params.hullW/2+params.hullW-5},75 L{100+params.hullW/2},80 Q{100},84 {100-params.hullW/2},80 Z"
              fill={HULL} stroke="#94a3b8" stroke-width="0.8" transform="translate(0, -8)" />
            <path d="M{100-params.hullW/2},80 L{100-params.hullW/2+5},75 L{100-params.hullW/2+params.hullW-5},75 L{100+params.hullW/2},80 Q{100},84 {100-params.hullW/2},80 Z"
              fill={HULL} stroke="#94a3b8" stroke-width="0.8" transform="translate(0, 8)" />
            <!-- Cross beams -->
            <line x1={100-params.hullW/4} y1="72" x2={100-params.hullW/4} y2="88" stroke={MAST} stroke-width="1.2" />
            <line x1={100+params.hullW/4} y1="72" x2={100+params.hullW/4} y2="88" stroke={MAST} stroke-width="1.2" />
            <!-- Trampoline -->
            <rect x={100-params.hullW/4} y="73" width={params.hullW/2} height="14" fill={cls.color} fill-opacity="0.08" stroke={cls.color} stroke-width="0.5" stroke-dasharray="2 1" />
          {:else}
            <!-- Single hull -->
            <path d="M{100-params.hullW/2},80 L{100-params.hullW/2+5},{80-params.hullH} L{100+params.hullW/2-5},{80-params.hullH} L{100+params.hullW/2},80 Q{100},{80+params.hullH/2} {100-params.hullW/2},80 Z"
              fill={HULL} stroke="#94a3b8" stroke-width="0.8" />
            {#if params.isKeelboat}
              <!-- Keel -->
              <path d="M{100-3},82 L{100-2},100 L{100+2},100 L{100+3},82" fill="#94a3b8" stroke="#78716c" stroke-width="0.6" />
              <!-- Ballast bulb for Star/Dragon -->
              <ellipse cx="100" cy="100" rx="5" ry="2" fill="#78716c" />
            {:else}
              <!-- Centerboard / daggerboard -->
              <path d="M{100},82 L{100-1},95 L{100+1},95 L{100},82" fill="#94a3b8" stroke="#78716c" stroke-width="0.5" />
            {/if}
          {/if}

          {#if params.hasFoils}
            <!-- T-foil forward -->
            <line x1={100-params.hullW/4} y1="82" x2={100-params.hullW/4} y2="102" stroke={cls.color} stroke-width="1.2" />
            <line x1={100-params.hullW/4-8} y1="102" x2={100-params.hullW/4+8} y2="102" stroke={cls.color} stroke-width="1.5" />
            <!-- T-foil aft -->
            <line x1={100+params.hullW/4} y1="82" x2={100+params.hullW/4} y2="96" stroke={cls.color} stroke-width="1" />
            <line x1={100+params.hullW/4-6} y1="96" x2={100+params.hullW/4+6} y2="96" stroke={cls.color} stroke-width="1.2" />
          {/if}

          <!-- Mast -->
          <line x1={100-params.hullW/6} y1={80-params.hullH} x2={100-params.hullW/6} y2={80-params.hullH-params.mastH} stroke={MAST} stroke-width="1.8" />

          <!-- Mainsail -->
          <path d="M{100-params.hullW/6+1},{80-params.hullH-params.mastH+3} Q{100+params.hullW/4},{80-params.hullH-params.mastH/2} {100+params.hullW/3},{80-params.hullH-2} L{100-params.hullW/6},{80-params.hullH-3} Z"
            fill={cls.color} fill-opacity="0.2" stroke={cls.color} stroke-width="1" />

          <!-- Jib / headsail -->
          <path d="M{100-params.hullW/6-1},{80-params.hullH-params.mastH+5} Q{100-params.hullW/3},{80-params.hullH-params.mastH/3} {100-params.hullW/2+5},{80-params.hullH} L{100-params.hullW/6},{80-params.hullH-5} Z"
            fill={cls.color} fill-opacity="0.12" stroke={cls.color} stroke-width="0.8" />

          {#if params.hasSpi}
            <!-- Spinnaker hint (small asymmetric kite outline) -->
            <path d="M{100-params.hullW/6},{80-params.hullH-params.mastH+8} Q{100-params.hullW/2-10},{80-params.hullH-params.mastH/2+5} {100-params.hullW/2},{80-params.hullH+5}"
              fill="none" stroke={cls.color} stroke-width="0.6" stroke-dasharray="2 2" opacity="0.5" />
          {/if}

          {#if params.hasTrap}
            <!-- Trapeze wire hint -->
            <line x1={100-params.hullW/6} y1={80-params.hullH-params.mastH+12} x2={100+params.hullW/3+5} y2={80-params.hullH-4}
              stroke="#fbbf24" stroke-width="0.6" stroke-dasharray="2 2" opacity="0.5" />
          {/if}

          <!-- Class name -->
          <text x="100" y="115" text-anchor="middle" fill={cls.color} font-size="9" font-weight="700">{cls.name.toUpperCase()}</text>
        </svg>

        <!-- Spec details -->
        <div class="space-y-3">
          <div class="flex items-center gap-2 flex-wrap">
            <h4 class="text-base font-bold text-neutral-900 dark:text-white flex items-center gap-2">
              <span class="w-3 h-3 rounded-full" style="background: {cls.color};"></span>
              {cls.name}
            </h4>
            <!-- Olympic badge -->
            <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold" style="color: {badge.color}; background: {badge.bg};">
              {badge.label}
            </span>
            <!-- Best for tag -->
            <span class="px-2 py-0.5 rounded-full text-[10px] font-semibold" style="color: {bestForColor(cls.bestFor)}; background: rgba(0,0,0,0.06);">
              {cls.bestForLabel}
            </span>
          </div>

          <p class="text-sm text-neutral-600 dark:text-neutral-300 leading-relaxed">{cls.description}</p>

          <!-- Specs grid -->
          <div class="grid grid-cols-2 sm:grid-cols-3 gap-2 text-xs">
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">LOA</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.loa}</div>
            </div>
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Beam</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.beam}</div>
            </div>
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Sail Area</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.sailArea}</div>
            </div>
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Crew</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.crew}</div>
            </div>
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Weight</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.weight}</div>
            </div>
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Year</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.yearDesigned}</div>
            </div>
          </div>

          <!-- Performance ratings -->
          <div class="grid grid-cols-2 sm:grid-cols-4 gap-2 text-xs">
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Top Speed</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.topSpeed} knots</div>
            </div>
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Stability</div>
              <div class="font-semibold" style="color: {cls.color}; font-size: 10px;">{ratingDots(cls.stability)}</div>
            </div>
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Ease of Learning</div>
              <div class="font-semibold" style="color: {cls.color}; font-size: 10px;">{ratingDots(cls.easeOfLearning)}</div>
            </div>
            {#if true}
              {@const dc = difficultyColor(cls.difficulty)}
              <div class="p-2 rounded-lg" style="background: {dc.bg};">
                <div class="text-neutral-500 dark:text-neutral-400">Difficulty</div>
                <div class="font-semibold capitalize" style="color: {dc.color};">{cls.difficulty}</div>
              </div>
            {/if}
          </div>

          <!-- Extra details -->
          <div class="grid grid-cols-2 sm:grid-cols-3 gap-2 text-xs">
            {#if cls.typicalCrewWeight}
              <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
                <div class="text-neutral-500 dark:text-neutral-400">Crew Weight</div>
                <div class="font-semibold text-neutral-900 dark:text-white">{cls.typicalCrewWeight}</div>
              </div>
            {/if}
            <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
              <div class="text-neutral-500 dark:text-neutral-400">Hull Material</div>
              <div class="font-semibold text-neutral-900 dark:text-white">{cls.hullMaterial}</div>
            </div>
            {#if cls.classAssociation}
              <div class="p-2 rounded-lg bg-neutral-100 dark:bg-neutral-900">
                <div class="text-neutral-500 dark:text-neutral-400">Class Assoc.</div>
                <div class="font-semibold text-neutral-900 dark:text-white">{cls.classAssociation}</div>
              </div>
            {/if}
          </div>

          <!-- Designer + number built -->
          <div class="flex flex-wrap gap-x-4 gap-y-1 text-xs text-neutral-500 dark:text-neutral-400">
            <span>Designer: <span class="text-neutral-700 dark:text-neutral-300 font-medium">{cls.designer}</span></span>
            {#if cls.numberBuilt}
              <span>Built: <span class="text-neutral-700 dark:text-neutral-300 font-medium">{cls.numberBuilt}</span></span>
            {/if}
          </div>
        </div>
      </div>
    {/each}
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-4 italic">
    {compareMode
      ? 'Side-by-side comparison mode \u2014 select two classes above'
      : 'Select a class above to view specs, or enable Compare Two for side-by-side'}
  </figcaption>
</figure>
