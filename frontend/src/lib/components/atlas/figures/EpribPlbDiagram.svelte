<script lang="ts">
  /**
   * EPIRB & PLB Diagram
   *
   * Shows EPIRB in deck bracket and PLB in pocket/PFD, the COSPAS-SARSAT
   * satellite system signal path, activation sequence, 406 MHz signal info,
   * and battery life comparison. Interactive: toggle between EPIRB and PLB views.
   */

  let activeDevice = $state<'epirb' | 'plb' | 'dsc'>('epirb');
  let showSignalPath = $state(true);
  let showSatCoverage = $state(false);

  interface DeviceInfo {
    key: 'epirb' | 'plb' | 'dsc';
    name: string;
    fullName: string;
    battery: string;
    frequency: string;
    range: string;
    registration: string;
    activation: string;
    stowage: string;
    color: string;
    colorBg: string;
    notes: string[];
    responseTime: string;
    satSystem: string;
  }

  const DEVICES: Record<string, DeviceInfo> = {
    epirb: {
      key: 'epirb',
      name: 'EPIRB',
      fullName: 'Emergency Position-Indicating Radio Beacon',
      battery: '48 hours minimum',
      frequency: '406 MHz (satellite) + 121.5 MHz (homing)',
      range: 'Global via COSPAS-SARSAT satellites',
      registration: 'Registered to the vessel',
      activation: 'Automatic (hydrostatic release) or manual',
      stowage: 'Deck-mounted bracket with hydrostatic release',
      color: '#f97316',
      colorBg: 'rgba(249, 115, 22, 0.1)',
      notes: [
        'Required on commercial vessels and SOLAS-equipped yachts',
        'Hydrostatic release activates at ~4m depth if vessel sinks',
        'Must be registered with your national authority (NOAA in US)',
        'GPS-equipped models provide position within 100m in minutes',
      ],
      responseTime: 'MEOSAR: < 10 min with GPS; LEOSAR: 1-2 hours',
      satSystem: 'MEOSAR (medium Earth orbit) + LEOSAR (low Earth orbit)',
    },
    plb: {
      key: 'plb',
      name: 'PLB',
      fullName: 'Personal Locator Beacon',
      battery: '24 hours minimum',
      frequency: '406 MHz (satellite) + 121.5 MHz (homing)',
      range: 'Global via COSPAS-SARSAT satellites',
      registration: 'Registered to a person',
      activation: 'Manual only — user must activate',
      stowage: 'Pocket, PFD pouch, or clipped to harness',
      color: '#3b82f6',
      colorBg: 'rgba(59, 130, 246, 0.1)',
      notes: [
        'Carried by individuals — one per crew member recommended',
        'Smaller and lighter than EPIRB — fits in PFD pocket',
        'No hydrostatic release — must be manually activated',
        'Shorter battery life than EPIRB (24hr vs 48hr)',
      ],
      responseTime: 'MEOSAR: < 10 min with GPS; LEOSAR: 1-2 hours',
      satSystem: 'MEOSAR (medium Earth orbit) + LEOSAR (low Earth orbit)',
    },
    dsc: {
      key: 'dsc',
      name: 'DSC Radio',
      fullName: 'Digital Selective Calling VHF Controller',
      battery: 'Ship power (12V DC)',
      frequency: 'VHF Ch. 70 (156.525 MHz) digital + Ch. 16 voice',
      range: '~20-30 nautical miles (line of sight)',
      registration: 'Registered to vessel (MMSI number)',
      activation: 'Manual — press and hold distress button for 5 seconds',
      stowage: 'Fixed mount at helm station',
      color: '#22c55e',
      colorBg: 'rgba(34, 197, 94, 0.1)',
      notes: [
        'Sends automated digital distress call with vessel ID and GPS position',
        'All vessels with VHF within range receive the alert simultaneously',
        'Response is immediate from nearby vessels and coast guard',
        'Requires MMSI number — register with FCC (US) before first use',
        'Not satellite-based — limited to line-of-sight VHF range',
        'Best first response for coastal emergencies; complement with EPIRB/PLB for offshore',
      ],
      responseTime: 'Immediate (nearby vessels) to minutes (coast guard)',
      satSystem: 'None — VHF line-of-sight only',
    },
  };

  const device = $derived(DEVICES[activeDevice]);
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6 space-y-4">
  <div class="flex items-center gap-2 text-xs text-neutral-500 dark:text-neutral-400">
    <svg class="w-3.5 h-3.5" viewBox="0 0 16 16" fill="currentColor"><circle cx="8" cy="8" r="7" fill="none" stroke="currentColor" stroke-width="1.5"/><text x="8" y="11.5" text-anchor="middle" font-size="10" font-weight="bold">i</text></svg>
    Interactive figure — toggle between EPIRB and PLB, show/hide signal path
  </div>

  <svg viewBox="0 0 620 400" class="w-full max-w-[700px] mx-auto" role="img" aria-label="EPIRB and PLB emergency beacon diagram showing COSPAS-SARSAT satellite distress signal path">
    <defs>
      <linearGradient id="ep-sky" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#0c0a1a" />
        <stop offset="60%" stop-color="#0f172a" />
        <stop offset="100%" stop-color="#1e3a5f" stop-opacity="0.6" />
      </linearGradient>
      <linearGradient id="ep-water" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0%" stop-color="#1e3a5f" stop-opacity="0.5" />
        <stop offset="100%" stop-color="#0c1a2e" />
      </linearGradient>
      <!-- Signal wave pattern -->
      <radialGradient id="ep-signal" cx="50%" cy="50%" r="50%">
        <stop offset="0%" stop-color="#f97316" stop-opacity="0.6" />
        <stop offset="100%" stop-color="#f97316" stop-opacity="0" />
      </radialGradient>
    </defs>

    <!-- Background (space to ocean) -->
    <rect x="0" y="0" width="620" height="400" rx="8" fill="url(#ep-sky)" />
    <!-- Stars -->
    <circle cx="50" cy="20" r="1" fill="#e2e8f0" opacity="0.5" />
    <circle cx="180" cy="35" r="0.8" fill="#e2e8f0" opacity="0.4" />
    <circle cx="320" cy="15" r="1.2" fill="#e2e8f0" opacity="0.6" />
    <circle cx="500" cy="28" r="0.7" fill="#e2e8f0" opacity="0.3" />
    <circle cx="560" cy="12" r="1" fill="#e2e8f0" opacity="0.5" />
    <circle cx="420" cy="8" r="0.8" fill="#e2e8f0" opacity="0.4" />

    <!-- Title -->
    <text x="310" y="24" fill="#e2e8f0" font-size="12" font-weight="700" text-anchor="middle" letter-spacing="0.05em">
      COSPAS-SARSAT DISTRESS BEACON SYSTEM
    </text>

    <!-- Water surface -->
    <path d="M0,310 Q30,306 60,310 Q90,314 120,310 Q150,306 180,310 Q210,314 240,310 Q270,306 300,310 Q330,314 360,310 Q390,306 420,310 Q450,314 480,310 Q510,306 540,310 Q570,314 600,310 L620,310 L620,400 L0,400 Z" fill="url(#ep-water)" />
    <path d="M0,310 Q30,306 60,310 Q90,314 120,310 Q150,306 180,310 Q210,314 240,310 Q270,306 300,310 Q330,314 360,310 Q390,306 420,310 Q450,314 480,310 Q510,306 540,310 Q570,314 600,310 L620,310" fill="none" stroke="#2563eb" stroke-width="1" opacity="0.4" />

    <!-- SATELLITE -->
    <g transform="translate(310, 70)" opacity={showSignalPath ? 1 : 0.4}>
      <!-- Solar panels -->
      <rect x="-40" y="-6" width="30" height="12" rx="1" fill="#1e3a5f" stroke="#3b82f6" stroke-width="0.8" />
      <rect x="10" y="-6" width="30" height="12" rx="1" fill="#1e3a5f" stroke="#3b82f6" stroke-width="0.8" />
      <!-- Panel lines -->
      <line x1="-32" y1="-6" x2="-32" y2="6" stroke="#3b82f6" stroke-width="0.3" />
      <line x1="-24" y1="-6" x2="-24" y2="6" stroke="#3b82f6" stroke-width="0.3" />
      <line x1="-16" y1="-6" x2="-16" y2="6" stroke="#3b82f6" stroke-width="0.3" />
      <line x1="18" y1="-6" x2="18" y2="6" stroke="#3b82f6" stroke-width="0.3" />
      <line x1="26" y1="-6" x2="26" y2="6" stroke="#3b82f6" stroke-width="0.3" />
      <line x1="34" y1="-6" x2="34" y2="6" stroke="#3b82f6" stroke-width="0.3" />
      <!-- Body -->
      <rect x="-10" y="-10" width="20" height="20" rx="2" fill="#334155" stroke="#64748b" stroke-width="1" />
      <!-- Antenna -->
      <line x1="0" y1="-10" x2="0" y2="-18" stroke="#94a3b8" stroke-width="1" />
      <circle cx="0" cy="-20" r="3" fill="none" stroke="#94a3b8" stroke-width="0.8" />
      <!-- Label -->
      <text x="0" y="30" fill="#94a3b8" font-size="7" font-weight="600" text-anchor="middle">COSPAS-SARSAT</text>
      <text x="0" y="40" fill="#64748b" font-size="6" text-anchor="middle">Low Earth Orbit Satellite</text>
    </g>

    <!-- SIGNAL PATH (animated dashes) -->
    {#if showSignalPath}
      <!-- 1: Device to Satellite (406 MHz uplink) -->
      <path d="M130,280 Q200,180 300,80" fill="none" stroke="#f97316" stroke-width="1.5" stroke-dasharray="6 4" opacity="0.7">
        <animate attributeName="stroke-dashoffset" values="0;-20" dur="1.5s" repeatCount="indefinite" />
      </path>
      <text x="180" y="175" fill="#f97316" font-size="6.5" font-weight="600" transform="rotate(-50, 180, 175)">406 MHz signal</text>

      <!-- 2: Satellite to Ground Station (downlink) -->
      <path d="M330,85 Q400,160 470,200" fill="none" stroke="#3b82f6" stroke-width="1.5" stroke-dasharray="6 4" opacity="0.7">
        <animate attributeName="stroke-dashoffset" values="0;-20" dur="1.5s" repeatCount="indefinite" />
      </path>
      <text x="420" y="145" fill="#3b82f6" font-size="6.5" font-weight="600" transform="rotate(40, 420, 145)">Downlink</text>

      <!-- 3: Ground Station to RCC (landline) -->
      <path d="M490,230 L540,260" fill="none" stroke="#22c55e" stroke-width="1.5" stroke-dasharray="4 3" opacity="0.7">
        <animate attributeName="stroke-dashoffset" values="0;-14" dur="1s" repeatCount="indefinite" />
      </path>

      <!-- 4: RCC to Rescue Vessel -->
      <path d="M560,290 Q480,310 380,320" fill="none" stroke="#fbbf24" stroke-width="1.5" stroke-dasharray="4 3" opacity="0.7">
        <animate attributeName="stroke-dashoffset" values="0;-14" dur="1s" repeatCount="indefinite" />
      </path>
      <text x="470" y="310" fill="#fbbf24" font-size="6" font-weight="600">Rescue dispatched</text>

      <!-- Signal path numbers -->
      <g>
        <circle cx="180" y="195" r="8" fill="#f97316" fill-opacity="0.2" stroke="#f97316" stroke-width="0.8" cy="195" />
        <text x="180" y="198" fill="#f97316" font-size="7" font-weight="700" text-anchor="middle">1</text>
      </g>
      <g>
        <circle cx="410" cy="165" r="8" fill="#3b82f6" fill-opacity="0.2" stroke="#3b82f6" stroke-width="0.8" />
        <text x="410" y="168" fill="#3b82f6" font-size="7" font-weight="700" text-anchor="middle">2</text>
      </g>
      <g>
        <circle cx="520" cy="248" r="8" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="0.8" />
        <text x="520" y="251" fill="#22c55e" font-size="7" font-weight="700" text-anchor="middle">3</text>
      </g>
      <g>
        <circle cx="440" cy="320" r="8" fill="#fbbf24" fill-opacity="0.2" stroke="#fbbf24" stroke-width="0.8" />
        <text x="440" y="323" fill="#fbbf24" font-size="7" font-weight="700" text-anchor="middle">4</text>
      </g>
    {/if}

    <!-- GROUND STATION -->
    <g transform="translate(475, 210)" opacity={showSignalPath ? 1 : 0.4}>
      <!-- Building -->
      <rect x="-12" y="8" width="24" height="18" rx="2" fill="#334155" stroke="#64748b" stroke-width="0.8" />
      <!-- Dish antenna -->
      <path d="M-8,8 Q0,-6 8,8" fill="none" stroke="#94a3b8" stroke-width="1.5" />
      <line x1="0" y1="8" x2="0" y2="0" stroke="#94a3b8" stroke-width="1" />
      <text x="0" y="36" fill="#94a3b8" font-size="6" font-weight="600" text-anchor="middle">Ground</text>
      <text x="0" y="44" fill="#64748b" font-size="5.5" text-anchor="middle">Station (LUT)</text>
    </g>

    <!-- RCC (Rescue Coordination Center) -->
    <g transform="translate(555, 265)" opacity={showSignalPath ? 1 : 0.4}>
      <!-- Building -->
      <rect x="-14" y="4" width="28" height="16" rx="2" fill="#1e3a5f" stroke="#3b82f6" stroke-width="0.8" />
      <text x="0" y="14" fill="#60a5fa" font-size="5" font-weight="700" text-anchor="middle">RCC</text>
      <text x="0" y="30" fill="#94a3b8" font-size="5.5" text-anchor="middle">Rescue</text>
      <text x="0" y="37" fill="#94a3b8" font-size="5.5" text-anchor="middle">Coordination</text>
    </g>

    <!-- RESCUE VESSEL -->
    <g transform="translate(370, 320)" opacity={showSignalPath ? 1 : 0.4}>
      <!-- Rescue boat -->
      <path d="M-20,8 L-25,16 L25,16 L20,8 Z" fill="#dc2626" stroke="#ef4444" stroke-width="1" />
      <rect x="-6" y="0" width="12" height="8" rx="1" fill="#991b1b" />
      <!-- Light bar -->
      <circle cx="0" cy="-2" r="2" fill="#3b82f6">
        <animate attributeName="fill" values="#3b82f6;#ef4444;#3b82f6" dur="1s" repeatCount="indefinite" />
      </circle>
      <text x="0" y="28" fill="#f87171" font-size="6" font-weight="600" text-anchor="middle">SAR Vessel</text>
    </g>

    <!-- DEVICE: EPIRB, PLB, or DSC -->
    {#if activeDevice === 'dsc'}
      <!-- DSC VHF Radio at helm -->
      <g transform="translate(110, 240)">
        <!-- Console/helm surface -->
        <rect x="-40" y="22" width="80" height="8" rx="2" fill="#3b3020" stroke="#5a4a32" stroke-width="0.5" />
        <!-- VHF Radio unit -->
        <rect x="-20" y="-10" width="40" height="32" rx="3" fill="#1e293b" stroke="#22c55e" stroke-width="1.5" />
        <!-- Screen -->
        <rect x="-14" y="-4" width="28" height="12" rx="1" fill="#0a1628" stroke="#22c55e" stroke-width="0.5" />
        <text x="0" y="4" fill="#22c55e" font-size="5" font-weight="600" text-anchor="middle">CH 70</text>
        <!-- Buttons -->
        <rect x="-14" y="12" width="8" height="5" rx="1" fill="#334155" stroke="#64748b" stroke-width="0.3" />
        <rect x="-3" y="12" width="8" height="5" rx="1" fill="#334155" stroke="#64748b" stroke-width="0.3" />
        <rect x="8" y="12" width="8" height="5" rx="1" fill="#ef4444" stroke="#ef4444" stroke-width="0.5" />
        <text x="12" y="16" fill="#fff" font-size="3" font-weight="700" text-anchor="middle">SOS</text>
        <!-- Antenna -->
        <line x1="15" y1="-10" x2="20" y2="-30" stroke="#94a3b8" stroke-width="1.5" />
        <!-- Microphone (coiled cord) -->
        <path d="M-20,10 Q-35,15 -35,25" fill="none" stroke="#64748b" stroke-width="1.5" />
        <rect x="-40" y="25" width="10" height="18" rx="2" fill="#334155" stroke="#64748b" stroke-width="0.8" />

        <!-- VHF signal waves (line of sight) -->
        <circle cx="20" cy="-30" r="8" fill="none" stroke="#22c55e" stroke-width="0.8" opacity="0.4">
          <animate attributeName="r" values="8;18;8" dur="2s" repeatCount="indefinite" />
          <animate attributeName="opacity" values="0.4;0;0.4" dur="2s" repeatCount="indefinite" />
        </circle>

        <text x="0" y="42" fill="#22c55e" font-size="9" font-weight="700" text-anchor="middle">DSC VHF</text>
        <text x="0" y="52" fill="#94a3b8" font-size="6" text-anchor="middle">Fixed mount at helm</text>
      </g>

      <!-- DSC range indicator (line of sight) -->
      <g transform="translate(30, 255)">
        <rect x="0" y="0" width="52" height="28" rx="3" fill="#1e293b" stroke="#334155" stroke-width="0.6" />
        <text x="26" y="12" fill="#22c55e" font-size="5.5" font-weight="600" text-anchor="middle">VHF Range</text>
        <text x="26" y="21" fill="#64748b" font-size="4.5" text-anchor="middle">~20-30 NM</text>
        <text x="26" y="28" fill="#64748b" font-size="4.5" text-anchor="middle">Line of sight</text>
      </g>
    {:else if activeDevice === 'epirb'}
      <!-- EPIRB on deck bracket -->
      <g transform="translate(110, 260)">
        <!-- Small boat deck section -->
        <rect x="-30" y="22" width="60" height="6" rx="1" fill="#3b3020" stroke="#5a4a32" stroke-width="0.5" />
        <!-- Bracket -->
        <rect x="-8" y="12" width="16" height="10" rx="1" fill="#475569" stroke="#64748b" stroke-width="0.8" />
        <!-- EPIRB unit -->
        <rect x="-6" y="-18" width="12" height="30" rx="3" fill="#f97316" stroke="#ea580c" stroke-width="1.2" />
        <!-- Antenna -->
        <line x1="0" y1="-18" x2="0" y2="-28" stroke="#94a3b8" stroke-width="1.5" />
        <circle cx="0" cy="-30" r="2" fill="#94a3b8" />
        <!-- Strobe light -->
        <circle cx="0" cy="-10" r="2.5" fill="#fbbf24" opacity="0.8">
          <animate attributeName="opacity" values="0.8;0.2;0.8" dur="1.5s" repeatCount="indefinite" />
        </circle>
        <!-- Label -->
        <text x="0" y="-4" fill="#0f172a" font-size="4" font-weight="700" text-anchor="middle">406</text>
        <text x="0" y="1" fill="#0f172a" font-size="3.5" text-anchor="middle">MHz</text>

        <!-- Signal waves emanating (when active) -->
        <circle cx="0" cy="-30" r="8" fill="none" stroke="#f97316" stroke-width="0.8" opacity="0.4">
          <animate attributeName="r" values="8;18;8" dur="2s" repeatCount="indefinite" />
          <animate attributeName="opacity" values="0.4;0;0.4" dur="2s" repeatCount="indefinite" />
        </circle>
        <circle cx="0" cy="-30" r="14" fill="none" stroke="#f97316" stroke-width="0.6" opacity="0.2">
          <animate attributeName="r" values="14;26;14" dur="2s" repeatCount="indefinite" />
          <animate attributeName="opacity" values="0.3;0;0.3" dur="2s" repeatCount="indefinite" />
        </circle>

        <text x="0" y="40" fill="#f97316" font-size="9" font-weight="700" text-anchor="middle">EPIRB</text>
        <text x="0" y="50" fill="#94a3b8" font-size="6" text-anchor="middle">Deck bracket mount</text>
      </g>

      <!-- HRU callout -->
      <g transform="translate(30, 255)">
        <rect x="0" y="0" width="52" height="28" rx="3" fill="#1e293b" stroke="#334155" stroke-width="0.6" />
        <text x="26" y="12" fill="#94a3b8" font-size="5.5" font-weight="600" text-anchor="middle">HRU</text>
        <text x="26" y="21" fill="#64748b" font-size="4.5" text-anchor="middle">Auto-release</text>
        <text x="26" y="28" fill="#64748b" font-size="4.5" text-anchor="middle">at 4m depth</text>
      </g>
    {:else}
      <!-- PLB in PFD pocket -->
      <g transform="translate(110, 260)">
        <!-- Person torso (simplified) -->
        <circle cx="0" cy="-40" r="10" fill="#1e293b" stroke="#64748b" stroke-width="1" />
        <line x1="0" y1="-30" x2="0" y2="5" stroke="#64748b" stroke-width="2.5" />
        <!-- PFD vest -->
        <rect x="-12" y="-26" width="24" height="30" rx="4" fill="#3b82f6" fill-opacity="0.3" stroke="#3b82f6" stroke-width="1" />
        <!-- PLB in pocket -->
        <rect x="4" y="-14" width="8" height="14" rx="2" fill="#3b82f6" stroke="#2563eb" stroke-width="1" />
        <!-- Antenna nub -->
        <line x1="8" y1="-14" x2="8" y2="-20" stroke="#94a3b8" stroke-width="1" />
        <circle cx="8" cy="-21" r="1.5" fill="#94a3b8" />
        <!-- Strobe -->
        <circle cx="8" cy="-8" r="1.5" fill="#fbbf24" opacity="0.8">
          <animate attributeName="opacity" values="0.8;0.2;0.8" dur="1.5s" repeatCount="indefinite" />
        </circle>

        <!-- Signal waves -->
        <circle cx="8" cy="-21" r="8" fill="none" stroke="#3b82f6" stroke-width="0.8" opacity="0.4">
          <animate attributeName="r" values="8;18;8" dur="2s" repeatCount="indefinite" />
          <animate attributeName="opacity" values="0.4;0;0.4" dur="2s" repeatCount="indefinite" />
        </circle>

        <!-- PLB label / arrow -->
        <line x1="16" y1="-8" x2="30" y2="-8" stroke="#94a3b8" stroke-width="0.6" stroke-dasharray="2 1" />
        <text x="32" y="-10" fill="#3b82f6" font-size="6" font-weight="600">PLB in</text>
        <text x="32" y="-3" fill="#3b82f6" font-size="6" font-weight="600">PFD pocket</text>

        <text x="0" y="22" fill="#3b82f6" font-size="9" font-weight="700" text-anchor="middle">PLB</text>
        <text x="0" y="32" fill="#94a3b8" font-size="6" text-anchor="middle">Pocket / PFD pouch</text>
      </g>
    {/if}

    <!-- SIGNAL PATH LEGEND -->
    <g transform="translate(20, 360)">
      <text x="0" y="0" fill="#94a3b8" font-size="7" font-weight="600">SIGNAL PATH:</text>
      <!-- Step 1 -->
      <circle cx="90" cy="-3" r="5" fill="#f97316" fill-opacity="0.2" stroke="#f97316" stroke-width="0.6" />
      <text x="90" y="0" fill="#f97316" font-size="5" font-weight="700" text-anchor="middle">1</text>
      <text x="100" y="0" fill="#94a3b8" font-size="5.5">Beacon transmits 406 MHz</text>
      <!-- Step 2 -->
      <circle cx="230" cy="-3" r="5" fill="#3b82f6" fill-opacity="0.2" stroke="#3b82f6" stroke-width="0.6" />
      <text x="230" y="0" fill="#3b82f6" font-size="5" font-weight="700" text-anchor="middle">2</text>
      <text x="240" y="0" fill="#94a3b8" font-size="5.5">Satellite relays to ground</text>
      <!-- Step 3 -->
      <circle cx="370" cy="-3" r="5" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="0.6" />
      <text x="370" y="0" fill="#22c55e" font-size="5" font-weight="700" text-anchor="middle">3</text>
      <text x="380" y="0" fill="#94a3b8" font-size="5.5">RCC receives alert</text>
      <!-- Step 4 -->
      <circle cx="480" cy="-3" r="5" fill="#fbbf24" fill-opacity="0.2" stroke="#fbbf24" stroke-width="0.6" />
      <text x="480" y="0" fill="#fbbf24" font-size="5" font-weight="700" text-anchor="middle">4</text>
      <text x="490" y="0" fill="#94a3b8" font-size="5.5">SAR assets dispatched</text>
    </g>

    <!-- BATTERY COMPARISON BAR -->
    <g transform="translate(20, 380)">
      <text x="0" y="0" fill="#94a3b8" font-size="7" font-weight="600">BATTERY LIFE:</text>
      <!-- EPIRB bar -->
      <rect x="90" y="-6" width={200} height="6" rx="2" fill="#f97316" fill-opacity={activeDevice === 'epirb' ? 0.6 : 0.2} stroke="#f97316" stroke-width="0.5" />
      <text x="295" y="0" fill="#f97316" font-size="6" font-weight="600">EPIRB: 48 hr</text>
      <!-- PLB bar -->
      <rect x="90" y="4" width={100} height="6" rx="2" fill="#3b82f6" fill-opacity={activeDevice === 'plb' ? 0.6 : 0.2} stroke="#3b82f6" stroke-width="0.5" />
      <text x="195" y="10" fill="#3b82f6" font-size="6" font-weight="600">PLB: 24 hr</text>
    </g>
  </svg>

  <!-- Controls -->
  <div class="flex flex-col sm:flex-row items-center justify-center gap-3 max-w-[700px] mx-auto flex-wrap">
    <div class="flex rounded-lg overflow-hidden border border-neutral-200 dark:border-neutral-800">
      <button
        type="button"
        onclick={() => activeDevice = 'epirb'}
        class="px-4 py-2 text-sm font-medium transition-colors duration-150
          {activeDevice === 'epirb'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        EPIRB
      </button>
      <button
        type="button"
        onclick={() => activeDevice = 'plb'}
        class="px-4 py-2 text-sm font-medium transition-colors duration-150
          {activeDevice === 'plb'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        PLB
      </button>
      <button
        type="button"
        onclick={() => activeDevice = 'dsc'}
        class="px-4 py-2 text-sm font-medium transition-colors duration-150
          {activeDevice === 'dsc'
            ? 'bg-ocean-600 text-white'
            : 'text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
      >
        DSC Radio
      </button>
    </div>
    <button
      type="button"
      onclick={() => showSignalPath = !showSignalPath}
      class="px-4 py-2 text-sm font-medium rounded-lg border transition-colors duration-150
        {showSignalPath
          ? 'border-ocean-500 bg-ocean-600 text-white'
          : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
    >
      {showSignalPath ? 'Signal Path: ON' : 'Signal Path: OFF'}
    </button>
    <button
      type="button"
      onclick={() => showSatCoverage = !showSatCoverage}
      class="px-4 py-2 text-sm font-medium rounded-lg border transition-colors duration-150
        {showSatCoverage
          ? 'border-purple-500 bg-purple-500/10 text-purple-400'
          : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-50 dark:hover:bg-neutral-900'}"
    >
      {showSatCoverage ? 'Sat Coverage: ON' : 'Sat Coverage: OFF'}
    </button>
  </div>

  <!-- Satellite coverage info panel -->
  {#if showSatCoverage}
    <div class="max-w-[700px] mx-auto rounded-lg border border-purple-200 dark:border-purple-900 bg-purple-50 dark:bg-purple-950/10 p-4 space-y-2">
      <div class="text-xs font-medium uppercase tracking-wider text-purple-500 mb-1">Satellite Coverage Comparison</div>
      <div class="grid grid-cols-1 sm:grid-cols-2 gap-3">
        <div class="rounded-lg bg-white dark:bg-neutral-900 p-3 border border-neutral-200 dark:border-neutral-800">
          <div class="text-sm font-bold text-purple-600">LEOSAR (Legacy)</div>
          <div class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">Low Earth Orbit satellites</div>
          <ul class="text-xs text-neutral-700 dark:text-neutral-300 mt-2 space-y-1">
            <li>Detection time: 1-2 hours (may need satellite pass)</li>
            <li>Position accuracy: 5 km without GPS</li>
            <li>Coverage: Global but intermittent</li>
            <li>Being phased out in favor of MEOSAR</li>
          </ul>
        </div>
        <div class="rounded-lg bg-white dark:bg-neutral-900 p-3 border border-purple-300 dark:border-purple-800">
          <div class="text-sm font-bold text-purple-600">MEOSAR (Current)</div>
          <div class="text-xs text-neutral-600 dark:text-neutral-400 mt-1">Medium Earth Orbit (GPS/Galileo/GLONASS)</div>
          <ul class="text-xs text-neutral-700 dark:text-neutral-300 mt-2 space-y-1">
            <li>Detection time: &lt; 10 minutes with GPS</li>
            <li>Position accuracy: 100m with GPS beacon</li>
            <li>Coverage: Continuous global</li>
            <li>Full operational capability since 2020</li>
          </ul>
        </div>
      </div>
    </div>
  {/if}

  <!-- Detail panel -->
  <div class="max-w-[700px] mx-auto rounded-lg border border-neutral-200 dark:border-neutral-800 p-4"
       style="background-color: {device.colorBg}">
    <div class="flex items-start gap-3 mb-3">
      <div class="text-xl font-bold" style="color: {device.color}">{device.name}</div>
      <div>
        <div class="text-sm font-semibold text-neutral-900 dark:text-white">{device.fullName}</div>
        <div class="text-xs text-neutral-600 dark:text-neutral-400">Registered to: {device.registration}</div>
      </div>
    </div>

    <div class="grid grid-cols-2 sm:grid-cols-3 gap-3 mb-3">
      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-2">
        <div class="text-xs text-neutral-500 dark:text-neutral-400">Battery</div>
        <div class="text-sm font-semibold text-neutral-900 dark:text-white">{device.battery}</div>
      </div>
      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-2">
        <div class="text-xs text-neutral-500 dark:text-neutral-400">Frequency</div>
        <div class="text-sm font-semibold text-neutral-900 dark:text-white">{device.frequency}</div>
      </div>
      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-2">
        <div class="text-xs text-neutral-500 dark:text-neutral-400">Activation</div>
        <div class="text-sm font-semibold text-neutral-900 dark:text-white">{device.activation}</div>
      </div>
      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-2">
        <div class="text-xs text-neutral-500 dark:text-neutral-400">Stowage</div>
        <div class="text-sm font-semibold text-neutral-900 dark:text-white">{device.stowage}</div>
      </div>
      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-2 border border-green-500/20">
        <div class="text-xs text-neutral-500 dark:text-neutral-400">Response Time</div>
        <div class="text-sm font-semibold text-green-600 dark:text-green-400">{device.responseTime}</div>
      </div>
      <div class="rounded-lg bg-neutral-100 dark:bg-neutral-800 p-2">
        <div class="text-xs text-neutral-500 dark:text-neutral-400">Satellite System</div>
        <div class="text-sm font-semibold text-neutral-900 dark:text-white">{device.satSystem}</div>
      </div>
    </div>

    <!-- Registration info callout -->
    <div class="rounded-lg bg-amber-50 dark:bg-amber-950/20 border border-amber-200 dark:border-amber-800 p-2 mb-3">
      <div class="text-xs font-medium text-amber-600 uppercase tracking-wider mb-0.5">Registration Required</div>
      <div class="text-xs text-amber-800 dark:text-amber-300">
        {device.registration}. Registration is FREE and mandatory.
        {activeDevice === 'dsc' ? 'Apply for an MMSI number through the FCC (US) or your national authority.' : 'Register at beaconregistration.noaa.gov (US) or your national authority. Update registration when you sell the vessel/beacon.'}
      </div>
    </div>

    <ul class="space-y-1">
      {#each device.notes as note}
        <li class="flex items-start gap-2 text-sm text-neutral-700 dark:text-neutral-300">
          <span class="flex-shrink-0 w-1.5 h-1.5 rounded-full mt-1.5" style="background-color: {device.color}"></span>
          {note}
        </li>
      {/each}
    </ul>
  </div>

  <figcaption class="text-center text-xs text-neutral-500 dark:text-neutral-400 italic">
    COSPAS-SARSAT emergency beacon system. Both EPIRB and PLB transmit on 406 MHz to satellites and 121.5 MHz for local homing. GPS-equipped beacons provide position within minutes. Register your beacon and test monthly.
  </figcaption>
</figure>
