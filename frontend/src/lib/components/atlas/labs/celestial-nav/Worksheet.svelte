<script lang="ts">
  import { fly } from 'svelte/transition';
  import { CheckCircle2, ChevronRight, Target } from '@lucide/svelte';
  import type { Exercise, Phase } from './types';
  import { formatAlt, formatDeg } from './calculations';

  interface Props {
    exercise: Exercise;
    phase: Phase;
    currentStarIdx: number;
    sextantAlt: number;
    correctZenith: number;
    worksheetComplete: boolean;
    wsHa: string;
    wsHo: string;
    wsLha: string;
    wsIntercept: string;
    wsAzimuth: string;
    wsLatitude: string;
    haCorrect: boolean;
    hoCorrect: boolean;
    lhaCorrect: boolean;
    interceptCorrect: boolean;
    azimuthCorrect: boolean;
    latitudeCorrect: boolean;
    onWsHaInput: (v: string) => void;
    onWsHoInput: (v: string) => void;
    onWsLhaInput: (v: string) => void;
    onWsInterceptInput: (v: string) => void;
    onWsAzimuthInput: (v: string) => void;
    onWsLatitudeInput: (v: string) => void;
    onAdvance: () => void;
  }

  let {
    exercise,
    phase,
    currentStarIdx,
    sextantAlt,
    correctZenith,
    worksheetComplete,
    wsHa,
    wsHo,
    wsLha,
    wsIntercept,
    wsAzimuth,
    wsLatitude,
    haCorrect,
    hoCorrect,
    lhaCorrect,
    interceptCorrect,
    azimuthCorrect,
    latitudeCorrect,
    onWsHaInput,
    onWsHoInput,
    onWsLhaInput,
    onWsInterceptInput,
    onWsAzimuthInput,
    onWsLatitudeInput,
    onAdvance
  }: Props = $props();
</script>

