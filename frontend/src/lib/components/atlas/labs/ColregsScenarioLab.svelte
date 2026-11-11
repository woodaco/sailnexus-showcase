<script lang="ts">
  /**
   * COLREGS Scenario Lab — coordinator.
   *
   * Owns scenario state machine, scoring, and the GSAP entrance animations
   * keyed off the bound `svgEl` ref from `colregs/WaterSvg.svelte`. Visuals
   * + helpers + scenarios live under `./colregs/`.
   */
  import { onMount } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    CheckCircle2,
    XCircle,
    RotateCcw,
    Sparkles,
    Info,
    ChevronRight,
    HelpCircle,
    Ship
  } from '@lucide/svelte';
  import gsap from 'gsap';

  import { SCENARIOS, TOTAL_SCENARIOS } from './colregs/scenarios';
  import WaterSvg from './colregs/WaterSvg.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  // State
  let currentIndex = $state(0);
  let selectedOption = $state<number | null>(null);
  let submitted = $state(false);
  let correctCount = $state(0);
  let answeredScenarios = $state<Set<number>>(new Set());
  let correctScenarios = $state<Set<number>>(new Set());
  let complete = $state(false);
  let showHelp = $state(false);
  let animatingResult = $state(false);

  /** SVG container ref for animations — bound from WaterSvg child. */
  let svgEl: SVGSVGElement | undefined = $state();

  const currentScenario = $derived(SCENARIOS[currentIndex]);
  const isCorrect = $derived(submitted && selectedOption === currentScenario.correctIndex);
  const allAnswered = $derived(answeredScenarios.size >= TOTAL_SCENARIOS);
  const scorePercent = $derived(Math.round((correctCount / TOTAL_SCENARIOS) * 100));

  function selectOption(index: number) {
    if (submitted) return;
    selectedOption = index;
  }

  function submitAnswer() {
    if (selectedOption === null || submitted) return;
    submitted = true;
    animatingResult = true;

    if (selectedOption === currentScenario.correctIndex) {
      correctCount++;
      correctScenarios = new Set([...correctScenarios, currentScenario.id]);
    }
    answeredScenarios = new Set([...answeredScenarios, currentScenario.id]);

    if (svgEl) {
      const resultPath = svgEl.querySelector('.result-path');
      if (resultPath) {
        gsap.fromTo(
          resultPath,
          { strokeDashoffset: 200 },
          { strokeDashoffset: 0, duration: 1.2, ease: 'power2.out' }
        );
      }
    }

    const newAnswered = new Set([...answeredScenarios]);
    if (newAnswered.size >= TOTAL_SCENARIOS && !complete) {
      const finalScore = Math.round((correctCount / TOTAL_SCENARIOS) * 100);
      if (finalScore >= 100) {
        complete = true;
        onComplete?.(100);
      }
    }

    setTimeout(() => {
      animatingResult = false;
    }, 1200);
  }

  function nextScenario() {
    if (currentIndex < TOTAL_SCENARIOS - 1) {
      currentIndex++;
    } else {
      const unanswered = SCENARIOS.findIndex((s) => !answeredScenarios.has(s.id));
      if (unanswered >= 0) {
        currentIndex = unanswered;
      } else {
        if (correctCount >= TOTAL_SCENARIOS && !complete) {
          complete = true;
          onComplete?.(100);
        }
        return;
      }
    }
    selectedOption = null;
    submitted = false;
  }

  function reset() {
    currentIndex = 0;
    selectedOption = null;
    submitted = false;
    correctCount = 0;
    answeredScenarios = new Set();
    correctScenarios = new Set();
    complete = false;
    showHelp = false;
  }

  onMount(() => {
    if (svgEl) {
      gsap.fromTo(
        svgEl.querySelectorAll('.vessel-group'),
        { opacity: 0, scale: 0.5 },
        { opacity: 1, scale: 1, duration: 0.6, stagger: 0.15, ease: 'back.out(1.7)' }
      );
    }
  });

  // Re-animate vessels when scenario changes
  $effect(() => {
    const _ = currentIndex;
    if (svgEl) {
      requestAnimationFrame(() => {
        gsap.fromTo(
          svgEl!.querySelectorAll('.vessel-group'),
          { opacity: 0, scale: 0.5 },
          { opacity: 1, scale: 1, duration: 0.5, stagger: 0.12, ease: 'back.out(1.7)' }
        );
      });
    }
  });
</script>

