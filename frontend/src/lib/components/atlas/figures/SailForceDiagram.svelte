<script lang="ts">
  /**
   * Sail Force Diagram
   *
   * Cross-section of a sail (airfoil shape) showing low-pressure
   * leeward side, high-pressure windward side, resulting lift vector,
   * and the decomposition into drive (forward) and heel (sideways)
   * component forces. Dark-mode-aware SVG.
   */

  // Airfoil shape control points (viewed from above, wind from the left).
  // The "sail" is a curved airfoil cross-section.
  const AIRFOIL = 'M 100,160 C 130,100 220,80 300,140';
  const AIRFOIL_BACK = 'M 300,140 C 220,120 130,130 100,160';

  // Pressure arrows: leeward (top, spaced = low pressure) and windward (bottom, dense = high pressure)
  const LEEWARD_ARROWS = [
    { x: 140, y: 95, angle: -70 },
    { x: 180, y: 80, angle: -80 },
    { x: 220, y: 78, angle: -85 },
    { x: 260, y: 88, angle: -75 },
  ];

  const WINDWARD_ARROWS = [
    { x: 120, y: 165, angle: 90 },
    { x: 145, y: 155, angle: 85 },
    { x: 170, y: 148, angle: 80 },
    { x: 195, y: 145, angle: 78 },
    { x: 220, y: 143, angle: 75 },
    { x: 245, y: 144, angle: 78 },
    { x: 270, y: 148, angle: 80 },
    { x: 290, y: 152, angle: 85 },
  ];

  // Force vectors originate from the center of pressure.
  const CP_X = 200;
  const CP_Y = 120;

  // Drive (forward component, along boat heading = roughly right and slightly up).
  const DRIVE_DX = 35;
  const DRIVE_DY = -20;

  // Heel (sideways component, perpendicular to heading = upper-left).
  // Heel is typically larger than drive — most of the lift goes sideways.
  const HEEL_DX = -70;
  const HEEL_DY = -45;

  // Lift: the resultant = Drive + Heel (must satisfy parallelogram rule).
  const LIFT_DX = DRIVE_DX + HEEL_DX;
  const LIFT_DY = DRIVE_DY + HEEL_DY;

  function arrowEnd(x: number, y: number, angleDeg: number, len: number): { x2: number; y2: number } {
    const rad = (angleDeg * Math.PI) / 180;
    return { x2: x + Math.cos(rad) * len, y2: y + Math.sin(rad) * len };
  }
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <svg viewBox="0 0 420 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Sail force diagram showing lift, drive, and heel components">
    <defs>
      <marker id="sf-arrow-lift" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#0ea5e9" />
      </marker>
      <marker id="sf-arrow-drive" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#22c55e" />
      </marker>
      <marker id="sf-arrow-heel" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
      <marker id="sf-arrow-press" markerWidth="6" markerHeight="5" refX="5" refY="2.5" orient="auto">
        <polygon points="0 0, 6 2.5, 0 5" fill="#94a3b8" />
      </marker>
      <marker id="sf-arrow-wind" markerWidth="8" markerHeight="6" refX="7" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#fbbf24" />
      </marker>
    </defs>

    <!-- Background -->
    <rect x="0" y="0" width="420" height="320" rx="12" fill="#0f172a" />

    <!-- Airflow wind arrows (incoming from the left) -->
    {#each [60, 100, 140, 180, 220] as wy}
      <line x1="20" y1={wy} x2="65" y2={wy} stroke="#fbbf24" stroke-width="1.5" stroke-opacity="0.5" marker-end="url(#sf-arrow-wind)" />
    {/each}
    <text x="10" y="38" fill="#fbbf24" font-size="10" font-weight="700">AIRFLOW</text>

    <!-- Sail airfoil shape -->
    <!-- Leeward (low pressure) side — lighter fill -->
    <path d="{AIRFOIL}" fill="none" stroke="#38bdf8" stroke-width="3" stroke-linecap="round" />
    <!-- A subtle filled shape to indicate the airfoil -->
    <path d="{AIRFOIL} {AIRFOIL_BACK}" fill="#1e3a5f" fill-opacity="0.4" stroke="none" />

    <!-- Labels on the sail sides -->
    <text x="190" y="65" text-anchor="middle" fill="#22d3ee" font-size="9" font-weight="600">LEEWARD (low pressure)</text>
    <text x="210" y="185" text-anchor="middle" fill="#94a3b8" font-size="9" font-weight="600">WINDWARD (high pressure)</text>

    <!-- Leeward pressure arrows (spaced = low pressure) -->
    {#each LEEWARD_ARROWS as arr}
      {@const end = arrowEnd(arr.x, arr.y, arr.angle, 22)}
      <line x1={arr.x} y1={arr.y} x2={end.x2} y2={end.y2} stroke="#22d3ee" stroke-width="1.2" stroke-opacity="0.6" marker-end="url(#sf-arrow-press)" />
    {/each}

    <!-- Windward pressure arrows (dense = high pressure) -->
    {#each WINDWARD_ARROWS as arr}
      {@const end = arrowEnd(arr.x, arr.y, arr.angle, 18)}
      <line x1={arr.x} y1={arr.y} x2={end.x2} y2={end.y2} stroke="#94a3b8" stroke-width="1.2" stroke-opacity="0.5" marker-end="url(#sf-arrow-press)" />
    {/each}

    <!-- Lift vector (resultant) -->
    <line
      x1={CP_X} y1={CP_Y}
      x2={CP_X + LIFT_DX} y2={CP_Y + LIFT_DY}
      stroke="#0ea5e9" stroke-width="3.5" marker-end="url(#sf-arrow-lift)"
    />
    <text x={CP_X + LIFT_DX - 8} y={CP_Y + LIFT_DY - 8} fill="#0ea5e9" font-size="11" font-weight="700">LIFT</text>

    <!-- Drive component (forward) -->
    <line
      x1={CP_X} y1={CP_Y}
      x2={CP_X + DRIVE_DX} y2={CP_Y + DRIVE_DY}
      stroke="#22c55e" stroke-width="2.5" stroke-dasharray="5 3" marker-end="url(#sf-arrow-drive)"
    />
    <text x={CP_X + DRIVE_DX + 6} y={CP_Y + DRIVE_DY} fill="#22c55e" font-size="10" font-weight="700">DRIVE</text>
    <text x={CP_X + DRIVE_DX + 6} y={CP_Y + DRIVE_DY + 12} fill="#22c55e" font-size="8">(forward)</text>

    <!-- Heel component (sideways) -->
    <line
      x1={CP_X} y1={CP_Y}
      x2={CP_X + HEEL_DX} y2={CP_Y + HEEL_DY}
      stroke="#ef4444" stroke-width="2.5" stroke-dasharray="5 3" marker-end="url(#sf-arrow-heel)"
    />
    <text x={CP_X + HEEL_DX - 40} y={CP_Y + HEEL_DY + 4} fill="#ef4444" font-size="10" font-weight="700">HEEL</text>
    <text x={CP_X + HEEL_DX - 40} y={CP_Y + HEEL_DY + 16} fill="#ef4444" font-size="8">(sideways)</text>

    <!-- Decomposition dashed connectors -->
    <line x1={CP_X + LIFT_DX} y1={CP_Y + LIFT_DY} x2={CP_X + DRIVE_DX} y2={CP_Y + DRIVE_DY} stroke="#475569" stroke-width="0.8" stroke-dasharray="2 2" />
    <line x1={CP_X + LIFT_DX} y1={CP_Y + LIFT_DY} x2={CP_X + HEEL_DX} y2={CP_Y + HEEL_DY} stroke="#475569" stroke-width="0.8" stroke-dasharray="2 2" />

    <!-- Center of pressure dot -->
    <circle cx={CP_X} cy={CP_Y} r="3.5" fill="#f8fafc" stroke="#94a3b8" stroke-width="1" />

    <!-- Boat heading reference -->
    <text x="330" y="245" fill="#64748b" font-size="9" font-style="italic">Boat heading &rarr;</text>
    <line x1="310" y1="250" x2="400" y2="250" stroke="#475569" stroke-width="1" stroke-dasharray="4 3" />

    <!-- Caption inside SVG -->
    <text x="210" y="305" text-anchor="middle" fill="#64748b" font-size="9" font-style="italic">
      Cross-section viewed from above — airflow creates lift, decomposed into drive and heel
    </text>
  </svg>
</figure>
