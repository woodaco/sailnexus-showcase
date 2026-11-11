<script lang="ts">
	// Addendum 8 L8 — Edit dialog for an existing managed instance.
	// Mirrors InstanceCreateDialog but omits immutable fields (name, model,
	// variant, engine, host port) per the backend UpdateInstanceRequest
	// DTO contract. Pre-populates from the incoming instance prop so the
	// admin sees the current values as defaults. Saving calls the store's
	// updateInstance which PUTs to /api/llm/managed-instances/{id}.
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Loader2 } from '@lucide/svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import SchedulePreview from './SchedulePreview.svelte';
	import type { ManagedInstance, KvCacheType } from '$lib/types/managedLlm';

	let { open = $bindable(), instance }: { open: boolean; instance: ManagedInstance } = $props();

	// Form state initialised with type-safe defaults; the $effect below
	// (which runs once on mount and again whenever `instance.id` or `open`
	// transitions to true) syncs the values from the incoming prop. This
	// pattern keeps $state(...) initialisers prop-free (silencing Svelte
	// "state_referenced_locally" warnings) and guarantees re-hydration on
	// every dialog open — even when the admin swaps to a different row
	// without closing the dialog in between.
	let contextSize = $state(0);
	let parallel = $state(1);
	let gpuLayers = $state(0);
	let embeddingMode = $state(false);
	let rerankerMode = $state(false);
	let mainGpuIndex = $state<number | null>(null);
	let additionalArgs = $state('');
	let memoryLimitGb = $state(0);
	let cpuLimit = $state(0);
	let capTextGen = $state(false);
	let capEmbedding = $state(false);
	let capVision = $state(false);
	let capToolCalling = $state(false);

	let cacheTypeK = $state<KvCacheType>('F16');
	let cacheTypeV = $state<KvCacheType>('F16');
	let flashAttention = $state(false);
	let threads = $state(0);
	let threadsBatch = $state(0);
	let batchSize = $state(0);
	let uBatchSize = $state(0);
	let tensorSplit = $state('');
	let useMlock = $state(false);
	let noMmap = $state(false);
	let showAdvanced = $state(false);

	let submitting = $state(false);

	// Re-hydrate every field whenever the incoming instance changes or the
	// dialog is (re)opened. Accessing `instance.id` + `open` via the props
	// marks both as dependencies for Svelte's reactivity graph.
	let lastHydratedKey = $state<string>('');
	$effect(() => {
		if (!open) return;
		const key = `${instance.id}:${instance.updatedAt}`;
		if (key === lastHydratedKey) return;
		lastHydratedKey = key;
		contextSize = instance.contextSize;
		parallel = instance.parallel;
		gpuLayers = instance.gpuLayers;
		embeddingMode = instance.embeddingMode;
		rerankerMode = instance.rerankerMode;
		mainGpuIndex = instance.mainGpuIndex;
		additionalArgs = instance.additionalArgs ?? '';
		memoryLimitGb = instance.memoryLimitBytes > 0
			? +(instance.memoryLimitBytes / 1_073_741_824).toFixed(2) : 0;
		cpuLimit = instance.cpuLimit;
		capTextGen = instance.capabilities.includes('TextGeneration');
		capEmbedding = instance.capabilities.includes('Embedding');
		capVision = instance.capabilities.includes('Vision');
		capToolCalling = instance.capabilities.includes('ToolCalling');
		cacheTypeK = instance.cacheTypeK;
		cacheTypeV = instance.cacheTypeV;
		flashAttention = instance.flashAttention;
		threads = instance.threads;
		threadsBatch = instance.threadsBatch;
		batchSize = instance.batchSize;
		uBatchSize = instance.uBatchSize;
		tensorSplit = instance.tensorSplit ?? '';
		useMlock = instance.useMlock;
		noMmap = instance.noMmap;
	});

	const contextWarning = $derived.by(() => {
		const rec = instance.modelFile?.recommendedContextSize ?? null;
		if (!rec) return '';
		if (contextSize > rec)
			return `Above model's recommended ${rec.toLocaleString()} — will waste memory unless rope scaling is tuned.`;
		if (contextSize < rec / 2)
			return `Well below recommended ${rec.toLocaleString()} — you're leaving the model's context capacity on the table.`;
		return '';
	});

	function buildCapabilities(): string[] {
		const caps: string[] = [];
		if (capTextGen) caps.push('TextGeneration');
		if (capEmbedding) caps.push('Embedding');
		if (capVision) caps.push('Vision');
		if (capToolCalling) caps.push('ToolCalling');
		return caps;
	}

	async function submit() {
		submitting = true;
		try {
			const updated = await managedLlmStore.updateInstance(instance.id, {
				contextSize,
				parallel,
				gpuLayers: instance.variant === 'Cuda' ? gpuLayers : 0,
				embeddingMode,
				rerankerMode,
				mainGpuIndex: instance.variant === 'Cuda' ? mainGpuIndex : null,
				additionalArgs: additionalArgs.trim() || null,
				memoryLimitBytes: memoryLimitGb > 0 ? Math.floor(memoryLimitGb * 1_073_741_824) : 0,
				cpuLimit: cpuLimit || 0,
				capabilities: buildCapabilities(),
				cacheTypeK,
				cacheTypeV,
				flashAttention,
				threads,
				threadsBatch,
				batchSize,
				uBatchSize,
				tensorSplit: tensorSplit.trim() || null,
				useMlock,
				noMmap
			});
			if (updated) open = false;
		} finally {
			submitting = false;
		}
	}
