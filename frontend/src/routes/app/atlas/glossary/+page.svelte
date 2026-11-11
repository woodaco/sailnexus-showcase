<script lang="ts">
  /**
   * Browseable glossary — the full nomenclature index. Search,
   * filter by rarity, group alphabetically.
   */
  import { onMount } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    ArrowLeft,
    Search,
    BookOpen,
    Sparkles,
    Loader2
  } from '@lucide/svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import type { GlossaryTermDto } from '$lib/types/atlas';

  let search = $state('');
  let selectedRarity = $state<number | null>(null);
  let loading = $derived(atlasStore.loadingGlossary);
  let allTerms = $derived(atlasStore.glossary);

  onMount(() => {
    void atlasStore.loadGlossary();
  });

  const filtered = $derived.by(() => {
    const q = search.trim().toLowerCase();
    return allTerms.filter((t) => {
      if (selectedRarity !== null && t.rarity !== selectedRarity) return false;
      if (!q) return true;
      if (t.term.toLowerCase().includes(q)) return true;
      if (t.shortDefinition.toLowerCase().includes(q)) return true;
      if (t.aliases.some((a) => a.toLowerCase().includes(q))) return true;
      return false;
    });
  });

  const byLetter = $derived.by(() => {
    const map = new Map<string, GlossaryTermDto[]>();
    for (const term of filtered) {
      const letter = term.term.charAt(0).toUpperCase();
      const arr = map.get(letter) ?? [];
      arr.push(term);
      map.set(letter, arr);
    }
    return [...map.entries()].sort(([a], [b]) => a.localeCompare(b));
  });

  function rarityLabel(r: number): string {
    return ['Common', 'Uncommon', 'Rare', 'Legendary'][r] ?? 'Common';
  }

  function rarityClass(r: number): string {
    return [
      'text-ocean-700 dark:text-ocean-300 bg-ocean-100 dark:bg-ocean-950/40',
      'text-aqua-700 dark:text-aqua-300 bg-aqua-100 dark:bg-aqua-950/40',
      'text-coral-700 dark:text-coral-300 bg-coral-100 dark:bg-coral-950/40',
      'text-sunset-700 dark:text-sunset-300 bg-sunset-100 dark:bg-sunset-950/40'
    ][r] ?? 'text-ocean-700 bg-ocean-100';
  }
</script>

<svelte:head>
  <title>Glossary — SailNexus</title>
</svelte:head>

<div class="container-wide py-8 space-y-8">
  <a
    href="/app/atlas"
    class="inline-flex items-center gap-2 text-sm text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 transition-colors"
  >
    <ArrowLeft class="w-4 h-4" />
    Back to the Atlas
  </a>

  <header in:fly={{ y: 10, duration: 400 }}>
    <div class="flex items-center gap-2 mb-2">
      <Sparkles class="w-5 h-5 text-aqua-500" />
      <span class="text-sm font-medium text-aqua-600 dark:text-aqua-400 uppercase tracking-wide">
        Glossary
      </span>
    </div>
    <h1 class="text-4xl sm:text-5xl font-bold text-neutral-900 dark:text-white maritime-font">
      The language of sailing
    </h1>
    <p class="text-neutral-600 dark:text-neutral-300 mt-3 max-w-2xl text-lg">
      Every term, from bow to stern. Hover any glossary link anywhere in the app to learn the term —
      spend enough time reading the bubble and it counts toward your atlas rank.
    </p>
  </header>

  <!-- Search + filter bar -->
  <div class="flex flex-wrap gap-3">
    <div class="relative flex-1 min-w-[240px]">
      <Search class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400 pointer-events-none" />
      <input
        type="text"
        placeholder="Search terms, aliases, or definitions…"
        bind:value={search}
        class="w-full pl-10 pr-4 py-2.5 rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 text-neutral-900 dark:text-white placeholder-neutral-400 focus:outline-none focus:border-ocean-500 transition-colors"
      />
    </div>

    <div class="flex gap-2 flex-wrap">
      <button
        type="button"
        onclick={() => (selectedRarity = null)}
        class="px-3 py-1.5 text-xs rounded-full border transition-colors
          {selectedRarity === null
            ? 'border-ocean-500 bg-ocean-100 dark:bg-ocean-950/40 text-ocean-700 dark:text-ocean-300'
            : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:border-neutral-300'}"
      >
        All
      </button>
      {#each [0, 1, 2, 3] as r}
        <button
          type="button"
          onclick={() => (selectedRarity = r)}
          class="px-3 py-1.5 text-xs rounded-full border transition-colors
            {selectedRarity === r
              ? rarityClass(r) + ' border-transparent'
              : 'border-neutral-200 dark:border-neutral-800 text-neutral-600 dark:text-neutral-400 hover:border-neutral-300'}"
        >
          {rarityLabel(r)}
        </button>
      {/each}
    </div>
  </div>

  {#if loading && allTerms.length === 0}
    <div class="flex items-center justify-center py-20" in:fade>
      <Loader2 class="w-6 h-6 text-ocean-500 animate-spin mr-2" />
      <span class="text-neutral-600 dark:text-neutral-300">Loading glossary…</span>
    </div>
  {:else if filtered.length === 0}
    <div class="text-center py-16 text-neutral-500 dark:text-neutral-400">
      <BookOpen class="w-12 h-12 mx-auto mb-3 opacity-50" />
      <p>No terms match that search.</p>
    </div>
  {:else}
    <div class="text-sm text-neutral-500 dark:text-neutral-400">
      {filtered.length} of {allTerms.length} terms
    </div>
    {#each byLetter as [letter, terms]}
      <section class="space-y-3">
        <h2 class="text-3xl font-bold text-ocean-500 dark:text-ocean-400 maritime-font border-b border-neutral-200 dark:border-neutral-800 pb-2">
          {letter}
        </h2>
        <div class="grid grid-cols-1 md:grid-cols-2 gap-3">
          {#each terms as term (term.id)}
            <div class="rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4">
              <div class="flex items-start justify-between gap-3">
                <div class="flex-1 min-w-0">
                  <h3 class="font-semibold text-neutral-900 dark:text-white maritime-font">
                    {term.term}
                    {#if term.pronunciation}
                      <span class="font-normal text-xs text-neutral-500 italic ml-1">
                        ({term.pronunciation})
                      </span>
                    {/if}
                  </h3>
                  <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1 leading-relaxed">
                    {term.shortDefinition}
                  </p>
                  {#if term.aliases.length > 0}
                    <div class="text-xs text-neutral-500 dark:text-neutral-500 mt-2">
                      Also: {term.aliases.join(', ')}
                    </div>
                  {/if}
                </div>
                <span class="text-[10px] px-2 py-0.5 rounded-full {rarityClass(term.rarity)} font-medium uppercase tracking-wider flex-shrink-0">
                  {rarityLabel(term.rarity)}
                </span>
              </div>
              {#if term.linkedCodexEntrySlug}
                <a
                  href={`/app/atlas/entry/${term.linkedCodexEntrySlug}`}
                  class="inline-flex items-center gap-1 text-xs text-ocean-600 dark:text-ocean-400 hover:underline mt-3"
                >
                  <BookOpen class="w-3 h-3" />
                  Read the chapter
                </a>
              {/if}
            </div>
          {/each}
        </div>
      </section>
    {/each}
  {/if}
</div>
