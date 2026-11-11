<script lang="ts">
  /**
   * The Sailing Atlas — landing hub for the knowledge codex, glossary,
   * interactive labs, and history atlas. Phase 0 scope is a taxonomy
   * browser: the 15 pillar cards, a rank badge, and a "constellation
   * coming soon" placeholder that Phase 4 replaces with the full WebGL
   * sky-map.
   *
   * Later phases layer in:
   *   - Chart of the Week (curated curriculum)
   *   - Progress rings per pillar
   *   - Live SignalR rank/XP splash animations
   *   - "Continue reading" module tied to journeyStore for deep links
   */

  import { onMount } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    Compass,
    Sailboat,
    Anchor,
    Navigation,
    Wind,
    TrafficCone,
    LifeBuoy,
    Waves,
    Trophy,
    Wrench,
    Scroll,
    Ship,
    Globe2,
    BookOpen,
    FileBadge,
    Sparkles,
    Star,
    Loader2,
    AlertTriangle,
    Clock as ClockIcon
  } from '@lucide/svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import { authStore } from '$lib/stores/authStore.svelte';
  import AtlasNextRankLabel from '$lib/components/atlas/AtlasNextRankLabel.svelte';

  // Lucide icon registry — mirrors the IconName values seeded in PillarMap.cs.
  // Keeping it local avoids importing the whole lucide pack at runtime.
  const PILLAR_ICONS: Record<string, typeof Compass> = {
    Compass,
    Sailboat,
    Anchor,
    Navigation,
    Wind,
    TrafficCone,
    LifeBuoy,
    Waves,
    Trophy,
    Wrench,
    Scroll,
    Ship,
    Globe2,
    BookOpen,
    FileBadge
  };

  function iconFor(name: string): typeof Compass {
    return PILLAR_ICONS[name] ?? Compass;
  }

  onMount(() => {
    void atlasStore.load();
  });

  const pillars = $derived(atlasStore.pillars);
  const loading = $derived(atlasStore.loading);
  const error = $derived(atlasStore.error);
  const progress = $derived(atlasStore.progress);
  const totalPublished = $derived(atlasStore.totalEntriesPublished);
  const totalRead = $derived(atlasStore.totalEntriesRead);
  const totalMastered = $derived(atlasStore.totalEntriesMastered);
  const rankFraction = $derived(atlasStore.rankProgressFraction);
  const isAuthed = $derived(authStore.isAuthenticated);
</script>

<svelte:head>
  <title>The Sailing Atlas — SailNexus</title>
  <meta
    name="description"
    content="The complete, interactive atlas of sailing knowledge — fundamentals, seamanship, navigation, weather, safety, history, and more."
  />
</svelte:head>

