<script lang="ts">
	import { X, Trash2 } from '@lucide/svelte';
	import { filterStore } from '$lib/stores/filterStore.svelte';
	import type { FilterChip } from '$lib/utils/urlFilterSync';

	interface Props {
		// Optional external chips - if not provided, use filterStore
		chips?: FilterChip[];
		onRemove?: (chipId: string) => void;
		onClearAll?: () => void;
		maxVisible?: number;
		showClearAll?: boolean;
		size?: 'sm' | 'default';
		mode?: 'listings' | 'specifications';
		compact?: boolean;
	}

	let {
		chips,
		onRemove,
		onClearAll,
		maxVisible = 10,
		showClearAll = true,
		size = 'default',
		mode = 'listings',
		compact = false
	}: Props = $props();

	// Use provided chips or get from filterStore
	let activeChips = $derived(chips ?? filterStore.activeChips);

	// Use provided handlers or use filterStore methods
	function handleRemove(chipId: string) {
		if (onRemove) {
			onRemove(chipId);
		} else {
			filterStore.removeFilter(chipId);
		}
	}

	function handleClearAll() {
		if (onClearAll) {
			onClearAll();
		} else {
			filterStore.resetFilters();
		}
	}

	// Determine if we should show "more" indicator
	let visibleChips = $derived(activeChips.slice(0, maxVisible));
	let hasMore = $derived(activeChips.length > maxVisible);
	let moreCount = $derived(activeChips.length - maxVisible);

	// Category color mapping
	function getCategoryColor(category: string): string {
		const colors: Record<string, string> = {
			Search:
				'bg-purple-100 text-purple-800 hover:bg-purple-200 dark:bg-purple-900/40 dark:text-purple-300',
			Make: 'bg-blue-100 text-blue-800 hover:bg-blue-200 dark:bg-blue-900/40 dark:text-blue-300',
			Model: 'bg-blue-100 text-blue-800 hover:bg-blue-200 dark:bg-blue-900/40 dark:text-blue-300',
			Price:
				'bg-green-100 text-green-800 hover:bg-green-200 dark:bg-green-900/40 dark:text-green-300',
			Year: 'bg-amber-100 text-amber-800 hover:bg-amber-200 dark:bg-amber-900/40 dark:text-amber-300',
			Length: 'bg-cyan-100 text-cyan-800 hover:bg-cyan-200 dark:bg-cyan-900/40 dark:text-cyan-300',
			Hull: 'bg-orange-100 text-orange-800 hover:bg-orange-200 dark:bg-orange-900/40 dark:text-orange-300',
			'Hull Type':
				'bg-orange-100 text-orange-800 hover:bg-orange-200 dark:bg-orange-900/40 dark:text-orange-300',
			Rig: 'bg-indigo-100 text-indigo-800 hover:bg-indigo-200 dark:bg-indigo-900/40 dark:text-indigo-300',
			Keel: 'bg-teal-100 text-teal-800 hover:bg-teal-200 dark:bg-teal-900/40 dark:text-teal-300',
			Rating: 'bg-rose-100 text-rose-800 hover:bg-rose-200 dark:bg-rose-900/40 dark:text-rose-300',
			Value:
				'bg-emerald-100 text-emerald-800 hover:bg-emerald-200 dark:bg-emerald-900/40 dark:text-emerald-300',
			Category:
				'bg-violet-100 text-violet-800 hover:bg-violet-200 dark:bg-violet-900/40 dark:text-violet-300',
			Condition:
				'bg-slate-100 text-slate-800 hover:bg-slate-200 dark:bg-slate-900/40 dark:text-slate-300',
			Designer:
				'bg-fuchsia-100 text-fuchsia-800 hover:bg-fuchsia-200 dark:bg-fuchsia-900/40 dark:text-fuchsia-300',
			Builder:
				'bg-pink-100 text-pink-800 hover:bg-pink-200 dark:bg-pink-900/40 dark:text-pink-300',
			Seller:
				'bg-yellow-100 text-yellow-800 hover:bg-yellow-200 dark:bg-yellow-900/40 dark:text-yellow-300',
			Listing:
				'bg-lime-100 text-lime-800 hover:bg-lime-200 dark:bg-lime-900/40 dark:text-lime-300',
			Source: 'bg-sky-100 text-sky-800 hover:bg-sky-200 dark:bg-sky-900/40 dark:text-sky-300',
			Location: 'bg-red-100 text-red-800 hover:bg-red-200 dark:bg-red-900/40 dark:text-red-300',
			Accommodations:
				'bg-neutral-100 text-neutral-800 hover:bg-neutral-200 dark:bg-neutral-900/40 dark:text-neutral-300'
		};
		return (
			colors[category] ||
			'bg-gray-100 text-gray-800 hover:bg-gray-200 dark:bg-gray-900/40 dark:text-gray-300'
		);
	}
</script>

{#if activeChips.length > 0}
	<div class="flex flex-wrap items-center gap-1.5">
		{#each visibleChips as chip (chip.id)}
			<button
				type="button"
				class="inline-flex items-center gap-1.5 rounded-md px-2 py-1 text-xs font-medium cursor-pointer group
					{getCategoryColor(chip.category)}
					{size === 'sm' || compact ? 'px-1.5 py-0.5 text-[10px]' : ''}
					transition-all duration-200 hover:scale-[1.02] active:scale-[0.98]"
				onclick={() => handleRemove(chip.id)}
				title="Remove filter: {chip.label}"
				aria-label="Remove filter: {chip.label}"
			>
				<span class="max-w-[100px] truncate">{chip.label}</span>
				<X class="h-3 w-3 opacity-60 group-hover:opacity-100 transition-opacity duration-150" />
			</button>
		{/each}

		{#if hasMore}
			<span class="text-xs text-muted-foreground px-1">
				+{moreCount} more
			</span>
		{/if}

		{#if showClearAll && activeChips.length > 1}
			<button
				type="button"
				class="inline-flex items-center gap-1 rounded-md px-2 py-1 text-xs font-medium text-muted-foreground hover:text-destructive hover:bg-destructive/10 border border-transparent hover:border-destructive/20
					{size === 'sm' || compact ? 'px-1.5 py-0.5 text-[10px]' : ''}
					active:scale-[0.97] transition-all duration-200"
				onclick={handleClearAll}
				title="Clear all filters"
				aria-label="Clear all filters"
			>
				<Trash2 class="h-3 w-3" />
				<span>Clear all</span>
			</button>
		{/if}
	</div>
{/if}
