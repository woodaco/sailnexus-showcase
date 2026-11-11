<script lang="ts">
  /**
   * Buoyage Recognition Lab
   *
   * Flash-card quiz on the IALA Maritime Buoyage System. An SVG buoy
   * is rendered with correct shape, colors, topmark, and animated light
   * characteristic. The user identifies the mark type. 20 correct in a
   * row completes the lab.
   */
  import { onMount, onDestroy } from 'svelte';
  import { fly } from 'svelte/transition';
  import {
    Anchor,
    CheckCircle2,
    RotateCcw,
    Sparkles,
    Info,
    Moon,
    Sun,
    XCircle
  } from '@lucide/svelte';
  import gsap from 'gsap';
  import type { MarkType } from './buoyage/types';
  import { getMarksForRegion, ANSWER_OPTIONS } from './buoyage/marks';
  import BuoyDisplay from './buoyage/BuoyDisplay.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  // State
  let region = $state<'A' | 'B'>('A');
  let nightMode = $state(false);
  let streak = $state(0);
  let bestStreak = $state(0);
  let totalAttempted = $state(0);
  let totalCorrect = $state(0);
  let complete = $state(false);
  let currentMarkIndex = $state(0);
  let answered = $state(false);
  let selectedAnswer = $state<MarkType | null>(null);
  let lightOpacity = $state(0);
  let showResult = $state(false);

  const marks = $derived(getMarksForRegion(region));
  const currentMark = $derived(marks[currentMarkIndex]);
  const isCorrect = $derived(selectedAnswer === currentMark.type);

  let lightTimeline: gsap.core.Timeline | null = null;
  let waveTimeline: gsap.core.Tween | null = null;
  let lightTarget = { opacity: 0 };

  const REQUIRED_STREAK = 20;

  function pickRandomMark() {
    let next: number;
    do {
      next = Math.floor(Math.random() * marks.length);
    } while (marks.length > 1 && next === currentMarkIndex);
    currentMarkIndex = next;
    answered = false;
    selectedAnswer = null;
    showResult = false;
    startLightAnimation();
  }

  function startLightAnimation() {
    if (lightTimeline) {
      lightTimeline.kill();
      lightTimeline = null;
    }
    lightTarget = { opacity: 0 };
    lightOpacity = 0;

    const mark = marks[currentMarkIndex];
    const code = mark.lightCode;
    if (!code.length) return;

    const tl = gsap.timeline({ repeat: -1 });
    let isOn = true;
    for (const duration of code) {
      tl.to(lightTarget, {
        opacity: isOn ? 1 : 0,
        duration: 0.01,
        onUpdate: () => {
          lightOpacity = lightTarget.opacity;
        }
      });
      tl.to(lightTarget, {
        opacity: isOn ? 1 : 0,
        duration: duration / 1000,
        onUpdate: () => {
          lightOpacity = lightTarget.opacity;
        }
      });
      isOn = !isOn;
    }
    lightTimeline = tl;
  }

  let waveOffset = $state(0);
  let waveTarget = { offset: 0 };

  function startWaveAnimation() {
    if (waveTimeline) waveTimeline.kill();
    waveTarget = { offset: 0 };
    waveTimeline = gsap.to(waveTarget, {
      offset: 100,
      duration: 4,
      repeat: -1,
      ease: 'none',
      onUpdate: () => {
        waveOffset = waveTarget.offset;
      }
    });
  }

  function selectAnswer(answer: MarkType) {
    if (answered) return;
    answered = true;
    selectedAnswer = answer;
    totalAttempted++;

    if (answer === currentMark.type) {
      totalCorrect++;
      streak++;
      if (streak > bestStreak) bestStreak = streak;
      if (streak >= REQUIRED_STREAK && !complete) {
        complete = true;
        onComplete?.(100);
      }
    } else {
      streak = 0;
    }
    showResult = true;
  }

  function nextMark() {
    pickRandomMark();
  }

  function reset() {
    streak = 0;
    bestStreak = 0;
    totalAttempted = 0;
    totalCorrect = 0;
    complete = false;
    pickRandomMark();
  }

  onMount(() => {
    pickRandomMark();
    startWaveAnimation();
  });

  onDestroy(() => {
    if (lightTimeline) lightTimeline.kill();
    if (waveTimeline) waveTimeline.kill();
  });

  const streakPercent = $derived(Math.min(100, (streak / REQUIRED_STREAK) * 100));
