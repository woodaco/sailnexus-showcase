<script lang="ts">
  /**
   * Anchoring Lab — Interactive Anchoring Fundamentals
   *
   * Teaches anchoring through 4 progressive scenarios. The user selects
   * an anchor type, rode type, sets scope, deploys the anchor, and then
   * wind builds to test whether the setup holds. Pure SVG side-view
   * cross-section with GSAP animations for deployment, catenary, and
   * drag sequences.
   */
  import { onDestroy } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import { Anchor, Wind, CheckCircle2, RotateCcw, Sparkles, Info, AlertTriangle, ChevronRight } from '@lucide/svelte';
  import gsap from 'gsap';
  import type { AnchorType, DeployState, RodeType } from './anchoring/types';
  import { ANCHORS, SCENARIOS, BOW_ROLLER_HEIGHT } from './anchoring/data';
  import AnchorScene from './anchoring/AnchorScene.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  let scenarioIndex = $state(0);
  let selectedAnchor = $state<AnchorType>('danforth');
  let rodeType = $state<RodeType>('combo');
  let scope = $state(5);
  let deployState = $state<DeployState>('idle');
  let windCurrent = $state(0);
  let statusMessage = $state('Select your anchor and scope, then deploy.');
  let completedScenarios = $state<Set<number>>(new Set());
  let labComplete = $state(false);
  let showRatingTable = $state(false);
  let anchorY = $state(120);
  let boatX = $state(480);
  let tensionPct = $state(0);
  let anchorX = $state(100);
  let dragOffset = $state(0);

  const scenario = $derived(SCENARIOS[scenarioIndex]);
  const anchorInfo = $derived(ANCHORS.find(a => a.id === selectedAnchor)!);
  /** Scope is the ratio of rode length to total vertical distance (depth + bow height above water) */
  const rodeLength = $derived(scope * (scenario.depth + BOW_ROLLER_HEIGHT));
  const totalScenarios = SCENARIOS.length;
  let windTimeline: gsap.core.Timeline | null = null;

  function checkHolding(): boolean {
    const sc = scenario;
    const anchor = anchorInfo;
    const rating = anchor.ratings[sc.bottom];

    // Zero rating = absolute failure
    if (rating === 0) return false;

    // Scope must meet minimum
    if (scope < sc.minScope) return false;

    // In storm conditions (scenario 4), chain is strongly preferred for grass
    if (sc.id === 4 && rodeType === 'combo' && rating < 3) return false;

    // Must be in acceptable anchors list
    if (!sc.acceptableAnchors.includes(selectedAnchor)) return false;

    return true;
  }

  function deployAnchor() {
    if (deployState !== 'idle') return;
    deployState = 'deploying';
    statusMessage = 'Deploying anchor...';
    dragOffset = 0;

    // Reset positions
    anchorY = 120;
    anchorX = 100;

    const tl = gsap.timeline({
      onComplete: () => {
        deployState = 'deployed';
        statusMessage = 'Anchor on the bottom. Now set it with reverse thrust.';
      }
    });

    // Anchor drops from boat to bottom
    tl.to({ val: 120 }, {
      val: 310,
      duration: 1.2,
      ease: 'bounce.out',
      onUpdate: function () {
        anchorY = this.targets()[0].val;
      }
    });
  }

  function setAnchor() {
    if (deployState !== 'deployed') return;
    deployState = 'setting';
    statusMessage = 'Reversing at 1500rpm to set the anchor...';

    const holds = checkHolding();

    const tl = gsap.timeline({
      onComplete: () => {
        if (holds) {
          deployState = 'set';
          statusMessage = 'Anchor is set! Wind test beginning...';
          startWindTest();
        } else {
          deployState = 'dragging';
          statusMessage = 'Anchor is dragging! Wrong anchor/scope for these conditions.';
          animateDrag();
        }
      }
    });

    // Boat pulls back slightly (tightening rode)
    tl.to({ val: boatX }, {
      val: boatX + 20,
      duration: 1.0,
      ease: 'power2.inOut',
      onUpdate: function () {
        boatX = this.targets()[0].val;
      }
    });

    // Tension builds
    tl.to({ val: 0 }, {
      val: 60,
      duration: 0.8,
      ease: 'power1.in',
      onUpdate: function () {
        tensionPct = this.targets()[0].val;
      }
    }, '-=0.5');
  }

  function startWindTest() {
    const maxWind = scenario.windSpeed;
    windCurrent = 0;

    windTimeline = gsap.timeline({
      onComplete: () => {
        deployState = 'holding';
        statusMessage = 'Anchor held through maximum wind! Scenario complete.';
        completedScenarios = new Set([...completedScenarios, scenario.id]);
        if (completedScenarios.size >= totalScenarios && !labComplete) {
          labComplete = true;
          onComplete?.(100);
        }
      }
    });

    // Wind builds from 0 to max over 3 seconds
    windTimeline.to({ val: 0 }, {
      val: maxWind,
      duration: 3,
      ease: 'power1.in',
      onUpdate: function () {
        windCurrent = Math.round(this.targets()[0].val);
        tensionPct = Math.min(95, (windCurrent / maxWind) * 90);
      }
    });

    // Boat drifts back slightly with wind
    windTimeline.to({ val: boatX }, {
      val: boatX + 15,
      duration: 3,
      ease: 'power1.in',
      onUpdate: function () {
        boatX = this.targets()[0].val;
      }
    }, '<');
  }

  function animateDrag() {
    const tl = gsap.timeline({
      onComplete: () => {
        deployState = 'failed';
        statusMessage = 'Anchor failed to hold. Try a different anchor, scope, or rode type.';
      }
    });

    // Anchor skips along bottom
    tl.to({ val: 0 }, {
      val: 80,
      duration: 2,
      ease: 'steps(6)',
      onUpdate: function () {
        dragOffset = this.targets()[0].val;
        anchorX = 100 + dragOffset;
      }
    });

    tl.to({ val: boatX }, {
      val: boatX + 60,
      duration: 2,
      ease: 'power1.in',
      onUpdate: function () {
        boatX = this.targets()[0].val;
      }
    }, '<');
  }

  function resetScenario() {
    windTimeline?.kill();
    windTimeline = null;
    deployState = 'idle';
    windCurrent = 0;
    tensionPct = 0;
    boatX = 480;
    anchorY = 120;
    anchorX = 100;
    dragOffset = 0;
    statusMessage = 'Select your anchor and scope, then deploy.';
  }

  function resetLab() {
    resetScenario();
    scenarioIndex = 0;
    selectedAnchor = 'danforth';
    rodeType = 'combo';
    scope = 5;
    completedScenarios = new Set();
    labComplete = false;
    showRatingTable = false;
  }

  function nextScenario() {
    if (scenarioIndex < SCENARIOS.length - 1) {
      resetScenario();
      scenarioIndex++;
      scope = SCENARIOS[scenarioIndex].minScope;
    }
  }

  function selectScenario(idx: number) {
    resetScenario();
    scenarioIndex = idx;
    scope = SCENARIOS[idx].minScope;
  }

  function starDisplay(rating: number): string {
    return '\u2605'.repeat(rating) + '\u2606'.repeat(5 - rating);
  }

  onDestroy(() => {
    windTimeline?.kill();
  });
