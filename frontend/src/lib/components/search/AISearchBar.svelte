<script lang="ts">
  import { Input } from '$lib/components/ui/input';
  import { Search, Clock, X } from '@lucide/svelte';
  import { logger } from '$lib/utils/logger';

  interface Props {
    placeholder?: string;
    debounceMs?: number;
    historyLimit?: number;
    storageKey?: string;
    onQuery: (query: string) => void;
  }

  let {
    placeholder = 'Search boats...',
    debounceMs = 350,
    historyLimit = 5,
    storageKey = 'sailnexus:ai-search-history',
    onQuery,
  }: Props = $props();

  const log = logger.scoped('AISearchBar');

  let value = $state('');
  let history = $state<string[]>([]);
  let showHistory = $state(false);
  let debounceTimer: ReturnType<typeof setTimeout> | null = null;

  function loadHistory(): string[] {
    if (typeof window === 'undefined') return [];
    try {
      const raw = window.localStorage.getItem(storageKey);
      if (!raw) return [];
      const parsed: unknown = JSON.parse(raw);
      if (!Array.isArray(parsed)) return [];
      return parsed.filter((q): q is string => typeof q === 'string').slice(0, historyLimit);
    } catch (err) {
      log.warn('Failed to load search history', { error: String(err) });
      return [];
    }
  }

  function saveHistory(next: string[]) {
    if (typeof window === 'undefined') return;
    try {
      window.localStorage.setItem(storageKey, JSON.stringify(next));
    } catch (err) {
      log.warn('Failed to save search history', { error: String(err) });
    }
  }

  function pushHistory(query: string) {
    const trimmed = query.trim();
    if (!trimmed) return;
    const deduped = [trimmed, ...history.filter((q) => q !== trimmed)].slice(0, historyLimit);
    history = deduped;
    saveHistory(deduped);
  }

  function fire(query: string) {
    onQuery(query);
    pushHistory(query);
  }

  $effect(() => {
    history = loadHistory();
  });

  function onInput(event: Event) {
    const next = (event.currentTarget as HTMLInputElement).value;
    value = next;
    if (debounceTimer) clearTimeout(debounceTimer);
    debounceTimer = setTimeout(() => {
      if (value.trim()) fire(value);
    }, debounceMs);
  }

  function onSubmit(event: SubmitEvent) {
    event.preventDefault();
    if (debounceTimer) clearTimeout(debounceTimer);
    if (value.trim()) fire(value);
    showHistory = false;
  }

  function pickHistory(q: string) {
    value = q;
    showHistory = false;
    fire(q);
  }

  function removeHistoryItem(event: MouseEvent | KeyboardEvent, q: string) {
    event.stopPropagation();
    const next = history.filter((entry) => entry !== q);
    history = next;
    saveHistory(next);
  }

  function onBlur() {
    setTimeout(() => (showHistory = false), 120);
  }
</script>

<form class="relative" onsubmit={onSubmit} role="search">
  <div class="relative">
    <Search class="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-neutral-400" />
    <Input
      type="search"
      class="pl-10"
      {placeholder}
      value={value}
      oninput={onInput}
      onfocus={() => (showHistory = true)}
      onblur={onBlur}
      aria-label="AI search"
      autocomplete="off"
    />
  </div>

  {#if showHistory && history.length > 0}
    <ul
      class="absolute z-30 mt-1 w-full overflow-hidden rounded-md border border-neutral-200 bg-white shadow-lg dark:border-neutral-800 dark:bg-neutral-900"
      role="listbox"
    >
      {#each history as item (item)}
        <li>
          <button
            type="button"
            class="flex w-full items-center justify-between gap-2 px-3 py-2 text-left text-sm hover:bg-neutral-50 dark:hover:bg-neutral-800"
            onmousedown={() => pickHistory(item)}
          >
            <span class="flex items-center gap-2 text-neutral-700 dark:text-neutral-200">
              <Clock class="h-3 w-3 text-neutral-400" />
              {item}
            </span>
            <span
              role="button"
              tabindex="-1"
              aria-label="Remove {item} from history"
              class="rounded p-1 text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700"
              onmousedown={(e) => removeHistoryItem(e, item)}
              onkeydown={(e) => {
                if (e.key === 'Enter' || e.key === ' ') removeHistoryItem(e, item);
              }}
            >
              <X class="h-3 w-3" />
            </span>
          </button>
        </li>
      {/each}
    </ul>
  {/if}
</form>
