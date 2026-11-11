<script lang="ts">
	import { ChevronDown, Filter, Search } from '@lucide/svelte';

	export interface Segment {
		id: string;
		label: string;
		hint?: string;
	}

	interface Props {
		value: string;
		segments: Segment[];
		onchange: (id: string) => void;
		loading?: boolean;
	}

	let { value = $bindable(), segments, onchange, loading = false }: Props = $props();

	let open = $state(false);
	let buttonEl = $state<HTMLButtonElement | null>(null);

	const current = $derived(segments.find((s) => s.id === value) ?? segments[0]);

	function pick(id: string) {
		value = id;
		open = false;
		onchange(id);
	}

	function handleClickOutside(e: MouseEvent) {
		if (buttonEl && !buttonEl.contains(e.target as Node)) {
			const dropdown = document.getElementById('segment-selector-dropdown');
			if (dropdown && !dropdown.contains(e.target as Node)) {
				open = false;
			}
		}
	}

	$effect(() => {
		if (open) {
			document.addEventListener('mousedown', handleClickOutside);
			return () => document.removeEventListener('mousedown', handleClickOutside);
		}
	});
</script>

<div class="relative inline-block">
	<button
		bind:this={buttonEl}
		type="button"
		onclick={() => (open = !open)}
		disabled={loading}
		class="inline-flex items-center gap-2 px-3.5 py-2 rounded-md border border-neutral-300 dark:border-neutral-600 bg-white dark:bg-neutral-800 text-sm font-medium text-neutral-900 dark:text-white hover:border-neutral-400 dark:hover:border-neutral-500 focus:outline-none focus-visible:ring-2 focus-visible:ring-ocean-500 transition-colors disabled:opacity-50"
		aria-haspopup="listbox"
		aria-expanded={open}
	>
		<Filter class="w-4 h-4 text-neutral-500" />
		<span class="truncate max-w-[16rem]">{current?.label ?? 'Select segment'}</span>
		<ChevronDown class="w-4 h-4 text-neutral-400 transition-transform {open ? 'rotate-180' : ''}" />
	</button>

	{#if open}
		<div
			id="segment-selector-dropdown"
			class="absolute z-20 mt-1.5 min-w-[18rem] max-h-80 overflow-auto rounded-md border border-neutral-200 dark:border-neutral-700 bg-white dark:bg-neutral-800 shadow-lg ring-1 ring-black/5"
			role="listbox"
		>
			{#if segments.length === 0}
				<div class="px-4 py-6 text-center text-sm text-neutral-500 dark:text-neutral-400">
					<Search class="w-5 h-5 mx-auto mb-1.5 text-neutral-400" />
					No saved searches yet. Save a search to filter market views by segment.
				</div>
			{:else}
				<ul class="py-1">
					{#each segments as seg (seg.id)}
						<li>
							<button
								type="button"
								onclick={() => pick(seg.id)}
								class="w-full text-left px-3.5 py-2 hover:bg-neutral-100 dark:hover:bg-neutral-700/50 transition-colors {seg.id === value
									? 'bg-ocean-50 dark:bg-ocean-900/20'
									: ''}"
								role="option"
								aria-selected={seg.id === value}
							>
								<div class="text-sm font-medium text-neutral-900 dark:text-white">{seg.label}</div>
								{#if seg.hint}
									<div class="text-xs text-neutral-500 dark:text-neutral-400 mt-0.5">{seg.hint}</div>
								{/if}
							</button>
						</li>
					{/each}
				</ul>
			{/if}
		</div>
	{/if}
</div>
