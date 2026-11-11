<script lang="ts">
  /**
   * Add Dream Boat modal — iteration 2 add flow for the Dream Boats tab.
   *
   * Lets the user search the boat model catalog, pick a make/model, and
   * register it as a dream. The backend auto-creates a DreamBoatWatch alert
   * subscription so new matching listings fire notifications.
   *
   * Props:
   *  - `open` — bindable boolean, controls visibility
   *  - `onadded` — callback fired after a successful add, receives the boat
   */

  import { fly, scale } from 'svelte/transition';
  import { Search, Sparkles, X as CloseIcon, Loader2, CheckCircle2 } from '@lucide/svelte';
  import { apiService } from '$lib/services/apiService';
  import { boatStore } from '$lib/stores/boatStore.svelte';
  import { journeyStore } from '$lib/stores/journeyStore.svelte';
  import { toastStore } from '$lib/stores/toastStore.svelte';
  import type { Boat } from '$lib/types/boat';
  import { focusTrap } from '$lib/actions/focusTrap';

  let {
    open = $bindable(false),
    onadded
  }: {
    open?: boolean;
    onadded?: (boat: Boat) => void;
  } = $props();

  let query = $state('');
  let results = $state<Boat[]>([]);
  let searching = $state(false);
  let addingId = $state<number | null>(null);
  let debounceTimer: ReturnType<typeof setTimeout> | null = null;

  // Debounced search against /api/boats — uses the existing searchBoats API
  // so we don't need a dedicated dream-boat picker endpoint.
  $effect(() => {
    const q = query.trim();
    if (debounceTimer) clearTimeout(debounceTimer);
    if (q.length < 2) {
      results = [];
      searching = false;
      return;
    }
    searching = true;
    debounceTimer = setTimeout(async () => {
      try {
        const res = await apiService.searchBoats({ query: q, pageSize: 10 });
        if (res.success && res.data) {
          results = (res.data.items ?? []).slice(0, 10);
        } else {
          results = [];
        }
      } finally {
        searching = false;
      }
    }, 250);
  });

  async function addDream(boat: Boat) {
    if (addingId != null) return;
    addingId = boat.id;
    try {
      await boatStore.toggleBoatModelFavorite(boat.id);
      toastStore.success('Dream boat added', `${boat.make ?? ''} ${boat.model ?? ''} — we'll alert you when one appears.`.trim());
      onadded?.(boat);
      // Refresh the dream list so the new entry shows up immediately.
      await journeyStore.loadDreamBoats();
      open = false;
      query = '';
      results = [];
    } catch (err) {
      toastStore.error('Could not add dream boat', err instanceof Error ? err.message : 'Unknown error');
    } finally {
      addingId = null;
    }
  }

  function close() {
    open = false;
  }

  function handleKeydown(e: KeyboardEvent) {
    if (e.key === 'Escape') close();
  }
</script>

<svelte:window onkeydown={handleKeydown} />

