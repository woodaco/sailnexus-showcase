<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import * as Input from '$lib/components/ui/input';
	import * as Button from '$lib/components/ui/button';
	import { Search, X, Grid3X3, List } from '@lucide/svelte';

	type Props = {
		searchQuery: string;
		viewMode: 'grid' | 'list';
	};

	let { searchQuery = $bindable(), viewMode = $bindable() }: Props = $props();
</script>

<Card.Root class="mb-6">
	<Card.Header class="pb-4">
		<div class="flex flex-col xl:flex-row gap-6" role="search" aria-label="Search boats">
			<div class="flex-1 relative group">
				<div
					class="absolute inset-0 bg-gradient-to-r from-ocean-500/20 to-aqua-500/20 rounded-2xl blur-xl opacity-0 group-focus-within:opacity-100 transition-opacity duration-500"
				></div>
				<div class="relative">
					<Search
						class="w-6 h-6 absolute left-4 top-1/2 transform -translate-y-1/2 text-muted-foreground group-focus-within:text-ocean-600 dark:group-focus-within:text-ocean-400 transition-all duration-300"
					/>
					<Input.Root
						bind:value={searchQuery}
						placeholder="Search by make, model, location, or features..."
						class="pl-12 pr-12 py-4 text-lg border-2 border-ocean-200 dark:border-ocean-800 hover:border-ocean-400 focus:border-ocean-500 transition-all duration-300 rounded-2xl shadow-lg focus:shadow-2xl bg-white dark:bg-slate-800 font-medium"
					/>
					{#if searchQuery}
						<button
							type="button"
							onclick={() => (searchQuery = '')}
							class="absolute right-4 top-1/2 transform -translate-y-1/2 text-muted-foreground hover:text-red-500 transition-all duration-200 hover:scale-110 p-1 rounded-full hover:bg-red-50 dark:hover:bg-red-950/50"
							aria-label="Clear search"
						>
							<X class="w-5 h-5" />
						</button>
					{/if}
				</div>
			</div>

			<div
				class="flex items-center gap-2 bg-gradient-to-r from-slate-100 to-slate-200 dark:from-slate-700 dark:to-slate-800 p-2 rounded-2xl border-2 border-slate-300 dark:border-slate-600 shadow-lg min-w-fit"
			>
				<Button.Root
					variant={viewMode === 'grid' ? undefined : 'ghost'}
					size="sm"
					onclick={() => (viewMode = 'grid')}
					class="flex items-center gap-2"
					data-testid="grid-view-button"
				>
					<Grid3X3 class="w-4 h-4" />
					Grid
				</Button.Root>
				<Button.Root
					variant={viewMode === 'list' ? undefined : 'ghost'}
					size="sm"
					onclick={() => (viewMode = 'list')}
					class="flex items-center gap-2"
					data-testid="list-view-button"
				>
					<List class="w-4 h-4" />
					List
				</Button.Root>
			</div>
		</div>
	</Card.Header>
</Card.Root>