</script>

<div class="space-y-5">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Anchor class="w-6 h-6 text-ocean-500" />
        Buoyage Recognition Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Identify each IALA buoy or mark. Get {REQUIRED_STREAK} correct in a row to complete.
      </p>
    </div>
    <div class="flex items-center gap-2">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        Streak: {streak}/{REQUIRED_STREAK}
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

  <!-- Controls: Region + Mode -->
  <div class="flex items-center gap-4 flex-wrap">
    <div class="flex items-center gap-2">
      <span class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">IALA Region:</span>
      <div class="flex rounded-lg overflow-hidden border border-neutral-300 dark:border-neutral-700">
        <button
          type="button"
          onclick={() => { region = 'A'; pickRandomMark(); }}
          class="px-3 py-1 text-xs font-semibold transition-colors {region === 'A' ? 'bg-ocean-600 text-white' : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
        >A</button>
        <button
          type="button"
          onclick={() => { region = 'B'; pickRandomMark(); }}
          class="px-3 py-1 text-xs font-semibold transition-colors {region === 'B' ? 'bg-ocean-600 text-white' : 'bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700'}"
        >B</button>
      </div>
      <span class="text-xs text-neutral-400">{region === 'A' ? '(Europe, Africa, Asia, Oceania)' : '(Americas, Japan, Korea, Philippines)'}</span>
    </div>
    <div class="flex items-center gap-2">
      <span class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">Mode:</span>
      <button
        type="button"
        onclick={() => { nightMode = !nightMode; }}
        class="inline-flex items-center gap-1 px-3 py-1 text-xs rounded-lg border transition-colors {nightMode ? 'bg-neutral-900 border-ocean-700 text-ocean-400' : 'bg-neutral-100 dark:bg-neutral-800 border-neutral-300 dark:border-neutral-700 text-neutral-600 dark:text-neutral-400'}"
      >
        {#if nightMode}
          <Moon class="w-3 h-3" />
          Night
        {:else}
          <Sun class="w-3 h-3" />
          Day
        {/if}
      </button>
    </div>
  </div>

  <!-- Main content -->
  <div class="flex flex-col lg:flex-row gap-6 items-start">
    <!-- SVG Buoy Display -->
    <div class="relative flex-shrink-0">
      <BuoyDisplay
        {currentMark}
        {nightMode}
        {answered}
        {lightOpacity}
        {waveOffset}
        {totalCorrect}
        {totalAttempted}
      />
    </div>

    <!-- Right panel: answers + result -->
    <div class="flex-1 min-w-[280px] space-y-4">
      <!-- Question -->
      <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5">
        <h3 class="text-sm uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium mb-3">
          What type of mark is this?
        </h3>
        <div class="grid grid-cols-2 sm:grid-cols-3 gap-2">
          {#each ANSWER_OPTIONS as option}
            {@const isSelected = selectedAnswer === option.type}
            {@const isRight = answered && option.type === currentMark.type}
            {@const isWrong = answered && isSelected && !isCorrect}
            <button
              type="button"
              onclick={() => selectAnswer(option.type)}
              disabled={answered}
              class="px-3 py-2 text-xs font-semibold rounded-lg border-2 transition-all
                {isRight ? 'border-green-500 bg-green-500/20 text-green-400' : ''}
                {isWrong ? 'border-red-500 bg-red-500/20 text-red-400' : ''}
                {!isRight && !isWrong ? 'border-neutral-300 dark:border-neutral-700 text-neutral-700 dark:text-neutral-300' : ''}
                {!answered ? 'hover:border-ocean-500 hover:bg-ocean-500/10 cursor-pointer' : 'cursor-default'}
              "
            >
              {option.label}
            </button>
          {/each}
        </div>
      </div>

      <!-- Result feedback -->
      {#if showResult}
        <div
          class="rounded-2xl border-2 p-5 transition-all"
          style="border-color: {isCorrect ? '#16a34a' : '#dc2626'}; background: {isCorrect ? '#16a34a' : '#dc2626'}10;"
          in:fly={{ y: 8, duration: 300 }}
        >
          <div class="flex items-center gap-2 mb-2">
            {#if isCorrect}
              <CheckCircle2 class="w-5 h-5 text-green-500" />
              <h3 class="text-lg font-bold text-green-500 maritime-font">Correct!</h3>
            {:else}
              <XCircle class="w-5 h-5 text-red-500" />
              <h3 class="text-lg font-bold text-red-500 maritime-font">Incorrect</h3>
            {/if}
            <span class="ml-auto text-sm font-semibold text-neutral-500 dark:text-neutral-400">
              {currentMark.label}
            </span>
          </div>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 mb-2">
            {currentMark.description}
          </p>
          <div class="text-xs text-neutral-500 dark:text-neutral-500 space-y-1">
            <div><span class="font-semibold">Light:</span> {currentMark.lightPattern}</div>
            <div><span class="font-semibold">Tip:</span> {currentMark.memoryAid}</div>
          </div>
          <button
            type="button"
            onclick={nextMark}
            class="mt-3 px-4 py-2 text-sm font-semibold rounded-lg bg-ocean-600 text-white hover:bg-ocean-700 transition-colors"
          >
            Next Mark
          </button>
        </div>
      {/if}

      <!-- Streak progress bar -->
      <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
        <div class="flex items-center justify-between mb-2">
          <h4 class="text-xs uppercase tracking-wider text-neutral-500 dark:text-neutral-400 font-medium">
            Streak Progress
          </h4>
          <span class="text-sm font-bold {streak >= REQUIRED_STREAK ? 'text-green-500' : 'text-ocean-500'}">
            {streak}/{REQUIRED_STREAK}
          </span>
        </div>
        <div class="w-full h-3 bg-neutral-200 dark:bg-neutral-800 rounded-full overflow-hidden">
          <div
            class="h-full rounded-full transition-all duration-300 {streak >= REQUIRED_STREAK ? 'bg-green-500' : 'bg-ocean-500'}"
            style="width: {streakPercent}%"
          ></div>
        </div>
        <div class="flex items-center justify-between mt-2 text-xs text-neutral-500 dark:text-neutral-400">
          <span>Attempted: {totalAttempted}</span>
          <span>Correct: {totalCorrect}</span>
          <span>Best streak: {bestStreak}</span>
          <span>Accuracy: {totalAttempted > 0 ? Math.round((totalCorrect / totalAttempted) * 100) : 0}%</span>
        </div>
      </div>

      <!-- Region info -->
      <div class="text-xs text-neutral-500 dark:text-neutral-400 flex items-start gap-2 px-1">
        <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
        <span>
          {#if region === 'A'}
            IALA Region A: Red to port, green to starboard when entering from seaward. Used in Europe, Africa, most of Asia, and Oceania.
          {:else}
            IALA Region B: Red to starboard ("Red Right Returning"), green to port. Used in the Americas, Japan, Korea, and the Philippines.
          {/if}
        </span>
      </div>

      <!-- Completion state -->
      {#if complete}
        <div
          class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
          in:fly={{ y: 8, duration: 400 }}
        >
          <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
          <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
            Lab Complete!
          </h3>
          <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
            You identified {REQUIRED_STREAK} marks in a row. You know your buoyage! +100 XP
          </p>
        </div>
      {/if}

      <!-- Hint when starting -->
      {#if !showResult && totalAttempted === 0}
        <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2 px-1">
          <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
          <span>
            Study the buoy's shape, color bands, topmark, and flashing light pattern. Toggle night mode to practice identifying marks by their light characteristics alone.
          </span>
        </div>
      {/if}
    </div>
  </div>
</div>
