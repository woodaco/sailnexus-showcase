<script lang="ts">
  /**
   * Pillar landing page. Shows the pillar hero, its topics, and the
   * codex entries grouped by topic. Cards are entry-level previews;
   * clicking navigates to /app/atlas/entry/[slug].
   */
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { fade, fly } from 'svelte/transition';
  import {
    ArrowLeft,
    BookOpen,
    Clock,
    Star,
    CheckCircle2,
    Sparkles,
    Loader2,
    AlertTriangle
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import type {
    PillarDto,
    TopicDto,
    CodexEntryCardDto
  } from '$lib/types/atlas';
  import {
    CodexDifficultyTierNames,
    CodexEntryStateKind
  } from '$lib/types/atlas';

  let pillar = $state<PillarDto | null>(null);
  let topics = $state<TopicDto[]>([]);
  let entries = $state<CodexEntryCardDto[]>([]);
  let loading = $state(true);
  let error = $state<string | null>(null);

  const slug = $derived($page.params.slug);

  // Group entries by topicSlug for rendering.
  const entriesByTopic = $derived.by(() => {
    const map = new Map<string, CodexEntryCardDto[]>();
    for (const e of entries) {
      const arr = map.get(e.topicSlug) ?? [];
      arr.push(e);
      map.set(e.topicSlug, arr);
    }
    return map;
  });

  async function loadPillar(pillarSlug: string) {
    loading = true;
    error = null;
    try {
      const [pillarResp, topicsResp, entriesResp] = await Promise.all([
        apiService.getAtlasPillar(pillarSlug),
        apiService.getAtlasTopics(pillarSlug),
        apiService.getAtlasEntries(pillarSlug, { limit: 200 })
      ]);
      if (pillarResp.success && pillarResp.data) {
        pillar = pillarResp.data;
      } else {
        throw new Error(pillarResp.message ?? 'Pillar not found');
      }
      if (topicsResp.success && topicsResp.data) topics = topicsResp.data;
      if (entriesResp.success && entriesResp.data) entries = entriesResp.data;
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load pillar';
    } finally {
      loading = false;
    }
  }

  $effect(() => {
    if (slug) {
      void loadPillar(slug);
    }
  });

  function difficultyColor(tier: number): string {
    switch (tier) {
      case 1:
        return 'text-emerald-600 dark:text-emerald-400 bg-emerald-50 dark:bg-emerald-950/30';
      case 2:
        return 'text-ocean-600 dark:text-ocean-400 bg-ocean-50 dark:bg-ocean-950/30';
      case 3:
        return 'text-aqua-600 dark:text-aqua-400 bg-aqua-50 dark:bg-aqua-950/30';
      case 4:
        return 'text-coral-600 dark:text-coral-400 bg-coral-50 dark:bg-coral-950/30';
      case 5:
        return 'text-sunset-600 dark:text-sunset-400 bg-sunset-50 dark:bg-sunset-950/30';
      default:
        return 'text-neutral-600 bg-neutral-100';
    }
  }
</script>

<svelte:head>
  <title>{pillar?.name ?? 'Loading…'} — SailNexus</title>
</svelte:head>

<div class="container-wide py-8 space-y-8">
  <a
    href="/app/atlas"
    class="inline-flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 transition-colors"
  >
    <ArrowLeft class="w-4 h-4" />
    Back to the Atlas
  </a>

  {#if loading && !pillar}
    <div class="flex items-center justify-center py-20" in:fade>
      <Loader2 class="w-6 h-6 text-ocean-500 animate-spin mr-2" />
      <span class="text-neutral-600 dark:text-neutral-300">Loading pillar…</span>
    </div>
  {/if}

  {#if error}
    <div class="flex items-start gap-3 p-4 rounded-xl bg-coral-50 dark:bg-coral-950/30 border border-coral-200 dark:border-coral-900">
      <AlertTriangle class="w-5 h-5 text-coral-600 dark:text-coral-400 flex-shrink-0 mt-0.5" />
      <div>
        <div class="font-medium text-coral-900 dark:text-coral-200">Couldn't load pillar</div>
        <div class="text-sm text-coral-700 dark:text-coral-300 mt-0.5">{error}</div>
      </div>
    </div>
  {/if}

  {#if pillar}
    <!-- Hero -->
    <header
      class="relative overflow-hidden rounded-3xl p-8 sm:p-10 bg-gradient-to-br {pillar.gradientFrom} {pillar.gradientTo} text-white shadow-depth-2"
      in:fly={{ y: 12, duration: 500 }}
    >
      <div class="absolute -top-20 -right-20 w-64 h-64 rounded-full bg-white/10 blur-3xl"></div>
      <div class="relative max-w-3xl">
        <div class="flex items-center gap-2 mb-2">
          <Sparkles class="w-4 h-4" />
          <span class="text-xs uppercase tracking-wider font-medium opacity-80">
            Pillar #{pillar.sortOrder} of 15
          </span>
        </div>
        <h1 class="text-4xl sm:text-5xl font-bold maritime-font mb-3">{pillar.name}</h1>
        <p class="text-lg opacity-90 mb-5">{pillar.tagline}</p>
        <p class="text-sm opacity-80 leading-relaxed max-w-2xl">{pillar.description}</p>
        <div class="flex flex-wrap gap-6 mt-6 text-sm">
          <div class="flex items-center gap-2">
            <BookOpen class="w-4 h-4" />
            <span>{pillar.entryCount} chapters</span>
          </div>
          <div class="flex items-center gap-2">
            <Star class="w-4 h-4" />
            <span>{pillar.topicCount} topics</span>
          </div>
          {#if pillar.entriesReadByUser > 0}
            <div class="flex items-center gap-2">
              <CheckCircle2 class="w-4 h-4" />
              <span>{pillar.entriesReadByUser} read</span>
            </div>
          {/if}
        </div>
      </div>
    </header>

    <!-- Topic sections -->
    {#if topics.length > 0 && entries.length > 0}
      {#each topics as topic (topic.id)}
        {@const topicEntries = entriesByTopic.get(topic.slug) ?? []}
        {#if topicEntries.length > 0}
          <section class="space-y-4" in:fly={{ y: 8, duration: 400 }}>
            <div>
              <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font">
                {topic.name}
              </h2>
              <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">{topic.tagline}</p>
            </div>

            <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
              {#each topicEntries as entry (entry.id)}
                {@const isRead = entry.userState >= CodexEntryStateKind.Read}
                {@const isMastered = entry.userState === CodexEntryStateKind.Mastered}
                <a
                  href="/app/atlas/entry/{entry.slug}"
                  class="group relative block text-left rounded-2xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-5 hover:border-ocean-300 dark:hover:border-ocean-700 hover:shadow-lg hover:-translate-y-0.5 transition-all duration-300 no-underline"
                >
                  <div class="flex items-start justify-between gap-3 mb-2">
                    <h3 class="text-base font-semibold text-neutral-900 dark:text-white leading-tight maritime-font">
                      {entry.title}
                    </h3>
                    {#if isMastered}
                      <div class="flex-shrink-0 w-6 h-6 rounded-full bg-sunset-100 dark:bg-sunset-900/40 flex items-center justify-center" title="Mastered">
                        <Star class="w-3.5 h-3.5 text-sunset-600 dark:text-sunset-400 fill-sunset-600 dark:fill-sunset-400" />
                      </div>
                    {:else if isRead}
                      <div class="flex-shrink-0 w-6 h-6 rounded-full bg-ocean-100 dark:bg-ocean-900/40 flex items-center justify-center" title="Read">
                        <CheckCircle2 class="w-3.5 h-3.5 text-ocean-600 dark:text-ocean-400" />
                      </div>
                    {/if}
                  </div>
                  {#if entry.subtitle}
                    <p class="text-xs text-neutral-500 dark:text-neutral-500 italic mb-2">
                      {entry.subtitle}
                    </p>
                  {/if}
                  <p class="text-sm text-neutral-600 dark:text-neutral-400 line-clamp-3">
                    {entry.summary}
                  </p>
                  <div class="flex items-center gap-2 mt-4 text-xs">
                    <span class="px-2 py-0.5 rounded-full {difficultyColor(entry.difficulty)} font-medium">
                      {CodexDifficultyTierNames[entry.difficulty]}
                    </span>
                    <span class="flex items-center gap-1 text-neutral-500 dark:text-neutral-400">
                      <Clock class="w-3 h-3" />
                      {entry.estimatedMinutes} min
                    </span>
                    {#if entry.hasInteractiveLab}
                      <span class="text-coral-600 dark:text-coral-400 font-medium">+ Lab</span>
                    {/if}
                  </div>
                </a>
              {/each}
            </div>
          </section>
        {/if}
      {/each}
    {:else if !loading && entries.length === 0}
      <div class="text-center py-16 text-neutral-500 dark:text-neutral-400">
        <BookOpen class="w-12 h-12 mx-auto mb-3 opacity-50" />
        <p>No chapters published for this pillar yet.</p>
        <p class="text-sm mt-1">More content is being added across all 15 pillars.</p>
      </div>
    {/if}
  {/if}
</div>
