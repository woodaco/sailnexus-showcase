<script lang="ts">
  /**
   * Public codex entry reader — /learn/{pillar-slug}/{entry-slug}.
   *
   * Mirrors the authed reader at /app/atlas/entry/[slug] but drops the
   * progress / mark-as-read / quiz / bookmark surfaces (those require
   * authentication) and keeps the marketing-shell visuals. Closes
   * T-0467 by making the atlas genuinely browsable without an account.
   *
   * Backed by GET /api/atlas/entries/{slug} which is [AllowAnonymous].
   */
  import { page } from '$app/stores';
  import { fade, fly } from 'svelte/transition';
  import { marked } from 'marked';
  import {
    ArrowLeft,
    Clock,
    AlertTriangle,
    Loader2,
    Sparkles,
    ArrowRight
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import type { CodexEntryDto } from '$lib/types/atlas';
  import { CodexDifficultyTierNames } from '$lib/types/atlas';

  let entry = $state<CodexEntryDto | null>(null);
  let loading = $state(true);
  let error = $state<string | null>(null);

  const slug = $derived($page.params.entry);
  const pillarSlug = $derived($page.params.slug);

  const renderedBody = $derived.by(() => {
    if (!entry?.bodyMdx) return '';
    try {
      return marked.parse(entry.bodyMdx, { async: false }) as string;
    } catch {
      return `<p>${entry.bodyMdx}</p>`;
    }
  });

  async function loadEntry(entrySlug: string) {
    loading = true;
    error = null;
    try {
      const resp = await apiService.getAtlasEntry(entrySlug);
      if (resp.success && resp.data) {
        entry = resp.data;
      } else {
        throw new Error(resp.message ?? 'Entry not found');
      }
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load entry';
    } finally {
      loading = false;
    }
  }

  $effect(() => {
    if (slug) {
      void loadEntry(slug);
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
  <title>{entry?.title ?? 'Atlas chapter'} — SailNexus</title>
  <meta
    name="description"
    content={entry?.summary ?? 'Browse the SailNexus sailing atlas — free chapters on points of sail, navigation, weather, COLREGS, and more.'}
  />
</svelte:head>

<div class="min-h-screen bg-gradient-to-b from-ocean-950 via-slate-900 to-ocean-950 text-white">
  <div class="container-wide py-10 space-y-6 max-w-4xl">
    <a
      href="/learn/{pillarSlug}"
      class="inline-flex items-center gap-2 text-sm text-ocean-200 hover:text-aqua-300 transition-colors"
    >
      <ArrowLeft class="w-4 h-4" />
      Back to {entry?.pillarName ?? 'pillar'}
    </a>

    {#if loading && !entry}
      <div class="flex items-center justify-center py-20" in:fade>
        <Loader2 class="w-6 h-6 text-aqua-400 animate-spin mr-2" />
        <span class="text-ocean-200">Loading chapter…</span>
      </div>
    {/if}

    {#if error}
      <div class="flex items-start gap-3 p-4 rounded-xl bg-coral-950/40 border border-coral-800/60">
        <AlertTriangle class="w-5 h-5 text-coral-400 flex-shrink-0 mt-0.5" />
        <div>
          <div class="font-medium text-coral-200">Couldn't load this chapter</div>
          <div class="text-sm text-coral-300 mt-0.5">{error}</div>
        </div>
      </div>
    {/if}

    {#if entry}
      <article in:fly={{ y: 8, duration: 400 }}>
        <header class="mb-8">
          <div class="flex items-center gap-2 mb-3 text-xs text-aqua-300">
            <Sparkles class="w-3.5 h-3.5" />
            <a href="/learn/{entry.pillarSlug}" class="hover:underline">{entry.pillarName}</a>
            <span class="text-ocean-400">/</span>
            <span>{entry.topicName}</span>
          </div>
          <h1 class="text-3xl sm:text-4xl font-bold maritime-font mb-3">
            {entry.title}
          </h1>
          {#if entry.subtitle}
            <p class="text-lg text-ocean-200 italic mb-4">{entry.subtitle}</p>
          {/if}
          <p class="text-base text-ocean-100/90 leading-relaxed">{entry.summary}</p>
          <div class="flex items-center gap-3 mt-5 text-sm">
            <span class="px-3 py-1 rounded-full border font-medium {difficultyColor(entry.difficulty)}">
              {CodexDifficultyTierNames[entry.difficulty]}
            </span>
            <span class="flex items-center gap-1.5 text-ocean-300">
              <Clock class="w-4 h-4" />
              {entry.estimatedMinutes} min read
            </span>
          </div>
        </header>

        {#if entry.heroImageUrl}
          <figure class="mb-8 rounded-2xl overflow-hidden border border-white/10">
            <img src={entry.heroImageUrl} alt={entry.title} class="w-full h-auto" />
            {#if entry.heroImageAttribution}
              <figcaption class="text-xs text-ocean-300 p-3 bg-white/5">
                {entry.heroImageAttribution}
              </figcaption>
            {/if}
          </figure>
        {/if}

        <div class="atlas-prose prose prose-invert max-w-none">
          {@html renderedBody}
        </div>

        {#if entry.citations && entry.citations.length > 0}
          <section class="mt-10 pt-6 border-t border-white/10">
            <h2 class="text-sm font-semibold uppercase tracking-wider text-ocean-300 mb-3">
              Citations
            </h2>
            <ul class="space-y-2 text-sm text-ocean-200">
              {#each entry.citations as cite, i (i)}
                <li>
                  {#if cite.url}
                    <a href={cite.url} target="_blank" rel="noopener noreferrer" class="hover:text-aqua-300 underline">
                      {cite.source}
                    </a>
                  {:else}
                    {cite.source}
                  {/if}
                  {#if cite.author}<span class="text-ocean-300"> — {cite.author}</span>{/if}
                  {#if cite.year}<span class="text-ocean-400"> ({cite.year})</span>{/if}
                </li>
              {/each}
            </ul>
          </section>
        {/if}

        <!-- Prev / Next within pillar -->
        <nav class="mt-10 pt-6 border-t border-white/10 flex items-center justify-between gap-4">
          {#if entry.previousSlug}
            <a
              href="/learn/{entry.pillarSlug}/{entry.previousSlug}"
              class="inline-flex items-center gap-2 text-sm text-ocean-200 hover:text-aqua-300 transition-colors max-w-[45%]"
            >
              <ArrowLeft class="w-4 h-4 flex-shrink-0" />
              <span class="truncate">{entry.previousTitle ?? 'Previous'}</span>
            </a>
          {:else}
            <span></span>
          {/if}
          {#if entry.nextSlug}
            <a
              href="/learn/{entry.pillarSlug}/{entry.nextSlug}"
              class="inline-flex items-center gap-2 text-sm text-ocean-200 hover:text-aqua-300 transition-colors max-w-[45%] text-right"
            >
              <span class="truncate">{entry.nextTitle ?? 'Next'}</span>
              <ArrowRight class="w-4 h-4 flex-shrink-0" />
            </a>
          {/if}
        </nav>
      </article>

      <!-- Soft upsell, not a paywall -->
      <section class="mt-12 rounded-2xl border border-aqua-700/30 bg-aqua-950/30 p-6 sm:p-8 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
        <div>
          <h3 class="text-lg font-semibold maritime-font text-white mb-1">
            Ready to earn your rank?
          </h3>
          <p class="text-sm text-ocean-200 max-w-xl">
            Create a free account to track which chapters you've read, take
            quizzes, complete interactive labs, and unlock your rank from
            Deckhand to Master Mariner.
          </p>
        </div>
        <a
          href="/register"
          class="inline-flex items-center gap-2 px-6 py-3 rounded-xl bg-gradient-to-r from-ocean-500 to-aqua-400 text-white font-bold shadow-lg hover:shadow-xl hover:-translate-y-0.5 transition-all whitespace-nowrap"
        >
          Sign up free
          <ArrowRight class="w-4 h-4" />
        </a>
      </section>
    {/if}
  </div>
</div>

<style>
  .atlas-prose :global(h2) {
    font-size: 1.5rem;
    font-weight: 700;
    margin-top: 2rem;
    margin-bottom: 0.75rem;
    color: rgb(255 255 255);
  }
  .atlas-prose :global(h3) {
    font-size: 1.2rem;
    font-weight: 600;
    margin-top: 1.5rem;
    margin-bottom: 0.5rem;
    color: rgb(255 255 255);
  }
  .atlas-prose :global(p) {
    color: rgb(186 220 240 / 0.9);
    line-height: 1.75;
    margin-bottom: 1rem;
  }
  .atlas-prose :global(ul),
  .atlas-prose :global(ol) {
    color: rgb(186 220 240 / 0.9);
    padding-left: 1.5rem;
    margin-bottom: 1rem;
  }
  .atlas-prose :global(li) {
    margin-bottom: 0.25rem;
  }
  .atlas-prose :global(a) {
    color: rgb(125 211 252);
    text-decoration: underline;
  }
  .atlas-prose :global(a:hover) {
    color: rgb(186 230 253);
  }
  .atlas-prose :global(blockquote) {
    border-left: 3px solid rgb(125 211 252 / 0.4);
    padding-left: 1rem;
    margin: 1rem 0;
    color: rgb(186 220 240 / 0.7);
    font-style: italic;
  }
  .atlas-prose :global(code) {
    background: rgba(255, 255, 255, 0.08);
    padding: 0.1rem 0.35rem;
    border-radius: 0.25rem;
    font-size: 0.9em;
  }
  .atlas-prose :global(pre) {
    background: rgba(0, 0, 0, 0.4);
    padding: 1rem;
    border-radius: 0.5rem;
    overflow-x: auto;
    margin-bottom: 1rem;
  }
</style>
