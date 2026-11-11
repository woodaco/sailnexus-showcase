<script lang="ts">
  import { untrack, type Snippet } from 'svelte';

  interface FilterGroup {
    id: string;
    label: string;
    content: Snippet;
  }

  interface Props {
    groups: FilterGroup[];
    initialGroupId?: string;
  }

  let { groups, initialGroupId }: Props = $props();

  // Persist accumulated state per-group across switches.
  // Group state lifetime is the panel — switching tabs does NOT discard
  // values; consumers control their own values via bind:.
  let activeId = $state(untrack(() => initialGroupId ?? groups[0]?.id ?? ''));

  // Track which groups have been mounted so their state survives re-render.
  // We render every group but hide inactive ones — that way the inputs
  // and their bound values stay alive when the user switches back.
  function isActive(id: string): boolean {
    return id === activeId;
  }
</script>

<div class="flex flex-col gap-4">
  <div role="tablist" class="flex flex-wrap gap-2 border-b border-neutral-200 dark:border-neutral-800">
    {#each groups as group (group.id)}
      <button
        type="button"
        role="tab"
        aria-selected={isActive(group.id)}
        class="-mb-px border-b-2 px-3 py-2 text-sm font-medium transition-colors"
        class:border-blue-500={isActive(group.id)}
        class:text-blue-600={isActive(group.id)}
        class:border-transparent={!isActive(group.id)}
        class:text-neutral-500={!isActive(group.id)}
        class:hover:text-neutral-800={!isActive(group.id)}
        onclick={() => (activeId = group.id)}
      >
        {group.label}
      </button>
    {/each}
  </div>

  <div class="relative">
    {#each groups as group (group.id)}
      <div role="tabpanel" hidden={!isActive(group.id)} aria-hidden={!isActive(group.id)}>
        {@render group.content()}
      </div>
    {/each}
  </div>
</div>
