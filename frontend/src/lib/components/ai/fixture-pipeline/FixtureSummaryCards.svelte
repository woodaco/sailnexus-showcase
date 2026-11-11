<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Activity, Server, FileText, Database, CheckCircle, XCircle, Loader2 } from '@lucide/svelte';
	import type { PipelineStatusResponse, PipelineStatus } from '$lib/types/fixturePipeline';
	import { getStatusColor, formatPipelineDate } from './fixturePipelineHelpers';

	interface Props {
		statusData: PipelineStatusResponse;
		pipelineStatus: PipelineStatus;
		isRunning: boolean;
	}
	let { statusData, pipelineStatus, isRunning }: Props = $props();
</script>

<div class="grid grid-cols-1 md:grid-cols-2 xl:grid-cols-4 gap-4">
	<!-- Pipeline Status -->
	<Card>
		<CardHeader class="pb-2">
			<CardTitle class="text-sm font-medium flex items-center gap-2">
				<Activity class="h-4 w-4" />
				Pipeline Status
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="space-y-2">
				<div class="flex items-center gap-2">
					<Badge class={getStatusColor(pipelineStatus)}>
						{#if isRunning}
							<Loader2 class="h-3 w-3 animate-spin mr-1" />
						{/if}
						{pipelineStatus}
					</Badge>
				</div>
				{#if statusData.pipeline.last_run}
					<p class="text-xs text-muted-foreground">
						Last run: {formatPipelineDate(statusData.pipeline.last_run)}
					</p>
				{/if}
				{#if statusData.pipeline.last_error && pipelineStatus === 'error'}
					<p class="text-xs text-red-400 break-all line-clamp-3" title={statusData.pipeline.last_error}>
						{statusData.pipeline.last_error}
					</p>
				{/if}
			</div>
		</CardContent>
	</Card>

	<!-- Services -->
	<Card>
		<CardHeader class="pb-2">
			<CardTitle class="text-sm font-medium flex items-center gap-2">
				<Server class="h-4 w-4" />
				Services
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="space-y-2">
				<div class="flex items-center justify-between">
					<span class="text-sm">FlareSolverr</span>
					{#if statusData.services.flaresolverr_available}
						<Badge class="bg-green-500/20 text-green-400 border-green-500/30">
							<CheckCircle class="h-3 w-3 mr-1" />
							Online
						</Badge>
					{:else}
						<Badge class="bg-red-500/20 text-red-400 border-red-500/30">
							<XCircle class="h-3 w-3 mr-1" />
							Offline
						</Badge>
					{/if}
				</div>
				<div class="flex items-center justify-between">
					<span class="text-sm">Local LLM</span>
					{#if statusData.services.llm_available}
						<Badge class="bg-green-500/20 text-green-400 border-green-500/30">
							<CheckCircle class="h-3 w-3 mr-1" />
							Online
						</Badge>
					{:else}
						<Badge class="bg-red-500/20 text-red-400 border-red-500/30">
							<XCircle class="h-3 w-3 mr-1" />
							Offline
						</Badge>
					{/if}
				</div>
			</div>
		</CardContent>
	</Card>

	<!-- Fixtures -->
	<Card>
		<CardHeader class="pb-2">
			<CardTitle class="text-sm font-medium flex items-center gap-2">
				<FileText class="h-4 w-4" />
				HTML Fixtures
			</CardTitle>
		</CardHeader>
		<CardContent>
			<div class="space-y-2">
				<p class="text-2xl font-bold">{statusData.fixtures.total}</p>
				{#if Object.keys(statusData.fixtures.by_site).length > 0}
					<div class="space-y-1">
						{#each Object.entries(statusData.fixtures.by_site) as [site, count]}
							<div class="flex items-center justify-between text-xs text-muted-foreground">
								<span class="truncate">{site}</span>
								<span class="font-medium">{count}</span>
							</div>
						{/each}
					</div>
				{:else}
					<p class="text-xs text-muted-foreground">No fixtures captured yet</p>
				{/if}
			</div>
		</CardContent>
	</Card>

	<!-- Seed Data -->
	<Card>
		<CardHeader class="pb-2">
			<CardTitle class="text-sm font-medium flex items-center gap-2">
				<Database class="h-4 w-4" />
				Seed Data
			</CardTitle>
		</CardHeader>
		<CardContent>
			{#if statusData.seed_data}
				<div class="space-y-2">
					<div class="flex items-center gap-4">
						<div>
							<p class="text-2xl font-bold">{statusData.seed_data.listings_count}</p>
							<p class="text-xs text-muted-foreground">listings</p>
						</div>
						<div>
							<p class="text-2xl font-bold">{statusData.seed_data.models_count}</p>
							<p class="text-xs text-muted-foreground">models</p>
						</div>
					</div>
					{#if statusData.seed_data.generated_at}
						<p class="text-xs text-muted-foreground">
							Generated: {formatPipelineDate(statusData.seed_data.generated_at)}
						</p>
					{/if}
				</div>
			{:else}
				<div class="space-y-1">
					<p class="text-sm text-muted-foreground">No seed data</p>
					<p class="text-xs text-muted-foreground">Run the pipeline to generate</p>
				</div>
			{/if}
		</CardContent>
	</Card>
</div>
