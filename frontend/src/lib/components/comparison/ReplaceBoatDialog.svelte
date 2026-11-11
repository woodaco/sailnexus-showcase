<script lang="ts">
	import { apiService } from '$lib/services/apiService';
	import type { BoatListing } from '$lib/types/boat';
	import * as Dialog from '$lib/components/ui/dialog';
	import * as Button from '$lib/components/ui/button';
	import { Search, Loader2, Sailboat, Check } from '@lucide/svelte';
	import { formatPrice } from '$lib/utils/boat';
	import { logger } from '$lib/utils/logger';

	interface Props {
		open: boolean;
		currentBoat: BoatListing | null;
		excludeIds?: number[];
		onSelect: (boat: BoatListing) => void;
		onOpenChange: (open: boolean) => void;
	}

	let { open, currentBoat, excludeIds = [], onSelect, onOpenChange }: Props = $props();

	const SEARCH_DEBOUNCE_MS = 250;
	const RESULTS_PAGE_SIZE = 20;

	let query = $state('');
	let results = $state<BoatListing[]>([]);
	let isSearching = $state(false);
	let error = $state<string | null>(null);
	let searchTimeout: ReturnType<typeof setTimeout> | null = null;

	// Reset state when the dialog opens.
	$effect(() => {
		if (open) {
			query = '';
			results = [];
			error = null;
			void runSearch('');
		}
	});

	function onQueryInput(e: Event) {
		query = (e.target as HTMLInputElement).value;
		if (searchTimeout) clearTimeout(searchTimeout);
		searchTimeout = setTimeout(() => {
			void runSearch(query);
		}, SEARCH_DEBOUNCE_MS);
	}

	async function runSearch(q: string) {
		isSearching = true;
		error = null;
		try {
			const response = await apiService.searchBoatListings({
				query: q || undefined,
				page: 1,
				pageSize: RESULTS_PAGE_SIZE,
				sortBy: 'price',
				sortDirection: 'asc'
			});
			if (response.success && response.data) {
				const items = response.data.items ?? [];
				results = items.filter((b) => !excludeIds.includes(b.id));
			} else {
				error = response.error || 'Search failed';
				results = [];
			}
		} catch (err) {
			logger.warn('Replace-boat search failed', { error: err instanceof Error ? err.message : String(err) });
			error = err instanceof Error ? err.message : 'Search failed';
			results = [];
		} finally {
			isSearching = false;
		}
	}

	function pick(boat: BoatListing) {
		onSelect(boat);
		onOpenChange(false);
	}
</script>

<Dialog.Root {open} onOpenChange={onOpenChange}>
	<Dialog.Content class="sm:max-w-2xl" data-testid="replace-boat-dialog">
		<Dialog.Header>
			<Dialog.Title>Replace boat</Dialog.Title>
			{#if currentBoat}
				<p class="text-sm text-neutral-500 dark:text-neutral-400">
					Currently comparing
					<span class="font-medium text-neutral-700 dark:text-neutral-200"
						>{currentBoat.year ?? ''} {currentBoat.make ?? ''} {currentBoat.model ?? ''}</span
					>. Pick a replacement to swap into this column.
				</p>
			{/if}
		</Dialog.Header>

		<div class="relative mt-2">
			<Search
				class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400 pointer-events-none"
			/>
			<input
				type="search"
				value={query}
				oninput={onQueryInput}
				placeholder="Search by make, model, year, or location..."
				aria-label="Search for replacement boat"
				class="w-full pl-9 pr-3 py-2 rounded-lg border border-neutral-300 dark:border-neutral-700 bg-white dark:bg-neutral-900 text-sm focus:outline-none focus:ring-2 focus:ring-indigo-500"
				data-testid="replace-boat-search-input"
			/>
		</div>

		<div class="mt-3 max-h-[420px] overflow-y-auto -mx-2 px-2">
			{#if isSearching}
				<div class="flex items-center justify-center py-12 text-neutral-500">
					<Loader2 class="w-5 h-5 mr-2 animate-spin" />
					Searching...
				</div>
			{:else if error}
				<div class="py-8 text-center text-sm text-red-600 dark:text-red-400">
					{error}
				</div>
			{:else if results.length === 0}
				<div class="py-12 text-center text-sm text-neutral-500">
					No matching boats found.
				</div>
			{:else}
				<ul class="divide-y divide-neutral-100 dark:divide-neutral-800">
					{#each results as boat (boat.id)}
						<li>
							<button
								type="button"
								class="group w-full flex items-center gap-3 p-3 text-left hover:bg-indigo-50 dark:hover:bg-indigo-950/30 rounded-lg transition-colors"
								onclick={() => pick(boat)}
								data-testid="replace-boat-result"
								aria-label="Select {boat.year ?? ''} {boat.make ?? ''} {boat.model ?? ''}"
							>
								<div
									class="w-16 h-12 rounded-md overflow-hidden bg-neutral-100 dark:bg-neutral-800 flex-shrink-0 flex items-center justify-center"
								>
									{#if boat.mainImageUrl}
										<img
											src={boat.mainImageUrl}
											alt=""
											class="w-full h-full object-cover"
										/>
									{:else}
										<Sailboat class="w-6 h-6 text-neutral-400" />
									{/if}
								</div>
								<div class="flex-1 min-w-0">
									<p
										class="text-sm font-semibold text-neutral-900 dark:text-white truncate"
									>
										{boat.year ?? ''} {boat.make ?? ''} {boat.model ?? ''}
									</p>
									<p class="text-xs text-neutral-500 truncate">
										{boat.city ?? ''}{boat.city && boat.state ? ', ' : ''}{boat.state ?? ''}
										{#if boat.lengthOverall}
											· {boat.lengthOverall}'
										{/if}
									</p>
								</div>
								<div class="text-right">
									<p class="text-sm font-bold text-indigo-600 dark:text-indigo-400">
										{formatPrice(boat.price)}
									</p>
								</div>
								<Check
									class="w-4 h-4 text-indigo-500 opacity-0 group-hover:opacity-100"
								/>
							</button>
						</li>
					{/each}
				</ul>
			{/if}
		</div>

		<Dialog.Footer>
			<Button.Root variant="outline" onclick={() => onOpenChange(false)}>Cancel</Button.Root>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>
