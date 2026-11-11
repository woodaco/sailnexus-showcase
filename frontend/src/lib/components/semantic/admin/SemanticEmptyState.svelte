<script lang="ts">
	import * as Card from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import { type SemanticReadiness, type AnalysisProgress } from '$lib/stores/semanticStore.svelte';
	import {
		Sparkles,
		Ship,
		Server,
		CheckCircle,
		XCircle,
		AlertTriangle,
		Play,
		Loader2,
		Rocket,
		ArrowRight
	} from '@lucide/svelte';

	interface Props {
		readiness: SemanticReadiness | null;
		analysisProgress?: AnalysisProgress | null;
		analysisRunning?: boolean;
		onAnalyze?: () => void;
	}

	let {
		readiness,
		analysisProgress = null,
		analysisRunning = false,
		onAnalyze
	}: Props = $props();

	// Determine the current state
	let state = $derived.by(() => {
		if (analysisRunning) return 'running';
		if (!readiness) return 'error';
		if (readiness.boatListingsCount === 0) return 'no-listings';
		if (!readiness.pythonServiceConnected) return 'no-python';
		if (readiness.isReady) return 'ready';
		return 'error';
	});

	function getProgressColor(phase: string): string {
		switch (phase) {
			case 'completed': return 'bg-green-500';
			case 'error': return 'bg-red-500';
			case 'analyzing': return 'bg-blue-500';
			default: return 'bg-purple-500';
		}
	}
</script>

