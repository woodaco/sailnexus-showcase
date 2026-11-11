<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import ConfigSection from '$lib/components/ui/config-section.svelte';
	import SubsectionHeader from '$lib/components/ui/subsection-header.svelte';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as Tooltip from '$lib/components/ui/tooltip';
	import {
		Brain,
		Activity,
		CheckCircle,
		XCircle,
		AlertTriangle,
		RefreshCw,
		Database
	} from '@lucide/svelte';
	import type { EmbeddingHealthResponse } from '$lib/services/apiService';

	interface Props {
		embeddingHealth: EmbeddingHealthResponse | null;
		loadingEmbeddingHealth: boolean;
		reindexing: boolean;
		onRefresh: () => void;
		onReindex: () => void;
	}

	let {
		embeddingHealth,
		loadingEmbeddingHealth,
		reindexing,
		onRefresh,
		onReindex
	}: Props = $props();
</script>

<ConfigSection
	id="vector-db-health"
	title="Vector Database"
	description="Embedding health, collection status, and reindexing"
	number={8}
	color="purple"
	icon={Database}
>
	{#snippet headerActions()}
		<Button variant="outline" onclick={onRefresh} disabled={loadingEmbeddingHealth} size="sm">
			<RefreshCw class="w-4 h-4 mr-1 {loadingEmbeddingHealth ? 'animate-spin' : ''}" />
			Refresh
		</Button>
		<Button variant="default" onclick={onReindex} disabled={reindexing} size="sm">
			{reindexing ? 'Reindexing...' : 'Reindex'}
		</Button>
	{/snippet}

	<div class="space-y-6" data-testid="vector-db-health-section">
		{#if loadingEmbeddingHealth}
			<div class="flex items-center justify-center py-8 gap-3">
				<RefreshCw class="w-5 h-5 text-purple-600 animate-spin" />
				<span class="text-muted-foreground">Loading vector database health...</span>
			</div>
		{:else if embeddingHealth}
			<!-- Health Status Overview -->
			<div class="grid grid-cols-2 lg:grid-cols-4 gap-4">
				<div class="p-4 bg-muted/50 rounded-lg" data-testid="embedding-health-status">
					<div class="flex items-center gap-2 mb-2">
						{#if embeddingHealth.healthy || embeddingHealth.success}
							<CheckCircle class="w-5 h-5 text-green-500" />
						{:else}
							<XCircle class="w-5 h-5 text-red-500" />
						{/if}
						<span class="text-sm font-medium">Status</span>
					</div>
					<p class="text-lg font-bold {(embeddingHealth.healthy || embeddingHealth.success) ? 'text-green-600' : 'text-red-600'}">
						{embeddingHealth.status || ((embeddingHealth.healthy || embeddingHealth.success) ? 'Healthy' : 'Unhealthy')}
					</p>
				</div>
				<div class="p-4 bg-muted/50 rounded-lg" data-testid="embedding-model-info">
					<div class="flex items-center gap-2 mb-2">
						<Brain class="w-5 h-5 text-purple-500" />
						<span class="text-sm font-medium">Model</span>
					</div>
					<p class="text-sm font-semibold truncate" title={embeddingHealth.embeddingModel}>
						{embeddingHealth.embeddingModel || 'N/A'}
					</p>
				</div>
				<div class="p-4 bg-muted/50 rounded-lg" data-testid="embedding-dimension-info">
					<div class="flex items-center gap-2 mb-2">
						<Activity class="w-5 h-5 text-blue-500" />
						<span class="text-sm font-medium">Dimensions</span>
					</div>
					<p class="text-lg font-bold">
						{embeddingHealth.embeddingDimension || embeddingHealth.expectedDimension || 'N/A'}
					</p>
				</div>
				<div class="p-4 bg-muted/50 rounded-lg" data-testid="embedding-point-count">
					<div class="flex items-center gap-2 mb-2">
						<Database class="w-5 h-5 text-indigo-500" />
						<span class="text-sm font-medium">Vectors</span>
					</div>
					<p class="text-lg font-bold">
						{embeddingHealth.collectionPointCount?.toLocaleString() ?? 'N/A'}
					</p>
				</div>
			</div>

			<!-- Collection Details -->
			<SubsectionHeader title="Collection Details" color="purple" />
			<div class="space-y-3">
				<div class="flex items-center justify-between p-3 bg-muted/30 rounded-lg" data-testid="collection-exists">
					<span class="text-sm font-medium">Collection Exists</span>
					<Badge variant={embeddingHealth.collectionExists ? 'default' : 'destructive'}>
						{embeddingHealth.collectionExists ? 'Yes' : 'No'}
					</Badge>
				</div>
				<div class="flex items-center justify-between p-3 bg-muted/30 rounded-lg" data-testid="dimension-match">
					<div class="flex items-center gap-2">
						<span class="text-sm font-medium">Dimension Match</span>
						{#if !embeddingHealth.collectionDimensionMatch && embeddingHealth.collectionExists}
							<Tooltip.Provider>
								<Tooltip.Root>
									<Tooltip.Trigger>
										<AlertTriangle class="w-4 h-4 text-amber-500" />
									</Tooltip.Trigger>
									<Tooltip.Content>
										<p class="text-sm">
											Expected: {embeddingHealth.expectedDimension}, Actual: {embeddingHealth.actualDimension}.
											Reindexing is recommended to fix this mismatch.
										</p>
									</Tooltip.Content>
								</Tooltip.Root>
							</Tooltip.Provider>
						{/if}
					</div>
					<Badge variant={embeddingHealth.collectionDimensionMatch ? 'default' : 'destructive'}>
						{embeddingHealth.collectionDimensionMatch ? 'Match' : 'Mismatch'}
					</Badge>
				</div>
				{#if embeddingHealth.expectedDimension && embeddingHealth.actualDimension}
					<div class="flex items-center justify-between p-3 bg-muted/30 rounded-lg">
						<span class="text-sm font-medium">Expected vs Actual Dimension</span>
						<span class="text-sm font-mono">
							{embeddingHealth.expectedDimension} / {embeddingHealth.actualDimension}
						</span>
					</div>
				{/if}
				{#if embeddingHealth.mode}
					<div class="flex items-center justify-between p-3 bg-muted/30 rounded-lg">
						<span class="text-sm font-medium">Mode</span>
						<Badge variant="outline">{embeddingHealth.mode}</Badge>
					</div>
				{/if}
			</div>

			<!-- Dimension Mismatch Warning -->
			{#if embeddingHealth.collectionExists && !embeddingHealth.collectionDimensionMatch}
				<div class="p-4 bg-amber-50 dark:bg-amber-900/20 border border-amber-200 dark:border-amber-800 rounded-lg" data-testid="dimension-mismatch-warning" role="alert">
					<div class="flex items-start gap-3">
						<AlertTriangle class="w-5 h-5 text-amber-600 flex-shrink-0 mt-0.5" />
						<div>
							<h4 class="font-semibold text-amber-800 dark:text-amber-200">Dimension Mismatch Detected</h4>
							<p class="text-sm text-amber-700 dark:text-amber-300 mt-1">
								The vector collection dimension ({embeddingHealth.actualDimension}) does not match
								the configured embedding dimension ({embeddingHealth.expectedDimension}).
								This can cause search quality degradation. Click "Reindex" to rebuild the collection
								with the correct dimensions.
							</p>
						</div>
					</div>
				</div>
			{/if}

			<!-- Status Message -->
			{#if embeddingHealth.message}
				<div class="text-sm text-muted-foreground p-3 bg-muted/20 rounded-lg" data-testid="embedding-health-message">
					{embeddingHealth.message}
				</div>
			{/if}

			{#if embeddingHealth.errorMessage}
				<div class="p-3 bg-red-50 dark:bg-red-900/20 border border-red-200 dark:border-red-800 rounded-lg text-sm text-red-700 dark:text-red-300" data-testid="embedding-error-message">
					{embeddingHealth.errorMessage}
				</div>
			{/if}
		{:else}
			<div class="flex flex-col items-center justify-center py-8 text-muted-foreground" data-testid="embedding-health-unavailable">
				<Database class="w-10 h-10 mb-3 opacity-50" />
				<p class="text-sm">Vector database health data is not available.</p>
				<Button variant="outline" size="sm" class="mt-3" onclick={onRefresh}>
					Retry
				</Button>
			</div>
		{/if}
	</div>
</ConfigSection>
