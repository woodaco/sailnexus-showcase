<script lang="ts">
  /**
   * Bespoke 404 for unknown /app/* paths.
   *
   * SvelteKit only invokes the framework error boundary when a load
   * function throws. A bare `goto('/app/does-not-exist')` resolves
   * without any explicit 404 surface — historically the user saw a
   * blank screen. This catch-all matches anything under /app that no
   * other route claims and gives the user:
   *   - a clear "this page doesn't exist" message
   *   - a search box that hands off to the global Bosun search
   *   - a list of suggested destinations within the app
   *
   * The route param is `missing` — `[...missing]` — so the attempted
   * path is rendered back for context.
   */

  import { page } from '$app/stores';
  import { goto } from '$app/navigation';
  import {
    Compass,
    Home,
    Search,
    Heart,
    Bell,
    BookOpen,
    Sailboat,
    LifeBuoy
  } from '@lucide/svelte';

  let query = $state('');

  const attemptedPath = $derived($page.params.missing ?? '');

  type Suggestion = { href: string; label: string; description: string; icon: typeof Compass };

  const suggestions: Suggestion[] = [
    {
      href: '/app',
      label: 'Dashboard',
      description: 'Your saved boats, alerts, and recent activity.',
      icon: Home
    },
    {
      href: '/app/boat-listings',
      label: 'Browse boats',
      description: 'Search and filter every listing in the index.',
      icon: Sailboat
    },
    {
      href: '/app/favorites',
      label: 'Favorites',
      description: 'Boats you have starred for later.',
      icon: Heart
    },
    {
      href: '/app/alerts',
      label: 'Alerts',
      description: 'Saved searches and price-drop notifications.',
      icon: Bell
    },
    {
      href: '/app/atlas',
      label: 'The Sailing Atlas',
      description: 'Knowledge codex, glossary, and interactive labs.',
      icon: BookOpen
    },
    {
      href: '/app/help',
      label: 'Help & support',
      description: 'Documentation and contact options.',
      icon: LifeBuoy
    }
  ];

  function handleSearch(event: SubmitEvent) {
    event.preventDefault();
    const trimmed = query.trim();
    if (!trimmed) return;
    void goto(`/app/boat-listings?q=${encodeURIComponent(trimmed)}`);
  }
</script>

<svelte:head>
  <title>Page not found — SailNexus</title>
  <meta name="robots" content="noindex" />
</svelte:head>

<div class="container-narrow py-12 sm:py-16" data-route-status="404">
  <div class="text-center mb-10">
    <div class="inline-flex items-center justify-center w-16 h-16 rounded-2xl bg-gradient-to-br from-ocean-500 to-aqua-400 text-white shadow-md mb-5">
      <Compass class="w-8 h-8" />
    </div>
    <span class="block text-6xl sm:text-7xl font-bold text-ocean-600 dark:text-ocean-400 maritime-font mb-2">
      404
    </span>
    <h1 class="text-2xl sm:text-3xl font-semibold text-neutral-900 dark:text-white mb-3 maritime-font">
      Off the chart
    </h1>
    <p class="text-neutral-600 dark:text-neutral-400 max-w-lg mx-auto">
      We couldn't find a page at
      {#if attemptedPath}
        <code class="px-1.5 py-0.5 rounded bg-neutral-100 dark:bg-neutral-800 text-neutral-800 dark:text-neutral-200 font-mono text-sm break-all">/app/{attemptedPath}</code>.
      {:else}
        that location.
      {/if}
      Try a search, or pick a destination below.
    </p>
  </div>

  <form onsubmit={handleSearch} class="max-w-xl mx-auto mb-10" role="search" aria-label="Search SailNexus">
    <label for="missing-search" class="sr-only">Search boats</label>
    <div class="relative">
      <Search class="absolute left-3 top-1/2 -translate-y-1/2 w-5 h-5 text-neutral-400" aria-hidden="true" />
      <input
        id="missing-search"
        type="search"
        bind:value={query}
        placeholder="Search boats by make, model, or keyword…"
        class="w-full pl-10 pr-28 py-3 rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 text-neutral-900 dark:text-white placeholder-neutral-400 focus:outline-none focus:ring-2 focus:ring-ocean-500 focus:border-transparent"
      />
      <button
        type="submit"
        disabled={!query.trim()}
        class="absolute right-1.5 top-1/2 -translate-y-1/2 px-4 py-2 rounded-lg bg-ocean-600 hover:bg-ocean-700 text-white text-sm font-medium transition-colors disabled:opacity-50 disabled:cursor-not-allowed"
      >
        Search
      </button>
    </div>
  </form>

  <section aria-label="Suggested destinations">
    <h2 class="text-sm font-medium uppercase tracking-wide text-neutral-500 dark:text-neutral-400 mb-3 text-center">
      Or try one of these
    </h2>
    <ul class="grid grid-cols-1 sm:grid-cols-2 gap-3 list-none p-0">
      {#each suggestions as item (item.href)}
        {@const Icon = item.icon}
        <li>
          <a
            href={item.href}
            class="flex items-start gap-3 p-4 rounded-xl border border-neutral-200 dark:border-neutral-800 bg-white dark:bg-neutral-900 hover:border-ocean-300 dark:hover:border-ocean-700 hover:shadow-md transition-all no-underline"
          >
            <div class="flex-shrink-0 w-10 h-10 rounded-lg bg-ocean-50 dark:bg-ocean-950/40 text-ocean-600 dark:text-ocean-300 flex items-center justify-center">
              <Icon class="w-5 h-5" aria-hidden="true" />
            </div>
            <div class="min-w-0">
              <div class="font-semibold text-neutral-900 dark:text-white">{item.label}</div>
              <div class="text-sm text-neutral-600 dark:text-neutral-400">{item.description}</div>
            </div>
          </a>
        </li>
      {/each}
    </ul>
  </section>
</div>
