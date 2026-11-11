<script lang="ts">
	import { onDestroy } from 'svelte';
	import { logger } from '$lib/utils/logger';
	import { openSystemContainerLogStream } from '$lib/services/miscApiService';

	interface Props {
		containerName: string | null;
		onClose: () => void;
	}

	let { containerName, onClose }: Props = $props();

	const MAX_LOG_LINES = 2000;

	interface LogLine {
		line: string;
		stream: string;
		ts: number;
	}

	let logLines = $state<LogLine[]>([]);
	let paused = $state(false);
	let autoscroll = $state(true);
	let filter = $state('');
	let logContainer = $state<HTMLDivElement | null>(null);
	let controller: AbortController | null = null;
	let activeName: string | null = null;
	let connecting = $state(false);
	let errorMessage = $state<string | null>(null);

	let visibleLines = $derived(
		filter
			? logLines.filter((l) => l.line.toLowerCase().includes(filter.toLowerCase()))
			: logLines
	);

	$effect(() => {
		// Reopen when the parent swaps the target container.
		if (containerName && containerName !== activeName) {
			startStream(containerName);
		} else if (!containerName && activeName) {
			stopStream();
		}
	});

	onDestroy(() => stopStream());

	async function startStream(name: string) {
		stopStream();
		activeName = name;
		logLines = [];
		errorMessage = null;
		connecting = true;
		controller = new AbortController();

		try {
			const response = await openSystemContainerLogStream(name, controller.signal);
			connecting = false;
			if (!response.ok || !response.body) {
				errorMessage = `Stream failed: HTTP ${response.status}`;
				return;
			}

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
					const dataLine = chunk.split('\n').find((l) => l.startsWith('data: '));
					if (!dataLine) continue;
					try {
						const payload = JSON.parse(dataLine.slice(6)) as { line: string; stream: string };
						if (paused) continue;
						logLines = [
							...logLines,
							{ line: payload.line, stream: payload.stream, ts: Date.now() }
						].slice(-MAX_LOG_LINES);
						if (autoscroll) {
							queueMicrotask(() => {
								if (logContainer) {
									logContainer.scrollTop = logContainer.scrollHeight;
								}
							});
						}
					} catch (err) {
						logger.warn('Malformed SSE log line', { error: String(err) });
					}
				}
			}
		} catch (err) {
			// AbortError on user close is expected.
			if ((err as { name?: string })?.name !== 'AbortError') {
				logger.debug('Container log stream ended', { error: String(err) });
				errorMessage = 'Stream interrupted';
			}
		} finally {
			connecting = false;
		}
	}

	function stopStream() {
		controller?.abort();
		controller = null;
		activeName = null;
	}

	function clear() {
		logLines = [];
	}

	function streamColor(stream: string): string {
		return stream === 'stderr' ? 'text-red-300/90' : 'text-cyan-100';
	}
</script>

<svelte:window onkeydown={(e) => containerName && e.key === 'Escape' && onClose()} />

{#if containerName}
	<div
		class="fixed inset-0 z-50 flex items-stretch justify-end bg-black/60 backdrop-blur-sm"
		role="presentation"
		onclick={onClose}
	>
		<!-- svelte-ignore a11y_click_events_have_key_events -->
		<div
			class="relative h-full w-full max-w-4xl bg-slate-900/95 border-l border-cyan-400/30 flex flex-col"
			role="dialog"
			aria-modal="true"
			aria-label="Container logs for {containerName}"
			tabindex="-1"
			onclick={(e) => e.stopPropagation()}
		>
			<header class="flex items-center justify-between px-4 py-3 border-b border-cyan-400/20">
				<div class="min-w-0">
					<div class="text-xs uppercase tracking-wide text-cyan-300/70">Container logs</div>
					<div class="font-mono text-cyan-100 truncate" title={containerName}>{containerName}</div>
				</div>
				<button
					type="button"
					class="text-cyan-300 hover:text-white text-xl leading-none px-2"
					aria-label="Close logs"
					onclick={onClose}
				>
					×
				</button>
			</header>

			<div class="flex flex-wrap items-center gap-2 px-4 py-2 border-b border-cyan-400/10 text-xs">
				<input
					type="text"
					bind:value={filter}
					placeholder="Filter…"
					class="flex-1 min-w-[140px] bg-slate-800/60 border border-cyan-400/20 rounded px-2 py-1 text-cyan-100 placeholder:text-cyan-300/40 focus:outline-none focus:border-cyan-400/60"
				/>
				<label class="flex items-center gap-1 text-cyan-300/80">
					<input type="checkbox" bind:checked={autoscroll} class="accent-cyan-400" />
					Autoscroll
				</label>
				<button
					type="button"
					onclick={() => (paused = !paused)}
					class="px-2 py-1 rounded border border-cyan-400/30 hover:border-cyan-400/60 text-cyan-200"
				>
					{paused ? 'Resume' : 'Pause'}
				</button>
				<button
					type="button"
					onclick={clear}
					class="px-2 py-1 rounded border border-cyan-400/30 hover:border-cyan-400/60 text-cyan-200"
				>
					Clear
				</button>
				<span class="text-cyan-300/60">
					{visibleLines.length}
					{filter ? `/ ${logLines.length}` : ''} lines
				</span>
				{#if connecting}
					<span class="text-cyan-300/60">connecting…</span>
				{/if}
				{#if errorMessage}
					<span class="text-red-300">{errorMessage}</span>
				{/if}
			</div>

			<div
				bind:this={logContainer}
				class="flex-1 overflow-auto px-4 py-2 font-mono text-[11px] leading-relaxed bg-slate-950/60"
			>
				{#each visibleLines as l, i (i)}
					<div class={streamColor(l.stream)}>{l.line}</div>
				{:else}
					<div class="text-cyan-300/40 italic">no log lines yet</div>
				{/each}
			</div>
		</div>
	</div>
{/if}