{#if open}
  <div
    class="fixed inset-0 z-[9999] flex items-start justify-center pt-[10vh] px-4"
    role="dialog"
    aria-modal="true"
    aria-labelledby="dream-boat-modal-title"
  >
    <!-- Backdrop -->
    <button
      type="button"
      class="absolute inset-0 bg-slate-950/70 backdrop-blur-sm"
      onclick={close}
      aria-label="Close dream boat picker"
    ></button>

    <!-- Panel -->
    <div
      class="relative w-full max-w-xl rounded-2xl
        bg-white dark:bg-neutral-900
        border border-amber-200 dark:border-amber-800/40
        shadow-[0_20px_60px_rgba(0,0,0,0.45)]
        overflow-hidden"
      in:scale={{ duration: 280, start: 0.92 }}
      tabindex="-1"
      use:focusTrap={open}
    >
      <!-- Header -->
      <div class="px-5 py-4 border-b border-border/60 dark:border-neutral-800/60 flex items-center gap-3
        bg-gradient-to-r from-amber-50 to-orange-50 dark:from-amber-950/30 dark:to-orange-950/20">
        <div class="shrink-0 w-9 h-9 rounded-xl bg-gradient-to-br from-amber-400 to-orange-500 text-white flex items-center justify-center shadow-depth-1">
          <Sparkles class="w-5 h-5" />
        </div>
        <div class="flex-1 min-w-0">
          <h2 id="dream-boat-modal-title" class="text-base font-bold text-neutral-900 dark:text-white" style="font-family: 'Cal Sans', Inter, sans-serif;">
            Add a dream boat
          </h2>
          <p class="text-[11px] text-neutral-600 dark:text-neutral-400">
            Pick a model and we'll watch the pipeline for matching listings.
          </p>
        </div>
        <button
          type="button"
          onclick={close}
          class="w-8 h-8 rounded-lg hover:bg-neutral-200/60 dark:hover:bg-neutral-800 flex items-center justify-center"
          aria-label="Close"
        >
          <CloseIcon class="w-4 h-4 text-neutral-600 dark:text-neutral-400" />
        </button>
      </div>

      <!-- Search input -->
      <div class="p-4 border-b border-border/40 dark:border-neutral-800/40">
        <div class="relative">
          <Search class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400" />
          <!-- svelte-ignore a11y_autofocus -->
          <input
            type="search"
            autofocus
            bind:value={query}
            placeholder="Try 'Catalina 36', 'Valiant 40', 'Island Packet'…"
            class="w-full pl-9 pr-3 py-2.5 rounded-xl border border-border/60 dark:border-neutral-700/50
              bg-background dark:bg-neutral-950 text-sm
              focus:outline-none focus:ring-2 focus:ring-amber-400"
          />
        </div>
      </div>

      <!-- Results -->
      <div class="max-h-[50vh] overflow-y-auto">
        {#if searching}
          <div class="px-5 py-8 flex items-center justify-center text-neutral-600 dark:text-neutral-400 text-sm">
            <Loader2 class="w-4 h-4 animate-spin mr-2" />
            Searching…
          </div>
        {:else if query.trim().length < 2}
          <div class="px-5 py-8 text-center text-neutral-600 dark:text-neutral-400 text-sm">
            Start typing a make or model to search the catalog.
          </div>
        {:else if results.length === 0}
          <div class="px-5 py-8 text-center text-neutral-600 dark:text-neutral-400 text-sm">
            No models found. Try a different search term.
          </div>
        {:else}
          <div class="divide-y divide-border/40 dark:divide-neutral-800/40">
            {#each results as boat, i (boat.id)}
              {@const isFav = boatStore.favoriteBoatModels.includes(boat.id.toString())}
              <button
                type="button"
                disabled={addingId === boat.id || isFav}
                onclick={() => addDream(boat)}
                class="w-full text-left px-5 py-3 hover:bg-amber-50/60 dark:hover:bg-amber-950/20
                  transition-colors flex items-center gap-3 disabled:opacity-60 disabled:cursor-not-allowed"
                in:fly={{ y: 4, duration: 180, delay: i * 20 }}
              >
                <div class="flex-1 min-w-0">
                  <div class="text-sm font-semibold text-neutral-900 dark:text-white truncate">
                    {boat.make ?? ''} {boat.model ?? ''}
                  </div>
                  <div class="text-[11px] text-neutral-600 dark:text-neutral-400">
                    {#if boat.lengthOverall}<span>{boat.lengthOverall} ft</span>{/if}
                    {#if boat.lengthOverall && boat.rigType}<span class="mx-1">·</span>{/if}
                    {#if boat.rigType}<span>{boat.rigType}</span>{/if}
                  </div>
                </div>
                {#if isFav}
                  <div class="shrink-0 flex items-center gap-1 text-[11px] text-emerald-600 dark:text-emerald-400 font-semibold">
                    <CheckCircle2 class="w-3.5 h-3.5" />
                    Already dreamed
                  </div>
                {:else if addingId === boat.id}
                  <Loader2 class="w-4 h-4 animate-spin text-amber-500" />
                {:else}
                  <div class="shrink-0 px-2 py-1 rounded-lg bg-amber-700 text-white text-xs font-bold">
                    + Add
                  </div>
                {/if}
              </button>
            {/each}
          </div>
        {/if}
      </div>
    </div>
  </div>
{/if}
