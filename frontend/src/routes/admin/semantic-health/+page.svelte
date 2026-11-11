<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import * as Card from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		PipelineStatusVisualization,
		ClusterExplorer,
		SemanticEmptyState,
		SystemDiagnosticsPanel
	} from '$lib/components/semantic/admin';
	import { semanticStore, type SemanticReadiness, type AnalysisProgress } from '$lib/stores/semanticStore.svelte';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { signalrService } from '$lib/services/signalrService.svelte';
	import { Settings, RefreshCw, Play, Loader2, Wrench, ChevronDown, ChevronUp, Sparkles } from '@lucide/svelte';
	import { AdminPage } from '$lib/components/admin/shell';

	let readiness = $state<SemanticReadiness | null>(null);
	let analysisRunning = $state(false);
	let analysisProgress = $state<AnalysisProgress | null>(null);
	let loading = $state(false);
	let showMaintenance = $state(false);

	// Computed: do we have cluster data to show?
	let hasClusters = $derived.by(() => {
		return (readiness?.clusterCount ?? 0) > 0 && semanticStore.clusters.length > 0;
	});

	// Cluster-size distribution histogram. Buckets are inclusive of the lower
	// bound and exclusive of the upper, except the final bucket which is open.
	type SizeBucket = { label: string; min: number; max: number; count: number };
	let selectedBucket = $state<SizeBucket | null>(null);
	let sizeBuckets = $derived.by<SizeBucket[]>(() => {
		const buckets: SizeBucket[] = [
			{ label: '0–10', min: 0, max: 10, count: 0 },
			{ label: '10–50', min: 10, max: 50, count: 0 },
			{ label: '50–100', min: 50, max: 100, count: 0 },
			{ label: '100+', min: 100, max: Infinity, count: 0 }
		];
		for (const c of semanticStore.clusters) {
			const s = c.size ?? 0;
			const b = buckets.find((x) => s >= x.min && s < x.max);
			if (b) b.count++;
		}
		return buckets;
	});
	let bucketMax = $derived(Math.max(1, ...sizeBuckets.map((b) => b.count)));
	let bucketSampleClusters = $derived.by(() => {
		if (!selectedBucket) return [];
		return semanticStore.clusters
			.filter((c) => (c.size ?? 0) >= selectedBucket!.min && (c.size ?? 0) < selectedBucket!.max)
			.slice(0, 8);
	});

	onMount(async () => {
		setupSignalRListeners();
		await loadAllData();
	});

	onDestroy(() => {
		cleanupSignalRListeners();
	});

	function setupSignalRListeners() {
		signalrService.on('SemanticProgress', handleProgress);
		signalrService.on('AnalyzeAllListingsCompleted', handleCompleted);
		signalrService.on('AnalyzeAllListingsFailed', handleFailed);
	}

	function cleanupSignalRListeners() {
		signalrService.off('SemanticProgress', handleProgress);
		signalrService.off('AnalyzeAllListingsCompleted', handleCompleted);
		signalrService.off('AnalyzeAllListingsFailed', handleFailed);
	}

	// Handlers use (...args: unknown[]) signature to match signalrService.on/off type
	const handleProgress = (...args: unknown[]) => {
		const data = args[0] as AnalysisProgress;
		analysisProgress = data;
		semanticStore.updateAnalysisProgress(data);
	};

	const handleCompleted = (...args: unknown[]) => {
		const data = args[0] as { listingsAnalyzed: number; triggeredAnalyses: string[]; completedAt: string };
		analysisRunning = false;
		analysisProgress = { phase: 'completed', progress: 100, message: `Completed: ${data.listingsAnalyzed} listings analyzed` };
		notifications.add({
			title: 'Analysis Complete',
			message: `Successfully analyzed ${data.listingsAnalyzed} listings`,
			type: 'success'
		});
		// Reload all data to show new clusters
		loadAllData();
	};

	const handleFailed = (...args: unknown[]) => {
		const data = args[0] as { error: string };
		analysisRunning = false;
		analysisProgress = { phase: 'error', progress: 0, message: `Failed: ${data.error}` };
		notifications.add({
			title: 'Analysis Failed',
			message: data.error,
			type: 'error'
		});
	};

	async function loadAllData() {
		loading = true;
		await Promise.all([
			loadReadiness(),
			semanticStore.loadClusters(20)
		]);
		loading = false;
	}

	async function loadReadiness() {
		readiness = await semanticStore.loadReadiness();
	}

	async function refreshAll() {
		await loadAllData();
		notifications.add({
			title: 'Refreshed',
			message: 'Pipeline status updated',
			type: 'success'
		});
	}

	async function triggerAnalyzeAll() {
		if (!readiness?.isReady) {
			notifications.add({
				title: 'Not Ready',
				message: readiness?.message || 'System not ready for analysis',
				type: 'warning'
			});
			return;
		}

		analysisRunning = true;
		analysisProgress = { phase: 'starting', progress: 0, message: 'Initiating analysis...' };

		const result = await semanticStore.analyzeAllListings(1000);

		if (result?.success) {
			notifications.add({
				title: 'Analysis Started',
				message: result.message,
				type: 'success'
			});
		} else {
			analysisRunning = false;
			analysisProgress = null;
			notifications.add({
				title: 'Failed to Start',
				message: semanticStore.error || 'Could not start analysis',
				type: 'error'
			});
		}
	}
