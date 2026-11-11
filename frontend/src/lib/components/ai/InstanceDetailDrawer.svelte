<script lang="ts">
	import { onDestroy } from 'svelte';
	import { Dialog, DialogContent, DialogHeader, DialogTitle } from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Play, Square, RotateCw, X, KeyRound, Pencil } from '@lucide/svelte';
	import { managedLlmStore } from '$lib/stores/managedLlmStore.svelte';
	import { logger } from '$lib/utils/logger';
	import { WindowEvents } from '$lib/constants/signalr';

	const log = logger.scoped('InstanceDetailDrawer');
	import { openManagedInstanceLogStream } from '$lib/services/miscApiService';
	import type { InstanceLogLineEvent } from '$lib/types/managedLlm';
	import InstanceEditDialog from './InstanceEditDialog.svelte';

	let { instanceId = $bindable() }: { instanceId: number | null } = $props();

	// Rotate-API-key reveal state. Set when the user clicks Rotate; cleared
	// when they acknowledge the one-time reveal modal.
	let rotatedKey = $state<string | null>(null);
	let rotatedKeySaved = $state(false);
	let rotating = $state(false);

	async function rotateKey() {
		if (instanceId === null) return;
		rotating = true;
		try {
			const key = await managedLlmStore.rotateApiKey(instanceId);
			if (key) { rotatedKey = key; rotatedKeySaved = false; }
		} finally {
			rotating = false;
		}
	}

	async function copyRotatedKey() {
		if (!rotatedKey) return;
		try { await navigator.clipboard.writeText(rotatedKey); } catch (err) { log.debug('clipboard.writeText failed', { error: String(err) }); }
	}

	function closeRotatedReveal() {
		rotatedKey = null;
		rotatedKeySaved = false;
	}

	let editOpen = $state(false);

	let logLines = $state<Array<{ line: string; stream: string; ts: number }>>([]);
	let logStreamController: AbortController | null = null;
	let logContainer: HTMLDivElement | null = $state(null);
	const MAX_LOG_LINES = 500;

	const instance = $derived(
		managedLlmStore.instances.find(i => i.id === instanceId) ?? null
	);
	const stats = $derived(instanceId !== null ? managedLlmStore.liveStats[instanceId] : null);
	const open = $derived(instanceId !== null);

	function handleSignalRLog(e: Event) {
		const ev = (e as CustomEvent<InstanceLogLineEvent>).detail;
		if (!ev || ev.id !== instanceId) return;
		logLines = [...logLines, { line: ev.line, stream: ev.stream, ts: Date.now() }].slice(-MAX_LOG_LINES);
		queueMicrotask(() => logContainer?.scrollTo({ top: logContainer.scrollHeight }));
	}

	async function startLogStream() {
		if (typeof window === 'undefined' || instanceId === null) return;
		stopLogStream();
		logLines = [];

		logStreamController = new AbortController();
		try {
			const response = await openManagedInstanceLogStream(instanceId, logStreamController.signal);
			if (!response.ok || !response.body) return;

			const reader = response.body.getReader();
			const decoder = new TextDecoder();
			let buffer = '';

			while (true) {
				const { done, value } = await reader.read();
				if (done) break;
				buffer += decoder.decode(value, { stream: true });
				let idx;
				while ((idx = buffer.indexOf('\n\n')) >= 0) {
					const chunk = buffer.slice(0, idx);
					buffer = buffer.slice(idx + 2);
					const dataLine = chunk.split('\n').find(l => l.startsWith('data: '));
					if (!dataLine) continue;
					try {
						const payload = JSON.parse(dataLine.slice(6));
						logLines = [...logLines, { line: payload.line, stream: payload.stream, ts: Date.now() }].slice(-MAX_LOG_LINES);
						queueMicrotask(() => logContainer?.scrollTo({ top: logContainer.scrollHeight }));
					} catch (err) {
						log.warn('Malformed SSE log line', { error: String(err) });
					}
				}
			}
		} catch (err) {
			log.debug('Log stream ended', { error: String(err) });
		}
	}

	function stopLogStream() {
		logStreamController?.abort();
		logStreamController = null;
	}

	$effect(() => {
		if (instanceId !== null && instance?.status === 'Running') {
			startLogStream();
			if (typeof window !== 'undefined') {
				window.addEventListener(WindowEvents.managedInstanceLogLine, handleSignalRLog);
			}
		} else {
			stopLogStream();
			if (typeof window !== 'undefined') {
				window.removeEventListener(WindowEvents.managedInstanceLogLine, handleSignalRLog);
			}
		}
	});

	onDestroy(() => {
		stopLogStream();
		if (typeof window !== 'undefined') {
			window.removeEventListener(WindowEvents.managedInstanceLogLine, handleSignalRLog);
		}
	});

	function formatBytes(bytes: number): string {
		if (!bytes) return '0 B';
		const k = 1024;
		const sizes = ['B', 'KB', 'MB', 'GB', 'TB'];
		const i = Math.floor(Math.log(bytes) / Math.log(k));
		return `${(bytes / Math.pow(k, i)).toFixed(2)} ${sizes[i]}`;
	}

	function close() {
		instanceId = null;
	}
</script>