<div class="container-wide py-8 space-y-10">
  <!-- Hero -->
  <header in:fly={{ y: 10, duration: 400 }}>
    <div class="flex items-start justify-between gap-6 flex-wrap">
      <div class="flex-1 min-w-[280px]">
        <div class="flex items-center gap-2 mb-3">
          <Sparkles class="w-5 h-5 text-aqua-500" />
          <span class="text-sm font-medium text-aqua-600 dark:text-aqua-400 uppercase tracking-wide">
            The Sailing Atlas
          </span>
        </div>
        <h1 class="text-4xl sm:text-5xl font-bold text-neutral-900 dark:text-white maritime-font">
          Two thousand years of sail,
          <br />
          <span class="bg-gradient-to-r from-ocean-500 via-aqua-400 to-coral-400 bg-clip-text text-transparent">
            one living codex
          </span>
        </h1>
        <p class="text-neutral-600 dark:text-neutral-300 mt-3 max-w-2xl text-lg">
          Explore the complete atlas of sailing knowledge — fundamentals, seamanship,
          navigation, weather, safety, history, and the iconic boats that shaped the sport.
          Every chapter unlocks XP and feeds your Voyage. Every boat you browse weaves in
          lore that helps you sail it safely.
        </p>
      </div>

      {#if isAuthed}
        <div
          class="min-w-[280px] bg-gradient-to-br from-ocean-600 to-aqua-500 text-white rounded-2xl px-5 py-4 shadow-depth-2"
          in:fly={{ x: 10, duration: 500 }}
        >
          <div class="flex items-center gap-2 mb-1">
            <Star class="w-4 h-4" />
            <span class="text-xs uppercase tracking-wider font-medium opacity-80">Current Rank</span>
          </div>
          <div class="flex items-baseline gap-2">
            <span class="text-2xl font-bold maritime-font">{progress.currentRankName}</span>
            <span class="text-sm opacity-75">· {progress.xpTotal.toLocaleString()} XP</span>
          </div>
          {#if progress.nextRankName}
            <div class="mt-3">
              <div class="h-2 w-full bg-white/20 rounded-full overflow-hidden">
                <div
                  class="h-full bg-white/90 rounded-full transition-all duration-700"
                  style="width: {Math.round(rankFraction * 100)}%"
                ></div>
              </div>
              <div class="text-xs opacity-75 mt-1">
                <AtlasNextRankLabel
                  nextRankName={progress.nextRankName}
                  requirements={progress.nextRankRequirements}
                  xpForNextRank={progress.xpForNextRank}
                  xpIntoCurrentBand={progress.xpIntoCurrentBand}
                />
              </div>
            </div>
          {:else}
            <div class="text-xs opacity-75 mt-3">Max rank reached — Master Mariner</div>
          {/if}
        </div>
      {/if}
    </div>

    {#if isAuthed}
      <div class="flex flex-wrap gap-6 mt-6 text-sm">
        <div class="flex items-center gap-2">
          <div class="w-2 h-2 rounded-full bg-ocean-500"></div>
          <span class="text-neutral-600 dark:text-neutral-400">
            <strong class="text-neutral-900 dark:text-white">{totalRead}</strong>
            of
            <strong class="text-neutral-900 dark:text-white">{totalPublished}</strong>
            chapters read
          </span>
        </div>
        <div class="flex items-center gap-2">
          <div class="w-2 h-2 rounded-full bg-aqua-500"></div>
          <span class="text-neutral-600 dark:text-neutral-400">
            <strong class="text-neutral-900 dark:text-white">{totalMastered}</strong>
            mastered
          </span>
        </div>
        <div class="flex items-center gap-2">
          <div class="w-2 h-2 rounded-full bg-coral-500"></div>
          <span class="text-neutral-600 dark:text-neutral-400">
            <strong class="text-neutral-900 dark:text-white">{progress.distinctPillarsTouched}</strong>
            of 15 pillars touched
          </span>
        </div>
        {#if progress.streakDays > 0}
          <div class="flex items-center gap-2">
            <div class="w-2 h-2 rounded-full bg-sunset-500"></div>
            <span class="text-neutral-600 dark:text-neutral-400">
              <strong class="text-neutral-900 dark:text-white">{progress.streakDays}-day</strong>
              streak
            </span>
          </div>
        {/if}
      </div>
    {/if}
  </header>

  <!-- Loading state -->
  {#if loading && pillars.length === 0}
    <div class="flex items-center justify-center py-20" in:fade>
      <Loader2 class="w-6 h-6 text-ocean-500 animate-spin mr-2" />
      <span class="text-neutral-600 dark:text-neutral-300">Plotting the atlas…</span>
    </div>
  {/if}

  <!-- Error state -->
  {#if error}
    <div
      class="flex items-start gap-3 p-4 rounded-xl bg-coral-50 dark:bg-coral-950/30 border border-coral-200 dark:border-coral-900"
      in:fade
    >
      <AlertTriangle class="w-5 h-5 text-coral-600 dark:text-coral-400 flex-shrink-0 mt-0.5" />
      <div>
        <div class="font-medium text-coral-900 dark:text-coral-200">Couldn't load the atlas</div>
        <div class="text-sm text-coral-700 dark:text-coral-300 mt-0.5">{error}</div>
      </div>
    </div>
  {/if}

  <!-- Pillar grid -->
  {#if pillars.length > 0}
    <section aria-label="Knowledge pillars">
      <div class="flex items-baseline justify-between mb-5">
        <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font">
          The fifteen pillars
        </h2>
        <span class="text-sm text-neutral-500 dark:text-neutral-400">
          Each pillar is a region of the atlas
        </span>
      </div>

      <div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
        {#each pillars as pillar, i (pillar.id)}
          {@const Icon = iconFor(pillar.iconName)}
          {@const pct =
            pillar.entryCount > 0
              ? Math.round((pillar.entriesReadByUser / pillar.entryCount) * 100)
              : 0}
          <a
            href="/app/atlas/pillar/{pillar.slug}"
            class="group relative overflow-hidden rounded-2xl p-5 text-left bg-white dark:bg-neutral-900 border border-neutral-200 dark:border-neutral-800 hover:border-ocean-300 dark:hover:border-ocean-700 transition-all duration-300 shadow-sm hover:shadow-lg hover:-translate-y-0.5 block no-underline"
            in:fly={{ y: 8, duration: 400, delay: i * 30 }}
          >
            <!-- Gradient accent strip -->
            <div
              class="absolute inset-x-0 top-0 h-1 bg-gradient-to-r {pillar.gradientFrom} {pillar.gradientTo} opacity-80 group-hover:opacity-100 transition-opacity"
            ></div>

            <!-- Subtle hover glow -->
            <div
              class="absolute -top-16 -right-16 w-40 h-40 rounded-full bg-gradient-to-br {pillar.gradientFrom} {pillar.gradientTo} opacity-0 group-hover:opacity-10 blur-3xl transition-opacity duration-500"
            ></div>

            <div class="relative flex items-start gap-4">
              <div
                class="flex-shrink-0 w-12 h-12 rounded-xl bg-gradient-to-br {pillar.gradientFrom} {pillar.gradientTo} flex items-center justify-center text-white shadow-md"
              >
                <Icon class="w-6 h-6" />
              </div>

              <div class="flex-1 min-w-0">
                <div class="flex items-center gap-2 mb-1">
                  <h3
                    class="text-lg font-semibold text-neutral-900 dark:text-white truncate maritime-font"
                  >
                    {pillar.name}
                  </h3>
                  <span class="text-xs text-neutral-500 dark:text-neutral-400">
                    #{pillar.sortOrder}
                  </span>
                </div>
                <p
                  class="text-sm text-neutral-600 dark:text-neutral-400 line-clamp-2"
                >
                  {pillar.tagline}
                </p>

                <div class="flex items-center gap-3 mt-3 text-xs text-neutral-500 dark:text-neutral-400">
                  <span>{pillar.topicCount} topics</span>
                  <span class="w-1 h-1 rounded-full bg-neutral-300 dark:bg-neutral-700"></span>
                  <span>{pillar.entryCount} chapters</span>
                  {#if isAuthed && pillar.entriesReadByUser > 0}
                    <span class="w-1 h-1 rounded-full bg-neutral-300 dark:bg-neutral-700"></span>
                    <span class="text-ocean-600 dark:text-ocean-400 font-medium">
                      {pct}% read
                    </span>
                  {/if}
                </div>

                {#if isAuthed && pillar.entryCount > 0}
                  <div class="h-1 w-full bg-neutral-100 dark:bg-neutral-800 rounded-full mt-3 overflow-hidden">
                    <div
                      class="h-full bg-gradient-to-r {pillar.gradientFrom} {pillar.gradientTo} rounded-full transition-all duration-700"
                      style="width: {pct}%"
                    ></div>
                  </div>
                {/if}
              </div>
            </div>
          </a>
        {/each}
      </div>
    </section>

    <!-- Quick links to other atlas experiences -->
    <section class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-4">
      <a
        href="/app/atlas/glossary"
        class="group rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5 hover:border-aqua-300 dark:hover:border-aqua-700 hover:shadow-lg transition-all"
      >
        <div class="flex items-start gap-4">
          <div class="w-12 h-12 rounded-xl bg-gradient-to-br from-aqua-500 to-ocean-400 flex items-center justify-center text-white shadow-md">
            <BookOpen class="w-6 h-6" />
          </div>
          <div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font">
              Glossary
            </h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
              Every piece of sailing nomenclature, searchable and cross-linked.
            </p>
          </div>
        </div>
      </a>

      <a
        href="/app/atlas/pillar/fundamentals"
        class="group rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5 hover:border-ocean-300 dark:hover:border-ocean-700 hover:shadow-lg transition-all"
      >
        <div class="flex items-start gap-4">
          <div class="w-12 h-12 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-400 flex items-center justify-center text-white shadow-md">
            <Compass class="w-6 h-6" />
          </div>
          <div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font">
              Start with the Fundamentals
            </h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
              Points of sail, wind physics, nomenclature — the first chapters every sailor learns.
            </p>
          </div>
        </div>
      </a>

      <a
        href="/app/atlas/lab/points-of-sail"
        class="group rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5 hover:border-coral-300 dark:hover:border-coral-700 hover:shadow-lg transition-all"
      >
        <div class="flex items-start gap-4">
          <div class="w-12 h-12 rounded-xl bg-gradient-to-br from-coral-500 to-sunset-400 flex items-center justify-center text-white shadow-md">
            <Wind class="w-6 h-6" />
          </div>
          <div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font">
              Points of Sail Lab
            </h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
              Drag the wind arrow around the compass. Feel every point of sail.
            </p>
          </div>
        </div>
      </a>

      <a
        href="/app/atlas/history"
        class="group rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5 hover:border-sunset-300 dark:hover:border-sunset-700 hover:shadow-lg transition-all"
      >
        <div class="flex items-start gap-4">
          <div class="w-12 h-12 rounded-xl bg-gradient-to-br from-sunset-500 to-coral-400 flex items-center justify-center text-white shadow-md">
            <ClockIcon class="w-6 h-6" />
          </div>
          <div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font">
              History Atlas
            </h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
              500 BC to today — every port and famous voyage on a single interactive map.
            </p>
          </div>
        </div>
      </a>

      {#if isAuthed}
        <a
          href="/app/atlas/progress"
          class="group rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5 hover:border-ocean-300 dark:hover:border-ocean-700 hover:shadow-lg transition-all"
        >
          <div class="flex items-start gap-4">
            <div class="w-12 h-12 rounded-xl bg-gradient-to-br from-ocean-500 to-sunset-400 flex items-center justify-center text-white shadow-md">
              <Trophy class="w-6 h-6" />
            </div>
            <div>
              <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font">
                My Progress
              </h3>
              <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
                Rank, XP, streaks, per-pillar completion, and the full rank ladder.
              </p>
            </div>
          </div>
        </a>
      {/if}

      <a
        href="/app/atlas/bosun"
        class="group rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5 hover:border-aqua-300 dark:hover:border-aqua-700 hover:shadow-lg transition-all"
      >
        <div class="flex items-start gap-4">
          <div class="w-12 h-12 rounded-xl bg-gradient-to-br from-aqua-500 to-ocean-600 flex items-center justify-center text-white shadow-md">
            <Anchor class="w-6 h-6" />
          </div>
          <div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font">
              Ask the Bosun
            </h3>
            <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
              Search the atlas with natural language — the Bosun finds the best chapters.
            </p>
          </div>
        </div>
      </a>
    </section>

    <!-- Constellation Atlas — the WebGL centerpiece -->
    <section>
      <a
        href="/app/atlas/constellation"
        class="group relative block overflow-hidden rounded-2xl p-8 bg-gradient-to-br from-ocean-950 via-ocean-900 to-neutral-900 border border-ocean-800/40 hover:border-aqua-500/50 transition-colors shadow-depth-2"
      >
        <div class="absolute inset-0 opacity-40">
          <div class="absolute top-10 left-10 w-1 h-1 rounded-full bg-aqua-300 animate-pulse"></div>
          <div class="absolute top-20 right-24 w-1.5 h-1.5 rounded-full bg-aqua-200 animate-pulse [animation-delay:0.4s]"></div>
          <div class="absolute bottom-16 left-32 w-1 h-1 rounded-full bg-white animate-pulse [animation-delay:0.8s]"></div>
          <div class="absolute top-1/2 left-1/2 w-1 h-1 rounded-full bg-aqua-400 animate-pulse [animation-delay:1.2s]"></div>
          <div class="absolute bottom-10 right-16 w-2 h-2 rounded-full bg-coral-300 animate-pulse [animation-delay:1.6s]"></div>
          <div class="absolute top-32 left-1/3 w-1 h-1 rounded-full bg-white animate-pulse [animation-delay:2s]"></div>
        </div>
        <div class="relative max-w-2xl">
          <div class="flex items-center gap-2 mb-2">
            <Sparkles class="w-4 h-4 text-aqua-300" />
            <span class="text-xs uppercase tracking-wider text-aqua-300 font-medium">Live now</span>
          </div>
          <h3 class="text-2xl font-bold text-white maritime-font mb-2 group-hover:text-aqua-200 transition-colors">
            Launch the Constellation Atlas →
          </h3>
          <p class="text-ocean-100/80 text-sm max-w-xl">
            A WebGL sky-map where every chapter is a star, linked by prerequisite arcs and
            grouped into fifteen pillar nebulae. Dim when locked, warm when read, blazing
            when mastered. Fly through the sailor's universe.
          </p>
        </div>
      </a>
    </section>
  {/if}
</div>
