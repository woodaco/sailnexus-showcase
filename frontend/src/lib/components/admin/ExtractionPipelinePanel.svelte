<script lang="ts">
	import { onMount } from 'svelte';
	import { getCaptures, getCaptureById, getCaptureStats } from '$lib/services/extractionCaptureService';
	import type { PipelineCaptureListItem, PipelineCapture, CaptureStats } from '$lib/types/extractionPipeline';
	import { getStageInfo, getQualityColor } from '$lib/types/extractionPipeline';
	import DomReplayViewer from '$lib/components/admin/scrapers/extraction/DomReplayViewer.svelte';

	// Shadcn components
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '$lib/components/ui/table';
	import * as Dialog from '$lib/components/ui/dialog';

	// Icons
	import {
		CheckCircle,
		XCircle,
		Eye,
		Play,
		X,
		RotateCw,
		ChevronLeft,
		ChevronRight,
		ChevronDown,
		ChevronUp,
		BarChart3,
		Clock,
		Target,
		Activity,
		Zap,
		AlertTriangle,
		BookOpen,
		Cpu,
		Hash,
		Code
	} from '@lucide/svelte';

	import LoadingSpinner from '$lib/components/common/LoadingSpinner.svelte';

	let { scraperId }: { scraperId: number } = $props();

	let stats = $state<CaptureStats | null>(null);
	let captures = $state<PipelineCaptureListItem[]>([]);
	let totalCount = $state(0);
	let currentPage = $state(1);
	let pageSize = 20;
	let loading = $state(true);
	let error = $state<string | null>(null);

	let selectedCapture = $state<PipelineCapture | null>(null);
	let detailLoading = $state(false);
	let detailDialogOpen = $state(false);

	// DOM Replay overlay state
	let replayCaptureId = $state<number | null>(null);
	let replaySourceUrl = $state<string | null>(null);

	// Extracted data toggle in detail dialog
	let showExtractedData = $state(false);

	let totalPages = $derived(Math.max(1, Math.ceil(totalCount / pageSize)));

	onMount(() => {
		loadData();
	});

	async function loadData() {
		loading = true;
		error = null;
		try {
			const [statsResult, capturesResult] = await Promise.all([
				getCaptureStats(),
				getCaptures({
					scraperConfigurationId: scraperId,
					page: currentPage,
					pageSize,
					sortDescending: true
				})
			]);
			stats = statsResult;
			captures = capturesResult.items;
			totalCount = capturesResult.totalCount;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load extraction data';
		} finally {
			loading = false;
		}
	}

	async function loadPage(page: number) {
		currentPage = page;
		error = null;
		try {
			const result = await getCaptures({
				scraperConfigurationId: scraperId,
				page: currentPage,
				pageSize,
				sortDescending: true
			});
			captures = result.items;
			totalCount = result.totalCount;
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to load captures';
		}
	}

	async function openDetail(captureId: number) {
		detailLoading = true;
		detailDialogOpen = true;
		selectedCapture = null;
		showExtractedData = false;
		try {
			selectedCapture = await getCaptureById(captureId);
		} catch (err) {
			selectedCapture = null;
		} finally {
			detailLoading = false;
		}
	}

	function formatDurationMs(ms: number): string {
		if (ms < 1000) return `${Math.round(ms)}ms`;
		if (ms < 60000) return `${(ms / 1000).toFixed(1)}s`;
		return `${(ms / 60000).toFixed(1)}m`;
	}

	function formatTimeAgo(dateStr: string): string {
		const date = new Date(dateStr);
		const now = new Date();
		const diffMs = now.getTime() - date.getTime();
		const diffMin = Math.floor(diffMs / 60000);
		if (diffMin < 1) return 'just now';
		if (diffMin < 60) return `${diffMin}m ago`;
		const diffHr = Math.floor(diffMin / 60);
		if (diffHr < 24) return `${diffHr}h ago`;
		const diffDay = Math.floor(diffHr / 24);
		return `${diffDay}d ago`;
	}

	function truncateUrl(url: string, maxLen: number = 50): string {
		if (url.length <= maxLen) return url;
		return url.slice(0, maxLen) + '...';
	}

	function openReplay(captureId: number, sourceUrl: string) {
		replayCaptureId = captureId;
		replaySourceUrl = sourceUrl;
		detailDialogOpen = false;
	}

	function closeReplay() {
		replayCaptureId = null;
		replaySourceUrl = null;
	}

	function formatExtractedData(data: Record<string, unknown> | null): string {
		if (!data) return 'null';
		try {
			return JSON.stringify(data, null, 2);
		} catch {
			return String(data);
		}
	}
</script>

