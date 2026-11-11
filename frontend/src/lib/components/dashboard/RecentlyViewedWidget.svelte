<script lang="ts">
	import {
		Eye,
		Anchor,
		ArrowRight
	} from '@lucide/svelte';
	import CollapsibleWidget from './CollapsibleWidget.svelte';
	import { fly } from 'svelte/transition';
	import type { RecentlyViewedBoatDto } from '$lib/types/dashboard';

	let {
		recentViews,
		loading = false,
		formatPrice
	}: {
		recentViews: RecentlyViewedBoatDto[];
		loading?: boolean;
		formatPrice: (price: number) => string;
	} = $props();

	function formatRelativeTime(dateString: string): string {
		const now = new Date();
		const date = new Date(dateString);
		const diffMs = now.getTime() - date.getTime();
		const diffMinutes = Math.floor(diffMs / (1000 * 60));
		const diffHours = Math.floor(diffMs / (1000 * 60 * 60));
		const diffDays = Math.floor(diffMs / (1000 * 60 * 60 * 24));

		if (diffMinutes < 1) return 'just now';
		if (diffMinutes < 60) return `${diffMinutes} minute${diffMinutes !== 1 ? 's' : ''} ago`;
		if (diffHours < 24) return `${diffHours} hour${diffHours !== 1 ? 's' : ''} ago`;
		if (diffDays === 1) return 'yesterday';
		if (diffDays < 7) return `${diffDays} days ago`;
		if (diffDays < 30) return `${Math.floor(diffDays / 7)} week${Math.floor(diffDays / 7) !== 1 ? 's' : ''} ago`;
		return date.toLocaleDateString('en-US', { month: 'short', day: 'numeric' });
	}
</script>

<CollapsibleWidget
	widgetId="recently-viewed"
	testId="recently-viewed-widget"
	accentGradient="from-violet-400 via-purple-400 to-violet-400"
	minHeight=""
