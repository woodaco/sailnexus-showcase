<script lang="ts">
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Switch } from '$lib/components/ui/switch';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Loader2 } from '@lucide/svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import { logger } from '$lib/utils/logger';
	import type { LlmRuntimeVariant, KvCacheType } from '$lib/types/managedLlm';
	import SchedulePreview from './SchedulePreview.svelte';

	let { open = $bindable() }: { open: boolean } = $props();

	const availableModels = $derived(
		managedLlmStore.modelFiles.filter(m => m.status === 'Complete')
	);

	// Core
	let name = $state('');
	let modelFileId = $state<number | null>(null);
	let variant = $state<LlmRuntimeVariant>('Cpu');
	let contextSize = $state(8192);
	let parallel = $state(1);
	let gpuLayers = $state(0);
	let embeddingMode = $state(false);
	let rerankerMode = $state(false);
	let mainGpuIndex = $state<number | null>(null);
	let additionalArgs = $state('');
	let memoryLimitGb = $state(0);
	let cpuLimit = $state(0);
	let capTextGen = $state(true);
	let capEmbedding = $state(false);
	let capVision = $state(false);
	let capToolCalling = $state(false);

	// Advanced tuning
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

	// One-time API key reveal state. Populated when the create succeeds;
	// the dialog switches from the config form to a reveal modal that the
	// admin must acknowledge before closing. After close the plaintext
	// is never shown again — only the rotate endpoint produces a new one.
	let revealedKey = $state<string | null>(null);
	let revealedKeySaved = $state(false);

	$effect(() => {
		if (modelFileId !== null) {
			const m = availableModels.find(f => f.id === modelFileId);
			if (m) {
				const caps = m.supportedCapabilities;
				capTextGen = caps.includes('TextGeneration');
				capEmbedding = caps.includes('Embedding');
				capVision = caps.includes('Vision');
				capToolCalling = caps.includes('ToolCalling');
				embeddingMode = capEmbedding && !capTextGen;
				if (m.recommendedContextSize) contextSize = m.recommendedContextSize;
			}
		}
	});

	const contextWarning = $derived.by(() => {
		if (modelFileId === null) return '';
		const m = availableModels.find(f => f.id === modelFileId);
		if (!m?.recommendedContextSize) return '';
		if (contextSize > m.recommendedContextSize)
			return `Above model's recommended ${m.recommendedContextSize.toLocaleString()} — will waste memory unless rope scaling is tuned.`;
		if (contextSize < m.recommendedContextSize / 2)
			return `Well below recommended ${m.recommendedContextSize.toLocaleString()} — you're leaving the model's context capacity on the table.`;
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
		if (!name.trim() || modelFileId === null) return;
		submitting = true;
		try {
			const created = await managedLlmStore.createInstance({
				name: name.trim(),
				modelFileId,
				variant,
				contextSize,
				parallel,
				gpuLayers: variant === 'Cuda' ? gpuLayers : 0,
				embeddingMode,
				rerankerMode,
				mainGpuIndex: variant === 'Cuda' ? mainGpuIndex : null,
				additionalArgs: additionalArgs.trim() || null,
				memoryLimitBytes: memoryLimitGb > 0 ? Math.floor(memoryLimitGb * 1_073_741_824) : 0,
				cpuLimit: cpuLimit || 0,
				capabilities: buildCapabilities(),
				hostPortRangeOverride: null,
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
			if (created) {
				// Stash the plaintext API key and surface the reveal UI.
				// We keep `open=true` so the dialog body switches to the
				// reveal pane; closing is gated on the admin ticking the
				// "I saved it" checkbox.
				revealedKey = created.apiKey;
				revealedKeySaved = false;
			}
		} finally {
			submitting = false;
		}
	}

	async function copyKey() {
		if (!revealedKey) return;
		try { await navigator.clipboard.writeText(revealedKey); } catch (err) { logger.debug('clipboard.writeText failed', { error: String(err) }); }
	}

	function closeAfterReveal() {
		revealedKey = null;
		revealedKeySaved = false;
		open = false;
	}

	function cacheArg(t: KvCacheType): string {
		switch (t) {
			case 'F16': return 'f16';
			case 'F32': return 'f32';
			case 'Q8_0': return 'q8_0';
			case 'Q4_0': return 'q4_0';
			case 'Iq4Nl': return 'iq4_nl';
		}
	}

	const previewCmd = $derived.by(() => {
		const m = availableModels.find(f => f.id === modelFileId);
		if (!m) return '';
		const args: string[] = [
			`--model /models/${m.fileName}`,
			'--port 8080',
			'--host 0.0.0.0',
			`--ctx-size ${contextSize}`,
			`--parallel ${parallel}`,
			`--n-gpu-layers ${variant === 'Cuda' ? gpuLayers : 0}`
		];
		if (embeddingMode) args.push('--embedding');
		if (rerankerMode) args.push('--reranking');
		if (variant === 'Cuda' && mainGpuIndex !== null) args.push(`--main-gpu ${mainGpuIndex}`);
		if (cacheTypeK !== 'F16') args.push(`--cache-type-k ${cacheArg(cacheTypeK)}`);
		if (cacheTypeV !== 'F16') args.push(`--cache-type-v ${cacheArg(cacheTypeV)}`);
		if (flashAttention) args.push('--flash-attn');
		if (threads > 0) args.push(`-t ${threads}`);
		if (threadsBatch > 0) args.push(`-tb ${threadsBatch}`);
		if (batchSize > 0) args.push(`-b ${batchSize}`);
		if (uBatchSize > 0) args.push(`-ub ${uBatchSize}`);
		if (tensorSplit.trim()) args.push(`--tensor-split ${tensorSplit.trim()}`);
		if (useMlock) args.push('--mlock');
		if (noMmap) args.push('--no-mmap');
		if (additionalArgs.trim()) args.push(additionalArgs.trim());
		return args.join(' \\\n    ');
	});
</script>

<Dialog bind:open>
	<DialogContent class="max-w-2xl max-h-[90vh] overflow-y-auto">
		{#if revealedKey}
			<DialogHeader>
				<DialogTitle>API key generated</DialogTitle>
				<DialogDescription>
					Save this key now — it will not be shown again. The router uses it
					automatically; you only need a copy for manual curl testing or to
					configure an external consumer. Rotate at any time from the instance
					detail view.
				</DialogDescription>
			</DialogHeader>
			<div class="space-y-4">
				<div class="rounded-md border border-amber-500/40 bg-amber-500/5 p-3 text-sm">
					<div class="font-mono break-all select-all">{revealedKey}</div>
				</div>
				<div class="flex items-center gap-2">
					<Button size="sm" variant="outline" onclick={copyKey}>Copy to clipboard</Button>
				</div>
				<label class="flex items-center gap-2 text-sm">
					<input type="checkbox" bind:checked={revealedKeySaved} class="h-4 w-4" />
					I've saved this key somewhere safe
				</label>
			</div>
			<DialogFooter>
				<Button onclick={closeAfterReveal} disabled={!revealedKeySaved}>Done</Button>
			</DialogFooter>
		{:else}
		<DialogHeader>
			<DialogTitle>New managed instance</DialogTitle>
			<DialogDescription>
				Spawn a llama-server container. An LlmServer row will be created automatically
				so the router picks up the new instance.
			</DialogDescription>
		</DialogHeader>

		<div class="space-y-4">
			<div>
				<Label for="mli-name">Name</Label>
				<Input id="mli-name" bind:value={name} placeholder="e.g., local-embed" />
			</div>

			<div>
				<Label for="mli-model">Model file</Label>
				<select id="mli-model" bind:value={modelFileId}
					class="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm">
					<option value={null}>-- Select a downloaded model --</option>
					{#each availableModels as m (m.id)}
						<option value={m.id}>{m.displayName} ({m.quantization})</option>
					{/each}
				</select>
				{#if availableModels.length === 0}
					<p class="text-xs text-muted-foreground mt-1">
						No downloaded models. Go to the Models tab to download one first.
					</p>
				{/if}
			</div>

			<div class="grid grid-cols-2 gap-3">
				<div>
					<Label for="mli-variant">Runtime variant</Label>
					<select id="mli-variant" bind:value={variant}
						class="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm">
						<option value="Cpu">CPU only</option>
						<option value="Cuda">NVIDIA CUDA (GPU)</option>
					</select>
				</div>
				<div>
					<Label for="mli-ctx">Context size</Label>
					<Input id="mli-ctx" type="number" bind:value={contextSize} min={512} step={512} />
					{#if contextWarning}
						<p class="text-xs text-amber-500 mt-1">{contextWarning}</p>
					{/if}
				</div>
				<div>
					<Label for="mli-parallel">Parallel requests (-np)</Label>
					<Input id="mli-parallel" type="number" bind:value={parallel} min={1} max={32} />
				</div>
				{#if variant === 'Cuda'}
					<div>
						<Label for="mli-gpulayers">GPU layers (--n-gpu-layers)</Label>
						<Input id="mli-gpulayers" type="number" bind:value={gpuLayers} min={0} max={999} />
					</div>
					<div>
						<Label for="mli-maingpu">Main GPU index (optional)</Label>
						<Input id="mli-maingpu" type="number" bind:value={mainGpuIndex} min={0} placeholder="any" />
					</div>
				{/if}
			</div>

			{#if variant === 'Cuda' && modelFileId !== null}
				{@const selected = availableModels.find(f => f.id === modelFileId)}
				<SchedulePreview
					engineId={null}
					variant={variant}
					modelSizeBytes={selected?.sizeBytes ?? 0}
					contextSize={contextSize}
					parallel={parallel}
					mainGpuIndex={mainGpuIndex}
					tensorSplit={tensorSplit.trim() || null}
					tensorSplitGpuRefs={null}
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
					<Label for="mli-embed">Embedding mode (--embedding)</Label>
					<Switch id="mli-embed" bind:checked={embeddingMode} />
				</div>
				<div class="flex items-center justify-between">
					<Label for="mli-rerank">Reranker (--reranking)</Label>
					<Switch id="mli-rerank" bind:checked={rerankerMode} />
				</div>
			</div>

			<div class="border-t pt-3 grid grid-cols-2 gap-3">
				<div>
					<Label for="mli-mem">Memory limit (GB; 0 = unlimited)</Label>
					<Input id="mli-mem" type="number" bind:value={memoryLimitGb} min={0} step={0.5} />
				</div>
				<div>
					<Label for="mli-cpu">CPU limit (cores; 0 = unlimited)</Label>
					<Input id="mli-cpu" type="number" bind:value={cpuLimit} min={0} step={0.5} />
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
								<Label for="mli-cache-k">KV cache K type (--cache-type-k)</Label>
								<select id="mli-cache-k" bind:value={cacheTypeK}
									class="flex h-10 w-full rounded-md border border-input bg-background px-3 py-2 text-sm">
									<option value="F16">f16 (default)</option>
									<option value="Q8_0">q8_0 (50% VRAM)</option>
									<option value="Q4_0">q4_0 (25% VRAM)</option>
									<option value="Iq4Nl">iq4_nl</option>
									<option value="F32">f32</option>
								</select>
							</div>
							<div>
								<Label for="mli-cache-v">KV cache V type (--cache-type-v)</Label>
								<select id="mli-cache-v" bind:value={cacheTypeV}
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
								<Label for="mli-flash">Flash Attention (--flash-attn)</Label>
								<p class="text-xs text-muted-foreground">2–4× faster on modern GPUs. Requires matching cache types.</p>
							</div>
							<Switch id="mli-flash" bind:checked={flashAttention} />
						</div>

						<div class="grid grid-cols-2 gap-3">
							<div>
								<Label for="mli-threads">Threads (-t; 0 = auto)</Label>
								<Input id="mli-threads" type="number" bind:value={threads} min={0} max={256} />
							</div>
							<div>
								<Label for="mli-threads-batch">Batch threads (-tb; 0 = match)</Label>
								<Input id="mli-threads-batch" type="number" bind:value={threadsBatch} min={0} max={256} />
							</div>
							<div>
								<Label for="mli-batch">Batch size (-b; 0 = default 2048)</Label>
								<Input id="mli-batch" type="number" bind:value={batchSize} min={0} max={8192} />
							</div>
							<div>
								<Label for="mli-ubatch">µbatch (-ub; 0 = default 512)</Label>
								<Input id="mli-ubatch" type="number" bind:value={uBatchSize} min={0} max={8192} />
							</div>
						</div>

						<div>
							<Label for="mli-tensor-split">Tensor split (multi-GPU)</Label>
							<Input id="mli-tensor-split" bind:value={tensorSplit} placeholder='e.g., "3,1" for 75/25 across two GPUs' />
						</div>

						<div class="grid grid-cols-2 gap-3">
							<div class="flex items-center justify-between">
								<Label for="mli-mlock">Pin in RAM (--mlock)</Label>
								<Switch id="mli-mlock" bind:checked={useMlock} />
							</div>
							<div class="flex items-center justify-between">
								<Label for="mli-nommap">Disable mmap (--no-mmap)</Label>
								<Switch id="mli-nommap" bind:checked={noMmap} />
							</div>
						</div>
					</div>
				{/if}
			</div>

			<div class="border-t pt-3">
				<Label for="mli-extra">Additional raw args (power user)</Label>
				<Textarea id="mli-extra" bind:value={additionalArgs} placeholder="any flags not exposed above" class="font-mono text-xs" rows={2} />
			</div>

			{#if modelFileId !== null}
				<div class="border-t pt-3">
					<Label class="mb-2 block">Preview command</Label>
					<pre class="bg-muted p-3 rounded text-xs font-mono overflow-x-auto whitespace-pre">{previewCmd}</pre>
				</div>
			{/if}
		</div>

		<DialogFooter>
			<Button variant="ghost" onclick={() => open = false} disabled={submitting}>Cancel</Button>
			<Button onclick={submit} disabled={!name.trim() || modelFileId === null || submitting}>
				{#if submitting}<Loader2 class="h-4 w-4 mr-1 animate-spin" />{/if}
				{submitting ? 'Creating…' : 'Create instance'}
			</Button>
		</DialogFooter>
		{/if}
	</DialogContent>
</Dialog>