<div class="space-y-5">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Ship class="w-6 h-6 text-ocean-500" />
        COLREGS Scenario Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Identify the correct action in each vessel encounter under the International Regulations for Preventing Collisions at Sea.
      </p>
    </div>
    <div class="flex items-center gap-3">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {correctCount} / {answeredScenarios.size} correct
        {#if answeredScenarios.size > 0}
          <span class="text-xs text-neutral-500">({answeredScenarios.size}/{TOTAL_SCENARIOS} answered)</span>
        {/if}
      </span>
      <button
        type="button"
        onclick={() => (showHelp = !showHelp)}
        class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
        title="Vessel hierarchy"
      >
        <HelpCircle class="w-3 h-3" />
        Hierarchy
      </button>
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

  {#if showHelp}
    <div
      class="rounded-xl border border-ocean-700 bg-[#0c1a2e]/95 p-4 text-sm text-neutral-300"
      transition:fly={{ y: -8, duration: 250 }}
    >
      <h4 class="text-xs uppercase tracking-wider text-ocean-400 font-semibold mb-2">
        Rule 18 — Vessel Pecking Order (Highest Priority First)
      </h4>
      <ol class="space-y-1 list-decimal list-inside">
        <li><span class="text-red-400 font-medium">NUC</span> — Vessel Not Under Command</li>
        <li><span class="text-amber-400 font-medium">RAM</span> — Restricted in Ability to Maneuver</li>
        <li><span class="text-yellow-400 font-medium">CBD</span> — Constrained by Draught</li>
        <li><span class="text-lime-400 font-medium">Fishing</span> — Vessel Engaged in Fishing</li>
        <li><span class="text-cyan-400 font-medium">Sailing</span> — Sailing Vessel</li>
        <li><span class="text-slate-400 font-medium">Power</span> — Power-Driven Vessel</li>
      </ol>
      <p class="text-xs text-neutral-500 mt-2">
        Each vessel must keep clear of all categories above it. A seaplane is below power-driven vessels.
      </p>
    </div>
  {/if}

  <div class="flex items-center gap-3 px-4 py-2.5 rounded-xl bg-neutral-100 dark:bg-neutral-800/60 border border-neutral-200 dark:border-neutral-700">
    <span class="text-xs font-bold text-ocean-500 dark:text-ocean-400 uppercase tracking-wider whitespace-nowrap">
      {currentScenario.rule}
    </span>
    <span class="text-sm font-semibold text-neutral-900 dark:text-white">
      Scenario {currentIndex + 1}/{TOTAL_SCENARIOS}: {currentScenario.title}
    </span>
    {#if answeredScenarios.has(currentScenario.id)}
      <CheckCircle2 class="w-4 h-4 text-emerald-500 ml-auto flex-shrink-0" />
    {/if}
  </div>

  <div class="flex flex-col xl:flex-row gap-5">
    <div class="flex-shrink-0">
      <WaterSvg scenario={currentScenario} {submitted} bind:svgEl />
    </div>

    <div class="flex-1 min-w-[280px] space-y-4">
      {#if !submitted}
        <div class="space-y-2" in:fade={{ duration: 200 }}>
          <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-semibold">
            What is the correct action?
          </h4>
          {#each currentScenario.options as option, i}
            <button
              type="button"
              onclick={() => selectOption(i)}
              class="w-full text-left px-4 py-3 rounded-xl border-2 transition-all duration-200 text-sm
                {selectedOption === i
                  ? 'border-ocean-500 bg-ocean-500/10 text-white'
                  : 'border-neutral-700 bg-neutral-900/50 text-neutral-300 hover:border-neutral-500 hover:bg-neutral-800/50'}"
            >
              <span class="inline-flex items-center gap-2">
                <span
                  class="w-5 h-5 rounded-full border-2 flex-shrink-0 flex items-center justify-center
                  {selectedOption === i ? 'border-ocean-500 bg-ocean-500' : 'border-neutral-600'}"
                >
                  {#if selectedOption === i}
                    <span class="w-2 h-2 rounded-full bg-white"></span>
                  {/if}
                </span>
                {option}
              </span>
            </button>
          {/each}
        </div>

        <button
          type="button"
          onclick={submitAnswer}
          disabled={selectedOption === null}
          class="w-full px-4 py-3 rounded-xl font-semibold text-sm transition-all duration-200
            {selectedOption !== null
              ? 'bg-ocean-600 hover:bg-ocean-500 text-white shadow-lg shadow-ocean-500/20'
              : 'bg-neutral-800 text-neutral-500 cursor-not-allowed'}"
        >
          Submit Answer
        </button>
      {/if}

      {#if submitted}
        <div
          class="rounded-2xl border-2 p-5 transition-all duration-300
            {isCorrect ? 'border-emerald-500/60 bg-emerald-500/5' : 'border-red-500/60 bg-red-500/5'}"
          in:fly={{ y: 10, duration: 350 }}
        >
          <div class="flex items-center gap-2 mb-3">
            {#if isCorrect}
              <CheckCircle2 class="w-6 h-6 text-emerald-400" />
              <span class="text-lg font-bold text-emerald-400 maritime-font">Correct!</span>
            {:else}
              <XCircle class="w-6 h-6 text-red-400" />
              <span class="text-lg font-bold text-red-400 maritime-font">Incorrect</span>
            {/if}
            <span class="text-xs text-neutral-500 ml-auto font-medium">{currentScenario.rule}</span>
          </div>

          {#if !isCorrect}
            <div class="mb-3 px-3 py-2 rounded-lg bg-emerald-500/10 border border-emerald-800/30">
              <span class="text-xs text-emerald-500 font-semibold uppercase tracking-wider">Correct answer:</span>
              <p class="text-sm text-emerald-300 mt-0.5">{currentScenario.options[currentScenario.correctIndex]}</p>
            </div>
          {/if}

          <p class="text-sm text-neutral-300 mb-3">{currentScenario.explanation}</p>

          <div class="px-3 py-2.5 rounded-lg bg-neutral-800/50 border border-neutral-700/50">
            <span class="text-xs text-ocean-400 font-semibold uppercase tracking-wider">{currentScenario.rule} — {currentScenario.title}</span>
            <p class="text-xs text-neutral-400 mt-1 italic leading-relaxed">
              "{currentScenario.ruleText}"
            </p>
          </div>
        </div>

        {#if allAnswered}
          {#if complete}
            <div
              class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
              in:fly={{ y: 8, duration: 400 }}
            >
              <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
              <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
                Lab Complete — Perfect Score!
              </h3>
              <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
                You answered all {TOTAL_SCENARIOS} COLREGS scenarios correctly. +100 XP
              </p>
            </div>
          {:else}
            <div
              class="rounded-2xl border border-amber-700/50 bg-amber-500/5 p-4 text-center"
              in:fly={{ y: 8, duration: 400 }}
            >
              <p class="text-sm text-amber-300 font-medium">
                All scenarios answered. Score: {correctCount}/{TOTAL_SCENARIOS} ({scorePercent}%)
              </p>
              <p class="text-xs text-neutral-500 mt-1">
                Reset and try again for a perfect score to complete the lab.
              </p>
              <button
                type="button"
                onclick={reset}
                class="mt-3 inline-flex items-center gap-1.5 px-4 py-2 text-sm rounded-lg bg-amber-600 hover:bg-amber-500 text-white font-medium transition-colors"
              >
                <RotateCcw class="w-3.5 h-3.5" />
                Try Again
              </button>
            </div>
          {/if}
        {:else}
          <button
            type="button"
            onclick={nextScenario}
            class="w-full px-4 py-3 rounded-xl font-semibold text-sm bg-ocean-600 hover:bg-ocean-500 text-white transition-all duration-200 shadow-lg shadow-ocean-500/20 inline-flex items-center justify-center gap-2"
          >
            Next Scenario
            <ChevronRight class="w-4 h-4" />
          </button>
        {/if}
      {/if}

      <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
        <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
          Scenario Progress
        </h4>
        <div class="grid grid-cols-6 gap-2">
          {#each SCENARIOS as scenario, i}
            {@const answered = answeredScenarios.has(scenario.id)}
            {@const wasCorrect = correctScenarios.has(scenario.id)}
            {@const isCurrent = i === currentIndex}
            <button
              type="button"
              onclick={() => {
                currentIndex = i;
                selectedOption = null;
                submitted = false;
              }}
              class="relative w-full aspect-square rounded-lg border-2 flex items-center justify-center text-xs font-bold transition-all duration-200
                {isCurrent
                  ? 'border-ocean-500 bg-ocean-500/20 text-ocean-400'
                  : answered && wasCorrect
                    ? 'border-emerald-600/40 bg-emerald-500/10 text-emerald-400'
                    : answered && !wasCorrect
                      ? 'border-red-600/40 bg-red-500/10 text-red-400'
                      : 'border-neutral-700 bg-neutral-800/50 text-neutral-500 hover:border-neutral-500'}"
              title="{scenario.title} ({scenario.rule}){answered ? (wasCorrect ? ' - Correct' : ' - Incorrect') : ''}"
            >
              {i + 1}
              {#if answered && wasCorrect}
                <CheckCircle2 class="w-3 h-3 absolute -top-1 -right-1 text-emerald-500" />
              {:else if answered && !wasCorrect}
                <XCircle class="w-3 h-3 absolute -top-1 -right-1 text-red-500" />
              {/if}
            </button>
          {/each}
        </div>
      </div>

      {#if answeredScenarios.size === 0 && !submitted}
        <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
          <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
          <span>
            Study the vessel positions and navigation lights in the diagram, then select the correct action below. The blue-highlighted vessel is you.
          </span>
        </div>
      {/if}
    </div>
  </div>
</div>
