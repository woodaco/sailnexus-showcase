<script lang="ts">
  /**
   * Knot Tyer Lab — Interactive Sailing Knot Tutorial
   *
   * Step-by-step animated knot tying for 8 essential sailing knots.
   * Pure SVG rope paths morph between steps using GSAP. Each knot
   * includes its fixture (cleat, ring, post) and factual sailing
   * knowledge. Completing all 8 knots triggers lab completion.
   */
  import { onMount } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    Anchor,
    CheckCircle2,
    ChevronLeft,
    ChevronRight,
    Info,
    RotateCcw,
    Sparkles
  } from '@lucide/svelte';
  import gsap from 'gsap';
  import { KNOTS, getFixtureSVG } from './knot-tyer/knotsData';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();


  // State

  let selectedKnotIndex = $state(0);
  let currentStep = $state(0);
  let completedKnots = $state<Set<string>>(new Set());
  let labComplete = $state(false);

  const selectedKnot = $derived(KNOTS[selectedKnotIndex]);
  const totalSteps = $derived(selectedKnot.steps.length);
  const stepData = $derived(selectedKnot.steps[currentStep]);
  const completedCount = $derived(completedKnots.size);

  /** SVG rope path element ref for GSAP morphing. */
  let ropePathEl: SVGPathElement | undefined = $state();
  let ropePathBEl: SVGPathElement | undefined = $state();

  // Navigation

  function selectKnot(index: number) {
    selectedKnotIndex = index;
    currentStep = 0;
    animateRope();
  }

  function nextStep() {
    if (currentStep < totalSteps - 1) {
      currentStep++;
      animateRope();
    } else {
      markKnotComplete();
    }
  }

  function prevStep() {
    if (currentStep > 0) {
      currentStep--;
      animateRope();
    }
  }

  function markKnotComplete() {
    const id = selectedKnot.id;
    if (!completedKnots.has(id)) {
      completedKnots = new Set([...completedKnots, id]);
      if (completedKnots.size >= KNOTS.length && !labComplete) {
        labComplete = true;
        onComplete?.(100);
      } else {
        // Auto-advance to the next uncompleted knot after a brief pause
        const nextUncompleted = KNOTS.findIndex((k, i) => i > selectedKnotIndex && !completedKnots.has(k.id));
        const target = nextUncompleted >= 0
          ? nextUncompleted
          : KNOTS.findIndex(k => !completedKnots.has(k.id));
        if (target >= 0) {
          setTimeout(() => selectKnot(target), 800);
        }
      }
    }
  }

  function reset() {
    completedKnots = new Set();
    labComplete = false;
    selectedKnotIndex = 0;
    currentStep = 0;
  }

  // GSAP Path Morphing

  function animateRope() {
    const step = KNOTS[selectedKnotIndex].steps[currentStep];
    if (ropePathEl) {
      gsap.to(ropePathEl, {
        attr: { d: step.ropePath },
        duration: 0.6,
        ease: 'power2.inOut'
      });
    }
    if (ropePathBEl) {
      gsap.to(ropePathBEl, {
        attr: { d: step.ropePathB ?? 'M 0,0' },
        duration: 0.6,
        ease: 'power2.inOut',
        attr_opacity: step.ropePathB ? 1 : 0
      });
      gsap.to(ropePathBEl, {
        opacity: step.ropePathB ? 1 : 0,
        duration: 0.3
      });
    }
  }

  onMount(() => {
    if (ropePathEl) {
      ropePathEl.setAttribute('d', stepData.ropePath);
    }
  });

</script>