<Card.Root class="border-purple-200 bg-gradient-to-br from-purple-50 via-indigo-50 to-blue-50 overflow-hidden">
	<Card.Content class="py-8 px-6">
		{#if state === 'running' && analysisProgress}
			<!-- Analysis In Progress -->
			<div class="max-w-lg mx-auto text-center">
				<div class="w-16 h-16 mx-auto mb-4 rounded-2xl bg-purple-100 flex items-center justify-center">
					<Loader2 class="w-8 h-8 text-purple-600 animate-spin" />
				</div>
				<h3 class="text-xl font-semibold text-purple-900 mb-2">Analyzing Listings...</h3>
				<p class="text-purple-700/80 mb-6">{analysisProgress.message}</p>

				<!-- Progress Bar -->
				<div class="mb-4">
					<div class="flex justify-between text-sm mb-1">
						<span class="text-purple-700 capitalize">{analysisProgress.phase}</span>
						<span class="text-purple-600 font-medium">{analysisProgress.progress}%</span>
					</div>
					<div class="h-3 bg-purple-200 rounded-full overflow-hidden">
						<div
							class="h-full transition-all duration-500 {getProgressColor(analysisProgress.phase)}"
							style="width: {analysisProgress.progress}%"
						></div>
					</div>
				</div>

				<p class="text-sm text-purple-600">This may take a few minutes for large datasets</p>
			</div>

		{:else if state === 'no-listings'}
			<!-- No Listings State -->
			<div class="max-w-lg mx-auto text-center">
				<div class="w-16 h-16 mx-auto mb-4 rounded-2xl bg-amber-100 flex items-center justify-center">
					<Ship class="w-8 h-8 text-amber-600" />
				</div>
				<h3 class="text-xl font-semibold text-foreground mb-2">No Boat Listings Yet</h3>
				<p class="text-muted-foreground mb-6">
					You need boat data before semantic analysis can run. Start by running a scraper to collect boat listings from marketplaces.
				</p>

				<div class="bg-card/60 rounded-lg p-4 mb-6">
					<h4 class="font-medium text-foreground mb-3">Prerequisites</h4>
					<div class="space-y-2">
						<div class="flex items-center gap-2 text-sm">
							<XCircle class="w-4 h-4 text-red-500" />
							<span class="text-foreground">0 boat listings available</span>
						</div>
						<div class="flex items-center gap-2 text-sm">
							{#if readiness?.pythonServiceConnected}
								<CheckCircle class="w-4 h-4 text-green-500" />
								<span class="text-foreground">Python service connected</span>
							{:else}
								<XCircle class="w-4 h-4 text-red-500" />
								<span class="text-foreground">Python service offline</span>
							{/if}
						</div>
					</div>
				</div>

				<Button class="bg-amber-600 hover:bg-amber-700" onclick={() => window.location.href = '/admin/scrapers'}>
					<Rocket class="w-4 h-4 mr-2" />
					Go to Scrapers
					<ArrowRight class="w-4 h-4 ml-2" />
				</Button>
			</div>

		{:else if state === 'no-python'}
			<!-- Python Service Offline State -->
			<div class="max-w-lg mx-auto text-center">
				<div class="w-16 h-16 mx-auto mb-4 rounded-2xl bg-red-100 flex items-center justify-center">
					<Server class="w-8 h-8 text-red-600" />
				</div>
				<h3 class="text-xl font-semibold text-foreground mb-2">Python Service Offline</h3>
				<p class="text-muted-foreground mb-6">
					The Python scraper service is required for semantic analysis. Make sure it's running and connected.
				</p>

				<div class="bg-card/60 rounded-lg p-4 mb-6">
					<h4 class="font-medium text-foreground mb-3">Prerequisites</h4>
					<div class="space-y-2">
						<div class="flex items-center gap-2 text-sm">
							<CheckCircle class="w-4 h-4 text-green-500" />
							<span class="text-foreground">{readiness?.boatListingsCount ?? 0} boat listings available</span>
						</div>
						<div class="flex items-center gap-2 text-sm">
							<XCircle class="w-4 h-4 text-red-500" />
							<span class="text-foreground">Python service offline</span>
						</div>
					</div>
				</div>

				<Button variant="outline" onclick={() => window.location.href = '/admin/system'}>
					<Server class="w-4 h-4 mr-2" />
					Check System Status
				</Button>
			</div>

		{:else if state === 'ready'}
			<!-- Ready to Analyze State -->
			<div class="max-w-lg mx-auto text-center">
				<div class="w-16 h-16 mx-auto mb-4 rounded-2xl bg-purple-100 flex items-center justify-center">
					<Sparkles class="w-8 h-8 text-purple-600" />
				</div>
				<h3 class="text-xl font-semibold text-purple-900 mb-2">
					Ready to Analyze {readiness?.boatListingsCount ?? 0} Listings
				</h3>
				<p class="text-purple-700/80 mb-6">
					Your boat listings are ready for semantic intelligence analysis. Click below to generate clusters, market insights, and recommendations.
				</p>

				<div class="bg-card/60 rounded-lg p-4 mb-6">
					<h4 class="font-medium text-foreground mb-3">Prerequisites Met</h4>
					<div class="space-y-2">
						<div class="flex items-center gap-2 text-sm">
							<CheckCircle class="w-4 h-4 text-green-500" />
							<span class="text-foreground">{readiness?.boatListingsCount ?? 0} boat listings available</span>
						</div>
						<div class="flex items-center gap-2 text-sm">
							<CheckCircle class="w-4 h-4 text-green-500" />
							<span class="text-foreground">Python service connected</span>
						</div>
						{#if readiness?.lastAnalysisTime}
							<div class="flex items-center gap-2 text-sm">
								<CheckCircle class="w-4 h-4 text-green-500" />
								<span class="text-foreground">
									Last analysis: {new Date(readiness.lastAnalysisTime).toLocaleDateString()}
								</span>
							</div>
						{:else}
							<div class="flex items-center gap-2 text-sm">
								<AlertTriangle class="w-4 h-4 text-amber-500" />
								<span class="text-foreground">Never analyzed</span>
							</div>
						{/if}
					</div>
				</div>

				<Button
					class="bg-purple-600 hover:bg-purple-700 text-lg px-8 py-6"
					onclick={onAnalyze}
					disabled={analysisRunning}
				>
					{#if analysisRunning}
						<Loader2 class="w-5 h-5 mr-2 animate-spin" />
						Starting...
					{:else}
						<Play class="w-5 h-5 mr-2" />
						Analyze All Listings
					{/if}
				</Button>
			</div>

		{:else}
			<!-- Error/Unknown State -->
			<div class="max-w-lg mx-auto text-center">
				<div class="w-16 h-16 mx-auto mb-4 rounded-2xl bg-gray-100 flex items-center justify-center">
					<AlertTriangle class="w-8 h-8 text-muted-foreground" />
				</div>
				<h3 class="text-xl font-semibold text-foreground mb-2">Unable to Load Status</h3>
				<p class="text-muted-foreground mb-6">
					Could not determine system readiness. Please refresh the page or check the system status.
				</p>
				<Button variant="outline" onclick={() => window.location.reload()}>
					Refresh Page
				</Button>
			</div>
		{/if}
	</Card.Content>
</Card.Root>
