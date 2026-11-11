<script lang="ts">
  /**
   * Global floating glossary popup — mounts ONCE in the app layout
   * and intercepts hover events on any `.atlas-glossary-link` element
   * anywhere in the DOM (including inside {@html} rendered article
   * bodies where Svelte components can't be used).
   *
   * Shows the same rich definition card that GlossaryTermChip shows,
   * but positioned dynamically near the hovered element. Fires the
   * "learned" XP event after 600ms dwell, same as the chip.
   *
   * This is the bridge between the marked extension (which injects
   * <a class="atlas-glossary-link" data-slug="..." data-def="...">)
   * and the rich interactive glossary experience.
   */
  import { onMount } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import { BookOpen, ExternalLink, Sparkles } from '@lucide/svelte';
  import { atlasStore } from '$lib/stores/atlasStore.svelte';
  import type { GlossaryTermDto } from '$lib/types/atlas';

  let visible = $state(false);
  let term = $state<GlossaryTermDto | null>(null);
  let x = $state(0);
  let y = $state(0);
  let learned = $state(false);
  let dwellTimer: ReturnType<typeof setTimeout> | null = null;
  let hideTimer: ReturnType<typeof setTimeout> | null = null;
  let popupEl: HTMLDivElement | undefined = $state();

  // Lookup from the global glossary store
  const glossaryBySlug = $derived.by(() => {
    const map = new Map<string, GlossaryTermDto>();
    for (const t of atlasStore.glossary) {
      map.set(t.slug, t);
    }
    return map;
  });

  function showPopup(el: HTMLElement) {
    const slug = el.getAttribute('data-slug');
    if (!slug) return;

    const foundTerm = glossaryBySlug.get(slug);
    if (!foundTerm) return;

    if (hideTimer) { clearTimeout(hideTimer); hideTimer = null; }

    term = foundTerm;
    learned = false;

    // Position near the element
    const rect = el.getBoundingClientRect();
    x = rect.left + rect.width / 2;
    y = rect.bottom + 8;

    // Keep popup on screen
    const popupWidth = 320;
    if (x + popupWidth / 2 > window.innerWidth) {
      x = window.innerWidth - popupWidth / 2 - 16;
    }
    if (x - popupWidth / 2 < 0) {
      x = popupWidth / 2 + 16;
    }
    // If too close to bottom, show above
    if (y + 200 > window.innerHeight) {
      y = rect.top - 8;
    }

    visible = true;

    if (dwellTimer) clearTimeout(dwellTimer);
    dwellTimer = setTimeout(() => {
      if (term) {
        atlasStore
          .recordGlossaryHover(term.slug)
          .then((wasNew) => {
            if (wasNew) learned = true;
          })
          .catch(() => {
            // Best-effort hover telemetry; do not surface failures to the user.
          });
      }
    }, 600);
  }

  function scheduleHide() {
    if (dwellTimer) { clearTimeout(dwellTimer); dwellTimer = null; }
    // Delay hide so user can move mouse into the popup itself
    hideTimer = setTimeout(() => {
      visible = false;
      term = null;
      learned = false;
    }, 200);
  }

  function cancelHide() {
    if (hideTimer) { clearTimeout(hideTimer); hideTimer = null; }
  }

  function findGlossaryLink(e: Event): HTMLElement | null {
    const node = e.target instanceof Element ? e.target : null;
    const target = node?.closest('.atlas-glossary-link');
    return target instanceof HTMLElement ? target : null;
  }

  function handleMouseEnter(e: Event) {
    const target = findGlossaryLink(e);
    if (target) {
      showPopup(target);
    }
  }

  function handleMouseLeave(e: Event) {
    const target = findGlossaryLink(e);
    if (target) {
      scheduleHide();
    }
  }

  // Prevent click from navigating — show popup instead.
  // Only navigate if user clicks "Read the full chapter" inside the popup.
  function handleClick(e: Event) {
    const target = findGlossaryLink(e);
    if (target) {
      e.preventDefault();
      showPopup(target);
    }
  }

  onMount(() => {
    // Event delegation — listen on the document for all glossary links
    document.addEventListener('mouseenter', handleMouseEnter, true);
    document.addEventListener('mouseleave', handleMouseLeave, true);
    document.addEventListener('click', handleClick, true);

    return () => {
      document.removeEventListener('mouseenter', handleMouseEnter, true);
      document.removeEventListener('mouseleave', handleMouseLeave, true);
      document.removeEventListener('click', handleClick, true);
      if (dwellTimer) clearTimeout(dwellTimer);
      if (hideTimer) clearTimeout(hideTimer);
    };
  });

  const rarityColor = $derived.by(() => {
    if (!term) return '';
    switch (term.rarity) {
      case 0: return 'text-ocean-600 dark:text-ocean-400';
      case 1: return 'text-aqua-600 dark:text-aqua-400';
      case 2: return 'text-coral-600 dark:text-coral-400';
      case 3: return 'text-sunset-600 dark:text-sunset-400';
      default: return 'text-ocean-600 dark:text-ocean-400';
    }
  });

  const rarityLabel = $derived.by(() => {
    if (!term) return '';
    return ['Common', 'Uncommon', 'Rare', 'Legendary'][term.rarity] ?? 'Common';
  });
