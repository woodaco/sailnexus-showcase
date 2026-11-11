<script lang="ts">
  /**
   * Dream Boats view — the sixth tab in the voyage switcher (iteration 2
   * addition, scoped inside the voyage page per user preference).
   *
   * Lists every boat MODEL the user has favorited (via UserFavoriteBoat),
   * shows matching listings that arrived via DreamBoatListingMatched events,
   * and exposes an add-dream flow so users can build their hunt list.
   */

  import { fly } from 'svelte/transition';
  import { goto } from '$app/navigation';
  import { Sparkles, ChevronRight, Bell, BellOff, Loader2 } from '@lucide/svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import JourneyAddDreamBoatModal from './JourneyAddDreamBoatModal.svelte';

  const dreams = $derived(journeyStore.dreamBoats);
  const loading = $derived(journeyStore.dreamBoatsLoading);

  let addModalOpen = $state(false);

  function formatCurrency(value: number | null, currency: string | null): string {
    if (value == null) return 'Price on request';
    const symbol = currency === 'EUR' ? '€' : currency === 'GBP' ? '£' : '$';
    return `${symbol}${value.toLocaleString()}`;
  }

  function openListing(boatListingId: number) {
    goto(`/app/boat-listings/${boatListingId}`);
  }

  function timeAgo(iso: string): string {
    const ms = Date.now() - new Date(iso).getTime();
    const days = Math.floor(ms / 86_400_000);
    if (days < 1) return 'today';
    if (days === 1) return 'yesterday';
    if (days < 7) return `${days}d ago`;
    if (days < 30) return `${Math.floor(days / 7)}w ago`;
    return `${Math.floor(days / 30)}mo ago`;
  }
</script>

