<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import * as AlertDialog from '$lib/components/ui/alert-dialog';
	import { Trash2, XCircle, CheckCircle, Download, AlertCircle, Clock, Zap } from '@lucide/svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import type { LlmModelFile } from '$lib/types/managedLlm';

	let { file }: { file: LlmModelFile } = $props();

	let cancelConfirmOpen = $state(false);
	let cancelSubmitting = $state(false);

	async function confirmCancel() {
		cancelSubmitting = true;
		try {
			await managedLlmStore.cancelDownload(file.id);
			cancelConfirmOpen = false;
		} finally {
			cancelSubmitting = false;
		}
	}

	// Candidates shown in the Quantize menu. The raw llama-quantize
	// identifiers are lower-snake-case — the menu surfaces them grouped by
	// the user-facing size tier so the operator doesn't have to memorize
	// the K_S / K_M / K_L matrix.
	const QUANT_TIERS: { label: string; value: string; note: string }[] = [
		{ label: 'Tiny',       value: 'q2_k',   note: '~15% of F16' },
		{ label: 'Small',      value: 'q3_k_m', note: '~22% of F16' },
		{ label: 'Balanced',   value: 'q4_k_m', note: '~32% of F16 (default)' },
		{ label: 'High',       value: 'q5_k_m', note: '~45% of F16' },
		{ label: 'Maximum',    value: 'q8_0',   note: '~55% of F16' },
	];

	let quantMenuOpen = $state(false);
	let quantSubmitting = $state(false);

	function formatBytes(bytes: number): string {
		if (!bytes) return '0 B';
		const k = 1024;
		const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
		const i = Math.floor(Math.log(bytes) / Math.log(k));
		return `${(bytes / Math.pow(k, i)).toFixed(2)} ${sizes[i]}`;
	}

	// Quantizing a non-text model is almost never useful — embeddings and
	// visions derive most of their quality from full precision. Gate the
	// button accordingly. Admins can still use the API if they want to
	// force it.
	let sourceIsQuantized = $derived(/(q\d)/i.test(file.quantization));
	let canQuantize = $derived(
		file.status === 'Complete'
		&& !/(embed|bge|nomic|reranker)/i.test(file.architecture.toLowerCase() + ' ' + file.fileName.toLowerCase())
	);

	async function startQuantize(type: string) {
		quantSubmitting = true;
		try {
			await managedLlmStore.quantizeModel({
				sourceModelFileId: file.id,
				quantizationType: type,
				// --allow-requantize is required when the source is already
				// quantized (e.g. Q5_K_M → Q4_K_M). llama-quantize errors out
				// otherwise. Full-precision sources don't need it.
				allowRequantize: sourceIsQuantized,
			});
			quantMenuOpen = false;
		} finally {
			quantSubmitting = false;
		}
	}

	const statusBadge = $derived.by(() => {
		switch (file.status) {
			case 'Complete': return { text: 'Complete', cls: 'default', icon: CheckCircle };
			case 'Downloading': return { text: 'Downloading', cls: 'secondary', icon: Download };
			case 'Queued': return { text: 'Queued', cls: 'secondary', icon: Clock };
			case 'Failed': return { text: 'Failed', cls: 'destructive', icon: AlertCircle };
			case 'NotStarted': return { text: 'Not started', cls: 'outline', icon: Download };
			case 'Deleted': return { text: 'Deleted', cls: 'outline', icon: Trash2 };
		}
	});
</script>