</script>

<Dialog bind:open>
	<DialogContent class="max-w-2xl max-h-[90vh] overflow-y-auto">
		<DialogHeader>
			<DialogTitle>Edit managed instance</DialogTitle>
			<DialogDescription>
				Changes take effect on next container restart. Immutable fields
				(name, model, variant) require delete + recreate.
			</DialogDescription>
		</DialogHeader>

		<div class="space-y-4">
			<div class="grid grid-cols-3 gap-3 rounded-md border border-muted p-3 text-sm">
				<div>
					<div class="text-xs text-muted-foreground">Name</div>
					<div class="font-mono">{instance.name}</div>
				</div>
				<div>
					<div class="text-xs text-muted-foreground">Variant</div>
					<div class="font-mono">{instance.variant}</div>
				</div>
				<div>
					<div class="text-xs text-muted-foreground">Model</div>
					<div class="font-mono truncate" title={instance.modelFile?.fileName ?? ''}>
						{instance.modelFile?.displayName ?? '—'}
					</div>
				</div>
			</div>

			<div class="grid grid-cols-2 gap-3">
				<div>
					<Label for="mle-ctx">Context size</Label>
					<Input id="mle-ctx" type="number" bind:value={contextSize} min={512} step={512} />
					{#if contextWarning}
						<p class="text-xs text-amber-500 mt-1">{contextWarning}</p>
					{/if}
				</div>
				<div>
					<Label for="mle-parallel">Parallel requests (-np)</Label>
					<Input id="mle-parallel" type="number" bind:value={parallel} min={1} max={32} />
				</div>
				{#if instance.variant === 'Cuda'}
					<div>
						<Label for="mle-gpulayers">GPU layers (--n-gpu-layers)</Label>
						<Input id="mle-gpulayers" type="number" bind:value={gpuLayers} min={0} max={999} />
					</div>
					<div>
						<Label for="mle-maingpu">Main GPU index (optional)</Label>
						<Input id="mle-maingpu" type="number" bind:value={mainGpuIndex} min={0} placeholder="any" />
					</div>
				{/if}
			</div>

			{#if instance.variant === 'Cuda'}
				<SchedulePreview
					engineId={instance.engineId}
					variant={instance.variant}
					modelSizeBytes={instance.modelFile?.sizeBytes ?? 0}
					contextSize={contextSize}
					parallel={parallel}
					mainGpuIndex={mainGpuIndex}
					tensorSplit={tensorSplit.trim() || null}
					tensorSplitGpuRefs={instance.tensorSplitGpuRefs}
					excludeInstanceId={instance.id}
				/>
			{/if}

			<div class="border-t pt-3">
				<Label class="mb-2 block">Capabilities served by this instance</Label>
				<div class="flex flex-wrap gap-3 text-sm">
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capTextGen} /> Text Generation</label>
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capEmbedding} /> Embedding</label>
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capVision} /> Vision</label>
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capToolCalling} /> Tool Calling</label>
				</div>
			</div>

			<div class="border-t pt-3 grid grid-cols-2 gap-3">
				<div class="flex items-center justify-between">
					<Label for="mle-embed">Embedding mode (--embedding)</Label>
					<Switch id="mle-embed" bind:checked={embeddingMode} />
				</div>
				<div class="flex items-center justify-between">
					<Label for="mle-rerank">Reranker (--reranking)</Label>
					<Switch id="mle-rerank" bind:checked={rerankerMode} />
				</div>
			</div>

			<div class="border-t pt-3 grid grid-cols-2 gap-3">
				<div>
					<Label for="mle-mem">Memory limit (GB; 0 = unlimited)</Label>
					<Input id="mle-mem" type="number" bind:value={memoryLimitGb} min={0} step={0.5} />
				</div>
				<div>
					<Label for="mle-cpu">CPU limit (cores; 0 = unlimited)</Label>
					<Input id="mle-cpu" type="number" bind:value={cpuLimit} min={0} step={0.5} />
				</div>
			</div>

			<div class="border-t pt-3">
				<button type="button" onclick={() => showAdvanced = !showAdvanced} class="text-sm text-cyan-400 hover:underline">
					{showAdvanced ? '▼' : '▶'} Advanced tuning (KV cache, Flash Attention, batching, threads, multi-GPU)
				</button>

				{#if showAdvanced}
					<div class="mt-3 space-y-3">
						<div class="grid grid-cols-2 gap-3">
							<div>
								<Label for="mle-cache-k">KV cache K type (--cache-type-k)</Label>
								<select id="mle-cache-k" bind:value={cacheTypeK}
									class="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm">
									<option value="F16">f16 (default)</option>
									<option value="Q8_0">q8_0 (50% VRAM)</option>
									<option value="Q4_0">q4_0 (25% VRAM)</option>
									<option value="Iq4Nl">iq4_nl</option>
									<option value="F32">f32</option>
								</select>
							</div>
							<div>
								<Label for="mle-cache-v">KV cache V type (--cache-type-v)</Label>
								<select id="mle-cache-v" bind:value={cacheTypeV}
									class="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm">
									<option value="F16">f16 (default)</option>
									<option value="Q8_0">q8_0 (50% VRAM)</option>
									<option value="Q4_0">q4_0 (25% VRAM)</option>
									<option value="Iq4Nl">iq4_nl</option>
									<option value="F32">f32</option>
								</select>
							</div>
						</div>

						<div class="flex items-center justify-between">
							<div>
								<Label for="mle-flash">Flash Attention (--flash-attn)</Label>
								<p class="text-xs text-muted-foreground">2–4× faster on modern GPUs. Requires matching cache types.</p>
							</div>
							<Switch id="mle-flash" bind:checked={flashAttention} />
						</div>

						<div class="grid grid-cols-2 gap-3">
							<div>
								<Label for="mle-threads">Threads (-t; 0 = auto)</Label>
								<Input id="mle-threads" type="number" bind:value={threads} min={0} max={256} />
							</div>
							<div>
								<Label for="mle-threads-batch">Batch threads (-tb; 0 = match)</Label>
								<Input id="mle-threads-batch" type="number" bind:value={threadsBatch} min={0} max={256} />
							</div>
							<div>
								<Label for="mle-batch">Batch size (-b; 0 = default 2048)</Label>
								<Input id="mle-batch" type="number" bind:value={batchSize} min={0} max={8192} />
							</div>
							<div>
								<Label for="mle-ubatch">µbatch (-ub; 0 = default 512)</Label>
								<Input id="mle-ubatch" type="number" bind:value={uBatchSize} min={0} max={8192} />
							</div>
						</div>

						<div>
							<Label for="mle-tensor-split">Tensor split (multi-GPU)</Label>
							<Input id="mle-tensor-split" bind:value={tensorSplit} placeholder='e.g., "3,1" for 75/25 across two GPUs' />
						</div>

						<div class="grid grid-cols-2 gap-3">
							<div class="flex items-center justify-between">
								<Label for="mle-mlock">Pin in RAM (--mlock)</Label>
								<Switch id="mle-mlock" bind:checked={useMlock} />
							</div>
							<div class="flex items-center justify-between">
								<Label for="mle-nommap">Disable mmap (--no-mmap)</Label>
								<Switch id="mle-nommap" bind:checked={noMmap} />
							</div>
						</div>
					</div>
				{/if}
			</div>

			<div class="border-t pt-3">
				<Label for="mle-extra">Additional raw args (power user)</Label>
				<Textarea id="mle-extra" bind:value={additionalArgs} placeholder="any flags not exposed above" class="font-mono text-xs" rows={2} />
			</div>
		</div>

		<DialogFooter>
			<Button variant="ghost" onclick={() => open = false} disabled={submitting}>Cancel</Button>
			<Button onclick={submit} disabled={submitting}>
				{#if submitting}<Loader2 class="h-4 w-4 mr-1 animate-spin" />{/if}
				{submitting ? 'Saving…' : 'Save changes'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
