<script lang="ts">
  /**
   * Celestial Navigation Lab — coordinator.
   *
   * Owns phase state machine + GSAP body-pulse timeline. Visual sections
   * live in `./celestial-nav/`.
   */
  import { onMount } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    CheckCircle2,
    RotateCcw,
    Sparkles,
    Info,
    ChevronRight,
    Navigation
  } from '@lucide/svelte';
  import gsap from 'gsap';

  import type { Phase, PlotPoint } from './celestial-nav/types';
  import { EXERCISES } from './celestial-nav/types';
  import {
    checkValue,
    computeCorrectHa,
    computeCorrectHo,
    computeCorrectLatitude,
    computeCorrectLha,
    interceptTarget,
    azimuthTarget,
    makeStarPositions
  } from './celestial-nav/calculations';

  import SextantView from './celestial-nav/SextantView.svelte';
  import Worksheet from './celestial-nav/Worksheet.svelte';
  import PlottingChart from './celestial-nav/PlottingChart.svelte';
  import ProgressTracker from './celestial-nav/ProgressTracker.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  // State
  let currentExerciseIdx = $state(0);
  let completedExercises = $state<Set<number>>(new Set());
  let labComplete = $state(false);

  let phase = $state<Phase>('sight');
  let sextantAlt = $state(30.0);
  let dragging = $state(false);
  let sightLocked = $state(false);

  let currentStarIdx = $state(0);
  let star1Hs = $state(0);

  let wsHa = $state('');
  let wsHo = $state('');
  let wsLha = $state('');
  let wsIntercept = $state('');
  let wsAzimuth = $state('');
  let wsLatitude = $state('');

  let haCorrect = $state(false);
  let hoCorrect = $state(false);
  let lhaCorrect = $state(false);
  let interceptCorrect = $state(false);
  let azimuthCorrect = $state(false);
  let latitudeCorrect = $state(false);

  let plotPoints = $state<PlotPoint[]>([]);
  let fixPlotted = $state(false);
  let star2WorksheetDone = $state(false);

  // Refs (bound from child components)
  let svgEl: SVGSVGElement | undefined = $state();
  let plotSvgEl: SVGSVGElement | undefined = $state();
  let sunGlowEl: SVGCircleElement | undefined = $state();
  let bodyPulseTimeline: gsap.core.Timeline | undefined;

  const starPositions = makeStarPositions();
  const exercise = $derived(EXERCISES[currentExerciseIdx]);

  // Sight-reduction derivations
  const correctHa = $derived(
    computeCorrectHa({ exercise, currentStarIdx, sightLocked, sextantAlt })
  );
  const correctHo = $derived(
    computeCorrectHo({ exercise, currentStarIdx, sightLocked, sextantAlt }, correctHa)
  );
  const correctZenith = $derived(90 - correctHo);
  const correctLatitude = $derived(computeCorrectLatitude(exercise, correctZenith));
  const correctLha = $derived(computeCorrectLha(exercise, currentStarIdx));

  const worksheetComplete = $derived.by(() => {
    const ex = exercise;
    if (ex.id === 1) return haCorrect && hoCorrect && latitudeCorrect;
    if (ex.id === 2) return haCorrect && hoCorrect && lhaCorrect && interceptCorrect && azimuthCorrect;
    if (ex.id === 3) {
      if (currentStarIdx === 0) return haCorrect && hoCorrect;
      return star2WorksheetDone && haCorrect && hoCorrect;
    }
    return false;
  });

  // Validators
  function validateHa() { haCorrect = checkValue(wsHa, correctHa, 0.15); }
  function validateHo() { hoCorrect = checkValue(wsHo, correctHo, 0.15); }
  function validateLatitude() { latitudeCorrect = checkValue(wsLatitude, correctLatitude, 0.3); }
  function validateLha() { lhaCorrect = checkValue(wsLha, correctLha, 0.5); }
  function validateIntercept() { interceptCorrect = checkValue(wsIntercept, interceptTarget(exercise, currentStarIdx), 1.0); }
  function validateAzimuth() { azimuthCorrect = checkValue(wsAzimuth, azimuthTarget(exercise, currentStarIdx), 3); }

  // Sight handlers
  function onSextantUp() { dragging = false; }

  function markSight() {
    if (sightLocked) return;
    const ex = exercise;
    const target = ex.id === 3 && currentStarIdx === 1 ? ex.star2!.trueHs : ex.trueHs;
    if (Math.abs(sextantAlt - target) > 2.0) return;
    sightLocked = true;
    phase = 'worksheet';
  }

  // Plotting
  function onPlotClick(e: MouseEvent) {
    if (!plotSvgEl || fixPlotted) return;
    const rect = plotSvgEl.getBoundingClientRect();
    const x = ((e.clientX - rect.left) / rect.width) * 300;
    const y = ((e.clientY - rect.top) / rect.height) * 300;
    plotPoints = [...plotPoints, { x, y }];
    if (exercise.id === 2 && plotPoints.length >= 2) fixPlotted = true;
    if (exercise.id === 3 && plotPoints.length >= 4) fixPlotted = true;
  }

  // Phase progression
  function advancePhase() {
    const ex = exercise;
    if (phase === 'worksheet') {
      if (ex.id === 1) {
        phase = 'done';
        completeExercise();
      } else if (ex.id === 2) {
        phase = 'plotting';
      } else if (ex.id === 3) {
        if (currentStarIdx === 0) {
          star1Hs = sextantAlt;
          star2WorksheetDone = false;
          currentStarIdx = 1;
          sightLocked = false;
          sextantAlt = 30.0;
          phase = 'sight';
          resetWorksheetInputs();
        } else {
          star2WorksheetDone = true;
          phase = 'plotting';
        }
      }
    } else if (phase === 'plotting') {
      phase = 'done';
      completeExercise();
    }
  }

  function completeExercise() {
    completedExercises = new Set([...completedExercises, exercise.id]);
    if (completedExercises.size >= 3 && !labComplete) {
      labComplete = true;
      onComplete?.(100);
    }
  }

  function nextExercise() {
    if (currentExerciseIdx < EXERCISES.length - 1) {
      currentExerciseIdx++;
      resetExerciseState();
    }
  }

  function resetExerciseState() {
    phase = 'sight';
    sextantAlt = 30.0;
    sightLocked = false;
    dragging = false;
    currentStarIdx = 0;
    star1Hs = 0;
    star2WorksheetDone = false;
    plotPoints = [];
    fixPlotted = false;
    resetWorksheetInputs();
  }

  function resetWorksheetInputs() {
    wsHa = '';
    wsHo = '';
    wsLha = '';
    wsIntercept = '';
    wsAzimuth = '';
    wsLatitude = '';
    haCorrect = false;
    hoCorrect = false;
    lhaCorrect = false;
    interceptCorrect = false;
    azimuthCorrect = false;
    latitudeCorrect = false;
  }

  function reset() {
    currentExerciseIdx = 0;
    completedExercises = new Set();
    labComplete = false;
    resetExerciseState();
  }

  function selectExercise(i: number) {
    const done = completedExercises.has(EXERCISES[i].id);
    if (done || i <= currentExerciseIdx) {
      currentExerciseIdx = i;
      if (!done) resetExerciseState();
    }
  }

  // GSAP body pulse — coordinator-owned
  function animateBody() {
    if (bodyPulseTimeline) bodyPulseTimeline.kill();
    if (!sunGlowEl) return;
    bodyPulseTimeline = gsap.timeline({ repeat: -1 });
    bodyPulseTimeline
      .to(sunGlowEl, {
        attr: { r: exercise.bodyType === 'sun' ? 28 : 8 },
        opacity: 0.3,
        duration: 1.5,
        ease: 'sine.inOut'
      })
      .to(sunGlowEl, {
        attr: { r: exercise.bodyType === 'sun' ? 22 : 5 },
        opacity: 0.6,
        duration: 1.5,
        ease: 'sine.inOut'
      });
  }

  onMount(() => {
    window.addEventListener('mouseup', onSextantUp);
    window.addEventListener('touchend', onSextantUp);
    requestAnimationFrame(() => animateBody());
    return () => {
      window.removeEventListener('mouseup', onSextantUp);
      window.removeEventListener('touchend', onSextantUp);
      if (bodyPulseTimeline) bodyPulseTimeline.kill();
    };
  });

  $effect(() => {
    void exercise;
    void sunGlowEl;
    if (sunGlowEl) requestAnimationFrame(() => animateBody());
  });
