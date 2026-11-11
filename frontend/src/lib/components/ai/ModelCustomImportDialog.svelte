<script lang="ts">
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';

	let { open = $bindable() }: { open: boolean } = $props();

	let sourceUrl = $state('');
	let displayName = $state('');
	let fileName = $state('');
	let architecture = $state('');
	let quantization = $state('');
	let license = $state('');
	let sha256 = $state('');
	let recommendedContextSize = $state<number | null>(null);
	let capTextGen = $state(true);
	let capEmbedding = $state(false);
	let capVision = $state(false);
	let capToolCalling = $state(false);
	let submitting = $state(false);
	let errorMsg = $state('');

	// Auto-populate filename when the URL ends with a *.gguf path.
	$effect(() => {
		if (sourceUrl && !fileName) {
			try {
				const u = new URL(sourceUrl);
				const last = u.pathname.split('/').pop();
				if (last && last.endsWith('.gguf')) fileName = last;
			} catch {
				// Invalid URL while user is mid-typing; ignore intentionally.
			}
		}
	});

	async function submit() {
		errorMsg = '';
		submitting = true;
		try {
			const url = sourceUrl.trim();
			if (!/^https?:\/\//i.test(url)) {
				errorMsg = 'Source URL must start with http:// or https://';
				return;
			}
			const caps: string[] = [];
			if (capTextGen) caps.push('TextGeneration');
			if (capEmbedding) caps.push('Embedding');
			if (capVision) caps.push('Vision');
			if (capToolCalling) caps.push('ToolCalling');

			const file = await managedLlmStore.downloadFromUrl({
				displayName: displayName.trim() || fileName,
				sourceUrl: url,
				fileName: fileName.trim(),
				architecture: architecture.trim() || 'unknown',
				quantization: quantization.trim() || 'unknown',
				capabilities: caps.length > 0 ? caps : ['TextGeneration'],
				license: license.trim() || 'unknown',
				recommendedContextSize,
				sha256: sha256.trim() || null
			});
			if (file) resetAndClose();
		} catch (exc: unknown) {
			errorMsg = exc instanceof Error ? exc.message : String(exc);
		} finally {
			submitting = false;
		}
	}

	function resetAndClose() {
		open = false;
		// Individual assignments — chained assignment confuses Svelte 5's
		// static analyzer for $state reactivity and produces a runtime
		// "Can only bind to state or props" error on the bind:value above.
		sourceUrl = '';
		displayName = '';
		fileName = '';
		architecture = '';
		quantization = '';
		license = '';
		sha256 = '';
		recommendedContextSize = null;
	}
</script>

<Dialog bind:open>
	<DialogContent class="max-w-xl">
		<DialogHeader>
			<DialogTitle>Import model from URL</DialogTitle>
			<DialogDescription>
				Download a GGUF file from HuggingFace or any HTTPS source. Filename is derived
				from the URL but you can override it.
			</DialogDescription>
		</DialogHeader>

		<div class="space-y-3">
			<div>
				<Label for="mci-url">Source URL</Label>
				<Input id="mci-url" bind:value={sourceUrl} placeholder="https://huggingface.co/…/model.gguf" class="font-mono text-xs" />
			</div>
			<div class="grid grid-cols-2 gap-3">
				<div>
					<Label for="mci-name">Display name</Label>
					<Input id="mci-name" bind:value={displayName} placeholder="auto from filename" />
				</div>
				<div>
					<Label for="mci-filename">Filename</Label>
					<Input id="mci-filename" bind:value={fileName} />
				</div>
				<div>
					<Label for="mci-arch">Architecture</Label>
					<Input id="mci-arch" bind:value={architecture} placeholder="qwen2, llama, nomic-embed…" />
				</div>
				<div>
					<Label for="mci-quant">Quantization</Label>
					<Input id="mci-quant" bind:value={quantization} placeholder="Q4_K_M, Q8_0…" />
				</div>
				<div>
					<Label for="mci-license">License</Label>
					<Input id="mci-license" bind:value={license} placeholder="Apache-2.0, MIT…" />
				</div>
				<div>
					<Label for="mci-ctx">Recommended context</Label>
					<Input id="mci-ctx" type="number" bind:value={recommendedContextSize} placeholder="optional" />
				</div>
			</div>
			<div>
				<Label for="mci-sha">SHA256 (optional)</Label>
				<Input id="mci-sha" bind:value={sha256} placeholder="64-char hex; verifies download integrity" class="font-mono text-xs" />
			</div>
			<div>
				<Label class="mb-2 block">Supported capabilities</Label>
				<div class="flex gap-3 text-sm flex-wrap">
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capTextGen} /> Text Generation</label>
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capEmbedding} /> Embedding</label>
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capVision} /> Vision</label>
					<label class="flex items-center gap-2"><input type="checkbox" bind:checked={capToolCalling} /> Tool Calling</label>
				</div>
			</div>
			{#if errorMsg}
				<div class="text-sm text-destructive">{errorMsg}</div>
			{/if}
		</div>

		<DialogFooter>
			<Button variant="ghost" onclick={() => open = false}>Cancel</Button>
			<Button onclick={submit} disabled={!sourceUrl.trim() || !fileName.trim() || submitting}>
				{submitting ? 'Queueing…' : 'Start download'}
			</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
