<script lang="ts">
  /**
   * Heavy Weather Decision Lab — coordinator.
   *
   * Owns scenario state machine + GSAP rain timeline + boat-heel tweens.
   * Visual sections live in `./heavy-weather/`.
   */
  import { onMount, onDestroy } from 'svelte';
  import { fly } from 'svelte/transition';
  import {
    CloudLightning,
    CheckCircle2,
    RotateCcw,
    Sparkles,
    Info
  } from '@lucide/svelte';
  import gsap from 'gsap';

  import type { Conditions, WindTrend } from './heavy-weather/types';
  import { SVG_W } from './heavy-weather/types';
  import { SCENARIOS } from './heavy-weather/scenarios';

  import StormScene from './heavy-weather/StormScene.svelte';
  import DecisionPanel from './heavy-weather/DecisionPanel.svelte';
  import OutcomePanel from './heavy-weather/OutcomePanel.svelte';
  import ScenarioProgressBar from './heavy-weather/ScenarioProgress.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  const TOTAL_SCENARIOS = SCENARIOS.length;
  const MAX_STARS = TOTAL_SCENARIOS * 3;

  // State
  let currentScenarioIndex = $state(0);
  let currentNodeId = $state('start');
  let selectedOptionId = $state<string | null>(null);
  let showOutcome = $state(false);
  let scenarioScores = $state<number[]>([]);
  let complete = $state(false);
  let transitioning = $state(false);

  // Refs (bound from StormScene)
  let sceneContainer: SVGSVGElement | undefined = $state();
  let rainContainer: SVGGElement | undefined = $state();
  let wavePathEl: SVGPathElement | undefined = $state();
  let boatGroup: SVGGElement | undefined = $state();

  let rainTimeline: gsap.core.Timeline | null = null;

  // Derived
  const scenario = $derived(SCENARIOS[currentScenarioIndex]);
  const isDecisionNode = $derived(scenario.decisions[currentNodeId] != null);
  const isOutcomeNode = $derived(scenario.outcomes[currentNodeId] != null);

  const currentDecision = $derived(isDecisionNode ? scenario.decisions[currentNodeId] : null);
  const currentOutcome = $derived(isOutcomeNode ? scenario.outcomes[currentNodeId] : null);

  const conditions = $derived<Conditions>(
    currentDecision?.conditions ??
      currentOutcome?.conditions ?? {
        wind: 20,
        windTrend: 'steady',
        seas: 2,
        barometer: 1013,
        baroTrend: 'steady',
        time: '12:00',
        crewStatus: 'Fresh'
      }
  );

  const skyDarkness = $derived(currentDecision?.skyDarkness ?? currentOutcome?.skyDarkness ?? 0.2);
  const waveAmplitude = $derived(currentDecision?.waveAmplitude ?? currentOutcome?.waveAmplitude ?? 8);
  const rainIntensity = $derived(currentDecision?.rainIntensity ?? currentOutcome?.rainIntensity ?? 0.1);
  const boatHeel = $derived(currentDecision?.boatHeel ?? currentOutcome?.boatHeel ?? 10);

  const totalStars = $derived(scenarioScores.reduce((s, v) => s + v, 0));

  // Scene generators
  function skyGradientStops(darkness: number) {
    const base = Math.round(20 + (1 - darkness) * 20);
    const mid = Math.round(12 + (1 - darkness) * 25);
    return [
      { offset: '0%', color: `rgb(${base}, ${base + 5}, ${base + 20})` },
      { offset: '50%', color: `rgb(${mid}, ${mid + 8}, ${mid + 30})` },
      {
        offset: '100%',
        color: `rgb(${Math.round(mid * 0.7)}, ${Math.round(mid * 0.8)}, ${Math.round(mid + 15)})`
      }
    ];
  }

  function generateRainDrops(intensity: number) {
    const count = Math.round(intensity * 60);
    const drops: Array<{ x: number; y: number; length: number; delay: number }> = [];
    for (let i = 0; i < count; i++) {
      drops.push({
        x: Math.random() * SVG_W,
        y: Math.random() * 350 * 0.6,
        length: 8 + Math.random() * 12,
        delay: Math.random() * 2
      });
    }
    return drops;
  }

  function generateWindArrows(windKt: number) {
    const count = Math.min(Math.round(windKt / 8), 7);
    const arrows: Array<{ x: number; y: number; scale: number; opacity: number }> = [];
    for (let i = 0; i < count; i++) {
      arrows.push({
        x: 40 + i * 80 + Math.random() * 30,
        y: 40 + Math.random() * 80,
        scale: 0.6 + (windKt / 50) * 0.8,
        opacity: 0.3 + (windKt / 50) * 0.5
      });
    }
    return arrows;
  }

  const skyStops = $derived(skyGradientStops(skyDarkness));
  const rainDrops = $derived(generateRainDrops(rainIntensity));
  const windArrows = $derived(generateWindArrows(conditions.wind));
  const poorOutcomeId = $derived(
    currentOutcome?.rating === 'poor' ? currentOutcome.id : null
  );

  // Actions
  function selectOption(optionId: string) {
    if (selectedOptionId || transitioning) return;
    selectedOptionId = optionId;
    transitioning = true;

    setTimeout(() => {
      const nextNodeId = scenario.transitions[optionId];
      if (nextNodeId) {
        currentNodeId = nextNodeId;
        selectedOptionId = null;
        if (scenario.outcomes[nextNodeId]) {
          showOutcome = true;
        }
      }
      transitioning = false;
    }, 600);
  }

  function continueToNext() {
    if (!currentOutcome) return;
    scenarioScores = [...scenarioScores, currentOutcome.stars];
    if (scenarioScores.length >= TOTAL_SCENARIOS) {
      complete = true;
      const total = scenarioScores.reduce((s, v) => s + v, 0);
      if (total >= 6) onComplete?.(100);
    } else {
      currentScenarioIndex = scenarioScores.length;
      currentNodeId = 'start';
      selectedOptionId = null;
      showOutcome = false;
    }
  }

  function reset() {
    currentScenarioIndex = 0;
    currentNodeId = 'start';
    selectedOptionId = null;
    showOutcome = false;
    scenarioScores = [];
    complete = false;
    transitioning = false;
  }

  // Wave anim
  let waveOffset = $state(0);
  let animFrame: number | null = null;
  function animateScene() {
    waveOffset += 1.5;
    animFrame = requestAnimationFrame(animateScene);
  }

  // Trends
  function trendArrow(trend: WindTrend): string {
    switch (trend) {
      case 'rising': return '↑';
      case 'falling': return '↓';
      default: return '→';
    }
  }

  function trendColor(trend: WindTrend, isBarometer = false): string {
    if (isBarometer) {
      return trend === 'falling' ? '#ef4444' : trend === 'rising' ? '#22c55e' : '#94a3b8';
    }
    return trend === 'rising' ? '#ef4444' : trend === 'falling' ? '#22c55e' : '#94a3b8';
  }

  function startRainAnimation() {
    if (!rainContainer) return;
    if (rainTimeline) rainTimeline.kill();
    rainTimeline = gsap.timeline({ repeat: -1 });
    const drops = rainContainer.querySelectorAll('.rain-drop');
    if (drops.length > 0) {
      rainTimeline.fromTo(
        drops,
        { y: -20, opacity: 0 },
        { y: 30, opacity: 0.6, duration: 0.8, stagger: { each: 0.03, from: 'random' }, ease: 'none' }
      );
    }
  }

  onMount(() => {
    animateScene();
    startRainAnimation();
  });

  onDestroy(() => {
    if (animFrame) cancelAnimationFrame(animFrame);
    if (rainTimeline) rainTimeline.kill();
  });

  $effect(() => {
    void rainIntensity;
    void rainContainer;
    if (rainContainer) startRainAnimation();
  });

  $effect(() => {
    void boatHeel;
    if (boatGroup) {
      gsap.to(boatGroup, {
        rotation: boatHeel,
        transformOrigin: 'center bottom',
        duration: 1.2,
        ease: 'power2.out'
      });
    }
  });