{#if open && instance}
	<Dialog {open} onOpenChange={(v) => { if (!v) close(); }}>
		<DialogContent class="max-w-4xl max-h-[90vh] flex flex-col">
			<DialogHeader>
				<div class="flex items-center justify-between">
					<DialogTitle class="flex items-center gap-2">
						{instance.name}
						<Badge variant={instance.status === 'Running' ? 'default' : 'secondary'}>{instance.status}</Badge>
						{#if instance.variant === 'Cuda'}
							<Badge class="bg-purple-500/20 text-purple-200 border border-purple-500/40">CUDA</Badge>
						{:else}
							<Badge variant="outline">CPU</Badge>
						{/if}
					</DialogTitle>
				</div>
			</DialogHeader>

			<div class="flex-1 overflow-y-auto space-y-4">
				<div class="grid grid-cols-3 gap-3 text-sm">
					<div>
						<div class="text-muted-foreground">Model</div>
						<div class="font-medium truncate">{instance.modelFile?.displayName ?? '—'}</div>
					</div>
					<div>
						<div class="text-muted-foreground">Host port</div>
						<div class="font-mono">{instance.hostPort}</div>
					</div>
					<div>
						<div class="text-muted-foreground">Container</div>
						<div class="font-mono text-xs">{instance.containerId?.slice(0, 12) ?? '—'}</div>
					</div>
					<div>
						<div class="text-muted-foreground">Context size</div>
						<div>{instance.contextSize.toLocaleString()}</div>
					</div>
					<div>
						<div class="text-muted-foreground">Parallel</div>
						<div>{instance.parallel}</div>
					</div>
					<div>
						<div class="text-muted-foreground">GPU layers</div>
						<div>{instance.gpuLayers}</div>
					</div>
					{#if stats}
						<div>
							<div class="text-muted-foreground">CPU</div>
							<div>{stats.cpuPercent.toFixed(1)}%</div>
						</div>
						<div>
							<div class="text-muted-foreground">Memory</div>
							<div>{formatBytes(stats.memBytes)}</div>
						</div>
						<div>
							<div class="text-muted-foreground">Restarts</div>
							<div>{instance.restartCount}</div>
						</div>
					{/if}
				</div>

				{#if instance.lastError}
					<div class="text-sm p-3 rounded bg-destructive/10 border border-destructive/30 text-destructive-foreground">
						{instance.lastError}
					</div>
				{/if}

				<div>
					<div class="flex items-center justify-between mb-2">
						<div class="text-sm font-medium">Live logs</div>
						<div class="text-xs text-muted-foreground">{logLines.length} line(s) · max {MAX_LOG_LINES}</div>
					</div>
					<div bind:this={logContainer} class="bg-black/60 rounded p-2 font-mono text-xs h-80 overflow-y-auto whitespace-pre-wrap">
						{#each logLines as entry, i (i)}
							<div class={entry.stream === 'stderr' ? 'text-amber-300' : 'text-emerald-200'}>{entry.line}</div>
						{:else}
							<div class="text-muted-foreground">{instance.status === 'Running' ? 'Waiting for output…' : 'Instance is not running.'}</div>
						{/each}
					</div>
				</div>
			</div>

			<div class="flex justify-between pt-3 border-t">
				<div class="flex gap-2">
					{#if instance.status === 'Running' || instance.status === 'Starting'}
						<Button variant="outline" onclick={() => managedLlmStore.restartInstance(instance.id)}>
							<RotateCw class="h-4 w-4 mr-1" /> Restart
						</Button>
						<Button variant="outline" onclick={() => managedLlmStore.stopInstance(instance.id)}>
							<Square class="h-4 w-4 mr-1" /> Stop
						</Button>
					{:else}
						<Button onclick={() => managedLlmStore.startInstance(instance.id)}>
							<Play class="h-4 w-4 mr-1" /> Start
						</Button>
					{/if}
					<Button variant="outline" onclick={() => editOpen = true}>
						<Pencil class="h-4 w-4 mr-1" /> Edit
					</Button>
					<Button variant="outline" onclick={rotateKey} disabled={rotating}>
						<KeyRound class="h-4 w-4 mr-1" /> {rotating ? 'Rotating…' : 'Rotate API key'}
					</Button>
				</div>
				<Button variant="ghost" onclick={close}>
					<X class="h-4 w-4 mr-1" /> Close
				</Button>
			</div>

			{#if rotatedKey}
				<div class="mt-3 rounded-md border border-amber-500/40 bg-amber-500/5 p-3 text-sm space-y-2">
					<div class="font-medium">New API key (shown once)</div>
					<div class="font-mono break-all select-all">{rotatedKey}</div>
					<div class="flex items-center gap-2">
						<Button size="sm" variant="outline" onclick={copyRotatedKey}>Copy</Button>
					</div>
					<label class="flex items-center gap-2 text-sm">
						<input type="checkbox" bind:checked={rotatedKeySaved} class="h-4 w-4" />
						I've saved this key somewhere safe
					</label>
					<Button size="sm" onclick={closeRotatedReveal} disabled={!rotatedKeySaved}>Dismiss</Button>
				</div>
			{/if}
		</DialogContent>
	</Dialog>
	{#if instance}
		<InstanceEditDialog bind:open={editOpen} {instance} />
	{/if}
{/if}
