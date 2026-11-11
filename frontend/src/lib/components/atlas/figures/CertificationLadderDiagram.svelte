<script lang="ts">
  /**
   * Certification Ladder Diagram — Sailing Qualification Progression
   *
   * Visual progression showing certification paths for RYA, ASA, and USCG.
   * Each level displayed as a step/rung with requirements. Color progression
   * from light (beginner) to dark (advanced).
   */

  type CertSystem = 'rya' | 'asa' | 'uscg';
  let activeSystem = $state<CertSystem>('rya');

  interface CertLevel {
    name: string;
    code?: string;
    requirements: string;
    description: string;
    seaTime?: string;
    examTopics?: string;
    costEstimate?: string;
    qualifiesFor?: string;
    issuingAuthority?: string;
  }

  interface CertSystemData {
    title: string;
    fullName: string;
    country: string;
    levels: CertLevel[];
  }

  const SYSTEMS: Record<CertSystem, CertSystemData> = {
    rya: {
      title: 'RYA',
      fullName: 'Royal Yachting Association',
      country: 'United Kingdom',
      levels: [
        {
          name: 'Competent Crew',
          requirements: '5 days practical, no prerequisites',
          description: 'Introduction to sailing. Learn basic seamanship, helming, sail handling, ropework, and safety.',
          seaTime: 'None required (5 days during course)',
          examTopics: 'Practical assessment: helming, sail handling, ropework, man overboard drill',
          costEstimate: '\u00A3500-\u00A3900',
          qualifiesFor: 'Crew member on any yacht. Foundation for Day Skipper.',
          issuingAuthority: 'RYA (Royal Yachting Association)',
        },
        {
          name: 'Day Skipper Theory',
          requirements: '40 hours shore-based study or online',
          description: 'Navigation, meteorology, chartwork, pilotage, collision regulations, and passage planning fundamentals.',
          examTopics: 'Chartwork, tides, weather, buoyage, COLREGS, safety, passage planning',
          costEstimate: '\u00A3300-\u00A3500',
          qualifiesFor: 'Theory prerequisite for Day Skipper Practical',
          issuingAuthority: 'RYA',
        },
        {
          name: 'Day Skipper Practical',
          requirements: '5 days practical, Day Skipper Theory + 5 days/100nm experience',
          description: 'Skipper a yacht safely in familiar waters by day. Boat handling, navigation, pilotage, and crew management.',
          seaTime: '5 days / 100nm prior experience',
          examTopics: 'Boat handling under power/sail, pilotage, navigation, anchoring, MOB, weather',
          costEstimate: '\u00A3700-\u00A31,200',
          qualifiesFor: 'Skipper a yacht in familiar waters by day. Charter qualification for many companies.',
          issuingAuthority: 'RYA',
        },
        {
          name: 'Coastal Skipper',
          requirements: '5 days practical, 15 days/300nm/2 night passages experience',
          description: 'Skipper a yacht on coastal passages by day and night. Advanced passage planning, pilotage, and weather interpretation.',
          seaTime: '15 days / 300nm / 2 night passages',
          examTopics: 'Night pilotage, heavy weather handling, crew management, advanced passage planning',
          costEstimate: '\u00A3800-\u00A31,400',
          qualifiesFor: 'Skipper coastal passages by day and night. Stepping stone to Yachtmaster.',
          issuingAuthority: 'RYA',
        },
        {
          name: 'Yachtmaster Offshore',
          requirements: 'Oral exam, 50 days/2500nm/5 passages 60nm+/2 as skipper',
          description: 'The gold standard. Skipper a yacht on extended offshore passages. Examined by oral assessment covering all aspects of seamanship.',
          seaTime: '50 days / 2,500nm / 5 passages over 60nm',
          examTopics: '8-10 hour oral exam: navigation, seamanship, weather, COLREGS, safety, boat handling',
          costEstimate: '\u00A3200-\u00A3300 (exam only, plus prep/sea time costs)',
          qualifiesFor: 'Skipper offshore. Required for many professional roles. Can be commercially endorsed.',
          issuingAuthority: 'RYA',
        },
        {
          name: 'Yachtmaster Ocean',
          requirements: 'Ocean Theory + 600nm non-stop ocean passage as skipper',
          description: 'Celestial navigation, ocean passage planning, and the capability to skipper a yacht across any ocean. The pinnacle of RYA qualifications.',
          seaTime: '600nm non-stop ocean passage as skipper',
          examTopics: 'Celestial navigation, ocean meteorology, ocean passage planning, survival',
          costEstimate: '\u00A3400-\u00A3600 (theory + exam)',
          qualifiesFor: 'Skipper any yacht anywhere in the world. The highest RYA practical certificate.',
          issuingAuthority: 'RYA',
        },
      ],
    },
    asa: {
      title: 'ASA',
      fullName: 'American Sailing Association',
      country: 'United States',
      levels: [
        {
          name: 'Basic Keelboat Sailing',
          code: 'ASA 101',
          requirements: '2 days, no prerequisites',
          description: 'Sail a keelboat in light to moderate conditions. Points of sail, tacking, jibing, docking, and basic safety.',
          costEstimate: '$400-$800', qualifiesFor: 'Sail a keelboat up to 26 ft in light conditions', issuingAuthority: 'ASA',
        },
        {
          name: 'Basic Coastal Cruising',
          code: 'ASA 103',
          requirements: '3 days, ASA 101 required',
          description: 'Cruise a sloop-rigged keelboat in moderate conditions. Anchoring, reefing, navigation, and overnight considerations.',
          costEstimate: '$600-$1,200', qualifiesFor: 'Sail a 25-35 ft keelboat in moderate coastal conditions', issuingAuthority: 'ASA',
        },
        {
          name: 'Bareboat Cruising',
          code: 'ASA 104',
          requirements: '5 days, ASA 101 + 103 required',
          description: 'Charter-ready certification. Skipper a 30-45ft sailboat day and night. Required by most charter companies worldwide.',
          costEstimate: '$1,500-$3,000', qualifiesFor: 'Charter a 30-45 ft sailboat anywhere in the world. The key charter cert.', issuingAuthority: 'ASA',
        },
        {
          name: 'Coastal Navigation',
          code: 'ASA 105',
          requirements: 'Shore-based study, ASA 101 required',
          description: 'Piloting and dead reckoning, chart reading, tides and currents, GPS, and electronic navigation.',
          costEstimate: '$300-$600', qualifiesFor: 'Navigate using charts, GPS, and electronic aids', issuingAuthority: 'ASA',
        },
        {
          name: 'Advanced Coastal Cruising',
          code: 'ASA 106',
          requirements: '5 days, ASA 104 + 105 required',
          description: 'Skipper a 30-50ft vessel in any weather. Heavy weather tactics, crew management, advanced navigation, and overnight passages.',
          costEstimate: '$2,000-$4,000', qualifiesFor: 'Skipper a 30-50 ft vessel in any conditions, day and night', issuingAuthority: 'ASA',
        },
        {
          name: 'Offshore Passagemaking',
          code: 'ASA 108',
          requirements: '5+ days offshore passage, ASA 106 required',
          description: 'Extended offshore passage-making including watchkeeping, weather routing, heavy weather tactics, crew management, and emergency procedures on passages of 48+ hours.',
          costEstimate: '$3,000-$6,000', qualifiesFor: 'Plan and execute extended offshore passages. The offshore bluewater certification.', issuingAuthority: 'ASA',
        },
        {
          name: 'Cruising Catamaran',
          code: 'ASA 114',
          requirements: '3 days, ASA 104 required',
          description: 'Multihull-specific handling, docking, anchoring, and sailing characteristics. Essential for catamaran charters.',
          costEstimate: '$800-$1,500', qualifiesFor: 'Charter catamarans. Required by most cat charter companies.', issuingAuthority: 'ASA',
        },
        {
          name: 'Celestial Navigation',
          code: 'ASA 118',
          requirements: 'Shore-based study, ASA 105 recommended',
          description: 'Traditional celestial navigation using sextant, nautical almanac, and sight reduction tables. Sun, moon, star, and planet fixes. The ultimate backup when electronics fail.',
          costEstimate: '$400-$800', qualifiesFor: 'Navigate using celestial observations. Essential skill for ocean passagemaking.', issuingAuthority: 'ASA',
        },
      ],
    },
    uscg: {
      title: 'USCG',
      fullName: 'U.S. Coast Guard Licensing',
      country: 'United States',
      levels: [
        {
          name: 'OUPV / Six-Pack',
          code: 'OUPV',
          requirements: '360 days sea service, 90 on near coastal waters, drug test, physical',
          description: 'Operator of Uninspected Passenger Vessels. Carry up to 6 passengers for hire on uninspected vessels. The entry-level commercial license.',
          seaTime: '360 days total, 90 on near coastal waters',
          costEstimate: '$800-$2,000 (course + USCG fees)',
          qualifiesFor: 'Carry up to 6 passengers for hire. Day charters, fishing guides, water taxis.',
          issuingAuthority: 'U.S. Coast Guard (USCG)',
        },
        {
          name: '25-Ton Master',
          code: 'Master 25',
          requirements: '360 days sea service on vessels, exam, drug test, TWIC card',
          description: 'Master of vessels up to 25 gross register tons. Popular for small charter operations and water taxis.',
          seaTime: '360 days sea service',
          costEstimate: '$1,000-$2,500',
          qualifiesFor: 'Master vessels up to 25 GRT with passengers for hire.',
          issuingAuthority: 'U.S. Coast Guard (USCG)',
        },
        {
          name: '50-Ton Master',
          code: 'Master 50',
          requirements: '360 days sea service, additional time on 50+ ton vessels',
          description: 'Master of vessels up to 50 GRT. Common for larger charter yachts and small commercial vessels in near-coastal waters.',
          seaTime: '360 days, additional time on 50+ ton vessels',
          costEstimate: '$1,500-$3,000',
          qualifiesFor: 'Master vessels up to 50 GRT. Most charter yachts.',
          issuingAuthority: 'U.S. Coast Guard (USCG)',
        },
        {
          name: '100-Ton Master',
          code: 'Master 100',
          requirements: '720 days sea service, 360 on vessels of appropriate tonnage',
          description: 'Master of vessels up to 100 GRT. Covers most charter yachts. Can be endorsed for near coastal or ocean routes.',
          seaTime: '720 days, 360 on vessels of appropriate tonnage',
          costEstimate: '$2,000-$4,000',
          qualifiesFor: 'Master vessels up to 100 GRT. Near coastal or ocean endorsement available.',
          issuingAuthority: 'U.S. Coast Guard (USCG)',
        },
        {
          name: 'Unlimited Master',
          code: 'Unlimited',
          requirements: '1080 days sea service, specific tonnage/route requirements, multiple exams',
          description: 'No restrictions on vessel tonnage. The highest USCG deck license. Required for large commercial vessels and cruise ships.',
          seaTime: '1,080 days, specific tonnage/route requirements',
          costEstimate: '$5,000-$10,000+ (multiple exam modules)',
          qualifiesFor: 'Master any vessel of any tonnage on any route worldwide.',
          issuingAuthority: 'U.S. Coast Guard (USCG)',
        },
      ],
    },
  };

  const active = $derived(SYSTEMS[activeSystem]);

  // Color gradient from light to dark as levels increase
  function levelColor(idx: number, total: number): { bg: string; border: string; text: string; badge: string } {
    const ratio = idx / (total - 1);
    if (ratio <= 0.2) return { bg: 'rgba(134, 239, 172, 0.15)', border: '#86efac', text: '#86efac', badge: '#22c55e' };
    if (ratio <= 0.4) return { bg: 'rgba(125, 211, 252, 0.15)', border: '#7dd3fc', text: '#7dd3fc', badge: '#0ea5e9' };
    if (ratio <= 0.6) return { bg: 'rgba(196, 181, 253, 0.15)', border: '#c4b5fd', text: '#c4b5fd', badge: '#8b5cf6' };
    if (ratio <= 0.8) return { bg: 'rgba(253, 186, 116, 0.15)', border: '#fdba74', text: '#fdba74', badge: '#f97316' };
    return { bg: 'rgba(252, 165, 165, 0.15)', border: '#fca5a5', text: '#fca5a5', badge: '#ef4444' };
  }

  const systemPills: { key: CertSystem; label: string }[] = [
    { key: 'rya', label: 'RYA (UK)' },
    { key: 'asa', label: 'ASA (US)' },
    { key: 'uscg', label: 'USCG License' },
  ];

  let expandedLevel = $state<number | null>(null);
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <!-- System selector -->
  <div class="flex flex-wrap gap-2 justify-center">
    {#each systemPills as pill}
      <button
        type="button"
        onclick={() => { activeSystem = pill.key; expandedLevel = null; }}
        class="px-3 py-1.5 rounded-full text-xs font-medium transition-all duration-200
          {activeSystem === pill.key
            ? 'bg-ocean-600 text-white shadow-md'
            : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
      >
        {pill.label}
      </button>
    {/each}
  </div>

  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — click any level to see requirements and description
  </div>

  <!-- Header -->
  <div class="text-center">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">{active.fullName}</h3>
    <p class="text-xs text-neutral-500 dark:text-neutral-400">{active.country}</p>
  </div>

  <!-- SVG Ladder -->
  <svg
    viewBox="0 0 500 {60 + active.levels.length * 62}"
    class="w-full max-w-[560px] mx-auto"
    role="img"
    aria-label="Certification progression: {active.title}"
  >
    <defs>
      <filter id="cl-glow">
        <feGaussianBlur stdDeviation="2" result="blur" />
        <feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge>
      </filter>
    </defs>

    <!-- Background -->
    <rect width="500" height={60 + active.levels.length * 62} rx="12" fill="#0f172a" />

    <!-- Vertical progression line (left side) -->
    <line
      x1="55"
      y1="30"
      x2="55"
      y2={30 + (active.levels.length - 1) * 62}
      stroke="#334155"
      stroke-width="3"
      stroke-linecap="round"
    />

    <!-- Level nodes -->
    {#each active.levels as level, i}
      {@const colors = levelColor(i, active.levels.length)}
      {@const y = 30 + i * 62}
      {@const isExpanded = expandedLevel === i}

      <!-- Progress dot on the line -->
      <circle
        cx="55"
        cy={y}
        r={isExpanded ? 10 : 8}
        fill={isExpanded ? colors.badge : '#1e293b'}
        stroke={colors.border}
        stroke-width="2.5"
        filter={isExpanded ? 'url(#cl-glow)' : ''}
      />
      <!-- Level number inside dot -->
      <text
        x="55"
        y={y + 4}
        text-anchor="middle"
        fill={isExpanded ? '#fff' : colors.text}
        font-size="9"
        font-weight="700"
      >{i + 1}</text>

      <!-- Level card -->
      <g
        role="button"
        tabindex="0"
        onclick={() => (expandedLevel = expandedLevel === i ? null : i)}
        onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); expandedLevel = expandedLevel === i ? null : i; } }}
        style="cursor: pointer;"
      >
        <rect
          x="80"
          y={y - 20}
          width="400"
          height="42"
          rx="8"
          fill={isExpanded ? colors.bg : '#1e293b'}
          stroke={isExpanded ? colors.border : '#334155'}
          stroke-width={isExpanded ? 2 : 1}
        />

        <!-- Code badge -->
        {#if level.code}
          <rect
            x="90"
            y={y - 12}
            width="50"
            height="18"
            rx="4"
            fill={colors.badge}
            fill-opacity="0.2"
          />
          <text
            x="115"
            y={y + 2}
            text-anchor="middle"
            fill={colors.text}
            font-size="8"
            font-weight="700"
          >{level.code}</text>
        {/if}

        <!-- Level name -->
        <text
          x={level.code ? 150 : 95}
          y={y - 2}
          fill="#e2e8f0"
          font-size="11"
          font-weight="700"
        >{level.name}</text>

        <!-- Brief requirements -->
        <text
          x={level.code ? 150 : 95}
          y={y + 13}
          fill="#64748b"
          font-size="8"
        >{level.requirements.length > 60 ? level.requirements.substring(0, 57) + '...' : level.requirements}</text>

        <!-- Expand arrow -->
        <text
          x="465"
          y={y + 5}
          text-anchor="end"
          fill="#475569"
          font-size="10"
        >{isExpanded ? '\u25B2' : '\u25BC'}</text>
      </g>

      <!-- Connector arrow to next level -->
      {#if i < active.levels.length - 1}
        <line
          x1="55"
          y1={y + 10}
          x2="55"
          y2={y + 52}
          stroke={colors.border}
          stroke-width="2"
          opacity="0.4"
        />
      {/if}
    {/each}

    <!-- Beginner/Advanced labels -->
    <text x="25" y="30" text-anchor="middle" fill="#86efac" font-size="7" font-weight="700" transform="rotate(-90, 25, 30)">BEGINNER</text>
    <text x="25" y={30 + (active.levels.length - 1) * 62} text-anchor="middle" fill="#fca5a5" font-size="7" font-weight="700" transform="rotate(-90, 25, {30 + (active.levels.length - 1) * 62})">ADVANCED</text>
  </svg>

  <!-- Expanded detail panel -->
  {#if expandedLevel !== null}
    {@const level = active.levels[expandedLevel]}
    {@const colors = levelColor(expandedLevel, active.levels.length)}
    <div class="max-w-[560px] mx-auto rounded-lg border border-neutral-200 dark:border-neutral-800 bg-neutral-50 dark:bg-neutral-900 p-4 space-y-3">
      <div class="flex items-center gap-2">
        <span class="w-3 h-3 rounded-full flex-shrink-0" style="background-color: {colors.badge}"></span>
        <h4 class="text-sm font-bold text-neutral-900 dark:text-white">
          {#if level.code}{level.code} — {/if}{level.name}
        </h4>
      </div>
      <p class="text-sm text-neutral-700 dark:text-neutral-300">{level.description}</p>

      <div class="grid grid-cols-1 sm:grid-cols-2 gap-2">
        <div class="flex items-start gap-2 p-2 rounded bg-neutral-100 dark:bg-neutral-800">
          <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 flex-shrink-0">Prerequisites:</span>
          <span class="text-xs text-neutral-600 dark:text-neutral-300">{level.requirements}</span>
        </div>
        {#if level.seaTime}
          <div class="flex items-start gap-2 p-2 rounded bg-neutral-100 dark:bg-neutral-800">
            <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 flex-shrink-0">Sea Time:</span>
            <span class="text-xs text-neutral-600 dark:text-neutral-300">{level.seaTime}</span>
          </div>
        {/if}
        {#if level.examTopics}
          <div class="flex items-start gap-2 p-2 rounded bg-neutral-100 dark:bg-neutral-800">
            <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 flex-shrink-0">Exam Topics:</span>
            <span class="text-xs text-neutral-600 dark:text-neutral-300">{level.examTopics}</span>
          </div>
        {/if}
        {#if level.costEstimate}
          <div class="flex items-start gap-2 p-2 rounded bg-neutral-100 dark:bg-neutral-800">
            <span class="text-xs font-semibold text-neutral-500 dark:text-neutral-400 flex-shrink-0">Cost (approx):</span>
            <span class="text-xs text-neutral-600 dark:text-neutral-300">{level.costEstimate}</span>
          </div>
        {/if}
      </div>

      {#if level.qualifiesFor}
        <div class="flex items-start gap-2 p-2 rounded bg-emerald-50 dark:bg-emerald-950/20 border border-emerald-200 dark:border-emerald-800">
          <span class="text-xs font-semibold text-emerald-600 dark:text-emerald-400 flex-shrink-0">Qualifies you for:</span>
          <span class="text-xs text-emerald-800 dark:text-emerald-300">{level.qualifiesFor}</span>
        </div>
      {/if}

      {#if level.issuingAuthority}
        <div class="text-[10px] text-neutral-500 dark:text-neutral-400">
          Issued by: <span class="font-medium text-neutral-700 dark:text-neutral-300">{level.issuingAuthority}</span>
        </div>
      {/if}
    </div>
  {/if}

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    {active.title} certification progression — requirements may vary, always check with the certifying authority
  </figcaption>
</figure>
