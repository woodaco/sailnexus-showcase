<script lang="ts">
  /**
   * Round Turn and Two Half-Hitches (ABoK #1720) — Step-by-Step Tying Diagram
   *
   * Round turn around a post, then two half-hitches on the standing part.
   * Quick and reliable docking hitch. 3 steps.
   */

  import { ChevronLeft, ChevronRight } from '@lucide/svelte';

  interface Step {
    title: string;
    description: string;
  }

  const STEPS: Step[] = [
    {
      title: 'Round Turn Around the Post',
      description: 'Pass the working end around the post (or ring, bollard, or rail) twice in the same direction, forming a complete round turn. This immediately takes the strain off the line so you can finish the knot comfortably.'
    },
    {
      title: 'First Half-Hitch',
      description: 'Bring the working end across the standing part and tuck it underneath to form a half-hitch. Pull snug against the round turn. The line is now held but not yet locked.'
    },
    {
      title: 'Second Half-Hitch and Tighten',
      description: 'Make a second half-hitch in the same direction as the first, working further up the standing part. Pull tight. The two half-hitches lock against each other and the round turn absorbs the load.'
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
  const POST_FILL = '#475569';
  const POST_STROKE = '#64748b';
  const HIGHLIGHT = '#38bdf8';
</script>

<figure class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-950 p-4 sm:p-6">
  <div class="flex items-center justify-between mb-4">
    <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
      Round Turn &amp; Two Half-Hitches — Step by Step
    </h3>
    <span class="text-sm font-medium text-neutral-500 dark:text-neutral-400">
      Step {currentStep + 1} of {STEPS.length}
    </span>
  </div>

  <svg viewBox="0 0 400 320" class="w-full max-w-[520px] mx-auto" role="img" aria-label="Round turn and two half-hitches step {currentStep + 1}: {STEPS[currentStep].title}">
    <defs>
      <filter id="rt-shadow">
        <feDropShadow dx="1" dy="2" stdDeviation="2" flood-color="#000" flood-opacity="0.3" />
      </filter>
      <marker id="rt-load-arrow" markerWidth="8" markerHeight="6" refX="8" refY="3" orient="auto">
        <polygon points="0 0, 8 3, 0 6" fill="#ef4444" />
      </marker>
    </defs>

    <rect width="400" height="320" rx="12" fill={BG} />

    <!-- Post (vertical, always visible) -->
    <rect x="185" y="130" width="30" height="160" rx="6" fill={POST_FILL} stroke={POST_STROKE} stroke-width="2" filter="url(#rt-shadow)" />
    <!-- Post top cap -->
    <ellipse cx="200" cy="132" rx="17" ry="5" fill={POST_STROKE} />
    <text x="200" y="308" text-anchor="middle" fill="#64748b" font-size="9" font-style="italic">Dock post / bollard</text>

    <!-- Step 1: Round Turn -->
    {#if currentStep === 0}
      <!-- Standing part from below-left (load side) -->
      <path d="M60,290 L120,230 L170,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Load arrow -->
      <line x1="60" y1="290" x2="75" y2="275" stroke="#ef4444" stroke-width="2" marker-end="url(#rt-load-arrow)" />
      <text x="45" y="285" fill="#ef4444" font-size="9" text-anchor="end">Load</text>
      <!-- First pass around post -->
      <path d="M170,200 C170,185 185,175 200,175 C215,175 230,185 230,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Behind post (dashed) -->
      <path d="M230,200 C230,215 220,225 200,225 C180,225 170,215 170,210" stroke={ROPE_STANDING} stroke-width="5" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Second pass (completing round turn) -->
      <path d="M170,210 C170,195 185,185 200,185 C215,185 230,195 230,210" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Behind post second time -->
      <path d="M230,210 C230,228 215,238 200,238 C185,238 172,228 172,218" stroke={ROPE_WORKING} stroke-width="5" stroke-linecap="round" fill="none" opacity="0.4" stroke-dasharray="6,4" />
      <!-- Working end exits -->
      <path d="M172,218 L155,200 L140,170" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Round turn bracket -->
      <path d="M245,175 L258,175 L258,240 L245,240" stroke={HIGHLIGHT} stroke-width="1.5" fill="none" />
      <text x="268" y="200" fill={HIGHLIGHT} font-size="11" font-weight="600">Round</text>
      <text x="268" y="215" fill={HIGHLIGHT} font-size="11" font-weight="600">turn</text>
      <text x="268" y="232" fill={HIGHLIGHT} font-size="9">(two passes)</text>
      <!-- Working end label -->
      <text x="115" y="165" fill="#94a3b8" font-size="10">Working end</text>
    {/if}

    <!-- Step 2: First Half-Hitch -->
    {#if currentStep === 1}
      <!-- Standing part from load (dim) -->
      <path d="M60,290 L120,230 L170,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" opacity="0.4" />
      <!-- Round turn (dim) -->
      <path d="M170,200 C170,182 190,172 200,172 C210,172 230,182 230,200 C230,218 215,228 200,228 C185,228 170,218 170,210 C170,195 185,185 200,185 C215,185 230,195 230,210 C230,228 215,238 200,238 C185,238 172,228 172,220" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" opacity="0.35" />
      <!-- Working end comes out and makes first half-hitch on standing part -->
      <!-- Standing part above the post (visible) -->
      <path d="M172,220 L155,195 L140,150 L140,120" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" opacity="0.5" />
      <!-- Half-hitch: crosses over standing part -->
      <path d="M140,120 L125,105 C115,95 120,80 135,80 L148,85" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Tucks under -->
      <path d="M148,85 L155,90 C160,95 155,105 145,108" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Working end continues -->
      <path d="M145,108 L135,115 L120,120" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Half-hitch highlight -->
      <circle cx="140" cy="95" r="18" fill="none" stroke={HIGHLIGHT} stroke-width="1.5" stroke-dasharray="4,3" />
      <text x="50" y="80" fill={HIGHLIGHT} font-size="11" font-weight="600">First</text>
      <text x="50" y="95" fill={HIGHLIGHT} font-size="11" font-weight="600">half-hitch</text>
      <line x1="95" y1="88" x2="122" y2="92" stroke={HIGHLIGHT} stroke-width="1.5" />
    {/if}

    <!-- Step 3: Second Half-Hitch and Tighten -->
    {#if currentStep === 2}
      <!-- Load line -->
      <path d="M60,290 L120,230 L170,200" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" opacity="0.35" />
      <!-- Round turn (dim) -->
      <path d="M170,200 C170,182 190,172 200,172 C210,172 230,182 230,200 C230,218 215,228 200,228 C185,228 170,218 170,210 C170,195 185,185 200,185 C215,185 230,195 230,210 C230,228 215,238 200,238 C185,238 172,228 172,220" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" opacity="0.3" />
      <!-- Standing part up from post -->
      <path d="M172,220 L155,195 L140,150 L140,120" stroke={ROPE_STANDING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" opacity="0.5" />
      <!-- First half-hitch (dim) -->
      <path d="M140,120 L125,105 C115,95 120,80 135,80 L155,90 C160,95 155,105 145,108 L130,118" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" opacity="0.45" />
      <!-- Second half-hitch -->
      <path d="M130,118 L115,105 C108,95 112,78 125,75 L140,78" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <path d="M140,78 C148,82 148,92 138,95" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Tail exits -->
      <path d="M138,95 L125,100 L105,95 L90,85" stroke={ROPE_WORKING} stroke-width="7" stroke-linecap="round" fill="none" filter="url(#rt-shadow)" />
      <!-- Second half-hitch label -->
      <circle cx="128" cy="88" r="16" fill="none" stroke="#22c55e" stroke-width="1.5" stroke-dasharray="4,3" />
      <text x="40" y="60" fill="#22c55e" font-size="10" font-weight="700">Second half-hitch</text>
      <line x1="80" y1="63" x2="115" y2="78" stroke="#22c55e" stroke-width="1.5" />
      <!-- Load arrow -->
      <line x1="55" y1="292" x2="70" y2="278" stroke="#ef4444" stroke-width="2" marker-end="url(#rt-load-arrow)" />
      <text x="40" y="290" fill="#ef4444" font-size="9" text-anchor="end">Load</text>
      <!-- Tail label -->
      <text x="72" y="80" fill="#94a3b8" font-size="9" text-anchor="end">Tail</text>
      <!-- Completion badge -->
      <circle cx="350" cy="50" r="18" fill="#22c55e" fill-opacity="0.2" stroke="#22c55e" stroke-width="2" />
      <text x="350" y="55" text-anchor="middle" fill="#22c55e" font-size="18">&#10003;</text>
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
    Round turn and two half-hitches (ABoK #1720) — the quick, reliable docking hitch every sailor should know
  </figcaption>
</figure>
