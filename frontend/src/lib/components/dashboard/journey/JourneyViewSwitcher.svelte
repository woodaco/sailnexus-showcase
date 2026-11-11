<script lang="ts">
  import { Ship, MapPin, BookOpen, Trophy, GraduationCap } from '@lucide/svelte';
  import { journeyStore, type JourneyView } from '$lib/stores/journeyStore.svelte';
  import { goto } from '$app/navigation';

  const activeView = $derived(journeyStore.activeView);

  const views: Array<{ id: JourneyView; label: string; icon: typeof Ship }> = [
    { id: 'boats', label: 'The Boats', icon: Ship },
    { id: 'ports', label: 'The Ports', icon: MapPin },
    { id: 'story', label: 'The Story', icon: BookOpen },
    { id: 'rewards', label: 'Rewards', icon: Trophy }
  ];

  function select(id: JourneyView) {
    journeyStore.setView(id);
  }
</script>

<div
  class="inline-flex items-center gap-1 p-1 rounded-xl
    bg-card dark:bg-neutral-900/60 border border-border/60 dark:border-neutral-700/50
    shadow-depth-1"
  role="tablist"
  data-testid="journey-view-switcher"
>
  {#each views as view}
    {@const Icon = view.icon}
    <button
      type="button"
      role="tab"
      aria-selected={activeView === view.id}
      onclick={() => select(view.id)}
      class="flex items-center gap-2 px-4 py-2 rounded-lg text-sm font-medium
        transition-all duration-300
        focus-visible:ring-2 focus-visible:ring-ocean-400 focus-visible:outline-none
        {activeView === view.id
          ? 'bg-gradient-to-r from-ocean-600 to-aqua-500 text-white shadow-ocean-lg'
          : 'text-neutral-600 dark:text-neutral-400 hover:text-ocean-600 dark:hover:text-ocean-400 hover:bg-neutral-100/50 dark:hover:bg-neutral-800/50'}"
    >
      <Icon class="w-4 h-4" />
      <span>{view.label}</span>
    </button>
  {/each}

  <!-- Atlas remains its own top-level tab at /app/atlas; this is a deep-link
       so users don't lose it when browsing from the Voyage page. -->
  <button
    type="button"
    onclick={() => goto('/app/atlas')}
    class="ml-1 flex items-center gap-2 px-4 py-2 rounded-lg text-sm font-medium
      text-sunset-600 dark:text-sunset-400 hover:text-sunset-700 dark:hover:text-sunset-300
      hover:bg-sunset-50 dark:hover:bg-sunset-950/30
      transition-all duration-300
      focus-visible:ring-2 focus-visible:ring-sunset-400 focus-visible:outline-none"
    aria-label="Open the Sailing Atlas knowledge base and learning hub"
  >
    <GraduationCap class="w-4 h-4" />
    <span>Atlas →</span>
  </button>
</div>