<div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-[#0c1425]/80 p-5" in:fly={{ y: 10, duration: 300 }}>
  <h3 class="text-base font-bold text-neutral-900 dark:text-white maritime-font mb-4 flex items-center gap-2">
    <Target class="w-4 h-4 text-ocean-400" />
    Sight Reduction Worksheet
    {#if exercise.id === 3}
      <span class="text-xs text-ocean-400 ml-2">({currentStarIdx === 0 && phase === 'worksheet' ? exercise.starName : (phase !== 'worksheet' ? 'Complete' : exercise.star2Name)})</span>
    {/if}
  </h3>

  <div class="space-y-3">
    <div class="flex items-center gap-3 flex-wrap">
      <div class="flex items-center gap-2 min-w-[200px]">
        <CheckCircle2 class="w-4 h-4 text-green-500" />
        <span class="text-sm text-neutral-600 dark:text-neutral-400">Hs (sextant altitude):</span>
        <span class="text-sm font-mono font-bold text-white">{formatAlt(sextantAlt)}</span>
      </div>
      <span class="text-xs text-neutral-500 italic">Read directly from the sextant</span>
    </div>

    <div class="flex items-center gap-3 flex-wrap">
      <div class="flex items-center gap-2 min-w-[200px]">
        <CheckCircle2 class="w-4 h-4 text-green-500" />
        <span class="text-sm text-neutral-600 dark:text-neutral-400">Index Correction (IC):</span>
        <span class="text-sm font-mono font-bold text-white">{exercise.id === 3 && currentStarIdx === 1 ? '+' + exercise.star2!.ic : (exercise.ic >= 0 ? '+' : '') + exercise.ic}'</span>
      </div>
      <span class="text-xs text-neutral-500 italic">Corrects for sextant mechanical error</span>
    </div>

    <div class="flex items-center gap-3 flex-wrap">
      <div class="flex items-center gap-2 min-w-[200px]">
        <CheckCircle2 class="w-4 h-4 text-green-500" />
        <span class="text-sm text-neutral-600 dark:text-neutral-400">Dip (height of eye 3m):</span>
        <span class="text-sm font-mono font-bold text-white">{exercise.dip}'</span>
      </div>
      <span class="text-xs text-neutral-500 italic">Dip = -1.76 x sqrt(height in meters)</span>
    </div>

    <div class="flex items-center gap-3 flex-wrap">
      <div class="flex items-center gap-2 min-w-[200px]">
        {#if haCorrect}
          <CheckCircle2 class="w-4 h-4 text-green-500" />
        {:else}
          <div class="w-4 h-4 rounded-full border-2 border-neutral-400"></div>
        {/if}
        <span class="text-sm text-neutral-600 dark:text-neutral-400">Ha (apparent altitude):</span>
        <input
          type="number"
          step="0.01"
          placeholder="Hs + IC + Dip"
          value={wsHa}
          oninput={(e) => onWsHaInput((e.target as HTMLInputElement).value)}
          disabled={haCorrect}
          class="w-24 px-2 py-1 text-sm font-mono rounded border {haCorrect ? 'border-green-500 bg-green-500/10 text-green-400' : 'border-neutral-600 bg-neutral-900 text-white'} focus:outline-none focus:ring-1 focus:ring-ocean-500"
        />
        <span class="text-xs text-neutral-500">°</span>
      </div>
      <span class="text-xs text-neutral-500 italic">Ha = Hs + IC/60 + Dip/60</span>
    </div>

    <div class="flex items-center gap-3 flex-wrap">
      <div class="flex items-center gap-2 min-w-[200px]">
        <CheckCircle2 class="w-4 h-4 text-green-500" />
        <span class="text-sm text-neutral-600 dark:text-neutral-400">Alt. Correction:</span>
        <span class="text-sm font-mono font-bold text-white">{exercise.id === 3 && currentStarIdx === 1 ? exercise.star2!.altCorr : exercise.altCorr}'</span>
      </div>
      <span class="text-xs text-neutral-500 italic">
        {exercise.bodyType === 'sun' ? 'Sun lower limb: +16\' semi-diameter + refraction' : 'Star: refraction only (no semi-diameter)'}
      </span>
    </div>

    <div class="flex items-center gap-3 flex-wrap">
      <div class="flex items-center gap-2 min-w-[200px]">
        {#if hoCorrect}
          <CheckCircle2 class="w-4 h-4 text-green-500" />
        {:else}
          <div class="w-4 h-4 rounded-full border-2 border-neutral-400"></div>
        {/if}
        <span class="text-sm text-neutral-600 dark:text-neutral-400">Ho (observed altitude):</span>
        <input
          type="number"
          step="0.01"
          placeholder="Ha + corr"
          value={wsHo}
          oninput={(e) => onWsHoInput((e.target as HTMLInputElement).value)}
          disabled={hoCorrect}
          class="w-24 px-2 py-1 text-sm font-mono rounded border {hoCorrect ? 'border-green-500 bg-green-500/10 text-green-400' : 'border-neutral-600 bg-neutral-900 text-white'} focus:outline-none focus:ring-1 focus:ring-ocean-500"
        />
        <span class="text-xs text-neutral-500">°</span>
      </div>
      <span class="text-xs text-neutral-500 italic">Ho = Ha + correction/60</span>
    </div>

    {#if exercise.id === 1}
      <div class="border-t border-neutral-700 pt-3 mt-3">
        <p class="text-xs text-ocean-400 mb-2 font-medium">Noon Sight Latitude Calculation</p>
        <div class="flex items-center gap-3 flex-wrap mb-2">
          <div class="flex items-center gap-2">
            <CheckCircle2 class="w-4 h-4 text-green-500" />
            <span class="text-sm text-neutral-400">Zenith Distance (90° - Ho):</span>
            <span class="text-sm font-mono text-white">{correctZenith.toFixed(2)}°</span>
          </div>
        </div>
        <div class="flex items-center gap-3 flex-wrap mb-2">
          <div class="flex items-center gap-2">
            <CheckCircle2 class="w-4 h-4 text-green-500" />
            <span class="text-sm text-neutral-400">Sun Declination:</span>
            <span class="text-sm font-mono text-white">{formatDeg(exercise.declination)}</span>
          </div>
        </div>
        <div class="flex items-center gap-3 flex-wrap">
          <div class="flex items-center gap-2 min-w-[200px]">
            {#if latitudeCorrect}
              <CheckCircle2 class="w-4 h-4 text-green-500" />
            {:else}
              <div class="w-4 h-4 rounded-full border-2 border-neutral-400"></div>
            {/if}
            <span class="text-sm text-neutral-400">Your Latitude:</span>
            <input
              type="number"
              step="0.01"
              placeholder="Dec + ZD"
              value={wsLatitude}
              oninput={(e) => onWsLatitudeInput((e.target as HTMLInputElement).value)}
              disabled={latitudeCorrect}
              class="w-24 px-2 py-1 text-sm font-mono rounded border {latitudeCorrect ? 'border-green-500 bg-green-500/10 text-green-400' : 'border-neutral-600 bg-neutral-900 text-white'} focus:outline-none focus:ring-1 focus:ring-ocean-500"
            />
            <span class="text-xs text-neutral-500">° N</span>
          </div>
          <span class="text-xs text-neutral-500 italic">Lat = Declination + Zenith Distance (sun south of you)</span>
        </div>
      </div>
    {/if}

    {#if exercise.id >= 2}
      <div class="border-t border-neutral-700 pt-3 mt-3">
        <p class="text-xs text-ocean-400 mb-2 font-medium">Sight Reduction (Intercept Method)</p>

        <div class="flex items-center gap-3 flex-wrap mb-2">
          <div class="flex items-center gap-2">
            <CheckCircle2 class="w-4 h-4 text-green-500" />
            <span class="text-sm text-neutral-400">Declination:</span>
            <span class="text-sm font-mono text-white">{formatDeg(exercise.id === 3 && currentStarIdx === 1 ? exercise.star2!.declination : exercise.declination)}</span>
          </div>
        </div>

        <div class="flex items-center gap-3 flex-wrap mb-2">
          <div class="flex items-center gap-2">
            <CheckCircle2 class="w-4 h-4 text-green-500" />
            <span class="text-sm text-neutral-400">GHA:</span>
            <span class="text-sm font-mono text-white">{(exercise.id === 3 && currentStarIdx === 1 ? exercise.star2!.gha : exercise.gha)?.toFixed(2)}°</span>
          </div>
          <div class="flex items-center gap-2">
            <CheckCircle2 class="w-4 h-4 text-green-500" />
            <span class="text-sm text-neutral-400">Assumed Position:</span>
            <span class="text-sm font-mono text-white">{exercise.assumedLat}°N, {exercise.assumedLon}°W</span>
          </div>
        </div>

        <div class="flex items-center gap-3 flex-wrap mb-2">
          <div class="flex items-center gap-2 min-w-[200px]">
            {#if lhaCorrect}
              <CheckCircle2 class="w-4 h-4 text-green-500" />
            {:else}
              <div class="w-4 h-4 rounded-full border-2 border-neutral-400"></div>
            {/if}
            <span class="text-sm text-neutral-400">LHA:</span>
            <input
              type="number"
              step="0.1"
              placeholder="GHA - Lon"
              value={wsLha}
              oninput={(e) => onWsLhaInput((e.target as HTMLInputElement).value)}
              disabled={lhaCorrect}
              class="w-24 px-2 py-1 text-sm font-mono rounded border {lhaCorrect ? 'border-green-500 bg-green-500/10 text-green-400' : 'border-neutral-600 bg-neutral-900 text-white'} focus:outline-none focus:ring-1 focus:ring-ocean-500"
            />
            <span class="text-xs text-neutral-500">°</span>
          </div>
          <span class="text-xs text-neutral-500 italic">LHA = GHA - Longitude (West)</span>
        </div>

        <div class="flex items-center gap-3 flex-wrap mb-2">
          <div class="flex items-center gap-2 min-w-[200px]">
            {#if interceptCorrect}
              <CheckCircle2 class="w-4 h-4 text-green-500" />
            {:else}
              <div class="w-4 h-4 rounded-full border-2 border-neutral-400"></div>
            {/if}
            <span class="text-sm text-neutral-400">Intercept:</span>
            <input
              type="number"
              step="0.1"
              placeholder="nm"
              value={wsIntercept}
              oninput={(e) => onWsInterceptInput((e.target as HTMLInputElement).value)}
              disabled={interceptCorrect}
              class="w-24 px-2 py-1 text-sm font-mono rounded border {interceptCorrect ? 'border-green-500 bg-green-500/10 text-green-400' : 'border-neutral-600 bg-neutral-900 text-white'} focus:outline-none focus:ring-1 focus:ring-ocean-500"
            />
            <span class="text-xs text-neutral-500">nm</span>
          </div>
          <span class="text-xs text-neutral-500 italic">Intercept = Ho - Hc (from tables, given: {exercise.id === 3 && currentStarIdx === 1 ? exercise.star2!.intercept : exercise.intercept} nm)</span>
        </div>

        <div class="flex items-center gap-3 flex-wrap">
          <div class="flex items-center gap-2 min-w-[200px]">
            {#if azimuthCorrect}
              <CheckCircle2 class="w-4 h-4 text-green-500" />
            {:else}
              <div class="w-4 h-4 rounded-full border-2 border-neutral-400"></div>
            {/if}
            <span class="text-sm text-neutral-400">Azimuth (Zn):</span>
            <input
              type="number"
              step="1"
              placeholder="degrees"
              value={wsAzimuth}
              oninput={(e) => onWsAzimuthInput((e.target as HTMLInputElement).value)}
              disabled={azimuthCorrect}
              class="w-24 px-2 py-1 text-sm font-mono rounded border {azimuthCorrect ? 'border-green-500 bg-green-500/10 text-green-400' : 'border-neutral-600 bg-neutral-900 text-white'} focus:outline-none focus:ring-1 focus:ring-ocean-500"
            />
            <span class="text-xs text-neutral-500">°</span>
          </div>
          <span class="text-xs text-neutral-500 italic">From sight reduction tables (given: {exercise.id === 3 && currentStarIdx === 1 ? exercise.star2!.azimuth : exercise.azimuth}°)</span>
        </div>
      </div>
    {/if}

    {#if worksheetComplete && phase === 'worksheet'}
      <div class="pt-3 border-t border-neutral-700">
        <button
          type="button"
          onclick={onAdvance}
          class="inline-flex items-center gap-2 px-4 py-2 text-sm font-medium rounded-lg bg-ocean-600 hover:bg-ocean-500 text-white transition-colors"
        >
          {exercise.id === 1 ? 'Complete Exercise' : (exercise.id === 3 && currentStarIdx === 0 ? 'Sight Next Star' : 'Plot Position Line')}
          <ChevronRight class="w-4 h-4" />
        </button>
      </div>
    {/if}
  </div>
</div>
