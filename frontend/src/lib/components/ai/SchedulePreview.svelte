<script lang="ts">
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import type { LlmRuntimeVariant, PlanInstanceResponse } from '$lib/types/managedLlm';
	import { CheckCircle2, AlertTriangle, Loader2, Cpu } from '@lucide/svelte';

	let {
		engineId = null,
		variant,
		modelSizeBytes,
		contextSize,
		parallel,
		mainGpuIndex = null,
		tensorSplit = null,
		tensorSplitGpuRefs = null,
		excludeInstanceId = null,
	}: {
		engineId?: number | null;
		variant: LlmRuntimeVariant;
		modelSizeBytes: number;
		contextSize: number;
		parallel: number;
		mainGpuIndex?: number | null;
		tensorSplit?: string | null;
		tensorSplitGpuRefs?: string | null;
		excludeInstanceId?: number | null;
	} = $props();

	let plan = $state<PlanInstanceResponse | null>(null);
	let pending = $state(false);
	let debounceHandle: ReturnType<typeof setTimeout> | null = null;
	let seq = 0; // guards against stale response overwrites

	// CPU variant never touches the scheduler — short-circuit so we don't
	// spam the backend with plan requests that always return feasible/null.
	$effect(() => {
		if (variant !== 'Cuda') { plan = null; return; }
		// Re-run whenever any input changes.
		const inputs = {
			engineId, variant, modelSizeBytes, contextSize, parallel,
			mainGpuIndex, tensorSplit, tensorSplitGpuRefs, excludeInstanceId,
		};
		if (debounceHandle) clearTimeout(debounceHandle);
		debounceHandle = setTimeout(async () => {
			const mySeq = ++seq;
			pending = true;
			try {
				const resp = await managedLlmStore.planInstance({
					engineId: inputs.engineId,
					variant: inputs.variant,
					modelSizeBytes: inputs.modelSizeBytes,
					contextSize: inputs.contextSize,
					parallel: inputs.parallel,
					mainGpuIndex: inputs.mainGpuIndex,
					tensorSplit: inputs.tensorSplit,
					tensorSplitGpuRefs: inputs.tensorSplitGpuRefs,
					excludeInstanceId: inputs.excludeInstanceId ?? null,
				});
				if (mySeq === seq) plan = resp;
			} finally {
				if (mySeq === seq) pending = false;
			}
		}, 250);
	});

	function fmtGb(mb: number): string {
		if (!mb || mb <= 0) return '0';
		return (mb / 1024).toFixed(mb >= 10240 ? 1 : 2);
	}

	function engineName(id: number): string {
		return managedLlmStore.dockerEngines.find(e => e.id === id)?.name ?? `engine ${id}`;
	}
</script>

{#if variant === 'Cuda'}
	<div class="rounded-md border border-input bg-muted/30 px-3 py-2 text-xs space-y-1">
		<div class="flex items-center gap-2 text-muted-foreground uppercase tracking-wide text-[10px] font-medium">
			{#if pending}
				<Loader2 class="h-3 w-3 animate-spin" />
			{:else}
				<Cpu class="h-3 w-3" />
			{/if}
			Schedule preview
		</div>

		{#if plan === null}
			<div class="text-muted-foreground">
				{pending ? 'Planning…' : 'Fill in the form to see where this will land.'}
			</div>
		{:else if plan.feasible && plan.slots.length === 0}
			<div class="flex items-start gap-2 text-muted-foreground">
				<AlertTriangle class="h-3.5 w-3.5 mt-0.5 text-amber-300 flex-shrink-0" />
				<span>{plan.reason ?? 'No GPU capacity data yet — probe the engine to see the placement decision.'}</span>
			</div>
		{:else if plan.feasible}
			<div class="flex items-start gap-2 text-emerald-400">
				<CheckCircle2 class="h-3.5 w-3.5 mt-0.5 flex-shrink-0" />
				<div class="text-foreground space-y-0.5">
					<div>
						Will land on <span class="font-medium">{engineName(plan.engineId)}</span>
						{#each plan.slots as slot}
							<span class="ml-1">
								· GPU <span class="font-mono">#{slot.gpuRef}</span>
								<span class="text-muted-foreground">({slot.gpuName})</span>
							</span>
						{/each}
					</div>
					{#each plan.slots as slot}
						<div class="text-muted-foreground">
							GPU {slot.gpuRef}: reserve <span class="text-foreground">{fmtGb(slot.reservedMemoryMB)} GB</span>,
							leaves <span class="text-foreground">{fmtGb(slot.freeAfterMB)} GB</span> free
						</div>
					{/each}
				</div>
			</div>
		{:else}
			<div class="flex items-start gap-2 text-destructive">
				<AlertTriangle class="h-3.5 w-3.5 mt-0.5 flex-shrink-0" />
				<span>{plan.reason ?? 'Scheduler would reject this instance.'}</span>
			</div>
		{/if}
	</div>
{/if}