>
	{#snippet headerContent()}
		<div class="flex items-center justify-between w-full">
			<h3 class="text-xl font-bold text-neutral-900 dark:text-white flex items-center gap-3">
				<div class="w-8 h-8 rounded-lg bg-gradient-to-br from-violet-100 to-violet-200
					dark:from-violet-900 dark:to-violet-800 flex items-center justify-center">
					<Eye class="w-4 h-4 text-violet-600 dark:text-violet-400" />
				</div>
				Recently Viewed
				<span class="text-sm font-normal text-neutral-500 dark:text-neutral-400"
					data-testid="recently-viewed-count">
					({recentViews.length})
				</span>
			</h3>
			<a href="/app/boat-listings" class="text-sm font-medium text-ocean-600 hover:text-ocean-700
				flex items-center gap-1 group/link mr-2">
				View All
				<ArrowRight class="w-4 h-4 group-hover/link:translate-x-1 transition-transform" />
			</a>
		</div>
	{/snippet}

	{#snippet children()}
		<div class="p-6 max-h-[440px] overflow-y-auto widget-scroll">
			{#if loading}
				<div class="space-y-3">
					{#each Array(3) as _, i}
						<div class="flex items-center gap-4 p-4 rounded-2xl bg-neutral-50 dark:bg-neutral-800/30 animate-pulse">
							<div class="w-20 h-20 rounded-xl bg-neutral-200 dark:bg-neutral-700 flex-shrink-0"></div>
							<div class="flex-1 space-y-2">
								<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-3/4"></div>
								<div class="h-3 bg-neutral-200 dark:bg-neutral-700 rounded w-1/2"></div>
								<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-1/3"></div>
							</div>
						</div>
					{/each}
				</div>
			{:else if recentViews.length > 0}
				<div class="space-y-3">
					{#each recentViews as view, index}
						<a href="/app/boat-listings/{view.boatListingId}"
							class="group/item relative flex items-center gap-4 p-4
								bg-card dark:bg-neutral-800/50
								rounded-2xl border border-border/60 dark:border-neutral-700/50
								shadow-sm hover:shadow-ocean-lg
								hover:border-violet-300 dark:hover:border-violet-600
								hover:scale-[1.02] hover:-translate-y-0.5
								active:translate-y-0 active:shadow-md
								transition-all duration-500 ease-out overflow-hidden"
							data-testid="recently-viewed-item"
							in:fly={{ y: 20, duration: 400, delay: index * 80 }}>

							<!-- Hover gradient overlay -->
							<div class="absolute inset-0 bg-gradient-to-r from-violet-50/0 via-violet-50/50 to-violet-50/0
								dark:from-violet-900/0 dark:via-violet-900/30 dark:to-violet-900/0
								opacity-0 group-hover/item:opacity-100 transition-opacity duration-500 pointer-events-none"></div>

							<!-- Image -->
							<div class="relative w-20 h-20 rounded-xl overflow-hidden flex-shrink-0 shadow-md">
								{#if view.imageUrl}
									<img src={view.imageUrl} alt={view.boatName || `${view.make} ${view.model}`}
										class="w-full h-full object-cover group-hover/item:scale-110 transition-transform duration-700" />
								{:else}
									<div class="w-full h-full bg-gradient-to-br from-violet-100 to-purple-100
										dark:from-violet-900 dark:to-purple-900 flex items-center justify-center">
										<Anchor class="w-8 h-8 text-violet-400" />
									</div>
								{/if}
							</div>

							<!-- Content -->
							<div class="flex-1 min-w-0 relative z-10">
								<h4 class="font-semibold text-neutral-900 dark:text-white
									group-hover/item:text-violet-600 dark:group-hover/item:text-violet-400
									transition-colors duration-300 line-clamp-1">
									{view.boatName || `${view.make || ''} ${view.model || ''}`}
								</h4>
								<p class="text-lg font-bold text-ocean-600 mt-0.5">{formatPrice(view.price)}</p>
								<p class="text-xs text-neutral-500 dark:text-neutral-400 mt-0.5" data-testid="view-timestamp">
									viewed {formatRelativeTime(view.viewedAt)}
								</p>
							</div>
						</a>
					{/each}
				</div>
			{:else}
				<div class="group/empty relative flex flex-col items-center justify-center min-h-[280px] p-10
					bg-gradient-to-br from-violet-50/50 via-violet-50/30 to-purple-50/50
					dark:from-neutral-900 dark:via-neutral-900/90 dark:to-neutral-900/80
					rounded-2xl overflow-hidden cursor-default">
					<!-- Decorative blobs -->
					<div class="absolute -top-20 -right-20 w-48 h-48
						bg-gradient-to-br from-violet-200/30 to-transparent dark:from-violet-800/10 rounded-full blur-3xl pointer-events-none"></div>
					<div class="absolute -bottom-20 -left-20 w-48 h-48
						bg-gradient-to-br from-purple-200/30 to-transparent dark:from-purple-800/10 rounded-full blur-3xl pointer-events-none"></div>

					<div class="relative mb-6">
						<div class="w-20 h-20 rounded-2xl bg-gradient-to-br from-violet-400 to-purple-500
							flex items-center justify-center shadow-ocean-lg
							group-hover/empty:scale-110 group-hover/empty:rotate-3 transition-all duration-300 group-hover/empty:shadow-2xl">
							<Eye class="w-10 h-10 text-white" />
						</div>
					</div>

					<h4 class="text-xl font-bold text-neutral-800 dark:text-neutral-100 mb-2 relative z-10">
						No recently viewed boats
					</h4>
					<p class="text-sm text-neutral-600 dark:text-neutral-400 mb-6 max-w-xs text-center leading-relaxed relative z-10">
						Browse boat listings and your recently viewed boats will appear here
					</p>
				</div>
			{/if}
		</div>
	{/snippet}
</CollapsibleWidget>

<style>
	.widget-scroll {
		scrollbar-width: thin;
		scrollbar-color: rgba(148, 163, 184, 0.3) transparent;
	}
	.widget-scroll::-webkit-scrollbar {
		width: 6px;
	}
	.widget-scroll::-webkit-scrollbar-track {
		background: transparent;
	}
	.widget-scroll::-webkit-scrollbar-thumb {
		background-color: rgba(148, 163, 184, 0.3);
		border-radius: 3px;
	}
	.widget-scroll::-webkit-scrollbar-thumb:hover {
		background-color: rgba(148, 163, 184, 0.5);
	}
</style>