</script>

<div class="space-y-5">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <CloudLightning class="w-6 h-6 text-coral-500" />
        Heavy Weather Decision Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Navigate three scenarios of deteriorating conditions. Make decisions that keep your crew safe.
      </p>
    </div>
    <div class="flex items-center gap-3">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {totalStars} / {MAX_STARS} stars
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

  <!-- Scenario header bar -->
  <div class="flex items-center gap-3 px-4 py-2.5 rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800">
    <span class="text-xs font-bold uppercase tracking-wider text-ocean-500">
      Scenario {scenario.id}/{TOTAL_SCENARIOS}
    </span>
    <span class="text-sm font-semibold text-neutral-900 dark:text-white maritime-font">
      {scenario.name}
    </span>
    <span class="text-xs text-neutral-500 dark:text-neutral-400 ml-1">
      {scenario.subtitle}
    </span>
    <div class="ml-auto flex items-center gap-2">
      {#each SCENARIOS as _sc, i}
        <div
          class="w-6 h-6 rounded-full border-2 flex items-center justify-center text-xs font-bold transition-colors"
          class:border-ocean-500={i === currentScenarioIndex && !complete}
          class:border-neutral-300={i !== currentScenarioIndex && i >= scenarioScores.length}
          class:dark:border-neutral-700={i !== currentScenarioIndex && i >= scenarioScores.length}
          class:bg-ocean-500={i < scenarioScores.length}
          class:text-white={i < scenarioScores.length}
          class:text-neutral-400={i >= scenarioScores.length}
          class:dark:text-neutral-600={i >= scenarioScores.length && i !== currentScenarioIndex}
        >
          {#if i < scenarioScores.length}
            <CheckCircle2 class="w-3.5 h-3.5" />
          {:else}
            {i + 1}
          {/if}
        </div>
      {/each}
    </div>
  </div>

  {#if !complete}
    <StormScene
      {scenario}
      {conditions}
      {skyStops}
      {rainDrops}
      {windArrows}
      {waveAmplitude}
      {waveOffset}
      {poorOutcomeId}
      bind:sceneContainer
      bind:rainContainer
      bind:wavePathEl
      bind:boatGroup
    />

    <!-- Conditions Dashboard -->
    <div class="grid grid-cols-3 sm:grid-cols-6 gap-2">
      <div class="rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800 px-3 py-2 text-center">
        <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-500 font-medium">Wind</div>
        <div class="text-sm font-bold text-neutral-900 dark:text-white mt-0.5">
          {conditions.wind}kt
          <span style="color: {trendColor(conditions.windTrend)}">{trendArrow(conditions.windTrend)}</span>
        </div>
      </div>
      <div class="rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800 px-3 py-2 text-center">
        <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-500 font-medium">Seas</div>
        <div class="text-sm font-bold text-neutral-900 dark:text-white mt-0.5">{conditions.seas}m</div>
      </div>
      <div class="rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800 px-3 py-2 text-center">
        <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-500 font-medium">Baro</div>
        <div class="text-sm font-bold text-neutral-900 dark:text-white mt-0.5">
          {conditions.barometer}mb
          <span style="color: {trendColor(conditions.baroTrend, true)}">{trendArrow(conditions.baroTrend)}</span>
        </div>
      </div>
      <div class="rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800 px-3 py-2 text-center">
        <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-500 font-medium">Time</div>
        <div class="text-sm font-bold text-neutral-900 dark:text-white mt-0.5">{conditions.time}</div>
      </div>
      <div class="rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800 px-3 py-2 text-center">
        <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-500 font-medium">Crew</div>
        <div class="text-sm font-bold mt-0.5"
          class:text-green-500={conditions.crewStatus === 'Fresh'}
          class:text-yellow-500={conditions.crewStatus === 'Tired'}
          class:text-red-500={conditions.crewStatus === 'Exhausted'}
        >
          {conditions.crewStatus}
        </div>
      </div>
      {#if conditions.distToShore != null}
        <div class="rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800 px-3 py-2 text-center">
          <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-500 font-medium">Shore</div>
          <div class="text-sm font-bold text-coral-500 mt-0.5">{conditions.distToShore}nm</div>
        </div>
      {:else}
        <div class="rounded-xl bg-neutral-100 dark:bg-[#0f1b30] border border-neutral-200 dark:border-neutral-800 px-3 py-2 text-center">
          <div class="text-[10px] uppercase tracking-wider text-neutral-500 dark:text-neutral-500 font-medium">Offshore</div>
          <div class="text-sm font-bold text-ocean-400 mt-0.5">Open Sea</div>
        </div>
      {/if}
    </div>

    {#if currentDecision && !showOutcome}
      <DecisionPanel decision={currentDecision} {selectedOptionId} onSelect={selectOption} />
    {/if}

    {#if currentOutcome && showOutcome}
      <OutcomePanel
        outcome={currentOutcome}
        isLast={scenarioScores.length >= TOTAL_SCENARIOS - 1}
        onContinue={continueToNext}
      />
    {/if}

    {#if currentNodeId === 'start' && !selectedOptionId}
      <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
        <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
        <span>
          <strong>Setting:</strong>
          {scenario.setting}
        </span>
      </div>
    {/if}
  {:else}
    <div
      class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-6 text-center"
      in:fly={{ y: 12, duration: 400 }}
    >
      <Sparkles class="w-10 h-10 mx-auto text-sunset-600 dark:text-sunset-400 mb-3" />
      <h3 class="text-xl font-bold text-neutral-900 dark:text-white maritime-font">
        {totalStars >= 6 ? 'Lab Complete!' : 'Scenarios Complete'}
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-2 max-w-md mx-auto">
        {#if totalStars >= 7}
          Outstanding seamanship. You made decisions that would keep your crew safe in the worst conditions the ocean can throw at you. {totalStars}/{MAX_STARS} stars earned.
        {:else if totalStars >= 6}
          Solid heavy weather decision-making. You understand the core tactics and when to apply them. {totalStars}/{MAX_STARS} stars earned. +100 XP
        {:else}
          You completed all three scenarios but scored {totalStars}/{MAX_STARS} stars. You need at least 6 stars to pass. Review the lessons -- every poor outcome has something to teach. Try again to earn your heavy weather endorsement.
        {/if}
      </p>

      <div class="mt-4 flex justify-center gap-4">
        {#each SCENARIOS as sc, i}
          <div class="text-center">
            <div class="text-xs text-neutral-500 dark:text-neutral-400 mb-1">{sc.name}</div>
            <div class="text-lg font-bold" style="color: {scenarioScores[i] === 3 ? '#22c55e' : scenarioScores[i] === 2 ? '#3b82f6' : scenarioScores[i] === 1 ? '#f59e0b' : '#ef4444'}">
              {#if scenarioScores[i] === 3}
                {'★★★'}
              {:else if scenarioScores[i] === 2}
                {'★★☆'}
              {:else if scenarioScores[i] === 1}
                {'★☆☆'}
              {:else}
                {'☆☆☆'}
              {/if}
            </div>
          </div>
        {/each}
      </div>

      {#if totalStars < 6}
        <button
          type="button"
          onclick={reset}
          class="mt-4 inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-lg bg-ocean-600 hover:bg-ocean-700 text-white transition-colors"
        >
          <RotateCcw class="w-4 h-4" />
          Try Again
        </button>
      {/if}
    </div>
  {/if}

  <ScenarioProgressBar
    scenarios={SCENARIOS}
    {currentScenarioIndex}
    {scenarioScores}
    {complete}
  />
</div>