</script>

<svelte:head>
	<title>Semantic Intelligence — SailNexus</title>
</svelte:head>

<AdminPage
	title="Semantic intelligence"
	description="Monitor and control the semantic intelligence pipeline"
>
	{#snippet actions()}
		<Button variant="outline" size="sm" href="/admin/config/semantic">
			<Settings class="w-4 h-4 sm:mr-2" />
			<span class="hidden sm:inline">Configure</span>
		</Button>
		<Button variant="outline" size="sm" onclick={refreshAll} disabled={loading}>
			<RefreshCw class="w-4 h-4 sm:mr-2 {loading ? 'animate-spin' : ''}" />
			<span class="hidden sm:inline">Refresh</span>
		</Button>
	{/snippet}

	<!-- Main Content Grid -->
	<div class="space-y-6">
		<!-- Section 1: Pipeline Status -->
		<PipelineStatusVisualization
			{readiness}
			onRefresh={loadReadiness}
			loading={semanticStore.loading.readiness}
		/>

		<!-- Section 2: Quick Actions (when we have data) -->
		{#if hasClusters}
			<Card.Root class="border-purple-200 bg-purple-50/50">
				<Card.Content class="py-4">
					<div class="flex items-center justify-between">
						<div class="flex items-center gap-4">
							<div class="p-2 rounded-lg bg-purple-100">
								<Sparkles class="w-5 h-5 text-purple-600" />
							</div>
							<div>
								<h3 class="font-medium text-purple-900">Re-analyze Listings</h3>
								<p class="text-sm text-purple-700/80">
									{readiness?.boatListingsCount ?? 0} listings available · {readiness?.clusterCount ?? 0} clusters generated
								</p>
							</div>
						</div>
						<div class="flex items-center gap-3">
							{#if analysisProgress && analysisRunning}
								<div class="text-sm text-purple-700">
									<span class="capitalize">{analysisProgress.phase}</span>: {analysisProgress.progress}%
								</div>
							{/if}
							<Button
								class="bg-purple-600 hover:bg-purple-700"
								onclick={triggerAnalyzeAll}
								disabled={analysisRunning || !readiness?.isReady}
							>
								{#if analysisRunning}
									<Loader2 class="w-4 h-4 mr-2 animate-spin" />
									Analyzing...
								{:else}
									<Play class="w-4 h-4 mr-2" />
									Re-analyze All
								{/if}
							</Button>
						</div>
					</div>

					<!-- Progress Bar -->
					{#if analysisProgress && analysisRunning}
						<div class="mt-4">
							<div class="h-2 bg-purple-200 rounded-full overflow-hidden">
								<div
									class="h-full bg-purple-600 transition-all duration-500"
									style="width: {analysisProgress.progress}%"
								></div>
							</div>
							<p class="text-xs text-purple-600 mt-1">{analysisProgress.message}</p>
						</div>
					{/if}
				</Card.Content>
			</Card.Root>

			<!-- Cluster-size distribution -->
			<Card.Root class="border-gray-200">
				<Card.Header class="pb-3">
					<Card.Title class="text-base">Cluster size distribution</Card.Title>
					<Card.Description>Number of clusters by member-count bucket. Click a bar to sample clusters in that range.</Card.Description>
				</Card.Header>
				<Card.Content>
					<div class="grid grid-cols-4 gap-3 items-end h-32">
						{#each sizeBuckets as bucket (bucket.label)}
							{@const isSel = selectedBucket?.label === bucket.label}
							<button
								type="button"
								class="flex flex-col items-center justify-end h-full group"
								onclick={() => (selectedBucket = isSel ? null : bucket)}
								aria-pressed={isSel}
								title={`${bucket.count} clusters`}
							>
								<span class="text-xs font-mono text-muted-foreground mb-1">{bucket.count}</span>
								<div
									class="w-full rounded-t transition-all {isSel ? 'bg-purple-600' : 'bg-purple-400 group-hover:bg-purple-500'}"
									style="height: {(bucket.count / bucketMax) * 100}%; min-height: 2px;"
								></div>
								<span class="text-xs mt-1 text-gray-700">{bucket.label}</span>
							</button>
						{/each}
					</div>
					{#if selectedBucket}
						<div class="mt-4 text-sm">
							<div class="font-medium mb-1">Sample clusters in {selectedBucket.label}</div>
							{#if bucketSampleClusters.length === 0}
								<p class="text-muted-foreground">No clusters in this bucket.</p>
							{:else}
								<ul class="space-y-1">
									{#each bucketSampleClusters as c (c.id)}
										<li class="flex items-center justify-between text-xs px-2 py-1 rounded bg-muted/40">
											<span class="truncate" title={c.label}>{c.label}</span>
											<span class="font-mono text-muted-foreground ml-2 shrink-0">{c.size} members</span>
										</li>
									{/each}
								</ul>
							{/if}
						</div>
					{/if}
				</Card.Content>
			</Card.Root>

			<!-- Section 3: Cluster Explorer -->
			<ClusterExplorer
				clusters={semanticStore.clusters}
				loading={semanticStore.loading.clusters}
				onRefresh={() => semanticStore.loadClusters(20)}
				maxDisplay={10}
			/>
		{:else}
			<!-- Section 3: Empty State -->
			<SemanticEmptyState
				{readiness}
				{analysisProgress}
				{analysisRunning}
				onAnalyze={triggerAnalyzeAll}
			/>
		{/if}

		<!-- Section 4: Maintenance Tools (Collapsible) -->
		<Card.Root class="border-gray-200">
			<button type="button"
				class="w-full px-6 py-4 flex items-center justify-between hover:bg-muted/50 transition-colors"
				onclick={() => showMaintenance = !showMaintenance}
			>
				<div class="flex items-center gap-3">
					<Wrench class="w-5 h-5 text-gray-600" />
					<div class="text-left">
						<h3 class="font-medium">System Diagnostics & Maintenance</h3>
						<p class="text-sm text-muted-foreground">Connection tests, validation, and cleanup tools</p>
					</div>
				</div>
				{#if showMaintenance}
					<ChevronUp class="w-5 h-5 text-gray-400" />
				{:else}
					<ChevronDown class="w-5 h-5 text-gray-400" />
				{/if}
			</button>

			{#if showMaintenance}
				<Card.Content class="pt-0 pb-6">
					<SystemDiagnosticsPanel />
				</Card.Content>
			{/if}
		</Card.Root>
	</div>

	<!-- Last Updated -->
	{#if semanticStore.lastFetch}
		<div class="text-sm text-muted-foreground mt-6 text-center">
			Last updated: {semanticStore.lastFetch.toLocaleString()}
		</div>
	{/if}
</AdminPage>
