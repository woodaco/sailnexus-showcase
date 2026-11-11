<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { ChevronDown, ChevronRight, Trash2, CheckCircle, XCircle, AlertTriangle, Clock } from '@lucide/svelte';
	import type { PipelineRunHistoryEntry } from '$lib/types/fixturePipeline';
	import { getRunStatusColor, getRunTypeLabel, formatDuration, formatPipelineDate } from './fixturePipelineHelpers';

	interface Props {
		runHistory: PipelineRunHistoryEntry[];
		expanded: boolean;
		actionInProgress: string | null;
		onToggle: () => void;
		onClearHistory: () => void;
	}
	let { runHistory, expanded, actionInProgress, onToggle, onClearHistory }: Props = $props();
</script>

<Card>
	<CardHeader class="pb-3">
		<div class="flex items-center w-full">
			<button type="button" class="flex items-center gap-2 flex-1 text-left" onclick={onToggle}>
				{#if expanded}
					<ChevronDown class="h-4 w-4" />
				{:else}
					<ChevronRight class="h-4 w-4" />
				{/if}
				<CardTitle class="text-sm font-medium">Run History</CardTitle>
				{#if runHistory.length > 0}
					<Badge variant="secondary" class="text-xs">{runHistory.length} runs</Badge>
				{/if}
			</button>
			{#if runHistory.length > 0}
				<Button
					variant="ghost"
					size="sm"
					class="h-7 px-2 text-xs text-muted-foreground hover:text-destructive"
					onclick={onClearHistory}
					disabled={actionInProgress !== null}
				>
					<Trash2 class="h-3 w-3 mr-1" />
					Clear
				</Button>
			{/if}
		</div>
	</CardHeader>
	{#if expanded}
		<CardContent>
			{#if runHistory.length === 0}
				<p class="text-sm text-muted-foreground py-4 text-center">No pipeline runs recorded yet</p>
			{:else}
				<div class="space-y-2">
					{#each runHistory as run (run.id)}
						<div class="flex items-center justify-between p-3 border rounded-lg hover:bg-muted/30 transition-colors">
							<div class="flex items-center gap-3">
								<Badge class={getRunStatusColor(run.status)}>
									{#if run.status === 'complete'}
										<CheckCircle class="h-3 w-3 mr-1" />
									{:else if run.status === 'error'}
										<XCircle class="h-3 w-3 mr-1" />
									{:else}
										<AlertTriangle class="h-3 w-3 mr-1" />
									{/if}
									{run.status}
								</Badge>
								<Badge variant="outline" class="text-xs">{getRunTypeLabel(run.type)}</Badge>
							</div>
							<div class="flex items-center gap-4 text-xs text-muted-foreground">
								{#if run.fixtures_captured > 0}
									<span>{run.fixtures_captured} fixtures</span>
								{/if}
								{#if run.listings_extracted > 0}
									<span>{run.listings_extracted} listings</span>
								{/if}
								{#if run.models_extracted > 0}
									<span>{run.models_extracted} models</span>
								{/if}
								<span class="flex items-center gap-1">
									<Clock class="h-3 w-3" />
									{formatDuration(run.duration_seconds)}
								</span>
								<span title={run.completed_at}>{formatPipelineDate(run.completed_at)}</span>
							</div>
						</div>
						{#if run.error}
							<div class="ml-4 p-2 text-xs text-red-400 bg-red-500/10 rounded border border-red-500/20 break-all">
								{run.error}
							</div>
						{/if}
					{/each}
				</div>
			{/if}
		</CardContent>
	{/if}
</Card>
