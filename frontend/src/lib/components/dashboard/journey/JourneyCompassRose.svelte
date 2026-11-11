<script lang="ts">
  /**
   * Decorative compass rose pinned to the top-right of the hero globe. The
   * needle rotates to match the sailboat's current bearing so it feels like
   * a real nautical instrument reading the voyage.
   */
  let { bearing = 0 }: { bearing?: number } = $props();
</script>

<div
  class="absolute top-4 right-4 z-[450] pointer-events-none select-none"
  aria-hidden="true"
>
  <div class="relative w-20 h-20">
    <!-- Outer glowing disc -->
    <div class="absolute inset-0 rounded-full bg-ocean-500/20 blur-xl"></div>

    <!-- Compass face -->
    <svg viewBox="0 0 100 100" class="relative w-full h-full">
      <defs>
        <radialGradient id="rose-face" cx="50%" cy="50%" r="50%">
          <stop offset="0%" stop-color="rgba(15, 23, 42, 0.85)" />
          <stop offset="100%" stop-color="rgba(2, 6, 23, 0.95)" />
        </radialGradient>
        <linearGradient id="rose-needle" x1="0%" y1="0%" x2="0%" y2="100%">
          <stop offset="0%" stop-color="#fb923c" />
          <stop offset="50%" stop-color="#f97316" />
          <stop offset="50%" stop-color="#e2e8f0" />
          <stop offset="100%" stop-color="#94a3b8" />
        </linearGradient>
      </defs>

      <circle cx="50" cy="50" r="46" fill="url(#rose-face)" stroke="#38bdf8" stroke-width="1" opacity="0.9" />
      <circle cx="50" cy="50" r="38" fill="none" stroke="rgba(148, 163, 184, 0.2)" stroke-width="0.5" />

      <!-- Cardinal & intercardinal ticks -->
      {#each [0, 45, 90, 135, 180, 225, 270, 315] as angle}
        <g transform="rotate({angle} 50 50)">
          <line
            x1="50"
            y1="6"
            x2="50"
            y2="12"
            stroke={angle % 90 === 0 ? '#e2e8f0' : 'rgba(148,163,184,0.4)'}
            stroke-width={angle % 90 === 0 ? '1.5' : '0.8'}
          />
        </g>
      {/each}

      <!-- Cardinal labels -->
      <text x="50" y="18" text-anchor="middle" fill="#e2f3ff" font-size="8" font-family="JetBrains Mono, monospace" font-weight="600">N</text>
      <text x="84" y="53" text-anchor="middle" fill="rgba(226,243,255,0.6)" font-size="7" font-family="JetBrains Mono, monospace">E</text>
      <text x="50" y="88" text-anchor="middle" fill="rgba(226,243,255,0.6)" font-size="7" font-family="JetBrains Mono, monospace">S</text>
      <text x="16" y="53" text-anchor="middle" fill="rgba(226,243,255,0.6)" font-size="7" font-family="JetBrains Mono, monospace">W</text>

      <!-- Rotating needle -->
      <g transform="rotate({bearing} 50 50)" style="transition: transform 400ms cubic-bezier(0.4, 0, 0.2, 1);">
        <polygon points="50,15 46,50 54,50" fill="url(#rose-needle)" stroke="#fb923c" stroke-width="0.6" />
        <polygon points="50,85 46,50 54,50" fill="rgba(148, 163, 184, 0.6)" stroke="rgba(100, 116, 139, 0.8)" stroke-width="0.5" />
        <circle cx="50" cy="50" r="3" fill="#fb923c" stroke="#0f172a" stroke-width="0.6" />
      </g>
    </svg>

    <!-- Bearing readout -->
    <div
      class="absolute -bottom-2 left-1/2 -translate-x-1/2 px-2 py-0.5 rounded
        bg-slate-900/80 border border-ocean-500/30 text-[10px] font-mono text-ocean-200 tabular-nums"
    >
      {Math.round(bearing).toString().padStart(3, '0')}°
    </div>
  </div>
</div>
