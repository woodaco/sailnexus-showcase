<script lang="ts">
  /**
   * Public pillar landing page — /learn/{pillar-slug}.
   *
   * The authenticated counterpart lives at /app/atlas/pillar/[slug]; this
   * route mirrors that shape but stays inside the /learn marketing
   * surface so logged-out visitors can actually browse the atlas they
   * were promised on /learn. Closes T-0467.
   *
   * All data comes from public [AllowAnonymous] endpoints on
   * AtlasController. Cards link to /learn/{slug}/{entry-slug} for the
   * public reader.
   */
  import { page } from '$app/stores';
  import { fade, fly } from 'svelte/transition';
  import {
    ArrowLeft,
    BookOpen,
    Clock,
    Star,
    Sparkles,
    Loader2,
    AlertTriangle,
    ArrowRight
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import type {
    PillarDto,
    TopicDto,
    CodexEntryCardDto
  } from '$lib/types/atlas';
  import { CodexDifficultyTierNames } from '$lib/types/atlas';

  let pillar = $state<PillarDto | null>(null);
  let topics = $state<TopicDto[]>([]);
  let entries = $state<CodexEntryCardDto[]>([]);
  let loading = $state(true);
  let error = $state<string | null>(null);

  const slug = $derived($page.params.slug);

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
        return 'text-emerald-300 bg-emerald-950/40 border-emerald-700/40';
      case 2:
        return 'text-ocean-200 bg-ocean-950/40 border-ocean-700/40';
      case 3:
        return 'text-aqua-200 bg-aqua-950/40 border-aqua-700/40';
      case 4:
        return 'text-coral-200 bg-coral-950/40 border-coral-700/40';
      case 5:
        return 'text-sunset-200 bg-sunset-950/40 border-sunset-700/40';
      default:
        return 'text-neutral-300 bg-neutral-800/40 border-neutral-700/40';
    }
  }
</script>

<svelte:head>
  <title>{pillar?.name ?? 'Sailing Atlas'} — SailNexus</title>
  <meta
    name="description"
    content={pillar?.description ??
      'Browse the sailing atlas — free, in-depth chapters covering everything from points of sail to celestial navigation.'}
  />
</svelte:head>

<div class="min-h-screen bg-gradient-to-b from-ocean-950 via-slate-900 to-ocean-950 text-white">
  <div class="container-wide py-10 space-y-8">
    <a
      href="/learn"
      class="inline-flex items-center gap-2 text-sm text-ocean-200 hover:text-aqua-300 transition-colors"
    >
      <ArrowLeft class="w-4 h-4" />
      Back to all pillars
    </a>

    {#if loading && !pillar}
      <div class="flex items-center justify-center py-20" in:fade>
        <Loader2 class="w-6 h-6 text-aqua-400 animate-spin mr-2" />
        <span class="text-ocean-200">Loading pillar…</span>
      </div>
    {/if}

    {#if error}
      <div class="flex items-start gap-3 p-4 rounded-xl bg-coral-950/40 border border-coral-800/60">
        <AlertTriangle class="w-5 h-5 text-coral-400 flex-shrink-0 mt-0.5" />
        <div>
          <div class="font-medium text-coral-200">Couldn't load this pillar</div>
          <div class="text-sm text-coral-300 mt-0.5">{error}</div>
        </div>
      </div>
    {/if}

    {#if pillar}
      <!-- Hero -->
      <header
        class="relative overflow-hidden rounded-3xl p-8 sm:p-10 bg-gradient-to-br {pillar.gradientFrom} {pillar.gradientTo} text-white shadow-2xl"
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
                <h2 class="text-2xl font-bold text-white maritime-font">
                  {topic.name}
                </h2>
                <p class="text-sm text-ocean-200 mt-1">{topic.tagline}</p>
              </div>

              <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
                {#each topicEntries as entry (entry.id)}
                  <a
                    href="/learn/{pillar.slug}/{entry.slug}"
                    class="group relative block text-left rounded-2xl border border-white/10 bg-white/5 p-5 hover:bg-white/10 hover:border-aqua-400/40 hover:-translate-y-0.5 transition-all duration-300 no-underline"
                  >
                    <h3 class="text-base font-semibold text-white leading-tight maritime-font mb-2">
                      {entry.title}
                    </h3>
                    {#if entry.subtitle}
                      <p class="text-xs text-ocean-300 italic mb-2">
                        {entry.subtitle}
                      </p>
                    {/if}
                    <p class="text-sm text-ocean-100/80 line-clamp-3">
                      {entry.summary}
                    </p>
                    <div class="flex items-center gap-2 mt-4 text-xs">
                      <span class="px-2 py-0.5 rounded-full {difficultyColor(entry.difficulty)} font-medium border">
                        {CodexDifficultyTierNames[entry.difficulty]}
                      </span>
                      <span class="flex items-center gap-1 text-ocean-300">
                        <Clock class="w-3 h-3" />
                        {entry.estimatedMinutes} min
                      </span>
                      {#if entry.hasInteractiveLab}
                        <span class="text-coral-300 font-medium">+ Lab</span>
                      {/if}
                    </div>
                  </a>
                {/each}
              </div>
            </section>
          {/if}
        {/each}
      {:else if !loading && entries.length === 0}
        <div class="text-center py-16 text-ocean-300">
          <BookOpen class="w-12 h-12 mx-auto mb-3 opacity-50" />
          <p>No chapters published for this pillar yet.</p>
          <p class="text-sm mt-1">More content is being added across all 15 pillars.</p>
        </div>
      {/if}

      <!-- Soft upsell, not a paywall -->
      <section class="mt-12 rounded-2xl border border-aqua-700/30 bg-aqua-950/30 p-6 sm:p-8 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
        <div>
          <h3 class="text-lg font-semibold maritime-font text-white mb-1">
            Track what you've read
          </h3>
          <p class="text-sm text-ocean-200 max-w-xl">
            Create a free account to mark chapters as read, earn XP, bookmark
            entries for later, and unlock your rank as a sailor.
          </p>
        </div>
        <a
          href="/register"
          class="inline-flex items-center gap-2 px-6 py-3 rounded-xl bg-gradient-to-r from-ocean-500 to-aqua-400 text-white font-bold shadow-lg hover:shadow-xl hover:-translate-y-0.5 transition-all whitespace-nowrap"
        >
          Create account
          <ArrowRight class="w-4 h-4" />
        </a>
      </section>
    {/if}
  </div>
</div>
