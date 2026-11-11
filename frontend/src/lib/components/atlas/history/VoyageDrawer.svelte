<!--
  VoyageDrawer — Detail panel for a selected famous voyage on the History Atlas.
  Displays vessel info, quick stats, route timeline with waypoints, and codex link.
-->
<script lang="ts">
  import type { FamousVoyageDto, VoyageWaypointDto } from '$lib/types/atlas';
  import {
    formatDistance,
    formatDuration,
    formatCrew,
    waypointKindLabel,
    waypointKindColor
  } from './voyageFormatUtils';
  import { fly, fade } from 'svelte/transition';
  import {
    Ship,
    Compass,
    Anchor,
    X,
    BookOpen,
    Navigation,
    Clock,
    Users
  } from '@lucide/svelte';

  interface EraDefinition {
    name: string;
    color: string;
    colorDim: string;
    fillColor: string;
  }

  interface Props {
    voyage: FamousVoyageDto;
    era: EraDefinition;
    onClose: () => void;
    onWaypointClick: (waypoint: VoyageWaypointDto) => void;
  }

  let { voyage, era, onClose, onWaypointClick }: Props = $props();

  function formatYear(year: number): string {
    return year < 0 ? `${Math.abs(year)} BC` : `${year} AD`;
  }
</script>

<div
  class="absolute top-4 right-4 z-20 w-96 max-w-[calc(100vw-2rem)] max-h-[calc(100dvh-12rem)] rounded-2xl bg-ocean-950/95 border border-ocean-700/60 shadow-2xl backdrop-blur-xl text-white overflow-hidden flex flex-col"
  in:fly={{ x: 24, duration: 350, delay: 50 }}
  out:fade={{ duration: 200 }}