</script>

{#if visible && term}
  <!-- svelte-ignore a11y_no_static_element_interactions -->
  <div
    bind:this={popupEl}
    class="fixed z-[100] w-80 rounded-xl border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-900 shadow-2xl"
    style="left: {x}px; top: {y}px; transform: translateX(-50%);"
    onmouseenter={cancelHide}
    onmouseleave={scheduleHide}
    in:fly={{ y: 4, duration: 150 }}
    out:fade={{ duration: 100 }}
  >
    <div class="p-4">
      <!-- Term header -->
      <div class="flex items-start justify-between gap-2 mb-2">
        <div>
          <h4 class="font-bold text-neutral-900 dark:text-white maritime-font text-base">
            {term.term}
          </h4>
          {#if term.pronunciation}
            <span class="text-xs text-neutral-500 dark:text-neutral-400 italic">
              ({term.pronunciation})
            </span>
          {/if}
        </div>
        <span class="text-[9px] px-1.5 py-0.5 rounded-full font-semibold uppercase tracking-wider {rarityColor} bg-neutral-100 dark:bg-neutral-800 flex-shrink-0">
          {rarityLabel}
        </span>
      </div>

      <!-- Definition -->
      <p class="text-sm text-neutral-700 dark:text-neutral-300 leading-relaxed mb-3">
        {term.shortDefinition}
      </p>

      {#if term.longDefinition}
        <p class="text-xs text-neutral-600 dark:text-neutral-400 leading-relaxed mb-3 border-t border-neutral-100 dark:border-neutral-800 pt-2">
          {term.longDefinition}
        </p>
      {/if}

      <!-- Actions -->
      <div class="flex items-center gap-3">
        {#if term.linkedCodexEntrySlug}
          <a
            href={`/app/atlas/entry/${term.linkedCodexEntrySlug}`}
            class="inline-flex items-center gap-1.5 text-xs font-medium text-ocean-600 dark:text-ocean-400 hover:text-ocean-700 dark:hover:text-ocean-300 transition-colors"
          >
            <BookOpen class="w-3.5 h-3.5" />
            Read the full chapter
            <ExternalLink class="w-3 h-3" />
          </a>
        {:else}
          <a
            href="/app/atlas/glossary"
            class="inline-flex items-center gap-1.5 text-xs text-neutral-500 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 transition-colors"
          >
            <BookOpen class="w-3.5 h-3.5" />
            Browse glossary
          </a>
        {/if}
      </div>

      <!-- Learned badge -->
      {#if learned}
        <div class="mt-2 pt-2 border-t border-neutral-100 dark:border-neutral-800 flex items-center gap-1.5" in:fade>
          <Sparkles class="w-3.5 h-3.5 text-sunset-500" />
          <span class="text-[10px] uppercase tracking-wider text-sunset-600 dark:text-sunset-400 font-bold">
            Term learned · +XP
          </span>
        </div>
      {/if}
    </div>
  </div>
{/if}
