<script lang="ts">
	import type { DetailedScraperProgress } from '$lib/stores/scraperStore.svelte';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Progress } from '$lib/components/ui/progress';
	import {
		Loader2,
		Activity,
		Globe,
		CheckCircle,
		XCircle,
		Search,
		Timer,
		Gauge,
		HardDrive
	} from '@lucide/svelte';

	let { progress }: { progress: DetailedScraperProgress } = $props();

	let elapsedFormatted = $derived.by(() => {
		const ms = progress.totalElapsedMs;
		if (!ms) return '0s';
		const totalSec = Math.floor(ms / 1000);
		const h = Math.floor(totalSec / 3600);
		const m = Math.floor((totalSec % 3600) / 60);
		const s = totalSec % 60;
		if (h > 0) return `${h}h ${m}m ${s}s`;
		if (m > 0) return `${m}m ${s}s`;
		return `${s}s`;
	});

	let etaFormatted = $derived.by(() => {
		const ms = progress.estimatedRemainingMs;
		if (!ms || ms <= 0) return null;
		const totalSec = Math.floor(ms / 1000);
		const h = Math.floor(totalSec / 3600);
		const m = Math.floor((totalSec % 3600) / 60);
		const s = totalSec % 60;
		if (h > 0) return `~${h}h ${m}m remaining`;
		if (m > 0) return `~${m}m ${s}s remaining`;
		return `~${s}s remaining`;
	});

	let bytesFormatted = $derived.by(() => {
		const bytes = progress.bytesDownloaded;
		if (!bytes) return '0 B';
		if (bytes < 1024) return `${bytes} B`;
		if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
		return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
	});

	let qualityPercent = $derived(Math.round((progress.averageQualityScore ?? 0) * 100));
	let confidencePercent = $derived(Math.round((progress.extractionConfidence ?? 0) * 100));
</script>

