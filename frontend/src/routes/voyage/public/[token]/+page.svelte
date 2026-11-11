<script lang="ts">
  /**
   * Public, read-only voyage snapshot page. No auth required. The snapshot
   * was minted at a point in time by JourneySnapshotManager and is immutable
   * for the life of the token (90 days by default). Layout intentionally
   * mirrors the private Voyage tab so the share-read feels like stepping
   * into the owner's ship.
   */

  import { onMount } from 'svelte';
  import { fly, fade } from 'svelte/transition';
  import { Compass, Waves, MapPin, Anchor, Sailboat, Trophy, Flag, Calendar, Loader2, AlertTriangle, Circle } from '@lucide/svelte';
    import { lookupIcon } from '$lib/components/dashboard/journey/journeyIconLookup';
  import { page } from '$app/stores';
  import { apiService } from '$lib/services/apiService';
  import {
    JOURNEY_STAGE_DISPLAY,
    toJourneyStageCode,
    type VoyageSnapshotPayload,
    type JourneyStageCodeValue
  } from '$lib/types/journey';

  let payload = $state<VoyageSnapshotPayload | null>(null);
  let loading = $state(true);
  let error = $state<string | null>(null);

  const token = $derived($page.params.token ?? '');

  onMount(async () => {
    if (!token) {
      error = 'Missing snapshot token in URL';
      loading = false;
      return;
    }
    try {
      const resp = await apiService.getPublicVoyageSnapshot(token);
      if (resp.success && resp.data) {
        const data = resp.data;
        // Backend serializes the stage enum as a string ("Dreaming"); normalize
        // to the numeric code JOURNEY_STAGE_DISPLAY is keyed on, or the stage
        // icon + tagline fall back to the first entry for every viewer.
        data.currentStage = toJourneyStageCode(data.currentStage) as JourneyStageCodeValue;
        data.stages = (data.stages ?? []).map((s) => ({
          ...s,
          code: toJourneyStageCode(s.code) as JourneyStageCodeValue
        }));
        payload = data;
      } else {
        error = resp.message || 'Snapshot not found or expired';
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Unknown error';
    } finally {
      loading = false;
    }
  });

  const stage = $derived(
    payload
      ? (JOURNEY_STAGE_DISPLAY.find((s) => s.code === payload!.currentStage) ?? JOURNEY_STAGE_DISPLAY[0])
      : null
  );

  const StageIcon = $derived(stage ? lookupIcon(stage.icon, Compass) : Compass);

  const publishedDate = $derived(
    payload ? new Date(payload.publishedAt).toLocaleDateString(undefined, { month: 'long', day: 'numeric', year: 'numeric' }) : ''
  );

  const voyageStartDate = $derived(
    payload?.voyageStartedAt
      ? new Date(payload.voyageStartedAt).toLocaleDateString(undefined, { month: 'long', year: 'numeric' })
      : null
  );

  function iconFor(name: string): typeof Circle {
    return lookupIcon(name, Circle);
  }
</script>

<svelte:head>
  <title>Voyage Snapshot — SailNexus</title>
  <meta
    name="description"
    content="A sailboat-buying voyage captured at a point in time — stages crossed, boats tracked, ports visited."
  />
</svelte:head>

<div class="min-h-screen bg-gradient-to-br from-slate-950 via-ocean-950 to-slate-900">
  <div class="container-wide py-10">
    {#if loading}
      <div class="flex flex-col items-center py-24" in:fade={{ duration: 180 }}>
        <Loader2 class="w-10 h-10 text-ocean-400 animate-spin" />
        <p class="mt-6 text-ocean-200">Loading voyage…</p>
      </div>
    {:else if error}
      <div
        class="mx-auto max-w-lg rounded-2xl border border-red-500/40 bg-red-950/40 p-6 flex items-start gap-3"
        in:fly={{ y: 10 }}
      >
        <AlertTriangle class="w-5 h-5 text-red-400 shrink-0" />
        <div>
          <h1 class="text-lg font-bold text-red-200">Snapshot unavailable</h1>
          <p class="text-sm text-red-300/80 mt-1">{error}</p>
          <p class="text-[11px] text-red-300/60 mt-2">
            Snapshots expire after 90 days. Ask the owner for a fresh link.
          </p>
        </div>
      </div>
    {:else if payload}
      <div in:fly={{ y: 14, duration: 320 }} class="space-y-6">
        <!-- Hero -->
        <header class="text-center pt-6 pb-2">
          <div class="inline-flex items-center gap-2 px-3 py-1 rounded-full bg-ocean-500/15 border border-ocean-400/30 text-[10px] uppercase tracking-[0.2em] text-ocean-200 font-bold mb-4">
            <Flag class="w-3 h-3" />
            <span>Voyage snapshot</span>
          </div>
          <h1
            class="text-4xl md:text-6xl font-bold bg-gradient-to-r from-white via-ocean-100 to-aqua-200 bg-clip-text text-transparent mb-3"
            style="font-family: 'Cal Sans', Inter, sans-serif;"
          >
            {payload.displayName ?? 'Anonymous Captain'}'s voyage
          </h1>
          <p class="text-sm text-ocean-300/80">
            Published {publishedDate}
            {#if voyageStartDate}
              · voyage began {voyageStartDate}
            {/if}
          </p>

          {#if stage}
            <div class="inline-flex items-center gap-2 px-4 py-2 mt-5 rounded-full bg-ocean-500/20 border border-ocean-400/40">
              <StageIcon class="w-4 h-4 text-ocean-200" />
              <span class="text-sm font-bold text-white">{payload.currentStageName}</span>
              <span class="text-xs text-ocean-200/80">· {stage.tagline}</span>
            </div>
          {/if}
        </header>

        <!-- Stats grid -->
        <div class="grid grid-cols-2 md:grid-cols-4 gap-3 md:gap-4 max-w-4xl mx-auto">
          <div class="rounded-2xl border border-ocean-500/20 bg-slate-900/60 p-4 text-center">
            <Waves class="w-4 h-4 text-ocean-300 mx-auto mb-2" />
            <div class="text-2xl md:text-3xl font-bold text-white tabular-nums">
              {payload.totalNauticalMiles.toLocaleString()}
            </div>
            <div class="text-[10px] uppercase tracking-wider text-ocean-300/70 font-bold mt-1">Nautical miles</div>
          </div>
          <div class="rounded-2xl border border-ocean-500/20 bg-slate-900/60 p-4 text-center">
            <MapPin class="w-4 h-4 text-rose-300 mx-auto mb-2" />
            <div class="text-2xl md:text-3xl font-bold text-white tabular-nums">{payload.portsVisited}</div>
            <div class="text-[10px] uppercase tracking-wider text-rose-300/70 font-bold mt-1">Ports visited</div>
          </div>
          <div class="rounded-2xl border border-ocean-500/20 bg-slate-900/60 p-4 text-center">
            <Anchor class="w-4 h-4 text-emerald-300 mx-auto mb-2" />
            <div class="text-2xl md:text-3xl font-bold text-white tabular-nums">{payload.daysAtSea}</div>
            <div class="text-[10px] uppercase tracking-wider text-emerald-300/70 font-bold mt-1">Days at sea</div>
          </div>
          <div class="rounded-2xl border border-ocean-500/20 bg-slate-900/60 p-4 text-center">
            <Sailboat class="w-4 h-4 text-amber-300 mx-auto mb-2" />
            <div class="text-2xl md:text-3xl font-bold text-white tabular-nums">{payload.totalEvents}</div>
            <div class="text-[10px] uppercase tracking-wider text-amber-300/70 font-bold mt-1">Log entries</div>
          </div>
        </div>

        <!-- Story paragraph -->
        {#if payload.storyParagraph}
          <blockquote
            class="max-w-3xl mx-auto rounded-2xl border-l-4 border-aqua-400/70 bg-slate-900/50 p-6 italic text-ocean-100 leading-relaxed"
          >
            {payload.storyParagraph}
          </blockquote>
        {/if}

        <!-- Stage ladder -->
        {#if payload.stages.length > 0}
          <section class="max-w-4xl mx-auto">
            <h2 class="text-[11px] uppercase tracking-[0.2em] text-ocean-300/70 font-bold mb-3">
              Stages reached
            </h2>
            <div class="rounded-2xl border border-ocean-500/20 bg-slate-900/60 p-4 grid grid-cols-3 md:grid-cols-9 gap-2">
              {#each payload.stages as s}
                {@const def = JOURNEY_STAGE_DISPLAY.find((d) => d.code === s.code)}
                {@const Icon = def ? iconFor(def.icon) : Compass}
                <div
                  class="text-center p-2 rounded-lg {s.isReached
                    ? 'bg-ocean-500/20 text-white'
                    : 'bg-slate-800/40 text-slate-500 opacity-60'}"
                  title={s.description}
                >
                  <Icon class="w-4 h-4 mx-auto mb-1" />
                  <div class="text-[9px] font-semibold truncate">{s.name}</div>
                </div>
              {/each}
            </div>
          </section>
        {/if}

        <!-- Top boats -->
        {#if payload.topBoats.length > 0}
          <section class="max-w-4xl mx-auto">
            <h2 class="text-[11px] uppercase tracking-[0.2em] text-ocean-300/70 font-bold mb-3">
              Boats tracked
            </h2>
            <div class="grid grid-cols-1 md:grid-cols-2 gap-3">
              {#each payload.topBoats as b}
                <div class="rounded-xl border border-ocean-500/20 bg-slate-900/60 p-4">
                  <div class="flex items-center justify-between gap-3">
                    <div class="min-w-0 flex-1">
                      <div class="font-bold text-white truncate">{b.title ?? 'Unnamed boat'}</div>
                      <div class="text-[11px] text-ocean-300/80 truncate">
                        {[b.make, b.model, b.year, b.lengthFeet ? `${b.lengthFeet}′` : null]
                          .filter(Boolean)
                          .join(' · ')}
                      </div>
                    </div>
                    <div class="shrink-0 text-right">
                      <div class="text-[10px] uppercase tracking-wider text-ocean-300/70 font-bold">Entries</div>
                      <div class="text-lg font-bold text-white tabular-nums">{b.eventCount}</div>
                    </div>
                  </div>
                </div>
              {/each}
            </div>
          </section>
        {/if}

        <!-- Significant events -->
        {#if payload.significantEvents.length > 0}
          <section class="max-w-4xl mx-auto">
            <h2 class="text-[11px] uppercase tracking-[0.2em] text-ocean-300/70 font-bold mb-3">
              Significant moments
            </h2>
            <div class="rounded-2xl border border-ocean-500/20 bg-slate-900/60 p-4 space-y-2">
              {#each payload.significantEvents as evt}
                {@const EventIcon = iconFor(evt.icon)}
                <div class="flex items-start gap-3 p-2 rounded-lg hover:bg-ocean-500/5 transition-colors">
                  <div
                    class="shrink-0 w-9 h-9 rounded-lg bg-gradient-to-br from-ocean-500 to-aqua-500 flex items-center justify-center text-white"
                  >
                    <EventIcon class="w-4 h-4" />
                  </div>
                  <div class="flex-1 min-w-0">
                    <div class="font-semibold text-white truncate text-sm">{evt.title}</div>
                    {#if evt.subtitle}
                      <div class="text-[11px] text-ocean-300/80 truncate">{evt.subtitle}</div>
                    {/if}
                    <div class="flex items-center gap-3 mt-1 text-[10px] text-ocean-400/70">
                      <span class="inline-flex items-center gap-1">
                        <Calendar class="w-3 h-3" />
                        {new Date(evt.timestamp).toLocaleDateString(undefined, { month: 'short', day: 'numeric', year: 'numeric' })}
                      </span>
                      {#if evt.locationDisplayName}
                        <span class="inline-flex items-center gap-1 truncate">
                          <MapPin class="w-3 h-3" />
                          {evt.locationDisplayName}
                        </span>
                      {/if}
                    </div>
                  </div>
                </div>
              {/each}
            </div>
          </section>
        {/if}

        <!-- Milestones -->
        {#if payload.milestones.filter((m) => m.isUnlocked).length > 0}
          <section class="max-w-4xl mx-auto">
            <h2 class="text-[11px] uppercase tracking-[0.2em] text-ocean-300/70 font-bold mb-3">
              Commendations earned
            </h2>
            <div class="grid grid-cols-2 md:grid-cols-4 gap-3">
              {#each payload.milestones.filter((m) => m.isUnlocked) as m}
                <div class="rounded-xl border border-amber-500/30 bg-gradient-to-br from-amber-950/40 to-yellow-950/20 p-3 text-center">
                  <Trophy class="w-5 h-5 text-amber-400 mx-auto mb-1" />
                  <div class="text-xs font-bold text-white">{m.name}</div>
                  <div class="text-[10px] text-amber-300/70 mt-1">{m.rarity}</div>
                </div>
              {/each}
            </div>
          </section>
        {/if}

        <footer class="text-center pt-6 pb-8">
          <p class="text-[11px] text-ocean-400/60">
            Generated by <a href="/" class="text-ocean-300 hover:text-ocean-200 underline">SailNexus</a> — your voyage, your story.
          </p>
        </footer>
      </div>
    {/if}
  </div>
</div>
