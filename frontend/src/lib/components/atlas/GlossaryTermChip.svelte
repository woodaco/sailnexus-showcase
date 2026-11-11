<script lang="ts">
  /**
   * An inline wrapper for a known glossary term. Renders the wrapped
   * children as an underlined span and, on hover/focus, pops a card
   * with the term's short definition.
   *
   * Uses a ~600ms dwell before firing the "learned" signal back to
   * the store so casual mouseovers don't count.
   *
   * The popover uses `position: fixed` anchored to the trigger's
   * viewport rect so it escapes any ancestor `overflow-hidden` or
   * stacking context (e.g. the description Card clipping it behind
   * the right-side panels).
   */
  import type { Snippet } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import { BookOpen, ExternalLink } from '@lucide/svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import type { GlossaryTermDto } from '$lib/types/atlas';

  interface Props {
    term: GlossaryTermDto;
    children?: Snippet;
  }

  let { term, children }: Props = $props();

  const POPUP_WIDTH = 288; // w-72
  const POPUP_MAX_HEIGHT = 220;
  const GAP = 8;
  const VIEWPORT_MARGIN = 12;

  let hovered = $state(false);
  let learned = $state(false);
  let dwellTimer: ReturnType<typeof setTimeout> | null = null;
  let hideTimer: ReturnType<typeof setTimeout> | null = null;
  let triggerEl: HTMLSpanElement | undefined = $state();

  let popupLeft = $state(0);
  let popupTop = $state(0);
  let placeAbove = $state(true);

  function computePosition() {
    if (!triggerEl) return;
    const rect = triggerEl.getBoundingClientRect();
    const vw = window.innerWidth;
    const vh = window.innerHeight;

    const spaceAbove = rect.top;
    const spaceBelow = vh - rect.bottom;
    placeAbove = spaceAbove >= POPUP_MAX_HEIGHT + GAP || spaceAbove >= spaceBelow;

    popupTop = placeAbove ? rect.top - GAP : rect.bottom + GAP;

    let left = rect.left;
    if (left + POPUP_WIDTH > vw - VIEWPORT_MARGIN) {
      left = vw - POPUP_WIDTH - VIEWPORT_MARGIN;
    }
    if (left < VIEWPORT_MARGIN) left = VIEWPORT_MARGIN;
    popupLeft = left;
  }

  function handleEnter() {
    if (hideTimer) { clearTimeout(hideTimer); hideTimer = null; }
    computePosition();
    hovered = true;
    if (dwellTimer) clearTimeout(dwellTimer);
    dwellTimer = setTimeout(() => {
      atlasStore
        .recordGlossaryHover(term.slug)
        .then((wasNewly) => {
          if (wasNewly) learned = true;
        })
        .catch(() => {
          // Recording the hover is best-effort telemetry; failure must not
          // break the hover UI. Silent swallow is intentional.
        });
    }, 600);
  }

  function handleLeave() {
    if (dwellTimer) {
      clearTimeout(dwellTimer);
      dwellTimer = null;
    }
    if (hideTimer) clearTimeout(hideTimer);
    hideTimer = setTimeout(() => {
      hovered = false;
    }, 150);
  }

  function cancelHide() {
    if (hideTimer) { clearTimeout(hideTimer); hideTimer = null; }
  }

  function handleScrollOrResize() {
    if (hovered) hovered = false;
  }

  const rarityColor = $derived(() => {
    switch (term.rarity) {
      case 0:
        return 'text-ocean-600 dark:text-ocean-400';
      case 1:
        return 'text-aqua-600 dark:text-aqua-400';
      case 2:
        return 'text-coral-600 dark:text-coral-400';
      case 3:
        return 'text-sunset-600 dark:text-sunset-400';
      default:
        return 'text-ocean-600 dark:text-ocean-400';
    }
  });
</script>

<svelte:window onscroll={handleScrollOrResize} onresize={handleScrollOrResize} />

<span
  bind:this={triggerEl}
  class="relative inline-block"
  onmouseenter={handleEnter}
  onmouseleave={handleLeave}
  onfocusin={handleEnter}
  onfocusout={handleLeave}
  role="presentation"
>
  <span
    class="border-b border-dotted border-ocean-400/60 dark:border-ocean-500/60 cursor-help {rarityColor()}"
  >
    {@render children?.()}
  </span>
</span>

{#if hovered}
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <div
    class="fixed z-[100] w-72 max-w-[calc(100vw-1.5rem)] rounded-xl border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 p-3 shadow-2xl text-left"
    style="left: {popupLeft}px; top: {popupTop}px; {placeAbove ? 'transform: translateY(-100%);' : ''}"
    onmouseenter={cancelHide}
    onmouseleave={handleLeave}
    in:fly={{ y: placeAbove ? 4 : -4, duration: 150 }}
    out:fade={{ duration: 100 }}
  >
    <div class="flex items-start justify-between gap-2 mb-1">
      <span class="font-semibold text-neutral-900 dark:text-white maritime-font">
        {term.term}
      </span>
      {#if term.pronunciation}
        <span class="text-xs text-neutral-500 dark:text-neutral-400 italic">
          {term.pronunciation}
        </span>
      {/if}
    </div>
    <p class="text-xs text-neutral-600 dark:text-neutral-400 leading-relaxed">
      {term.shortDefinition}
    </p>
    {#if term.linkedCodexEntrySlug}
      <a
        href={`/app/atlas/entry/${term.linkedCodexEntrySlug}`}
        class="mt-2 inline-flex items-center gap-1 text-xs text-ocean-600 dark:text-ocean-400 hover:underline"
      >
        <BookOpen class="w-3 h-3" />
        Read the full chapter
        <ExternalLink class="w-3 h-3" />
      </a>
    {/if}
    {#if learned}
      <div class="mt-2 text-[10px] uppercase tracking-wider text-sunset-600 dark:text-sunset-400 font-semibold">
        ⚓ Term learned
      </div>
    {/if}
  </div>
{/if}
