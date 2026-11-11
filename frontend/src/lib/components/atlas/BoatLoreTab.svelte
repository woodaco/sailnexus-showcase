<script lang="ts">
  /**
   * "Prepare to sail this boat" — the Atlas Lore tab injected into
   * boat detail pages. Loads codex entries matched by the boat's
   * rig/keel/hull/designer/builder and groups them by anchor kind.
   *
   * Pure-read component: drops into any boat detail page with just
   * the boat id.
   */
  import { fade, fly } from 'svelte/transition';
  import {
    Sparkles,
    BookOpen,
    Clock,
    Star,
    CheckCircle2,
    Loader2,
    AlertTriangle,
    Anchor,
    Ship,
    Compass
  } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import type { BoatLoreDto, CodexEntryCardDto } from '$lib/types/atlas';
  import { CodexDifficultyTierNames, CodexEntryStateKind } from '$lib/types/atlas';

  interface Props {
    boatId: number;
  }

  let { boatId }: Props = $props();

  let lore = $state<BoatLoreDto | null>(null);
  let loading = $state(true);
  let error = $state<string | null>(null);

  async function load(currentBoatId: number) {
    loading = true;
    error = null;
    try {
      const resp = await apiService.getAtlasLoreForBoat(currentBoatId);
      // Stale-result guard: if boatId changed while we were awaiting,
      // discard this response so a slow request for an old boat can't
      // overwrite the current boat's lore.
      if (currentBoatId !== boatId) return;
      if (resp.success && resp.data) {
        lore = resp.data;
      }
    } catch (err) {
      if (currentBoatId !== boatId) return;
      error = err instanceof Error ? err.message : 'Failed to load lore';
    } finally {
      if (currentBoatId === boatId) loading = false;
    }
  }

  $effect(() => {
    if (boatId) {
      void load(boatId);
    }
  });

  function iconForKind(kind: string): typeof Compass {
    switch (kind) {
      case 'rig':
        return Ship;
      case 'keel':
      case 'hull':
      case 'hull-material':
        return Anchor;
      case 'designer':
      case 'builder':
        return Compass;
      default:
        return BookOpen;
    }
  }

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

<div class="space-y-6">
  <header class="flex items-center gap-3">
    <div class="w-10 h-10 rounded-xl bg-gradient-to-br from-ocean-500 to-aqua-400 flex items-center justify-center text-white shadow-md">
      <Sparkles class="w-5 h-5" />
    </div>
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font">
        Prepare to sail this boat
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400">
        Curriculum matched to this boat's rig, keel, hull, and heritage.
      </p>
    </div>
  </header>

  {#if loading}
    <div class="flex items-center justify-center py-12" in:fade>
      <Loader2 class="w-5 h-5 text-ocean-500 animate-spin mr-2" />
      <span class="text-sm text-neutral-600 dark:text-neutral-400">Matching chapters to this boat…</span>
    </div>
  {:else if error}
    <div class="flex items-start gap-3 p-4 rounded-xl bg-coral-50 dark:bg-coral-950/30 border border-coral-200 dark:border-coral-900">
      <AlertTriangle class="w-5 h-5 text-coral-600 dark:text-coral-400 flex-shrink-0 mt-0.5" />
      <div>
        <div class="font-medium text-coral-900 dark:text-coral-200">Couldn't load lore</div>
        <div class="text-sm text-coral-700 dark:text-coral-300 mt-0.5">{error}</div>
      </div>
    </div>
  {:else if lore && lore.sections.length === 0}
    <div class="text-center py-12 text-neutral-500 dark:text-neutral-400">
      <BookOpen class="w-10 h-10 mx-auto mb-3 opacity-50" />
      <p class="text-sm">No matching chapters yet — more content coming across all 15 pillars.</p>
      <a
        href="/app/atlas"
        class="inline-flex items-center gap-1 mt-3 text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
      >
        Browse the full atlas
      </a>
    </div>
  {:else if lore}
    {@const shownEntryIds = new Set()}
    {#each lore.sections as section, si (section.kind)}
      {@const Icon = iconForKind(section.kind)}
      {@const visibleEntries = section.entries.filter(e => {
        if (shownEntryIds.has(e.id)) return false;
        shownEntryIds.add(e.id);
        return true;
      })}
      {#if visibleEntries.length > 0}
        <section in:fly={{ y: 8, duration: 300, delay: si * 50 }}>
          <div class="flex items-center gap-2 mb-3">
            <div class="w-8 h-8 rounded-lg bg-ocean-100 dark:bg-ocean-950/40 flex items-center justify-center">
              <Icon class="w-4 h-4 text-ocean-600 dark:text-ocean-400" />
            </div>
            <h3 class="text-lg font-semibold text-neutral-900 dark:text-white maritime-font">
              {section.label}
            </h3>
          </div>

          <div class="grid grid-cols-1 md:grid-cols-2 gap-3">
            {#each visibleEntries as entry (entry.id)}
              {@const isRead = entry.userState >= CodexEntryStateKind.Read}
              {@const isMastered = entry.userState === CodexEntryStateKind.Mastered}
              <a
                href={`/app/atlas/entry/${entry.slug}`}
                class="group block rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 p-4 hover:border-ocean-300 dark:hover:border-ocean-700 hover:shadow-md transition-all"
              >
                <div class="flex items-start justify-between gap-3 mb-1">
                  <h4 class="font-semibold text-neutral-900 dark:text-white text-sm leading-tight">
                    {entry.title}
                  </h4>
                  {#if isMastered}
                    <Star class="w-4 h-4 text-sunset-500 fill-sunset-500 flex-shrink-0" />
                  {:else if isRead}
                    <CheckCircle2 class="w-4 h-4 text-ocean-500 flex-shrink-0" />
                  {/if}
                </div>
                <p class="text-xs text-neutral-600 dark:text-neutral-400 line-clamp-2">
                  {entry.summary}
                </p>
                <div class="flex items-center gap-2 mt-3 text-xs">
                  <span class="px-2 py-0.5 rounded-full {difficultyColor(entry.difficulty)} font-medium">
                    {CodexDifficultyTierNames[entry.difficulty]}
                  </span>
                  <span class="flex items-center gap-1 text-neutral-500 dark:text-neutral-400">
                    <Clock class="w-3 h-3" />
                    {entry.estimatedMinutes} min
                  </span>
                </div>
              </a>
            {/each}
          </div>
        </section>
      {/if}
    {/each}

    {#if lore.allEntries.length > 6}
      <a
        href="/app/atlas"
        class="inline-flex items-center gap-1 text-sm text-ocean-600 dark:text-ocean-400 hover:underline"
      >
        Browse the full atlas →
      </a>
    {/if}
  {/if}
</div>