>
  <!-- Era color accent bar -->
  <div
    class="h-1 flex-shrink-0"
    style="background: linear-gradient(90deg, {era.color}, {era.fillColor});"
  ></div>

  <div class="p-5 overflow-y-auto min-h-0">
    <!-- ── Header ────────────────────────────────────────────────── -->
    <div class="flex items-start justify-between gap-2 mb-3">
      <div class="flex-1 min-w-0">
        <div class="flex items-center gap-2 mb-1.5">
          <Ship class="w-5 h-5 flex-shrink-0" style="color: {era.fillColor};" />
          <h3 class="font-bold text-lg maritime-font leading-tight">{voyage.title}</h3>
        </div>
        <div class="flex flex-wrap items-center gap-2">
          <span
            class="inline-flex items-center px-2 py-0.5 rounded-full text-[10px] font-semibold uppercase tracking-wider"
            style="background: {era.colorDim}; color: {era.fillColor}; border: 1px solid {era.color}40;"
          >
            {era.name}
          </span>
          <span class="text-xs text-ocean-400">
            {formatYear(voyage.startYear)} &ndash; {formatYear(voyage.endYear)}
          </span>
        </div>
      </div>
      <button type="button"
        onclick={onClose}
        class="p-1.5 rounded-lg hover:bg-ocean-800 transition-colors text-ocean-400 hover:text-white"
        aria-label="Close voyage details"
      >
        <X class="w-4 h-4" />
      </button>
    </div>

    <!-- ── Navigator and vessel ──────────────────────────────────── -->
    <div class="flex flex-col gap-1.5 mb-4 text-sm">
      <div class="flex items-center gap-2 text-ocean-200">
        <Compass class="w-3.5 h-3.5 text-ocean-400 flex-shrink-0" />
        <span class="font-medium text-white">{voyage.personName}</span>
      </div>
      <div class="flex items-center gap-2 text-ocean-200">
        <Anchor class="w-3.5 h-3.5 text-ocean-400 flex-shrink-0" />
        <span>{voyage.vesselName}</span>
      </div>
    </div>

    <!-- ── Quick stats row (2x2 grid) ────────────────────────────── -->
    <div class="grid grid-cols-2 gap-2 mb-4">
      <div class="flex items-center gap-2 rounded-lg bg-ocean-900/50 border border-ocean-800/40 px-3 py-2">
        <Navigation class="w-3.5 h-3.5 text-ocean-400 flex-shrink-0" />
        <div class="min-w-0">
          <div class="text-[10px] text-ocean-500 uppercase tracking-wider">Distance</div>
          <div class="text-xs text-white font-medium truncate">{formatDistance(voyage.distanceNauticalMiles)}</div>
        </div>
      </div>
      <div class="flex items-center gap-2 rounded-lg bg-ocean-900/50 border border-ocean-800/40 px-3 py-2">
        <Clock class="w-3.5 h-3.5 text-ocean-400 flex-shrink-0" />
        <div class="min-w-0">
          <div class="text-[10px] text-ocean-500 uppercase tracking-wider">Duration</div>
          <div class="text-xs text-white font-medium truncate">{formatDuration(voyage.startYear, voyage.endYear)}</div>
        </div>
      </div>
      <div class="flex items-center gap-2 rounded-lg bg-ocean-900/50 border border-ocean-800/40 px-3 py-2">
        <Users class="w-3.5 h-3.5 text-ocean-400 flex-shrink-0" />
        <div class="min-w-0">
          <div class="text-[10px] text-ocean-500 uppercase tracking-wider">Crew</div>
          <div class="text-xs text-white font-medium truncate">{formatCrew(voyage.crewSize)}</div>
        </div>
      </div>
      <div class="flex items-center gap-2 rounded-lg bg-ocean-900/50 border border-ocean-800/40 px-3 py-2">
        <Ship class="w-3.5 h-3.5 text-ocean-400 flex-shrink-0" />
        <div class="min-w-0">
          <div class="text-[10px] text-ocean-500 uppercase tracking-wider">Vessel</div>
          <div class="text-xs text-white font-medium truncate">{voyage.vesselType ?? '\u2014'}</div>
        </div>
      </div>
    </div>

    <!-- ── Vessel description (if present) ────────────────────────── -->
    {#if voyage.vesselDescription}
      <div class="rounded-lg bg-ocean-900/30 border border-ocean-800/30 px-3 py-2 mb-4">
        <p class="text-xs text-ocean-300 italic leading-relaxed">{voyage.vesselDescription}</p>
      </div>
    {/if}

    <!-- ── Summary ────────────────────────────────────────────────── -->
    <p class="text-sm text-ocean-200 leading-relaxed mb-4">
      {voyage.summary}
    </p>

    <!-- ── Route Timeline ─────────────────────────────────────────── -->
    {#if voyage.waypoints && voyage.waypoints.length > 0}
      <div class="mb-4">
        <div class="text-[10px] uppercase tracking-wider text-ocean-500 font-medium mb-2">
          Route Timeline
        </div>
        <div class="space-y-0">
          {#each voyage.waypoints as wp, i (wp.id)}
            <button
              type="button"
              onclick={() => onWaypointClick(wp)}
              class="flex items-start gap-3 w-full text-left py-2 px-2 -mx-2 rounded-lg hover:bg-ocean-800/50 transition-colors"
            >
              <!-- Timeline dot + line -->
              <div class="flex flex-col items-center flex-shrink-0 pt-1">
                <div
                  class="w-3 h-3 rounded-full border-2 border-ocean-800"
                  style="background: {waypointKindColor(wp.kind)};"
                ></div>
                {#if i < voyage.waypoints.length - 1}
                  <div class="w-px h-full bg-ocean-700/50 mt-1" style="min-height: 16px;"></div>
                {/if}
              </div>
              <!-- Content -->
              <div class="flex-1 min-w-0 pb-2">
                <div class="text-sm font-medium text-white">{wp.name}</div>
                <div class="text-[10px] mt-0.5" style="color: {waypointKindColor(wp.kind)};">
                  {waypointKindLabel(wp.kind)}
                </div>
                {#if wp.eventDescription}
                  <div class="text-xs text-ocean-300 mt-0.5">{wp.eventDescription}</div>
                {/if}
              </div>
              <!-- Date gutter -->
              {#if wp.eventDate}
                <div class="text-[10px] text-ocean-500 flex-shrink-0 pt-0.5 tabular-nums">
                  {wp.eventDate}
                </div>
              {/if}
            </button>
          {/each}
        </div>
      </div>
    {/if}

    <!-- ── Codex link ─────────────────────────────────────────────── -->
    {#if voyage.linkedCodexEntrySlug}
      <a
        href={`/app/atlas/entry/${voyage.linkedCodexEntrySlug}`}
        class="inline-flex items-center gap-1.5 text-sm font-medium transition-colors hover:underline"
        style="color: {era.fillColor};"
      >
        <BookOpen class="w-3.5 h-3.5" />
        Read the full story
      </a>
    {/if}
  </div>
</div>
