<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Progress } from '$lib/components/ui/progress';
	import { ChevronDown, ChevronRight, Loader2, CheckCircle } from '@lucide/svelte';
	import type { ExtractionProgress } from '$lib/types/fixturePipeline';

	interface Props {
		progress: ExtractionProgress;
		totalFixtures: number;
		percent: number;
		expanded: boolean;
		onToggle: () => void;
	}
	let { progress, totalFixtures, percent, expanded, onToggle }: Props = $props();
</script>

<Card>
	<CardHeader class="pb-3">
		<button type="button" class="flex items-center gap-2 w-full text-left" onclick={onToggle}>
			{#if expanded}
				<ChevronDown class="h-4 w-4" />
			{:else}
				<ChevronRight class="h-4 w-4" />
			{/if}
			<CardTitle class="text-sm font-medium">Extraction Progress</CardTitle>
			<Badge class="bg-blue-500/20 text-blue-400 border-blue-500/30 ml-auto">
				<Loader2 class="h-3 w-3 animate-spin mr-1" />
				{progress.completed_count ?? 0} / {totalFixtures} fixtures
			</Badge>
		</button>
	</CardHeader>
	{#if expanded}
		<CardContent>
			<div class="space-y-3">
				<Progress value={percent} max={100} class="h-2" />
				<div class="flex items-center justify-between text-sm text-muted-foreground">
					<span>
						{progress.listings_count ?? 0} listings,
						{progress.specs_count ?? 0} specs extracted
					</span>
					<span>{percent}%</span>
				</div>
				{#if progress.completed_fixtures && progress.completed_fixtures.length > 0}
					<div class="max-h-32 overflow-y-auto border rounded-md p-2 space-y-1">
						{#each progress.completed_fixtures as fixture}
							<div class="flex items-center gap-2 text-xs text-muted-foreground">
								<CheckCircle class="h-3 w-3 text-green-400 shrink-0" />
								<span class="truncate">{fixture}</span>
							</div>
						{/each}
					</div>
				{/if}
			</div>
		</CardContent>
	{/if}
</Card>