<div class="border rounded-lg p-3 space-y-2">
	<div class="flex items-start justify-between gap-2">
		<div class="min-w-0">
			<div class="font-medium truncate">{file.displayName}</div>
			<div class="text-xs text-muted-foreground truncate font-mono">{file.fileName}</div>
		</div>
		<Badge variant={statusBadge.cls as 'default' | 'secondary' | 'destructive' | 'outline'}>{statusBadge.text}</Badge>
	</div>

	<div class="flex gap-2 text-xs text-muted-foreground flex-wrap">
		<span>{file.architecture}</span>
		<span>·</span>
		<span>{file.quantization}</span>
		<span>·</span>
		<span>{formatBytes(file.sizeBytes)}</span>
		<span>·</span>
		<span>{file.license}</span>
	</div>

	{#if file.status === 'Downloading' || file.status === 'Queued'}
		<div class="flex items-center gap-3">
			<div class="flex-1 min-w-0">
				{#if file.status === 'Downloading'}
					<div class="flex justify-between text-xs mb-1">
						<span>{file.progressPercent.toFixed(1)}%</span>
						<span>{formatBytes(file.bytesDownloaded)} / {formatBytes(file.sizeBytes)}</span>
					</div>
					<div class="h-1.5 bg-muted rounded overflow-hidden">
						<div class="h-full bg-cyan-400 transition-all" style:width="{file.progressPercent}%"></div>
					</div>
				{:else}
					<div class="flex items-center gap-2 text-xs text-muted-foreground">
						<Clock class="h-3.5 w-3.5" />
						<span>Queued — waiting to start</span>
					</div>
				{/if}
			</div>
			<Button
				size="sm"
				variant="destructive"
				class="font-semibold shadow-sm shrink-0"
				onclick={() => (cancelConfirmOpen = true)}
			>
				<XCircle class="h-4 w-4 mr-1" />
				Cancel download
			</Button>
		</div>
	{/if}

	{#if file.downloadError}
		<div class="text-xs text-destructive">{file.downloadError}</div>
	{/if}

	<div class="flex gap-2 justify-end items-center relative">
		{#if canQuantize}
			<Button size="sm" variant="ghost" onclick={() => quantMenuOpen = !quantMenuOpen}>
				<Zap class="h-4 w-4 mr-1 text-amber-300" /> Quantize
			</Button>
			{#if quantMenuOpen}
				<div class="absolute right-0 top-full mt-1 w-64 bg-popover border border-border rounded shadow-lg z-20 text-sm">
					{#each QUANT_TIERS as tier (tier.value)}
						<button
							type="button"
							class="w-full px-3 py-2 flex items-center justify-between hover:bg-accent text-left disabled:opacity-50"
							disabled={quantSubmitting}
							onclick={() => startQuantize(tier.value)}
						>
							<span>
								<span class="font-medium">{tier.label}</span>
								<span class="text-muted-foreground ml-2 font-mono text-xs uppercase">{tier.value}</span>
							</span>
							<span class="text-xs text-muted-foreground">{tier.note}</span>
						</button>
					{/each}
				</div>
			{/if}
		{/if}
		{#if file.status !== 'Downloading' && file.status !== 'Queued'}
			<Button size="sm" variant="ghost" onclick={() => managedLlmStore.deleteModelFile(file.id)}>
				<Trash2 class="h-4 w-4 mr-1 text-destructive" /> Delete
			</Button>
		{/if}
	</div>
</div>

<AlertDialog.Root open={cancelConfirmOpen} onOpenChange={(v) => { if (!v) cancelConfirmOpen = false; }}>
	<AlertDialog.Content>
		<AlertDialog.Header>
			<AlertDialog.Title>Cancel this download?</AlertDialog.Title>
			<AlertDialog.Description>
				The in-progress download for <span class="font-mono">{file.fileName}</span>
				will be aborted and any partial file discarded. You can re-queue it later from the catalog.
			</AlertDialog.Description>
		</AlertDialog.Header>
		<AlertDialog.Footer>
			<AlertDialog.Cancel disabled={cancelSubmitting} onclick={() => (cancelConfirmOpen = false)}>
				Keep downloading
			</AlertDialog.Cancel>
			<AlertDialog.Action disabled={cancelSubmitting} onclick={confirmCancel}>
				Cancel download
			</AlertDialog.Action>
		</AlertDialog.Footer>
	</AlertDialog.Content>
</AlertDialog.Root>