<Card class="border-blue-500/50 shadow-blue-500/10 shadow-md">
	<CardHeader class="pb-3">
		<CardTitle class="flex items-center justify-between">
			<div class="flex items-center gap-2">
				<Loader2 class="h-5 w-5 text-blue-500 animate-spin" />
				<span class="text-blue-600 dark:text-blue-400">Live Run Progress</span>
				<Badge variant="outline" class="text-xs font-mono">
					Run #{progress.runId}
				</Badge>
			</div>
			<div class="flex items-center gap-2 text-sm font-normal text-muted-foreground">
				<Timer class="h-4 w-4" />
				{elapsedFormatted}
			</div>
		</CardTitle>
	</CardHeader>
	<CardContent class="space-y-4">
		<!-- Overall Progress -->
		<div class="space-y-2">
			<div class="flex items-center justify-between text-sm">
				<div class="flex items-center gap-2">
					<Badge variant="default">{progress.phaseDisplayName || progress.phase}</Badge>
					{#if progress.subPhaseDisplayName || progress.subPhase}
						<span class="text-muted-foreground">{progress.subPhaseDisplayName || progress.subPhase}</span>
					{/if}
				</div>
				<div class="flex items-center gap-2">
					<span class="font-medium">{Math.round(progress.progressPercentage)}%</span>
					{#if etaFormatted}
						<span class="text-muted-foreground text-xs">{etaFormatted}</span>
					{/if}
				</div>
			</div>
			<Progress value={progress.progressPercentage} class="h-2.5" />
		</div>

		<!-- Current Activity -->
		{#if progress.currentAction || progress.currentUrl}
			<div class="flex items-start gap-2 text-sm bg-muted/50 rounded-md px-3 py-2">
				<Activity class="h-4 w-4 mt-0.5 shrink-0 text-blue-500" />
				<div class="min-w-0">
					{#if progress.currentAction}
						<p class="font-medium">{progress.currentAction}</p>
					{/if}
					{#if progress.currentUrl}
						<p class="text-muted-foreground truncate text-xs">{progress.currentUrl}</p>
					{/if}
				</div>
			</div>
		{/if}

		<!-- Items Metrics Grid -->
		<div class="grid grid-cols-2 sm:grid-cols-4 gap-3">
			<div class="rounded-md border px-3 py-2 text-center">
				<div class="text-lg font-bold">{progress.itemsFound}</div>
				<div class="text-xs text-muted-foreground">Found</div>
			</div>
			<div class="rounded-md border px-3 py-2 text-center">
				<div class="text-lg font-bold">{progress.itemsProcessed}</div>
				<div class="text-xs text-muted-foreground">Processed</div>
			</div>
			<div class="rounded-md border px-3 py-2 text-center">
				<div class="text-lg font-bold text-green-600">{progress.itemsSuccessful}</div>
				<div class="text-xs text-muted-foreground flex items-center justify-center gap-1">
					<CheckCircle class="h-3 w-3 text-green-500" />
					Successful
				</div>
			</div>
			<div class="rounded-md border px-3 py-2 text-center">
				<div class="text-lg font-bold text-red-600">{progress.itemsFailed}</div>
				<div class="text-xs text-muted-foreground flex items-center justify-center gap-1">
					<XCircle class="h-3 w-3 text-red-500" />
					Failed
				</div>
			</div>
		</div>

		<!-- Quality & Resources Row -->
		<div class="grid grid-cols-2 sm:grid-cols-4 gap-3 text-sm">
			<div class="flex items-center gap-2">
				<Gauge class="h-4 w-4 text-muted-foreground" />
				<div>
					<div class="font-medium">{qualityPercent}%</div>
					<div class="text-xs text-muted-foreground">Quality</div>
				</div>
			</div>
			<div class="flex items-center gap-2">
				<Gauge class="h-4 w-4 text-muted-foreground" />
				<div>
					<div class="font-medium">{confidencePercent}%</div>
					<div class="text-xs text-muted-foreground">Confidence</div>
				</div>
			</div>
			<div class="flex items-center gap-2">
				<Globe class="h-4 w-4 text-muted-foreground" />
				<div>
					<div class="font-medium">{progress.pagesLoaded}</div>
					<div class="text-xs text-muted-foreground">Pages</div>
				</div>
			</div>
			<div class="flex items-center gap-2">
				<HardDrive class="h-4 w-4 text-muted-foreground" />
				<div>
					<div class="font-medium">{bytesFormatted}</div>
					<div class="text-xs text-muted-foreground">Downloaded</div>
				</div>
			</div>
		</div>

		<!-- Discovery Stats -->
		{#if progress.discoveryStats}
			<div class="border-t pt-3">
				<div class="flex items-center gap-2 text-sm font-medium mb-2">
					<Search class="h-4 w-4 text-muted-foreground" />
					Discovery
				</div>
				<div class="grid grid-cols-2 sm:grid-cols-4 gap-2 text-sm">
					<div>
						<span class="text-muted-foreground">URLs Found:</span>
						<span class="font-medium ml-1">{progress.discoveryStats.totalUrlsDiscovered}</span>
					</div>
					<div>
						<span class="text-muted-foreground">Sailboats:</span>
						<span class="font-medium ml-1">{progress.discoveryStats.sailboatUrlsIdentified}</span>
					</div>
					<div>
						<span class="text-muted-foreground">Listings:</span>
						<span class="font-medium ml-1">{progress.discoveryStats.listingPagesFound}</span>
					</div>
					<div>
						<span class="text-muted-foreground">Details:</span>
						<span class="font-medium ml-1">{progress.discoveryStats.detailPagesFound}</span>
					</div>
					<div>
						<span class="text-muted-foreground">Dupes Skipped:</span>
						<span class="font-medium ml-1">{progress.discoveryStats.duplicatesAvoided}</span>
					</div>
					<div>
						<span class="text-muted-foreground">Remaining:</span>
						<span class="font-medium ml-1">{progress.discoveryStats.urlsRemaining}</span>
					</div>
				</div>
			</div>
		{/if}

		<!-- Browser State Footer -->
		{#if progress.browserState?.pageTitle}
			<div class="border-t pt-2 text-xs text-muted-foreground flex items-center gap-2">
				<Globe class="h-3 w-3" />
				<span class="truncate">{progress.browserState.pageTitle}</span>
				{#if progress.browserState.isLoading}
					<Loader2 class="h-3 w-3 animate-spin" />
				{/if}
			</div>
		{/if}
	</CardContent>
</Card>