<div class="space-y-5">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Anchor class="w-6 h-6 text-ocean-500" />
        Knot Tyer Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Step through each knot, watching the rope animate into position. Complete all eight to master the essentials.
      </p>
    </div>
    <div class="flex items-center gap-2">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {completedCount} / {KNOTS.length} knots
      </span>
      <button
        type="button"
        onclick={reset}
        class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
      >
        <RotateCcw class="w-3 h-3" />
        Reset
      </button>
    </div>
  </div>

  <!-- Knot Selector Tabs -->
  <div class="flex gap-1.5 overflow-x-auto pb-1 scrollbar-thin">
    {#each KNOTS as knot, i}
      {@const done = completedKnots.has(knot.id)}
      {@const active = i === selectedKnotIndex}
      <button
        type="button"
        onclick={() => selectKnot(i)}
        class="flex-shrink-0 inline-flex items-center gap-1.5 px-3 py-2 text-xs font-medium rounded-lg border transition-all whitespace-nowrap
          {active
            ? 'bg-ocean-500/20 border-ocean-500 text-ocean-400'
            : done
              ? 'bg-emerald-500/10 border-emerald-500/40 text-emerald-400'
              : 'bg-neutral-100 dark:bg-neutral-800/60 border-neutral-200 dark:border-neutral-700 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
      >
        {#if done}
          <CheckCircle2 class="w-3.5 h-3.5 text-emerald-500" />
        {/if}
        {knot.name}
      </button>
    {/each}
  </div>

  <!-- Main Content: SVG + Info Panel -->
  <div class="flex flex-col lg:flex-row gap-5 items-start">
    <!-- SVG Knot Area -->
    <div class="relative flex-shrink-0">
      <div class="rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-[#0c1425] overflow-hidden">
        <svg
          viewBox="0 0 500 400"
          width="500"
          height="400"
          class="block"
          role="img"
          aria-label="Animated knot tying diagram for {selectedKnot.name}"
        >
          <defs>
            <!-- Rope gradient -->
            <linearGradient id="ropeGrad" x1="0%" y1="0%" x2="100%" y2="0%">
              <stop offset="0%" stop-color="#c9956b" />
              <stop offset="50%" stop-color="#d4a574" />
              <stop offset="100%" stop-color="#a67c52" />
            </linearGradient>
            <!-- Second rope gradient (for sheet bend) -->
            <linearGradient id="ropeGradB" x1="0%" y1="0%" x2="100%" y2="0%">
              <stop offset="0%" stop-color="#6b8fc9" />
              <stop offset="50%" stop-color="#7ba0d4" />
              <stop offset="100%" stop-color="#527ea6" />
            </linearGradient>
            <!-- Subtle rope texture filter -->
            <filter id="ropeTexture" x="-5%" y="-5%" width="110%" height="110%">
              <feTurbulence type="fractalNoise" baseFrequency="0.9" numOctaves="2" result="noise" />
              <feDisplacementMap in="SourceGraphic" in2="noise" scale="1" />
            </filter>
          </defs>

          <!-- Grid dots for visual depth -->
          {#each Array(10) as _, gx}
            {#each Array(8) as _, gy}
              <circle
                cx={50 + gx * 45}
                cy={40 + gy * 45}
                r="0.8"
                fill="#1e3a5f"
                opacity="0.4"
              />
            {/each}
          {/each}

          <!-- Fixture (cleat, post, ring) -->
          {#if selectedKnot.fixture !== 'none'}
            {@html getFixtureSVG(selectedKnot.fixture)}
          {/if}

          <!-- Second rope (sheet bend bight) -->
          {#if stepData.ropePathB}
            <path
              bind:this={ropePathBEl}
              d={stepData.ropePathB}
              fill="none"
              stroke="url(#ropeGradB)"
              stroke-width="8"
              stroke-linecap="round"
              stroke-linejoin="round"
              opacity="1"
            />
            <path
              d={stepData.ropePathB}
              fill="none"
              stroke="rgba(255,255,255,0.12)"
              stroke-width="3"
              stroke-linecap="round"
              stroke-linejoin="round"
            />
          {/if}

          <!-- Main rope -->
          <path
            bind:this={ropePathEl}
            d={stepData.ropePath}
            fill="none"
            stroke="url(#ropeGrad)"
            stroke-width="7"
            stroke-linecap="round"
            stroke-linejoin="round"
          />
          <!-- Rope highlight (thin lighter line on top for 3D effect) -->
          <path
            d={stepData.ropePath}
            fill="none"
            stroke="rgba(255,255,255,0.15)"
            stroke-width="2.5"
            stroke-linecap="round"
            stroke-linejoin="round"
          />

          <!-- Working end indicator -->
          {#if currentStep === 0}
            <g transform="translate(415, 195)" in:fade={{ duration: 300 }}>
              <text
                x="0" y="0"
                text-anchor="middle"
                fill="#c9956b"
                font-size="9"
                font-weight="600"
                opacity="0.8"
              >
                working end
              </text>
              <line x1="-20" y1="4" x2="-5" y2="4" stroke="#c9956b" stroke-width="1" opacity="0.5" marker-end="none" />
            </g>
          {/if}

          <!-- Step number badge -->
          <g transform="translate(30, 30)">
            <rect x="0" y="0" width="70" height="26" rx="13" fill="rgba(14,165,233,0.2)" stroke="rgba(14,165,233,0.4)" stroke-width="1" />
            <text x="35" y="17" text-anchor="middle" fill="#38bdf8" font-size="11" font-weight="600">
              Step {currentStep + 1}/{totalSteps}
            </text>
          </g>
        </svg>
      </div>

      <!-- Step Navigation -->
      <div class="flex items-center justify-between mt-3 px-1">
        <button
          type="button"
          onclick={prevStep}
          disabled={currentStep === 0}
          class="inline-flex items-center gap-1 px-3 py-1.5 text-sm rounded-lg transition-colors
            {currentStep === 0
              ? 'text-neutral-500 dark:text-neutral-600 cursor-not-allowed'
              : 'text-neutral-700 dark:text-neutral-300 bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
        >
          <ChevronLeft class="w-4 h-4" />
          Prev
        </button>

        <div class="flex gap-1.5">
          {#each selectedKnot.steps as _, i}
            <button
              type="button"
              onclick={() => { currentStep = i; animateRope(); }}
              class="w-2.5 h-2.5 rounded-full transition-all
                {i === currentStep
                  ? 'bg-ocean-500 scale-125'
                  : i < currentStep
                    ? 'bg-ocean-500/40'
                    : 'bg-neutral-600 dark:bg-neutral-700'}"
              aria-label="Go to step {i + 1}"
            ></button>
          {/each}
        </div>

        <button
          type="button"
          onclick={nextStep}
          class="inline-flex items-center gap-1 px-3 py-1.5 text-sm rounded-lg transition-colors
            {currentStep === totalSteps - 1 && completedKnots.has(selectedKnot.id)
              ? 'text-neutral-500 dark:text-neutral-600 bg-neutral-100 dark:bg-neutral-800'
              : currentStep === totalSteps - 1
                ? 'text-white bg-emerald-600 hover:bg-emerald-500'
                : 'text-neutral-700 dark:text-neutral-300 bg-neutral-100 dark:bg-neutral-800 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
        >
          {currentStep === totalSteps - 1 ? (completedKnots.has(selectedKnot.id) ? 'Done' : 'Complete') : 'Next'}
          <ChevronRight class="w-4 h-4" />
        </button>
      </div>
    </div>

    <!-- Info Panel -->
    <div class="flex-1 min-w-[260px] space-y-4">
      <!-- Current step instruction -->
      <div
        class="rounded-2xl border-2 border-ocean-500/40 bg-ocean-500/5 p-5 transition-all duration-300"
        in:fade={{ duration: 200 }}
      >
        <div class="flex items-center gap-2 mb-2">
          <span class="inline-flex items-center justify-center w-6 h-6 rounded-full bg-ocean-500/20 text-ocean-400 text-xs font-bold">
            {currentStep + 1}
          </span>
          <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
            {selectedKnot.name}
          </h3>
        </div>
        <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed">
          {stepData.label}
        </p>
        {#if selectedKnot.id === 'sheet-bend' && stepData.ropePathB}
          <p class="text-xs text-blue-400 mt-2 italic">
            Blue rope = thicker line forming the bight. Tan rope = working line.
          </p>
        {/if}
      </div>

      <!-- Knot Info -->
      <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 space-y-3">
        <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">
          {selectedKnot.subtitle}
        </h4>

        <div>
          <div class="flex items-start gap-2 mb-1">
            <CheckCircle2 class="w-3.5 h-3.5 text-emerald-500 mt-0.5 flex-shrink-0" />
            <div>
              <span class="text-xs font-semibold text-neutral-700 dark:text-neutral-300">Use for</span>
              <p class="text-xs text-neutral-600 dark:text-neutral-400 leading-relaxed">{selectedKnot.use}</p>
            </div>
          </div>
        </div>

        <div>
          <div class="flex items-start gap-2 mb-1">
            <Info class="w-3.5 h-3.5 text-amber-500 mt-0.5 flex-shrink-0" />
            <div>
              <span class="text-xs font-semibold text-neutral-700 dark:text-neutral-300">Avoid when</span>
              <p class="text-xs text-neutral-600 dark:text-neutral-400 leading-relaxed">{selectedKnot.avoid}</p>
            </div>
          </div>
        </div>

        <div class="rounded-lg bg-sunset-500/10 border border-sunset-500/20 px-3 py-2">
          <p class="text-xs text-sunset-600 dark:text-sunset-400 leading-relaxed">
            <span class="font-semibold">Tip:</span> {selectedKnot.tip}
          </p>
        </div>
      </div>

      <!-- Knot Completion Checklist -->
      <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
        <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
          Knot Checklist
        </h4>
        <div class="grid grid-cols-2 gap-2">
          {#each KNOTS as knot, i}
            {@const done = completedKnots.has(knot.id)}
            {@const active = i === selectedKnotIndex}
            <div class="flex items-center gap-2">
              <div
                class="w-3.5 h-3.5 rounded-full border-2 flex items-center justify-center transition-colors
                  {done
                    ? 'border-emerald-500 bg-emerald-500'
                    : active
                      ? 'border-ocean-500'
                      : 'border-neutral-400 dark:border-neutral-600'}"
              >
                {#if done}
                  <CheckCircle2 class="w-2.5 h-2.5 text-white" />
                {/if}
              </div>
              <span
                class="text-xs truncate
                  {done
                    ? 'text-emerald-600 dark:text-emerald-400 font-medium'
                    : active
                      ? 'text-ocean-500 font-medium'
                      : 'text-neutral-500 dark:text-neutral-400'}"
              >
                {knot.name}
              </span>
            </div>
          {/each}
        </div>
      </div>

      <!-- Lab Complete celebration -->
      {#if labComplete}
        <div
          class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
          in:fly={{ y: 8, duration: 400 }}
        >
          <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
          <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
            All Knots Mastered!
          </h3>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
            You've tied all eight essential sailing knots. +100 XP
          </p>
        </div>
      {/if}

      <!-- Hint for new users -->
      {#if completedCount === 0 && currentStep === 0}
        <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
          <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
          <span>
            Use the Next button to advance through each step. The rope will animate into position.
            Complete all steps to check off a knot, then move to the next one.
          </span>
        </div>
      {/if}
    </div>
  </div>
</div>
