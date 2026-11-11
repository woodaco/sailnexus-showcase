<script lang="ts">
  /**
   * Rolling Hitch (ABoK #1735) — Step-by-Step Tying Diagram
   *
   * Two riding turns toward the load, then a half-hitch on the
   * opposite side. Grips a loaded line under tension. 4 steps.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'First Riding Turn',
      description: 'Lay the working line alongside the loaded line (or spar). Wrap the working end once around the loaded line toward the direction of pull, crossing over its own standing part.'
    },
    {
      title: 'Second Riding Turn (Same Direction)',
      description: 'Make a second riding turn in the same direction as the first, snugging it tightly beside the first on the load side. Both turns must spiral the same way — this is what creates the grip.'
    },
    {
      title: 'Half-Hitch Above',
      description: 'Bring the working end across the loaded line on the side away from the load, and make a half-hitch on the opposite side of the two riding turns.'
    },
    {
      title: 'Dress and Load',
      description: 'Tighten each turn in sequence, then pull on the standing part. The two riding turns grip the loaded line under tension. The hitch slides easily when unloaded for repositioning.'
    }
  ];

  let currentStep = $state(0);

  function prev() {
    if (currentStep > 0) currentStep--;
  }
  function next() {
    if (currentStep < STEPS.length - 1) currentStep++;
  }

  const BG = '#0c1425';
  const ROPE_STANDING = '#0ea5e9';
  const ROPE_WORKING = '#f97316';
  const TARGET_LINE = '#94a3b8';
  const HIGHLIGHT = '#38bdf8';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Rolling Hitch — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 400 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Rolling hitch step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="rh-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="rh-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
    </defs>

    <rect width="400" height="320" rx="12" fill={BG} />

    <!-- The loaded/target line (always visible, horizontal) -->
    <path d="M30,160 L370,160" stroke={TARGET_LINE} stroke-width="10" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
    <!-- Load direction arrow -->
    <line x1="350" y1="145" x2="370" y2="145" stroke="#ef4444" stroke-width="2" marker-end="url(#rh-load-arrow)" />
    <text x="355" y="138" fill="#ef4444" font-size="9" text-anchor="middle">Load</text>
    <text x="50" y="148" fill="#64748b" font-size="9">Loaded line</text>

    <!-- Step 1: First Wrap -->
    {#if currentStep === 0}
      <!-- Working line comes from below -->
      <path d="M200,290 L200,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- First wrap around loaded line -->
      <path d="M200,200 L200,170 C200,150 220,140 230,155 L230,170" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Behind the line (dashed) -->
      <path d="M230,155 C230,140 210,135 200,150" stroke={ROPE_WORKING} stroke-width="5" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Working end exits -->
      <path d="M200,150 L200,120 L180,100" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Arrow showing wrap direction -->
      <path d="M240,120 C260,110 260,190 240,180" stroke={HIGHLIGHT} stroke-width="1.5" fill="none" stroke-dasharray="4,3" />
      <polygon points="240,180 247,170 233,170" fill={HIGHLIGHT} />
      <text x="275" y="155" fill={HIGHLIGHT} font-size="11" font-weight="600">First riding turn</text>
      <!-- Standing part label -->
      <text x="210" y="280" fill="#94a3b8" font-size="10">Standing part</text>
    {/if}

    <!-- Step 2: Second Wrap (Same Direction) -->
    {#if currentStep === 1}
      <!-- Working line from below -->
      <path d="M190,290 L190,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" opacity="0.4" />
      <!-- First wrap (dim) -->
      <path d="M190,200 L190,170 C190,145 215,135 225,155 C225,140 205,130 190,148" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" opacity="0.4" />
      <!-- Second wrap (bright) — same direction as first -->
      <path d="M190,148 C190,130 230,120 240,145 L240,160" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Behind -->
      <path d="M240,145 C240,125 210,118 200,138" stroke={ROPE_WORKING} stroke-width="5" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Working end -->
      <path d="M200,138 L200,110 L175,85" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Bracket showing two wraps -->
      <path d="M250,130 L260,130 L260,185 L250,185" stroke={HIGHLIGHT} stroke-width="1.5" fill="none" />
      <text x="270" y="155" fill={HIGHLIGHT} font-size="11" font-weight="600">Two riding turns</text>
      <text x="270" y="170" fill={HIGHLIGHT} font-size="10">toward load</text>
    {/if}

    <!-- Step 3: Half-Hitch Above -->
    {#if currentStep === 2}
      <!-- All previous wraps (dim) -->
      <path d="M190,290 L190,200 L190,170 C190,145 215,135 225,155 C225,140 205,130 190,148 C190,130 230,120 240,145 C240,125 210,118 200,138" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" opacity="0.35" />
      <!-- Half-hitch above the wraps -->
      <path d="M200,138 L175,138 C160,138 155,155 170,162" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Cross over loaded line -->
      <path d="M170,162 L170,170 C170,185 155,188 150,175 L150,155" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Working end exits upward -->
      <path d="M150,155 L150,80" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Half-hitch label -->
      <text x="80" y="140" fill={HIGHLIGHT} font-size="11" font-weight="600">Half-hitch</text>
      <text x="80" y="155" fill={HIGHLIGHT} font-size="11" font-weight="600">above riding turns</text>
      <line x1="137" y1="148" x2="155" y2="152" stroke={HIGHLIGHT} stroke-width="1.5" />
      <!-- "Above" arrow pointing left (away from load) -->
      <text x="120" y="190" fill="#94a3b8" font-size="9">Away from load direction</text>
    {/if}

    <!-- Step 4: Dress and Load -->
    {#if currentStep === 3}
      <!-- Complete rolling hitch, dressed -->
      <!-- Standing part from below-right -->
      <path d="M220,290 L220,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Two riding turns (wraps) on the load side -->
      <path d="M220,200 C220,175 235,168 240,160 C245,152 235,143 225,150 C215,143 228,132 238,140 C248,148 238,125 220,135" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Half-hitch on the other side -->
      <path d="M220,135 L190,140 C178,142 175,158 185,162 L185,175 C178,182 172,175 172,162 L172,90" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rh-shadow)" />
      <!-- Grip zone highlight -->
      <rect x="210" y="128" width="40" height="50" rx="8" fill="none" stroke="#22c55e" stroke-width="1.5" stroke-dasharray="5,4" />
      <text x="265" y="148" fill="#22c55e" font-size="10" font-weight="700">Grip zone</text>
      <text x="265" y="163" fill="#22c55e" font-size="9">Holds under load</text>
      <!-- Tension arrows -->
      <polygon points="220,290 213,278 227,278" fill="#ef4444" />
      <text x="235" y="285" fill="#ef4444" font-size="9">Pull</text>
      <!-- Tail label -->
      <text x="155" y="85" fill="#94a3b8" font-size="10">Tail</text>
      <!-- Completion badge -->
      <circle cx="50" cy="50" r="18" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="2" />
      <text x="50" y="55" text-anchor="middle" fill="#22c55e" font-size="18">&#10003;</text>
    {/if}

    <!-- Step number badge -->
    <circle cx="30" cy="300" r="14" fill="#1e3a5f" stroke="#38bdf8" stroke-width="1.5" />
    <text x="30" y="305" text-anchor="middle" fill="#38bdf8" font-size="13" font-weight="700">{currentStep + 1}</text>
  </svg>

  <div class="mt-4 space-y-1">
    <h4 class="text-base font-bold text-neutral-900 dark:text-white">{STEPS[currentStep].title}</h4>
    <p class="text-sm text-neutral-600 dark:text-neutral-400">{STEPS[currentStep].description}</p>
  </div>

  <div class="flex items-center justify-between mt-5 pt-4 border-t border-neutral-200 dark:border-neutral-800">
    <button
      type="button"
      onclick={prev}
      disabled={currentStep === 0}
      class="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg text-sm font-medium transition-colors
        {currentStep === 0
          ? 'text-neutral-400 dark:text-neutral-600 cursor-not-allowed'
          : 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
    >
      <ChevronLeft class="w-4 h-4" />
      Previous
    </button>

    <div class="flex gap-2">
      {#each STEPS as _, i}
        <button
          type="button"
          onclick={() => (currentStep = i)}
          class="w-2.5 h-2.5 rounded-full transition-colors {i === currentStep
            ? 'bg-ocean-500'
            : i < currentStep
              ? 'bg-ocean-300 dark:bg-ocean-700'
              : 'bg-neutral-300 dark:bg-neutral-700'}"
          aria-label="Go to step {i + 1}"
        ></button>
      {/each}
    </div>

    <button
      type="button"
      onclick={next}
      disabled={currentStep === STEPS.length - 1}
      class="inline-flex items-center gap-1.5 px-4 py-2 rounded-lg text-sm font-medium transition-colors
        {currentStep === STEPS.length - 1
          ? 'text-neutral-400 dark:text-neutral-600 cursor-not-allowed'
          : 'text-neutral-700 dark:text-neutral-300 hover:bg-neutral-100 dark:hover:bg-neutral-800'}"
    >
      Next
      <ChevronRight class="w-4 h-4" />
    </button>
  </div>

  <figcaption class="text-xs text-neutral-500 dark:text-neutral-500 text-center mt-3 italic">
    The rolling hitch (ABoK #1735) — grips a loaded line under tension, slides freely when slack for repositioning
  </figcaption>
</figure>
