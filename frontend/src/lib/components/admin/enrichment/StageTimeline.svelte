<script lang="ts">
	import {
		ENRICHMENT_STAGE_ORDER,
		EnrichmentStage,
		EnrichmentStageLabel,
		EnrichmentStatus,
		type BoatEnrichmentJobDto
	} from '$lib/types/enrichment';
	import { Check, X, Circle, Loader2 } from '@lucide/svelte';

	interface Props {
		job: BoatEnrichmentJobDto;
	}

	let { job }: Props = $props();

	const terminalStatuses = new Set<EnrichmentStatus>([
		EnrichmentStatus.Completed,
		EnrichmentStatus.Failed,
		EnrichmentStatus.Cancelled,
		EnrichmentStatus.DeadLettered
	]);

	type StageState = 'done' | 'active' | 'pending' | 'failed';

	const stages = $derived(
		ENRICHMENT_STAGE_ORDER.map<{ stage: EnrichmentStage; label: string; state: StageState }>(
			(stage) => {
				const current = job.currentStage;
				const isTerminal = terminalStatuses.has(job.status);
				let state: StageState;
				if (current === undefined) {
					state = job.status === EnrichmentStatus.Completed ? 'done' : 'pending';
				} else if (stage < current) {
					state = 'done';
				} else if (stage === current) {
					if (job.status === EnrichmentStatus.Failed || job.status === EnrichmentStatus.DeadLettered) {
						state = 'failed';
					} else if (isTerminal && job.status === EnrichmentStatus.Completed) {
						state = 'done';
					} else {
						state = 'active';
					}
				} else {
					state = job.status === EnrichmentStatus.Completed ? 'done' : 'pending';
				}
				return { stage, label: EnrichmentStageLabel[stage], state };
			}
		)
	);
</script>

<ol class="flex items-start gap-2 overflow-x-auto py-2" aria-label="Enrichment pipeline stages">
	{#each stages as item, i (item.stage)}
		<li class="flex min-w-0 flex-1 items-center gap-2">
			<div
				class="flex h-8 w-8 shrink-0 items-center justify-center rounded-full border-2 text-xs font-semibold"
				class:bg-emerald-500={item.state === 'done'}
				class:border-emerald-500={item.state === 'done'}
				class:text-white={item.state === 'done' || item.state === 'active' || item.state === 'failed'}
				class:bg-blue-500={item.state === 'active'}
				class:border-blue-500={item.state === 'active'}
				class:bg-red-500={item.state === 'failed'}
				class:border-red-500={item.state === 'failed'}
				class:border-muted-foreground={item.state === 'pending'}
				class:text-muted-foreground={item.state === 'pending'}
			>
				{#if item.state === 'done'}
					<Check class="h-4 w-4" />
				{:else if item.state === 'active'}
					<Loader2 class="h-4 w-4 animate-spin" />
				{:else if item.state === 'failed'}
					<X class="h-4 w-4" />
				{:else}
					<Circle class="h-4 w-4" />
				{/if}
			</div>
			<span
				class="truncate text-xs"
				class:text-foreground={item.state !== 'pending'}
				class:text-muted-foreground={item.state === 'pending'}
			>
				{item.label}
			</span>
			{#if i < stages.length - 1}
				<div
					class="mx-1 h-0.5 flex-1"
					class:bg-emerald-500={item.state === 'done'}
					class:bg-muted={item.state !== 'done'}
				></div>
			{/if}
		</li>
	{/each}
</ol>