<div class="space-y-4" data-testid="journey-dream-boats-view">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <div class="flex items-center gap-2 mb-1">
        <Sparkles class="w-5 h-5 text-amber-500 dark:text-amber-400" />
        <h2
          class="text-lg font-bold text-neutral-900 dark:text-white"
          style="font-family: 'Cal Sans', Inter, sans-serif;"
        >
          Dream boats
        </h2>
      </div>
      <p class="text-sm text-neutral-600 dark:text-neutral-400">
        Models you're searching for. We'll let you know when a matching listing appears in the aggregation pipeline.
      </p>
    </div>
    <button
      type="button"
      onclick={() => (addModalOpen = true)}
      class="px-4 py-2 rounded-xl bg-gradient-to-r from-amber-500 to-orange-500 text-white
        text-sm font-semibold shadow-depth-1 hover:shadow-depth-2 transition-all"
    >
      + Add a dream boat
    </button>
  </div>

  <JourneyAddDreamBoatModal bind:open={addModalOpen} />

  {#if loading}
    <div class="rounded-2xl border border-border/60 dark:border-neutral-700/50 bg-card dark:bg-neutral-900/60 p-12 flex items-center justify-center">
      <Loader2 class="w-6 h-6 animate-spin text-amber-500" />
      <span class="ml-3 text-sm text-neutral-600 dark:text-neutral-400">Loading your dream list…</span>
    </div>
  {:else if dreams.length === 0}
    <div
      class="rounded-2xl border-2 border-dashed border-amber-200 dark:border-amber-800/40
        bg-gradient-to-br from-amber-50/60 via-white to-orange-50/40
        dark:from-amber-950/20 dark:via-neutral-950 dark:to-orange-950/10
        p-10 text-center"
    >
      <div class="w-16 h-16 mx-auto mb-4 rounded-2xl bg-gradient-to-br from-amber-400 to-orange-500
          flex items-center justify-center shadow-depth-1">
        <Sparkles class="w-8 h-8 text-white" />
      </div>
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white mb-2">
        What boat are you dreaming of?
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 max-w-md mx-auto mb-5">
        Pick a model — a Catalina 36, a Valiant 40, an Island Packet 38 — and we'll let you know when one appears, even if it's priced out of reach today.
      </p>
      <button
        type="button"
        onclick={() => (addModalOpen = true)}
        class="px-6 py-2.5 rounded-xl bg-gradient-to-r from-amber-500 to-orange-500 text-white font-semibold shadow-depth-1 hover:shadow-depth-2 transition-all"
      >
        Pick a dream boat
      </button>
    </div>
  {:else}
    <div class="grid grid-cols-1 md:grid-cols-2 gap-4">
      {#each dreams as dream, i (dream.id)}
        <div
          class="rounded-2xl border border-border/60 dark:border-neutral-700/50
            bg-card dark:bg-neutral-900/60 backdrop-blur-sm shadow-depth-1
            hover:shadow-depth-2 transition-all overflow-hidden"
          in:fly={{ y: 10, duration: 280, delay: Math.min(i * 40, 320) }}
        >
          <!-- Dream header -->
          <div class="flex items-start gap-3 p-4">
            <div class="shrink-0 w-16 h-16 rounded-xl overflow-hidden bg-gradient-to-br from-amber-100 to-orange-100 dark:from-amber-950/60 dark:to-orange-950/50 flex items-center justify-center">
              {#if dream.thumbnailUrl}
                <img src={dream.thumbnailUrl} alt="{dream.make} {dream.model ?? ''}" class="w-full h-full object-cover" loading="lazy" />
              {:else}
                <Sparkles class="w-6 h-6 text-amber-600 dark:text-amber-400" />
              {/if}
            </div>
            <div class="flex-1 min-w-0">
              <h3
                class="text-base font-bold text-neutral-900 dark:text-white truncate"
                style="font-family: 'Cal Sans', Inter, sans-serif;"
              >
                {dream.make}
                {#if dream.model}<span class="text-neutral-600 dark:text-neutral-400 font-normal"> {dream.model}</span>{/if}
              </h3>
              <div class="flex items-center gap-2 mt-1 text-[11px] text-neutral-600 dark:text-neutral-400">
                {#if dream.alertEnabled}
                  <span class="flex items-center gap-1 text-amber-600 dark:text-amber-400">
                    <Bell class="w-3 h-3" />
                    Alerts on
                  </span>
                {:else}
                  <span class="flex items-center gap-1">
                    <BellOff class="w-3 h-3" />
                    Alerts off
                  </span>
                {/if}
                <span>· Added {timeAgo(dream.createdAt)}</span>
              </div>
            </div>
          </div>

          <!-- Recent matches -->
          {#if dream.recentMatches.length > 0}
            <div class="border-t border-border/40 dark:border-neutral-800/60 bg-neutral-50/60 dark:bg-neutral-900/40 px-4 py-3">
              <div class="text-[10px] uppercase tracking-wider text-neutral-600 dark:text-neutral-400 font-semibold mb-2">
                Recent matches
              </div>
              <div class="space-y-1.5">
                {#each dream.recentMatches as match (match.boatListingId)}
                  <button
                    type="button"
                    aria-label={`Open listing ${match.title}`}
                    onclick={() => openListing(match.boatListingId)}
                    class="w-full text-left flex items-center gap-2 px-2 py-1.5 rounded-lg
                      hover:bg-amber-100/50 dark:hover:bg-amber-950/30
                      transition-colors group"
                  >
                    <div class="flex-1 min-w-0">
                      <div class="text-xs font-semibold text-neutral-800 dark:text-neutral-200 truncate">
                        {match.title}
                      </div>
                      <div class="text-[10px] text-neutral-600 dark:text-neutral-400">
                        {formatCurrency(match.price, match.currency)}
                        {#if match.location} · {match.location}{/if}
                        · {timeAgo(match.listedAt)}
                      </div>
                    </div>
                    <ChevronRight class="w-3.5 h-3.5 text-neutral-400 group-hover:text-amber-500 transition-colors" />
                  </button>
                {/each}
              </div>
            </div>
          {:else}
            <div class="border-t border-border/40 dark:border-neutral-800/60 px-4 py-2.5 text-[11px] text-neutral-600 dark:text-neutral-400 italic">
              No matches yet — we'll alert you the moment one appears.
            </div>
          {/if}
        </div>
      {/each}
    </div>
  {/if}
</div>
