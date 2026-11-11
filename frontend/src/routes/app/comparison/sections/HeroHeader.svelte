<script lang="ts">
	import { formatPrice } from '$lib/utils/boat';
	import * as Button from '$lib/components/ui/button';
	import {
		GitCompare, RefreshCw, X, Plus, Bell, Loader2, Download,
		Scale, DollarSign, Award
	} from '@lucide/svelte';
	import type { BoatListing, Boat } from '$lib/types/boat';

	interface Props {
		comparisonBoats: BoatListing[];
		comparisonModels: Boat[];
		activeMode: 'listings' | 'models';
		isLoadingAnalysis: boolean;
		isWatchingAll: boolean;
		onWatchAll: () => void;
		onRefresh: () => void;
		onExportPdf: () => void;
		onClear: () => void;
	}

	const {
		comparisonBoats,
		comparisonModels,
		activeMode,
		isLoadingAnalysis,
		isWatchingAll,
		onWatchAll,
		onRefresh,
		onExportPdf,
		onClear,
	}: Props = $props();
</script>

<div class="bg-gradient-to-r from-indigo-600 via-purple-600 to-violet-600 dark:from-indigo-800 dark:via-purple-800 dark:to-violet-800 text-white relative overflow-hidden">
	<div class="absolute inset-0 bg-wave-pattern opacity-20"></div>
	<div class="absolute inset-0 bg-gradient-to-r from-black/10 to-transparent"></div>

	<div class="container-wide py-4 lg:py-6 relative z-10">
		<div class="flex flex-col lg:flex-row lg:items-center lg:justify-between gap-4">
			<div class="flex items-center gap-3">
				<div class="w-10 h-10 bg-white/20 rounded-xl flex items-center justify-center backdrop-blur-sm border border-white/30">
					<GitCompare class="w-5 h-5 text-white" />
				</div>
				<div>
					<h1 class="text-2xl md:text-3xl font-bold text-white drop-shadow-lg" data-testid="page-title">
						Compare
					</h1>
					<p class="text-sm text-white/90 font-medium">
						{#if comparisonBoats.length === 0 && comparisonModels.length === 0}
							Select boats to compare
						{:else if activeMode === 'listings' && isLoadingAnalysis}
							<span class="flex items-center gap-2">
								<RefreshCw class="w-4 h-4 animate-spin" />
								Analyzing...
							</span>
						{:else if activeMode === 'models'}
							<span class="font-bold">{comparisonModels.length}</span> model{comparisonModels.length !== 1 ? 's' : ''} selected
						{:else}
							<span class="font-bold">{comparisonBoats.length}</span> listing{comparisonBoats.length !== 1 ? 's' : ''} selected
						{/if}
					</p>
				</div>
			</div>

			{#if activeMode === 'listings' && comparisonBoats.length > 0}
				<div class="flex flex-wrap gap-3">
					<div class="bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-white/20 flex items-center gap-2">
						<Scale class="w-4 h-4 text-white/80" />
						<span class="text-white font-semibold">{comparisonBoats.length}/3</span>
					</div>
					<div class="bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-white/20 flex items-center gap-2">
						<DollarSign class="w-4 h-4 text-white/80" />
						<span class="text-white font-semibold text-sm">
							{formatPrice(Math.min(...comparisonBoats.map(b => b.price).filter(Boolean)))} - {formatPrice(Math.max(...comparisonBoats.map(b => b.price).filter(Boolean)))}
						</span>
					</div>
					<div class="bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-white/20 flex items-center gap-2">
						<Award class="w-4 h-4 text-white/80" />
						<span class="text-white font-semibold">{Math.max(...comparisonBoats.map(b => b.dealScore || 0)).toFixed(1)}/10</span>
					</div>
				</div>
			{:else if activeMode === 'models' && comparisonModels.length > 0}
				<div class="flex flex-wrap gap-3">
					<div class="bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-white/20 flex items-center gap-2">
						<Scale class="w-4 h-4 text-white/80" />
						<span class="text-white font-semibold">{comparisonModels.length}/3</span>
					</div>
					{#if comparisonModels.some(b => b.averageListingPrice)}
						<div class="bg-white/10 backdrop-blur-md rounded-lg px-3 py-2 border border-white/20 flex items-center gap-2">
							<DollarSign class="w-4 h-4 text-white/80" />
							<span class="text-white font-semibold text-sm">
								Avg {formatPrice(Math.min(...comparisonModels.map(b => b.averageListingPrice || 0).filter(Boolean)))} - {formatPrice(Math.max(...comparisonModels.map(b => b.averageListingPrice || 0).filter(Boolean)))}
							</span>
						</div>
					{/if}
				</div>
			{/if}

			{#if comparisonBoats.length > 0 || comparisonModels.length > 0}
				<div class="flex gap-2">
					{#if activeMode === 'listings' && comparisonBoats.length > 0}
						<Button.Root
							variant="secondary"
							size="sm"
							onclick={onWatchAll}
							disabled={isWatchingAll}
							class="bg-gradient-to-r from-ocean-500/90 to-aqua-500/90 backdrop-blur-md border-white/40 text-white hover:from-ocean-600 hover:to-aqua-600 active:scale-[0.97] transition-all duration-300 print:hidden"
							data-testid="watch-all-btn"
							title="We'll monitor the price of each boat individually and notify you on any drop. Creates one price-drop alert per boat."
						>
							{#if isWatchingAll}
								<Loader2 class="w-4 h-4 mr-1 animate-spin" />
								Creating alerts...
							{:else}
								<Bell class="w-4 h-4 mr-1" />
								Watch each boat ({comparisonBoats.length})
							{/if}
						</Button.Root>
						<Button.Root
							variant="secondary"
							size="sm"
							onclick={onRefresh}
							disabled={isLoadingAnalysis || comparisonBoats.length < 2}
							class="bg-white/20 backdrop-blur-md border-white/30 text-white hover:bg-white/30 active:scale-[0.97] transition-all duration-300"
						>
							{#if isLoadingAnalysis}
								<RefreshCw class="w-4 h-4 mr-1 animate-spin" />
								Analyzing...
							{:else}
								<RefreshCw class="w-4 h-4 mr-1" />
								Refresh
							{/if}
						</Button.Root>
					{/if}

					<Button.Root
						variant="secondary"
						size="sm"
						onclick={onExportPdf}
						class="bg-white/20 backdrop-blur-md border-white/30 text-white hover:bg-white/30 active:scale-[0.97] transition-all duration-300 print:hidden"
						data-testid="download-pdf-btn"
						title="Open the browser print dialog to save this comparison as a PDF"
					>
						<Download class="w-4 h-4 mr-1" />
						Download PDF
					</Button.Root>

					<Button.Root
						variant="secondary"
						size="sm"
						onclick={onClear}
						class="bg-red-500/80 backdrop-blur-md border-red-300/30 text-white hover:bg-red-600/90 active:scale-[0.97] transition-all duration-300 print:hidden"
						data-testid="clear-all-btn"
					>
						<X class="w-4 h-4 mr-1" />
						Clear
					</Button.Root>

					<Button.Root
						variant="secondary"
						size="sm"
						href={activeMode === 'models' ? '/app/boats' : '/app/boat-listings'}
						class="bg-white/20 backdrop-blur-md border-white/30 text-white hover:bg-white/30 active:scale-[0.97] transition-all duration-300 print:hidden"
					>
						<Plus class="w-4 h-4 mr-1" />
						Add
					</Button.Root>
				</div>
			{/if}
		</div>
	</div>
</div>

<style>
	.bg-wave-pattern {
		background-image: url("data:image/svg+xml,%3Csvg width='60' height='60' viewBox='0 0 60 60' xmlns='http://www.w3.org/2000/svg'%3E%3Cg fill='none' fill-rule='evenodd'%3E%3Cg fill='%23ffffff' fill-opacity='0.1'%3E%3Cpath d='M36 34v-4h-2v4h-4v2h4v4h2v-4h4v-2h-4zm0-30V0h-2v4h-4v2h4v4h2V6h4V4h-4zM6 34v-4H4v4H0v2h4v4h2v-4h4v-2H6zM6 4V0H4v4H0v2h4v4h2V6h4V4H6z'/%3E%3C/g%3E%3C/g%3E%3C/svg%3E");
	}
</style>