</script>

<div class="space-y-5">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Anchor class="w-6 h-6 text-ocean-500" />
        Anchoring Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Master anchoring fundamentals across 4 progressively challenging scenarios.
      </p>
    </div>
    <div class="flex items-center gap-3">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {completedScenarios.size} / {totalScenarios} scenarios
      </span>
      <button
        type="button"
        onclick={resetLab}
        class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
      >
        <RotateCcw class="w-3 h-3" />
        Reset
      </button>
    </div>
  </div>

  <!-- Scenario tabs -->
  <div class="flex gap-2 flex-wrap">
    {#each SCENARIOS as sc, i}
      {@const done = completedScenarios.has(sc.id)}
      <button
        type="button"
        onclick={() => selectScenario(i)}
        class="inline-flex items-center gap-1.5 px-3 py-1.5 text-xs rounded-lg border transition-colors
          {scenarioIndex === i
            ? 'border-ocean-500 bg-ocean-500/10 text-ocean-400 font-semibold'
            : done
              ? 'border-green-600/40 bg-green-900/20 text-green-400'
              : 'border-neutral-700 bg-neutral-800/50 text-neutral-400 hover:border-neutral-600'}"
      >
        {#if done}
          <CheckCircle2 class="w-3 h-3 text-green-400" />
        {/if}
        {sc.name}
      </button>
    {/each}
  </div>

  <!-- Scenario description -->
  <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4">
    <div class="flex items-start gap-2">
      <Info class="w-4 h-4 text-ocean-400 mt-0.5 flex-shrink-0" />
      <div>
        <span class="text-sm font-semibold text-neutral-200">Scenario {scenario.id}:</span>
        <span class="text-sm text-neutral-400 ml-1">{scenario.description}</span>
      </div>
    </div>
  </div>

  <!-- SVG Scene -->
  <AnchorScene
    {scenario}
    {deployState}
    {selectedAnchor}
    {rodeType}
    {scope}
    {anchorY}
    {anchorX}
    {boatX}
    {windCurrent}
  />

  <!-- Controls -->
  <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
    <!-- Left column: Anchor selection + Rode -->
    <div class="space-y-4">
      <!-- Anchor selector -->
      <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4">
        <h4 class="text-xs uppercase tracking-wider text-neutral-400 font-medium mb-3">Anchor Type</h4>
        <div class="flex flex-wrap gap-2">
          {#each ANCHORS as anchor}
            {@const isSelected = selectedAnchor === anchor.id}
            <button
              type="button"
              onclick={() => { if (deployState === 'idle') selectedAnchor = anchor.id; }}
              disabled={deployState !== 'idle'}
              class="px-3 py-2 text-xs rounded-lg border transition-colors
                {isSelected
                  ? 'border-ocean-500 bg-ocean-500/20 text-ocean-300 font-semibold'
                  : 'border-neutral-700 bg-neutral-800/50 text-neutral-400 hover:border-neutral-500'}
                {deployState !== 'idle' ? 'opacity-50 cursor-not-allowed' : 'cursor-pointer'}"
            >
              {anchor.name}
            </button>
          {/each}
        </div>
        <p class="text-xs text-neutral-500 mt-2">{anchorInfo.description}</p>
      </div>

      <!-- Rode type -->
      <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4">
        <h4 class="text-xs uppercase tracking-wider text-neutral-400 font-medium mb-3">Rode Type</h4>
        <div class="flex gap-3">
          <label class="flex items-center gap-2 cursor-pointer {deployState !== 'idle' ? 'opacity-50' : ''}">
            <input
              type="radio"
              name="rode"
              value="chain"
              bind:group={rodeType}
              disabled={deployState !== 'idle'}
              class="accent-ocean-500"
            />
            <span class="text-sm text-neutral-300">All chain</span>
          </label>
          <label class="flex items-center gap-2 cursor-pointer {deployState !== 'idle' ? 'opacity-50' : ''}">
            <input
              type="radio"
              name="rode"
              value="combo"
              bind:group={rodeType}
              disabled={deployState !== 'idle'}
              class="accent-ocean-500"
            />
            <span class="text-sm text-neutral-300">Chain + rope</span>
          </label>
        </div>
        <p class="text-xs text-neutral-500 mt-2">
          {rodeType === 'chain'
            ? 'All-chain rode: maximum catenary, better holding angle, heavier.'
            : 'Chain leader + nylon rope: lighter, more stretch for shock absorption, less catenary.'}
        </p>
      </div>
    </div>

    <!-- Right column: Scope + Actions -->
    <div class="space-y-4">
      <!-- Scope slider -->
      <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4">
        <h4 class="text-xs uppercase tracking-wider text-neutral-400 font-medium mb-3">
          Scope Ratio
        </h4>
        <div class="flex items-center gap-4">
          <input
            type="range"
            min="3"
            max="10"
            step="1"
            bind:value={scope}
            disabled={deployState !== 'idle'}
            class="flex-1 h-2 appearance-none bg-neutral-700 rounded-full accent-ocean-500
              {deployState !== 'idle' ? 'opacity-50' : ''}"
          />
          <span class="text-lg font-bold text-ocean-400 w-12 text-center">{scope}:1</span>
        </div>
        <div class="flex justify-between text-xs text-neutral-500 mt-1">
          <span>3:1 (too short)</span>
          <span>10:1 (storm)</span>
        </div>
        <p class="text-xs text-neutral-500 mt-2">
          Depth: {scenario.depth}m + {BOW_ROLLER_HEIGHT}m freeboard = {(scenario.depth + BOW_ROLLER_HEIGHT).toFixed(1)}m | Rode length: {rodeLength.toFixed(0)}m
          {scope < scenario.minScope ? ' | Minimum recommended: ' + scenario.minScope + ':1' : ''}
        </p>
      </div>

      <!-- Action buttons -->
      <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4 space-y-3">
        <div class="flex gap-3">
          <button
            type="button"
            onclick={deployAnchor}
            disabled={deployState !== 'idle'}
            class="flex-1 px-4 py-2.5 text-sm font-semibold rounded-lg transition-colors
              {deployState === 'idle'
                ? 'bg-ocean-600 hover:bg-ocean-500 text-white'
                : 'bg-neutral-700 text-neutral-500 cursor-not-allowed'}"
          >
            Deploy Anchor
          </button>
          <button
            type="button"
            onclick={setAnchor}
            disabled={deployState !== 'deployed'}
            class="flex-1 px-4 py-2.5 text-sm font-semibold rounded-lg transition-colors
              {deployState === 'deployed'
                ? 'bg-amber-600 hover:bg-amber-500 text-white'
                : 'bg-neutral-700 text-neutral-500 cursor-not-allowed'}"
          >
            Set (Reverse Test)
          </button>
        </div>

        {#if deployState === 'failed' || deployState === 'dragging'}
          <button
            type="button"
            onclick={resetScenario}
            class="w-full px-4 py-2 text-sm font-semibold rounded-lg bg-red-700/40 hover:bg-red-700/60 text-red-300 border border-red-700/50 transition-colors"
          >
            Reset and Try Again
          </button>
        {/if}

        {#if deployState === 'holding' && !completedScenarios.has(SCENARIOS[SCENARIOS.length - 1].id)}
          <button
            type="button"
            onclick={nextScenario}
            class="w-full px-4 py-2 text-sm font-semibold rounded-lg bg-green-700/40 hover:bg-green-700/60 text-green-300 border border-green-700/50 transition-colors flex items-center justify-center gap-1"
          >
            Next Scenario <ChevronRight class="w-4 h-4" />
          </button>
        {/if}
      </div>
    </div>
  </div>

  <!-- Wind test & status bar -->
  <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4">
    <div class="flex items-center gap-4 flex-wrap">
      <div class="flex items-center gap-2 flex-shrink-0">
        <Wind class="w-4 h-4 text-amber-400" />
        <span class="text-sm text-neutral-300 font-medium">Wind test:</span>
      </div>
      <!-- Tension bar -->
      <div class="flex-1 min-w-[120px] h-3 bg-neutral-800 rounded-full overflow-hidden">
        <div
          class="h-full rounded-full transition-all duration-300
            {tensionPct > 80 ? 'bg-red-500' : tensionPct > 50 ? 'bg-amber-500' : 'bg-green-500'}"
          style="width: {tensionPct}%"
        ></div>
      </div>
      <span class="text-sm text-neutral-400 w-14 text-right">{windCurrent}kt</span>
      <!-- Status -->
      <div class="flex items-center gap-1.5">
        {#if deployState === 'holding'}
          <CheckCircle2 class="w-4 h-4 text-green-400" />
          <span class="text-sm text-green-400 font-medium">Holding!</span>
        {:else if deployState === 'dragging' || deployState === 'failed'}
          <AlertTriangle class="w-4 h-4 text-red-400" />
          <span class="text-sm text-red-400 font-medium">Dragging!</span>
        {:else}
          <span class="text-sm text-neutral-500">{statusMessage}</span>
        {/if}
      </div>
    </div>
  </div>

  <!-- Scenario checklist -->
  <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4">
    <div class="flex items-center justify-between mb-3">
      <h4 class="text-xs uppercase tracking-wider text-neutral-400 font-medium">Scenario Progress</h4>
      <button
        type="button"
        onclick={() => showRatingTable = !showRatingTable}
        class="text-xs text-ocean-400 hover:text-ocean-300 transition-colors"
      >
        {showRatingTable ? 'Hide' : 'Show'} Anchor Ratings
      </button>
    </div>
    <div class="grid grid-cols-2 sm:grid-cols-4 gap-2">
      {#each SCENARIOS as sc}
        {@const done = completedScenarios.has(sc.id)}
        <div class="flex items-center gap-2 px-3 py-2 rounded-lg {done ? 'bg-green-900/20' : 'bg-neutral-800/30'}">
          <div class="w-4 h-4 rounded-full border-2 flex items-center justify-center transition-colors
            {done ? 'border-green-500 bg-green-500' : 'border-neutral-600'}">
            {#if done}
              <CheckCircle2 class="w-3 h-3 text-white" />
            {/if}
          </div>
          <span class="text-xs {done ? 'text-green-400' : 'text-neutral-500'}">
            {sc.name}
          </span>
        </div>
      {/each}
    </div>
  </div>

  <!-- Anchor suitability rating table (collapsible) -->
  {#if showRatingTable}
    <div class="rounded-xl border border-neutral-700/60 bg-[#0f1a2e] p-4" in:fly={{ y: 8, duration: 300 }}>
      <h4 class="text-xs uppercase tracking-wider text-neutral-400 font-medium mb-3">Anchor Suitability by Bottom Type</h4>
      <div class="overflow-x-auto">
        <table class="w-full text-sm">
          <thead>
            <tr class="border-b border-neutral-700/60">
              <th class="text-left py-2 px-2 text-neutral-400 font-medium">Anchor</th>
              <th class="text-center py-2 px-2 text-neutral-400 font-medium">Sand</th>
              <th class="text-center py-2 px-2 text-neutral-400 font-medium">Mud</th>
              <th class="text-center py-2 px-2 text-neutral-400 font-medium">Rock</th>
              <th class="text-center py-2 px-2 text-neutral-400 font-medium">Grass</th>
            </tr>
          </thead>
          <tbody>
            {#each ANCHORS as anchor}
              <tr class="border-b border-neutral-800/40">
                <td class="py-2 px-2 text-neutral-300 font-medium">{anchor.name}</td>
                <td class="py-2 px-2 text-center text-amber-400 tracking-tight">{starDisplay(anchor.ratings.sand)}</td>
                <td class="py-2 px-2 text-center text-amber-400 tracking-tight">{starDisplay(anchor.ratings.mud)}</td>
                <td class="py-2 px-2 text-center text-amber-400 tracking-tight">{starDisplay(anchor.ratings.rock)}</td>
                <td class="py-2 px-2 text-center text-amber-400 tracking-tight">{starDisplay(anchor.ratings.grass)}</td>
              </tr>
            {/each}
          </tbody>
        </table>
      </div>
    </div>
  {/if}

  <!-- Completion state -->
  {#if labComplete}
    <div
      class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
      in:fly={{ y: 8, duration: 400 }}
    >
      <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
        Lab Complete!
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        You've mastered anchoring across all four conditions. +100 XP
      </p>
    </div>
  {/if}

  <!-- Hint for beginners -->
  {#if deployState === 'idle' && completedScenarios.size === 0}
    <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2" in:fade>
      <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
      <span>
        Choose an anchor suited to the bottom type, set adequate scope for the wind conditions,
        select your rode type, then deploy and set. The anchor must hold through the full wind build
        to complete each scenario.
      </span>
    </div>
  {/if}
</div>