</script>

<div class="space-y-5">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Navigation class="w-6 h-6 text-ocean-500" />
        Celestial Navigation Lab
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Exercise {currentExerciseIdx + 1} of 3: {exercise.title}
      </p>
    </div>
    <div class="flex items-center gap-2">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {completedExercises.size} / 3 exercises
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

  <!-- Exercise description -->
  <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white/50 dark:bg-[#0c1425]/60 p-4" in:fade={{ duration: 200 }}>
    <div class="flex items-start gap-2">
      <Info class="w-4 h-4 text-ocean-400 mt-0.5 flex-shrink-0" />
      <p class="text-sm text-neutral-600 dark:text-neutral-300">{exercise.description}</p>
    </div>
    {#if exercise.id === 3 && currentStarIdx === 1}
      <p class="text-xs text-ocean-400 mt-2 ml-6">Now sighting: {exercise.star2Name} (second star)</p>
    {/if}
  </div>

  {#if phase === 'sight'}
    <SextantView
      {exercise}
      {currentStarIdx}
      {sextantAlt}
      {dragging}
      {sightLocked}
      {starPositions}
      bind:svgEl
      bind:sunGlowEl
      onAltChange={(alt) => (sextantAlt = alt)}
      onDraggingChange={(d) => (dragging = d)}
      onMark={markSight}
    />
  {/if}

  {#if phase === 'worksheet' || phase === 'plotting' || phase === 'done'}
    <Worksheet
      {exercise}
      {phase}
      {currentStarIdx}
      {sextantAlt}
      {correctZenith}
      {worksheetComplete}
      {wsHa}
      {wsHo}
      {wsLha}
      {wsIntercept}
      {wsAzimuth}
      {wsLatitude}
      {haCorrect}
      {hoCorrect}
      {lhaCorrect}
      {interceptCorrect}
      {azimuthCorrect}
      {latitudeCorrect}
      onWsHaInput={(v) => { wsHa = v; validateHa(); }}
      onWsHoInput={(v) => { wsHo = v; validateHo(); }}
      onWsLhaInput={(v) => { wsLha = v; validateLha(); }}
      onWsInterceptInput={(v) => { wsIntercept = v; validateIntercept(); }}
      onWsAzimuthInput={(v) => { wsAzimuth = v; validateAzimuth(); }}
      onWsLatitudeInput={(v) => { wsLatitude = v; validateLatitude(); }}
      onAdvance={advancePhase}
    />
  {/if}

  {#if phase === 'plotting'}
    <PlottingChart
      {exercise}
      {plotPoints}
      {fixPlotted}
      bind:plotSvgEl
      {onPlotClick}
      onAdvance={advancePhase}
    />
  {/if}

  {#if phase === 'done'}
    <div
      class="rounded-2xl bg-gradient-to-br from-green-900/30 to-ocean-900/30 border border-green-700/40 p-5 text-center"
      in:fly={{ y: 8, duration: 400 }}
    >
      <CheckCircle2 class="w-8 h-8 mx-auto text-green-400 mb-2" />
      <h3 class="text-lg font-bold text-white maritime-font">
        {exercise.title} Complete!
      </h3>
      <p class="text-sm text-neutral-400 mt-1">
        {#if exercise.id === 1}
          You successfully determined your latitude using a noon sight. The sun's maximum altitude at local noon gives latitude directly without needing precise time.
        {:else if exercise.id === 2}
          You reduced a timed sun sight using the Marcq Saint-Hilaire intercept method and plotted your Line of Position.
        {:else}
          You fixed your position using two star sights. Where the LOPs cross is your celestial fix.
        {/if}
      </p>
      {#if currentExerciseIdx < EXERCISES.length - 1}
        <button
          type="button"
          onclick={nextExercise}
          class="mt-4 inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-lg bg-ocean-600 hover:bg-ocean-500 text-white transition-colors"
        >
          Next Exercise
          <ChevronRight class="w-4 h-4" />
        </button>
      {/if}
    </div>
  {/if}

  {#if labComplete}
    <div
      class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
      in:fly={{ y: 8, duration: 400 }}
    >
      <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
        Celestial Navigation Lab Complete!
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        You can now take sextant sights, reduce them to observed altitudes, and plot celestial fixes. +100 XP
      </p>
    </div>
  {/if}

  <ProgressTracker
    exercises={EXERCISES}
    {completedExercises}
    {currentExerciseIdx}
    onSelect={selectExercise}
  />

  {#if !labComplete && phase === 'sight'}
    <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
      <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
      <span>
        {#if exercise.id === 1}
          At local noon the sun crosses your meridian at its highest point. Measure this maximum altitude to find your latitude without needing a chronometer.
        {:else if exercise.id === 2}
          A timed sight requires knowing the exact GMT. Combined with GHA from the Nautical Almanac, you can calculate LHA and use sight reduction tables to find your Line of Position.
        {:else}
          A star fix uses two or more LOPs from different stars. The intersection of these lines gives your position. Stars have no semi-diameter, so the altitude correction is simpler.
        {/if}
      </span>
    </div>
  {/if}
</div>