{#if loading}
	<div class="flex items-center justify-center h-64">
		<LoadingSpinner size="lg" />
	</div>
{:else if error && captures.length === 0}
	<Card>
		<CardContent class="flex flex-col items-center justify-center py-12 space-y-4">
			<AlertTriangle class="h-12 w-12 text-destructive" />
			<p class="text-muted-foreground">{error}</p>
			<Button onclick={loadData} variant="outline">
				<RotateCw class="h-4 w-4 mr-2" />
				Retry
			</Button>
		</CardContent>
	</Card>
{:else if totalCount === 0 && !error}
	<Card>
		<CardContent class="flex flex-col items-center justify-center py-12 space-y-4">
			<BarChart3 class="h-12 w-12 text-muted-foreground" />
			<div class="text-center">
				<p class="text-lg font-medium">No Extraction Captures</p>
				<p class="text-sm text-muted-foreground">
					Pipeline captures will appear here after the scraper runs with extraction enabled.
				</p>
			</div>
		</CardContent>
	</Card>
{:else}
	<div class="space-y-6">
		<!-- Stats Overview -->
		{#if stats}
			<div class="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-5 gap-4">
				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">Total Captures</CardTitle>
						<Hash class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold">{stats.totalCaptures.toLocaleString()}</div>
					</CardContent>
				</Card>

				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">Success Rate</CardTitle>
						<Target class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold">{Math.round(stats.successRate * 100)}%</div>
						<p class="text-xs text-muted-foreground">
							{stats.successfulCaptures} / {stats.totalCaptures}
						</p>
					</CardContent>
				</Card>

				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">Avg Duration</CardTitle>
						<Clock class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold">{formatDurationMs(stats.averageDurationMs)}</div>
					</CardContent>
				</Card>

				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">Avg Quality</CardTitle>
						<Activity class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold">{Math.round(stats.averageQualityScore * 100)}%</div>
					</CardContent>
				</Card>

				<Card>
					<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
						<CardTitle class="text-sm font-medium">Last 24h</CardTitle>
						<Zap class="h-4 w-4 text-muted-foreground" />
					</CardHeader>
					<CardContent>
						<div class="text-2xl font-bold">{stats.capturesLast24Hours}</div>
					</CardContent>
				</Card>
			</div>
		{/if}

		<!-- Captures Table -->
		<Card>
			<CardHeader>
				<CardTitle>Pipeline Captures</CardTitle>
				<CardDescription>
					{totalCount} capture{totalCount !== 1 ? 's' : ''} recorded
				</CardDescription>
			</CardHeader>
			<CardContent>
				{#if error}
					<div class="text-sm text-destructive mb-4">{error}</div>
				{/if}
				<div class="overflow-x-auto">
					<Table>
						<TableHeader>
							<TableRow>
								<TableHead class="w-[60px]">Status</TableHead>
								<TableHead>Source URL</TableHead>
								<TableHead>Quality</TableHead>
								<TableHead>Final Stage</TableHead>
								<TableHead>Steps</TableHead>
								<TableHead>Duration</TableHead>
								<TableHead>Time</TableHead>
								<TableHead class="w-[100px]">Actions</TableHead>
							</TableRow>
						</TableHeader>
						<TableBody>
							{#each captures as capture (capture.id)}
								<TableRow>
									<TableCell>
										{#if capture.extractionSuccess}
											<CheckCircle class="h-5 w-5 text-green-500" />
										{:else}
											<XCircle class="h-5 w-5 text-red-500" />
										{/if}
									</TableCell>
									<TableCell class="max-w-[250px]">
										<span class="text-sm truncate block" title={capture.sourceUrl}>
											{truncateUrl(capture.sourceUrl)}
										</span>
									</TableCell>
									<TableCell>
										<Badge variant="outline" class={getQualityColor(capture.qualityLevel)}>
											{capture.qualityLevel} ({Math.round(capture.qualityScore * 100)}%)
										</Badge>
									</TableCell>
									<TableCell>
										<span class="text-sm">{getStageInfo(capture.finalStage).label}</span>
									</TableCell>
									<TableCell>
										<span class="text-sm">
											{capture.stepCount}
											{#if capture.failedStepCount > 0}
												<span class="text-red-500 ml-1">({capture.failedStepCount} failed)</span>
											{/if}
										</span>
									</TableCell>
									<TableCell>
										<span class="text-sm">{formatDurationMs(capture.totalDurationMs)}</span>
									</TableCell>
									<TableCell>
										<span class="text-sm text-muted-foreground" title={new Date(capture.capturedAt).toLocaleString()}>
											{formatTimeAgo(capture.capturedAt)}
										</span>
									</TableCell>
									<TableCell>
										<div class="flex items-center gap-1">
											<Button variant="ghost" size="sm" onclick={() => openDetail(capture.id)} title="View details">
												<Eye class="h-4 w-4" />
											</Button>
											{#if capture.hasVisualCapture}
												<Button variant="ghost" size="sm" onclick={() => openReplay(capture.id, capture.sourceUrl)} title="DOM Replay">
													<Play class="h-4 w-4" />
												</Button>
											{/if}
										</div>
									</TableCell>
								</TableRow>
							{/each}
						</TableBody>
					</Table>
				</div>

				<!-- Pagination -->
				{#if totalCount > pageSize}
					<div class="flex items-center justify-between mt-4">
						<p class="text-sm text-muted-foreground">
							Page {currentPage} of {totalPages}
						</p>
						<div class="flex items-center space-x-2">
							<Button
								variant="outline"
								size="sm"
								disabled={currentPage <= 1}
								onclick={() => loadPage(currentPage - 1)}
							>
								<ChevronLeft class="h-4 w-4" />
							</Button>
							<Button
								variant="outline"
								size="sm"
								disabled={currentPage >= totalPages}
								onclick={() => loadPage(currentPage + 1)}
							>
								<ChevronRight class="h-4 w-4" />
							</Button>
						</div>
					</div>
				{/if}
			</CardContent>
		</Card>
	</div>
{/if}

<!-- Full-screen DOM Replay overlay -->
{#if replayCaptureId}
	<div class="fixed inset-0 z-50 bg-slate-900">
		<div class="h-full flex flex-col">
			<div class="flex items-center justify-between p-4 border-b border-cyan-400/20">
				<h2 class="text-lg font-semibold text-cyan-100">DOM Replay Viewer</h2>
				<button type="button"
					class="p-2 text-cyan-300/60 hover:text-cyan-300 transition-colors"
					onclick={closeReplay}
				>
					<X class="w-5 h-5" />
				</button>
			</div>
			<div class="flex-1 overflow-hidden">
				<DomReplayViewer captureId={replayCaptureId} sourceUrl={replaySourceUrl ?? undefined} />
			</div>
		</div>
	</div>
{/if}

<!-- Capture Detail Dialog -->
<Dialog.Root bind:open={detailDialogOpen}>
	<Dialog.Content class="max-w-3xl max-h-[85vh] overflow-y-auto">
		<Dialog.Header>
			<div class="flex items-center justify-between">
				<Dialog.Title>Capture Detail</Dialog.Title>
				{#if selectedCapture?.hasVisualCapture}
					<Button variant="outline" size="sm" onclick={() => openReplay(selectedCapture!.id, selectedCapture!.sourceUrl)}>
						<Play class="h-4 w-4 mr-2" />
						View DOM Replay
					</Button>
				{/if}
			</div>
			{#if selectedCapture}
				<Dialog.Description>
					{selectedCapture.sourceUrl}
				</Dialog.Description>
			{/if}
		</Dialog.Header>

		{#if detailLoading}
			<div class="flex items-center justify-center py-12">
				<LoadingSpinner size="md" />
			</div>
		{:else if selectedCapture}
			<div class="space-y-6 mt-4">
				<!-- Overview -->
				<div class="grid grid-cols-2 sm:grid-cols-4 gap-4">
					<div>
						<span class="text-xs text-muted-foreground">Status</span>
						<div class="flex items-center space-x-1 mt-1">
							{#if selectedCapture.extractionSuccess}
								<CheckCircle class="h-4 w-4 text-green-500" />
								<span class="text-sm font-medium">Success</span>
							{:else}
								<XCircle class="h-4 w-4 text-red-500" />
								<span class="text-sm font-medium">Failed</span>
							{/if}
						</div>
					</div>
					<div>
						<span class="text-xs text-muted-foreground">Quality</span>
						<p class="text-sm font-medium mt-1 {getQualityColor(selectedCapture.qualityLevel)}">
							{selectedCapture.qualityLevel} ({Math.round(selectedCapture.qualityScore * 100)}%)
						</p>
					</div>
					<div>
						<span class="text-xs text-muted-foreground">Duration</span>
						<p class="text-sm font-medium mt-1">{formatDurationMs(selectedCapture.totalDurationMs)}</p>
					</div>
					<div>
						<span class="text-xs text-muted-foreground">Learning Rules</span>
						<p class="text-sm font-medium mt-1">{selectedCapture.appliedLearningRulesCount}</p>
					</div>
				</div>

				<!-- Pipeline Steps -->
				<div>
					<h4 class="text-sm font-semibold mb-3">Pipeline Steps</h4>
					<div class="space-y-2">
						{#each selectedCapture.steps as step (step.id)}
							<div class="border rounded-lg p-3 space-y-2">
								<div class="flex items-center justify-between">
									<div class="flex items-center space-x-2">
										{#if step.success}
											<CheckCircle class="h-4 w-4 text-green-500 flex-shrink-0" />
										{:else}
											<XCircle class="h-4 w-4 text-red-500 flex-shrink-0" />
										{/if}
										<span class="text-sm font-medium">{getStageInfo(step.stageName).label}</span>
									</div>
									<span class="text-xs text-muted-foreground">{formatDurationMs(step.durationMs)}</span>
								</div>

								{#if step.decision}
									<p class="text-xs text-muted-foreground">
										<span class="font-medium">Decision:</span> {step.decision}
									</p>
								{/if}

								{#if step.error}
									<p class="text-xs text-red-500">
										<span class="font-medium">Error:</span> {step.error}
									</p>
								{/if}

								<div class="flex flex-wrap gap-3 text-xs text-muted-foreground">
									{#if step.fieldCount !== null}
										<span>Fields: {step.fieldCount}</span>
									{/if}
									{#if step.llmModel}
										<span class="flex items-center gap-1">
											<Cpu class="h-3 w-3" />
											{step.llmModel}
										</span>
									{/if}
									{#if step.tokenCount !== null}
										<span>Tokens: {step.tokenCount.toLocaleString()}</span>
									{/if}
									{#if step.completenessScore !== null}
										<span>Completeness: {Math.round(step.completenessScore * 100)}%</span>
									{/if}
								</div>

								{#if step.validationErrors && step.validationErrors.length > 0}
									<div class="text-xs">
										<span class="font-medium text-red-500">Validation Errors:</span>
										<ul class="list-disc list-inside text-red-500 mt-1">
											{#each step.validationErrors as ve}
												<li>{ve}</li>
											{/each}
										</ul>
									</div>
								{/if}
							</div>
						{/each}
					</div>
				</div>

				<!-- Applied Learning Rules -->
				{#if selectedCapture.appliedLearningRules.length > 0}
					<div>
						<h4 class="text-sm font-semibold mb-3 flex items-center gap-2">
							<BookOpen class="h-4 w-4" />
							Applied Learning Rules
						</h4>
						<div class="space-y-2">
							{#each selectedCapture.appliedLearningRules as rule}
								<div class="border rounded-lg p-3 flex items-center justify-between">
									<div>
										<p class="text-sm font-medium">{rule.ruleName}</p>
										{#if rule.description}
											<p class="text-xs text-muted-foreground">{rule.description}</p>
										{/if}
										<div class="flex gap-2 mt-1">
											<Badge variant="outline" class="text-xs">{rule.ruleType}</Badge>
											{#if rule.appliedAtStage}
												<Badge variant="secondary" class="text-xs">{rule.appliedAtStage}</Badge>
											{/if}
										</div>
									</div>
									<div class="text-right">
										{#if rule.wasSuccessful}
											<CheckCircle class="h-4 w-4 text-green-500" />
										{:else}
											<XCircle class="h-4 w-4 text-red-500" />
										{/if}
									</div>
								</div>
							{/each}
						</div>
					</div>
				{/if}

				<!-- Overall Error -->
				{#if selectedCapture.overallError}
					<div class="border border-red-200 bg-red-50 dark:bg-red-950 dark:border-red-800 rounded-lg p-3">
						<div class="flex items-center gap-2 mb-1">
							<AlertTriangle class="h-4 w-4 text-red-500" />
							<span class="text-sm font-medium text-red-600 dark:text-red-400">Overall Error</span>
						</div>
						<p class="text-xs text-red-600 dark:text-red-400">{selectedCapture.overallError}</p>
					</div>
				{/if}

				<!-- Extracted Data -->
				{#if selectedCapture.extractedData}
					<div>
						<button type="button"
							class="flex items-center gap-2 text-sm font-semibold w-full text-left"
							onclick={() => showExtractedData = !showExtractedData}
						>
							<Code class="h-4 w-4" />
							Final Extracted Data
							{#if showExtractedData}
								<ChevronUp class="h-4 w-4 ml-auto" />
							{:else}
								<ChevronDown class="h-4 w-4 ml-auto" />
							{/if}
						</button>
						{#if showExtractedData}
							<pre class="mt-2 p-3 bg-muted rounded-lg text-xs overflow-auto max-h-[400px] whitespace-pre-wrap break-words">{formatExtractedData(selectedCapture.extractedData)}</pre>
						{/if}
					</div>
				{/if}
			</div>
		{/if}
	</Dialog.Content>
</Dialog.Root>
